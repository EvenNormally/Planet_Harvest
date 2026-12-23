"""f07 leviathan (AlienVehicle_Leviathan): "the animal is the gullet".

IDEA. A swimmer of the deep sky that is nothing but one 60 m long gullet, and you can watch it work. In front a bud of eight
petals: closed it is the streamlined nose, open it is a flower that lies exactly round the sphere the next bite takes out of the
ground. Behind it three milling rings turn against each other, a valve of six flaps beats, the sun of the gullet burns. Every
swallowed layer then travels as a drop of light from hoop to hoop through the open trunk, visible from all sides, lifts the clasps
it passes and arrives in the tail, where the gullet turns up into a chalice whose lens throws it into orbit. That is what the vehicle does
in the game (the maw sends its mass straight to orbit), so every movement has a reason one can see.

SILHOUETTE. A broad leaf, widest behind the head: round bud and vaulted skull, two head sails, seven hoops that shrink towards the
tail, a row of seven oars on each side that beat one after the other, sickles on the spine, a chalice and a fan of six blades. Two feeding
arms trail under the belly and roll forward through the gaps of the open petals to rake ground into the maw. Nothing is a hull,
an engine or a hinge: the hoops float in a field, loads and rings touch nothing.

MATERIALS. Existing Field Finish classes only. Alien shell (thin film) in a ramp from abyss blue over teal and sea foam to ivory at every
growth edge, joint class for dark insides, crystal class on the glow slot. One accent: orange (its hot heart only in lenses and loads).

MOVEMENTS (signal of Vehicles/VehicleRig.cs -> what you see)
  Always   breathing: petals ripple round the bud, hoops and oars swell in a slow wave, loads pulse, eyes wander, the body rises and sinks
  Speed    travelling wave from head to tail through segments, oars (stroke and feathering), oar tips, fan; the bud closes tight, arms trail
  Steer    trunk bends into the curve, sails trim against each other, oars bank, fan works as rudder, eyes look into the curve, reins turn
  Throttle / Brake / Boost    reins; sails, oars and fan stand up as brakes; stronger stroke, eyes narrow, coils lean, vortices race
  Dig      anticipation (the arms unroll link by link, petals open, tips a little later), mouth chews in a ripple, rings race against each other, the valve beats, loads
           swell and hand the swallowed layer on from hoop to hoop, clasps lift in step, chalice opens as the pulse arrives, lens rises
  Charge, Load, Unload    not fed for this vehicle yet, rows are in the table: petals wind up before the bite, loads fill, chalice opens fully
  Parked   lids close, oars and sails sink
  stages   1 Schlundkrone (crown of horns), 2 Grossschlund + Ring4 (ruff and field torc), 3 Schubflossen + Strudel (field coils)

FIT. The game scales the model into 26 x 18 x 60 m by its bounding box (MachineModels.SpawnFitted), here by its height, and bites a
sphere of 16 / 20 / 24 m round the point 30 m in front of the box centre at half its height (HeavyVehicleDriver.Bite). The gullet axis
therefore runs through the middle of the box; the anchor Bisspunkt is that point in model metres.

Files: f07_form.py (measures, colours, shapes), f07_kopf.py (head and maw), f07_leib.py (trunk and tail), this file (parts, movements,
poses, checks; AUDIT_GROUPS plays whole cycles of all states like the game does).
"""
import math

from mathutils import Matrix, Quaternion, Vector

import f07_form as F
import f07_kopf as H
import f07_leib as T
import fahrzeug_kit as V
from f07_form import AXIS_Y, FIT, SIDES, mir, polar

NAME = F.NAME
CATEGORY = "AlienTech"
DESCRIPTION = ("Leviathan: das Tier ist der Schlund. Knospe aus acht Blaettern (Blatt/Blattspitze0-7), drei Mahlkraenze, Schlundklappe, Schlundkern, "
               "sieben schwimmende Reifen (Segment0-6), durch die geschluckte Schichten als Ladung0-5 wandern, Spangen, Ruderreihen, Kelch mit "
               "Orbitlinse, Schwanzfaecher, Fangarme, Augen mit Lidern. Koerperachse y 9 = halbe Hoehe des Modells.")
SIZE = 69.0
OLD_SIZE = (31.57, 26.8, 63.0)                           # of the first model, the contract allows 10 % either way
AO_REACH = 2.4
BUDGET = (115000, 40000, 9200)
X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
CLASP_ROWS = tuple(f"Spange_{t}" for t, _ in T.CLASP_A)
PARTS = tuple(f"{n}{k}" for n in ("Blatt", "Blattspitze") for k in range(H.PETALS)) + tuple(n for n, _, _ in H.RINGS) + ("Schlundkern", "Zuegel", "Orbitlinse") + \
    tuple(f"Klappe{k}" for k in range(H.VALVES)) + tuple(f"Segment{k}" for k in range(7)) + tuple(f"Ladung{k}" for k in range(T.LOADS)) + \
    ("Schlundkrone", "Grossschlund", "Ring4", "Schubflossen", "Strudel_L", "Strudel_R")
