"""f08 transport drone (TowDrone), new design "Fliegender Kran": a crane that flies. Human industrial technology of the art
bible: bare and dark worn steel, orange on everything that is a joint, grips or must not be touched, cyan = powered.

One model, three jobs: hangar drone (Drones/DroneFleet.cs, cuts rock islands loose with a beam that starts at the origin),
courier between drone stations (Buildings/CourierViews.cs, hangs a box 0.8 x 0.5 x 0.8 m at (0, -0.55, 0)) and build drone of a
vehicle assembly (Vehicles/AssemblyView.cs, pulls parts with a beam from (0, -0.6, 0) downwards and welds at "Schweisspunkt").

SILHOUETTE (10-60 m)   four thick ducts far out at the corners, each carried on ONE side by a kinked cast boom, so the gaps
between duct and body stay open; a winch with orange flanges and a guard hoop on the back; the sensor head hangs under a brow like
the cab of a tower crane; below, four bent claws spread like a bird of prey and a hook on a long cable. From below: five cyan
rings, one under every duct, one round the mouth of the cable shaft.

BUILD
  body      cast frame (dark) round an open vertical shaft, armour in four shells with real gaps, coolers between them
  nacelles  duct of two steel rings with a dark ribbed channel, stub shaft in the tilt bearing (axis x) of the boom
  winch     on the back; the cable falls through the shaft, the hook is pulled up INTO the shaft, so a load sits against
            four rubber buffers and nothing sticks into it
  claw      four fingers of two joints (Greifer = finger, Greifkralle = claw); closed they hold the courier's box from below
  legs      fold diagonally under the ducts; hip, telescope, foot that stays level; soles at y -1.200 when docked
  head      Sensorkopf = yoke below the brow (yaw), Sensorauge = sensor block (pitch) with two eyelids
  arm       pocket knife beside the head: Werkarm = handle, Werkunterarm = blade with the torch, flame hidden in the nozzle
  tail      two power cells, fan, red lights, whip aerial, rotating beacon

ANIMATIONS (signal of Drones/DroneRig.cs)
  rotors spin always, faster in flight and climb; ducts tip forward with speed, tremble a little in flight
  Docked   legs swing down, telescopes run out, feet stay level, eyelids close to a slit, hook up a little, flame off
  Loaded   claw closes (finger, then claw), hook reeled into the shaft, winch drum turns 879 deg, cooling flaps open, fan faster
  Work     forearm of the welder swings out, flame leaves the nozzle and flickers, head looks down to the work, eyelids wide open,
           claw opens a little, cable pays out, cooling flaps open
  Flying   pendulum of cable and hook, claw trembles, beacon turns; Speed: aerial bends back, head looks ahead
Rows cancel each other where two signals meet: a courier on its pad has Docked + Work, there Docked takes back what Work adds
(cable, claw, flame), so nothing dives into the pad and no torch burns.

Unity space, metres, z = flight direction, origin = body centre. Files: f08_mass.py (measures, pen), f08_rumpf.py (body),
f08_teile.py (moving parts). Conventions: fahrzeug_kit.py.
"""
import math

from mathutils import Vector

import f08_rumpf as B
import f08_teile as T
from f08_mass import (AERIAL, ARM, ARM_DOWN, BEACON, CABLE, CARGO, DRUM_R, ELBOW, EYE, FAIRLEAD, FAN, FLAME_OUT, FLAP, FOOT_H, FORE_D, FORE_OUT, HOOK, LAMP,
                      LEG_EXT, LEG_FOLD, OPEN_P, OPEN_Q, PAYOUT, REEL, ROTORS, TILT, TORCH, WINCH, WIND, claw_axis, claw_frames, foot, hip, leg_axis, leg_dir)
from f08_mass import CLAW_P, CLAW_Q
from fahrzeug_kit import X, Y, Z

NAME = "TowDrone"
CATEGORY = "Transport"
DESCRIPTION = ("Transportdrohne 'Fliegender Kran': vier Mantelrotoren an einseitigen Kipplagern, Seilwinde auf dem Ruecken mit Haken im "
               "Seilschacht, Greifer mit vier zweigliedrigen Fingern, Teleskop-Landebeine, Sensorkopf mit Lidern, Klapp-Schweissarm. Pivot = Rumpfmitte.")
