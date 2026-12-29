"""Animation definitions shared by all four miners (each FBX bakes them on its own skeleton).

Pose values are degrees in the bone's local frame (char_kit.build_rig): +X pitches a bone forward (legs and arms
swing forward, spine and head lean forward; a knee bends with -X, an elbow with +X, a foot lifts its toe with +X);
Z rolls sideways (arms and legs: -Z moves the right limb out, +Z the left one; spine: +Z leans to the right); Y twists
(+Y turns to the left). "Root@" is a Unity-space offset of the whole figure (bob, crouch).

Legs are never posed by hand where the figure stands or walks: char_gait.py places the feet on the ground and solves the
joints. Every ground gait starts with the touchdown of the left foot, so the clips blend in phase.

Clip contract (Assets/_Game/Editor/CharacterAssetBuilder.cs): base layer Idle, Stroll, Walk, Run, WalkBack, StrafeLeft,
StrafeRight, JumpUp, Fall, Land, Cheer, Swim, SwimTread, Ride; upper-body layer (chest, neck, head, arms) Hold, Drill,
Switch, Interact, Deliver, Wave. Emotes and seats: whole body Dance, SitGround, SitSeat (loops); upper body Clap, Point,
Shrug, HighFive (once, from and back to the relaxed stance of Wave; pelvis and legs stay in it). On rock: whole body
Climb, ClimbHang (loops). Speeds, strides and the
frames of a hit: KIT_READY.md.

Hands that meet or rest on something are placed like the feet: Skeleton.solve_arm() bends the arm to a target.
"""
import math

from mathutils import Matrix, Vector

import char_gait as G

TAU = 2 * math.pi
FPS = 24

