"""Natural motion for the figure: weight, breath, arcs, follow-through. 30 frames a second, every frame baked.

Feet are placed by targets (charaktere/char_gait.py): a standing foot rolls over heel, sole and toes and never slides. Wrists of
gestures follow curves through space, the elbows result from them. The pack hangs on a spring that is driven by the motion of
the chest, so it lags and settles by itself."""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Euler, Quaternion, Vector

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "charaktere"))
import char_gait as G  # noqa: E402
from wesen import P as W  # noqa: E402  (build and temperament)

FPS, TAU = 30, 2 * math.pi
SIDES = (("L", -1), ("R", 1))
smooth = G.smooth


class Pose(dict):
    def add(self, bone, x=0.0, y=0.0, z=0.0):
        a = self.get(bone, (0.0, 0.0, 0.0))
        self[bone] = (a[0] + x, a[1] + y, a[2] + z)
        return self

    def root(self, up=0.0, fwd=0.0, right=0.0):
        a = self.get("Root@", (0.0, 0.0, 0.0))
        self["Root@"] = (a[0] + right, a[1] + up, a[2] + fwd)
        return self

    def curl(self, side, fingers, thumb=None):
        """Closes the fingers further, degrees; negative opens the hand."""
        s = 1 if side == "R" else -1
        self.add("Fingers_" + side, 0, 0, -s * fingers * CURL)
        return self.add("Thumb_" + side, 0, 0, -s * (fingers * .5 if thumb is None else thumb) * CURL)


CURL = 1.0


def curve(*keys):
    return G.Curve(keys)


def relaxed(breath=0.0):
    """Shoulders down, arms hang a little bent, the left and the right side never quite the same."""
    p = Pose()
    for side, s in SIDES:
        p.add("UpperArm_" + side, 3 + 2 * s, 0, -s * (1.5 + W.out))
        p.add("LowerArm_" + side, 15 + 2 * s, s * 6)
        p.add("Hand_" + side, -2, s * 6)
        p.curl(side, 4 + 3 * s)
        p.add("Shoulder_" + side, 0, 0, -s * 1.6 * breath)
    p.add("Chest", -1.5 * breath).add("Spine", 1.5 + .5 * W.lean - .5 * breath).add("Head", 1.2 * breath)
    return p


STANCE = {"L": dict(x=-.010, yaw=7.0), "R": dict(x=.010, yaw=-5.0)}


def stand(B, p, **feet):
    placed = {side: dict(STANCE[side]) for side in STANCE}
    for side, f in feet.items():
        for k, v in f.items():
            placed[side][k] = placed[side].get(k, 0.0) + v
    p.root(-.012)
    return B.plant(p, placed)


def wrist_of(B, p, side):
    return B.sk.world(p, "Hand_" + side).translation


def turn(v, m):
    return m.to_3x3() @ Vector(v)


# ------------------------------------------------------------------ walking and running
def gait_body(sf, yaw, drop, sway, lean, chest, swing, centre, elbow, pump, out, lift=1.0, head=1.0):
    """Upper body over the legs. The pelvis follows the forward leg and sinks on the free side, chest and arms swing against
    it and trail in the chain chest - upper arm - forearm - hand, the head stays quiet."""
    def pose(t):
        ph = TAU * (t - sf / 2)  # 0 = left foot under the body
        left = math.cos(ph)
        reach = -math.sin(ph)  # +1 = left leg in front
        late = lambda d: -math.sin(ph - d)
        p = Pose()
        p.add("Spine", W.lean)
        p.root(0, .006 * math.cos(2 * ph - .6), -sway * left)
        p.add("Hips", lean * .35 + 1.0 * math.cos(2 * ph + .4), -yaw * reach, drop * left)
        p.add("Spine", lean * .45, (yaw * .8 + chest * .4) * late(.15), -drop * .9 * left)
        p.add("Chest", lean * .20 + 1.3 * math.cos(2 * ph - .9), chest * .9 * late(.30), -drop * .35 * math.cos(ph - .3))
        p.add("Neck", -lean * .3)
        p.add("Head", -lean * .62 * head - 1.3 * math.cos(2 * ph - 1.5), -(yaw * -.2 + chest * 1.05) * late(.32), drop * .22 * math.cos(ph - .5))
        for side, s in SIDES:
            f = late(.22) * s  # the right arm goes with the left leg
            g = late(.62) * s
            h = late(1.0) * s
            p.add("Shoulder_" + side, 0, 3 * s * f, -s * (1.2 * math.cos(2 * ph - 1.1)) * lift)
            p.add("UpperArm_" + side, centre + swing * f * (1.0 if f > 0 else .85), 0, -s * (out + 1.5 * abs(f)))
            p.add("LowerArm_" + side, elbow + pump * g, s * 8)
            p.add("Hand_" + side, -3 - 7 * h, s * 6, 0)
            p.curl(side, 7 + 4 * h)
        return p
    return pose