SIZE = 2.4
OLD_SIZE = (2.254, 1.620, 2.054)
AO_REACH = 0.16
BUDGET = (27500, 9600, 2200)
PARTS = tuple(f"{n}{i}" for n in ("Rotor", "Gondel", "Landebein", "Teleskop", "Landefuss", "Greifer") for i in range(4)) + (
    "Haken", "Statusleuchte", "Seiltrommel", "Seil", "Pendel", "Sensorkopf", "Blende0", "Blende1", "Werkarm", "Schweissflamme", "Kuehlklappe_L",
    "Kuehlklappe_R", "Rundumlicht", "Antenne0")
ANCHORS = ("Lastpunkt", "Hakenpunkt", "Strahlpunkt", "Schweisspunkt", "Leuchtfeuerpunkt", "Fusspunkt0", "Fusspunkt1", "Fusspunkt2", "Fusspunkt3",
           "Traktorpunkt")


# ------------------------------------------------------------------ assembly
def build(r):
    body = r.part("Rumpf", pivot=(0, 0, 0))
    B.rumpf(r, body)
    for i in range(4):
        g = r.part(f"Gondel{i}", ROTORS[i], body)
        T.nacelle(r, g, i)
        T.rotor(r, r.part(f"Rotor{i}", ROTORS[i], g), i)
    for i in range(4):
        lg = r.part(f"Landebein{i}", hip(i), body)
        T.leg(r, lg, i)
        te = r.part(f"Teleskop{i}", foot(i), lg)
        T.telescope(r, te, i)
        T.footpad(r, r.part(f"Landefuss{i}", foot(i), te), i)
    for k in range(4):
        m, _ = claw_frames(k)
        f = r.part(f"Greifer{k}", m @ CLAW_P, body)
        T.finger(r, f, k)
        T.talon(r, r.part(f"Greifkralle{k}", m @ CLAW_Q, f), k)

    T.drum(r, r.part("Seiltrommel", WINCH, body))
    pend = r.part("Pendel", FAIRLEAD, body)
    T.swivel(r, pend)
    T.cable(r, r.part("Seil", FAIRLEAD, pend))
    T.hook(r, r.part("Haken", HOOK, pend))

    yoke = r.part("Sensorkopf", EYE, body)
    T.fork(r, yoke)
    head = r.part("Sensorauge", EYE, yoke)
    T.eye(r, head)
    T.blade(r, r.part("Blende0", EYE, head), 1)
    T.blade(r, r.part("Blende1", EYE, head), -1)

    arm = r.part("Werkarm", ARM, body)
    T.upper_arm(r, arm)
    fore = r.part("Werkunterarm", ELBOW, arm)
    T.forearm(r, fore)
    T.flame(r, r.part("Schweissflamme", TORCH, fore))

    for s, t in ((-1, "L"), (1, "R")):
        T.flap(r, r.part("Kuehlklappe_" + t, (s * FLAP.x, FLAP.y, FLAP.z), body), s)
    T.beacon(r, r.part("Rundumlicht", BEACON, body))
    T.lamp(r, r.part("Statusleuchte", LAMP, body))
    T.aerial(r, r.part("Antenne0", AERIAL, body))
    T.ventilator(r, r.part("Luefter0", FAN, body))

    motions(r)
    r.anchor("Lastpunkt", CARGO, body)
    r.anchor("Traktorpunkt", (0, -0.230, 0), body)
    r.anchor("Hakenpunkt", HOOK + Vector((0, -0.178, 0)), "Haken")
    r.anchor("Strahlpunkt", EYE + Vector((-0.030, 0, 0.092)), head)
    r.anchor("Schweisspunkt", TORCH + FORE_D * 0.048, "Schweissflamme")
    r.anchor("Leuchtfeuerpunkt", BEACON + Vector((0, 0.035, 0)), "Rundumlicht")
    for i in range(4):
        r.anchor(f"Fusspunkt{i}", foot(i) + Vector((0, -FOOT_H, 0)), f"Landefuss{i}")


