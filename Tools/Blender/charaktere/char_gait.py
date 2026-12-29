"""Leg motion from foot targets: planted feet, rolling soles, two-bone leg solution (used by char_anims.py).

Everything here works in armature space (Blender): x = right, y = forward, z = up, metres. Pose values stay the ones of
char_kit.apply_pose (degrees in the bone's local frame, "Root@" in Unity space). Joints come from the armature "Rig" and the
sole from the mesh "Body_LOD0" at bake time, so a change of proportions in char_specs.py needs no change here.

A gait is a cycle that starts with the touchdown of the left foot; the right foot follows half a cycle later. While a foot
stands, the ground carries it backwards under the figure at clip speed and the sole rolls without slipping (heel, flat, ball,
toe); in between it swings on a smooth arc. The pelvis hangs as high as both legs allow with a slightly bent knee.
"""
import bisect
import math

import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

TAU = 2 * math.pi
SIDES = (("L", -1), ("R", 1))
#: longest hip-ankle distance as a share of the straight leg: the knee never locks
REACH = 0.985
#: shortest one: thigh and shin never fold into each other (knee at about 130 degrees)
FOLD = 0.41


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


# ------------------------------------------------------------------ curves
class Curve:
    """Monotone cubic (PCHIP) through (t, value) keys: no overshoot between keys. Periodic with period 1 on request."""

    def __init__(self, keys, periodic=False):
        keys = sorted(keys)
        if periodic:
            keys = [(t - 1, v) for t, v in keys] + keys + [(t + 1, v) for t, v in keys]
        self.periodic = periodic
        self.t, self.v = [k[0] for k in keys], [k[1] for k in keys]
        n = len(keys)
        h = [self.t[i + 1] - self.t[i] for i in range(n - 1)]
        d = [(self.v[i + 1] - self.v[i]) / h[i] for i in range(n - 1)]
        m = [0.0] * n
        for i in range(1, n - 1):
            if d[i - 1] * d[i] > 0:
                w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
                m[i] = (w1 + w2) / (w1 / d[i - 1] + w2 / d[i])
        self.m = m

    def __call__(self, t):
        if self.periodic:
            t %= 1.0
        if t <= self.t[0]:
            return self.v[0]
        if t >= self.t[-1]:
            return self.v[-1]
        i = bisect.bisect_right(self.t, t) - 1
        h = self.t[i + 1] - self.t[i]
        return hermite(self.v[i], self.v[i + 1], self.m[i] * h, self.m[i + 1] * h, (t - self.t[i]) / h)


def hermite(a, b, ma, mb, u):
    u2, u3 = u * u, u * u * u
    return a * (2 * u3 - 3 * u2 + 1) + ma * (u3 - 2 * u2 + u) + b * (3 * u2 - 2 * u3) + mb * (u3 - u2)


