"""f06 walking geode: dimensions, joints, colours and the shape library shared by f06_beine, f06_panzer, f06_scheren.

Unity space, metres, z = walking direction, ground = y 0. Everything is arranged round one upright axis through the origin (the
core): ring hull, bud and the eight hips lie on circles about it, so the legs radiate like spokes. s = -1 left, +1 right.
Joints in this file are the contract between the shape files, the movements in f06_kristallkrabbe and Vehicles/WalkerLegs.cs.

One construction for the whole creature: closed bodies only. A limb is ONE skin (Strand.sheath): a pale shell in overlapping plates
over a dark core, in the open seam between them runs light. No body lies on another one, so nothing can flicker or seep through.
"""
import math

from mathutils import Matrix, Vector

from fahrzeug_kit import K, X, Y, Z, add_faces, axis_frame, hexc, monotone  # noqa: F401

SHELL = 10                                                # Field Finish class "alien shell" (uv1.x = class + 1 = 11)
K.PALETTE.update({
    "opal": (hexc("#F2EBF7"), SHELL),
    "opal_rose": (hexc("#F0C9E2"), SHELL),
    "opal_dim": (hexc("#CDBFE6"), SHELL),
    "lilac": (hexc("#A98BD6"), SHELL),
    "mauve": (hexc("#8460B8"), SHELL),
    "plum": (hexc("#5E3C93"), SHELL),
    "violet": (hexc("#7350A8"), SHELL),                   # half tones of the petals
    "wisteria": (hexc("#9777C8"), SHELL),
    "haze": (hexc("#BCA6DF"), SHELL),
    "milk": (hexc("#E1D6F0"), SHELL),
    "ink": (hexc("#33235C"), SHELL),
    "void": (hexc("#1B1433"), K.JOINT),
    "cushion": (hexc("#4A3170"), K.JOINT),
    "glow_pink": (hexc("#FF4FC8"), K.CRYSTAL),
    "glow_rose": (hexc("#FF9CE2"), K.CRYSTAL),
    "glow_deep": (hexc("#E02FB0"), K.CRYSTAL),
    "quartz": (hexc("#F0A6DE"), K.CRYSTAL),
})
UP = Vector(Y)
AHEAD = Vector(Z)
SIDES = ((-1, "L"), (1, "R"))


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


def lerp(a, b, t):
    return a + (b - a) * t


BLOOM = ("plum", "violet", "mauve", "wisteria", "lilac", "haze", "opal_dim", "milk", "opal")


def bloom(q):
    """Colour of a petal or a limb from root (0) to pale (1)."""
    return BLOOM[min(len(BLOOM) - 1, max(0, int(q * len(BLOOM))))]


def spoke(deg, r=1.0, y=0.0):
    """Point on a level circle about the core axis: 0 = +x (right), 90 = +z (ahead)."""
    a = math.radians(deg)
    return Vector((math.cos(a) * r, y, math.sin(a) * r))


# ------------------------------------------------------------------ hull
BODY_PIVOT = Vector((0, 2.0, 0))
HULL_Y, HULL_R = 2.0, 1.22                                # height and radius of the middle line of the ring hull

# ------------------------------------------------------------------ eight legs: rows from rear (0) to front (3)
HIP_R, HIP_Y = 1.86, 1.95
ROWS = (-41.0, -14.0, 14.0, 41.0)                         # direction of the leg from the side axis towards +z
KNEE = (1.15, 3.20)                                       # (distance from the hip, height) in the leg plane
ANKLE = (2.36, 0.80)
REACH = 2.79                                              # claw tip
LEGS = 8
STROKE, STEP = 0.5, 0.42                                  # half the way of a standing claw, height of a step (VehicleMotions)
PIVOT_ARM = 4.5                                           # VehicleRig.PivotArm


def leg(i):
    """(side, row) of leg i. Even and odd legs step in turn, so neighbours and opposite legs never share a parity."""
    row = i // 2
    right = (i % 2 == 1) != (row % 2 == 1)
    return (1 if right else -1), row


