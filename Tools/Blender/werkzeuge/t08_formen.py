"""Shapes and preview take shared by the two field tools t08 (gravity grapple) and t09 (phase splitter).

Everything is Unity space in metres (x right, y up, z working direction). Round shapes ask Detail for their segment counts, so one
drawing gives all three levels of detail. play(...) runs the RIG of a module with the formulas of Assets/_Game/Player/ToolRig.cs and
keys the result: the preview take shows what the game shows.
"""
import math

from mathutils import Matrix, Quaternion, Vector

import werkzeug_kit as K


# ------------------------------------------------------------------ level of detail
class Detail:
    lod = 0
    FACTOR = (1.0, 0.52, 0.27)


def seg(n, low=3):
    """Segments of a shape that has n on level 0."""
    return max(low, int(round(n * Detail.FACTOR[Detail.lod])))


def pick(a, b, c):
    return (a, b, c)[Detail.lod]


# ------------------------------------------------------------------ numbers
def lin(a, b, t):
    return a + (b - a) * t


def clamp01(t):
    return min(1.0, max(0.0, t))


def spow(c, n):
    """Superellipse component: n = 2 circle, larger = boxier."""
    return math.copysign(abs(c) ** (2.0 / n), c)


def hump(t, sharp=1.0):
    """0 at both ends, 1 in the middle."""
    return max(0.0, math.sin(math.pi * clamp01(t))) ** sharp


def curve(table, x):
    """Smooth line through (x, number or Vector) samples, x ascending, ends clamped."""
    if x <= table[0][0]:
        return table[0][1]
    if x >= table[-1][0]:
        return table[-1][1]
    i = max(k for k in range(len(table) - 1) if table[k][0] <= x)

    def slope(k):
        a, b = max(0, k - 1), min(len(table) - 1, k + 1)
        return (table[b][1] - table[a][1]) * (1.0 / (table[b][0] - table[a][0]))
    h = table[i + 1][0] - table[i][0]
    s = (x - table[i][0]) / h
    return (table[i][1] * (2 * s ** 3 - 3 * s ** 2 + 1) + slope(i) * (h * (s ** 3 - 2 * s ** 2 + s)) +
            table[i + 1][1] * (3 * s ** 2 - 2 * s ** 3) + slope(i + 1) * (h * (s ** 3 - s ** 2)))


def even(points):
    """Points -> table for curve() with the arc length as parameter 0..1."""
    pts = [Vector(p) for p in points]
    at = [0.0]
    for a, b in zip(pts, pts[1:]):
        at.append(at[-1] + (b - a).length)
    return [(s / at[-1], p) for s, p in zip(at, pts)]


def frame_m(origin, x, y, z):
    m = Matrix((Vector(x).normalized(), Vector(y).normalized(), Vector(z).normalized())).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def look_m(origin, z, x=(1, 0, 0)):
    """Frame with +Z along z and +X as close to x as possible."""
    z = Vector(z).normalized()
    x = Vector(x)
    x = (x - z * x.dot(z)).normalized()
    return frame_m(origin, x, z.cross(x), z)


# ------------------------------------------------------------------ bodies
def geo_skin(rings):
    """Closed body over rings of equally many points; a ring of one point is a pole. Rings at the ends that are no poles get a cap."""
    verts, faces, idx = [], [], []
    for r in rings:
        idx.append(list(range(len(verts), len(verts) + len(r))))
        verts += [tuple(v) for v in r]
    for a, b in zip(idx, idx[1:]):
        n = max(len(a), len(b))
        if len(a) == 1:
            faces += [(a[0], b[(k + 1) % n], b[k]) for k in range(n)]
        elif len(b) == 1:
            faces += [(a[k], a[(k + 1) % n], b[0]) for k in range(n)]
        else:
            faces += [(a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]) for k in range(n)]
    if len(idx[0]) > 1:
        faces.append(tuple(reversed(idx[0])))
    if len(idx[-1]) > 1:
        faces.append(tuple(idx[-1]))
    return verts, faces


