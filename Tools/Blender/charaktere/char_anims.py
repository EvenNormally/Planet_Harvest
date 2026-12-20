"""Animation definitions shared by all four miners (each FBX bakes them on its own skeleton).

Pose values are degrees in the bone's local frame (char_kit.build_rig): +X pitches a bone forward (legs and arms
swing forward, spine and head lean forward; a knee bends with -X, an elbow with +X, a foot lifts its toe with +X);
Z rolls sideways (arms and legs: -Z moves the right limb out, +Z the left one); Y twists (+Y turns to the left).
"Root@" is a Unity-space offset of the whole figure (bob, crouch).

Clip contract (Assets/_Game/Characters/CharacterAnimatorBuilder.cs, Editor): base layer Idle, Walk, Run, WalkBack,
StrafeLeft, StrafeRight, JumpUp, Fall, Land, Cheer, Swim, SwimTread, Ride; upper-body layer Hold, Drill, Switch,
Interact, Deliver, Wave.
"""
import math

TAU = 2 * math.pi


# Movement character per build: bounce (vertical bob), swing (arm/leg amplitude), lean (forward lean), stomp (heavy
# landing dip), pace (frames per walk cycle). Steady Orange, light Blue, heavy Yellow, nimble Green.
STYLES = {
    "steady": dict(bounce=1.0, swing=1.0, lean=0.0, stomp=0.0, pace=20, out=0.0),
    "light": dict(bounce=1.3, swing=1.1, lean=-1.0, stomp=0.0, pace=19, out=0.0),
    "heavy": dict(bounce=0.7, swing=0.85, lean=2.0, stomp=1.0, pace=23, out=5.0),
    "nimble": dict(bounce=1.1, swing=1.05, lean=4.0, stomp=0.0, pace=18, out=-1.0),
}


def style(P):
    return STYLES[P.get("STYLE", "steady")]


def side_out(side, deg):
    """Abduction of a limb on `side` (+1 right, -1 left) by deg (positive = away from the body)."""
    return -side * deg


class Pose(dict):
    def add(self, bone, x=0.0, y=0.0, z=0.0):
        a = self.get(bone, (0.0, 0.0, 0.0))
        self[bone] = (a[0] + x, a[1] + y, a[2] + z)
        return self

    def root(self, dy=0.0, dz=0.0, dx=0.0):
        a = self.get("Root@", (0.0, 0.0, 0.0))
        self["Root@"] = (a[0] + dx, a[1] + dy, a[2] + dz)
        return self


def lerp(a, b, t):
    return a + (b - a) * t


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    """Blend of two poses."""
    out = Pose()
    for k in set(a) | set(b):
        va, vb = a.get(k, (0, 0, 0)), b.get(k, (0, 0, 0))
        out[k] = tuple(lerp(va[i], vb[i], t) for i in range(3))
    return out


def base(P):
    """Relaxed stance on top of the modelling pose: arms a little in and forward, slight knee bend."""
    out = P.get("ARM_OUT", 0.0)
    p = Pose()
    for side, s in (("L", -1), ("R", 1)):
        p.add("UpperArm_" + side, 4, 0, side_out(s, out + 2))
        p.add("LowerArm_" + side, 10)
        p.add("Hand_" + side, 0, s * 8, 0)
        p.add("UpperLeg_" + side, 3)
        p.add("LowerLeg_" + side, -5)
        p.add("Foot_" + side, 2)
    p.add("Spine", 1)
    return p


def hold_upper(P, p=None):
    """Tool held in front with the right hand, the left hand steadies it."""
    p = p if p is not None else Pose()
    out = P.get("ARM_OUT", 0.0)
    p.add("UpperArm_R", 38, -8, side_out(1, out + 8))
    p.add("LowerArm_R", 66, 6, 0)
    p.add("Hand_R", -12, 0, 0)
    p.add("UpperArm_L", 40, 8, side_out(-1, out + 15))
    p.add("LowerArm_L", 70, -10, 0)
    p.add("Hand_L", -6, -20, 0)
    p.add("Chest", 3)
    return p