def walk(B):
    """Easy walk, 1.15 m/s."""
    n, stance, speed = W.walk
    g = G.Gait(B, speed, n, stance, FPS, toe=38, bob=.014 * W.bounce, retract=(.25, .12), top=-.008, knee_out=2, swing_out=.010,
               pitch_stance=((0, 18), (.14, 1), (.22, 0), (.55, 0), (.78, -13), (1, -40)),
               pitch_swing=((.2, -46), (.55, -8), (.85, 17)), lift=((.35, .048), (.7, .030)))
    g.fit(gait_body(g.sf, 5.5, 3.2 * W.sway ** .5, .021 * W.sway, 3.5, 5.0, 19 * W.swing, 1, 17, 8, 4 + W.out))
    return n, g.pose, g


def run(B):
    """Relaxed run, 4.2 m/s."""
    n, stance, speed = W.run
    g = G.Gait(B, speed, n, stance, FPS, toe=42, bob=-.026 * W.bounce, retract=(.28, .32), centre=-.07, top=-.02, knee_out=2,
               pitch_stance=((0, 9), (.2, 0), (.5, -2), (.75, -20), (1, -50)),
               pitch_swing=((.22, -64), (.62, -14), (.88, 10)), lift=((.35, .115), (.70, .085), (.9, .035)))
    g.fit(gait_body(g.sf, 8.5, 3.0, .012 * W.sway, 11, 9, 37 * W.swing, 0, 66, 9, 7 + W.out, 1.6))
    return n, g.pose, g


# ------------------------------------------------------------------ standing
def idle(B):
    """Ten seconds: breath, the weight wanders from one leg to the other, a look round that starts in the eyes' direction and
    drags chest and pelvis along, the hand opens and closes."""
    n = 300
    look = G.Curve(((0, 0), (.10, 0), (.16, 33), (.27, 30), (.34, -10), (.38, -28), (.50, -25), (.58, 0), (.80, 3), (.93, 0)), True)
    tilt = G.Curve(((0, 0), (.16, -3), (.27, 2), (.40, -5), (.52, 3), (.66, 9), (.74, 9), (.84, 0)), True)
    side_ = G.Curve(((0, -.5), (.10, -1), (.36, -1), (.50, .9), (.80, 1), (.94, -.3)), True)
    grip = G.Curve(((0, 0), (.62, 0), (.67, 34), (.72, 20), (.80, -6), (.88, 0)), True)
    raised = G.Curve(((0, 0), (.58, 0), (.66, 1), (.74, 1), (.84, 0)), True)

    def pose(t):
        b = math.sin(TAU * W.breath * t)
        t = (t + .23 * W.seed) % 1.0  # the four never move in step
        w = side_(t)
        p = relaxed(b)
        free = {"R": max(0, -w), "L": max(0, w)}
        p.root(.003 * b - .010 * abs(w), .004 * math.sin(TAU * 2 * t + .8), .038 * W.sway ** .5 * w)
        p.add("Hips", 1, 3.0 * w + .06 * look(t - .035), -3.6 * w)
        p.add("Spine", 0, -1.4 * w + .10 * look(t - .025), 4.2 * w)
        p.add("Chest", 0, .20 * look(t - .014), 1.2 * w)
        p.add("Neck", .3 * tilt(t), .18 * look(t))
        p.add("Head", .8 * tilt(t), .66 * look(t), -1.6 * w - .06 * look(t))
        k = raised(t)
        p.add("UpperArm_R", 16 * k, 0, 4 * k).add("LowerArm_R", 62 * k, 22 * k).add("Hand_R", -6 * k, 26 * k)
        p.add("UpperArm_L", 1.5 * math.sin(TAU * 2 * t)).add("LowerArm_L", 2 * math.sin(TAU * 2 * t - .6))
        p.curl("R", grip(t)).curl("L", 3 * math.sin(TAU * 2 * t))
        # the free leg gives way: heel up, foot a little out
        return stand(B, p, **{s: dict(pitch=-9 * free[s], yaw=(5 if s == "L" else -5) * free[s] * .8) for s in "LR"})
    return n, pose, None


