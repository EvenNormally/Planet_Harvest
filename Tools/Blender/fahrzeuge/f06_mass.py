"""f06 crystal crab: dimensions, joints, colours and the shape library shared by f06_kristallkrabbe, f06_beine, f06_scheren, f06_panzer.

Unity space, metres, z = walking direction, ground = y 0. Frame of the rest pose: 9.0 x 4.5 x 8.8 m (the game fits the
model into 9 x 4.5 x 10 m, so it keeps its scale). s = -1 left, +1 right. Pivots in this file are the contract between the
three shape files, the movements in f06_kristallkrabbe.motions and Vehicles/WalkerLegs.cs: a shape may change, a pivot may not.

One language for the whole animal: a dark violet core, on it puffed mother-of-pearl shells with growth ribs (puff), round
joints that are lenses in a pearl ring (lens), crystals (gem) and light in the open seams (line, Limb.vein). No paint, no
metal, no bolts, one accent: pink.
"""
import math

from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

from fahrzeug_kit import K, X, Y, Z, Hull, Scratch, add_faces, axis_frame, circle, hexc, monotone, smooth  # noqa: F401

SHELL = 10                                                # Field Finish class "alien shell" (uv1.x = class + 1 = 11, Art Bible)
K.PALETTE.update({
    "pearl": (hexc("#EDE6F4"), SHELL),
    "pearl_rose": (hexc("#EFD0E6"), SHELL),
    "pearl_shade": (hexc("#BDB0DA"), SHELL),
    "shell_plum": (hexc("#80529F"), SHELL),
    "shell_deep": (hexc("#3B2A5E"), SHELL),
    "shell_night": (hexc("#1D1730"), K.JOINT),
    "cushion": (hexc("#533A7C"), K.JOINT),
    "bubble": (hexc("#F6C3E8"), K.CRYSTAL),
    "glow_pink": (hexc("#FF4FC8"), K.CRYSTAL),
    "glow_rose": (hexc("#FF9CE2"), K.CRYSTAL),
    "rose_quartz": (hexc("#E883CF"), K.CRYSTAL),
})
UP = Vector(Y)

SIDES = ((-1, "L"), (1, "R"))


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


# ------------------------------------------------------------------ body: broad, flat, heart shaped (widest before the middle)
BODY = Hull([                                             # z, top, waist, bottom, half width, exponents above / below the waist
    (2.05, 2.46, 2.12, 1.72, 0.95, 2.1, 2.1), (1.70, 2.76, 2.12, 1.48, 1.72, 2.2, 2.2), (1.05, 3.04, 2.12, 1.28, 2.36, 2.3, 2.3),
    (0.30, 3.18, 2.12, 1.20, 2.56, 2.3, 2.4), (-0.60, 3.18, 2.12, 1.20, 2.46, 2.3, 2.4), (-1.55, 3.04, 2.10, 1.28, 1.96, 2.3, 2.3),
    (-2.35, 2.78, 2.08, 1.46, 1.34, 2.2, 2.2), (-2.85, 2.48, 2.05, 1.72, 0.78, 2.1, 2.1)])
BODY_PIVOT = Vector((0, 2.1, 0))

# ------------------------------------------------------------------ eight legs: rows from rear (0) to front (3)
ROWS = ((2.02, 1.72, -1.22, -38.0, 2.30), (2.32, 1.70, -0.46, -14.0, 2.15),  # hip x, y, z, plane angle from the side axis to +z, reach
        (2.38, 1.70, 0.30, 8.0, 2.10), (2.18, 1.72, 1.02, 30.0, 2.25))
KNEE = (1.05, 2.80)                                       # (distance from the hip, height) in the leg plane
ANKLE = (1.85, 0.80)
LEGS = 8
STROKE, STEP = 0.5, 0.42                                  # half the way of a standing claw, height of a step
PIVOT_ARM = 4.5                                           # VehicleRig.PivotArm: distance of the claws from the centre when turning


def leg(i):
    """(side, row) of leg i. Even and odd legs step in turn, so neighbours and opposite legs never share a parity."""
    row = i // 2
    right = (i % 2 == 1) != (row % 2 == 1)
    return (1 if right else -1), row