ANCHORS = ("Sitzpunkt", "Augpunkt", "Hand_L", "Hand_R", "Schlundpunkt", "Bisspunkt", "Orbitpunkt", "Kamerapunkt")
COIL_PIVOT = Vector((0, 13.4, T.JOINTS[T.COIL_K] - 0.30 * T.pitch(T.COIL_K)))


# ------------------------------------------------------------------ parts
def build(r):
    b = r.part("Rumpf", pivot=(0, AXIS_Y, 0))
    H.skull(r, b), H.nest(r, b)
    H.reins(r, r.part("Zuegel", H.REIN, b))
    for k in range(H.PETALS):
        base = r.part(f"Blatt{k}", H.petal_joint(k), b)
        H.petal(r, base, k, False)
        H.petal(r, r.part(f"Blattspitze{k}", H.petal_joint(k, True), base), k, True)
    for i, (name, z, _) in enumerate(H.RINGS):
        H.mill(r, r.part(name, (0, AXIS_Y, z), b), i)
    for k in range(H.VALVES):
        H.valve(r, r.part(f"Klappe{k}", polar(H.VALVE_R, H.valve_angle(k), H.VALVE_Z), b), k)
    H.core(r, r.part("Schlundkern", (0, AXIS_Y, H.CORE_Z), b))
    for s, t in SIDES:
        H.socket(r, b, s)
        H.eye(r, r.part("Auge_" + t, H.eye_centre(s), b), s)
        H.lid(r, r.part("Oberlid_" + t, H.eye_centre(s), b), s, True)
        H.lid(r, r.part("Unterlid_" + t, H.eye_centre(s), b), s, False)
        inner = r.part("Kopfsegel_" + t, H.sail_joint(s), b)
        H.sail(r, inner, s, False)
        H.sail(r, r.part("Segelspitze_" + t, sail_bend(s), inner), s, True)
        H.arm_socket(r, b, s)
        parent = b
        for i in range(H.ARM_LINKS):                     # Fangschulter > Fangarm0 .. Fangarm4
            parent = r.part(f"Fangarm_{t}{i - 1}" if i else "Fangschulter_" + t, H.arm_points(s)[i], parent)
            H.arm(r, parent, s, i)
    parent, segments = b, []
    for k in range(7):
        parent = r.part(f"Segment{k}", (0, AXIS_Y, T.JOINTS[k]), parent)
        segments.append(parent)
        T.hoop(r, parent, k) if k < 6 else T.node(r, parent)
        if k < T.LOADS:
            T.load(r, r.part(f"Ladung{k}", T.load_place(k), parent), k)
        if k < T.CLASPS:
            for t, a in T.CLASP_A:
                T.clasp(r, r.part(f"Spange_{t}{k}", T.clasp_joint(k, a), parent), k, a)
        for s, t in SIDES:
            o = r.part(f"Ruder_{t}{k}", T.oar_joint(k, s), parent)
            T.oar(r, o, k, s, False)
            if k < T.BENDS:
                T.oar(r, r.part(f"Ruderspitze_{t}{k}", T.oar_bend(k, s), o), k, s, True)
    node = segments[6]
    T.orbit_lens(r, r.part("Orbitlinse", T.CHALICE + T.UP * 0.72, node))
    for k in range(T.LEAVES):
        T.leaf(r, r.part(f"Kelchblatt{k}", T.leaf_frame(k)[1], node), k)
    for s, t in SIDES:
        for j in range(3):
            T.fan(r, r.part(f"Faecher_{t}{j}", T.fan_joint(j, s), node), j, s)

    H.crown(r, r.part("Schlundkrone", (0, AXIS_Y, 20.0), b, stage=1))
    collar = r.part("Grossschlund", (0, AXIS_Y, 14.6), b, stage=2)
    H.ruff(r, collar)
    H.halo(r, r.part("Ring4", (0, AXIS_Y, H.HALO_Z), collar))
    jet = r.part("Schubflossen", COIL_PIVOT, segments[T.COIL_K], stage=3)
    T.coils(r, jet)
    for s, t in SIDES:
        T.vortex(r, r.part("Strudel_" + t, mir(T.COIL, s), jet), s)

    motions(r)
    r.anchor("Sitzpunkt", H.SEAT, b)
    r.anchor("Augpunkt", H.of_rider(0, 1.0, 0.12), b)
    for s, t in SIDES:
        r.anchor("Hand_" + t, mir(H.GRIP, s), "Zuegel")
    r.anchor("Schlundpunkt", (0, AXIS_Y, 23.0), b)
    r.anchor("Bisspunkt", (0, AXIS_Y, 30.0 / FIT), b)        # centre of the bite sphere (HeavyVehicleDriver.Bite)
    r.anchor("Orbitpunkt", T.CHALICE + T.UP * 2.0, node)
    r.anchor("Kamerapunkt", (0, 30.0, -12.0), b)             # the game takes it off the moving body (VehicleBay.BuildHeavy)