# ------------------------------------------------------------------ skeleton
class Skeleton:
    """Rest matrices of the armature and the analytic leg solution."""

    def __init__(self, rig):
        bones = rig.data.bones
        self.rest = {b.name: b.matrix_local.copy() for b in bones}
        self.parent = {b.name: b.parent.name if b.parent else None for b in bones}
        self.rel = {n: (self.rest[p].inverted() @ self.rest[n] if p else self.rest[n]) for n, p in self.parent.items()}
        self.ankle = {s: self.rest["Foot_" + s].translation.copy() for s, _ in SIDES}
        self.ball = {s: self.rest["Toe_" + s].translation - self.ankle[s] for s, _ in SIDES}
        self.thigh, self.shin = {}, {}
        for s, _ in SIDES:
            hip, knee = self.rest["UpperLeg_" + s].translation, self.rest["LowerLeg_" + s].translation
            self.thigh[s], self.shin[s] = (knee - hip).length, (self.ankle[s] - knee).length

    def reach(self, side):
        return REACH * (self.thigh[side] + self.shin[side])

    def world(self, pose, bone):
        """Matrix of a bone under the pose (armature space)."""
        parent = self.parent[bone]
        m = (self.world(pose, parent) if parent else Matrix()) @ self.rel[bone]
        if parent is None:
            off = pose.get("Root@")
            if off:
                m = Matrix.Translation((off[0], off[2], off[1])) @ m
        e = pose.get(bone)
        return m @ Euler([math.radians(a) for a in e], 'XYZ').to_matrix().to_4x4() if e else m

    def hip_joint(self, pose, side):
        return self.world(pose, "Hips") @ self.rel["UpperLeg_" + side].translation

    def solve_leg(self, pose, side, ankle, yaw=0.0, pitch=0.0, bend=0.0, knee_out=0.0):
        """Sets thigh, shin, foot and toe so that the ankle sits at `ankle` and the foot keeps its world attitude: `yaw`
        turns it to the left, `pitch` lifts the toe, `bend` lifts the toes against the foot (degrees). `knee_out` turns
        the knee away from the body. Returns by how much the target was out of reach (metres)."""
        s = 1 if side == "R" else -1
        up, low, foot, toe = ("UpperLeg_" + side, "LowerLeg_" + side, "Foot_" + side, "Toe_" + side)
        hips = self.world(pose, "Hips")
        hip = hips @ self.rel[up].translation
        a, b = self.thigh[side], self.shin[side]
        d = ankle - hip
        dist = d.length
        short = max(0.0, dist - REACH * (a + b))
        dist = min(max(dist, FOLD * (a + b)), REACH * (a + b))
        d.normalize()
        # the knee points where pelvis and foot point on average
        front = (hips.to_3x3() @ self.rest["Hips"].to_3x3().inverted()) @ Vector((0, 1, 0))
        heading = math.atan2(-front.x, front.y) * 0.5 + math.radians(yaw) * 0.5 - s * math.radians(knee_out)
        # in the leg's own plane: forward for a hanging leg, down for a shin kicked up behind
        pole = Vector((math.cos(heading), math.sin(heading), 0.0)).cross(d).normalized()
        cos_hip = (a * a + dist * dist - b * b) / (2 * a * dist)
        along = a * cos_hip
        knee = hip + d * along + pole * math.sqrt(max(0.0, a * a - along * along))
        target = hip + d * dist

        def frame(y):
            x = y.cross(pole).normalized()
            z = x.cross(y)
            return Matrix((x, y, z)).transposed()

        thigh = frame((knee - hip).normalized())
        shin = frame((target - knee).normalized())
        turn = Matrix.Rotation(math.radians(yaw), 3, 'Z')
        foot_w = turn @ Matrix.Rotation(math.radians(pitch), 3, 'X') @ self.rest[foot].to_3x3()
        toe_w = turn @ Matrix.Rotation(math.radians(pitch + bend), 3, 'X') @ self.rest[toe].to_3x3()
        above = hips.to_3x3()
        for bone, m in ((up, thigh), (low, shin), (foot, foot_w), (toe, toe_w)):
            basis = (above @ self.rel[bone].to_3x3()).inverted() @ m
            # the same branch of the Euler angles on every frame, so the curves never jump
            near = Euler((-1.4 if bone == low else 0.0, 0.0, 0.0), 'XYZ')
            pose[bone] = tuple(math.degrees(v) for v in basis.to_euler('XYZ', near))
            above = m
        return short

    def solve_arm(self, pose, side, wrist, elbow, palm=None, fingers=None):
        """Sets upper arm, forearm and hand so that the wrist sits at `wrist`; `elbow` is the direction the elbow gives way
        to, `palm` the direction the palm faces and `fingers` the one the fingers point to (default: on with the forearm).
        For hands that meet, rest on something or reach a place on every build. Call it after the trunk is posed. Returns
        by how much the target was out of reach (metres)."""
        s = 1 if side == "R" else -1
        up, low, hand = ("UpperArm_" + side, "LowerArm_" + side, "Hand_" + side)
        base = self.world(pose, "Shoulder_" + side)
        shoulder = base @ self.rel[up].translation
        a = (self.rest[low].translation - self.rest[up].translation).length
        b = (self.rest[hand].translation - self.rest[low].translation).length
        d = Vector(wrist) - shoulder
        dist = d.length
        short = max(0.0, dist - REACH * (a + b))
        dist = min(max(dist, FOLD * (a + b)), REACH * (a + b))
        d.normalize()
        pole = Vector(elbow)
        pole = (pole - d * pole.dot(d)).normalized()
        along = (a * a + dist * dist - b * b) / (2 * dist)
        mid = shoulder + d * along + pole * math.sqrt(max(0.0, a * a - along * along))
        y1, y2 = (mid - shoulder).normalized(), (shoulder + d * dist - mid).normalized()
        hinge = y1.cross(y2).normalized()  # a bent elbow turns about +X

        def frame(y):
            return Matrix((hinge, y, hinge.cross(y))).transposed()

        def attitude(y, p):
            p = (p - y * p.dot(y)).normalized()
            return Matrix((y, p, y.cross(p))).transposed()

        chain = [(up, frame(y1)), (low, frame(y2))]
        if palm is not None:
            rest = self.rest[hand].to_3x3()
            y = Vector(fingers).normalized() if fingers is not None else y2
            chain.append((hand, attitude(y, Vector(palm)) @ attitude(rest.col[1].normalized(), Vector((-s, 0, 0))).transposed() @ rest))
        above = base.to_3x3()
        for bone, m in chain:
            basis = (above @ self.rel[bone].to_3x3()).inverted() @ m
            pose[bone] = tuple(math.degrees(v) for v in basis.to_euler('XYZ', Euler((0.0, 0.0, 0.0), 'XYZ')))
            above = m
        return short