def steps(count, e0, e1):
    """0..1, denser inside the rounded ends (e0, e1 = share of the length each end takes)."""
    ends = pick(max(2, count // 4), 2, 1)
    mid = max(1, count - 2 * ends)
    out = [e0 * (1 - math.cos(math.pi / 2 * i / ends)) for i in range(ends)]
    out += [e0 + (1 - e0 - e1) * i / mid for i in range(mid)]
    out += [1 - e1 * (1 - math.sin(math.pi / 2 * i / ends)) for i in range(ends + 1)]
    return out


def end_round(t, e0, e1):
    """Size of the rounded ends: 0 at the tips, 1 in between."""
    if t < e0:
        return math.sqrt(max(0.0, 1 - (1 - t / e0) ** 2))
    if t > 1 - e1:
        return math.sqrt(max(0.0, 1 - (1 - (1 - t) / e1) ** 2))
    return 1.0


def geo_limb(path, up, half, high, low=None, rows=12, n=12, e0=0.12, e1=0.12, box=2.3, keel=0.0):
    """Grown body along path(t), t in [0, 1], closed by rounded ends. up(t) is its outside direction, half(t) the half width across,
    high(t) / low(t) the height above / below the path, keel pinches the outside into a soft ridge."""
    low = low or high
    rings, ts = [], steps(rows, e0, e1)
    for i, t in enumerate(ts):
        p = Vector(path(t))
        if i in (0, len(ts) - 1):
            rings.append([p])
            continue
        d = (Vector(path(min(1.0, t + 0.004))) - Vector(path(max(0.0, t - 0.004)))).normalized()
        o = Vector(up(t))
        o = (o - d * o.dot(d)).normalized()
        s = d.cross(o)
        f = end_round(t, e0, e1)
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n
            c, q = spow(math.cos(a), box), spow(math.sin(a), box)
            h = (high(t) if q > 0 else low(t)) * q
            if q > 0 and keel:
                h *= 1 - keel * abs(math.cos(a))
            ring.append(p + s * (half(t) * f * c) + o * (h * f))
        rings.append(ring)
    return geo_skin(rings)


def geo_shell(surf, nu, nv, thick):
    """Curved shell of even make: surf(u, v) -> point, u and v from 0 to 1. The normal comes from the surface itself (u to the left of
    v when seen from outside); the rim runs out thin and round (geo_plate)."""
    def fn(u, v):
        e = 0.004
        du = Vector(surf(min(1.0, u + e), v)) - Vector(surf(max(0.0, u - e), v))
        dv = Vector(surf(u, min(1.0, v + e))) - Vector(surf(u, max(0.0, v - e)))
        return surf(u, v), du.cross(dv).normalized()
    return K.geo_plate(fn, nu, nv, thick)


def geo_band(R, rad, axi, n=64, k=10, box=2.4, shift=None):
    """Ring round local Z whose section changes on the way round: rad(a) half thickness from the axis outwards, axi(a) half width
    along Z, a in radians; shift(a) -> (outwards, along Z) moves the section."""
    verts = []
    for i in range(n):
        a = 2 * math.pi * i / n
        dr, dz = shift(a) if shift else (0.0, 0.0)
        for j in range(k):
            b = 2 * math.pi * j / k
            r = R + dr + rad(a) * spow(math.cos(b), box)
            verts.append((r * math.cos(a), r * math.sin(a), dz + axi(a) * spow(math.sin(b), box)))
    faces = [(i * k + j, (i + 1) % n * k + j, (i + 1) % n * k + (j + 1) % k, i * k + (j + 1) % k) for i in range(n) for j in range(k)]
    return verts, faces


def geo_torus(R, rx, rz, n=40, k=8, box=2.0):
    return geo_band(R, lambda a: rx, lambda a: rz, n, k, box)


def geo_ball(r, n=20, m=10, squash=(1.0, 1.0, 1.0)):
    v, f = K.geo_lathe_z([(0.0, -r)] + [(r * math.sin(math.pi * i / m), -r * math.cos(math.pi * i / m)) for i in range(1, m)] + [(0.0, r)], n)
    return [(x * squash[0], y * squash[1], z * squash[2]) for x, y, z in v], f


def geo_shard(front, back, radius, n=6, flat=1.0, waist=0.22, twist=0.0):
    """Cut crystal along local Z: a long point at +front, a shorter one at -back and a prism of `waist` times the length between."""
    span = front + back
    verts, faces = [(0, 0, front), (0, 0, -back)], []
    for z, r, turn in ((waist * span / 2, radius * 0.94, twist), (-waist * span / 2, radius, 0.0)):
        for k in range(n):
            a = 2 * math.pi * (k + 0.5) / n + turn
            verts.append((r * math.cos(a), r * math.sin(a) * flat, z))
    for k in range(n):
        k1 = (k + 1) % n
        a, b, c, d = 2 + k, 2 + k1, 2 + n + k, 2 + n + k1
        faces += [(0, a, b), (a, c, d, b), (1, d, c)]
    return verts, faces


def geo_inlay(at, half, rows=10, lift=0.0010, sink=0.0014):
    """Strip let into a surface: at(t, s, h) -> place t along the strip, s metres to the side, h above the surface; half(t) half width.
    Steep flanks, blunt ends and an even height: it never runs flat into the body it sits in (audit: graze, near)."""
    rings = []
    for i in range(rows + 1):
        t = i / rows
        w = half(t)
        rings.append([Vector(at(t, s * w, h)) for s, h in ((-0.9, -sink), (0.9, -sink), (1.0, lift * 0.72), (0.55, lift), (-0.55, lift), (-1.0, lift * 0.72))])
    return geo_skin(rings)


def geo_cord(path, r, rows=24, n=6, thin=0.25):
    """Thread along path(t) with ends that run out thin; r = number or function of t."""
    def size(t):
        return (r(t) if callable(r) else r) * max(thin, min(1.0, 6 * t + thin, 6 * (1 - t) + thin))
    pts = [Vector(path(i / rows)) for i in range(rows + 1)]
    d = (pts[1] - pts[0]).normalized()
    side = d.orthogonal().normalized()
    rings = []
    for i, p in enumerate(pts):
        d = (pts[min(rows, i + 1)] - pts[max(0, i - 1)]).normalized()
        side = (side - d * side.dot(d)).normalized()
        up, w = d.cross(side), size(i / rows)
        rings.append([p + side * (w * math.cos(2 * math.pi * j / n)) + up * (w * math.sin(2 * math.pi * j / n)) for j in range(n)])
    return geo_skin(rings)


# ------------------------------------------------------------------ preview take: the rig as the game plays it
def ease(x):
    x = clamp01(x)
    return x * x * (3 - 2 * x)


class Envelopes:
    """Weights of the four inputs. aim_from / strike = seconds on the clock. `mark` is the held input of the two tools (load, first
    mark): it climbs over mark_rise while held and falls over mark_fall when let go."""

    def __init__(self, profile, recharge, aim_from, strike):
        self.p, self.recharge, self.aim, self.strike = profile, recharge, aim_from, strike

    def at(self, source, t):
        p, since = self.p, t - self.strike
        if source == "mark":
            if t < self.aim:
                return 0.0
            top = min(1.0, (min(t, self.strike) - self.aim) / p["mark_rise"])
            return ease(top if since < 0 else top - since / p["mark_fall"])
        if since < 0:
            return 1.0 if source == "charge" else 0.0
        if source == "charge":
            return ease(since / self.recharge)
        if source == "shot":
            return ease(since / p["shot_rise"]) if since < p["shot_rise"] else ease(1 - (since - p["shot_rise"]) / p["shot_fall"])
        up = min(1.0, min(since, p["hold"]) / p["spin_up"])
        return ease(up if since <= p["hold"] else up - (since - p["hold"]) / p["spin_down"])


def play(tool, rig, profile, recharge, idle_frames, aim_frames, after_frames, effects=()):
    """Frame 0 rest pose (Ruhe), then Idle, Vorbereiten (input held) and Einsatz (one use). Returns the frame of the strike.
    effects = parts that are hidden while their scale is about zero, and in the rest pose."""
    fps, first = K.FPS, 1
    aim, strike, end = first + idle_frames, first + idle_frames + aim_frames, first + idle_frames + aim_frames + after_frames
    env = Envelopes(profile, recharge, (aim - first) / fps, (strike - first) / fps)
    parts = {p.name: p for p in tool.parts}
    rows = {}
    for c in rig:
        if c["kind"] != "glow":
            rows.setdefault(c["part"], []).append(dict(c, acc=0.0))

    def key(name, turns, offset, scale, frame):
        p, o = parts[name], parts[name].obj
        q = Quaternion()
        for axis, deg in turns:         # the kit's B() is a mirror: AngleAxis(v) in Unity is -v here
            q = q @ Quaternion(K.B_axis(axis), math.radians(-deg))
        o.rotation_quaternion = q
        o.location = K.B(p.pivot) - (K.B(p.parent.pivot) if p.parent else Vector()) + K.B(offset)
        o.scale = tuple(max(1e-3, c) for c in K.B(scale))
        for path in ("rotation_quaternion", "location", "scale"):
            o.keyframe_insert(path, frame=frame)
        if name in effects:
            o.hide_render = frame == 0 or min(scale) < 2e-3
            o.keyframe_insert("hide_render", frame=frame)

    for name in rows:
        key(name, [], (0, 0, 0), (1, 1, 1), 0)
    for f in range(first, end + 1):
        now = (f - first) / fps
        for name, channels in rows.items():
            turns, offset, scale = [], Vector(), Vector((1, 1, 1))
            for c in channels:
                kind, axis = c["kind"], Vector(c.get("axis", (1, 1, 1) if c["kind"] == "scale" else (0, 0, 1)))
                idle = c.get("idle", 1.0 if kind == "scale" else 0.0)
                work = c.get("work", idle)
                if f > first:           # integral over the last frame, as ToolRig.Step takes it
                    share = sum(env.at(c["by"], now - (i + 0.5) / 8 / fps) for i in range(8)) / 8
                    c["acc"] += (lin(idle, work, share) if kind == "spin" else lin(c.get("hz_idle", 0), c.get("hz_work", 0), share)) / fps
                w = env.at(c["by"], now)
                v = c["acc"] if kind == "spin" else lin(idle, work, w) + lin(c.get("pulse_idle", 0), c.get("pulse_work", 0), w) * \
                    math.sin(2 * math.pi * (c["acc"] + c.get("phase", 0)))
                if kind in ("spin", "swing"):
                    turns.append((axis, v))
                elif kind == "slide":
                    offset += axis * v
                else:
                    scale = Vector(s * (1 + abs(a) * (max(1e-4, v) - 1)) for s, a in zip(scale, axis))
            key(name, turns, offset, scale, f)
    tool.section("Ruhe", 0, False)
    tool.section("Idle", first, True)
    tool.section("Vorbereiten", aim, False)
    tool.section("Einsatz", strike, False)
    tool.end(end)
    return strike