def sail_bend(s):
    j = H.sail_joint(1)
    t = (H.SAIL_BEND - H.SAIL_X0) / (H.SAIL_X1 - H.SAIL_X0)
    return Vector((H.SAIL_BEND * s, j.y + 1.3 * t - 2.4 * t ** 3 + 0.3, H.SAIL_Z + 0.05 - 4.5 * t ** 1.9 - 2.1 * t ** 1.5))


# ------------------------------------------------------------------ movements
ALWAYS, RIDDEN, PARKED, SPEED, STEER, THROTTLE, BRAKE, BOOST, DIG, CHARGE, LOAD, UNLOAD = (
    "Always", "Ridden", "Parked", "Speed", "Steer", "Throttle", "Brake", "Boost", "Dig", "Charge", "Load", "Unload")
BREATH, SWIM, GULP = 0.14, 0.30, 0.70                    # cycles per second: idle breath, swimming wave, swallowing
WAVE, PASS = -0.13, -0.17                                # phase per segment; negative = runs from the head to the tail
TABLE = {}


def row(move, amount, signal, ease=None, **more):
    """One line of Vehicles/VehicleMotions.cs (rate, delay, phase, axis as in Art/PartMotion.cs)."""
    d = {"move": move, "amount": amount, "signal": signal}
    if ease is not None:
        d["ease"] = ease
    if "axis" in more:
        more["axis"] = [round(c, 4) + 0.0 for c in Vector(more["axis"]).normalized()]
    return {**d, **more}