# ------------------------------------------------------------------ sole
class Sole:
    """Underside of one boot as points relative to the ankle: forward, up, weight of the toe bone."""

    def __init__(self, sk, side, body=None):
        self.ball = sk.ball[side]
        ankle = sk.ankle[side]
        low = {}
        if body:
            names = {g.index: g.name for g in body.vertex_groups}
            for v in body.data.vertices:
                if v.co.z > 0.12:
                    continue
                w = {names.get(g.group): g.weight for g in v.groups}
                foot, toe = w.get("Foot_" + side, 0.0), w.get("Toe_" + side, 0.0)
                if foot + toe < 0.5:
                    continue
                toe /= foot + toe
                p = (v.co.y - ankle.y, v.co.z - ankle.z, toe)
                key = (round(p[0] / 0.008), round(toe * 8))
                if key not in low or p[1] < low[key][1]:
                    low[key] = p
        if not low:
            back, tip = -0.9 * ankle.z, self.ball.y + 0.17
            low = {i: (back + (tip - back) * i / 16, -ankle.z, 1.0 if back + (tip - back) * i / 16 > self.ball.y else 0.0)
                   for i in range(17)}
        pts = np.array(list(low.values()))
        self.y, self.z, self.w = pts[:, 0], pts[:, 1], pts[:, 2]
        self.flat = -float(self.z.min())

    def posed(self, pitch, bend):
        """(forward, up) of every point relative to the ankle (linear skinning, like the mesh)."""
        a, b = math.radians(pitch), math.radians(pitch + bend)
        by, bz = self.ball.y, self.ball.z
        y1, z1 = self.y * math.cos(a) - self.z * math.sin(a), self.y * math.sin(a) + self.z * math.cos(a)
        cy, cz = by * math.cos(a) - bz * math.sin(a), by * math.sin(a) + bz * math.cos(a)
        ty, tz = self.y - by, self.z - bz
        y2, z2 = cy + ty * math.cos(b) - tz * math.sin(b), cz + ty * math.sin(b) + tz * math.cos(b)
        return y1 + (y2 - y1) * self.w, z1 + (z2 - z1) * self.w

    def height(self, pitch, bend):
        """Ankle height at which the lowest point of the sole touches the ground."""
        return -float(self.posed(pitch, bend)[1].min())

    def ball_shift(self, pitch, bend=0.0):
        """Forward shift of the ankle that keeps the ball of the foot in place when the foot pitches about it."""
        a = math.radians(pitch)
        return self.ball.y - (self.ball.y * math.cos(a) - self.ball.z * math.sin(a))

    def roll(self, attitude, steps=96):
        """Rolls the sole over the ground without slipping. attitude(s) -> (pitch, bend) for s in 0..1. Returns the
        forward position of the ankle at each step, 0 where the foot stands flat (or in the middle of the roll)."""
        out, last = [0.0], None
        flat_at, flat = 0, 1e9
        for k in range(steps + 1):
            pitch, bend = attitude(k / steps)
            y, z = self.posed(pitch, bend)
            h = z - z.min()
            if last is not None:
                touch = np.exp(-(h + last[1]) / 0.0012)
                out.append(out[-1] - float(((y - last[0]) * touch).sum() / touch.sum()))
            last = (y, h)
            if abs(pitch) + 0.2 * abs(k / steps - 0.4) < flat:
                flat, flat_at = abs(pitch) + 0.2 * abs(k / steps - 0.4), k
        return [v - out[flat_at] for v in out]