def leg_frame(i):
    """Hip, level direction d of the leg plane, its normal t (+ turns the leg outwards and up)."""
    s, row = leg(i)
    d = mir(spoke(ROWS[row]), s)
    hip = d * HIP_R + Vector((0, HIP_Y, 0))
    return hip, d, d.cross(UP).normalized()


def leg_joints(i):
    """Hip, knee, ankle, claw tip (on the ground)."""
    hip, d, _ = leg_frame(i)
    return [hip] + [Vector((hip.x + d.x * h, y, hip.z + d.z * h)) for h, y in (KNEE, ANKLE, (REACH, 0.0))]


# suspension: a crystal piston in the crook of every knee, from a spur of the thigh to a spur of the shin, both in the leg plane
PISTON_A = (0.83, 0.80)                                   # joint on the thigh: metres outwards from the hip, metres above it
PISTON_B = (1.25, -0.135)                                 # joint on the shin: metres from the knee towards the ankle, metres outwards of that line
KNEE_RANGE = 25.0                                         # degrees the knee bends and opens at most (WalkerLegs: -20 … 22 over all gaits with the hull 0.18 m up or down)


def piston_joints(i):
    """(joint on the thigh, joint on the shin) of leg i."""
    hip, d, n = leg_frame(i)
    _, knee, ankle, _ = leg_joints(i)
    e = (ankle - knee).normalized()
    out = n.cross(e)
    out = out if out.dot(d) > 0 else -out
    return hip + d * PISTON_A[0] + UP * PISTON_A[1], knee + e * PISTON_B[0] + out * PISTON_B[1]


def piston_length(i, degrees=0.0):
    """Length of the piston with the knee turned by `degrees` (+ opens it)."""
    a, b = piston_joints(i)
    knee = leg_joints(i)[1]
    return (knee + Matrix.Rotation(math.radians(degrees), 3, leg_frame(i)[2]) @ (b - knee) - a).length


def piston_stroke(i):
    rest = piston_length(i)
    return round(rest - piston_length(i, -KNEE_RANGE), 3), round(piston_length(i, KNEE_RANGE) - rest, 3)


def leg_angles():
    """Directions of all eight legs in degrees, sorted."""
    return sorted(a % 360 for r in ROWS for a in (r, 180 - r))


# ------------------------------------------------------------------ bud (calyx) and core
CORE = Vector((0, 2.62, 0))                               # middle of the gimbal
GIMBAL = (0.84, 0.735, 0.635)                               # outer radius of the three rings
PETALS = 8
PETAL_HINGE = (1.08, 2.46)                                # radius and height of the hinge
SEAT_TOP = Vector((0, 2.72, 1.80))                        # upper side of the saddle; the rider kneels on it
SEAT = SEAT_TOP + Vector((0, 0.16, 0))                    # Sitzpunkt (the game puts the figure 0.2 m lower)
GRIP = SEAT_TOP + Vector((0.34, 0.81, 0.41))
YOKE = Vector((0, 2.46, 2.40))

# ------------------------------------------------------------------ mouth, arms
FIELD = Vector((0, 1.82, 2.62))                           # middle of the mouth, looks along +z
MOUTH_PETALS = 6
MOUTH_HINGE = (0.45, 0.085)                               # radius and height above FIELD
WAVE = FIELD + Vector((0, 0, 0.17))                       # the sound waves grow out of this point
WAVE_REST = 1 / 22                                        # their size at rest
SHOULDER = Vector((0.93, 1.64, 1.84))
ELBOW = Vector((1.44, 1.80, 2.64))
SICKLE_TIP = Vector((1.50, 1.10, 4.40))