def motions(r):
    """Axis, range, hint and table rows per moving part. Unity turns: + about x lifts what trails behind (-z)."""
    def m(name, kind, axis, lo, hi, hint, *rows):
        r.motion(name, kind, axis, lo, hi, hint)
        r.motions[name]["drive"] = [dict(d) for d in rows]
        TABLE[name] = (kind, tuple(axis), rows)

    m("Rumpf", "slide", Y, -0.3, 0.3, "the whole animal rises and sinks as it breathes, nods against the swimming wave and lunges with every gulp",
      row("Bob", 0.28, ALWAYS, rate=BREATH), row("Sway", 0.7, SPEED, rate=SWIM, axis=X), row("Bob", 0.35, DIG, rate=GULP, axis=Z))
    m("Zuegel", "turn", Y, -18, 18, "steering lens with two horns, + steers to the right, dips under throttle", row("Turn", 18, STEER, 8), row("Turn", 7, THROTTLE, 5, axis=X))
    for k in range(H.PETALS):
        a = H.petal_axis(k)
        m(f"Blatt{k}", "turn", a, 0, 80, f"petal {k} of the bud (0 = top, clockwise seen from behind), + opens it outwards: wide open round the bite sphere while digging, "
          "ripples round the mouth as it chews, closes tight at speed",
          row("Turn", 3, ALWAYS, 2), row("Sway", 1.5, ALWAYS, rate=BREATH, delay=0.125), row("Turn", 5, RIDDEN, 1.5), row("Turn", -4, SPEED, 2),
          row("Turn", 58, DIG, 2.5), row("Sway", 5, DIG, rate=GULP, delay=0.125), row("Turn", 7, CHARGE, 6))
        m(f"Blattspitze{k}", "turn", a, 0, 34, f"tip of petal {k}, + bends it outwards; it follows the petal a little later",
          row("Turn", 2, ALWAYS, 2), row("Sway", 1, ALWAYS, rate=BREATH, delay=0.125, phase=-0.1), row("Turn", 15, DIG, 1.6),
          row("Sway", 6, DIG, rate=GULP, delay=0.125, phase=-0.15), row("Turn", 9, CHARGE, 5))
    for i, (name, _, _) in enumerate(H.RINGS):
        sgn = (1, -1, 1)[i]
        m(name, "spin", Z, -250, 250, f"milling ring {i} of the mouth, floats in the gullet, neighbours turn against each other, races while digging",
          row("Spin", (5, 7, 9)[i] * sgn, ALWAYS), row("Spin", (140, 190, 240)[i] * sgn, DIG, 1.5), row("Spin", 60 * sgn, CHARGE, 3))
    for k in range(H.VALVES):
        m(f"Klappe{k}", "turn", H.valve_axis(k), 0, 62, "flap of the gullet valve, + swings it back into the gullet; closed at rest, beats like a heart while the animal swallows",
          row("Turn", 5, ALWAYS, 2), row("Sway", 3, ALWAYS, rate=BREATH), row("Turn", 38, DIG, 3), row("Sway", 13, DIG, rate=GULP, phase=0.12))
    m("Schlundkern", "scale", Z, 1, 1.36, "sun of the gullet behind the valve: swells and beats while the animal swallows, brighter before the bite",
      row("Spin", 10, ALWAYS), row("Spin", 80, DIG, 2), row("Swell", 0.14, DIG, 2), row("Pulse", 0.03, ALWAYS, rate=BREATH), row("Pulse", 0.07, DIG, rate=GULP, phase=0.12),
      row("Swell", 0.12, CHARGE, 6))
    for s, t in SIDES:
        side = "left" if s < 0 else "right"
        m("Auge_" + t, "turn", Y, -20, 20, f"{side} eye, looks into the curve and wanders at rest", row("Turn", 14, STEER, 6), row("Sway", 5, ALWAYS, rate=0.07), row("Turn", 9, DIG, 3, axis=X))
        for name, up in (("Oberlid_", True), ("Unterlid_", False)):
            m(name + t, "turn", H.lid_axis(s, up), 0, 38, "eyelid, turns about the centre of the ball, + closes it: shut while parked, narrowed against flying ground and at a sprint",
              row("Turn", 28 if up else 35, PARKED, 2), row("Turn", 10, DIG, 4), row("Turn", 7, BOOST, 4))
        m("Kopfsegel_" + t, "turn", (0, 0, s), -14, 14, f"{side} head sail, + lifts it; trims about x against the other one in a curve, stands up as a brake, sinks when parked",
          row("Sway", 3, ALWAYS, rate=BREATH, phase=0.13), row("Sway", 5, SPEED, rate=SWIM, phase=0.13), row("Turn", -7, PARKED, 1.5), row("Turn", 6, DIG, 2),
          row("Turn", 7 * s, STEER, 3, axis=X), row("Turn", -14, BRAKE, 4, axis=X))
        m("Segelspitze_" + t, "turn", (0, 0, s), -18, 18, "outer third of the head sail, trims finer and later than the sail",
          row("Sway", 4, ALWAYS, rate=BREATH, phase=-0.02), row("Sway", 8, SPEED, rate=SWIM, phase=-0.02), row("Turn", 12 * s, STEER, 5, axis=X), row("Turn", -14, BRAKE, 6, axis=X))
        m("Fangschulter_" + t, "turn", X, -118, 4, f"root of the {side} feeding arm, + lifts it behind the body: trails under the belly at speed, swings forward (-) to feed before the links unroll",
          row("Sway", 2, ALWAYS, rate=0.2, phase=0.15), row("Turn", 1, SPEED, 2), row("Turn", -112, DIG, 2.2), row("Sway", 6, DIG, rate=GULP, phase=0.37))
        for i in range(H.ARM_LINKS - 1):
            m(f"Fangarm_{t}{i}", "turn", X, -30, 4, f"link {i} of the {side} feeding arm (chain 0 > 4 below the root): unrolls forward link by link (-) and rakes ground into the maw",
              row("Sway", 2.5, ALWAYS, rate=0.2, delay=-0.15), row("Turn", 1, SPEED, 2), row("Turn", -18, DIG, 1.8, delay=0.12), row("Sway", 7, DIG, rate=GULP, delay=-0.12, phase=0.25))
    for k in range(7):
        m(f"Segment{k}", "turn", Y, -7.8, 7.8, f"segment {k} (pivot = its front joint on the gullet axis, child of the one before): the travelling wave runs from the head to the tail, "
          "the trunk bends into the curve; about its own x it rises and dives with the wave and ripples with every gulp",
          row("Sway", 1.4, ALWAYS, rate=BREATH, delay=WAVE), row("Sway", 3.2, SPEED, rate=SWIM, delay=WAVE), row("Turn", -3.2, STEER, 2.5),
          row("Sway", 1.4, SPEED, rate=SWIM, delay=WAVE, phase=0.2, axis=X), row("Sway", 0.6, DIG, rate=GULP, delay=PASS, axis=X))
    for k in range(T.LOADS):
        m(f"Ladung{k}", "scale", Z, 0.75, 1.45, f"load {k}: a swallowed layer between two hoops. It grows while it moves back and shrinks while it returns, so the light runs from hoop to hoop to the tail; fills with the hold signal",
          row("Spin", 8, ALWAYS), row("Spin", 50, DIG, 2), row("Pulse", 0.05, ALWAYS, rate=BREATH, delay=WAVE), row("Swell", 0.10, DIG, 1.5),
          row("Pulse", 0.20, DIG, 1.5, rate=GULP, delay=PASS), row("Bob", 0.30, DIG, 1.5, rate=GULP, delay=PASS, phase=0.25), row("Swell", 0.10, LOAD, 1.5))
    for t, a in T.CLASP_A:
        for k in range(T.CLASPS):
            m(f"Spange_{t}{k}", "turn", T.clasp_axis(a), 0, 26, "clasp over the load, + lifts its rear end: opens in step with the load that passes below, pressed on at speed",
              row("Turn", 4, ALWAYS, 2), row("Turn", -3, SPEED, 2), row("Turn", 9, DIG, 2), row("Sway", 8, DIG, 1.5, rate=GULP, delay=PASS), row("Turn", 5, LOAD, 1.5))
    for s, t in SIDES:
        up = (0, 0, s)
        for k in range(7):
            m(f"Ruder_{t}{k}", "turn", up, -26, 26, f"oar {k} on the {'left' if s < 0 else 'right'}, + lifts it: stroke in a wave from head to tail, feathers about x a quarter later, banks in a curve, sinks when parked, stands up as a brake",
              row("Sway", 3, ALWAYS, rate=BREATH, delay=WAVE), row("Sway", 14, SPEED, rate=SWIM, delay=WAVE), row("Sway", 5, BOOST, rate=SWIM, delay=WAVE), row("Turn", -7, PARKED, 1.5),
              row("Turn", -6 * s, STEER, 3), row("Turn", 5, DIG, 2), row("Sway", 5, SPEED, rate=SWIM, delay=WAVE, phase=0.25, axis=X), row("Turn", -10, BRAKE, 4, axis=X))
        for k in range(T.BENDS):
            m(f"Ruderspitze_{t}{k}", "turn", up, -22, 22, "outer half of the oar, follows the stroke a little later and so bends the blade",
              row("Sway", 4, ALWAYS, rate=BREATH, delay=WAVE, phase=-0.12), row("Sway", 13, SPEED, rate=SWIM, delay=WAVE, phase=-0.14), row("Sway", 4, BOOST, rate=SWIM, delay=WAVE, phase=-0.14), row("Turn", -6, PARKED, 1.5))
        for j in range(3):
            m(f"Faecher_{t}{j}", "turn", up, -16, 16, "blade of the tail fan, + lifts it: last beat of the wave; works as a rudder about y and spreads as a brake",
              row("Sway", 3, ALWAYS, rate=BREATH, delay=-0.05, phase=-0.95), row("Sway", 7, SPEED, rate=SWIM, delay=-0.05, phase=-0.95), row("Turn", -7, STEER, 4, axis=Y), row("Turn", (-8, 0, 8)[j], BRAKE, 4))
    for k in range(T.LEAVES):
        m(f"Kelchblatt{k}", "turn", T.leaf_axis(k), 0, 66, "leaf of the orbit chalice, + opens it: opens while the animal swallows and beats when a load arrives from the trunk",
          row("Turn", 4, ALWAYS, 2), row("Sway", 2, ALWAYS, rate=BREATH, delay=0.1667), row("Turn", 36, DIG, 1.2), row("Sway", 9, DIG, 1.2, rate=GULP, phase=6 * PASS), row("Turn", 15, UNLOAD, 3))
    m("Orbitlinse", "slide", tuple(T.UP), 0, 0.75, "lens in the chalice that throws the swallowed layer into orbit: rises while the animal swallows, flares with every load that arrives",
      row("Spin", 12, ALWAYS), row("Slide", 0.55, DIG, 1.2), row("Slide", 0.2, UNLOAD, 3), row("Pulse", 0.14, DIG, 1.2, rate=GULP, phase=6 * PASS), row("Swell", 0.12, UNLOAD, 3))
    m("Schlundkrone", "slide", Z, 0, 0.7, "crown of eight horns (stage 1), thrusts forward for the bite", row("Slide", 0.6, DIG, 2.5), row("Bob", 0.1, DIG, rate=GULP))
    m("Grossschlund", "slide", Z, 0, 0.5, "ruff of five blades (stage 2), leans into the bite", row("Slide", 0.45, DIG, 2), row("Pulse", 0.012, DIG, rate=GULP))
    m("Ring4", "turn", Z, -15, 15, "field torc of eleven lenses (stage 2), touches nothing; open at the belly, where the feeding arms swing through. Sways slowly, sifts to and fro over the open mouth while digging",
      row("Sway", 4, ALWAYS, rate=0.09), row("Sway", 11, DIG, 2, rate=GULP / 2))
    m("Schubflossen", "turn", X, -5, 5, "two field coils on pylons (stage 3), lean forward in a sprint and back under braking", row("Turn", 4, BOOST, 3), row("Turn", -5, BRAKE, 3))
    for s, t in SIDES:
        m("Strudel_" + t, "spin", Z, 0, 900, "vortex of light in the field coil (stage 3)", row("Spin", 40 * s, RIDDEN, 2), row("Spin", 620 * s, SPEED, 3), row("Spin", 300 * s, BOOST, 2))


