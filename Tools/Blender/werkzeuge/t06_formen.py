"""Shapes and rig maths shared by the two sounding / burning alien tools t06 (Resonanzgabel) and t07 (Plasma-Peitsche).

Shapes return (vertices, faces) for LodPart.add, all in Unity space. The rig part repeats Player/ToolRig.cs, so the preview
take of the FBX and the review pictures show exactly the motion of the game (envelopes drive, shot, charge, mark).
"""
import math

import bpy
from mathutils import Matrix, Quaternion, Vector

import werkzeug_kit as K

TAU = 2 * math.pi


# ------------------------------------------------------------------ shapes
def smooth(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def keyed(rows, s):
    """Smooth value of a table ((s, value), ...) at s."""
    if s <= rows[0][0]:
        return rows[0][1]
    for (a, x), (b, y) in zip(rows, rows[1:]):
        if s <= b:
            return x + (y - x) * smooth((s - a) / (b - a))
    return rows[-1][1]


def oval(hx, hy, n, power=2.0, turn=0.0):
    """Closed outline of n points; power 2 = ellipse, higher = squarer, lower = sharper."""
    out = []
    for k in range(n):
        a = TAU * k / n + turn
        x, y = math.cos(a), math.sin(a)
        r = (abs(x) ** power + abs(y) ** power) ** (-1 / power)
        out.append((hx * r * x, hy * r * y))
    return out


def loft_z(rows, n, power=2.0, steps=5):
    """Body along +Z: rows (z, centre x, centre y, half x, half y), smoothly joined."""
    line = K.catmull(rows, steps) if steps > 1 else list(rows)
    return K.geo_loft([[(cx + x, cy + y, z) for x, y in oval(max(hx, 3e-4), max(hy, 3e-4), n, power)] for z, cx, cy, hx, hy in line])


def cord(points, radius, n=6, flat=1.0, out=None, closed=False, ends=0.25):
    """Rounded cord through points. radius = number or function of s in 0..1; flat = height over the surface / width;
    out(i) = the direction the flat side looks to (a function of the point number, or None = round)."""
    pts = [Vector(p) for p in points]
    m = len(pts)
    rings, side = [], None
    for i, p in enumerate(pts):
        s = i / (m if closed else m - 1)
        a, b = (pts[i - 1], pts[(i + 1) % m]) if closed else (pts[max(0, i - 1)], pts[min(m - 1, i + 1)])
        t = (b - a).normalized()
        if out:
            up = Vector(out(i))
        else:
            up = side.cross(t) * -1 if side else (Vector((0, 1, 0)) if abs(t.y) < 0.9 else Vector((1, 0, 0)))
        up = (up - t * up.dot(t)).normalized()
        side = up.cross(t).normalized()
        r = radius(s) if callable(radius) else radius
        if not closed and ends < 1:
            r *= ends if i in (0, m - 1) else 1.0
        rings.append([p + side * (r * x) + up * (r * flat * y) for x, y in K.circle(1, n)])
    return K.geo_loft(rings, closed=closed)


def line_on(tube, rows, width, n=5, steps=4, lift=0.0, flat=0.8, ends=0.8):
    """Cord lying on a K.Tube: rows (u, angle); even width, a little slimmer towards both ends."""
    path = K.catmull(rows, steps)
    return cord([tube.at(u, deg, lift) for u, deg in path], lambda s: width / 2 * max(0.6, math.sin(math.pi * min(max(s, 0.02), 0.98)) ** 0.3), n, flat, lambda i: tube.normal(*path[i]), ends=ends)


def collar(hx, hy, profile, n, at=(0, 0, 0)):
    """Ring round an oval bar along Z: hx, hy = its inner half axes, profile = closed loop of (distance outwards, z)."""
    m, verts, faces = len(profile), [], []
    for k in range(n):
        a = TAU * k / n
        for d, z in profile:
            verts.append((at[0] + (hx + d) * math.cos(a), at[1] + (hy + d) * math.sin(a), at[2] + z))
    for k in range(n):
        q = (k + 1) % n
        faces += [(k * m + i, q * m + i, q * m + (i + 1) % m, k * m + (i + 1) % m) for i in range(m)]
    return verts, faces


def two_sided(part, geo, cells, outer, inner, keep=True):
    """A geo_plate whose inner side has its own colour (the faces come in pairs front, back)."""
    start = len(part.bm.faces)
    part.add(geo, None, outer, keep=keep)
    slot = part._slot(inner)
    part.bm.faces.ensure_lookup_table()
    for i in range(start + 1, start + 2 * cells, 2):
        part.bm.faces[i].material_index = slot


def moved(geo, matrix):
    return [tuple(matrix @ Vector(v)) for v in geo[0]], geo[1]


# ------------------------------------------------------------------ rig (Player/ToolRig.cs)
def channel(part, kind, by, axis=None, idle=None, work=None, pulse=(0, 0), hz=(0, 0), phase=0.0):
    """One RIG row. The idle base is shifted so that a wave with a phase starts in the modelled pose."""
    rest = 1 if kind == "scale" else 0
    idle = rest if idle is None else idle
    work = idle if work is None else work
    row = {"part": part, "kind": kind, "by": by, "idle": idle, "work": work}
    if kind not in ("glow", "spin"):
        row["idle"] = round(idle - pulse[0] * math.sin(TAU * phase), 5)
    if axis is not None:
        row["axis"] = [round(c, 5) for c in axis]
    if any(pulse):
        row.update(pulse_idle=pulse[0], pulse_work=pulse[1], hz_idle=hz[0], hz_work=hz[1], phase=round(phase % 1.0, 4))
    return row


class Sim:
    """ToolRig in Python: aim(on), strike(), step(dt), values in the order of the rig. sustain = seconds one use lasts (sweep)."""

    def __init__(self, rig, profile, recharge, sustain=0.0):
        self.rig, self.p, self.recharge = rig, dict(profile), recharge
        for k, v in (("spin_up", 0.4), ("spin_down", 1.0), ("hold", 0.3), ("shot_rise", 0.08), ("shot_fall", 0.4), ("mark_rise", 0.4), ("mark_fall", 1.2)):
            self.p.setdefault(k, v)
        self.plateau = max(0.0, sustain - self.p["shot_rise"])
        self.drive, self.since, self.acc = 0.0, None, [0.0] * len(rig)
        self.aiming, self.aimed, self.shot_from, self.charge_from = False, 0.0, 0.0, 0.0
        hidden = {c["part"] for c in rig if c["kind"] == "scale" and c["by"] == "shot" and c["idle"] <= 0}
        self.travels = hidden & {c["part"] for c in rig if c["by"] == "charge"}     # start anew at every use

    def aim(self, on):
        self.aiming = on

    def strike(self):
        self.shot_from, self.charge_from = self.weight("shot"), self.weight("charge")
        self.since = 0.0

    def weight(self, by, part=None):
        new = part in self.travels
        if by == "drive":
            return smooth(self.drive)
        if by == "mark":
            return min(smooth(self.aimed), 1 - self.weight("shot"))
        if self.since is None:
            return 1.0 if by == "charge" else 0.0
        rise, fall = self.p["shot_rise"], self.p["shot_fall"]
        if by == "charge":
            refill = smooth(self.since / self.recharge)
            return refill if new else max(refill, self.charge_from * smooth(1 - self.since / rise))
        if self.since < rise:
            start = 0.0 if new else self.shot_from
            return start + (1 - start) * smooth(self.since / rise)
        return smooth(1 - max(0.0, self.since - rise - self.plateau) / fall)

    def step(self, dt, sub=16):
        h = dt / sub
        for _ in range(sub):
            busy = self.since is not None and self.since < self.p["hold"] + self.plateau
            self.drive = min(1.0, self.drive + h / self.p["spin_up"]) if busy else max(0.0, self.drive - h / self.p["spin_down"])
            self.aimed = min(1.0, self.aimed + h / self.p["mark_rise"]) if self.aiming else max(0.0, self.aimed - h / self.p["mark_fall"])
            for i, c in enumerate(self.rig):
                w = self.weight(c.get("by", "drive"), c["part"])
                a, b = (c["idle"], c["work"]) if c["kind"] == "spin" else (c.get("hz_idle", 0), c.get("hz_work", 0))
                self.acc[i] += (a + (b - a) * w) * h
            if self.since is not None:
                self.since += h

    def values(self):
        out = []
        for i, c in enumerate(self.rig):
            if c["kind"] == "spin":
                out.append(self.acc[i] % 360)
                continue
            w = self.weight(c.get("by", "drive"), c["part"])
            p = c.get("pulse_idle", 0) + (c.get("pulse_work", 0) - c.get("pulse_idle", 0)) * w
            out.append(c["idle"] + (c["work"] - c["idle"]) * w + p * math.sin(TAU * (self.acc[i] + c.get("phase", 0))))
        return out


# how a use can run: aimed before the first strike, aimed again after it, number of uses in a row
USES = {"loose": (False, False, 1), "armed": (True, False, 1), "held": (True, True, 3)}


def play(sim, use, times):
    """Runs one way of USES and yields (time, values); the first strike is at 0, preparation starts 1 s before."""
    before, after, uses = USES[use]
    now, struck, dt = -1.0, 0, 1 / 240
    sim.aim(before)
    for time in sorted(times):
        while now < time - 1e-9:
            fires = struck < uses and now >= struck * sim.recharge - 1e-9
            if fires:
                sim.strike()
                struck += 1
            sim.aim(before if not struck else after and not fires)      # not aiming in the frame of the strike, as in the game
            h = min(dt, time - now)
            if now < 0:
                h = min(h, -now)
            sim.step(h, 2)
            now += h
            if abs(now) < 1e-9:
                now = 0.0
        yield time, sim.values()


def poses(rig, profile, recharge, times, skip=(), use="loose", sustain=0.0):
    """Poses for AUDIT_GROUPS: where all parts really stand at `times` (skip = energy without a body)."""
    out = []
    for time, values in play(Sim(rig, profile, recharge, sustain), use, times):
        turns, slides, scales = {}, {}, {}
        for c, v in zip(rig, values):
            name, axis = c["part"], c.get("axis") or ((1, 1, 1) if c["kind"] == "scale" else (0, 0, 1))
            if name in skip or c["kind"] == "glow":
                continue
            if c["kind"] in ("spin", "swing"):          # several channels of one part share their axis
                turns[name] = (axis, turns.get(name, (axis, 0))[1] + v)
            elif c["kind"] == "slide":
                slides[name] = tuple(Vector(slides.get(name, (0, 0, 0))) + Vector(axis) * v)
            else:
                scales[name] = tuple(o * (1 + abs(a) * (v - 1)) for o, a in zip(scales.get(name, (1, 1, 1)), axis))
        out.append({"name": f"{use} {time:.2f} s", "turns": turns, "slides": slides, "scales": scales})
    return tuple(out)


def place(t, rig, values, seeds=(), idle=False):
    """Puts the parts where ToolRigBinding.Apply would. seeds = effect parts that keep at least their modelled (tiny) size, as
    a take must not scale to 0; idle = their place does not count."""
    parts = {p.name: p for p in t.parts}
    turn, shift, size = {}, {}, {}
    for c, v in zip(rig, values):
        name, axis = c["part"], Vector(c.get("axis") or ((1, 1, 1) if c["kind"] == "scale" else (0, 0, 1)))
        if c["kind"] in ("spin", "swing"):      # the kit's B() is a mirror: Unity's AngleAxis(v) is a turn of -v here
            turn[name] = turn.get(name, Quaternion()) @ Quaternion(K.B_axis(axis), math.radians(-v))
        elif c["kind"] == "slide":
            shift[name] = shift.get(name, Vector()) + axis * (0.0 if idle and name in seeds else v)
        elif c["kind"] == "scale":
            f = max(1e-4, v) - 1
            old = size.get(name, Vector((1, 1, 1)))
            size[name] = Vector([o * (1 + abs(a) * f) for o, a in zip(old, axis)])
    for name in {**turn, **shift, **size}:
        p = parts[name]
        o = p.obj
        o.rotation_quaternion = turn.get(name, Quaternion())
        o.location = K.B(p.pivot) - (K.B(p.parent.pivot) if p.parent else Vector()) + K.B(shift.get(name, Vector()))
        s = size.get(name, Vector((1, 1, 1)))
        if name in seeds:
            s = Vector((1, 1, 1)) if idle else Vector([max(1.0, c) for c in s])
        o.scale = K.B(s)
    return set(turn), set(shift), set(size)


def animate(t, rig, profile, recharge, idle_end, armed_end, end, seeds=(), prefix="Werkzeug", sustain=0.0):
    """Take: Idle 0..idle_end (one loop, frame 0 = rest pose), Vorbereiten ..armed_end (aim held), Einsatz ..end (one use)."""
    sim = Sim(rig, profile, recharge, sustain)
    parts = {p.name: p.obj for p in t.parts}
    for f in range(end + 1):
        if f == idle_end:
            sim.acc = [0.0] * len(rig)          # the idle waves and turns have closed their circle
            sim.aim(True)
        if f == armed_end:
            sim.aim(False)
            sim.strike()
        turn, shift, size = place(t, rig, sim.values(), seeds, idle=f <= armed_end)
        for names, path in ((turn, "rotation_quaternion"), (shift, "location"), (size, "scale")):
            for name in names:
                parts[name].keyframe_insert(path, frame=f)
        sim.step(1 / K.FPS)
    t.section("Idle", 0, True)
    t.section("Vorbereiten", idle_end, False)
    t.section("Einsatz", armed_end, False)
    t.end(end)
    t.name_actions(prefix)
    t.scene.frame_set(0)
    bpy.context.view_layer.update()