# Signals of the drones (all 0..1)
ALWAYS, FLYING, SPEED, CLIMB, LOADED, DOCKED, WORKING = "always", "flying", "speed", "climb", "loaded", "docked", "working"


def r4(v):
    return tuple(round(c, 4) for c in v)


def motions(r):
    def m(part, kind, axis, lo, hi, hint, *rows):
        """rows: (move, amount, signal[, dict(ease, rate, phase, delay, axis)]) for the movement table."""
        r.motion(part, kind, axis, lo, hi, hint, [row[:3] for row in rows])
        for spec, row in zip(r.motions[part]["drive"], rows):
            if len(row) > 3:
                spec.update(row[3])

    for i in range(4):
        turn = 1 if i % 2 == 0 else -1
        m(f"Rotor{i}", "spin", Y, *sorted((0, 1800 * turn)), "rotor, blades pitched for +y on even and -y on odd rotors",
          ("Spin", 360 * turn, ALWAYS), ("Spin", 1080 * turn, FLYING), ("Spin", 360 * turn, CLIMB))
        m(f"Gondel{i}", "turn", X, -8, 26, "nacelle in its tilt bearing, + tips the front edge down: forward with speed",
          ("Turn", TILT, SPEED, dict(ease=2.5)), ("Sway", 1.5, FLYING, dict(rate=0.4, phase=round(i * 0.27, 2))))
    leg = dict(ease=3)
    for i in range(4):
        a = r4(leg_axis(i))
        m(f"Landebein{i}", "turn", a, 0, LEG_FOLD, "landing leg, 0 = folded below the duct, + swings it down; every leg has its own axis (d x -y)",
          ("Turn", LEG_FOLD, DOCKED, leg))
        m(f"Teleskop{i}", "slide", r4(leg_dir(i)), 0, LEG_EXT, "inner leg, runs out along the folded leg (frame of its parent): soles at y -1.200 when docked",
          ("Slide", LEG_EXT, DOCKED, leg))
        m(f"Landefuss{i}", "turn", a, -LEG_FOLD, 0, "foot, turns back by the angle of the leg so it stays level (same ease as the leg)",
          ("Turn", -LEG_FOLD, DOCKED, leg))
    for k in range(4):
        a, p = r4(claw_axis(k)), dict(rate=0.6, phase=round(k * 0.25, 2))
        m(f"Greifer{k}", "turn", a, -7, OPEN_P + 1, "claw finger (0 front, 1 right, 2 rear, 3 left), + closes; at full way it stands round the cargo box "
          "(0.8 x 0.5 x 0.8 m at y -0.55). Docked takes back what Work opens; the tremble stays below the 12 mm between pad and box",
          ("Turn", OPEN_P, LOADED, dict(ease=3)), ("Turn", -5, WORKING), ("Turn", 5, DOCKED), ("Sway", 0.6, FLYING, p))
        m(f"Greifkralle{k}", "turn", a, 0, OPEN_Q, "outer joint of the finger, + hooks the tip below the load, a little later than the finger",
          ("Turn", OPEN_Q, LOADED, dict(ease=2.2)))
    w = lambda d: round(math.degrees(d / DRUM_R))
    m("Seiltrommel", "turn", X, -w(REEL), w(PAYOUT), "winch drum, turns with the cable (radius 0.06 m), - winds up",
      ("Turn", -w(REEL), LOADED, dict(ease=2)), ("Turn", w(PAYOUT), WORKING, dict(ease=2)), ("Turn", -w(PAYOUT), DOCKED, dict(ease=2)))
    m("Pendel", "turn", X, -5, 5, "cable and hook swing from the fairlead in the ceiling of the shaft; nearly still when the hook is up",
      ("Sway", 4, FLYING, dict(rate=0.35)), ("Sway", -3, LOADED, dict(rate=0.35)), ("Sway", 2.5, FLYING, dict(rate=0.27, axis=[0, 0, 1])),
      ("Sway", -2, LOADED, dict(rate=0.27, axis=[0, 0, 1])))
    s = lambda d: round(d / CABLE, 3)
    m("Seil", "scale", Y, round(1 - s(REEL), 3), round(1 + s(PAYOUT), 3), f"cable, pivot = fairlead: scale = 1 - way of the hook / {CABLE:.3f}; same ease as the hook",
      ("Swell", -s(REEL), LOADED, dict(ease=2)), ("Swell", s(PAYOUT), WORKING, dict(ease=2)), ("Swell", -s(PAYOUT), DOCKED, dict(ease=2)))
    m("Haken", "slide", Y, -PAYOUT, REEL, "hook, + reels it up into the shaft, - pays out cable while working; Docked + Work cancel, so it stays above the pad",
      ("Slide", REEL, LOADED, dict(ease=2)), ("Slide", -PAYOUT, WORKING, dict(ease=2)), ("Slide", PAYOUT, DOCKED, dict(ease=2)))
    look = dict(rate=0.12)
    m("Sensorkopf", "turn", Y, -34, 34, "yoke of the head: looks round slowly, ahead at speed, to the torch (+ = right) while working",
      ("Sway", 28, ALWAYS, look), ("Sway", -20, SPEED, look), ("Sway", -22, WORKING, look), ("Turn", 14, WORKING))
    m("Sensorauge", "turn", X, -8, 58, "sensor block, + looks down: at the work, a little at the load", ("Turn", 40, WORKING, dict(ease=3)), ("Turn", 14, LOADED),
      ("Turn", -4, DOCKED, dict(ease=3)), ("Sway", 4, ALWAYS, dict(rate=0.19)))
    m("Blende0", "turn", X, -18, 45, "upper eyelid, + closes: slit when docked, wide open while working", ("Turn", 45, DOCKED, dict(ease=5)), ("Turn", -16, WORKING))
    m("Blende1", "turn", X, -45, 18, "lower eyelid, mirror image of Blende0", ("Turn", -45, DOCKED, dict(ease=5)), ("Turn", 16, WORKING))
    m("Werkarm", "turn", X, 0, ARM_DOWN, "handle of the welding arm, + tips it down", ("Turn", ARM_DOWN, WORKING, dict(ease=3)))
    m("Werkunterarm", "turn", X, -FORE_OUT, 0, "forearm with the torch, - swings it out of the handle, forwards and down", ("Turn", -FORE_OUT, WORKING, dict(ease=2.5)))
    burn = dict(ease=3)
    m("Schweissflamme", "slide", r4(FORE_D), -FLAME_OUT, FLAME_OUT, "torch flame (frame of the folded forearm): in the nozzle at rest, in front of its mouth while "
      "welding, flickers; Docked keeps it in for the courier on its pad",
      ("Slide", FLAME_OUT, WORKING, burn), ("Slide", -FLAME_OUT, DOCKED, burn), ("Swell", 0.5, WORKING, burn), ("Swell", -0.5, DOCKED, burn),
      ("Pulse", 0.22, WORKING, dict(ease=3, rate=9)), ("Pulse", 0.14, WORKING, dict(ease=3, rate=14.3)))
    for t, q in (("R", -1), ("L", 1)):
        m("Kuehlklappe_" + t, "turn", Y, *sorted((0, q * 40)), "cooling flap, opens its rear edge outwards under load, work and speed",
          ("Turn", q * 16, LOADED), ("Turn", q * 14, WORKING), ("Turn", q * 10, SPEED), ("Sway", q * 1.5, SPEED, dict(rate=3)))
    m("Rundumlicht", "spin", Y, 0, 540, "rotating beacon with two lenses: in flight and on the pad", ("Spin", 270, FLYING), ("Spin", 270, DOCKED), ("Spin", 180, LOADED))
    m("Luefter0", "spin", Z, 0, 1500, "fan of the power cells, faster under load and work", ("Spin", 240, ALWAYS), ("Spin", 540, LOADED), ("Spin", 540, WORKING))
    m("Antenne0", "turn", X, -18, 8, "whip aerial, - bends it back with speed", ("Turn", -13, SPEED), ("Sway", 3, FLYING, dict(rate=1.7)))