# rows for a signal the rig does not have yet: Climb = rise (+1) / sink (-1) on Space / C, eased (HeavyVehicleDriver.lift)
WISHES = {
    "Climb": [("Segment*", "Turn", X, 2.0, 2), ("Kopfsegel_L", "Turn", X, -12, 3), ("Kopfsegel_R", "Turn", X, -12, 3), ("Ruder_L*", "Turn", X, -8, 3), ("Ruder_R*", "Turn", X, -8, 3),
              ("Faecher_L*", "Turn", X, 8, 3), ("Faecher_R*", "Turn", X, 8, 3)],
}


# ------------------------------------------------------------------ the table, played like Art/PartMotion.cs does
def _axis_angle(q):
    axis, angle = q.to_axis_angle()
    return (tuple(axis), math.degrees(angle)) if abs(angle) > 1e-7 else (Y, 0.0)


def play(time=0.0, spin=True, **signals):
    """Pose of every part for settled signals at a moment: dict(turns, slides, scales) for Vehicle.pose."""
    if not TABLE:
        return {}
    on = {"Always": 1.0, **signals}
    turns, slides, scales = {}, {}, {}
    for name, (_, axis, rows) in TABLE.items():
        stem = name.rstrip("0123456789")
        index = int(name[len(stem):]) if len(stem) < len(name) else 0
        count = sum(1 for n in TABLE if n.rstrip("0123456789") == stem)
        q, slide, scale = Quaternion(), Vector(), 1.0
        for d in rows:
            sig, delay, amount, move = on.get(d["signal"], 0.0), d.get("delay", 0.0), d["amount"], d["move"]
            ax = Vector(d.get("axis", axis)).normalized()
            wave = math.sin((time * d.get("rate", 0.5) + d.get("phase", 0.0) + delay * index) * 2 * math.pi)
            if move in ("Turn", "Slide") and delay > 0:
                whole = 1 + delay * (count - 1)
                sig = max(0.0, min(1.0, (sig - delay * index / whole) * whole))
            angle = amount * sig if move == "Turn" else amount * sig * wave if move == "Sway" else amount * sig * time if move == "Spin" and spin else 0.0
            if angle:
                q = Quaternion(ax, math.radians(angle)) @ q
            if move in ("Slide", "Bob"):
                slide += ax * (amount * sig * (wave if move == "Bob" else 1))
            if move in ("Swell", "Pulse"):
                scale += amount * sig * (wave if move == "Pulse" else 1)
        if q.angle > 1e-7:
            turns[name] = _axis_angle(q)
        if slide.length > 0:
            slides[name] = tuple(slide)
        if scale != 1.0:
            scales[name] = (scale,) * 3
    return dict(turns=turns, slides=slides, scales=scales)