# ------------------------------------------------------------------ abdomen (hold)
TAIL = Vector((0, 1.95, -1.98))                           # joint between hull and abdomen
RIBS = (-3.62, -3.21, -2.76, -2.30)                       # z of the rib pairs, rear to front: a staged wave runs towards the core
RIB_SIZE = (0.74, 0.92, 1.0, 0.96)
STORE = tuple(-2.27 - 0.288 * j for j in range(6))        # z of the hold crystals, front to rear
OUTLET = Vector((0, 2.02, -4.00))
SAC = Vector((1.36, 1.22, -2.95))                         # foot of the storage sacs (stage 1)
WREATH = Vector((0, 3.46, -4.10))                         # middle of the storage wreath (stage 2)
WREATH_R = 0.72
ARM_ROOT = Vector((0.84, 2.26, 2.04))                     # field arms (stage 3)
ARM_WHEEL = Vector((1.46, 3.22, 3.02))


# ------------------------------------------------------------------ shape library
def pick(part, triple):
    return triple[part.tool.lod] if isinstance(triple, (tuple, list)) else triple


def loft(part, rings, tone, caps=("void", "void"), loop=False):
    """Closed skin over rings with the same number of points. tone = colour or f(ring, point) of the face that starts there."""
    m, n = len(rings[0]), len(rings)
    verts = [tuple(p) for r in rings for p in r]
    faces, colors = [], []
    for i in range(n if loop else n - 1):
        a, b = i * m, ((i + 1) % n) * m
        for k in range(m):
            j = (k + 1) % m
            faces.append((a + k, a + j, b + j, b + k))
            colors.append(tone if isinstance(tone, str) else tone(i, k))
    if not loop:
        faces += [tuple(range(m))[::-1], tuple(range((n - 1) * m, n * m))]
        colors += list(caps)
    add_faces(part, verts, faces, colors)


def spun(part, centre, axis, rows, n=(24, 12, 7), loop=False, scale=(1, 1), phase=0.0):
    """Turned body. rows = (radius, height along the axis, colour up to the next row[, levels it is drawn on]); radius 0 = pole.
    loop: the last row is joined to the first one (a ring), otherwise open ends are closed by a disc."""
    lod = part.tool.lod
    rows = [r for r in rows if len(r) < 4 or str(lod) in r[3]]
    n = pick(part, n)
    if not n:
        return
    m = axis_frame(centre, axis) @ Matrix.Diagonal((scale[0], scale[1], 1, 1))
    verts, loops, faces, colors = [], [], [], []
    for r in rows:
        c = 1 if r[0] < 1e-6 else n
        loops.append(list(range(len(verts), len(verts) + c)))
        verts += [tuple(m @ Vector((r[0] * math.cos(2 * math.pi * (k + phase) / n), r[0] * math.sin(2 * math.pi * (k + phase) / n), r[1]))) for k in range(c)]
    for i in range(len(rows) if loop else len(rows) - 1):
        a, b = loops[i], loops[(i + 1) % len(rows)]
        for k in range(n):
            f = tuple(dict.fromkeys((a[k % len(a)], a[(k + 1) % len(a)], b[(k + 1) % len(b)], b[k % len(b)])))
            if len(f) > 2:
                faces.append(f)
                colors.append(rows[i][2] if isinstance(rows[i][2], str) else rows[i][2](k))
    if not loop:
        for l, row in ((loops[0], rows[0]), (loops[-1], rows[-1])):
            if len(l) > 1:
                faces.append(tuple(l))
                colors.append(row[2])
    add_faces(part, verts, faces, colors)


def globe(part, c, r, color="ink", n=(16, 9, 6), axis=Y, steps=(8, 5, 4), band=None):
    """Ball; band = colour of its middle zone."""
    q = pick(part, steps)
    if not pick(part, n):
        return
    rows = []
    for i in range(q + 1):
        mid = band and abs((i + 0.5) / q - 0.5) < 0.6 / q
        rows.append((0 if i in (0, q) else r * math.sin(math.pi * i / q), -r * math.cos(math.pi * i / q), band if mid else color))
    spun(part, c, axis, rows, n)