# Movement character per build: bounce (vertical bob), swing (arm amplitude), lean (forward lean, degrees), sway (pelvis
# towards the standing foot, metres), twist (pelvis and chest), out (arms further from the body), lag (pack), frames per
# cycle and frames a foot stands. Steady Orange, light Blue, heavy Yellow, nimble Green.
STYLES = {
    "steady": dict(bounce=1.0, swing=1.0, lean=0.0, sway=0.020, twist=1.0, out=0.0, lag=1.0,
                   stroll=(20, 12), walk=(14, 4), run=(12, 2), back=(14, 5), strafe=(10, 3)),
    "light": dict(bounce=1.15, swing=1.1, lean=-1.0, sway=0.016, twist=1.1, out=0.0, lag=0.8,
                  stroll=(20, 12), walk=(14, 4), run=(12, 2), back=(14, 5), strafe=(10, 3)),
    "heavy": dict(bounce=0.8, swing=0.8, lean=2.0, sway=0.034, twist=0.8, out=5.0, lag=1.4,
                  stroll=(22, 13), walk=(14, 4), run=(12, 2), back=(14, 5), strafe=(10, 3)),
    "nimble": dict(bounce=1.05, swing=1.05, lean=2.5, sway=0.014, twist=1.15, out=-1.0, lag=0.7,
                   stroll=(18, 11), walk=(12, 4), run=(10, 2), back=(12, 4), strafe=(10, 3)),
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


def grips(p, right, left=None):
    """How far the hands close: 0 open .. 1 fist (char_kit.apply_pose)."""
    p["Grip_R"] = (right, 0, 0)
    p["Grip_L"] = (right if left is None else left, 0, 0)
    return p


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
    """Relaxed upper body on top of the modelling pose: arms a little in and forward. Legs: see stand()."""
    out = P.get("ARM_OUT", 0.0) + 5
    p = Pose()
    for side, s in (("L", -1), ("R", 1)):
        p.add("UpperArm_" + side, 4, 0, side_out(s, out + 2))
        p.add("LowerArm_" + side, 10)
        p.add("Hand_" + side, 0, s * 8, 0)
        p["Grip_" + side] = (0.30, 0, 0)
    p.add("Spine", 1)
    return p


#: standing feet: a touch wider than the hips, toes slightly out
STANCE = {"L": dict(x=-0.012, yaw=5.0), "R": dict(x=0.012, yaw=-5.0)}


def stand(B, p, feet=None):
    """Plants both feet of the pose p; feet: side -> changes to the relaxed stance (metres, degrees)."""
    p.root(-0.012)
    placed = {side: dict(STANCE[side]) for side in STANCE}
    for side, f in (feet or {}).items():
        for k, v in f.items():
            placed[side][k] = placed[side].get(k, 0.0) + v
    return B.plant(p, placed)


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
    return grips(p, 0.95, 0.65)


def HOLD_POSE(P):
    return hold_upper(P, base(P))


# ------------------------------------------------------------------ locomotion
def carriage(P, gait_phase, lean, yaw, roll, chest, arm, elbow, pump, lag, out=0.0, hips_pitch=0.0, turn=0.0):
    """Upper body of a gait: t -> pose. gait_phase = middle of the left stance (cycle time). Pelvis turns with the swinging
    leg, the spine takes that back, chest and arms swing against the legs, the head stays level and looks ahead."""
    st = style(P)

    def pose(t):
        ph = TAU * (t - gait_phase)
        stand_l, left_fwd = math.cos(ph), -math.sin(ph)
        late = -math.sin(ph - 0.35)
        p = base(P)
        a, c, r = yaw * st["twist"], chest * st["twist"], roll
        p.add("Hips", hips_pitch, -a * left_fwd + turn, r * stand_l)
        p.add("Spine", lean + st["lean"] - hips_pitch, (a + c * 0.5) * left_fwd - turn, -r * 1.1 * stand_l)
        p.add("Chest", lean * 0.15 + 1.2 * math.cos(2 * ph - 0.8), c * 0.5 * late)
        p.add("Head", -(lean + st["lean"]) * 0.8 - 1.2 * math.cos(2 * ph - 1.2), -c * 0.9 * left_fwd, r * 0.1 * stand_l)
        for side, s in (("L", -1), ("R", 1)):
            fwd = late * s  # the right arm comes forward with the left leg
            p.add("UpperArm_" + side, arm[0] * st["swing"] * fwd + arm[1] + lean * 0.8, 0, side_out(s, out + st["out"]))
            p.add("LowerArm_" + side, elbow + pump * -math.sin(ph - 0.8) * s)
            p.add("Shoulder_" + side, 0, 0, side_out(s, 1.5 * math.cos(2 * ph - 1.0)))
        k = lag * st["lag"]
        p.add("BackpackSocket", k * math.cos(2 * ph - 1.3), 0, k * 0.5 * math.cos(ph - 0.9))
        p.root(0, 0, -st["sway"] * stand_l)
        return p

    return pose


def stroll(P, B):
    st = style(P)
    frames, stance = st["stroll"]
    g = G.Gait(B, 1.5, frames, stance, FPS, toe=38, bob=0.017 * st["bounce"], retract=(0.25, 0.12),
               pitch_stance=((0, 17), (0.16, 0), (0.55, 0), (0.8, -16), (1, -42)),
               pitch_swing=((0.2, -46), (0.6, -4), (0.85, 16)), lift=((0.35, 0.045), (0.7, 0.03)))
    up = carriage(P, g.sf / 2, 5, 7, 2.5, 6, (19, 2), 10, 6, 1.6)
    return g.fit(up)


def walk(P, B):
    """Brisk trot with a short flight."""
    st = style(P)
    frames, stance = st["walk"]
    g = G.Gait(B, 4.0, frames, stance, FPS, toe=42, bob=-0.022 * st["bounce"], retract=(0.30, 0.34), centre=-0.075,
               pitch_stance=((0, 11), (0.22, 0), (0.45, 0), (0.75, -22), (1, -52)),
               pitch_swing=((0.22, -72), (0.62, -14), (0.88, 11)), lift=((0.35, 0.17), (0.72, 0.12), (0.9, 0.045)))
    up = carriage(P, g.sf / 2, 9, 9, 3, 9, (34, -2), 52, 12, 2.6, out=2, hips_pitch=3)
    return g.fit(up)


def run(P, B):
    st = style(P)
    frames, stance = st["run"]
    g = G.Gait(B, 7.0, frames, stance, FPS, toe=42, bob=-0.030 * st["bounce"], retract=(0.24, 0.32), centre=-0.10,
               pitch_stance=((0, 4), (0.5, -6), (1, -46)), hover=0.006,
               pitch_swing=((0.22, -96), (0.62, -22), (0.9, 5)), lift=((0.36, 0.30), (0.70, 0.22), (0.9, 0.08)))
    up = carriage(P, g.sf / 2, 15, 12, 3, 12, (42, -14), 78, -8, 3.4, out=6, hips_pitch=6)
    return g.fit(up)


def walk_back(P, B):
    """Backwards jog: the ball of the foot lands first, short steps, upright."""
    st = style(P)
    frames, stance = st["back"]
    g = G.Gait(B, 3.0, frames, stance, FPS, heading=(0, -1), toe=40, bob=-0.012 * st["bounce"], retract=(0.25, 0.2),
               pitch_stance=((0, -26), (0.35, 0), (0.7, 0), (1, 9)),
               pitch_swing=((0.3, -10), (0.7, -30)), lift=((0.35, 0.09), (0.7, 0.08)))
    up = carriage(P, g.sf / 2, 4, -6, 2.5, -6, (-16, 4), 34, 6, 2.0, out=3)
    return g.fit(up)


def strafe(P, B, direction):
    """Side shuffle, direction +1 = to the right: the trailing foot pushes off far out, the leading foot reaches. Pelvis and
    feet open towards the travel, the chest keeps looking ahead."""
    st = style(P)
    frames, stance = st["strafe"]
    turn = -direction * 24.0
    lead, trail = ("R", "L") if direction > 0 else ("L", "R")
    g = G.Gait(B, 3.5, frames, stance, FPS, heading=(direction, 0), toe=36, hover=0.006, bob=-0.016 * st["bounce"], retract=(0.3, 0.2),
               pitch_stance=((0, -6), (0.25, 0), (0.6, 0), (1, -24)), pitch_swing=((0.3, -24), (0.7, -8)),
               lift=((0.4, 0.09), (0.7, 0.07)), yaw=turn, swing_out=0.0,
               ease={lead: 2.5, trail: -0.5},
               shift={lead: (direction * 0.135, 0.03), trail: (-direction * 0.135, -0.03)})
    up = carriage(P, g.sf / 2, 6, 0, 0, 0, (10, 6), 30, 5, 1.6, out=7, turn=turn)

    def upper(t):
        p = up(t)
        p.add("Spine", 0, 0, direction * 4)
        p.add("Head", 0, 0, -direction * 3)
        return p

    return g.fit(upper)


def bump(t, a, b):
    """0 outside [a, b], a smooth hump of height 1 inside."""
    if t <= a or t >= b:
        return 0.0
    return math.sin(math.pi * (t - a) / (b - a)) ** 2


def idle(P, B, t):
    """Ten seconds, both feet stay where they are: five breaths, a look round (left, then right), the weight goes to the
    right foot and later to the left one, a short shoulder roll with a glance at the pack gauge. Every event fades to zero
    at both ends, so the loop is seamless."""
    st = style(P)
    ph = TAU * t * 5
    p = base(P)
    breath, late = math.sin(ph), math.sin(ph - 0.6)
    p.add("Chest", 1.8 * breath)
    p.add("Spine", 0.6 * breath + st["lean"] * 0.4)
    p.add("Head", -1.6 * late)
    for side, s in (("L", -1), ("R", 1)):
        p.add("Shoulder_" + side, 0, 0, side_out(s, 1.2 * breath))
        p.add("UpperArm_" + side, 1.5 * late, 0, side_out(s, 5 + 1.5 * breath))
        p.add("LowerArm_" + side, 4 + 2 * late)
    p.add("BackpackSocket", 0.8 * late)
    p.root(0.004 * breath)
    # look round, the chest follows the head a little later
    left, right = bump(t, 0.10, 0.28), bump(t, 0.27, 0.46)
    p.add("Head", -4 * (left + right), 36 * left - 36 * right, 4 * left - 4 * right)
    p.add("Chest", 0, 10 * bump(t, 0.12, 0.30) - 10 * bump(t, 0.29, 0.48))
    # the weight goes onto one foot: pelvis slides over it and tilts, the free knee gives way, its heel comes up
    on_right, on_left = bump(t, 0.40, 0.74), bump(t, 0.70, 0.96)
    shift = on_right - on_left
    w = st["sway"] / 0.02
    p.add("Hips", 0, -4 * shift, -4.0 * shift)
    p.add("Spine", 0, 3 * shift, 4.6 * shift)
    p.add("Head", 0, 1.5 * shift, -1.6 * shift)
    p.root(-0.010 * (on_right + on_left), 0, 0.042 * min(1.25, w) * shift)
    # shoulder roll, then a glance down at the pack gauge on the strap
    roll = bump(t, 0.76, 0.93)
    for side, s in (("L", -1), ("R", 1)):
        p.add("Shoulder_" + side, -6 * roll * math.sin(TAU * (t - 0.76) / 0.17), 0, side_out(s, -5 * roll))
    look = bump(t, 0.80, 0.97)
    p.add("Head", 14 * look, -8 * look)
    p.add("BackpackSocket", 2.5 * roll)
    return stand(B, p, {"L": dict(pitch=-13 * on_right), "R": dict(pitch=-13 * on_left)})


def jump_up(P, B, t):
    """Take-off: from the crouch over the balls of the feet into the stretch, then one knee comes up."""
    crouch = Pose(base(P))
    for side, s in (("L", -1), ("R", 1)):
        crouch.add("UpperArm_" + side, -34, 0, side_out(s, 8))
        crouch.add("LowerArm_" + side, 28)
    crouch.add("Hips", 12).add("Spine", 12).add("Chest", 6).add("Head", -22)
    crouch.root(-0.15)
    stand(B, crouch)
    push = Pose(base(P))
    for side, s in (("L", -1), ("R", 1)):
        push.add("UpperArm_" + side, 40, 0, side_out(s, 34))
        push.add("LowerArm_" + side, 44)
    push.add("Spine", 2).add("Chest", -2).add("Head", 4)
    push.add("BackpackSocket", 7)
    push.root(0.085)
    stand(B, push, {"L": dict(pitch=-52, yaw=-5), "R": dict(pitch=-52, yaw=5)})
    air = Pose(base(P))
    for side, s in (("L", -1), ("R", 1)):
        air.add("UpperArm_" + side, 52, 0, side_out(s, 46))
        air.add("LowerArm_" + side, 32)
    air.add("Spine", 3).add("Head", 4)
    air.add("BackpackSocket", -5)
    stand(B, air, {"L": dict(lift=0.10, x=-0.012, y=-0.08, pitch=-44, bend=14), "R": dict(lift=0.22, x=0.012, y=0.10, pitch=-20, bend=4)})
    if t < 0.4:
        # the feet stay planted while the body rises: solve the legs on the way instead of blending them
        k = smooth(t / 0.4)
        p = mix(crouch, push, k)
        p.root(0.012)
        heel = -52 * smooth((k - 0.2) / 0.8)
        return stand(B, p, {"L": dict(pitch=heel, yaw=-5 * k), "R": dict(pitch=heel, yaw=5 * k)})
    return mix(push, air, smooth((t - 0.4) / 0.6))


def fall(P, B, t):
    """Falling: legs reach for the ground and pedal slowly, arms balance."""
    ph = TAU * t
    p = base(P)
    for side, s in (("L", -1), ("R", 1)):
        p.add("UpperArm_" + side, 25 + 9 * math.sin(ph + s), 0, side_out(s, 52 + 8 * math.sin(ph * 2 + s)))
        p.add("LowerArm_" + side, 35 + 6 * math.sin(ph + 1.5 * s))
        p.add("Shoulder_" + side, 0, 0, side_out(s, 4))
    p.add("Hips", 4, 3 * math.sin(ph)).add("Spine", 2, -3 * math.sin(ph)).add("Head", 8)
    p.add("BackpackSocket", -5 + 4 * math.sin(ph * 2))
    a = math.sin(ph)
    return stand(B, p, {"L": dict(lift=0.10 - 0.03 * a, y=-0.09 - 0.05 * a, pitch=-34, bend=12),
                        "R": dict(lift=0.17 + 0.03 * a, y=0.13 + 0.05 * a, pitch=-14, bend=4)})


def land(P, B, t):
    """Touchdown with both feet on the ground: the knees take the fall, the pack follows, the arms come down last."""
    st = style(P)
    dip = G.Curve(((0, 0.075), (0.25, 0.215 + 0.02 * (st["bounce"] < 1)), (0.62, 0.05), (0.85, 0.0), (1, 0.0)))(t)
    k = dip / 0.215
    arms = 1 - smooth((t - 0.2) / 0.7)
    p = idle_upper(P)
    p.add("Hips", 14 * k).add("Spine", 12 * k).add("Chest", 5 * k).add("Head", -24 * k)
    for side, s in (("L", -1), ("R", 1)):
        p.add("UpperArm_" + side, 26 * arms + 8 * k, 0, side_out(s, 30 * arms))
        p.add("LowerArm_" + side, 30 * arms)
    p.add("BackpackSocket", 9 * bump(t, 0.05, 0.6) - 5 * bump(t, 0.45, 0.95))
    p.root(-dip)
    return stand(B, p)


def idle_upper(P):
    """Upper body of the first idle frame (landing ends here)."""
    p = base(P)
    p.add("Spine", style(P)["lean"] * 0.4)
    p.add("Head", 1.6 * math.sin(0.6))
    for side, s in (("L", -1), ("R", 1)):
        p.add("UpperArm_" + side, -1.5 * math.sin(0.6), 0, side_out(s, 5))
        p.add("LowerArm_" + side, 4 - 2 * math.sin(0.6))
    p.add("BackpackSocket", -0.8 * math.sin(0.6))
    return p


def cheer(P, B, t):
    """Two hops per cycle, fists up: knees bend, push off, both feet leave the ground and land again."""
    st = style(P)
    u = (t * 2) % 1.0
    ground = 0.46
    p = base(P)
    if u < ground:
        v = u / ground
        dip = math.sin(math.pi * v)
        y, lift, pitch = -0.075 * dip, 0.0, -30 * smooth((v - 0.72) / 0.28)
        y += 0.035 * smooth((v - 0.72) / 0.28)
    else:
        v = (u - ground) / (1 - ground)
        dip = 0.0
        hop = 4 * v * (1 - v) * 0.085 * st["bounce"]
        pitch = -30 * (1 - smooth((v - 0.45) / 0.55))
        y, lift = hop + 0.035 * (1 - smooth(v / 0.9)), hop
    pump = 0.5 - 0.5 * math.cos(TAU * (u - ground * 0.5))
    for side, s in (("L", -1), ("R", 1)):
        p.add("UpperArm_" + side, 30, 0, side_out(s, 122 - 14 * (1 - pump)))
        p.add("LowerArm_" + side, 4 + 20 * (1 - pump))
    sway = math.sin(TAU * t)
    p.add("Hips", 5 * dip, 5 * sway).add("Spine", 4 * dip - 2, -5 * sway).add("Chest", -4, 0, 3 * sway)
    p.add("Head", -12 + 4 * dip, 0, 3 * sway)
    p.add("BackpackSocket", 6 * dip - 4 * (1 - dip) * (u >= ground))
    p.root(y)
    return stand(B, p, {side: dict(lift=lift, pitch=pitch) for side in ("L", "R")})


# ------------------------------------------------------------------ upper body (masked layer, legs just stand)
def hold(P, B, t):
    ph = TAU * t
    p = hold_upper(P, base(P))
    p.add("Chest", 1.2 * math.sin(ph))
    p.add("Head", -0.9 * math.sin(ph - 0.5))
    p.add("UpperArm_R", 1.5 * math.sin(ph))
    p.add("UpperArm_L", 1.5 * math.sin(ph + 0.4))
    return stand(B, p)


def drill(P, B, t):
    """Both hands press the running tool forward; braced legs, the shaking runs from the hands into the pack."""
    ph = TAU * t
    p = hold_upper(P, base(P))
    shake = math.sin(ph * 3)
    p.add("Hips", 4).add("Spine", 5 + 1.0 * shake).add("Chest", 4 + 1.5 * math.sin(ph * 3 + 1))
    p.add("UpperArm_R", 4 + 2.5 * shake, 0, side_out(1, 6)).add("LowerArm_R", -4 + 3 * math.sin(ph * 3 + 0.5))
    p.add("UpperArm_L", 4 + 2 * shake, 0, side_out(-1, 9 + 160 * max(0.0, P["W"] - 1.17))).add("LowerArm_L", -2 + 2 * math.sin(ph * 3 + 1.2))
    p.add("Head", -6 + 1.5 * shake)
    p.add("BackpackSocket", 1.5 * math.sin(ph * 3 - 0.8))
    p.root(-0.03 + 0.002 * shake, 0.015)
    return stand(B, p, {"L": dict(y=0.09), "R": dict(y=-0.09)})


def switch(P, B, t):
    held = hold_upper(P, base(P))
    down = Pose(base(P))
    down.add("UpperArm_R", -8, 0, side_out(1, 4)).add("LowerArm_R", 30).add("Hand_R", 0, 30)
    down.add("UpperArm_L", 20).add("LowerArm_L", 40)
    down.add("Head", 18, -6).add("Chest", 6, -5)
    k = smooth(t / 0.4) if t < 0.5 else 1 - smooth((t - 0.56) / 0.4)
    return stand(B, mix(held, down, k))


def interact(P, B, t):
    held = hold_upper(P, base(P))
    reach = Pose(base(P))
    # raised forward, the arm spreads about its own Y axis: broad builds reach past the shoulder strap
    out = P.get("ARM_OUT", 0.0)
    reach.add("UpperArm_R", 74, 2.2 * out, side_out(1, 10 + 3.5 * out)).add("LowerArm_R", 12).add("Hand_R", -10)
    reach.add("UpperArm_L", 10).add("LowerArm_L", 20)
    reach.add("Chest", 6, 5).add("Spine", 4).add("Head", 6, -3)
    k = smooth(t / 0.35) if t < 0.55 else 1 - smooth((t - 0.58) / 0.42)
    return stand(B, mix(held, reach, k))


def deliver(P, B, t):
    """Unloading: lean in, reach back to the pack, sweep both arms forward (the ore goes up the beam)."""
    rest = hold_upper(P, base(P))
    back = Pose(base(P))
    for side, s in (("L", -1), ("R", 1)):
        back.add("UpperArm_" + side, -42, 0, side_out(s, 18)).add("LowerArm_" + side, 50)
    back.add("Hips", 6).add("Chest", -6).add("Spine", 4).add("Head", -6)
    back.root(-0.05)
    throw = Pose(base(P))
    for side, s in (("L", -1), ("R", 1)):
        throw.add("UpperArm_" + side, 70, 0, side_out(s, 34)).add("LowerArm_" + side, 10).add("Hand_" + side, -20)
    throw.add("Chest", 10).add("Spine", 8).add("Head", -4)
    throw.add("BackpackSocket", 6)
    throw.root(-0.01, 0.02)
    if t < 0.3:
        p = mix(rest, back, smooth(t / 0.3))
    elif t < 0.6:
        p = mix(back, throw, smooth((t - 0.3) / 0.3))
    else:
        p = mix(throw, rest, smooth((t - 0.6) / 0.4))
    return stand(B, p)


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
        reach.add("UpperArm_" + side, 138, -side_out(s, 47), -side_out(s, 26)).add("LowerArm_" + side, 8)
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
    # frog kick: the heels come up while the arms recover, the kick drives the reach, then a long glide
    draw = G.Curve(((0, 0.85), (0.08, 1.0), (0.30, 0.0), (0.62, 0.0), (0.85, 0.55)), True)(t)
    wide = bump(t, 0.02, 0.34)
    for side, s in (("R", 1), ("L", -1)):
        p.add("UpperLeg_" + side, -4 + 46 * draw, 0, side_out(s, 5 + 14 * draw + 10 * wide))
        p.add("LowerLeg_" + side, -(10 + 84 * draw))
        p.add("Foot_" + side, -34 + 40 * draw)
        p.add("Toe_" + side, -14 * (1 - draw))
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
        p.add("Foot_" + side, -20 + 14 * math.cos(q))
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


def wave(P, B, t):
    """Greeting: the right arm comes up and waves three times, the head tilts, the weight goes to the left foot."""
    rest = base(P)
    up = Pose(base(P))
    up.add("UpperArm_R", 30, 0, side_out(1, 116)).add("LowerArm_R", 12)
    up.add("Head", -4, 6, -8).add("Chest", 0, 4, -3).add("Spine", 0, 0, -2).add("Hips", 0, 0, 2)
    up.root(0, 0, -0.02)
    k = smooth(t / 0.18) if t < 0.5 else 1 - smooth((t - 0.8) / 0.2)
    p = mix(rest, up, k)
    if 0.12 < t < 0.85:
        w = math.sin(TAU * 3 * (t - 0.12) / 0.73)
        p.add("UpperArm_R", 0, 0, side_out(1, 9 * w * k)).add("LowerArm_R", 10 * w * k).add("Hand_R", 0, 0, 14 * w * k)
    return stand(B, p)


# ------------------------------------------------------------------ emotes
# The gestures play on the masked upper-body layer: they bend the chest, never spine, pelvis or legs (those are masked out).
def shoulder_at(B, s):
    """Rest place of a shoulder joint (armature space: right, forward, up). Hand targets are measured from it, so they
    follow the proportions of the build."""
    return B.sk.rest["UpperArm_" + ("R" if s > 0 else "L")].translation


def glove(P):
    """Scale of the glove (char_specs.build_glove); the curled fingers stand 0.09 of it out of the palm."""
    return 1.10 * P["G"]


def dance(P, B, t):
    """Four beats per cycle at 120 a minute: the weight swings from foot to foot and the free heel comes up on its ball,
    the arm over the standing foot goes up while the other one pumps low, the trunk turns once each way."""
    st = style(P)
    ph = TAU * t
    side = math.sin(2 * ph)  # +1 = weight on the right foot; one foot per beat
    beat = math.cos(4 * ph)  # +1 between the beats: knees soft, -1 on the beat: hips out, body tall
    p = base(P)
    p.add("Hips", 2, 8 * math.sin(ph) - 3 * side, -8 * side)
    p.add("Spine", 2 + 2 * beat, 5 * math.sin(ph) + 2 * side, 11 * side)
    p.add("Chest", 1.5 * beat, 5 * math.sin(ph - 0.4), 4 * side)
    p.add("Head", -4 + 5 * math.cos(4 * ph - 0.7), -9 * math.sin(ph), -13 * math.sin(2 * ph - 0.4))
    late = math.sin(2 * ph - 0.35)
    for name, s in (("L", -1), ("R", 1)):
        up = smooth(0.5 + 0.5 * late * s)
        p.add("UpperArm_" + name, lerp(16, 12, up), 0, side_out(s, lerp(16, 108, up) + st["out"] * (1 - up)))
        p.add("LowerArm_" + name, lerp(62, 12, up) + 7 * math.cos(4 * ph - 0.5))
        p.add("Shoulder_" + name, 0, 0, side_out(s, 9 * up))
    p.add("BackpackSocket", 2.5 * st["lag"] * math.cos(4 * ph - 1.0), 0, 2 * math.sin(2 * ph - 0.8))
    p.root(-0.034 - 0.020 * st["bounce"] * beat, 0, 0.058 * side)
    return stand(B, p, {"L": dict(pitch=-24 * smooth(side)), "R": dict(pitch=-24 * smooth(-side))})


def seated_breath(p, t):
    """Two breaths and a slow look to both sides; pelvis and legs rest."""
    breath, late = math.sin(2 * TAU * t), math.sin(2 * TAU * t - 0.6)
    p.add("Chest", 1.6 * breath).add("Spine", 0.5 * breath)
    p.add("Head", -1.4 * late, 9 * math.sin(TAU * t), 1.5 * math.sin(TAU * t))
    p.add("BackpackSocket", 0.7 * late)
    for side, s in (("L", -1), ("R", 1)):
        p.add("Shoulder_" + side, 0, 0, side_out(s, 1.2 * breath))
    return p


def seated(P, B, height, feet, trunk, hands, knee_out):
    """t -> pose of a figure that sits at `height`: Body.sit finds the pelvis once, the hands stay on the legs while the
    chest breathes. hands(side, s, pose) -> arguments for Skeleton.solve_arm."""
    rest = B.sit(Pose(trunk), height, feet, knee_out)

    def pose(t):
        p = seated_breath(Pose(rest), t)
        for side, s in (("L", -1), ("R", 1)):
            B.sk.solve_arm(p, side, *hands(side, s, p))
        return p

    return pose


def thigh_line(B, p, side):
    return B.sk.world(p, "UpperLeg_" + side).translation, B.sk.world(p, "LowerLeg_" + side).translation


def sit_ground(P, B):
    """On the ground, leaning back a little: legs forward with raised knees, heels down and toes up, the arms prop the
    figure up beside the pelvis."""
    g = glove(P)
    trunk = Pose(base(P)).add("Hips", -6).add("Spine", 2).add("Chest", 3).add("Head", -3)
    feet = {side: dict(x=s * 0.05, y=0.47, yaw=-s * 16.0, pitch=24.0) for side, s in (("L", -1), ("R", 1))}

    def hands(side, s, p):
        wrist = (s * (0.30 * P["W"] + 0.12), -0.04, 0.1605 * g)
        return wrist, (s * 0.4, -1.0, 0.0), (0, 0.3, -1), (s * 0.25, 0.1, -1)

    return seated(P, B, SEATS["SitGround"], feet, trunk, hands, 9.0)


def sit_seat(P, B):
    """On a bench whose top is SEATS["SitSeat"] above the ground, the figure root on the ground below the seat: shins
    upright, soles flat in front of the edge, hands on the thighs."""
    g = glove(P)
    # the pelvis sits a little in front of the root, so calves and heels clear the edge and the pack a backrest
    trunk = Pose(base(P)).add("Spine", 8).add("Chest", 5).add("Head", -11).root(0, 0.08)
    feet = {side: dict(x=s * 0.012, y=0.39, yaw=-s * 4.0) for side, s in (("L", -1), ("R", 1))}

    def hands(side, s, p):
        hip, knee = thigh_line(B, p, side)
        wrist = hip.lerp(knee, 0.90) + Vector((s * 0.13 * P["L"] ** 2, 0, 0.022 + 0.158 * lerp(P["L"], P["D"], 0.5) + 0.085 * g))
        return wrist, (s * 1.0, 0.0, 0.3), (0, -0.2, -1), (-s * 0.25, 1, -0.25)

    return seated(P, B, SEATS["SitSeat"], feet, trunk, hands, 2.0)


#: clap: frames of the four hits, for the sound
CLAP_FRAMES, CLAP_HITS = 40, (10, 16, 22, 28)


def clap(P, B, t):
    """Four claps in front of the chest."""
    rest = base(P)
    g = glove(P)
    f = t * CLAP_FRAMES
    shut = G.Curve([(6, 0.0)] + [k for hit in CLAP_HITS for k in ((hit, 1.0), (hit + 3, 0.0))])(f)
    k = smooth(f / 7) if f < 20 else 1 - smooth((f - 30) / 10)

    def arms(x, fwd, up, tent):
        p = Pose(base(P)).add("Chest", 2).add("Head", 3)
        for side, s in (("L", -1), ("R", 1)):
            p.add("Shoulder_" + side, 18)
            sh = shoulder_at(B, s)
            B.sk.solve_arm(p, side, (s * x, sh.y + fwd, sh.z + up), (s * 1.0, 0.0, -0.2), (-s, -tent, 0.0), (-s * tent, 0.72, 0.70))
        return p

    x = abs(shoulder_at(B, 1).x)
    # the fingertips meet: 0.177 of the glove between wrist and middle at this slant leaves half a centimetre
    apart, closed = (x + 0.14, 0.34, -0.12, 0.2), (0.177 * g, 0.42, -0.06, 0.6)
    p = mix(rest, arms(*(lerp(a, c, shut) for a, c in zip(apart, closed))), k)
    p.add("Head", 3 * shut * k).add("BackpackSocket", 1.5 * shut * k)
    return stand(B, p)


def point(P, B, t):
    """The right arm stretches forward at shoulder height and stays there for half a second."""
    rest = base(P)
    aim = Pose(base(P)).add("Chest", 4, 12).add("Head", -2, -10)
    sh = shoulder_at(B, 1)
    B.sk.solve_arm(aim, "R", (sh.x + 0.03, sh.y + 0.60, sh.z + 0.02), (0.7, 0, -1), (-0.35, 0, -1), (0, 1, 0.06))
    aim.add("UpperArm_L", -6, 0, side_out(-1, 4)).add("LowerArm_L", 14)
    f = t * 32
    k = G.Curve(((0, 0), (2, -0.06), (8, 1.04), (11, 1.0), (22, 1.0), (32, 0)))(f)
    return stand(B, mix(rest, aim, k))


def shrug(P, B, t):
    """Shoulders up, forearms out, palms to the sky, the head tilts."""
    rest = base(P)
    up = Pose(base(P)).add("Head", -3, 0, 9).add("Chest", -2)
    for side, s in (("L", -1), ("R", 1)):
        up.add("Shoulder_" + side, 0, 0, side_out(s, 13))
        sh = shoulder_at(B, s)
        B.sk.solve_arm(up, side, (sh.x + s * 0.20, sh.y + 0.20, sh.z - 0.13), (s * 0.25, -0.5, -1), (0, 0, 1), (s * 0.75, 0.65, 0.0))
    f = t * 32
    k = G.Curve(((0, 0), (8, 1.05), (11, 1.0), (15, 0.94), (20, 1.0), (32, 0)))(f)
    return stand(B, mix(rest, up, k))


def high_five(P, B, t):
    """The right hand goes up beside the helmet, palm forward, waits a second and slaps forward in the middle of it."""
    rest = base(P)

    def hand(fwd, up, tip):
        p = Pose(base(P)).add("Chest", 0, 7, -11).add("Head", -4, -5, -4)
        p.add("Shoulder_R", 0, 0, side_out(1, 20))
        sh = shoulder_at(B, 1)
        B.sk.solve_arm(p, "R", (sh.x + 0.26, sh.y + fwd, sh.z + up), (1, -0.2, -0.3), (-0.1, 1, tip), (0.12, -tip, 1))
        p.add("UpperArm_L", -8, 0, side_out(-1, 6)).add("LowerArm_L", 18)
        return p

    f = t * 40
    slap = G.Curve(((14, 0), (17, -0.25), (20, 1.0), (25, 0)))(f)
    k = G.Curve(((0, 0), (8, 1.0), (32, 1.0), (40, 0)))(f)
    return stand(B, mix(rest, mix(hand(0.17, 0.55, 0.0), hand(0.36, 0.48, -0.35), slap), k))


# ------------------------------------------------------------------ climbing
#: rock face in front of the figure's root and rock ceiling above it (metres); the game holds the root that far away
CLIMB_WALL, HANG_CEILING = 0.375, 2.2
#: speeds of Player/WallClimb.cs (Rate, SideSpeed), frames per cycle and share of it a hand or foot holds the rock
CLIMB = dict(speed=2.0, frames=16, hold=5 / 16)
HANG = dict(speed=1.5, frames=20, hold=6 / 20)


def grip(t, hold, top, speed, seconds):
    """One hand or foot on the rock: (height, distance let go of 0 .. 1). It holds from t = 0 to `hold`, where it goes down
    with exactly the speed of the climb, then lets go and reaches up again."""
    t %= 1.0
    way = speed * seconds * hold
    if t <= hold:
        return top - way * t / hold, 0.0
    u = (t - hold) / (1 - hold)
    slope = -0.15 * speed * seconds * (1 - hold)
    return G.hermite(top - way, top, slope, slope, u), math.sin(math.pi * u) ** 0.8


def climb_pose(P, B, t, c):
    """Up a face: right hand with left foot, then left hand with right foot; short leaps between the holds."""
    g, sk = glove(P), B.sk
    seconds = c["frames"] / FPS
    way = c["speed"] * seconds * c["hold"]
    ph = TAU * (t - c["hold"] / 2)
    lead = math.cos(ph)  # +1 = right hand and left foot hold
    p = base(P)
    p.add("Hips", 6, 5 * lead, 3.5 * lead).add("Spine", 2, 3 * lead, -4 * lead).add("Chest", -1, 3 * lead, -3 * lead)
    p.add("Head", -22, -5 * lead, 2 * lead).add("BackpackSocket", 3 * math.cos(2 * ph + 0.8))
    p.root(0.015 * math.cos(2 * ph + 0.6), -0.05, -0.018 * lead)
    for side, s, hand, foot in (("R", 1, 0.0, 0.5), ("L", -1, 0.5, 0.0)):
        up = lambda off: grip(t + off, c["hold"], 0.0, c["speed"], seconds)
        # hands: from beside the helmet down to the chest
        h, free = up(-hand)
        p.add("Shoulder_" + side, 0, 0, side_out(s, 6 + 40 * (h + way / 2)))
        sh = shoulder_at(B, s)
        wrist = Vector((sh.x + s * ((0.12 + 0.075 * free) * lerp(1, P["W"], 0.5) + 0.3 * max(0.0, P["W"] - 1.17)), CLIMB_WALL - 0.087 * g - 0.09 * free, sh.z + 0.23 + h))
        sk.solve_arm(p, side, wrist, (s * 1.0, -0.35, -0.55), (0, 1, 0), (s * 0.12, 0.25 * free, 1))
        # feet: toes on the rock, knees out
        h, free = up(-foot)
        pitch = -18 - 22 * free
        sole = B.sole[side]
        tip = float(sole.posed(pitch, 12)[0].max())
        a = sk.ankle[side]
        ankle = Vector((a.x + s * 0.05, CLIMB_WALL - 0.012 - tip - 0.10 * free, a.z + 0.428 + h))
        sk.solve_leg(p, side, ankle, -s * 14.0, pitch, 12, 34.0)
    return p


def climb(P, B, t):
    return climb_pose(P, B, t, CLIMB)


def climb_hang(P, B, t):
    """On its back under a ceiling, head first: the climb turned over, so hands and feet keep to the rock above."""
    p = climb_pose(P, B, t, HANG)
    pivot = B.sk.rest["Hips"].translation.z
    x, y, z = p.get("Root@", (0.0, 0.0, 0.0))
    # turning by a quarter about the hip joint: forward becomes up, up becomes backward
    turned = Pose(p)
    tilt = (Matrix.Rotation(math.radians(90), 3, 'X') @ B.sk.world(p, "Hips").to_3x3())
    rest = B.sk.rest["Hips"].to_3x3()
    e = (rest.inverted() @ tilt).to_euler('XYZ')
    turned["Hips"] = tuple(math.degrees(v) for v in e)
    # the wall CLIMB_WALL in front of the pivot becomes the ceiling
    turned["Root@"] = (x, HANG_CEILING - CLIMB_WALL - pivot + z, -y)
    return turned


#: clips on rock: (axis of the armature that points at it, distance, way of the figure). clipcheck.rock() tests them
ROCK = {"Climb": (Vector((0, 1, 0)), CLIMB_WALL, Vector((0, 0, 1)), CLIMB),
        "ClimbHang": (Vector((0, 0, 1)), HANG_CEILING, Vector((0, -1, 0)), HANG)}


#: clips whose feet stay on (or return to) the ground: the clip check wants no sole below it
GROUND = ("Idle", "Stroll", "Walk", "Run", "WalkBack", "StrafeLeft", "StrafeRight", "JumpUp", "Land", "Cheer", "Hold",
          "Drill", "Switch", "Interact", "Deliver", "Wave", "Dance", "SitGround", "SitSeat", "Clap", "Point", "Shrug",
          "HighFive")
#: clips that sit: height of the seat above the ground (metres). Their feet are checked like all others; clipcheck.seat()
#: also wants pelvis and thighs on the seat and nothing else of the figure below it
SEATS = {"SitGround": 0.0, "SitSeat": 0.45}


def clips(P, body=None):
    """[(name, frames, loop, function(t) -> pose, meta)] for the figure in the scene (or `body`). meta: "speed" in m/s
    (0 without travel); gaits add "heading" and "stance" (char_gait.Gait.meta)."""
    B = body or G.Body.current()

    def gait(name, g):
        return (name, g.frames, True, g.pose, g.meta())

    def still(name, frames, loop, fn, *extra):
        return (name, frames, loop, lambda t: fn(P, *extra, t), {"speed": 0.0})

    return [
        still("Idle", 240, True, idle, B),
        gait("Stroll", stroll(P, B)),
        gait("Walk", walk(P, B)),
        gait("Run", run(P, B)),
        gait("WalkBack", walk_back(P, B)),
        gait("StrafeLeft", strafe(P, B, -1)),
        gait("StrafeRight", strafe(P, B, 1)),
        still("JumpUp", 10, False, jump_up, B),
        still("Fall", 24, True, fall, B),
        still("Land", 12, False, land, B),
        still("Cheer", 24, True, cheer, B),
        still("Hold", 48, True, hold, B),
        still("Drill", 12, True, drill, B),
        still("Switch", 16, False, switch, B),
        still("Interact", 16, False, interact, B),
        still("Deliver", 24, False, deliver, B),
        still("Swim", 30, True, swim),
        still("SwimTread", 40, True, tread),
        still("Ride", 48, True, ride),
        still("Wave", 40, False, wave, B),
        still("Dance", 48, True, dance, B),
        ("SitGround", 96, True, sit_ground(P, B), {"speed": 0.0}),
        ("SitSeat", 96, True, sit_seat(P, B), {"speed": 0.0}),
        still("Clap", CLAP_FRAMES, False, clap, B),
        still("Point", 32, False, point, B),
        still("Shrug", 32, False, shrug, B),
        still("HighFive", 40, False, high_five, B),
        # their speed is the way along the rock, not over the ground
        ("Climb", CLIMB["frames"], True, lambda t: climb(P, B, t), {"speed": CLIMB["speed"]}),
        ("ClimbHang", HANG["frames"], True, lambda t: climb_hang(P, B, t), {"speed": HANG["speed"]}),
    ]