# ------------------------------------------------------------------ poses, checks
_FOUR = range(4)
_FLY = {**{f"Gondel{i}": TILT for i in _FOUR}, **{f"Rotor{i}": 17 for i in _FOUR}, "Antenne0": -13}
_SHUT = {**{f"Greifer{k}": OPEN_P for k in _FOUR}, **{f"Greifkralle{k}": OPEN_Q for k in _FOUR}}
_UP = dict(slides={"Haken": (0, REEL, 0)}, scales={"Seil": (1 - REEL / CABLE,) * 3})
_LEGS = {**{f"Landebein{i}": LEG_FOLD for i in _FOUR}, **{f"Landefuss{i}": -LEG_FOLD for i in _FOUR}}
_OUT = {f"Teleskop{i}": tuple(leg_dir(i) * LEG_EXT) for i in _FOUR}
_WELD = {"Werkarm": ARM_DOWN, "Werkunterarm": -FORE_OUT, "Sensorkopf": 16, "Sensorauge": 42, "Blende0": -16, "Blende1": 16, "Kuehlklappe_R": -14, "Kuehlklappe_L": 14}
_BURN = dict(slides={"Schweissflamme": tuple(FORE_D * FLAME_OUT)}, scales={"Schweissflamme": (1.6,) * 3})
_LOW = dict(slides={"Haken": (0, -PAYOUT, 0)}, scales={"Seil": (1 + PAYOUT / CABLE,) * 3})
POSES = {
    "ruhe": dict(),
    "flug": dict(turns={**_FLY, "Pendel": 4, "Sensorkopf": 8}),
    "beladen": dict(turns={**_FLY, **_SHUT, "Seiltrommel": -WIND, "Kuehlklappe_R": -28, "Kuehlklappe_L": 28, "Sensorauge": 14}, slides=_UP["slides"], scales=_UP["scales"]),
    "gelandet": dict(turns={**_LEGS, "Blende0": 45, "Blende1": -45}, slides={**_OUT, "Haken": (0, PAYOUT, 0)}, scales={"Seil": (1 - PAYOUT / CABLE,) * 3}),
    "kurier": dict(turns={**_LEGS, **_SHUT, "Werkarm": ARM_DOWN, "Werkunterarm": -FORE_OUT, "Blende0": 29, "Blende1": -29, "Sensorauge": 50, "Sensorkopf": 14,
                          "Kuehlklappe_R": -30, "Kuehlklappe_L": 30}, slides={**_OUT, **_UP["slides"]}, scales=_UP["scales"]),
    "arbeit": dict(turns={**_WELD, **{f"Greifer{k}": -5 for k in _FOUR}}, slides={**_BURN["slides"], **_LOW["slides"]}, scales={**_BURN["scales"], **_LOW["scales"]}),
    # everything at once: legs away, claw shut, arm out, nacelles tipped, head turned to either side
    "alles_r": dict(turns={**_FLY, **_SHUT, **_WELD, "Sensorkopf": 34, "Kuehlklappe_R": -40, "Kuehlklappe_L": 40, "Pendel": 1}, slides={**_BURN["slides"], **_UP["slides"]},
                    scales={**_BURN["scales"], **_UP["scales"]}),
    "alles_l": dict(turns={**_FLY, **_SHUT, **_WELD, "Sensorkopf": -34, "Sensorauge": 58, "Blende0": 45, "Blende1": -45, "Pendel": -1},
                    slides={**_BURN["slides"], **_UP["slides"]}, scales={**_BURN["scales"], **_UP["scales"]}),
}
CLEAR = ()                                              # AUDIT_GROUPS checks every pair of parts in these poses
AUDIT_GROUPS = (
    {"name": "Betriebslagen", "poses": ("flug", "beladen", "gelandet", "kurier", "arbeit", "alles_r", "alles_l")},
    {"name": "Fahrwerk", "parts": tuple(f"{n}{i}" for n in ("Landebein", "Teleskop", "Landefuss") for i in _FOUR)},
    {"name": "Greifer", "parts": tuple(f"{n}{k}" for n in ("Greifer", "Greifkralle") for k in _FOUR)},
    {"name": "Schweissarm", "parts": ("Werkarm", "Werkunterarm")},
    {"name": "Kopf", "parts": ("Sensorkopf", "Sensorauge", "Blende0", "Blende1")},
    {"name": "Winde", "poses": tuple(dict(name=f"Haken {d:+.2f}", turns={"Pendel": t}, slides={"Haken": (0, d, 0)}, scales={"Seil": (1 - d / CABLE,) * 3})
                                     for d, t in ((-PAYOUT, 5), (PAYOUT, -5), (0.40, 5), (0.60, -5), (0.75, 5), (0.85, 4), (REEL, 5), (REEL, -5)))},
)
AUDIT_ALLOW = (
    ("motion", "Seil", "Haken", None, 0, "cable and hook are always driven together (group Winde); moved alone the cable runs past its hook"),
    ("motion", "Haken", "Seil", None, 0, "the same pair from the other side: the hook moves alone here, in the game the cable shortens along"),
)