# Half section of a limb, from the ridge of the shell round to the keel: (across, up, role of the stretch to the next point, levels,
# 1 = belongs to the shell and moves with its plates). Roles: a shell, b its lower band, d dark core, g light.
CARAPACE = ((0.00, 1.00, "a", "012", 1), (0.42, 0.93, "a", "0", 1), (0.77, 0.67, "a", "01", 1), (0.97, 0.26, "b", "012", 1), (1.00, 0.02, "d", "012", 1),
            (0.77, -0.05, "g", "01", 0), (0.73, -0.24, "d", "01", 0), (0.58, -0.64, "d", "012", 0), (0.30, -0.92, "d", "0", 0), (0.00, -1.00, "d", "012", 0))
EDGE = ((0.0, 1.0, "a", "012", 1), (0.80, 0.42, "a", "012", 1), (1.0, 0.0, "g", "01", 1), (0.74, -0.26, "d", "01", 0), (0.0, -1.0, "d", "012", 0))


class Strand:
    """Smooth limb. keys = (point, half width, height above, height below); up = direction (or f(t)) the ridge of its shell looks to."""

    def __init__(self, keys, up=Y):
        self.p = [Vector(k[0]) for k in keys]
        d = [0.0]
        for a, b in zip(self.p, self.p[1:]):
            d.append(d[-1] + (b - a).length)
        self.length = d[-1]
        self.t = [x / d[-1] for x in d]
        n = len(self.p)
        cut = [(self.p[i + 1] - self.p[i]) / (self.t[i + 1] - self.t[i]) for i in range(n - 1)]
        self.m = [cut[0]]
        for i in range(1, n - 1):
            a, b = self.t[i] - self.t[i - 1], self.t[i + 1] - self.t[i]
            self.m.append((cut[i - 1] * b + cut[i] * a) / (a + b))
        self.m.append(cut[-1])
        self.size = monotone([(t,) + tuple(k[1:]) for t, k in zip(self.t, keys)])
        self.up = up

    def _span(self, t):
        t = min(max(t, 0.0), 1.0)
        i = next((k for k in range(len(self.t) - 1) if t <= self.t[k + 1]), len(self.t) - 2)
        h = self.t[i + 1] - self.t[i]
        return i, h, (t - self.t[i]) / h

    def at(self, t):
        i, h, s = self._span(t)
        return self.p[i] * (2 * s ** 3 - 3 * s * s + 1) + self.m[i] * (h * (s ** 3 - 2 * s * s + s)) + self.p[i + 1] * (3 * s * s - 2 * s ** 3) + self.m[i + 1] * (h * (s ** 3 - s * s))

    def frame(self, t):
        """(side, up, along) at t."""
        i, h, s = self._span(t)
        f = (self.p[i] * (6 * s * s - 6 * s) / h + self.m[i] * (3 * s * s - 4 * s + 1) + self.p[i + 1] * (6 * s - 6 * s * s) / h + self.m[i + 1] * (3 * s * s - 2 * s)).normalized()
        u = Vector(self.up(t) if callable(self.up) else self.up)
        u = (u - f * u.dot(f)).normalized()
        return u.cross(f), u, f

    def on(self, t, u, v, off=0.0):
        """Point of the section: u across, v up in half sizes; off = metres further out."""
        w, hu, hd = self.size(t)
        side, up, _ = self.frame(t)
        return self.at(t) + side * (u * (w + off)) + up * (v * ((hu if v >= 0 else hd) + off))

    def ring(self, t, section, off=0.0, sweep=0.0):
        w, hu, hd = self.size(t)
        side, up, f = self.frame(t)
        c = self.at(t)
        sweep *= min(1.0, t / 0.12, (1 - t) / 0.12)
        out = []
        for u, v, _, _, shell in section:
            o = off if shell else 0.0
            out.append(c + side * (u * (w + o)) + up * (v * ((hu if v >= 0 else hd) + o)) + f * (sweep * (v - 0.25) if shell else 0.0))
        return out

    def sheath(self, part, stops, tones, half=CARAPACE, caps=None, sweep=0.0):
        """The limb as one skin. stops = [(t, shell offset)], tones = {role: colour or f(t)}; sweep = metres the ridge of the shell runs
        ahead of its lower edge: the plates end in a point like scales."""
        lod = str(part.tool.lod)
        half = [p for p in half if lod in p[3]]
        section = half + [(-u, v, half[len(half) - 2 - i][2], lv, sh) for i, (u, v, _, lv, sh) in enumerate(reversed(half[1:-1]))]
        # colour of a mirrored stretch = colour of the stretch it mirrors
        first = len(half) - 1
        roles = [p[2] for p in half[:-1]] + [half[first - 1 - i][2] for i in range(first)]
        rings = [self.ring(t, section, o, sweep) for t, o in stops]

        def tone(i, k):
            c = tones[roles[k]]
            return c if isinstance(c, str) else c((stops[i][0] + stops[min(i + 1, len(stops) - 1)][0]) / 2)
        dark = tones["d"] if isinstance(tones.get("d"), str) else "void"
        loft(part, rings, tone, caps or (dark, dark))