class _Poses(dict):
    """Poses are worked out when they are asked for: the table exists after the first build."""

    def __missing__(self, tag):
        if tag not in STATES:
            raise KeyError(tag)
        t, signals = STATES[tag]
        self[tag] = play(t, **signals)
        return self[tag]

    def get(self, tag, default=None):
        return self[tag] if tag in STATES else default


STATES = {
    "ruhe": (0.0, {}), "geparkt": (1.0, dict(Parked=1)), "schwimmen": (0.4, dict(Ridden=1, Speed=1)), "schwimmen2": (2.0, dict(Ridden=1, Speed=1)),
    "schwimmen3": (3.1, dict(Ridden=1, Speed=1, Boost=1)), "kurve": (0.9, dict(Ridden=1, Speed=1, Steer=1)), "kurve2": (2.6, dict(Ridden=1, Speed=1, Steer=-1)),
    "auf": (0.3, dict(Ridden=1, Dig=0.45, Speed=0.3)), "fressen": (0.5, dict(Ridden=1, Dig=1, Speed=0.6)), "fressen2": (1.2, dict(Ridden=1, Dig=1, Speed=0.6)),
    "biss": (0.8, dict(Ridden=1, Dig=1, Charge=1, Speed=0.6, Load=1, Unload=1)), "bremsen": (0.7, dict(Ridden=1, Speed=0.5, Brake=1)),
    "gier": (1.6, dict(Ridden=1, Dig=1, Speed=0.67, Steer=1, Load=1)),
}
POSES = _Poses()


ARMS = tuple(n for t in "LR" for n in ("Fangschulter_" + t,) + tuple(f"Fangarm_{t}{i}" for i in range(H.ARM_LINKS - 1)))