def leg_frame(i):
    """Hip, level direction d of the leg plane, its normal t (+ turns the leg outwards and up)."""
    s, row = leg(i)
    x, y, z, angle, _ = ROWS[row]
    a = math.radians(angle)
    d = Vector((s * math.cos(a), 0, math.sin(a)))
    return Vector((s * x, y, z)), d, d.cross(Vector((0, 1, 0))).normalized()


def leg_joints(i):
    """Hip, knee, ankle, claw tip (on the ground)."""
    hip, d, _ = leg_frame(i)
    reach = ROWS[leg(i)[1]][4]
    return [hip] + [Vector((hip.x + d.x * h, y, hip.z + d.z * h)) for h, y in (KNEE, ANKLE, (reach, 0.0))]


# ------------------------------------------------------------------ claws (chelae): left = heavy crusher, right = slim cutter
SHOULDER = Vector((1.55, 1.75, 1.55))
ELBOW = Vector((2.46, 1.96, 2.28))
WRIST = Vector((2.28, 1.92, 2.74))
CLAW_TIP = {-1: Vector((1.36, 1.56, 4.46)), 1: Vector((1.26, 1.60, 4.62))}     # x mirrored by the side
HINGE_AT = {-1: 0.42, 1: 0.40}                            # share of the way wrist -> tip where the moving finger is hinged
HINGE_UP = {-1: 0.34, 1: 0.22}


def claw_dir(s):
    return (mir(CLAW_TIP[s], s) - mir(WRIST, s)).normalized()


def finger_hinge(s):
    w, t = mir(WRIST, s), mir(CLAW_TIP[s], s)
    return w + (t - w) * HINGE_AT[s] + Vector((0, HINGE_UP[s], 0))


def finger_axis(s):
    """Hinge of the moving finger (level, across the hand): - opens it upwards."""
    return Vector((0, 1, 0)).cross(claw_dir(s)).normalized()


# ------------------------------------------------------------------ face
FIELD = Vector((0, 1.80, 2.42))                           # centre of the dissolving field, looks along +z
RING_R, RING2_R = (0.50, 0.62), (0.35, 0.46)              # inner and outer radius of the two rings
IRIS_R, IRIS_COUNT = 0.335, 6                             # the blades close the hole of the inner ring; hinges on this radius
FIELD_REACH = 2.62                                        # nothing of the face (except claws, jaws, palps) lies further in front
JAW = Vector((0.40, 1.08, 1.98))
FLAP = Vector((0.17, 1.02, 2.06))
PALP = (Vector((0.76, 1.22, 1.92)), Vector((0.86, 0.96, 2.36)))
EYE = Vector((0.82, 2.70, 1.58))                          # root of the eye stalk
EYEBALL = Vector((0.98, 3.20, 1.80))
ANTENNA = (Vector((0.40, 2.62, 1.86)), Vector((0.62, 3.22, 2.72)))


def iris_hinge(k):
    a = 2 * math.pi * k / IRIS_COUNT
    return FIELD + Vector((math.cos(a) * IRIS_R, math.sin(a) * IRIS_R, 0.03))


# ------------------------------------------------------------------ back
PLATES = ((1.08, 0.20), (0.12, -0.76), (-0.84, -1.72))    # z front, z rear of the vent plates, front to rear
PLATE_A = (33.0, 76.0)                                    # angle of the outer and inner edge on BODY (right side)


def plate_pivot(k, s):
    z = sum(PLATES[k]) / 2
    return mir(BODY.at(z, PLATE_A[1], 0.02), s)


def cluster_base(k, s):
    """Foot point and direction of the crystal cluster on plate k."""
    z = sum(PLATES[k]) / 2 - 0.10
    a = 52.0
    return mir(BODY.at(z, a, 0.07), s), (mir(BODY.normal(z, a), s) + Vector((0, 0.5, 0))).normalized()