def table(values, s):
    x = max(0.0, min(1.0, s)) * (len(values) - 1)
    i = min(int(x), len(values) - 2)
    return values[i] + (values[i + 1] - values[i]) * (x - i)


# ------------------------------------------------------------------ seat
class Seat:
    """What a sitting figure rests on: pelvis and thighs behind the hip joints. The thighs slope down to the knees in front
    of them (shins are short), there the padding gives way to the edge of a bench."""

    BONES = ("Hips", "UpperLeg_L", "UpperLeg_R")

    def __init__(self, sk, body):
        self.sk = sk
        names = {g.index: g.name for g in body.vertex_groups}
        co, weights = [], []
        for v in body.data.vertices:
            w = {names.get(g.group): g.weight for g in v.groups}
            row = [w.get(b, 0.0) for b in self.BONES]
            if sum(row) > 0.5:
                co.append((*v.co, 1.0))
                weights.append([x / sum(row) for x in row])
        self.co, self.w = np.array(co), np.array(weights)

    def lowest(self, pose, whole=False):
        """whole: the thighs in front of the hip joints count too (flat on the ground they carry the figure)."""
        out = np.zeros((len(self.co), 3))
        for k, b in enumerate(self.BONES):
            m = np.array(self.sk.world(pose, b) @ self.sk.rest[b].inverted())
            out += self.w[:, k:k + 1] * (self.co @ m.T)[:, :3]
        return float(out[whole | (out[:, 1] <= self.sk.hip_joint(pose, "R").y), 2].min())