def _pairs():
    out = []
    for pose in ("schwimmen", "schwimmen2", "schwimmen3", "kurve", "kurve2", "bremsen", "gier"):
        for k in range(1, 7):
            out.append((pose, f"Segment{k}", (f"Segment{k - 1}",) + ((f"Ladung{k - 1}",))))
            for t in "LR":
                near = (f"Ruder_{t}{k - 1}", f"Segment{k - 1}") + ((f"Ruderspitze_{t}{k - 1}",) if k - 1 < T.BENDS else ())
                out.append((pose, f"Ruder_{t}{k}", near))
                if k < T.BENDS:
                    out.append((pose, f"Ruderspitze_{t}{k}", near))
        for t in "LR":
            out.append((pose, f"Ruder_{t}0", ("Rumpf", f"Kopfsegel_{t}", f"Segelspitze_{t}", f"Ruder_{t}1", "Segment0", "Segment1")))
            out.append((pose, f"Ruderspitze_{t}0", ("Rumpf", f"Kopfsegel_{t}", f"Segelspitze_{t}")))
            out.append((pose, f"Faecher_{t}0", (f"Faecher_{t}1", f"Ruder_{t}6", "Segment6")))
            out.append((pose, f"Faecher_{t}2", (f"Faecher_{t}1", "Kelchblatt0", "Kelchblatt3", "Segment6")))
        out.append((pose, "Segment0", ("Rumpf",)))
        out.append((pose, "Schubflossen", ("Segment2", "Segment4", "Ruder_L3", "Ruder_R3", "Ruderspitze_L3", "Ruderspitze_R3")))
    for pose in ("auf", "fressen", "fressen2", "biss", "gier"):
        for k in range(8):
            out.append((pose, f"Blatt{k}", ("Rumpf", f"Blatt{(k + 1) % 8}", f"Blattspitze{(k + 1) % 8}", "Mahlkranz0", "Schlundkrone", "Grossschlund", "Ring4") + ARMS))
            out.append((pose, f"Blattspitze{k}", ("Rumpf", f"Blattspitze{(k + 1) % 8}", "Schlundkrone", "Ring4") + ARMS))
        for t in "LR":
            out += [(pose, n, ("Rumpf", "Grossschlund", "Ring4", "Schlundkrone")) for n in ARMS]
        out += [(pose, f"Klappe{k}", (f"Klappe{(k + 1) % 6}", "Schlundkern", "Mahlkranz2", "Rumpf")) for k in range(6)]
        out += [(pose, f"Ladung{k}", (f"Segment{k}", f"Segment{k + 1}") + (tuple(f"Spange_{t}{k}" for t, _ in T.CLASP_A) if k < T.CLASPS else ())) for k in range(T.LOADS)]
        out += [(pose, f"Kelchblatt{k}", (f"Kelchblatt{(k + 1) % 6}", "Orbitlinse", "Segment6", "Faecher_L2", "Faecher_R2")) for k in range(6)]
    out += [("geparkt", "Oberlid_" + t, ("Unterlid_" + t, "Auge_" + t, "Rumpf")) for t in "LR"]
    return tuple(out)


CLEAR = _pairs()
FRAMES = 8


def _cycle(state, frame):
    """Pose function for the audit: the table played in one state, `frame` spread over the cycles of breath, stroke and gulp."""
    def pose(v):
        v.pose(**play(0.37 + frame * 1.27, **STATES[state][1]))
    pose.__name__ = f"{state}/{frame}"
    return pose


# whole cycles of every state like the game plays them: every part against every other one
AUDIT_GROUPS = ({"name": "Takt", "poses": tuple(_cycle(s, f) for s in STATES if s != "ruhe" for f in range(FRAMES))},)
RIDER_CLEAR = {"at": "Sitzpunkt", "pose": "kneel", "ignore": ()}

AUDIT_ALLOW = ()


# ------------------------------------------------------------------ the rider
# Kneeling figure of the game (Characters clip "Ride"), metres of the game from the seat point; f07_form.install() draws it 1 / FIT as big.
RIDER = {"hip": (0, 0.31, -0.06), "chest": (0, 0.72, 0.02), "head": (0, 1.06, 0.06), "thigh": (0.11, 0.28, -0.02), "knee": (0.20, -0.06, 0.14), "ankle": (0.20, -0.10, -0.24),
         "toe": (0.22, -0.12, -0.34), "shoulder": (0.24, 0.82, 0.02), "elbow": (0.36, 0.62, 0.12), "hand": (0.34, 0.68, 0.32)}


def rider_check(r):
    """The CLEAR body of the rider: an oval space 0.90 m wide and 0.80 m deep (game metres) from the seat point up to a head at 1.75 m, for
    a kneeling or a sitting figure of 1.9 m. No part may reach into it, also not the reins at full lock."""
    n, pts, faces = 24, [], []
    for h in (0.0, 0.6, 1.2, 1.75):
        pts += [V.K.B(H.of_rider(0.45 * math.cos(2 * math.pi * k / n), h, -0.10 + 0.40 * math.sin(2 * math.pi * k / n))) for k in range(n)]
    for i in range(3):
        faces += [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for k in range(n)]
    faces += [tuple(range(n)), tuple(range(3 * n, 4 * n))]
    space = V.BVHTree.FromPolygons(pts, faces, epsilon=0.0)
    bad = []
    for lock in (-18, 0, 18):
        r.pose({"Zuegel": (Y, lock)})
        for p in r.parts:
            if len(p.obj.data.polygons) and len(space.overlap(r.tree(p.name))):
                bad.append(f"rider: {p.name} reaches into the space of the rider (reins at {lock} deg)")
    r.pose()
    return bad