CROWN = Vector((0, 2.98, -1.62))                          # foot of the big crystal; its tip is the highest point (4.50)
CROWN_TIP = 4.50
TAIL_CRYSTAL = Vector((0, 2.62, -2.58))
SEAT = Vector((0, 3.52, 0.12))                            # top of the saddle; the rider KNEELS on it (clip "Ride"), shins flat
SEAT_PAD = (0.36, -0.36, 0.42)                            # flat part of the saddle: half width, z behind, z in front
YOKE = Vector((0, 3.30, 0.92))
GRIP = Vector((0.34, 4.33, 0.53))                          # the hands of the kneeling rider
GILL = ((-1.78, 14.0), (-2.08, 14.0), (-2.36, 14.0))      # z and angle on BODY
TAIL = (Vector((0, 2.02, -2.80)), Vector((0, 1.92, -3.42)), Vector((0, 1.46, -3.82)), Vector((0, 0.98, -3.62)))
HEART = Vector((0, 1.22, -0.10))
POD = Vector((1.06, 1.86, -3.02))                         # stage 1 storage sacs beside the tail
WREATH = Vector((0, 3.55, -1.62))                         # stage 2 storage ring round the crown
WREATH_R = 0.78
FIELD_ARM = BODY.at(1.36, 42.0, 0.04)                    # stage 3 field arms, root and wheel
FIELD_WHEEL = Vector((1.78, 3.22, 2.72))


def gill_pivot(j, s):
    return mir(BODY.at(*GILL[j], 0.02), s)


# ------------------------------------------------------------------ shape library
SHARE_T, SHARE_A = (1.0, 0.52, 0.30), (1.0, 0.55, 0.36)   # stations along / corners round a form on the three levels


def lerp(a, b, t):
    return a + (b - a) * t