# ------------------------------------------------------------------ jump
def jump(B):
    """On the spot: wind up, throw the arms, fly 0.42 m, take the fall with the knees, settle."""
    n = 54
    leave, touch = 15.0, 32.6  # frames; flight time follows from the height
    top = 9.81 * ((touch - leave) / FPS) ** 2 / 8

    def pose(t):
        f = t * n
        dip = curve((0, 0), (9, .195), (11, .19), (leave, -.055), (18, 0), (30, 0), (touch, -.030), (37, .185), (45, .035), (50, -.004), (n, 0))(f)
        wind = curve((0, 0), (9, 1), (leave, -.12), (23, .05), (touch, .10), (37, .85), (46, .1), (n, 0))(f)
        p = relaxed(0)
        u = min(1.0, max(0.0, (f - leave) / (touch - leave)))
        up = 4 * top * u * (1 - u)
        p.root(up - dip, -.02 * wind)
        p.add("Hips", 17 * wind).add("Spine", 13 * wind).add("Chest", 7 * wind).add("Neck", -8 * wind).add("Head", -16 * wind + 5 * math.sin(math.pi * u))
        # hands on a path beside the shoulders: back, up and out, balancing, down
        k = curve((0, 0), (7, 1), (43, 1), (n, 0))(f)
        for side, s in SIDES:
            g = f - (.5 if side == "L" else 0)
            out = curve((0, .13), (10, .17), (leave, .21), (21, .29), (28, .31), (touch, .28), (39, .20), (n, .13))(g)
            fwd = curve((0, .02), (5, -.08), (10.5, -.25), (12.5, -.10), (leave, .24), (21, .20), (28, .13), (touch, .19), (39, .10), (n, .03))(g)
            up_ = curve((0, -.39), (10.5, -.27), (12.5, -.34), (leave, -.12), (21, .10), (27, .06), (touch, -.10), (39, -.33), (n, -.39))(g)
            p.add("Shoulder_" + side, 0, 0, -s * 9 * max(0, min(1, (up_ + .35) / .45)))
            shoulder = B.sk.world(p, "UpperArm_" + side).translation
            reach_blend(B, p, side, shoulder + Vector((s * out, fwd, up_)), k, (s * .55, -1, -.55))
            p.curl(side, curve((0, 0), (10, 26), (20, -12), (30, -14), (38, 14), (n, 0))(f))
        feet = {}
        for side, s in SIDES:
            heel = curve((0, 0), (10.5, 0), (leave, -48), (17.5, -46), (25, -18), (30, -9), (touch, -13), (34.6, 0), (n, 0))(f)
            tuck = math.sin(math.pi * u) ** 1.3
            drag = .0 if u in (0, 1) else 1
            feet[side] = dict(lift=drag * up + tuck * (.085 if side == "R" else .055), pitch=heel, y=tuck * (.07 if side == "R" else -.06),
                              yaw=-STANCE[side]["yaw"] * .4 * wind)
        return stand(B, p, **feet)
    return n, pose, None