# Preview only: the origin is the body centre, so every picture lifts the body over the studio floor.
LIFT = 1.45
for _n, _p in POSES.items():
    _p["slides"] = {**_p.get("slides", {}), "Rumpf": (0, 1.2 if _n in ("gelandet", "kurier") else LIFT, 0)}
MID = (0, LIFT - 0.32, 0)
SHOTS = (
    ("vorne", dict(target=MID, yaw=212, pitch=16, distance=4.3, pose="ruhe")),
    ("vorne_links", dict(target=MID, yaw=148, pitch=14, distance=4.3, pose="ruhe")),
    ("seite", dict(target=MID, yaw=-90, pitch=2, distance=4.3, pose="ruhe")),
    ("hinten", dict(target=MID, yaw=35, pitch=20, distance=4.3, pose="ruhe")),
    ("oben", dict(target=(0, LIFT, 0.001), yaw=0.01, pitch=89, distance=4.0, pose="ruhe")),
    ("unten", dict(target=(0, LIFT - 0.2, 0), eye=(1.5, 0.10, 2.0), fov=42, pose="ruhe")),
    ("flug", dict(target=MID, yaw=236, pitch=4, distance=4.3, pose="flug")),
    ("beladen", dict(target=MID, yaw=146, pitch=8, distance=4.3, pose="beladen")),
    ("gelandet", dict(target=(0, 0.85, 0), yaw=212, pitch=10, distance=4.5, pose="gelandet")),
    ("kurier", dict(target=(0, 0.85, 0), yaw=28, pitch=8, distance=4.5, pose="kurier")),
    ("arbeit", dict(target=(0, LIFT - 0.2, 0.25), yaw=222, pitch=6, distance=3.2, pose="arbeit")),
    ("kopf", dict(target=(0.04, LIFT + 0.05, 0.40), yaw=212, pitch=12, distance=1.5, pose="ruhe")),
    ("winde", dict(target=(0, LIFT + 0.18, -0.10), yaw=128, pitch=26, distance=1.9, pose="ruhe")),
    ("gondel", dict(target=(0.72, LIFT + 0.08, 0.66), yaw=230, pitch=24, distance=1.7, pose="flug")),
    ("lod1", dict(target=MID, yaw=212, pitch=16, distance=4.3, level=1, pose="ruhe")),
    ("lod2", dict(target=MID, yaw=212, pitch=16, distance=4.3, level=2, pose="ruhe")),
    ("lod2_beladen", dict(target=MID, yaw=146, pitch=8, distance=4.3, level=2, pose="beladen")),
)
# Numbers the game may need besides the movement table
RIG = {"rotors": 4, "rotorCentres": [[round(c, 3) for c in v] for v in ROTORS], "cargoCentre": [round(c, 3) for c in CARGO], "cargoBox": [0.8, 0.5, 0.8],
       "hookReel": REEL, "hookPayout": PAYOUT, "cableLength": round(CABLE, 3), "drumRadius": 0.060, "legFold": LEG_FOLD, "legTravel": LEG_EXT, "footDockedY": -1.20,
       "dockHover": 1.2, "clawClose": [OPEN_P, OPEN_Q], "nacelleTilt": TILT}