def frame(origin, forward, s=1, up=Y):
    """Limb frame (o, u, d) -> Unity: d along `forward`, o to the outer side of the vehicle (mirrored for s = -1), u up."""
    d = Vector(forward).normalized()
    o = Vector(up).cross(d).normalized()
    m = Matrix((o * s, d.cross(o), d)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def plane_frame(origin, forward, side, up):
    """Limb frame with the given side axis o; u is the perpendicular of both that looks along `up`."""
    d, o = Vector(forward).normalized(), Vector(side).normalized()
    u = o.cross(d).normalized()
    u = u if u.dot(Vector(up)) > 0 else -u
    m = Matrix((o, u, d)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def swollen(m, h, scale):
    """Frame m stretched along its own axes about the local point h, which stays where it is."""
    return m @ Matrix.Translation(Vector(h)) @ Matrix.Diagonal((*scale, 1)) @ Matrix.Translation(-Vector(h))


def opened(m, h, degrees):
    """Frame m turned about the level axis through the local point h: + lifts what lies in front of it."""
    c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    turn_ = Matrix(((1, 0, 0, 0), (0, c, s, 0), (0, -s, c, 0), (0, 0, 0, 1)))
    return m @ Matrix.Translation(Vector(h)) @ turn_ @ Matrix.Translation(-Vector(h))


def ground(part, verts, faces):
    """Remembers a closed body of a part as it is really drawn; the open edges of the shells on it end inside (seated)."""
    part.tool.__dict__.setdefault("crab_ground", {}).setdefault((part.name, part.tool.lod), []).append(
        BVHTree.FromPolygons([Vector(v) for v in verts], [tuple(f) for f in faces], all_triangles=False, epsilon=0.0))


def seated(part, top, low):
    """Where the edge of a shell ends: on the way from `top` down through `low`, `gap` inside the first body it meets."""
    trees = part.tool.__dict__.get("crab_ground", {}).get((part.name, part.tool.lod))
    if not trees:
        return low
    gap = (0.022, 0.032, 0.090)[part.tool.lod]
    way = (low - top).normalized()
    hits = [(d, t) for d, t in ((t.ray_cast(top, way, 0.30)[3], t) for t in trees) if d is not None]
    if hits:
        d, tree = min(hits, key=lambda h: h[0])
        deep = tree.ray_cast(top + way * (d + 0.001), way, 0.30)[3]          # a thin rim: only half way through it
        return top + way * (d + (gap if deep is None else min(gap, deep * 0.45)))
    loc = min((t.find_nearest(low) for t in trees), key=lambda r: r[3])[0]
    return loc + (loc - low).normalized() * gap


def puff(part, at, nx, ny, color="pearl", rim="pearl_shade", lift=0.05, dome=0.0, edge=0.05, ribs=(0, 0.0, "x"), thick=None, sink=0.05, soft=0.5,
         back="shell_deep", lv=2, fine=False):
    """Puffed shell: at(x, y, off) -> point, x and y from -1 to 1 across it, off = height over the ground it lies on. The edge
    dives steeply into the ground over the share `edge` of the half size. ribs = (count, height, axis they follow each other on):
    pillows with a sharp crease in between, like the growth ribs of a scallop. thick = None: open below, the edge ends `sink` below
    the ground (buried in what carries the shell), otherwise a closed shell of that thickness with the colour `back` inside.
    fine = one more station on the edge of level 0, for the big shells."""
    lod = part.tool.lod
    if lod > lv:
        return
    solid = thick is not None
    lift = lift if solid else lift + (0, 0.006, 0.035)[lod]
    count, high, way = ribs

    def stations(n, ribbed):
        if ribbed and count and lod < 2:
            n = count * (3, 2)[lod]
        else:
            n = max(1, int(round(n * (1, 0.5, 0.14)[lod])))
        e = edge if lod < 2 else max(edge, 0.24)
        inner = [-1 + e + (2 - 2 * e) * i / n for i in range(n + 1)]
        return [-1.0] + [-1 + edge * 0.30] * (fine and not lod) + inner + [1 - edge * 0.30] * (fine and not lod) + [1.0]
    us, vs = stations(nx, way == "x"), stations(ny, way == "y")
    brink = 0.0 if solid else -sink

    def height(a, b):
        e = max(abs(a), abs(b))
        if e > 0.9999:
            return brink
        if fine and not lod and e > 1 - edge * 0.5:
            return lift * 0.68
        q = a if way == "x" else b
        r = high * (abs(math.sin(math.pi * count * (q / (1 - edge) + 1) / 2)) ** 0.7 - 0.5) if count and lod < 2 else 0.0
        return lift + dome * (1 - a * a) * (1 - b * b) + r

    def spot(a, b, off):
        return at(a * math.sqrt(1 - soft * b * b / 2), b * math.sqrt(1 - soft * a * a / 2), off)
    m, n = len(us), len(vs)
    if solid:
        verts = [tuple(spot(a, b, height(a, b))) for b in vs for a in us]
    else:
        verts = [tuple(seated(part, Vector(spot(a, b, lift)), Vector(spot(a, b, -sink))) if max(abs(a), abs(b)) > 0.9999 else spot(a, b, height(a, b))) for b in vs for a in us]
    wide = 2 if fine and not lod else 1
    faces, colors = [], []
    for j in range(n - 1):
        for i in range(m - 1):
            faces.append((j * m + i, j * m + i + 1, (j + 1) * m + i + 1, (j + 1) * m + i))
            colors.append(color if lod == 2 else rim if i < wide or j < wide or i > m - 2 - wide or j > n - 2 - wide else color)
    if not solid:
        open_faces(part, verts, faces, colors, ((n - 1) // 2) * (m - 1) + (m - 1) // 2, Vector(at(0, 0, 0.05)) - Vector(at(0, 0, 0)))
        return
    # inside: only every rib counts there, so the stations between are left out and the rim is a strip to the nearest one
    iu = [0] + [i for i in range(1, m - 1) if lod or (i - 1 - (wide - 1)) % 3 == 0] + [m - 1]
    iv = [0] + [j for j in range(1, n - 1) if lod or j % 3 == 1] + [n - 1]
    index = {}
    for j in range(n):
        for i in range(m):
            rim_ = i in (0, m - 1) or j in (0, n - 1)
            if rim_ or i in iu and j in iv:
                index[i, j] = len(verts)
                verts.append(tuple(spot(us[i], vs[j], -thick * (0.55 if rim_ else 1.0))))
    for j0, j1 in zip(iv, iv[1:]):
        for i0, i1 in zip(iu, iu[1:]):
            ring = [(i, j0) for i in range(i0, i1)] + [(i1, j) for j in range(j0, j1)] + [(i, j1) for i in range(i1, i0, -1)] + [(i0, j) for j in range(j1, j0, -1)]
            faces.append(tuple(index[c] for c in ring if c in index)[::-1])
            colors.append(back)
    loop = [(i, 0) for i in range(m)] + [(m - 1, j) for j in range(1, n)] + [(i, n - 1) for i in reversed(range(m - 1))] + [(0, j) for j in reversed(range(1, n - 1))]
    k = len(loop)
    for q in range(k):
        (a, b), (c, d) = loop[q], loop[(q + 1) % k]
        faces.append((b * m + a, index[a, b], index[c, d], d * m + c))
        colors.append(rim)
    add_faces(part, verts, faces, colors)


def open_faces(part, verts, faces, colors, sample, outward):
    """Open mesh, one colour per face; face `sample` has to look along `outward` (Unity space)."""
    a, b, c = (Vector(verts[i]) for i in faces[sample][:3])
    if (b - a).cross(c - a).dot(Vector(outward)) < 0:
        faces = [tuple(reversed(f)) for f in faces]
    with Scratch(part) as bm:
        new = [bm.verts.new(K.B(v)) for v in verts]
        for f, color in zip(faces, colors):                 # B() is a mirror: the winding turns round
            face = bm.faces.new([new[i] for i in reversed(f)])
            face.material_index = part._slot(color)
            face.smooth = True


def on_hull(hull, z0, z1, a0, a1, s=1, raise_=0.0):
    """at() of a shell on a hull: x runs from z0 to z1, y from angle a0 to a1 (numbers or functions of z); s = -1 mirrors it."""
    def at(x, y, o):
        z = lerp(z0, z1, (x + 1) / 2)
        lo, hi = a0(z) if callable(a0) else a0, a1(z) if callable(a1) else a1
        return mir(hull(z, lerp(lo, hi, (y + 1) / 2), raise_ + o), s)
    return at


class Limb:
    """Smooth limb in a frame (o, u, d). Keys: (t, o, u, d, half width, height above, height below, exponent).
    Angle 0 = outer side (o), 90 = top (u), -90 = bottom."""

    def __init__(self, keys, m=None):
        self.m = m if m is not None else Matrix.Identity(4)
        self.turn = self.m.to_3x3()
        self.skew = self.turn.inverted().transposed()        # normals of a stretched frame
        self.keys = [(k[0], Vector(k[1:4])) for k in keys]
        self.size = monotone([(k[0],) + tuple(k[4:]) for k in keys])
        self.t0, self.t1 = keys[0][0], keys[-1][0]

    def centre(self, t):
        ks = self.keys
        i = next((k for k in range(len(ks) - 1) if t <= ks[k + 1][0]), len(ks) - 2)

        def slope(j):
            a, b = ks[max(0, j - 1)], ks[min(len(ks) - 1, j + 1)]
            return (b[1] - a[1]) / (b[0] - a[0])
        (ta, a), (tb, b) = ks[i], ks[i + 1]
        h = tb - ta
        s = (t - ta) / h
        return a * (2 * s ** 3 - 3 * s * s + 1) + slope(i) * (h * (s ** 3 - 2 * s * s + s)) + b * (3 * s * s - 2 * s ** 3) + slope(i + 1) * (h * (s ** 3 - s * s))

    def axes(self, t):
        e = 0.004 * (self.t1 - self.t0)
        a, b = max(self.t0, t - e), min(self.t1, t + e)
        f = (self.centre(b) - self.centre(a)).normalized()
        side = (Vector(X) - f * f.x).normalized()
        return side, f.cross(side), f

    def raw(self, t, a):
        t = min(max(t, self.t0), self.t1)
        w, hu, hd, n = self.size(t)
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        r = (abs(c) ** n + abs(s) ** n) ** (-1.0 / n)
        side, top, _ = self.axes(t)
        return self.centre(t) + side * (w * r * c) + top * ((hu if s >= 0 else hd) * r * s)

    def normal_local(self, t, a):
        e = 0.004 * (self.t1 - self.t0)
        dt = self.raw(min(self.t1, t + e), a) - self.raw(max(self.t0, t - e), a)
        da = self.raw(t, a + 1.0) - self.raw(t, a - 1.0)
        n = da.cross(dt)
        return n.normalized() if n.length > 1e-10 else self.axes(t)[2]

    def at(self, t, a, off=0.0):
        p = self.raw(t, a)
        return self.m @ p + self.normal(t, a) * off if off else self.m @ p

    def normal(self, t, a):
        return (self.skew @ self.normal_local(t, a)).normalized()

    def patch(self, t0, t1, a0, a1, raise0=0.0, raise1=0.0, taper=0.0):
        """at() of a shell on this limb: x along it, y round it. raise0/1 = height of its rear and front end; taper narrows the front."""
        am, ah = (a0 + a1) / 2, (a1 - a0) / 2

        def at(x, y, o):
            u = (x + 1) / 2
            return self.at(lerp(t0, t1, u), am + ah * y * (1 - taper * x), lerp(raise0, raise1, u) + o)
        return at

    def core(self, part, nt, na, color, t0=None, t1=None, off=0.0, dense=1.0, lv=2):
        """Closed body. color: name or f(t, angle) per face; dense > 1 crowds the rings towards the tip."""
        lod = part.tool.lod
        if lod > lv:
            return
        t0, t1 = self.t0 if t0 is None else t0, self.t1 if t1 is None else t1
        nt, na = max(3, int(round(nt * SHARE_T[lod]))), max(6, int(round(na * SHARE_A[lod])))
        ts = [t0 + (t1 - t0) * (1 - (1 - i / nt) ** dense) for i in range(nt + 1)]
        verts = [tuple(self.at(t, 360.0 * k / na, off)) for t in ts for k in range(na)]
        faces, colors = [], []
        for i in range(nt):
            for k in range(na):
                j = (k + 1) % na
                faces.append((i * na + k, i * na + j, (i + 1) * na + j, (i + 1) * na + k))
                a = (360.0 * (k + 0.5) / na + 180) % 360 - 180
                colors.append(color if isinstance(color, str) else color((ts[i] + ts[i + 1]) / 2, a))
        faces += [tuple(range(na))[::-1], tuple(range(nt * na, (nt + 1) * na))]
        add_faces(part, verts, faces, colors + [colors[0], colors[-1]])
        ground(part, verts, faces)

    def vein(self, part, pts, r=0.02, color="glow_pink", steps=3, sides=5, lv=1, lie=0.25):
        """Glowing line on the surface through (t, angle); both ends dive below it."""
        lod = part.tool.lod
        if lod > lv:
            return
        steps = steps if lod == 0 else 1
        row = [(lerp(p[0], q[0], k / steps), lerp(p[1], q[1], k / steps)) for p, q in zip(pts, pts[1:]) for k in range(steps)] + [pts[-1]]
        path = [self.at(t, a, r * (lie if lod == 0 else lie + 0.4)) for t, a in row]
        path[0], path[-1] = self.at(*row[0], -2.5 * r), self.at(*row[-1], -2.5 * r)
        part.add(K.geo_sweep([tuple(p) for p in path], circle(r, sides if lod == 0 else 3)), None, color, keep=True)


def turn(part, centre, axis, rows, n=24, lv=2, thin=(), scale=(1, 1), ring=False, base=False):
    """Turned body, rows (radius, height along the axis, colour to the next row); radius 0 = pole, open ends get a disc.
    `thin` = rows that levels 1 and 2 leave out, ring = the last row is joined to the first one,
    base = shells of the same part sit on it."""
    lod = part.tool.lod
    if lod > lv:
        return
    if lod:
        rows = [r for i, r in enumerate(rows) if i not in thin]
    if lod == 2 and len(rows) > 6:
        rows = rows[::2] if ring else rows[:1] + rows[1:-1][::2] + rows[-1:]
    n = (n, max(8, int(n * 0.50)), max(6, int(n * 0.28)))[lod]
    m = axis_frame(centre, axis) @ Matrix.Diagonal((scale[0], scale[1], 1, 1))
    verts, loops, faces, colors = [], [], [], []
    for r, h, _ in rows:
        c = 1 if r < 1e-6 else n
        loops.append(list(range(len(verts), len(verts) + c)))
        verts += [tuple(m @ Vector((r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n), h))) for k in range(c)]
    for i in range(len(rows) if ring else len(rows) - 1):
        a, b = loops[i], loops[(i + 1) % len(rows)]
        for k in range(n):
            f = tuple(dict.fromkeys((a[k % len(a)], a[(k + 1) % len(a)], b[(k + 1) % len(b)], b[k % len(b)])))
            if len(f) > 2:
                faces.append(f)
                colors.append(rows[i][2])
    if not ring:
        for loop, color in ((loops[0], rows[0][2]), (loops[-1], rows[-1][2])):
            if len(loop) > 1:
                faces.append(tuple(loop))
                colors.append(color)
    add_faces(part, verts, faces, colors)
    if base:
        ground(part, verts, faces)


def orb(part, c, r, color="shell_night", n=18, axis=Y, lv=2):
    steps = (8, 5, 4)[part.tool.lod]
    turn(part, c, axis, [(r * math.sin(math.pi * i / steps) if 0 < i < steps else 0, -r * math.cos(math.pi * i / steps), color) for i in range(steps + 1)], n, lv)


def lens(part, c, axis, r, h, n=20, glass=0.60, lv=2, shell="pearl"):
    """Round joint of the animal: a pearl ring with a glowing lens on both faces. It looks the same from every angle it turns to."""
    g = r * glass
    side = [(0, h + 0.10 * r, "glow_pink"), (g * 0.62, h + 0.055 * r, "glow_pink"), (g, h - 0.10 * r, "shell_night"), (g * 1.12, h - 0.09 * r, shell), (g * 1.24, h + 0.03 * r, shell),
            (r * 0.93, h * 0.68, shell), (r, h * 0.22, shell)]
    if part.tool.lod == 1:
        side = [side[0], side[2], side[4], side[6]]
    if part.tool.lod == 2:
        side = [(0, h, "glow_pink"), (r * 0.96, h * 0.5, shell)]
    rows = [(q, -z, tone) for q, z, tone in side]
    back = [(q, z) for q, z, _ in reversed(side)]
    tones = [tone for _, _, tone in side[:-1]]              # colour of a stretch belongs to its inner row
    rows += [(q, z, tones[len(back) - 2 - i] if i < len(back) - 1 else "glow_pink") for i, (q, z) in enumerate(back)]
    lod = part.tool.lod
    n = (n, max(8, int(n * 0.5)), 6)[lod]
    keep, part.tool.lod = lod, 0                            # the rows are chosen above
    try:
        turn(part, c, axis, rows, n)
    finally:
        part.tool.lod = keep


def line(part, pts, r, color="glow_pink", steps=2, sides=5, lv=1):
    """Round line along points (smoothed): light in a seam, ribs."""
    lod = part.tool.lod
    if lod > lv:
        return
    part.add(K.geo_sweep(smooth([tuple(p) for p in pts], (steps, 1, 1)[lod]), circle(r, (sides, 3, 3)[lod])), None, color, keep=True)


def tapered(part, points, color, n=16, steps=4, lv=2, squash=1.0, up=Y):
    """Round limb through points (x, y, z, radius), smooth between them; squash < 1 flattens it along `up`."""
    lod = part.tool.lod
    if lod > lv:
        return
    path = smooth(points, (steps, 2, 1)[lod])
    n = max(5, int(round(n * (1.0, 0.6, 0.38)[lod])))
    verts, faces = [], []
    for i, p in enumerate(path):
        a, b = Vector(path[max(0, i - 1)][:3]), Vector(path[min(len(path) - 1, i + 1)][:3])
        t = (b - a).normalized()
        side = t.cross(Vector(up)).normalized()
        top = side.cross(t)
        verts += [tuple(Vector(p[:3]) + side * (math.cos(2 * math.pi * k / n) * p[3]) + top * (math.sin(2 * math.pi * k / n) * p[3] * squash)) for k in range(n)]
    m = len(path)
    for i in range(m - 1):
        faces += [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for k in range(n)]
    faces += [tuple(range(n))[::-1], tuple(range((m - 1) * n, m * n))]
    part.add((verts, faces), None, color, keep=True)


def leaf(part, rows, color="pearl", back="pearl_shade", edge=None, thick=0.05, cup=-0.2, nu=6, nv=8, lv=2):
    """Curved shell blade, thickest along its middle, sharp at the rims. rows = (point, half width, normal), smooth in between;
    width 0 closes it to a tip. cup > 0 lifts the rims along the normal, < 0 lowers them; edge = colour of both rims."""
    lod = part.tool.lod
    if lod > lv:
        return
    flat = [(*p, w, *n) for p, w, n in rows]
    path = smooth(flat, max(1, int(round(nv * (1, 0.55, 0.3)[lod] / (len(flat) - 1)))))
    nu = max(2, int(round(nu * (1, 0.6, 0.34)[lod] / 2)) * 2)
    us = [-1 + 2 * i / nu for i in range(nu + 1)]
    if edge and nu >= 4:
        us[1], us[-2] = -0.80, 0.80
    widest = max(r[3] for r in path)
    front, rear = [], []
    for i, r in enumerate(path):
        c, w = Vector(r[:3]), max(0.0, r[3])
        t = (Vector(path[min(len(path) - 1, i + 1)][:3]) - Vector(path[max(0, i - 1)][:3])).normalized()
        across = t.cross(Vector(r[4:7])).normalized()
        n = across.cross(t).normalized()
        h = thick / 2 * min(1.0, 1.7 * w / widest)
        for u in us:
            p = c + across * (u * w) + n * (cup * w * u * u)
            d = n * (h * math.sqrt(max(0.0, 1 - u * u)))
            front.append(tuple(p + d))
            rear.append(tuple(p - d))
    m, o = len(us), len(front)
    faces, colors = [], []
    for j in range(len(path) - 1):
        for i in range(m - 1):
            q = (j * m + i, j * m + i + 1, (j + 1) * m + i + 1, (j + 1) * m + i)
            faces += [q, tuple(o + k for k in reversed(q))]
            colors += [edge if edge and nu >= 4 and i in (0, m - 2) else color, back]
    for j in (0, len(path) - 1):
        for i in range(m - 1):
            faces.append((j * m + i, j * m + i + 1, o + j * m + i + 1, o + j * m + i))
            colors.append(back)
    add_faces(part, front + rear, faces, colors)


def horn(part, base, axis, r, h, color="pearl", bend=(0, 0, 0), n=8, lv=1, tip=None, sink=0.05):
    """Curved thorn: round foot sunk into what it stands on, tip bent by `bend` (metres)."""
    lod = part.tool.lod
    if lod > lv:
        return
    n, steps = (n, 5, 4)[lod], (5, 2, 1)[lod]
    base, axis, bend = Vector(base), Vector(axis).normalized(), Vector(bend)
    verts, faces, colors = [], [], []
    for i in range(steps):
        t = i / steps
        m = axis_frame(base + axis * (h * t - (sink if i == 0 else 0)) + bend * t * t, axis * h + bend * 2 * t)
        rr = r * (1 - t) ** 0.75
        verts += [tuple(m @ Vector((rr * math.cos(2 * math.pi * k / n), rr * math.sin(2 * math.pi * k / n), 0))) for k in range(n)]
    verts.append(tuple(base + axis * h + bend))
    for i in range(steps - 1):
        faces += [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for k in range(n)]
        colors += [tip if tip and i >= steps - 2 else color] * n
    faces += [((steps - 1) * n + k, (steps - 1) * n + (k + 1) % n, steps * n) for k in range(n)] + [tuple(range(n))[::-1]]
    add_faces(part, verts, faces, colors + [tip or color] * n + [color])


FACETS = ("glow_pink", "rose_quartz", "glow_pink", "glow_rose", "glow_pink", "rose_quartz")


def gem(part, foot, axis, r, h, seed=0, lv=1, sides=6, sink=0.04):
    """Crystal: uneven hexagonal column with a slanted point, facets in tones of the one accent; its root is sunk into the ground."""
    lod = part.tool.lod
    if lod > lv:
        return
    m, sides = axis_frame(foot, axis), (sides, 5, 4)[lod]
    rows = [(0.78, -sink, 0.0), (1.0, h * 0.22, 0.0), (0.86, h * 0.70, 0.06 * h)] if lod < 2 else [(0.9, -sink, 0.0), (0.95, h * 0.66, 0.0)]
    verts = []
    for q, z, wild in rows:
        for k in range(sides):
            a = 2 * math.pi * k / sides + seed * 1.9
            rr = r * q * (1 + 0.10 * math.sin(2.4 * k + seed))
            verts.append(tuple(m @ Vector((rr * math.cos(a), rr * math.sin(a), z + wild * math.sin(1.7 * k + 2.1 * seed)))))
    verts.append(tuple(m @ Vector((r * 0.18 * math.cos(seed), r * 0.18 * math.sin(seed), h))))
    faces, colors = [tuple(range(sides))[::-1]], ["glow_pink"]
    top = len(rows) - 1
    for k in range(sides):
        j = (k + 1) % sides
        for i in range(top):
            faces.append((i * sides + k, i * sides + j, (i + 1) * sides + j, (i + 1) * sides + k))
            colors.append(FACETS[(k + seed) % 6])
        faces.append((top * sides + k, top * sides + j, (top + 1) * sides))
        colors.append("glow_rose" if (k + seed) % 3 else "glow_pink")
    add_faces(part, verts, faces, colors)
