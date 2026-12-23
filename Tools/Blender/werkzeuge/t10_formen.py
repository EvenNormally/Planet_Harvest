"""Shapes and rig playback shared by t10_nanit_schwarm.py and t11_singularitaets_werfer.py (no tool module of its own).

    limb      organic tube with free sections and round noses (grips, arms, horns, rails)
    pillow    thick curved shell with a fully rounded rim (scales, petals, membranes)
    arc_limb  limb bent round an axis, closed or open (rings, collars)
    tint      hues that drift over a shell, written into the vertex colours (the game draws those)
    Rig       plays RIG exactly like Assets/_Game/Player/ToolRig.cs: pose(...) for stills, take(...) for the clips

All coordinates are Unity space (x right, y up, z forward).
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K

TAU = 2 * math.pi


def smooth(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def lerp(a, b, f):
    return a + (b - a) * f


def curve(rows, n):
    """Catmull-Rom line through rows of any dimension, n pieces in all."""
    P = [Vector(r) for r in rows]
    P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    spans = len(rows) - 1
    out = []
    for i in range(n + 1):
        u = i / n * spans
        k = min(int(u), spans - 1)
        s = u - k
        a, b, c, d = P[k:k + 4]
        out.append(0.5 * ((2 * b) + (c - a) * s + (2 * a - 5 * b + 4 * c - d) * s * s + (3 * b - a - 3 * c + d) * s ** 3))
    return out


def track(rows, n=60):
    """Smooth function of 0..1 through equally spaced values (numbers or tuples)."""
    single = not hasattr(rows[0], "__len__")
    line = curve([(r, 0.0) if single else r for r in rows], n)

    def at(s):
        x = max(0.0, min(1.0, s)) * n
        i = min(int(x), n - 1)
        v = line[i].lerp(line[i + 1], x - i)
        return v[0] if single else v
    return at


def outline(n, e=2.0, turn=0.0):
    """Unit superellipse, n points; e = 2 circle, larger = squarer."""
    out = []
    for k in range(n):
        a = TAU * (k + turn) / n
        c, s = math.cos(a), math.sin(a)
        out.append((math.copysign(abs(c) ** (2 / e), c), math.copysign(abs(s) ** (2 / e), s)))
    return out


def frame(origin, x, y, z):
    m = Matrix((Vector(x).normalized(), Vector(y).normalized(), Vector(z).normalized())).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def look(origin, forward, up=(0, 1, 0)):
    """Matrix with local +Z along forward and local +Y towards up."""
    z = Vector(forward).normalized()
    x = Vector(up).cross(z)
    x = x.normalized() if x.length > 1e-6 else Vector((1, 0, 0))
    return frame(origin, x, z.cross(x), z)


NOSE = {0: (), 1: (0.72,), 2: (0.45, 0.85), 3: (0.32, 0.66, 0.90)}


def limb(rows, n, sides, e=2.0, side=(1, 0, 0), nose=2, twist=None, blunt=(True, True)):
    """Body along rows (x, y, z, half width along `side`, half height across). nose = rings of the round ends, blunt = which
    ends get one (the other end stays a flat cap, for ends that sink into another shape). side may be a function of s."""
    line = curve(rows, n)
    sec = outline(sides, e)
    rings = []
    for i, r in enumerate(line):
        p, hw, hh = Vector(r[:3]), max(3e-4, r[3]), max(3e-4, r[4])
        t = (Vector(line[min(i + 1, n)][:3]) - Vector(line[max(i - 1, 0)][:3])).normalized()
        ref = Vector(side(i / n) if callable(side) else side)
        a = (ref - t * ref.dot(t)).normalized()
        b = t.cross(a)
        if twist:
            w = math.radians(twist(i / n))
            a, b = a * math.cos(w) + b * math.sin(w), b * math.cos(w) - a * math.sin(w)
        reach = min(hw, hh)
        steps = [(1.0, 0.0)]
        if i == 0 and blunt[0]:
            steps = [(f, -reach * math.sqrt(1 - f * f)) for f in NOSE[nose]] + steps
        if i == n and blunt[1]:
            steps = steps + [(f, reach * math.sqrt(1 - f * f)) for f in reversed(NOSE[nose])]
        for f, along in steps:
            rings.append([tuple(p + t * along + a * (hw * f * x) + b * (hh * f * y)) for x, y in sec])
    return K.geo_loft(rings)


def arc_limb(centre, axis, radius, a0, a1, n, sides, hw, hh, e=2.0, ref=None, nose=2, lift=None, tilt=0.0, drift=None):
    """Limb bent round `axis` through `centre` from angle a0 to a1 (degrees, 0 = direction ref). hw = half width along the axis,
    hh = half height along the radius (numbers or functions of s), lift = extra radius and drift = shift along the axis
    (functions of s), tilt = turn of the section in degrees (a hoop turns into a flared collar). A full turn closes."""
    z = Vector(axis).normalized()
    x = Vector(ref) if ref is not None else z.orthogonal()
    x = (x - z * x.dot(z)).normalized()
    y = z.cross(x)
    closed = abs(a1 - a0) >= 360 - 1e-6
    sec = outline(sides, e)
    ct, st = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))

    def ring(s, f=1.0, along=0.0):
        a = math.radians(lerp(a0, a1, s))
        d, t = x * math.cos(a) + y * math.sin(a), y * math.cos(a) - x * math.sin(a)
        w, h = (hw(s) if callable(hw) else hw), (hh(s) if callable(hh) else hh)
        r = radius + (lift(s) if lift else 0.0)
        o = Vector(centre) + d * r + z * (drift(s) if drift else 0.0) + t * (along * min(w, h))
        return [tuple(o + d * (h * f * q * ct + w * f * p * st) + z * (w * f * p * ct - h * f * q * st)) for p, q in sec]
    if closed:
        return K.geo_loft([ring(i / n) for i in range(n)], closed=True)
    ends = [(f, -math.sqrt(1 - f * f)) for f in NOSE[nose]]
    rings = [ring(0, f, a) for f, a in ends] + [ring(i / n) for i in range(n + 1)] + [ring(1, f, -a) for f, a in reversed(ends)]
    return K.geo_loft(rings)


def rim_steps(n, rim, steps):
    """(position 0..1, share of the thickness): extra samples where the edge rounds off over `rim`."""
    out = [(rim * (1 - math.cos(a)), math.sin(a)) for a in (math.pi / 2 * i / steps for i in range(steps))]
    return out + [(rim + (1 - 2 * rim) * i / n, 1.0) for i in range(n + 1)] + [(1 - s, f) for s, f in reversed(out)]


def pillow(surf, thick, nu, nv, rim=(0.1, 0.1), steps=2, relief=None):
    """Thick shell with a round rim: surf(u, v) -> (point, outward normal); thick = whole thickness (number or function),
    relief(u, v) = extra height of the outside."""
    us, vs = rim_steps(nu, rim[0], steps), rim_steps(nv, rim[1], steps)
    verts, outer, inner = [], {}, {}
    for i, (u, fu) in enumerate(us):
        for j, (v, fv) in enumerate(vs):
            p, n = surf(u, v)
            p, n = Vector(p), Vector(n).normalized()
            f = fu * fv
            t = (thick(u, v) if callable(thick) else thick) * 0.5 * f
            outer[i, j] = inner[i, j] = len(verts)
            verts.append(tuple(p + n * (t + (relief(u, v) * f if relief else 0.0))))
            if f > 1e-6:
                inner[i, j] = len(verts)
                verts.append(tuple(p - n * t))
    faces = []
    for i in range(len(us) - 1):
        for j in range(len(vs) - 1):
            faces.append((outer[i, j], outer[i + 1, j], outer[i + 1, j + 1], outer[i, j + 1]))
            faces.append((inner[i, j], inner[i, j + 1], inner[i + 1, j + 1], inner[i + 1, j]))
    return verts, faces


def cell(radius, z0, z1, n=6, dome=0.0, bevel=0.12, dimple=0.0):
    """Hexagonal comb cell along local Z from z0 to z1 with chamfered ends; dome = height of the cap, dimple = depth of its middle."""
    r, q = radius, radius * (1 - bevel)
    c = radius * bevel
    low, high = [(0, z0 - dome), (q, z0), (r, z0 + c)], [(r, z1 - c), (q, z1), (0, z1 + dome)]
    if dimple > 0:
        low = [(0, z0 + dimple), (q * 0.45, z0 + dimple), (q * 0.72, z0)] + low[1:]
        high = high[:2] + [(q * 0.72, z1), (q * 0.45, z1 - dimple), (0, z1 - dimple)]
    return K.geo_lathe_z(low + high, n, offset=0.0)


def tint(tool, fields):
    """fields = {palette name: function(point, normal, colour) -> colour}, points in Unity space at rest. Writes the vertex colours
    of every level and lets the preview materials read them."""
    for o in tool.root.children_recursive:
        if o.type != 'MESH':
            continue
        me = o.data
        names = [m.name[3:] for m in me.materials]
        if not any(n in fields for n in names):
            continue
        col = me.color_attributes["Col"]
        data = [0.0] * (len(me.loops) * 4)
        col.data.foreach_get("color_srgb", data)
        mw = o.matrix_world
        rot = mw.to_3x3().normalized()
        seen = {}
        for poly in me.polygons:
            name = names[poly.material_index]
            if name not in fields:
                continue
            for li in poly.loop_indices:
                vi = me.loops[li].vertex_index
                if (vi, name) not in seen:
                    v = me.vertices[vi]
                    p, n = mw @ v.co, rot @ v.normal
                    seen[vi, name] = [max(0.0, min(1.0, c)) for c in
                                      fields[name](Vector((p.x, p.z, p.y)), Vector((n.x, n.z, n.y)), Vector(K.PALETTE[name][0]))]
                data[li * 4:li * 4 + 3] = seen[vi, name]
        col.data.foreach_set("color_srgb", data)
    for name in fields:
        mat = tool._materials.get(name)
        tree = mat.node_tree if mat else None
        node = next((n for n in tree.nodes if n.type == 'VERTEX_COLOR'), None) if tree else None
        mix = next((n for n in tree.nodes if n.type == 'MIX' and n.blend_type == 'MIX'), None) if tree else None
        if node and mix:
            tree.links.new(node.outputs["Color"], mix.inputs[7])


# ------------------------------------------------------------------ the rig of the game
class Rig:
    """The channels of a module's RIG with the envelopes of its PROFILE; recharge = the tool's cooldown in seconds."""

    def __init__(self, tool, rig, profile, recharge):
        self.tool, self.rig, self.recharge = tool, rig, recharge
        self.p = dict(spin_up=0.4, spin_down=1.0, hold=0.3, shot_rise=0.08, shot_fall=0.4)
        self.p.update(profile)
        self.parts = [p.name for p in tool.parts if any(c["part"] == p.name and c["kind"] != "glow" for c in rig)]

    def weights(self, since):
        """Envelope values `since` seconds after a use (None = never used)."""
        if since is None or since < 0:
            return {"drive": 0.0, "shot": 0.0, "charge": 1.0, "mark": 0.0}
        p = self.p
        rise = min(1.0, min(since, p["hold"]) / p["spin_up"])
        drive = rise - max(0.0, since - p["hold"]) / p["spin_down"]
        shot = since / p["shot_rise"] if since < p["shot_rise"] else 1 - (since - p["shot_rise"]) / p["shot_fall"]
        return {"drive": smooth(drive), "shot": smooth(shot), "charge": smooth(since / self.recharge), "mark": 0.0}

    @staticmethod
    def value(c, w, acc, calm=1.0):
        rest = 1.0 if c["kind"] == "scale" else 0.0
        if c["kind"] == "spin":
            return acc
        a, b = c.get("idle", rest), c.get("work", c.get("idle", rest))
        pulse = lerp(c.get("pulse_idle", 0), c.get("pulse_work", 0), w) * calm
        return lerp(a, b, w) + pulse * math.sin(TAU * (acc + c.get("phase", 0)))

    def set(self, values, frame=None, rest=False):
        """Puts the parts where the values say. With a frame the pose is keyed; rest = effects that the rig hides while idle
        stay at the size they are drawn in (frame 0 of the take has to be the modelled pose)."""
        t = self.tool
        for name in self.parts:
            turns, shift, size = [], Vector(), Vector((1, 1, 1))
            for c, v in zip(self.rig, values):
                if c["part"] != name or c["kind"] == "glow":
                    continue
                axis = Vector(c.get("axis", (1, 1, 1) if c["kind"] == "scale" else (0, 0, 1)))
                if c["kind"] in ("spin", "swing"):
                    turns.append((tuple(axis), -v))
                elif c["kind"] == "slide":
                    shift += axis * v
                else:
                    hidden = c.get("work" if c.get("by") == "charge" else "idle", 1) <= 0
                    v = max(1.0 if rest and hidden else 0.002, v)
                    size = Vector([s * (1 + abs(a) * (v - 1)) for s, a in zip(size, axis)])
            o = t.obj(name)
            part = next(p for p in t.parts if p.name == name)
            q = K.Quaternion()
            for axis, degrees in turns:
                q = q @ K.Quaternion(K.B_axis(axis), math.radians(degrees))
            base = K.B(part.pivot) - (K.B(part.parent.pivot) if part.parent else Vector())
            o.rotation_quaternion, o.location, o.scale = q, base + K.B(shift), K.B(size)
            if frame is not None:
                kinds = {c["kind"] for c in self.rig if c["part"] == name}
                if kinds & {"spin", "swing"}:
                    o.keyframe_insert("rotation_quaternion", frame=frame)
                if "slide" in kinds:
                    o.keyframe_insert("location", frame=frame)
                if "scale" in kinds:
                    o.keyframe_insert("scale", frame=frame)

    def pose(self, since=None, held=2.0):
        """The pose `since` seconds after a use that followed `held` seconds of holding; returns the glow per part."""
        values = self.play([held + (since or 0.0)], held if since is not None else None)[0]
        self.set(values)
        return {c["part"]: v for c, v in zip(self.rig, values) if c["kind"] == "glow"}

    def play(self, times, use=None, calm=None):
        """Values of all channels at the given times (seconds, ascending) with one use at `use`."""
        h = 1 / 240
        acc, out, now = [0.0] * len(self.rig), [], 0.0
        for at in times:
            while now < at - 1e-9:
                d = min(h, at - now)
                w = self.weights(None if use is None else now + d / 2 - use)
                for i, c in enumerate(self.rig):
                    keys = ("idle", "work") if c["kind"] == "spin" else ("hz_idle", "hz_work")
                    acc[i] += lerp(c.get(keys[0], 0), c.get(keys[1], c.get(keys[0], 0)), w[c.get("by", "drive")]) * d
                now += d
            w = self.weights(None if use is None else at - use)
            out.append([self.value(c, w[c.get("by", "drive")], a, calm(at) if calm else 1.0) for c, a in zip(self.rig, acc)])
        return out

    def take(self, idle, use, end, prefix):
        """Clips Idle (0 to idle, loop), Einsatz (to `use` frames later) and Laden (to end), played by the rig itself. Swings and
        pulses fade in and out at the ends of Idle, so the loop starts and closes in the modelled pose."""
        fps = K.FPS

        def calm(at):
            f = at * fps
            return smooth(min(f, abs(idle - f)) / 20)
        rows = self.play([f / fps for f in range(end + 1)], (idle + 0.5) / fps, calm)
        for f, values in enumerate(rows):
            self.set(values, f, rest=True)
        t = self.tool
        t.section("Idle", 0, True)
        t.section("Einsatz", idle, False)
        t.section("Laden", idle + use, False)
        t.end(end)
        t.name_actions(prefix)
        t.scene.frame_set(0)