# ------------------------------------------------------------------ gestures
def reach_blend(B, p, side, target, k, elbow, palm=None, fingers=None):
    """Moves the wrist from where the pose has it towards the target, k = 0 .. 1, along an arc away from the body."""
    if k <= 0:
        return p
    q = Pose(p)
    start = wrist_of(B, p, side)
    s = 1 if side == "R" else -1
    way = start.lerp(Vector(target), k) + Vector((s * (.10 + .30 * max(0, W.W - 1)), .05 + .75 * max(0, W.D - 1), 0)) * math.sin(math.pi * k)
    B.sk.solve_arm(q, side, way, elbow, palm, fingers)
    # turn into the solved attitude instead of jumping there
    for bone in ("UpperArm_" + side, "LowerArm_" + side, "Hand_" + side):
        a, b = (Euler([math.radians(v) for v in x.get(bone, (0, 0, 0))]).to_quaternion() for x in (p, q))
        m = min(1.0, k * 2.2) if not bone.startswith("Hand") else k * k  # the wrist turns last
        p[bone] = tuple(math.degrees(v) for v in a.slerp(b, smooth(m)).to_euler('XYZ', Euler([math.radians(v) for v in q[bone]])))
    return p


def wave(B):
    """Greeting: weight onto the left leg, the hand rises beside the helmet and waves from the elbow, wrist and fingers trail."""
    n = 90
    k_ = curve((0, 0), (5, -.0), (19, 1), (66, 1), (84, .03), (n, 0))
    amp = curve((0, 0), (17, 0), (25, 1), (56, 1), (68, 0), (n, 0))

    def pose(t):
        f = t * n
        k, a = k_(f), amp(f)
        w = a * math.sin(TAU * (f - 17) / 13.5)
        l1, l2 = a * math.sin(TAU * (f - 17) / 13.5 - .7), a * math.sin(TAU * (f - 17) / 13.5 - 1.25)
        lead = k_(min(n, f + 3))
        p = relaxed(math.sin(TAU * t))
        p.root(-.008 * k, 0, -.034 * lead)
        p.add("Hips", 0, 2 * lead, 3.5 * lead).add("Spine", 0, 2 * lead, -4.5 * lead + .8 * w).add("Chest", -2 * k, 3 * k, -2.5 * k + .8 * l1)
        p.add("Neck", 0, 0, 2 * k).add("Head", -3 * k, 3 * k, 6.5 * k - 1.2 * l1)
        p.add("Shoulder_R", 0, 0, -11 * k)
        p.add("UpperArm_L", -3 * k, 0, 3 * k).add("LowerArm_L", 6 * k)
        tilt = .34 * l1
        reach_blend(B, p, "R", (.525 + .232 * (W.W - 1) + .06 * max(0, W.G - 1) + .060 * w, .120, 1.515 - .020 * w * w), k, (.75, -.15, -1), (0, 1, .05), (.12 + tilt, .06, 1))
        p.curl("R", -20 * k + 4 * l2, -6 * k).curl("L", 5 * k)
        return stand(B, p, R=dict(pitch=-11 * lead, yaw=-4 * lead))
    return n, pose, None