def HOLD_POSE(P):
    return hold_upper(P, base(P))


# ------------------------------------------------------------------ locomotion
def walk(P, t, amp=1.0, back=False):
    ph = TAU * (1 - t if back else t)
    st = style(P)
    p = base(P)
    p.add("Spine", st["lean"] * 0.5)
    for side, s, off in (("R", 1, 0.0), ("L", -1, math.pi)):
        q = ph + off
        swing = math.sin(q)
        p.add("UpperLeg_" + side, 26 * amp * swing)
        p.add("LowerLeg_" + side, -(4 + 44 * amp * max(0.0, math.cos(q)) ** 1.4))
        p.add("Foot_" + side, 9 * amp * swing)
        p.add("UpperArm_" + side, -20 * amp * st["swing"] * swing, 0, side_out(s, st["out"]))
        p.add("LowerArm_" + side, 8 + 10 * amp * max(0.0, -swing))
    p.add("Hips", 0, 6 * amp * math.sin(ph), (2.5 + 2.0 * st["stomp"]) * amp * math.cos(ph))
    p.add("Chest", 0, -8 * amp * math.sin(ph), -1.5 * amp * math.cos(ph))
    p.add("Spine", -3 if back else 4 * amp)
    p.add("Head", -2 * amp, 3 * amp * math.sin(ph))
    p.add("BackpackSocket", 2.5 * amp * math.cos(2 * ph))
    # bob: highest over the planted foot; the heavy build sinks a little more into each step
    p.root(st["bounce"] * 0.032 * amp * abs(math.cos(ph)) - 0.022 * amp - st["stomp"] * 0.012 * amp * abs(math.sin(ph)) ** 6)
    return p


def run(P, t):
    ph = TAU * t
    st = style(P)
    p = base(P)
    p.add("Spine", st["lean"])
    for side, s, off in (("R", 1, 0.0), ("L", -1, math.pi)):
        q = ph + off
        swing = math.sin(q)
        p.add("UpperLeg_" + side, 40 * swing + 8)
        p.add("LowerLeg_" + side, -(14 + 78 * max(0.0, math.cos(q)) ** 1.2))
        p.add("Foot_" + side, 14 * swing)
        p.add("UpperArm_" + side, -38 * swing + 6, 0, side_out(s, 4))
        p.add("LowerArm_" + side, 62 + 14 * swing)
    p.add("Hips", 0, 9 * math.sin(ph), 3 * math.cos(ph))
    p.add("Spine", 9)
    p.add("Chest", 4, -12 * math.sin(ph))
    p.add("Head", -8)
    p.add("BackpackSocket", -3 + 5 * math.cos(2 * ph))
    p.root(st["bounce"] * 0.07 * abs(math.cos(ph)) - 0.05)
    return p


def strafe(P, t, direction):
    """direction +1 = to the right (+x), -1 = to the left."""
    ph = TAU * t
    p = base(P)
    lead = "R" if direction > 0 else "L"
    trail = "L" if direction > 0 else "R"
    sl, st = (1, -1) if direction > 0 else (-1, 1)
    a = math.sin(ph)
    p.add("UpperLeg_" + lead, 6 * max(0, a), 0, side_out(sl, 14 * max(0.0, a)))
    p.add("LowerLeg_" + lead, -30 * max(0.0, a))
    p.add("UpperLeg_" + trail, 6 * max(0, -a), 0, side_out(st, 5 * max(0.0, -a)))
    p.add("LowerLeg_" + trail, -30 * max(0.0, -a))
    p.add("Hips", 0, 0, -direction * 4 * a)
    p.add("Spine", 3, 0, direction * 3)
    p.add("Chest", 0, 0, direction * 2 * a)
    for side, s in (("L", -1), ("R", 1)):
        p.add("UpperArm_" + side, 6, 0, side_out(s, 6 + 6 * s * direction * a))
        p.add("LowerArm_" + side, 18)
    p.add("BackpackSocket", 0, 0, -direction * 3 * a)
    p.root(0.03 * abs(math.cos(ph)) - 0.02)
    return p