# ------------------------------------------------------------------ body: skeleton and soles of the figure being baked
class Body:
    def __init__(self, rig, mesh=None):
        self.sk = Skeleton(rig)
        self.seat = Seat(self.sk, mesh) if mesh else None
        self.sole = {s: Sole(self.sk, s, mesh) for s, _ in SIDES}

    @staticmethod
    def current():
        """The figure in the scene. Read from the model on purpose: proportions belong to char_specs.py."""
        rig = bpy.data.objects.get("Rig")
        if not rig:
            raise RuntimeError("char_gait: armature 'Rig' missing, build the figure before its clips")
        return Body(rig, bpy.data.objects.get("Body_LOD0"))

    def plant(self, pose, feet=None, knee_out=2.0):
        """Both feet at their rest place on the ground, whatever the pelvis does. feet: side -> dict(x, y, lift, yaw,
        pitch, bend): offsets in metres and degrees; a pitched foot pivots about its ball (pitch < 0) or its heel."""
        for side, s in SIDES:
            f = (feet or {}).get(side, {})
            pitch, yaw = f.get("pitch", 0.0), f.get("yaw", 0.0)
            bend = f.get("bend", min(40.0, max(0.0, -pitch)))
            sole = self.sole[side]
            fwd = f.get("y", 0.0) + (sole.ball_shift(pitch) if pitch < 0 else 0.0)
            a = self.sk.ankle[side]
            rad = math.radians(yaw)
            ankle = Vector((a.x + f.get("x", 0.0), a.y + fwd, f.get("lift", 0.0) + sole.height(pitch, bend)))
            if yaw:
                # turn about the ball: the foot does not slide off its place
                b = sole.ball.y
                ankle.x += b * math.sin(rad)
                ankle.y += b * (1 - math.cos(rad))
            self.sk.solve_leg(pose, side, ankle, yaw, pitch, bend, knee_out)
        return pose

    def sit(self, pose, height, feet, knee_out=2.0):
        """Lowers the figure until seat and thighs rest at `height` above the ground, feet planted as in plant()."""
        # start low: with the thighs level, not hanging like a standing figure's
        x, _, z = pose.get("Root@", (0.0, 0.0, 0.0))
        pose["Root@"] = (x, height + 0.12 - self.sk.rest["UpperLeg_R"].translation.z, z)
        for _ in range(12):
            self.plant(pose, feet, knee_out)
            gap = self.seat.lowest(pose, height == 0) - height
            if abs(gap) < 0.0002:
                break
            x, y, z = pose.get("Root@", (0.0, 0.0, 0.0))
            pose["Root@"] = (x, y - gap, z)
        return self.plant(pose, feet, knee_out)