def pick_up(B):
    """Squats, takes something off the ground with the right hand, comes up with the back and looks at it."""
    n = 135
    low = curve((0, 0), (6, -.02), (26, 1), (43, 1), (70, 0), (n, 0))
    lean = curve((0, 0), (5, .04), (24, 1), (44, 1), (56, .62), (74, 0), (n, 0))
    down = curve((0, 0), (8, 0), (28, 1), (43, 1), (62, 0), (n, 0))
    show = curve((0, 0), (56, 0), (80, 1), (108, 1), (129, 0), (n, 0))
    shut = curve((0, 0), (16, 0), (26, -16), (31, -16), (39, 36), (112, 33), (128, 0), (n, 0))
    peek = curve((0, 0), (76, 0), (84, 1), (92, -.6), (100, .3), (110, 0), (n, 0))

    def pose(t):
        f = t * n
        d, e, k, s_ = low(f), lean(f), down(f), show(f)
        p = relaxed(math.sin(TAU * 1.5 * t))
        p.root(-.338 * d, .02 * e - .10 * d, .012 * d)
        p.add("Hips", 34 * e, -4 * e, 0).add("Spine", 26 * e, -5 * e, 4 * e).add("Chest", 16 * e, 8 * e + 5 * s_, 5 * e)
        look = curve((0, 0), (4, 9), (22, -14), (44, -20), (70, 12), (108, 11), (124, 0), (n, 0))(f)
        p.add("Neck", look * .4).add("Head", look, 6 * e - 14 * s_ + 4 * peek(f), 5 * s_ * peek(f) - 4 * s_)
        p.add("UpperArm_L", 26 * e, 0, 16 * e).add("LowerArm_L", 34 * e)
        reach_blend(B, p, "R", (.285 * W.W, .445 + .10 * (W.D - 1), .200 * W.G + .012 * math.sin(math.pi * min(1, max(0, (f - 28) / 12)))), k, (.7, -1, .1), (-.75, -.35, -.1), (-.12, .22, -1))
        hold_ = (.170 * W.W + .010 * peek(f), .365 + .15 * (W.D - 1), 1.165 + .008 * math.sin(TAU * f / 40))
        if s_ > 0:
            reach_blend(B, p, "R", hold_, s_, (.8, -.4, -1), (-.55, -.45 + .5 * peek(f), .85), (-.75, .65, .25))
        p.curl("R", shut(f))
        heel = -26 * smooth(d)
        return stand(B, p, L=dict(y=.055 * smooth(d) * 0, pitch=0, yaw=9 * d), R=dict(pitch=heel, y=0, yaw=2 * d))
    return n, pose, None


# ------------------------------------------------------------------ springs and baking
def pack_spring(B, poses, loop, hertz=3.4, damping=.20, gain=1.6):
    """Pitch and roll of the pack from the acceleration of the chest."""
    at = np.array([B.sk.world(p, "Chest").translation[:] for p in poses])
    n = len(poses)
    if loop:
        acc = (np.roll(at, -1, 0) - 2 * at + np.roll(at, 1, 0)) * FPS * FPS
    else:
        ext = np.concatenate([at[:1], at, at[-1:]])
        acc = (ext[2:] - 2 * ext[1:-1] + ext[:-2]) * FPS * FPS
    acc = np.clip(acc, -25, 25)
    w, sub = TAU * hertz, 8
    x, v = np.zeros(2), np.zeros(2)
    out = np.zeros((n, 2))
    for r in range(6 if loop else 1):
        for i in range(n):
            force = np.array([acc[i, 2] * gain + acc[i, 1] * gain, acc[i, 0] * gain * .8]) * TAU
            for _ in range(sub):
                v += (force - w * w * x - 2 * damping * w * v) / FPS / sub
                x += v / FPS / sub
            out[i] = x
    if not loop:
        fade = np.clip((n - 1 - np.arange(n)) / 8, 0, 1)[:, None]
        out *= fade
    return np.clip(out, -9, 9)