def bump(t, a, b):
    """0 outside [a, b], a smooth hump of height 1 inside."""
    if t <= a or t >= b:
        return 0.0
    return math.sin(math.pi * (t - a) / (b - a)) ** 2


def idle(P, t):
    """Ten seconds: five breaths, a look round (left, then right), a weight shift to the right foot and back, a short
    shoulder roll with a glance at the pack gauge. Every event fades to zero at both ends, so the loop is seamless."""
    st = style(P)
    ph = TAU * t * 5
    p = base(P)
    breath = math.sin(ph)
    p.add("Chest", 1.8 * breath)
    p.add("Spine", 0.6 * breath + st["lean"] * 0.4)
    p.add("Head", -1.2 * breath)
    for side, s in (("L", -1), ("R", 1)):
        p.add("UpperArm_" + side, 1.5 * breath, 0, side_out(s, 1.5 * breath))
        p.add("LowerArm_" + side, 2 * breath)
    p.add("BackpackSocket", 0.8 * breath)
    p.root(0.008 * breath)
    # look round
    left, right = bump(t, 0.12, 0.30), bump(t, 0.28, 0.46)
    p.add("Head", -4 * (left + right), 38 * left - 38 * right, 4 * left - 4 * right)
    p.add("Chest", 0, 10 * left - 10 * right)
    # weight onto the right foot: hips slide and tilt, the free knee bends
    shift = bump(t, 0.50, 0.78)
    p.add("Hips", 0, -4 * shift, -4.5 * shift)
    p.add("Spine", 0, 0, 3 * shift)
    p.add("UpperLeg_L", 6 * shift, 0, 4.5 * shift)
    p.add("LowerLeg_L", -14 * shift)
    p.add("Foot_L", 6 * shift)
    p.add("UpperLeg_R", 0, 0, 4.5 * shift)
    p.root(-0.012 * shift, 0, 0.03 * shift)
    # shoulder roll, then a glance down at the pack gauge on the strap
    roll = bump(t, 0.80, 0.97)
    for side, s in (("L", -1), ("R", 1)):
        p.add("Shoulder_" + side, -6 * roll * math.sin(TAU * (t - 0.80) / 0.17))
        p.add("Shoulder_" + side, 0, 0, side_out(s, -5 * roll))
    p.add("Head", 14 * bump(t, 0.84, 0.99), -8 * bump(t, 0.84, 0.99))
    p.add("BackpackSocket", 2.5 * roll)
    return p


def jump_up(P, t):
    crouch = Pose(base(P))
    for side, s in (("L", -1), ("R", 1)):
        crouch.add("UpperLeg_" + side, 32, 0, side_out(s, 5))
        crouch.add("LowerLeg_" + side, -58)
        crouch.add("Foot_" + side, 22)
        crouch.add("UpperArm_" + side, -32, 0, side_out(s, 6))
        crouch.add("LowerArm_" + side, 25)
    crouch.add("Spine", 18).add("Chest", 6).add("Head", -14)
    crouch.root(-0.14)
    up = Pose(base(P))
    for side, s in (("L", -1), ("R", 1)):
        up.add("UpperLeg_" + side, 12 if side == "R" else -4)
        up.add("LowerLeg_" + side, -22 if side == "R" else -8)
        up.add("Foot_" + side, -18)
        up.add("UpperArm_" + side, 48, 0, side_out(s, 48))
        up.add("LowerArm_" + side, 30)
    up.add("Spine", -4).add("Head", 6)
    up.add("BackpackSocket", -6)
    return mix(crouch, up, smooth(t * 1.4))