def plates(part, t0, t1, n, step, inner=(3, 1, 0), lead=(), tail=(), edge=0.006):
    """Stops of a shell in n overlapping plates between t0 and t1: every plate lifts by `step` towards its end and drops to the next one.
    lead / tail = stops before and after without plates."""
    lod = part.tool.lod
    out = [(t, 0.0) for t in lead]
    k = inner[lod]
    if lod == 2:
        out += [(lerp(t0, t1, i / max(1, k + 1)), step * 0.5) for i in range(k + 2)]
        return out + [(t, 0.0) for t in tail]
    for q in range(n):
        a, b = lerp(t0, t1, q / n), lerp(t0, t1, (q + 1) / n)
        a += edge if q or lead else 0.0
        out += [(lerp(a, b, i / (k + 1)), step * (i / (k + 1)) ** 0.7) for i in range(k + 2)]
    return out + [(t, 0.0) for t in tail]


def even(part, n, t0=0.0, t1=1.0):
    q = pick(part, n)
    return [(lerp(t0, t1, i / q), 0.0) for i in range(q + 1)]


def cord(part, pts, r, color="ink", n=(8, 5, 3), steps=(3, 1, 1), up=(0.31, 0.9, 0.27)):
    """Round line through points; r = radius or one per point; colour or f(t)."""
    if not pick(part, n):
        return
    rs = r if isinstance(r, (tuple, list)) else [r] * len(pts)
    s = Strand([(p, q, q, q) for p, q in zip(pts, rs)], up)
    q = pick(part, n)
    stops = []
    for a, b in zip(s.t, s.t[1:]):
        stops += [lerp(a, b, i / pick(part, steps)) for i in range(pick(part, steps))]
    stops.append(1.0)
    ring = [(math.cos(2 * math.pi * k / q), math.sin(2 * math.pi * k / q)) for k in range(q)]
    rings = [[s.on(t, u, v) for u, v in ring] for t in stops]
    tone = color if isinstance(color, str) else lambda i, k: color((stops[i] + stops[i + 1]) / 2)
    end = (color, color) if isinstance(color, str) else (color(0), color(1))
    loft(part, rings, tone, end)