def clashes(F, name, poses, step):
    """How deep gloves reach into suit, belt and helmet, and the pack into the helmet; the boots into each other."""
    from mathutils.bvhtree import BVHTree
    obj = {o.name: o for o in F.objects}
    pairs = [("Handschuh_R", "Anzug"), ("Handschuh_L", "Anzug"), ("Handschuh_R", "Helm"), ("Handschuh_L", "Helm"), ("Handschuh_R", "Handschuh_L"),
             ("Handschuh_R", "Tasche_R"), ("Handschuh_L", "Tasche_L"), ("Behaelter_Deckel", "Helm"), ("Handschuh_R", "Funk_Rahmen"), ("Brustschild", "Oberschenkel_L"), ("Brustschild", "Oberschenkel_R"), ("Kinnschutz", "Brustschild"), *((a, b) for a in ("Handschuh_L", "Handschuh_R", "Behaelter_Deckel") for b in ("Grubenlampe_Gehaeuse", "Lampenbuegel", "Akku", "Antenne", "Stromkante_L", "Stromkante_R", "Ueberrollbuegel", "Strahler_aussen_Gehaeuse_L", "Strahler_aussen_Gehaeuse_R", "Brillenfassung_L", "Brillenfassung_R")), ("Filter", "Brustschild"), ("Filter", "Halskragen"), ("Funk_Rahmen", "Schulterplatte_R"), ("Armplatte_R", "Helm"), ("Armplatte_L", "Helm"), ("Handschuh_R", "Armplatte_R"), ("Handschuh_L", "Armplatte_L"), *((g + s, t) for s in "RL" for g, t in (("Handschuh_", "Oberschenkel_" + s), ("Handschuh_", "Brustpanzer"), ("Handschuh_", "Hueftpanzer"), ("Handschuh_", "Kappe"), ("Handschuh_", "Ohrmuschel_" + s), ("Handschuh_", "Schienbein_" + s), ("Handschuh_", "Kniescheibe_" + s))), ("Handschuh_R", "Schulterplatte_R"), ("Handschuh_L", "Schulterplatte_L"), ("Stiefel_R", "Stiefel_L"), ("Handschuh_R", "Stiefel_R"), ("Handschuh_L", "Stiefel_L")]
    pairs = [p for p in pairs if p[0] in obj and p[1] in obj and not (W.hard and p[1] == "Anzug")]  # hidden under the plates
    worst = {}
    for f in range(0, len(poses), step):
        bpy.context.scene.frame_set(f)
        dg = bpy.context.evaluated_depsgraph_get()
        trees, points = {}, {}
        for a, b in pairs:
            if b not in trees:
                trees[b] = BVHTree.FromObject(obj[b], dg)
            if a not in points:
                m = obj[a].evaluated_get(dg).to_mesh()
                co = np.empty(len(m.vertices) * 3, dtype=np.float32)
                m.vertices.foreach_get("co", co)
                points[a] = co.reshape(-1, 3)[::12]
                obj[a].evaluated_get(dg).to_mesh_clear()
            for co in points[a]:
                if a.startswith("Handschuh") and b == "Anzug" and (F.rig.pose.bones["Hand_" + a[-1]].matrix.inverted() @ Vector(co)).y < .035:
                    continue  # the glove sits in the sleeve
                at, normal, _, dist = trees[b].find_nearest(Vector(co), .12)
                if at and (Vector(co) - at).dot(normal) < -.6 * dist and dist > worst.get((a, b), (0, 0))[0]:
                    worst[a, b] = (dist, f)
    for (a, b), (d, f) in worst.items():
        if d > .004:
            print("CLASH %-9s %s in %s %.1f cm, frame %d" % (name, a, b, d * 100, f), flush=True)
            if b == "Anzug":
                bpy.context.scene.frame_set(f)
                hand = F.rig.pose.bones["Hand_" + a[-1]].head
                print("   wrist", [round(v, 2) for v in hand], "shoulder", [round(v, 2) for v in F.rig.pose.bones["UpperArm_" + a[-1]].head])


CLIPS = {"Stehen": (idle, True), "Gehen": (walk, True), "Rennen": (run, True), "Springen": (jump, False), "Winken": (wave, False),
         "Aufheben": (pick_up, False)}


def action(rig, name, poses, loop):
    """One keyed frame per picture, quaternions without jumps."""
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = act
    rows = poses + [poses[0]] if loop else poses
    base = rig.data.bones["Root"].matrix_local.to_3x3().inverted()
    last = {}
    for f, p in enumerate(rows):
        for pb in rig.pose.bones:
            pb.rotation_mode = 'QUATERNION'
            q = Euler([math.radians(v) for v in p.get(pb.name, (0, 0, 0))], 'XYZ').to_quaternion()
            if pb.name in last and last[pb.name].dot(q) < 0:
                q = -q
            last[pb.name] = q
            pb.rotation_quaternion = q
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
        x, y, z = p.get("Root@", (0, 0, 0))
        root = rig.pose.bones["Root"]
        root.location = base @ Vector((x, z, y))
        root.keyframe_insert("location", frame=f, group="Root")
    act.use_frame_range, act.frame_start, act.frame_end, act.use_cyclic = True, 0, len(rows) - 1, loop
    return act