def fall(P, t):
    ph = TAU * t
    p = base(P)
    p.add("UpperLeg_R", 26 + 6 * math.sin(ph)).add("LowerLeg_R", -50 - 6 * math.sin(ph))
    p.add("UpperLeg_L", 8 - 6 * math.sin(ph)).add("LowerLeg_L", -28 + 6 * math.sin(ph))
    for side, s in (("L", -1), ("R", 1)):
        p.add("UpperArm_" + side, 25 + 8 * math.sin(ph + s), 0, side_out(s, 52 + 8 * math.sin(ph * 2 + s)))
        p.add("LowerArm_" + side, 35)
        p.add("Foot_" + side, -14)
    p.add("Spine", -4).add("Head", 10)
    p.add("BackpackSocket", 4 * math.sin(ph * 2))
    return p


def land(P, t):
    squash = Pose(base(P))
    for side, s in (("L", -1), ("R", 1)):
        squash.add("UpperLeg_" + side, 44, 0, side_out(s, 6))
        squash.add("LowerLeg_" + side, -72)
        squash.add("Foot_" + side, 28)
        squash.add("UpperArm_" + side, 28, 0, side_out(s, 22))
        squash.add("LowerArm_" + side, 30)
    squash.add("Spine", 22).add("Chest", 6).add("Head", -18)
    squash.add("BackpackSocket", 8)
    squash.root(-0.2)
    k = smooth((t - 0.15) / 0.85)
    return mix(squash, idle(P, 0), k)


def cheer(P, t):
    ph = TAU * t
    p = base(P)
    pump = 0.5 + 0.5 * math.sin(ph * 2)
    for side, s in (("L", -1), ("R", 1)):
        p.add("UpperArm_" + side, 30, 0, side_out(s, 120 - 10 * pump))
        p.add("LowerArm_" + side, 4 + 14 * pump)
        p.add("LowerLeg_" + side, -12 * pump)
        p.add("UpperLeg_" + side, 6 * pump)
    p.add("Head", -12).add("Chest", -4)
    p.add("BackpackSocket", -4 * pump)
    p.root(0.09 * max(0.0, math.sin(ph * 2)))
    return p


# ------------------------------------------------------------------ upper body (masked layer)
def hold(P, t):
    ph = TAU * t
    p = hold_upper(P, base(P))
    p.add("Chest", 1.2 * math.sin(ph))
    p.add("UpperArm_R", 1.5 * math.sin(ph))
    p.add("UpperArm_L", 1.5 * math.sin(ph + 0.4))
    return p


def drill(P, t):
    ph = TAU * t
    p = hold_upper(P, base(P))
    shake = math.sin(ph * 3)
    p.add("Spine", 6 + 1.0 * shake).add("Chest", 4 + 1.5 * math.sin(ph * 3 + 1))
    p.add("UpperArm_R", 4 + 2.5 * shake).add("LowerArm_R", -4 + 3 * math.sin(ph * 3 + 0.5))
    p.add("UpperArm_L", 4 + 2 * shake).add("LowerArm_L", -2 + 2 * math.sin(ph * 3 + 1.2))
    p.add("Head", -3 + 1.5 * shake)
    p.add("BackpackSocket", 1.5 * shake)
    return p


def switch(P, t):
    held = hold_upper(P, base(P))
    down = Pose(base(P))
    down.add("UpperArm_R", -8, 0, side_out(1, 4)).add("LowerArm_R", 30).add("Hand_R", 0, 30)
    down.add("UpperArm_L", 20).add("LowerArm_L", 40)
    down.add("Head", 18).add("Chest", 6)
    k = smooth(t / 0.4) if t < 0.5 else 1 - smooth((t - 0.6) / 0.4)
    return mix(held, down, k)