def petal(part, surf, us, vs, thick, outer, inner, rim="glow_rose", side=1, rim_at=0.42, taper=2.0):
    """Curved shell blade as one closed body. surf(u, v) -> point, u from -1 to 1 across, v from 0 to 1 along; us, vs = stations per level;
    outer(u, v), inner(u, v) = colours; side = which way du x dv looks (1 = outer face). Thickest in the middle, thin at the rim."""
    us, vs = pick(part, us), pick(part, vs)
    m, n = len(us), len(vs)
    front, back = [], []

    def normal(u, v):
        e = 0.012
        du = Vector(surf(min(1, u + e), v)) - Vector(surf(max(-1, u - e), v))
        dv = Vector(surf(u, min(1, v + e))) - Vector(surf(u, max(0, v - e)))
        c = du.cross(dv)
        return (c.normalized() if c.length > 1e-12 else Vector((0, 0, 1))) * side
    for v in vs:
        for u in us:
            p, nn = Vector(surf(u, v)), normal(u * 0.96, min(max(v, 0.02), 0.97))
            e = max(abs(u) ** taper, abs(2 * v - 1) ** (taper * 3))
            h = thick / 2 * lerp(1.0, rim_at, e)
            front.append(p + nn * h)
            back.append(p - nn * h)
    o = m * n
    faces, colors = [], []
    for j in range(n - 1):
        for i in range(m - 1):
            q = (j * m + i, j * m + i + 1, (j + 1) * m + i + 1, (j + 1) * m + i)
            um, vm = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
            faces += [q, tuple(o + k for k in reversed(q))]
            colors += [outer if isinstance(outer, str) else outer(um, vm), inner if isinstance(inner, str) else inner(um, vm)]
    loop = list(range(m)) + [j * m + m - 1 for j in range(1, n)] + [(n - 1) * m + i for i in reversed(range(m - 1))] + [j * m for j in reversed(range(1, n - 1))]
    for a, b in zip(loop, loop[1:] + loop[:1]):
        faces.append((a, o + a, o + b, b))
        colors.append(rim)
    add_faces(part, front + back, faces, colors)


def grid(n, lo=-1.0, hi=1.0):
    return [lerp(lo, hi, i / n) for i in range(n + 1)]


FACETS = ("glow_pink", "quartz", "glow_deep", "glow_rose", "glow_pink", "quartz")


def shard(part, foot, axis, r, h, seed=0, sides=(6, 6, 4), sink=0.05, lean=0.16, waist=0.74):
    """Crystal: uneven column that widens upwards, slanted point; the root is sunk into what it stands on."""
    if not pick(part, sides):
        return
    lod, sides = part.tool.lod, pick(part, sides)
    m = axis_frame(foot, axis)
    rows = [(waist, -sink, 0.0), (1.0, h * 0.42, 0.0), (0.90, h * 0.72, 0.07 * h)] if lod < 2 else [(waist, -sink, 0.0), (1.0, h * 0.62, 0.0)]
    verts = []
    for q, z, wild in rows:
        for k in range(sides):
            a = 2 * math.pi * k / sides + seed * 1.7
            rr = r * q * (1 + 0.09 * math.sin(2.3 * k + seed))
            verts.append(m @ Vector((rr * math.cos(a), rr * math.sin(a), z + wild * math.sin(1.9 * k + 1.3 * seed))))
    verts.append(m @ Vector((r * lean * math.cos(seed), r * lean * math.sin(seed), h)))
    faces, colors = [tuple(range(sides))[::-1]], ["glow_deep"]
    top = len(rows) - 1
    for k in range(sides):
        j = (k + 1) % sides
        for i in range(top):
            faces.append((i * sides + k, i * sides + j, (i + 1) * sides + j, (i + 1) * sides + k))
            colors.append(FACETS[(k + seed) % 6])
        faces.append((top * sides + k, top * sides + j, len(verts) - 1))
        colors.append("glow_rose" if (k + seed) % 2 else "glow_pink")
    add_faces(part, verts, faces, colors)


def dart(part, a, b, rows, seed=0, sides=6, foot="glow_deep"):
    """Faceted spike from a to b: rows (share of the way, radius); ends in a point at b."""
    a, b = Vector(a), Vector(b)
    m = axis_frame(a, b - a)
    h = (b - a).length
    verts = [m @ Vector((r * math.cos(2 * math.pi * k / sides + 0.3), r * math.sin(2 * math.pi * k / sides + 0.3), t * h)) for t, r in rows for k in range(sides)] + [b]
    faces, colors = [tuple(range(sides))[::-1]], [foot]
    for i in range(len(rows) - 1):
        for k in range(sides):
            j = (k + 1) % sides
            faces.append((i * sides + k, i * sides + j, (i + 1) * sides + j, (i + 1) * sides + k))
            colors.append(FACETS[(k + i + seed) % 6])
    q = (len(rows) - 1) * sides
    for k in range(sides):
        faces.append((q + k, q + (k + 1) % sides, len(verts) - 1))
        colors.append(FACETS[(k + seed + 3) % 6])
    add_faces(part, verts, faces, colors)