def report(B, name, poses, loop, gait):
    """Measures: deepest sole, sliding of standing soles, largest turn of a joint between two frames."""
    n = len(poses)
    deep, jumpy = 0.0, (0, "")
    for p in poses:
        for side, _ in SIDES:
            sole = B.sole[side]
            m = B.sk.world(p, "Foot_" + side)
            pitch = math.degrees(math.asin(max(-1, min(1, (m @ B.sk.rest["Foot_" + side].inverted()).to_3x3().col[1].z))))
            t = B.sk.world(p, "Toe_" + side)
            bend = math.degrees(math.asin(max(-1, min(1, (t @ B.sk.rest["Toe_" + side].inverted()).to_3x3().col[1].z)))) - pitch
            deep = min(deep, m.translation.z - sole.height(pitch, bend))
    for i in range(n if loop else n - 1):
        a, b = poses[i], poses[(i + 1) % n]
        for bone in a:
            if bone != "Root@":
                qa, qb = (Euler([math.radians(v) for v in x.get(bone, (0, 0, 0))]).to_quaternion() for x in (a, b))
                d = math.degrees(qa.rotation_difference(qb).angle)
                d = min(d, 360 - d)
                if d > jumpy[0]:
                    jumpy = (d, "%s@%d" % (bone, i))
    if name == "Rennen":
        print("THIGH", [round(math.degrees(B.sk.world(poses[i], "UpperLeg_R").to_quaternion().rotation_difference(B.sk.world(poses[(i + 1) % n], "UpperLeg_R").to_quaternion()).angle)) for i in range(n)],
              "hip-ankle", [round((B.sk.world(p, "Foot_R").translation - B.sk.world(p, "UpperLeg_R").translation).length, 2) for p in poses])
    print("CLIP %-9s %3d frames, sole %.1f mm, fastest joint %.0f deg/frame %s" % (name, n, deep * 1000, jumpy[0], jumpy[1]), flush=True)


def bake(F, only=None, check=False):
    global CURL
    sole = next(o for o in F.objects if o.name == "Sohle_R")
    other = next(o for o in F.objects if o.name == "Sohle_L")
    B = G.Body(F.rig)
    B.sole = {"R": G.Sole(B.sk, "R", sole), "L": G.Sole(B.sk, "L", other)}
    # which way the fingers close: towards the palm, that is towards the body
    m = B.sk.world(Pose({"Fingers_R": (0, 0, -40.0)}), "Fingers_R")
    CURL = 1.0 if m.to_3x3().col[1].x < B.sk.rest["Fingers_R"].to_3x3().col[1].x else -1.0
    s = bpy.context.scene
    s.render.fps = FPS
    for name, (make, loop) in CLIPS.items():
        if only and name not in only:
            continue
        n, fn, gait = make(B)
        count = n if loop else n + 1
        poses = [fn(i / n) for i in range(count)]
        for p, (pitch, roll) in zip(poses, pack_spring(B, poses, loop)):
            p.add("BackpackSocket", float(pitch), 0, float(roll))
        if "Knee_R" in B.sk.rest:  # knee caps turn half as far as the knee
            for p in poses:
                for side, _ in SIDES:
                    p["Knee_" + side] = tuple(v * .5 for v in p.get("LowerLeg_" + side, (0, 0, 0)))
        report(B, name, poses, loop, gait)
        action(F.rig, name, poses, loop)
        if check:
            clashes(F, name, poses, max(1, len(poses) // 24))
    F.rig.animation_data.action = bpy.data.actions.get("Stehen")
    s.frame_start, s.frame_end = 0, 299
    s.frame_set(0)