def interact(P, t):
    held = hold_upper(P, base(P))
    reach = Pose(base(P))
    reach.add("UpperArm_R", 74, 0, side_out(1, 10 + 3.5 * P.get("ARM_OUT", 0.0))).add("LowerArm_R", 12).add("Hand_R", -10)
    reach.add("UpperArm_L", 10).add("LowerArm_L", 20)
    reach.add("Chest", 6).add("Spine", 4).add("Head", 6)
    k = smooth(t / 0.35) if t < 0.55 else 1 - smooth((t - 0.6) / 0.4)
    return mix(held, reach, k)


def deliver(P, t):
    """Unloading: lean in, reach back to the pack, sweep both arms forward (the ore goes up the beam)."""
    rest = hold_upper(P, base(P))
    back = Pose(base(P))
    for side, s in (("L", -1), ("R", 1)):
        back.add("UpperArm_" + side, -42, 0, side_out(s, 18)).add("LowerArm_" + side, 50)
    back.add("Chest", -6).add("Spine", 8).add("Head", -6)
    throw = Pose(base(P))
    for side, s in (("L", -1), ("R", 1)):
        throw.add("UpperArm_" + side, 70, 0, side_out(s, 34)).add("LowerArm_" + side, 10).add("Hand_" + side, -20)
    throw.add("Chest", 10).add("Spine", 8).add("Head", -4)
    throw.add("BackpackSocket", 6)
    if t < 0.3:
        return mix(rest, back, smooth(t / 0.3))
    if t < 0.6:
        return mix(back, throw, smooth((t - 0.3) / 0.3))
    return mix(throw, rest, smooth((t - 0.6) / 0.4))


# ------------------------------------------------------------------ water and vehicles
def swim(P, t):
    """Breaststroke at the surface: body tipped forward, head up, arms reach and sweep, legs flutter."""
    ph = TAU * t
    p = base(P)
    p.add("Hips", 62).add("Spine", 6).add("Chest", -4).add("Neck", -20).add("Head", -42)
    # arms: reach forward (t 0 .. 0.35), sweep out and back (0.35 .. 0.7), tuck and recover (0.7 .. 1)
    reach = Pose()
    sweep = Pose()
    tuck = Pose()
    for side, s in (("L", -1), ("R", 1)):
        # with the arm pitched forward, its own Y axis spreads it sideways (Z would only roll it)
        # raised past the horizontal, abduction about the front axis turns round: -side_out spreads the reach
        reach.add("UpperArm_" + side, 145, -side_out(s, 42), -side_out(s, 26)).add("LowerArm_" + side, 8)
        sweep.add("UpperArm_" + side, 70, -side_out(s, 62), side_out(s, 20)).add("LowerArm_" + side, 24)
        tuck.add("UpperArm_" + side, 52, -side_out(s, 40), side_out(s, 14)).add("LowerArm_" + side, 64)
    if t < 0.35:
        arms = mix(tuck, reach, smooth(t / 0.35))
    elif t < 0.7:
        arms = mix(reach, sweep, smooth((t - 0.35) / 0.35))
    else:
        arms = mix(sweep, tuck, smooth((t - 0.7) / 0.3))
    for k, v in arms.items():
        p.add(k, *v)
    for side, off in (("R", 0.0), ("L", math.pi)):
        kick = math.sin(ph * 2 + off)
        p.add("UpperLeg_" + side, -6 + 16 * kick, 0, side_out(1 if side == "R" else -1, 4))
        p.add("LowerLeg_" + side, -(18 + 16 * max(0.0, -kick)))
        p.add("Foot_" + side, -30)
    p.add("BackpackSocket", 3 * math.sin(ph))
    p.root(-0.22 + 0.03 * math.sin(ph))
    return p