# ------------------------------------------------------------------ pictures
MID, WIDE = (0, 9.0, 0.0), (1120, 630)
SHOTS = (
    ("vorne", dict(target=MID, yaw=218, pitch=16, distance=108.0, stage=0, size=WIDE)),
    ("seite", dict(target=MID, yaw=-90, pitch=4, distance=112.0, stage=0, size=WIDE)),
    ("hinten", dict(target=MID, yaw=38, pitch=22, distance=108.0, stage=0, size=WIDE)),
    ("oben", dict(target=MID, yaw=-90, pitch=84, distance=125.0, stage=0, size=WIDE)),
    ("unten", dict(target=MID, yaw=215, pitch=-14, distance=100.0, stage=0, size=WIDE)),
    ("front", dict(target=(0, 9, 10), yaw=180, pitch=3, distance=80.0, stage=0, size=WIDE)),
    ("spiel", dict(eye=(0, 58, -92), target=(0, 12, 6), fov=40, stage=0, size=WIDE)),
    ("fressen", dict(target=(0, 7.0, 10.0), yaw=212, pitch=10, distance=88.0, stage=0, pose="fressen", size=WIDE)),
    ("fressen_seite", dict(target=(0, 7.0, 2.0), yaw=-90, pitch=6, distance=112.0, stage=0, pose="fressen2", size=WIDE)),
    ("schlund", dict(target=(0, 9.0, 20.0), yaw=190, pitch=4, distance=48.0, stage=0, pose="fressen", size=WIDE)),
    ("auf", dict(target=(0, 8.0, 14.0), yaw=222, pitch=10, distance=70.0, stage=0, pose="auf", size=WIDE)),
    ("ausbau", dict(target=MID, yaw=142, pitch=16, distance=108.0, stage=3, size=WIDE)),
    ("ausbau1", dict(target=MID, yaw=142, pitch=16, distance=108.0, stage=1, size=WIDE)),
    ("ausbau2", dict(target=MID, yaw=142, pitch=16, distance=108.0, stage=2, size=WIDE)),
    ("ausbau_hinten", dict(target=MID, yaw=-36, pitch=20, distance=108.0, stage=3, size=WIDE)),
    ("ausbau_fressen", dict(target=(0, 7, 8), yaw=150, pitch=12, distance=92.0, stage=3, pose="biss", size=WIDE)),
    ("schwimmen", dict(target=MID, yaw=-60, pitch=34, distance=118.0, stage=0, pose="schwimmen", size=WIDE)),
    ("kurve", dict(target=MID, yaw=-90, pitch=70, distance=125.0, stage=3, pose="kurve", size=WIDE)),
    ("geparkt", dict(target=(0, 10, 12), yaw=230, pitch=10, distance=62.0, stage=0, pose="geparkt", size=WIDE)),
    ("fahrer", dict(target=tuple(H.SEAT + Vector((0, 1.0, 0))), yaw=-125, pitch=14, distance=14.0, stage=0, dummy=True, size=WIDE)),
    ("ich", dict(eye=tuple(H.of_rider(0, 1.05, 0.12)), target=(0, 15.0, 40.0), fov=70, stage=0, size=WIDE)),
    ("kopf", dict(target=(0, 11.0, 12.0), yaw=236, pitch=16, distance=58.0, stage=0, size=WIDE)),
    ("flanke", dict(target=(6, 9.0, -8.0), yaw=-65, pitch=14, distance=46.0, stage=0, size=WIDE)),
    ("bauch", dict(target=(0, 7.0, 4.0), yaw=-120, pitch=-26, distance=58.0, stage=0, size=WIDE)),
    ("schwanz", dict(target=(0, 10.0, -27.0), yaw=35, pitch=24, distance=40.0, stage=0, pose="fressen", size=WIDE)),
    ("fern", dict(target=MID, yaw=222, pitch=5, distance=300.0, stage=3, size=WIDE)),
    ("lod0", dict(target=MID, yaw=218, pitch=16, distance=108.0, stage=3, level=0, size=WIDE)),
    ("lod1", dict(target=MID, yaw=218, pitch=16, distance=108.0, stage=3, level=1, size=WIDE)),
    ("lod2", dict(target=MID, yaw=218, pitch=16, distance=108.0, stage=3, level=2, size=WIDE)),
    ("lod2_oben", dict(target=MID, yaw=-60, pitch=34, distance=118.0, stage=0, level=2, size=WIDE)),
)
RIG = {"seat": [round(c, 4) for c in H.SEAT], "fit": f"SpawnFitted into 26 x 18 x 60 m (uniform scale, height-limited: {FIT})", "segments": 7, "bodyAxisY": AXIS_Y,
       "bite": {"point": [0, AXIS_Y, round(30.0 / FIT, 3)], "radius_game": [16, 20, 24]},
       "waves": f"breath {BREATH} Hz, swim {SWIM} Hz, gulp {GULP} Hz; phase per segment {WAVE} (swim) and {PASS} (gulp), negative = from head to tail",
       "stages": {"1": "Schlundkrone (Schlund r 20 m)", "2": "Grossschlund + Ring4 (Schlund r 24 m)", "3": "Schubflossen + Strudel_L/R (15/10 m/s)"},
       "wishes": {k: [list(map(str, w)) for w in v] for k, v in WISHES.items()}}