def jewel(part, c, axis, r, up, down, seed=0, sides=(8, 6, 4), table=0.0):
    """Double pyramid with a faceted girdle."""
    sides = pick(part, sides)
    if not sides:
        return
    m = axis_frame(c, axis)
    lod = part.tool.lod
    rows = [(0.62, -down * 0.55), (1.0, -down * 0.10), (1.0, up * 0.12), (0.55, up * 0.62)] if lod == 0 else [(1.0, 0.0)] if lod == 2 else [(1.0, -down * 0.1), (0.95, up * 0.2)]
    verts = [m @ Vector((0, 0, -down))]
    for i, (q, z) in enumerate(rows):
        verts += [m @ Vector((r * q * math.cos(2 * math.pi * (k + 0.5 * (i % 2 if lod == 0 else 0)) / sides), r * q * math.sin(2 * math.pi * (k + 0.5 * (i % 2 if lod == 0 else 0)) / sides), z)) for k in range(sides)]
    verts.append(m @ Vector((0, 0, up)))
    faces, colors = [], []
    top = len(verts) - 1
    for k in range(sides):
        j = (k + 1) % sides
        faces.append((0, 1 + j, 1 + k))
        colors.append(FACETS[(k + seed) % 6])
        for i in range(len(rows) - 1):
            a, b = 1 + i * sides, 1 + (i + 1) * sides
            # the girdle is turned by half a facet from row to row: triangles
            if lod == 0 and i % 2 == 0:
                faces += [(a + k, a + j, b + k), (a + j, b + j, b + k)]
            elif lod == 0:
                faces += [(a + k, a + j, b + j), (a + k, b + j, b + k)]
            else:
                faces.append((a + k, a + j, b + j, b + k))
            colors += [FACETS[(k + i + seed) % 6]] * (2 if lod == 0 else 1)
        a = 1 + (len(rows) - 1) * sides
        faces.append((a + k, a + j, top))
        colors.append(FACETS[(k + seed + 3) % 6])
    add_faces(part, verts, faces, colors)


# ------------------------------------------------------------------ joints: they look the same from every angle they turn to
def socket(part, c, axis, k=1.0, n=(20, 10, 6)):
    """Cup that holds a floating ball of radius 0.25 k; open along `axis`."""
    spun(part, c, axis, [(0, -0.385 * k, "opal_dim"), (0.17 * k, -0.35 * k, "opal_dim", "01"), (0.285 * k, -0.235 * k, "opal"), (0.345 * k, -0.06 * k, "opal", "01"), (0.350 * k, 0.045 * k, "opal_rose"),
                         (0.330 * k, 0.075 * k, "opal_rose", "0"), (0.300 * k, 0.065 * k, "glow_pink"), (0.288 * k, 0.0, "void", "01"), (0.235 * k, -0.165 * k, "void", "01"), (0.13 * k, -0.255 * k, "void", "0"),
                         (0, -0.288 * k, "void")], n)