def tread(P, t):
    """Treading water: upright, legs pedal, hands scull at the sides."""
    ph = TAU * t
    p = base(P)
    p.add("Hips", 10).add("Head", -8)
    for side, s, off in (("R", 1, 0.0), ("L", -1, math.pi)):
        q = ph + off
        p.add("UpperLeg_" + side, 22 + 18 * math.sin(q), 0, side_out(s, 6))
        p.add("LowerLeg_" + side, -(40 + 26 * max(0.0, math.cos(q))))
        p.add("Foot_" + side, -12)
        p.add("UpperArm_" + side, 24, 0, side_out(s, 52 + 6 * math.sin(ph * 2 + s)))
        p.add("LowerArm_" + side, 46)
        p.add("Hand_" + side, 0, s * 25 * math.sin(ph * 2), 0)
    p.add("BackpackSocket", 1.5 * math.sin(ph))
    p.root(-0.2 + 0.035 * math.sin(ph * 2))
    return p


def ride(P, t):
    """Kneeling on a vehicle (seat anchor or roof) with both hands on the rail in front; the rider rocks with the
    machine. Shins lie flat behind the knees, so nothing sinks into a roof."""
    ph = TAU * t
    p = base(P)
    for side, s in (("L", -1), ("R", 1)):
        p.add("UpperLeg_" + side, 6, 0, side_out(s, 8))
        p.add("LowerLeg_" + side, -96)
        p.add("Foot_" + side, 24)
        p.add("UpperArm_" + side, 44, 0, side_out(s, 12))
        p.add("LowerArm_" + side, 42)
        p.add("Hand_" + side, -14)
    p.add("Spine", 9 + 1.5 * math.sin(ph)).add("Chest", 2).add("Head", -10 + 2 * math.sin(ph + 0.6))
    p.add("Hips", 0, 0, 1.5 * math.sin(ph * 0.5))
    p.add("BackpackSocket", 1.5 * math.sin(ph * 2))
    p.root(-0.30 + 0.012 * math.sin(ph * 2))
    return p


def wave(P, t):
    """Greeting: the right arm comes up and waves three times, the head tilts, the left hand rests."""
    rest = base(P)
    up = Pose(base(P))
    up.add("UpperArm_R", 30, 0, side_out(1, 116)).add("LowerArm_R", 12)
    up.add("Head", -4, 6, -8).add("Chest", 0, 4, -3).add("Spine", 0, 0, -2)
    k = smooth(t / 0.18) if t < 0.5 else 1 - smooth((t - 0.8) / 0.2)
    p = mix(rest, up, k)
    if 0.12 < t < 0.85:
        w = math.sin(TAU * 3 * (t - 0.12) / 0.73)
        p.add("UpperArm_R", 0, 0, side_out(1, 9 * w * k)).add("LowerArm_R", 10 * w * k).add("Hand_R", 0, 0, 14 * w * k)
    return p


def clips(P):
    """(name, frames, loop, function(t))."""
    return [
        ("Idle", 240, True, lambda t: idle(P, t)),
        ("Walk", style(P)["pace"], True, lambda t: walk(P, t)),
        ("Run", round(style(P)["pace"] * 0.8), True, lambda t: run(P, t)),
        ("WalkBack", style(P)["pace"] + 2, True, lambda t: walk(P, t, 0.8, back=True)),
        ("StrafeLeft", 20, True, lambda t: strafe(P, t, -1)),
        ("StrafeRight", 20, True, lambda t: strafe(P, t, 1)),
        ("JumpUp", 10, False, lambda t: jump_up(P, t)),
        ("Fall", 24, True, lambda t: fall(P, t)),
        ("Land", 12, False, lambda t: land(P, t)),
        ("Cheer", 24, True, lambda t: cheer(P, t)),
        ("Hold", 48, True, lambda t: hold(P, t)),
        ("Drill", 12, True, lambda t: drill(P, t)),
        ("Switch", 16, False, lambda t: switch(P, t)),
        ("Interact", 16, False, lambda t: interact(P, t)),
        ("Deliver", 24, False, lambda t: deliver(P, t)),
        ("Swim", 30, True, lambda t: swim(P, t)),
        ("SwimTread", 40, True, lambda t: tread(P, t)),
        ("Ride", 48, True, lambda t: ride(P, t)),
        ("Wave", 40, False, lambda t: wave(P, t)),
    ]