# ------------------------------------------------------------------ gait
class Gait:
    """One walking or running cycle.

    speed (m/s), frames, stance (frames a foot stands), fps; heading = direction of travel in armature space (x, y);
    pitch / lift = keys (s in the stance, degrees) and (u in the swing, ...); toe = largest toe bend; retract = share of the
    ground speed the foot keeps at both ends of the swing; bob > 0 raises the pelvis over the standing foot (walk),
    bob < 0 drops it there (run); shift = side -> offset of the footprint line (x, y); ease = side -> early (> 1) or late (< 1) swing, 1 = even; hover = height of the standing sole:
    joints interpolated between two frames move the foot on an arc that dips by up to 2 cm at a sprint, so the keys share
    that error above and below the ground."""

    def __init__(self, body, speed, frames, stance, fps, heading=(0, 1), pitch_stance=(), pitch_swing=(), lift=(),
                 toe=42.0, retract=(0.35, 0.35), bob=0.0, bob_phase=0.0, top=-0.012, centre=None, shift=None, yaw=0.0, swing_out=0.012,
                 knee_out=3.0, hover=0.0, ease=None):
        self.body, self.speed, self.frames, self.fps = body, speed, frames, fps
        self.period = frames / fps
        self.sf = stance / frames
        self.stride = speed * self.period
        self.heading = Vector((heading[0], heading[1], 0)).normalized()
        self.toe, self.retract, self.bob, self.bob_phase, self.top = toe, retract, bob, bob_phase, top
        self.shift = shift or {}
        self.yaw, self.swing_out, self.knee_out = yaw, swing_out, knee_out
        sf = self.sf
        self.pitch = Curve([(s * sf, v) for s, v in pitch_stance] + [(sf + u * (1 - sf), v) for u, v in pitch_swing], True)
        self.hover, self.ease = hover, ease or {}
        self.lift = Curve([(0, hover), *lift, (1, hover)])
        self.rolled = {side: body.sole[side].roll(self.attitude) for side, _ in SIDES}
        self.centre, self.base = centre, 0.0
        self.upper = lambda t: {}

    # -- foot attitude
    def attitude(self, s):
        """(pitch, bend) in the stance, s in 0..1: the toes stay on the ground while the heel rises."""
        pitch = self.pitch(min(s, 0.99999) * self.sf)
        return pitch, min(self.toe, max(0.0, -pitch))

    def phase(self, side, t):
        return (t if side == "L" else t + 0.5) % 1.0

    def foot(self, side, t):
        """(ankle, pitch, bend, standing) of a foot at cycle time t."""
        q = self.phase(side, t)
        body, sf = self.body, self.sf
        travel = self.stride * sf  # the ground passes this far under the figure while the foot stands
        rolled = self.rolled[side]
        out = 0.0
        if q < sf:
            s = q / sf
            pitch, bend = self.attitude(s)
            along, roll, lift = travel * (0.5 - s), table(rolled, s), self.hover
        else:
            u = (q - sf) / (1 - sf)
            pitch = self.pitch(q)
            first = self.attitude(0.0)[1]
            bend = self.attitude(1.0)[1] * (1 - smooth(u / 0.55)) + first * smooth((u - 0.6) / 0.4)
            pull = self.stride * (1 - sf)
            e = self.ease.get(side, 1.0)
            v = 1 - (1 - u) ** e if e > 1 else u ** (2 - e)
            along = hermite(-travel / 2, travel / 2, -pull * self.retract[0], -pull * self.retract[1], v)
            roll = rolled[-1] + (rolled[0] - rolled[-1]) * smooth(u)
            lift = self.lift(u)
            out = self.swing_out * math.sin(math.pi * u) ** 2
        sx, sy = self.shift.get(side, (0.0, 0.0))
        turn = Matrix.Rotation(math.radians(self.yaw), 3, 'Z')
        rest = body.sk.ankle[side]
        ankle = turn @ Vector((rest.x + (out if side == "R" else -out), rest.y + roll, 0.0))
        ankle += self.heading * along + Vector((sx, sy + (self.centre or 0.0), 0.0))
        ankle.z = lift + body.sole[side].height(pitch, bend)
        return ankle, pitch, bend, q < sf

    # -- pelvis height
    def bounce(self, t):
        """Vertical path of the pelvis without its mean height; phase 0 = middle of the left stance."""
        return self.bob * math.cos(2 * TAU * (t - self.sf / 2 - self.bob_phase))

    def fit(self, upper, samples=96):
        """Finds the fore-aft place of the footprints and the highest pelvis at which every standing foot is in reach.
        upper(t) -> pose with everything but the legs and the pelvis height."""
        self.upper = upper
        poses = [upper(k / samples) for k in range(samples)]
        hips = [{s: self.body.sk.hip_joint(p, s) for s, _ in SIDES} for p in poses]

        def height(centre):
            self.centre = centre
            best = 1e9
            for k in range(samples + 1):
                t = k / samples
                for side, _ in SIDES:
                    q = self.phase(side, t)
                    ankle, _, _, standing = self.foot(side, t)
                    if not standing and q < 0.97:
                        continue
                    h = hips[k % samples][side]
                    room = self.body.sk.reach(side) ** 2 - (ankle.x - h.x) ** 2 - (ankle.y - h.y) ** 2
                    best = min(best, ankle.z + (math.sqrt(room) if room > 0 else room) - h.z - self.bounce(t))
            return best

        if self.centre is None:
            self.centre = max((c / 200 for c in range(-40, 41)), key=height)
        self.base = min(self.top, height(self.centre))
        return self

    def pose(self, t):
        p = self.upper(t % 1.0)
        p.root(self.base + self.bounce(t))
        for side, _ in SIDES:
            ankle, pitch, bend, _ = self.foot(side, t)
            self.body.sk.solve_leg(p, side, ankle, self.yaw, pitch, bend, self.knee_out)
        return p

    def meta(self):
        """What the clip check needs: speed, direction of travel (armature space) and the stance windows in frames."""
        n = self.frames
        return {"speed": self.speed, "heading": (self.heading.x, self.heading.y),
                "stance": [("L", 0.0, self.sf * n), ("R", 0.5 * n, (0.5 + self.sf) * n)]}