def fork(part, c, axis, way, k=1.0, lv=2):
    """Two leaves that hold the ball of a hinge at c between them and run out in a point beyond it. way = direction they grow in."""
    lod = part.tool.lod
    if lod > lv:
        return
    n, w = Vector(axis).normalized(), Vector(way)
    w = (w - n * w.dot(n)).normalized()
    f = monotone([(0.0, -0.34, 0.085, 0.060, 0.0), (0.16, -0.24, 0.150, 0.115, 0.0), (0.42, -0.04, 0.205, 0.180, 0.0), (0.62, 0.12, 0.200, 0.165, 0.012), (0.84, 0.32, 0.165, 0.085, 0.060), (1.0, 0.47, 0.130, 0.008, 0.125)])
    for s in (-1, 1):
        u_ = w.cross(n) * s

        def at(u, v, s=s):
            along, off, half, lift = f(v)
            up = UP - w * UP.dot(w) - n * UP.dot(n)
            up = up.normalized() if up.length > 0.2 else Vector((0, 0, 0))
            return c + (w * along + n * (s * (off - 0.035 * u * u * (half / 0.18))) + u_ * (u * half) + up * lift) * k
        petal(part, at, ([-1, -0.62, -0.2, 0.2, 0.62, 1], [-1, -0.25, 0.25, 1], [-1, 1]), (grid(9, 0), [0, 0.2, 0.42, 0.66, 0.85, 1], [0, 0.45, 1]), 0.050 * k,
              lambda u, v: "opal_dim" if v < 0.2 else "opal" if v < 0.75 else "opal_rose", "plum", "glow_rose" if lod < 2 else "opal", -1)


def hub(part, c, axis, k=1.0, n=(18, 10, 6)):
    """The ball of a hinge: light in the middle zone, it turns between the leaves of `fork`."""
    r = 0.165 * k
    steps = pick(part, (10, 6, 3))
    rows = []
    for i in range(steps + 1):
        a = math.pi * i / steps
        q = abs((i + 0.5) / steps - 0.5)
        rows.append((0 if i in (0, steps) else r * math.sin(a), -r * math.cos(a), "glow_pink" if q < 0.12 or part.tool.lod == 2 else "plum" if q < 0.32 else "glow_rose"))
    spun(part, c, axis, rows, n)


# ------------------------------------------------------------------ the one motif: a whorl of petals that closes to a bud
class Whorl:
    """`count` petals round an axis. rows = (share of the length, radius, height above `centre`, half width in degrees); the hinge of petal k
    is a level roller at hinge = (radius, height). + turns a petal outwards about axis x direction."""

    def __init__(self, centre, axis, e1, e2, count, phase, hinge, rows, keel=0.0, bend=0.10):
        self.c, self.a, self.e1, self.e2 = Vector(centre), Vector(axis), Vector(e1), Vector(e2)
        self.count, self.phase, self.h, self.f, self.keel, self.bend = count, phase, hinge, monotone(rows), keel, bend

    def way(self, deg):
        a = math.radians(deg)
        return self.e1 * math.cos(a) + self.e2 * math.sin(a)

    def angle(self, k):
        return self.phase + 360.0 * k / self.count

    def pivot(self, k):
        return self.c + self.way(self.angle(k)) * self.h[0] + self.a * self.h[1]

    def hinge(self, k):
        return self.a.cross(self.way(self.angle(k))).normalized()

    def surf(self, k):
        def at(u, v):
            v += self.bend * (1 - u * u) * 4 * v * (1 - v)    # the rows arch: bands of colour follow the shape of the petal
            r, h, w = self.f(v)
            if self.keel:
                r += self.keel * (math.exp(-(u / 0.13) ** 2) - 0.35 * math.exp(-((abs(u) - 0.52) / 0.2) ** 2)) * min(1.0, 5 * v) * min(1.0, 3 * (1 - v))
            return self.c + self.way(self.angle(k) + u * w) * r + self.a * h
        return at

    def draw(self, part, k, us, vs, thick, outer, inner, rim="glow_rose", roller=(0.06, 0.12), n=(10, 6, 0), tones=("ink", "glow_pink")):
        side = 1 if self.e1.cross(self.e2).dot(self.a) < 0 else -1
        petal(part, self.surf(k), us, vs, thick, outer, inner, rim, -side)
        r, w = roller
        if pick(part, n):
            spun(part, self.pivot(k), self.hinge(k), [(r * 0.55, -w, tones[1]), (r, -w * 0.80, tones[0]), (r, w * 0.80, tones[1]), (r * 0.55, w, tones[1])], n)
