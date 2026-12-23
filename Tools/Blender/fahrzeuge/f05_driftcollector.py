"""f05 drift collector (AlienVehicle_DriftCollector): a hovering ray of mother-of-pearl, built by somebody else.

One broad mantle carries everything: a dark violet body, on it puffed pearl scutes with open seams, cyan veins in the seams.
In front the collecting mouth, a bell of pearl with six leaf petals, in it the vortex (Wirbel), free to be seen from the front;
two cephalic lobes beside it, two gatherer arms of floating beads below. The wing tips, the elevon feathers, the tail beads,
the four hover lenses under the wings and the halo under the belly float: a gap with light in it, no axle, no strut.
On the back empty sockets wait for the storage bubbles of the stages: Seitenspeicher (1), Heckspeicher (2), Grossspeicher (4);
stage 3 is the Sammelkrone, a halo of crystal spires over the mouth, with the Kronenrad. Nothing is bolted, there is no metal
colour and one accent only (cyan, glow slots).

Unity space, metres, z = driving direction, ground = y 0. Conventions: fahrzeug_kit.py. The game spawns hover vehicles
unscaled (VehicleBay.Show: ModelLibrary.Spawn, not SpawnFitted). Ridden, the model origin is the rider centre - 1.05 m and
the first-person eye is at (0, 1.85, 0); the saddle is placed so that a SEATED rider has his eyes there.
Names, pivots, axes and rest poses of the moving parts are the contract with Vehicles/VehicleMotions.cs.
"""
import math

from mathutils import Matrix, Vector

from fahrzeug_kit import (K, X, Y, Z, Hull, Scratch, add_faces, axis_frame, ball, circle, hexc, limb, monotone, shell, smooth,
                          turned)

NAME = "AlienVehicle_DriftCollector"
CATEGORY = "AlienTech"
DESCRIPTION = ("Schwebe-Sammler: Rochen aus Perlmuttschalen mit Sammelmund (sechs Blaetter, Wirbel), Kopfflossen, zwei Greifarmen aus "
               "schwebenden Gliedern, vier Schwebelinsen, Kristallkern, Sammelring und Speicherblasen je Ausbaustufe. Pivot = Boden.")
SIZE = 4.4
# x and z: footprint of the spec box (VehicleBay: 4.4 x 0.9 x 3.6 m, not fitted); y: height of the first model (0.955 m).
OLD_SIZE = (4.4, 0.955, 3.6)
AO_REACH = 0.30
PARTS = ("Ring", "Wirbel", "Kern", "Lenker", "Schwebekissen0", "Schwebekissen1", "Schwebekissen2", "Schwebekissen3",
         "Gondel0", "Gondel1", "Gondel2", "Gondel3", "Fuehler_L", "Fuehler_R", "Fluegelspitze_L", "Fluegelspitze_R",
         "Seitenspeicher", "Heckspeicher", "Sammelkrone", "Kronenrad", "Grossspeicher")
ANCHORS = ("Sitzpunkt", "Augpunkt", "Hand_L", "Hand_R", "Fuss_L", "Fuss_R", "Sammelpunkt", "Strahlpunkt",
           "Schwebepunkt0", "Schwebepunkt1", "Schwebepunkt2", "Schwebepunkt3")

SHELL = 10                      # Field Finish class "alien shell" (uv1.x = class + 1 = 11, Art Bible)
K.PALETTE.update({
    "pearl": (hexc("#E9E4F4"), SHELL),
    "pearl_ice": (hexc("#CDE6EF"), SHELL),
    "pearl_shade": (hexc("#B7AEDA"), SHELL),
    "shell_violet": (hexc("#7A68BE"), SHELL),
    "shell_deep": (hexc("#352B5E"), SHELL),
    "shell_night": (hexc("#1B1730"), K.JOINT),
    "cushion": (hexc("#4B3C80"), K.JOINT),
    "bubble": (hexc("#C6F1F8"), K.CRYSTAL),
    "crystal_cyan": (hexc("#6FD9EA"), K.CRYSTAL),
})


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


# ------------------------------------------------------------------ joints (contract, do not move)
MOUTH = Vector((0, 0.600, 1.395))                        # centre of the lip plane
MA, MB = 0.390, 0.215                                    # half axes of the lip centre line
VORTEX = Vector((0, 0.600, 1.155))
CORE = Vector((0, 0.985, 0.700))
HEAD = Vector((0, 1.035, 0.400))                         # steering head
GRIP = Vector((0.315, 1.150, 0.300))                     # right grip centre
SEAT_POINT = Vector((0, 1.102, -0.260))
FOOT = Vector((0.585, 0.800, -0.020))                    # right foot rest
PODS = [Vector((-1.180, 0.255, 0.300)), Vector((1.180, 0.255, 0.300)), Vector((-0.920, 0.255, -0.780)), Vector((0.920, 0.255, -0.780))]
BALL_UP = 0.165                                          # joint of a hover lens above its centre
LEGS = [("VL", Vector((-0.625, 0.500, 0.040)), 1), ("VR", Vector((0.625, 0.500, 0.040)), 1),
        ("HL", Vector((-0.625, 0.500, -0.980)), -1), ("HR", Vector((0.625, 0.500, -0.980)), -1)]
LEG_LEN = 0.500
ARM = [Vector((0.530, 0.505, 1.000)), Vector((0.560, 0.375, 1.075)), Vector((0.580, 0.290, 1.190)), Vector((0.580, 0.272, 1.330)),
       Vector((0.560, 0.315, 1.445))]                     # right gatherer arm: root, three joints, tip
LOBE = Vector((0.495, 0.640, 1.285))                     # root of the right cephalic lobe
RING = Vector((0, 0.300, 0.560))                         # halo under the belly
TAIL = [Vector((0, 0.628, -1.560)), Vector((0, 0.622, -1.668)), Vector((0, 0.616, -1.772))]
TIP_HINGE = Vector((1.5650, 0.6626, -0.0548))
ELEVON = Vector((0.9500, 0.6628, -1.0302))               # middle of the hinge line of the right elevon
ELEVON_AXIS = Vector((0.8888, 0, 0.4582))
CROWN = Vector((0, 1.022, 1.262))
WHEEL = Vector((0, 1.022, 1.292))


# ------------------------------------------------------------------ the mantle
class Mantle:
    """Body and wings as ONE smooth surface over the plan (x, z): a thin wing plus a hump above and below the middle."""

    def __init__(self):
        self.le = monotone([(0.0, 1.030), (0.50, 0.990), (0.80, 0.930), (1.10, 0.820), (1.35, 0.665), (1.565, 0.490), (1.80, 0.270),
                            (2.00, 0.010), (2.12, -0.200), (2.21, -0.440)])
        self.te = monotone([(0.0, -1.520), (0.12, -1.490), (0.30, -1.340), (0.66, -1.140), (0.95, -0.990), (1.24, -0.840), (1.565, -0.640),
                            (1.80, -0.575), (2.00, -0.550), (2.12, -0.545), (2.21, -0.540)])
        self.mid = monotone([(0.0, 0.638), (0.50, 0.655), (0.95, 0.663), (1.25, 0.655), (1.565, 0.6626), (1.80, 0.705), (2.00, 0.775), (2.21, 0.890)])
        self.th = monotone([(0.0, 0.118), (0.50, 0.110), (1.00, 0.088), (1.565, 0.062), (1.90, 0.040), (2.10, 0.020), (2.21, 0.005)])
        self.up = monotone([(-1.52, 0.000), (-1.30, 0.045), (-1.00, 0.115), (-0.70, 0.165), (-0.30, 0.185), (0.10, 0.185), (0.40, 0.165), (0.70, 0.140),
                            (0.90, 0.130), (1.03, 0.120)])
        self.up_w = monotone([(-1.52, 0.18), (-1.20, 0.34), (-0.80, 0.50), (-0.30, 0.60), (0.20, 0.64), (0.70, 0.64), (1.03, 0.56)])
        self.down = monotone([(-1.52, 0.000), (-1.20, 0.045), (-0.80, 0.105), (-0.20, 0.135), (0.50, 0.140), (0.90, 0.170), (1.03, 0.190)])
        self.down_w = monotone([(-1.52, 0.18), (-1.20, 0.30), (-0.80, 0.44), (-0.20, 0.54), (0.50, 0.56), (1.03, 0.54)])

    @staticmethod
    def foil(t):
        t = min(max(t, 0.0), 1.0)
        return (1 - (1 - t / 0.32) ** 2.3) ** (1 / 2.3) if t < 0.32 else 1 - ((t - 0.32) / 0.68) ** 1.9

    def y(self, x, z, side):
        ax = abs(x)
        a, b = self.le(ax)[0], self.te(ax)[0]
        t = (a - z) / (a - b)
        w = (self.up_w if side > 0 else self.down_w)(z)[0]
        bump = (self.up if side > 0 else self.down)(z)[0] * max(0.0, 1 - (ax / w) ** 2) ** 2
        return self.mid(ax)[0] + side * (max(0.003, self.th(ax)[0] * self.foil(t)) + bump)

    def z(self, x, t):
        a, b = self.le(abs(x))[0], self.te(abs(x))[0]
        return a - (a - b) * t

    def at(self, x, z, side=1, off=0.0):
        """Point `off` above the surface."""
        p = Vector((x, self.y(x, z, side), z))
        return p + self.normal(x, z, side) * off if off else p

    def normal(self, x, z, side=1):
        e = 0.004
        ax = abs(x)
        a, b = self.le(ax)[0], self.te(ax)[0]
        z0, z1 = max(b, z - e), min(a, z + e)
        dx = Vector((2 * e, self.y(x + e, z, side) - self.y(x - e, z, side), 0))
        dz = Vector((0, self.y(x, z1, side) - self.y(x, z0, side), z1 - z0))
        n = dz.cross(dx).normalized()
        return n if n.y * side > 0 else -n


M = Mantle()


def mantle_mesh(part, xs, ts, color, caps=True):
    """Closed piece of the mantle over the span stations xs and the chord shares ts; color(x, t, side) per face, side 0 = rims."""
    n = len(ts)
    verts, faces, colors, rings = [], [], [], []
    for x in xs:
        zs = [M.z(x, t) for t in ts]
        ring = [len(verts) + k for k in range(2 * n)]
        verts += [tuple(M.at(x, z, 1)) for z in zs] + [tuple(M.at(x, z, -1)) for z in reversed(zs)]
        rings.append(ring)
    for i in range(len(xs) - 1):
        xm = (xs[i] + xs[i + 1]) / 2
        for k in range(2 * n):
            j = (k + 1) % (2 * n)
            faces.append((rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]))
            side = 0 if k in (n - 1, 2 * n - 1) else 1 if k < n else -1
            q = k if k < n else 2 * n - 2 - k
            colors.append(color(xm, (ts[q] + ts[min(n - 1, q + 1)]) / 2 if side else (1.0 if k == n - 1 else 0.0), side))
    for ring, x in ((rings[0], xs[0]), (rings[-1], xs[-1])) if caps else ():
        for k in range(n - 1):
            faces.append((ring[k], ring[k + 1], ring[2 * n - 2 - k], ring[2 * n - 1 - k]))
            colors.append(color(x, (ts[k] + ts[k + 1]) / 2, 2))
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


def scute(part, corners, color, side=1, lift=0.024, sink=0.012, bows=None, res=0.062, soft=0.45, rim="pearl_shade", lv=1, mirror=True,
          ribs=(0, 0.0), valley=None):
    """Puffed shell lying on the mantle. corners = (x, z) of inner front, outer front, outer rear, inner rear; bows = how far
    the front, outer, rear and inner edge bulge, as (dx, dz). The edge dives steeply into the mantle: no rim, no gap below.
    ribs = (count, height): growth ribs along the plate like on a scallop (nearest level only), `valley` colours the grooves between them."""
    lod = part.tool.lod
    if lod > lv:
        return
    c = [Vector((p[0], p[1])) for p in corners]
    w = [Vector(b) for b in (bows or ((0, 0),) * 4)]
    lu = max((c[1] - c[0]).length, (c[2] - c[3]).length)
    lw = max((c[3] - c[0]).length, (c[2] - c[1]).length)
    if lod:
        res, sink, lift = res * 2.1, sink + 0.012, max(lift, 0.022)

    def stations(length):
        n = max(2, int(math.ceil(length / res)))
        e = min(0.30, 0.030 / length)                       # width of the steep edge
        inner = [-1 + e + (2 - 2 * e) * i / n for i in range(n + 1)]
        return [-1.0] + inner + [1.0]
    us, vs = stations(lu), stations(lw)
    if ribs[0] and not lod and len(vs) < ribs[0] * 6 + 3:
        n, e = ribs[0] * 6, 0.030 / lw
        vs = [-1.0] + [-1 + e + (2 - 2 * e) * i / n for i in range(n + 1)] + [1.0]
    for s in (1, -1) if mirror else (1,):
        verts, faces, colors = [], [], []
        for j, b in enumerate(vs):
            for i, a in enumerate(us):
                u = (a * math.sqrt(1 - soft * b * b / 2) + 1) / 2
                v = (b * math.sqrt(1 - soft * a * a / 2) + 1) / 2
                q = (c[0] * (1 - u) + c[1] * u) * (1 - v) + (c[3] * (1 - u) + c[2] * u) * v
                q = q + 4 * u * (1 - u) * (w[0] * (1 - v) + w[2] * v) + 4 * v * (1 - v) * (w[1] * u + w[3] * (1 - u))
                e = max(abs(a), abs(b))
                if e > 0.9999:                               # the wing is thin at its edges: never dive through it
                    x, z = q.x * s, q.y
                    deep = min(sink, 0.42 * (M.y(x, z, 1) - M.y(x, z, -1)))
                off = -deep if e > 0.9999 else lift * (0.55 + 0.45 * (1 - a * a) * (1 - b * b))
                if ribs[0] and not lod and e < 0.9999:
                    off += ribs[1] * (1 - a ** 4) * (0.5 - 0.5 * math.cos(math.pi * ribs[0] * (b + 1)))
                verts.append(tuple(M.at(q.x * s, q.y, side, off)))
        m = len(us)
        for j in range(len(vs) - 1):
            for i in range(m - 1):
                faces.append((j * m + i, j * m + i + 1, (j + 1) * m + i + 1, (j + 1) * m + i))
                low = valley and ribs[0] and not lod and math.cos(math.pi * ribs[0] * ((vs[j] + vs[j + 1]) / 2 + 1)) > 0.80
                colors.append(rim if i in (0, m - 2) or j in (0, len(vs) - 2) else valley if low else color)
        mid = (len(vs) // 2) * (m - 1) + (m - 1) // 2
        a = verts[(len(vs) // 2) * m + (m - 1) // 2]
        open_faces(part, verts, faces, colors, mid, M.normal(a[0], a[2], side))


def vein(part, path, radius=0.007, side=1, off=0.003, color="glow_cyan", lv=1, mirror=True):
    """Glowing vein on the mantle along (x, z) stations."""
    if part.tool.lod > lv:
        return
    pts = smooth(path, 4 if part.tool.lod == 0 else 2)
    for s in (1, -1) if mirror else (1,):
        line = [tuple(M.at(x * s, z, side, off)) for x, z in pts]
        part.add(K.geo_sweep(line, circle(radius, 5 if part.tool.lod == 0 else 3)), None, color, keep=True)


# ------------------------------------------------------------------ alien shapes
def leaf(part, rows, color, back=None, edge=None, thick=0.014, cup=0.0, nu=6, nv=8, lv=2, mirror=0):
    """Curved shell blade, thickest along its middle, sharp at the rims. rows = (point, half width, normal), smooth in between;
    width 0 closes it to a tip. cup > 0 lifts the rims along the normal. mirror = -1 draws it on the other side (x -> -x)."""
    lod = part.tool.lod
    if lod > lv:
        return
    s = mirror or 1
    flat = [(p[0] * s, p[1], p[2], w, n[0] * s, n[1], n[2]) for p, w, n in rows]
    spans = len(flat) - 1
    path = smooth(flat, max(1, int(round(nv * (1, 0.55, 0.34)[lod] / spans))))
    nu = max(2, int(round(nu * (1, 0.6, 0.34)[lod] / 2)) * 2)
    us = [-1 + 2 * i / nu for i in range(nu + 1)]
    if edge and lod < 2 and nu >= 4:
        us[1], us[-2] = -0.84, 0.84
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
            lit = edge and lod < 2 and i in (0, m - 2)
            q = (j * m + i, j * m + i + 1, (j + 1) * m + i + 1, (j + 1) * m + i)
            faces += [q, tuple(o + k for k in reversed(q))]
            colors += [edge if lit else color, back or color]
    for j in (0, len(path) - 1):
        for i in range(m - 1):
            faces.append((j * m + i, j * m + i + 1, o + j * m + i + 1, o + j * m + i))
            colors.append(back or color)
    add_faces(part, front + rear, faces, colors)


def shard(part, base, axis, r, h, color="crystal_cyan", tip="glow_cyan", sides=6, lv=1, foot=0.35):
    """Crystal: double pyramid with a short waist; `foot` = share of the length below `base`."""
    if part.tool.lod > lv:
        return
    sides = sides if part.tool.lod == 0 else 4
    m = axis_frame(base, axis)
    low, high = -h * foot, h * (1 - foot)
    rows = [(r, low + h * 0.34), (r * 0.80, low + h * 0.66)]
    verts = [(0, 0, low)]
    for rr, z in rows:
        verts += [(rr * math.cos(2 * math.pi * (k + 0.5) / sides), rr * math.sin(2 * math.pi * (k + 0.5) / sides), z) for k in range(sides)]
    verts.append((0, 0, high))
    faces, colors = [], []
    for k in range(sides):
        j = (k + 1) % sides
        faces += [(0, 1 + j, 1 + k), (1 + k, 1 + j, 1 + sides + j, 1 + sides + k), (1 + sides + k, 1 + sides + j, 1 + 2 * sides)]
        colors += [color, color, tip]
    add_faces(part, [tuple(m @ Vector(v)) for v in verts], faces, colors)


def blob(part, centre, axis, profile, color, n=24, scale=(1, 1), lv=2):
    """Turned body (radius, height) along `axis`, squashed across by `scale`."""
    if part.tool.lod > lv:
        return
    part.add(turned(profile, part._n(n)), axis_frame(centre, axis) @ Matrix.Diagonal((scale[0], scale[1], 1, 1)), color, keep=True)


def torus(part, centre, axis, radius, wire, color, n=48, m=8, lv=2, squash=1.0):
    """Closed round ring; squash = height : width of its section. m = 4: crystal hoop standing on its edge, on every level."""
    if part.tool.lod > lv:
        return
    turn = 0.0 if m == 4 else 0.5
    m = 4 if m == 4 else (m, max(4, m // 2), 3)[part.tool.lod]
    shell(part, centre, axis, [(radius + wire * math.cos(2 * math.pi * (k + turn) / m), wire * squash * math.sin(2 * math.pi * (k + turn) / m), color) for k in range(m)], n, lv)


def oval(p, d=0.0):
    """Point and outward normal at angle p (degrees) on the lip line, `d` outside of it."""
    p = math.radians(p)
    e = Vector((MA * math.cos(p), MB * math.sin(p), 0))
    n = Vector((MB * math.cos(p), MA * math.sin(p), 0)).normalized()
    return e + n * d, n


def oval_shell(part, rows, n=48):
    """Closed ring round the mouth: rows (offset outside the lip line, z from the lip plane, colour of the stretch to the next row)."""
    n = part._n(n) if part.tool.lod else n
    verts = [tuple(MOUTH + oval(360 * k / n, d)[0] + Vector((0, 0, z))) for d, z, _ in rows for k in range(n)]
    faces, colors = [], []
    for i in range(len(rows)):
        j = (i + 1) % len(rows)
        for k in range(n):
            l = (k + 1) % n
            faces.append((i * n + k, i * n + l, j * n + l, j * n + k))
            colors.append(rows[i][2])
    add_faces(part, verts, faces, colors)


# ------------------------------------------------------------------ body
GAP = (1.545, 1.588)                                     # inner wing ends, tip begins: the tip floats

SOCKETS = {                                              # storage bubbles: stage -> (x, z, radius); x > 0 is mirrored
    1: [(0.800, -0.400, 0.150), (0.775, -0.715, 0.115)],
    2: [(0.0, -0.955, 0.185), (0.0, -1.265, 0.105)],
    4: [(1.265, -0.130, 0.180), (1.165, 0.270, 0.125), (1.150, -0.480, 0.120)],
}


def bands(x, t, side):
    """Far level: the seams are colours of the mantle itself."""
    if side == 2 or side == 0:
        return "glow_cyan" if side == 2 else "pearl_shade"
    if side < 0:
        return "pearl_shade" if abs(x) > 0.3 else "shell_violet"
    if abs(x) > 0.64:
        return "glow_cyan" if 0.57 < t < 0.61 else "shell_violet" if t > 0.61 or t < 0.05 else "pearl"
    return "pearl" if abs(x) > 0.24 or t > 0.61 or t < 0.16 else "shell_deep"


def body(r, b):
    g = GAP[0]
    if r.lod == 2:
        xs = [0.0, 0.24, 0.45, 0.64, 0.95, 1.27, g]
        ts = [0.0, 0.05, 0.16, 0.36, 0.575, 0.600, 0.80, 1.0]
    else:
        half = [0.10, 0.20, 0.30, 0.40, 0.50, 0.60, 0.70, 0.82, 0.96, 1.10, 1.24, 1.36, 1.46, g] if r.lod == 0 else [0.16, 0.32, 0.48, 0.64, 0.86, 1.10, 1.34, g]
        xs = [0.0] + half
        n = (22, 13)[r.lod]
        ts = [0.5 - 0.5 * math.cos(math.pi * i / n) for i in range(n + 1)]
    xs = [-x for x in reversed(xs[1:])] + xs
    dark = lambda x, t, side: "glow_cyan" if side == 2 and 0.10 < t < 0.90 else "pearl_shade" if t < 0.035 and side < 2 else "shell_deep"
    mantle_mesh(b, xs, ts, bands if r.lod == 2 else dark)


def scutes(r, b):
    """Large pearl shells on the back, violet towards the rear, pale belly. The seams between them stay open."""
    if r.lod == 2:
        return
    S = lambda *a, **k: scute(b, *a, **k)
    # spine: the plate of the steering stem, the two rear plates below the big bubbles
    S([(-0.225, 0.530), (0.225, 0.530), (0.245, 0.095), (-0.245, 0.095)], "pearl", bows=((0, -0.035), (0.02, 0), (0, -0.02), (-0.02, 0)), mirror=False)
    S([(-0.235, -0.735), (0.235, -0.735), (0.205, -1.095), (-0.205, -1.095)], "pearl", bows=((0, -0.02), (0.015, 0), (0, -0.045), (-0.015, 0)), mirror=False)
    S([(-0.195, -1.120), (0.195, -1.120), (0.070, -1.490), (-0.070, -1.490)], "pearl_ice", bows=((0, -0.045), (0.02, 0), (0, -0.01), (-0.02, 0)), mirror=False)
    # shoulders: one big brow with the eye, one long flank shell, the hip
    S([(0.200, 0.965), (0.612, 0.960), (0.672, 0.190), (0.285, 0.105)], "pearl", bows=((0, 0), (0.035, 0), (0, -0.015), (0.045, 0)), lift=0.034, ribs=(4, 0.008), valley="pearl_ice")
    S([(0.282, 0.080), (0.485, 0.125), (0.630, -0.800), (0.258, -0.720)], "pearl", bows=((0, 0.0), (-0.055, 0), (0, -0.035), (0, 0)), lift=0.030, ribs=(5, 0.008), valley="pearl_ice")
    S([(0.262, -0.755), (0.630, -0.845), (0.500, -1.225), (0.215, -1.300)], "shell_violet", bows=((0, -0.035), (0.03, 0), (0, -0.01), (0, 0)), lift=0.026, rim="shell_violet", ribs=(2, 0.006))
    # wings: two scallop shells per side, ribbed along the span
    S([(0.690, 0.945), (1.535, 0.520), (1.535, -0.165), (0.700, -0.165)], "pearl", bows=((0.02, 0.050), (0, 0), (0, 0.010), (0, 0)), lift=0.030, ribs=(5, 0.012), valley="pearl_ice", soft=0.30)
    S([(0.690, -0.210), (1.535, -0.210), (1.535, -0.612), (0.655, -1.100)], "shell_violet", bows=((0, 0.01), (0, 0), (0.0, -0.022), (0, 0)), lift=0.028, rim="shell_violet",
      ribs=(3, 0.010), soft=0.30)
    # belly
    S([(0.300, 0.900), (1.480, 0.440), (1.480, 0.080), (0.330, 0.160)], "pearl_shade", side=-1, bows=((0.05, 0.080), (0, 0), (0, 0), (0, 0)), lift=0.016, res=0.085, soft=0.35)
    S([(0.330, 0.110), (1.480, 0.030), (1.480, -0.560), (0.330, -1.120)], "pearl_shade", side=-1, bows=((0, 0), (0, 0), (0.0, -0.020), (0, 0)), lift=0.016, res=0.085, soft=0.35)
    # veins in the seams
    vein(b, [(0.690, -0.188), (0.90, -0.180), (1.20, -0.180), (1.530, -0.187)], 0.0085)
    vein(b, [(0.640, 0.930), (0.686, 0.700), (0.688, 0.420), (0.688, 0.100), (0.665, -0.250), (0.632, -0.800), (0.560, -1.080)], 0.0075)
    vein(b, [(0.258, 0.480), (0.264, 0.100), (0.258, -0.300), (0.246, -0.720), (0.212, -1.110), (0.092, -1.470)], 0.0065)
    for i in range(4):                                     # gills
        z = 0.050 - i * 0.170
        vein(b, [(0.120, z), (0.190, z - 0.020), (0.255, z - 0.070)], 0.0080, side=-1, lv=0)


def mouth(r, b):
    """Bell of pearl with a wide throat. Its floor lies BEHIND the vortex (the mantle ends 6 cm further back)."""
    outer = [(0.016, -0.425, "pearl"), (0.036, -0.405, "pearl"), (0.052, -0.345, "pearl"), (0.046, -0.330, "pearl_ice"), (0.064, -0.300, "pearl"), (0.070, -0.245, "pearl"),
             (0.063, -0.230, "pearl_ice"), (0.080, -0.195, "pearl"), (0.086, -0.140, "pearl"), (0.078, -0.126, "pearl_ice"), (0.096, -0.090, "pearl"), (0.112, -0.030, "pearl"),
             (0.112, 0.004, "pearl_ice"), (0.092, 0.032, "pearl_ice"), (0.050, 0.042, "pearl_ice"), (0.014, 0.036, "glow_cyan"), (-0.012, 0.016, "shell_violet")]
    inner = [(-0.022, -0.080, "shell_deep"), (-0.008, -0.170, "shell_deep"), (-0.004, -0.250, "shell_night"), (-0.030, -0.322, "shell_night"), (0.000, -0.350, "shell_night")]
    if r.lod == 1:
        outer, inner = [outer[i] for i in (0, 1, 4, 7, 10, 12, 14, 15, 16)], inner[1:4]
    if r.lod == 2:
        outer, inner = [outer[i] for i in (1, 7, 12, 14, 15, 16)], [(-0.012, -0.200, "shell_night"), (-0.030, -0.322, "shell_night")]
    oval_shell(b, outer + inner, 52 if r.lod < 2 else 64)
    k = (MA - 0.020) / 0.300, (MB - 0.020) / 0.300
    blob(b, MOUTH + Vector((0, 0, -0.350)), Z, [(0, 0.0), (0.300, 0.0), (0.300, 0.030), (0.160, 0.022), (0, 0.022)], "shell_night", 32, k)
    # light behind the nose of the vortex
    blob(b, MOUTH + Vector((0, 0, -0.330)), Z, [(0.095, 0.0), (0.085, 0.012), (0.040, 0.020), (0, 0.022)], "glow_cyan", 24)
    for k in range(8 if r.lod == 0 else 0):                # whirl lines that wind through the throat
        line = []
        for i in range(9):
            u = i / 8
            q, n = oval(45 * k + 75 * u, -0.033 + 0.020 * u)
            line.append(tuple(MOUTH + q * (1.0 - 0.02 * u) + Vector((0, 0, -0.030 - 0.270 * u))))
        b.add(K.geo_sweep(line, circle(0.0075, 5)), None, "glow_cyan", keep=True)
    for s in (-1, 1):
        # cheek: cup that holds the first joint of the gatherer arm
        p0 = mir(ARM[0], s)
        axis = Vector((s * 0.16, -0.62, 0.70)).normalized()
        blob(b, p0 - axis * 0.150, axis, [(0, 0.0), (0.052, 0.010), (0.082, 0.050), (0.088, 0.095), (0.078, 0.135), (0.068, 0.142), (0.058, 0.128), (0, 0.112)],
             "pearl_ice", 20, lv=2)
        # eye: a lens in the shoulder
        n = M.normal(s * 0.430, 0.800)
        e = M.at(s * 0.430, 0.800)
        shell(b, e, n, [(0.052, -0.020, "pearl_shade"), (0.080, 0.000, "pearl_shade"), (0.072, 0.050, "pearl_shade"), (0.052, 0.056, "shell_deep"), (0.044, 0.020, "shell_deep")], 24, lv=1)
        blob(b, e, n, [(0.049, 0.010), (0.046, 0.032), (0.036, 0.048), (0.018, 0.057), (0, 0.059)], "glow_cyan", 16, lv=1)


def petal(r, g, k):
    """Leaf of the mouth, hinged on the lip. Rest = half open, so the vortex shows between the leaves."""
    q, n = oval(90 - 60 * k, 0.062)
    base = MOUTH + q + Vector((0, 0, 0.012))
    d = lambda deg: Vector((0, 0, 1)) * math.cos(math.radians(deg)) - n * math.sin(math.radians(deg))
    face = lambda deg: n * math.cos(math.radians(deg)) + Vector((0, 0, 1)) * math.sin(math.radians(deg))
    a = base + d(-8) * 0.090
    b = a + d(14) * 0.090
    c = b + d(44) * 0.090
    leaf(g, [(base - d(-8) * 0.022, 0.052, face(-8)), (a, 0.098, face(2)), (b, 0.066, face(28)), (c, 0.0, face(50))], "pearl", "pearl_shade", "glow_cyan",
         thick=0.026, cup=-0.30, nu=6, nv=9)


def petal_axis(k):
    n = oval(90 - 60 * k)[1]
    return tuple(Vector((0, 0, 1)).cross(n).normalized())


def vortex(r, g):
    """Whirl of light: a crystal nose, six arms that wind out and back, a rim of light."""
    c = VORTEX
    shard(g, c + Vector((0, 0, 0.040)), Z, 0.040, 0.190, "crystal_cyan", "glow_cyan", 6, lv=2)
    steps, arms = ((9, 6), (5, 4), (3, 4))[r.lod]
    for k in range(arms):
        pts = []
        for i in range(steps):
            u = i / (steps - 1)
            a = math.radians(360 * k / arms + 165 * u)
            rad = 0.030 + 0.160 * u ** 0.85
            pts.append((c.x + rad * math.cos(a), c.y + rad * math.sin(a), c.z + 0.070 * (1 - u) ** 1.5 - 0.020 * u, 0.014 + 0.024 * math.sin(math.pi * min(1, u * 0.9 + 0.08)), 0.012 + 0.010 * (1 - u)))
        limb(g, pts, "glow_cyan" if k % 2 == 0 else "pearl_ice", 1, 1, 0.45, up=Z)
    torus(g, c + Vector((0, 0, -0.022)), Z, 0.190, 0.0075, "glow_cyan", 40, 6)


def core_well(r, b):
    """Well of the crystal core with three sepals; the core floats in it."""
    n = Vector((0, 1, 0))
    c = Vector((0, M.y(0, CORE.z, 1), CORE.z))
    shell(b, c, n, [(0.120, -0.040, "pearl_shade"), (0.182, -0.040, "pearl"), (0.176, 0.012, "pearl"), (0.156, 0.032, "pearl_ice"), (0.134, 0.030, "shell_night"), (0.116, 0.004, "shell_night")], 32)
    blob(b, c, n, [(0, -0.030), (0.127, -0.030), (0.127, 0.022), (0, 0.018)], "shell_deep", 24)
    shell(b, c, n, [(0.070, 0.010, "glow_cyan"), (0.100, 0.010, "glow_cyan"), (0.092, 0.036, "glow_cyan"), (0.078, 0.036, "glow_cyan")], 28, lv=1)
    for k in range(3):
        a = math.radians(90 + 120 * k)
        d = Vector((math.cos(a), 0, math.sin(a)))
        u = Vector((0, 1, 0))
        leaf(b, [(c + d * 0.158 + u * 0.004, 0.040, d), (c + d * 0.186 + u * 0.085, 0.046, d + u * 0.05), (c + d * 0.160 + u * 0.165, 0.032, d + u * 0.6), (c + d * 0.098 + u * 0.222, 0.0, d * 0.5 + u)],
             "pearl", "pearl_shade", None, thick=0.018, cup=-0.25, nu=4, nv=9, lv=1)


def kern(r, g):
    shard(g, CORE, Y, 0.052, 0.185, "crystal_cyan", "glow_cyan", 6, lv=2, foot=0.38)
    for k in range(5 if r.lod == 0 else 3):
        a = math.radians(72 * k if r.lod == 0 else 120 * k)
        d = Vector((math.cos(a), 0, math.sin(a)))
        shard(g, CORE + d * 0.036 + Vector((0, -0.012, 0)), d * 0.75 + Vector((0, 1, 0)), 0.019, 0.088 + 0.012 * (k % 2), "glow_cyan", "glow_cyan", 5, lv=1)


SEAT = Hull([                                            # z, top, waist, bottom, half width, exponents
    (0.060, 1.010, 0.990, 0.900, 0.060, 2.1, 2.3), (0.000, 1.062, 1.010, 0.900, 0.120, 2.2, 2.4), (-0.120, 1.094, 1.018, 0.900, 0.168, 2.5, 2.8),
    (-0.260, 1.100, 1.016, 0.900, 0.194, 2.7, 3.0), (-0.420, 1.112, 1.018, 0.900, 0.200, 2.7, 3.0), (-0.560, 1.146, 1.030, 0.890, 0.178, 2.4, 2.8),
    (-0.650, 1.150, 1.040, 0.880, 0.120, 2.2, 2.4)])


def saddle(r, b):
    """Soft violet saddle in a cradle of three pearl leaves, foot shells on the shoulders."""
    SEAT.core(b, -0.648, 0.058, -0.004, "shell_deep", 12, 18)
    if r.lod < 2:
        for z0, z1 in ((-0.625, -0.345), (-0.328, 0.025)):
            SEAT.skin(b, z0, z1, 24, 156, "cushion", 0.014 if r.lod == 0 else 0.024, 0.008 if r.lod == 0 else 0.03, 0.05, 0.008, mirror=False, res=0.06, lv=1)
    leaf(b, [((0, 0.930, -0.640), 0.150, (0, 0.2, 1)), ((0, 1.060, -0.690), 0.205, (0, 0.2, 1)), ((0, 1.140, -0.712), 0.150, (0, 0.2, 1)), ((0, 1.186, -0.730), 0.0, (0, 0.4, 1))],
         "pearl", "pearl", None, thick=0.030, cup=0.28, nu=8, nv=9)
    for s in (1, -1):
        leaf(b, [((0.185, 0.880, 0.110), 0.0, (1, 0.35, 0)), ((0.212, 0.950, -0.060), 0.055, (1, 0.35, 0)), ((0.232, 0.968, -0.300), 0.080, (1, 0.30, 0)),
                 ((0.215, 0.990, -0.520), 0.072, (1, 0.25, -0.2)), ((0.150, 1.010, -0.690), 0.0, (1, 0.2, -0.6))],
             "pearl_ice", None, None, thick=0.026, cup=-0.10, nu=6, nv=12, lv=1, mirror=s)
        # foot shell: dark pad with a toe leaf in front
        if r.lod < 2:
            scute(b, [(0.500, 0.140), (0.650, 0.140), (0.640, -0.190), (0.500, -0.190)], "shell_night", lift=0.030, rim="shell_violet", mirror=False) if s > 0 else \
                scute(b, [(-0.650, 0.140), (-0.500, 0.140), (-0.500, -0.190), (-0.640, -0.190)], "shell_night", lift=0.030, rim="shell_violet", mirror=False)
        y = M.y(0.575, 0.165, 1)
        leaf(b, [((0.575, y - 0.012, 0.178), 0.066, (0, 0.3, 1)), ((0.575, y + 0.062, 0.172), 0.084, (0, 0.5, 1)), ((0.575, y + 0.108, 0.122), 0.062, (0, 1, 0.6)), ((0.575, y + 0.116, 0.062), 0.0, (0, 1, 0.1))],
             "pearl", "shell_violet", None, thick=0.020, cup=-0.25, nu=6, nv=9, lv=1, mirror=s)


def sockets(r, b):
    """Empty calyxes for the storage bubbles of the stages, and the light fields above the hover lenses."""
    if r.lod == 2:
        return
    for stage, places in SOCKETS.items():
        for x, z, rad in places[:1]:
            for s in (1, -1) if x else (1,):
                c, n = M.at(x * s, z), M.normal(x * s, z)
                q = rad * 0.72
                shell(b, c, n, [(q * 0.80, -0.030, "pearl_ice"), (q * 1.20, -0.030, "pearl_ice"), (q * 1.16, 0.046, "pearl_ice"), (q * 0.98, 0.066, "pearl_shade"), (q * 0.80, 0.054, "pearl_shade")], 26, lv=1)
                blob(b, c, n, [(0, 0.0), (q * 0.90, 0.0), (q * 0.90, 0.056), (0, 0.048)], "shell_violet", 22, lv=1)
                blob(b, c, n, [(q * 0.30, 0.046), (q * 0.20, 0.060), (0, 0.064)], "glow_cyan", 12, lv=0)
    for c in PODS:
        p, n = M.at(c.x, c.z, -1), M.normal(c.x, c.z, -1)
        shell(b, p, n, [(0.080, -0.030, "pearl"), (0.150, -0.030, "pearl"), (0.140, 0.036, "pearl"), (0.118, 0.046, "shell_deep"), (0.100, 0.030, "shell_deep")], 28, lv=0)
        if r.lod == 1:
            shell(b, p, n, [(0.090, -0.030, "pearl"), (0.148, -0.030, "pearl"), (0.124, 0.044, "pearl")], 20, lv=1)
        blob(b, p, n, [(0.112, -0.008), (0.106, 0.036), (0.060, 0.045), (0, 0.050)], "glow_cyan", 20, lv=1)


# ------------------------------------------------------------------ floating parts
def tip(r, g, s):
    """Wing tip: one pearl shell, floats 4 cm off the wing, curls up to a crystal."""
    xs = [GAP[1], 1.63, 1.70, 1.80, 1.90, 2.00, 2.09, 2.16, 2.205]
    xs = xs if r.lod == 0 else [xs[i] for i in ((0, 1, 3, 5, 6, 8) if r.lod == 1 else (0, 3, 5, 8))]
    n = (14, 8, 5)[r.lod]
    ts = [0.5 - 0.5 * math.cos(math.pi * i / n) for i in range(n + 1)]

    def tone(x, t, side):
        if side == 2:
            return "glow_cyan" if abs(x) < 1.7 and 0.08 < t < 0.92 else "pearl_ice"
        if side == 0:
            return "pearl_ice" if t < 0.5 else "shell_violet"
        return ("pearl_ice" if t < 0.18 else "shell_violet" if t > 0.72 else "pearl") if side > 0 else "pearl_shade"
    mantle_mesh(g, [s * x for x in xs], ts, tone)
    if r.lod < 2:
        for path, rad in (([(1.600, 0.190), (1.76, 0.120), (1.93, -0.030), (2.08, -0.260), (2.17, -0.440)], 0.0080), ([(1.600, -0.186), (1.76, -0.215), (1.92, -0.300), (2.06, -0.420)], 0.0065)):
            line = [tuple(M.at(x * s, z, 1, 0.002)) for x, z in smooth(path, 4 if r.lod == 0 else 2)]
            g.add(K.geo_sweep(line, circle(rad, 5 if r.lod == 0 else 3)), None, "glow_cyan", keep=True)
    shard(g, (s * 2.195, M.mid(2.195)[0] + 0.004, -0.490), (s * 0.10, 0.45, -0.85), 0.024, 0.170, "crystal_cyan", "glow_cyan", 6, lv=1, foot=0.42)


def lobe(r, g, s):
    """Cephalic lobe: a broad pearl leaf that rolls round the mouth."""
    p = lambda x, y, z: (LOBE.x + x, LOBE.y + y, LOBE.z + z)
    leaf(g, [(p(0.002, 0.0, -0.020), 0.046, (1, 0, 0)), (p(0.052, 0.004, 0.080), 0.092, (1, 0.05, -0.3)), (p(0.092, 0.012, 0.200), 0.108, (1, 0, -0.1)),
             (p(0.084, 0.000, 0.320), 0.078, (1, -0.15, 0.35)), (p(0.022, -0.030, 0.425), 0.0, (0.75, -0.25, 0.9))],
         "pearl", "pearl_shade", "pearl_ice", thick=0.030, cup=-0.30, nu=8, nv=12, mirror=s)
    if r.lod < 2:
        line = [(0.024, 0.002, 0.000), (0.069, 0.004, 0.080), (0.110, 0.011, 0.195), (0.106, 0.004, 0.290)]
        g.add(K.geo_sweep([tuple(mir(Vector(p(*q)), s)) for q in smooth(line, 3 if r.lod == 0 else 1)], circle(0.0085, 4)), None, "glow_cyan", keep=True)
    ball(g, mir(LOBE, s), 0.050, "pearl_shade", 18, lv=1)


def bead(r, g, a, b, ra, last=False):
    """Link of a gatherer arm: a joint of light and a drop of pearl that ends short of the next joint."""
    a, b = Vector(a), Vector(b)
    d = b - a
    L = d.length
    ball(g, a, ra * 0.72, "glow_cyan", 14, lv=1)
    if not last:
        blob(g, a, d, [(ra * 0.50, L * 0.10), (ra * 0.92, L * 0.20), (ra * 1.06, L * 0.36), (ra * 0.94, L * 0.54), (ra * 0.62, L * 0.67), (0, L * 0.70)] if r.lod < 2 else
             [(0, -L * 0.1), (ra * 1.04, L * 0.34), (0, L * 0.86)], "pearl", 16)
        return
    blob(g, a, d, [(ra * 0.50, L * 0.06), (ra * 0.98, L * 0.18), (ra * 0.86, L * 0.36), (0, L * 0.50)] if r.lod < 2 else [(0, -L * 0.1), (ra, L * 0.3), (0, L * 1.0)], "pearl", 16)
    u = d.normalized()
    e = u.orthogonal().normalized()
    f = u.cross(e)
    for k in range(3):
        w = e * math.cos(2 * math.pi * k / 3) + f * math.sin(2 * math.pi * k / 3)
        leaf(g, [(a + u * L * 0.22 + w * ra * 0.55, 0.014, w), (a + u * L * 0.55 + w * ra * 1.35, 0.018, w), (a + u * L * 0.88 + w * ra * 1.05, 0.011, w), (a + u * L * 1.08 + w * ra * 0.35, 0.0, w)],
             "pearl_ice", None, None, thick=0.011, nu=4, nv=6, lv=1)
    shard(g, a + u * L * 0.55, u, 0.012, 0.060, "glow_cyan", "glow_cyan", 5, lv=0)


def leg(r, g, h, fold):
    """Landing thorn: folded flat under the wing root, foot at LEG_LEN from the joint."""
    d = Vector((0, 0, fold))
    side = Vector((1, 0, 0))
    ball(g, h, 0.036, "glow_cyan", 14, lv=1)
    rows = [(h + d * 0.014 + Vector((0, 0.000, 0)), 0.028, side), (h + d * 0.110 + Vector((0, -0.014, 0)), 0.042, side), (h + d * 0.280 + Vector((0, -0.012, 0)), 0.030, side),
            (h + d * 0.430, 0.014, side), (h + d * 0.470, 0.008, side)]
    leaf(g, rows, "pearl", None, None, thick=0.052, nu=6, nv=8)
    blob(g, h + d * (LEG_LEN - 0.080), d, [(0, 0.0), (0.026, 0.022), (0.022, 0.056), (0.013, 0.080), (0, 0.080)], "crystal_cyan", 8, lv=1)


def leg_sockets(r, b):
    for _, h, fold in LEGS:
        p, n = M.at(h.x, h.z, -1), M.normal(h.x, h.z, -1)
        blob(b, p - n * 0.030, n, [(0, 0.0), (0.066, 0.010), (0.060, 0.044), (0.040, 0.062), (0.026, 0.058), (0, 0.040)], "shell_night", 20, lv=1)


def hover_lens(r, g, c):
    """Hover lens: ring of pearl, four sepals that hold a bead of light at the joint. Nothing ties it to the wing."""
    if r.lod == 0:
        rows = [(0.196, -0.052, "shell_night"), (0.216, -0.080, "pearl_shade"), (0.256, -0.066, "pearl"), (0.281, -0.018, "pearl"), (0.276, 0.030, "pearl"), (0.244, 0.062, "pearl_ice"),
                (0.212, 0.056, "glow_cyan"), (0.200, 0.034, "shell_night")]
    else:
        rows = [(0.206, -0.078, "pearl_shade"), (0.262, -0.058, "pearl"), (0.283, 0.010, "pearl"), (0.244, 0.062, "glow_cyan"), (0.204, 0.050, "shell_night")]
    shell(g, c, Y, rows, 44 if r.lod < 2 else 34)
    shell(g, c, Y, [(0.216, -0.072, "glow_cyan"), (0.224, -0.093, "glow_cyan"), (0.240, -0.093, "glow_cyan"), (0.250, -0.064, "glow_cyan"), (0.232, -0.030, "glow_cyan")], 40, lv=0)
    if r.lod == 1:
        shell(g, c, Y, [(0.214, -0.060, "glow_cyan"), (0.232, -0.095, "glow_cyan"), (0.250, -0.050, "glow_cyan")], 36, lv=1)
    top = c + Vector((0, BALL_UP, 0))
    for k in range(4):
        a = math.radians(45 + 90 * k)
        d = Vector((math.sin(a), 0, math.cos(a)))
        u = Vector((0, 1, 0))
        leaf(g, [(c + d * 0.246 + u * 0.020, 0.058, d), (c + d * 0.240 + u * 0.088, 0.052, d + u * 0.35), (c + d * 0.158 + u * 0.150, 0.030, d * 0.5 + u), (c + d * 0.028 + u * 0.168, 0.0, u)],
             "pearl", "pearl_shade", None, thick=0.018, cup=-0.18, nu=4, nv=9, lv=1)
    ball(g, top, 0.036, "glow_cyan", 14, lv=1)


def cushion(r, g, c, turn):
    """The spinning lens: hub of light, seven swept crystal vanes, a thin rim."""
    if r.lod == 2:
        blob(g, c, Y, [(0, -0.030), (0.176, -0.008), (0.060, 0.012), (0, 0.040)], "glow_cyan", 24)
        return
    n = (7, 5)[r.lod]
    for k in range(n):
        rows = []
        for u, w in ((0.0, 0.016), (0.35, 0.030), (0.70, 0.030), (1.0, 0.012)):
            a = 2 * math.pi * k / n + math.radians(70 * u) * turn
            rad = 0.034 + 0.140 * u
            tilt = Vector((math.cos(a) * turn, 0, -math.sin(a) * turn)) * 0.45
            rows.append((c + Vector((math.sin(a) * rad, 0.004 - 0.010 * u, math.cos(a) * rad)), w, Vector((0, 1, 0)) + tilt))
        leaf(g, rows, "pearl_ice" if k % 2 else "crystal_cyan", None, None, thick=0.010, nu=2, nv=6)
    blob(g, c, Y, [(0, -0.036), (0.034, -0.026), (0.052, 0.0), (0.036, 0.026), (0, 0.040)], "glow_cyan", 18)
    torus(g, c + Vector((0, -0.006, 0)), Y, 0.176, 0.0070, "glow_cyan", 40, 6, lv=0)


def belly_lens(r, b):
    c = Vector((0, M.y(0, RING.z, -1), RING.z))
    shell(b, c, (0, -1, 0), [(0.130, -0.030, "pearl"), (0.226, -0.030, "pearl"), (0.212, 0.026, "pearl"), (0.184, 0.044, "pearl_ice"), (0.150, 0.030, "shell_night")], 36)
    blob(b, c, (0, -1, 0), [(0.166, 0.004), (0.156, 0.036), (0.130, 0.056), (0.070, 0.074), (0, 0.080)], "glow_cyan", 28)


def halo(r, g):
    """Collector ring: hoop of light with nine swept pearl blades, turns round the belly lens without a hub."""
    torus(g, RING, Y, 0.330, 0.0130, "glow_cyan", 56, 4, squash=1.9)
    n = 9 if r.lod < 2 else 6
    for k in range(n):
        a = 2 * math.pi * k / n
        rows = []
        for u, rad, y, w in ((0.0, 0.276, 0.000, 0.0), (0.25, 0.318, -0.004, 0.034), (0.60, 0.372, -0.012, 0.040), (1.0, 0.425, -0.030, 0.0)):
            t = a + math.radians(38) * u
            rows.append((RING + Vector((math.sin(t) * rad, y, math.cos(t) * rad)), w, Vector((math.sin(t) * 0.25, 1, math.cos(t) * 0.25))))
        leaf(g, rows, "pearl", "pearl_shade", None, thick=0.036, nu=4, nv=6)


def yoke(r, g):
    """Steering horns: a stem of pearl, a crescent with soft grips, a lens that faces the rider."""
    limb(g, [(0, 0.930, HEAD.z + 0.020, 0.074, 0.060), (0, 1.000, HEAD.z + 0.006, 0.050, 0.046), (0, 1.072, HEAD.z, 0.062, 0.050)], "pearl_shade", 3, 2, 0.45, up=Z)
    pts = [(-0.262, 1.150, 0.304, 0.026, 0.026), (-0.170, 1.128, 0.352, 0.034, 0.034), (-0.075, 1.096, 0.388, 0.046, 0.042), (0.0, 1.086, 0.398, 0.052, 0.046),
           (0.075, 1.096, 0.388, 0.046, 0.042), (0.170, 1.128, 0.352, 0.034, 0.034), (0.262, 1.150, 0.304, 0.026, 0.026)]
    limb(g, pts, "pearl", 2, 2, 0.45, up=Y)
    for s in (-1, 1):
        q = mir(GRIP, s)
        blob(g, (s * 0.248, q.y, q.z), (s, 0, 0), [(0, 0.000), (0.016, 0.006), (0.0245, 0.030), (0.0270, 0.066), (0.0245, 0.102), (0.016, 0.126), (0, 0.132)], "shell_night", 16)
        # pearl leaf over the back of the hand, light bud at its end
        leaf(g, [((0.195, q.y - 0.008, q.z + 0.036), 0.012, (0.1, 0.5, 1)), ((0.255, q.y + 0.012, q.z + 0.058), 0.026, (0.1, 0.5, 1)), ((0.325, q.y + 0.012, q.z + 0.058), 0.028, (0.1, 0.5, 1)),
                 ((0.396, q.y + 0.010, q.z + 0.016), 0.0, (0.7, 0.4, 0.7))], "pearl", "pearl_shade", None, thick=0.016, cup=-0.35, nu=4, nv=9, lv=1, mirror=s)
        ball(g, (s * 0.384, q.y, q.z), 0.013, "glow_cyan", 10, lv=0)
    n = Vector((0, 0.62, -0.78)).normalized()
    c = Vector((0, 1.122, 0.392))
    shell(g, c, n, [(0.030, -0.018, "pearl_ice"), (0.062, -0.010, "pearl_ice"), (0.064, 0.008, "pearl_ice"), (0.052, 0.016, "shell_night"), (0.046, 0.002, "shell_night")], 24, lv=1)
    blob(g, c, n, [(0, -0.014), (0.050, -0.004), (0.050, 0.006), (0.028, 0.012), (0, 0.014)], "crystal_cyan", 20, lv=1)


def elevon(r, g, s):
    """Four feathers on a rod of light behind the trailing edge."""
    along = ELEVON_AXIS.normalized()
    back = Vector((0.4582, 0, -0.8888)).normalized()
    if r.lod == 2:
        up = Vector((0, 1, 0))
        leaf(g, [(ELEVON - back * 0.004, 0.300, up), (ELEVON + back * 0.110, 0.260, up), (ELEVON + back * 0.200, 0.120, up)], "pearl", "pearl_shade", None, thick=0.022, nu=4, nv=6, mirror=s)
        return
    rod = [tuple(mir(ELEVON + along * d, s)) for d in (-0.310, -0.10, 0.10, 0.300)]
    g.add(K.geo_sweep(rod, circle(0.0115, 4)), None, "glow_cyan", keep=True)
    for k in range(4):
        u = -0.235 + 0.470 * k / 3
        w = 0.074 * (1 - 0.10 * abs(u) / 0.235)
        d = (back + along * (0.28 * u / 0.235 - 0.10)).normalized()
        root = ELEVON + along * u
        L = 0.235 - 0.040 * k / 3
        up = Vector((0, 1, 0)) + along * 0.12
        leaf(g, [(root - d * 0.004, w * 0.55, up), (root + d * L * 0.35 + Vector((0, 0.010, 0)), w, up), (root + d * L * 0.68 + Vector((0, 0.008, 0)), w * 0.62, up), (root + d * L + Vector((0, -0.004, 0)), 0.0, up)],
             "pearl", "pearl_shade", None, thick=0.022, nu=4, nv=9, mirror=s)


def tail(r, g, i):
    """Tail bead i: joint of light, a vertebra of pearl with two small fins; the last one carries the crystal sting."""
    a = TAIL[i]
    R0 = (0.062, 0.052, 0.042)[i]
    back = Vector((0, 0, -1))
    ball(g, a, R0 * 0.62, "glow_cyan", 14, lv=1)
    if i < 2:
        L = (TAIL[i + 1] - a).length
        blob(g, a, back, [(R0 * 0.44, L * 0.10), (R0 * 0.95, L * 0.20), (R0 * 1.02, L * 0.38), (R0 * 0.70, L * 0.60), (0, L * 0.66)] if r.lod < 2 else [(0, -L * 0.15), (R0, L * 0.30), (0, L * 0.85)], "pearl", 18, (1.25, 0.85))
        for s in (1, -1):
            leaf(g, [(a + Vector((0.040, 0, -0.030)), 0.022, (0, 1, 0)), (a + Vector((0.086, 0.006, -0.062)), 0.020, (0, 1, 0)), (a + Vector((0.122 - i * 0.016, 0.014, -0.112)), 0.0, (0, 1, 0))],
                 "pearl_ice", None, None, thick=0.014, nu=4, nv=6, lv=1, mirror=s)
        return
    blob(g, a, back, [(0, 0.004) if r.lod == 2 else (R0 * 0.44, 0.010), (R0 * 0.95, 0.022), (R0 * 1.0, 0.044), (R0 * 0.70, 0.090), (0, 0.120)], "pearl", 18, (1.2, 0.85))
    shard(g, a + back * 0.130, back + Vector((0, 0.10, 0)), 0.024, 0.260, "crystal_cyan", "glow_cyan", 6, lv=2, foot=0.28)
    for s in (1, -1):
        leaf(g, [(a + Vector((0.026, 0, -0.050)), 0.030, (0.1, 1, 0)), (a + Vector((0.108, 0.010, -0.110)), 0.036, (0.1, 1, 0)), (a + Vector((0.176, 0.030, -0.215)), 0.0, (0.1, 1, 0))],
             "pearl_ice", "shell_violet", None, thick=0.018, nu=4, nv=8, mirror=s)


# ------------------------------------------------------------------ stage parts
def bubble(part, x, z, rad, sepals=4, turn=0.0):
    """Storage bubble in its calyx on the mantle: glowing load below, clear dome above, sepals of pearl around it."""
    n = M.normal(x, z)
    c = M.at(x, z) + n * rad * 0.62
    N, steps = ((24, 10), (20, 7), (18, 5))[part.tool.lod]
    rows = [(rad * math.sin(math.pi * i / steps), -rad * math.cos(math.pi * i / steps)) for i in range(steps + 1)]
    fill = 0.18 * rad                                        # level of the load
    h = math.sqrt(rad * rad - fill * fill)
    low = [(0, -rad * 0.80)] + [q for q in rows[1:] if -rad * 0.78 < q[1] < fill - rad * 0.08]
    high = [q for q in rows[:-1] if q[1] > fill + rad * 0.08] + [(0, rad)]
    verts, faces = turned(low + [(h, fill)] + high, part._n(N))
    m = axis_frame(c, n)
    add_faces(part, [tuple(m @ Vector(v)) for v in verts], faces, ["glow_cyan" if i < len(low) * part._n(N) else "bubble" for i in range(len(faces))])
    torus(part, c + n * fill, n, h, rad * 0.045, "pearl_ice", N + 10, 5, lv=0)
    e = n.cross(Vector((0, 0, 1))).normalized()
    f = n.cross(e)
    for k in range(sepals):
        a = 2 * math.pi * k / sepals + math.radians(turn)
        d = e * math.cos(a) + f * math.sin(a)
        q = lambda deg, k: c + (d * math.sin(math.radians(deg)) - n * math.cos(math.radians(deg))) * rad * k
        m = lambda deg: d * math.sin(math.radians(deg)) - n * math.cos(math.radians(deg))
        leaf(part, [(q(38, 1.02), rad * 0.40, m(38)), (q(68, 1.10), rad * 0.46, m(68)), (q(100, 1.12), rad * 0.30, m(100)), (q(132, 1.10), 0.0, m(132))],
             "pearl", "pearl", None, thick=rad * 0.11, cup=-0.30, nu=4, nv=9, lv=1)


def store(g, stage):
    for i, (x, z, rad) in enumerate(SOCKETS[stage]):
        for s in (1, -1) if x else (1,):
            bubble(g, x * s, z, rad, 4 if i == 0 else 3, (45 if i == 0 else 30) * s)


def crown(r, g):
    """Halo over the mouth: a floating crescent with six crystal spires."""
    pts = []
    n = (13, 9, 7)[r.lod]
    for i in range(n):
        p = 24 + 132 * i / (n - 1)
        q, m = oval(p, 0.207)
        w = 0.016 + 0.040 * math.sin(math.pi * i / (n - 1)) ** 0.8
        pts.append((q.x, MOUTH.y + q.y, CROWN.z - 0.050 + 0.050 * math.sin(math.pi * i / (n - 1)), w * 1.5, w))
    limb(g, pts, "pearl", 1, 2, 0.45, up=Z)
    if r.lod == 0:
        line = [(Vector(p[:3]) - oval(24 + 132 * i / (n - 1))[1] * p[4] * 0.50) for i, p in enumerate(pts)]
        g.add(K.geo_sweep([tuple(q) for q in line[2:-2]], circle(0.0085, 4)), None, "glow_cyan", keep=True)
    for p, h in ((36, 0.150), (52, 0.170), (68, 0.150)):
        for a in (p, 180 - p):
            q, m = oval(a, 0.225)
            u = (a - 24) / 132
            shard(g, Vector((q.x, MOUTH.y + q.y, CROWN.z - 0.050 + 0.050 * math.sin(math.pi * u))), m + Vector((0, 0, 0.30)), 0.024, h, "crystal_cyan", "glow_cyan", 6, lv=2, foot=0.20)


def crown_wheel(r, g):
    c = WHEEL + Vector((0, 0, 0.030))
    blob(g, c, Z, [(0, -0.018), (0.034, -0.010), (0.048, 0.010), (0.034, 0.028), (0, 0.038)], "glow_cyan", 20)
    for k in range(5 if r.lod < 2 else 3):
        a = 2 * math.pi * k / (5 if r.lod < 2 else 3) + math.pi / 2
        d, e = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
        leaf(g, [(c + d * 0.036, 0.018, Vector(Z)), (c + d * 0.070 + e * 0.010, 0.026, Vector(Z) + d * 0.2), (c + d * 0.098 + e * 0.028 + Vector((0, 0, 0.010)), 0.0, Vector(Z) + d * 0.4)],
             "pearl_ice", None, None, thick=0.014, nu=4, nv=6)


# ------------------------------------------------------------------ assembly
def build(r):
    b = r.part("Rumpf", pivot=(0, 0.700, 0))
    body(r, b), scutes(r, b), mouth(r, b), core_well(r, b), saddle(r, b), sockets(r, b), belly_lens(r, b), leg_sockets(r, b)

    kern(r, r.part("Kern", CORE, b))
    yoke(r, r.part("Lenker", HEAD, b))
    halo(r, r.part("Ring", RING, b))
    vortex(r, r.part("Wirbel", VORTEX, b))
    for k in range(6):
        petal(r, r.part(f"Maulblatt{k}", MOUTH + oval(90 - 60 * k, 0.062)[0] + Vector((0, 0, 0.012)), b), k)
    for s, t in ((-1, "L"), (1, "R")):
        lobe(r, r.part("Fuehler_" + t, mir(LOBE, s), b), s)
        tip(r, r.part("Fluegelspitze_" + t, mir(TIP_HINGE, s), b), s)
        elevon(r, r.part("Ruder_" + t, mir(ELEVON, s), b), s)
        parent = b
        for i in range(4):
            parent = r.part(f"Tentakel_{t}{i}", mir(ARM[i], s), parent)
            bead(r, parent, mir(ARM[i], s), mir(ARM[i + 1], s), (0.056, 0.049, 0.042, 0.036)[i], i == 3)
    for k, c in enumerate(PODS):
        g = r.part(f"Gondel{k}", c + Vector((0, BALL_UP, 0)), b)
        hover_lens(r, g, c)
        cushion(r, r.part(f"Schwebekissen{k}", c, g), c, 1 if c.x > 0 else -1)
    for name, h, fold in LEGS:
        leg(r, r.part("Stuetze_" + name, h, b), h, fold)
    parent = b
    for i in range(3):
        parent = r.part(f"Schwanz{i}", TAIL[i], parent)
        tail(r, parent, i)

    store(r.part("Seitenspeicher", (0, 0.845, -0.480), b, stage=1), 1)
    store(r.part("Heckspeicher", (0, 0.975, -0.950), b, stage=2), 2)
    cr = r.part("Sammelkrone", CROWN, b, stage=3)
    crown(r, cr)
    crown_wheel(r, r.part("Kronenrad", WHEEL, cr))
    store(r.part("Grossspeicher", (0, 0.815, -0.300), b, stage=4), 4)

    motions(r)
    r.anchor("Sitzpunkt", SEAT_POINT, b)
    r.anchor("Augpunkt", (0, 1.850, 0), b)
    for s, t in ((-1, "L"), (1, "R")):
        r.anchor("Hand_" + t, mir(GRIP, s), "Lenker")
        r.anchor("Fuss_" + t, mir(FOOT, s) + Vector((0, 0.010, 0)), b)
    r.anchor("Sammelpunkt", MOUTH + Vector((0, 0, -0.120)), b)
    r.anchor("Strahlpunkt", RING - Vector((0, 0.040, 0)), b)
    for k, c in enumerate(PODS):
        r.anchor(f"Schwebepunkt{k}", c - Vector((0, 0.100, 0)), f"Gondel{k}")
    r.anchor("Kernpunkt", CORE + Vector((0, 0.080, 0)), "Kern")
    r.anchor("Lichtpunkt", (0, 0.900, 1.300), b)
    r.anchor("Kronenpunkt", (0, 1.022, 1.330), "Kronenrad")


# Signals of the game's vehicle rig (Vehicles/VehicleRig.cs)
ALWAYS, RIDDEN, PARKED, SPEED, STEER, THROTTLE, BRAKE, BOOST = "Always", "Ridden", "Parked", "Speed", "Steer", "Throttle", "Brake", "Boost"


def motions(r):
    """Axis, range and hint per moving part, plus the suggested rows (move, amount, signal[, ease, rate, delay, mirror]) for
    Vehicles/VehicleMotions.cs. Rows of a numbered set (Maulblatt*, Tentakel_R*) name the set as the table does."""
    def m(name, kind, axis, lo, hi, hint, drive=()):
        r.motion(name, kind, axis, lo, hi, hint, [d[:3] for d in drive])
        for row, d in zip(r.motions[name]["drive"], drive):
            for key, value in zip(("ease", "rate", "delay", "mirror"), d[3:]):
                if value is not None:
                    row[key] = value

    m("Lenker", "turn", Y, -20, 20, "steering horns, + steers to the right", [("Turn", 20, STEER, 9)])
    m("Ring", "spin", Y, -120, 120, "collector ring under the belly, turns all the time, faster while parked (waiting for packs)",
      [("Spin", 30, ALWAYS), ("Spin", 60, PARKED, 2)])
    m("Wirbel", "spin", Z, 0, 720, "vortex in the throat of the maw", [("Spin", 120, ALWAYS), ("Spin", 480, SPEED, 3)])
    m("Kern", "spin", Y, 0, 60, "crystal core, turns slowly and floats; swells on sprint. A pulse needs an oscillating Swell (not in Art/PartMotion.cs)",
      [("Spin", 25, ALWAYS), ("Bob", 0.010, ALWAYS, 4, 0.7), ("Swell", 0.10, BOOST, 3), ("Swell", 0.04, RIDDEN, 2)])
    for k in range(4):
        m(f"Gondel{k}", "turn", X, -14, 14, "hover gondola on its ball joint, + tips its front edge down: forward on throttle, back on braking"
          + ("" if k < 2 else "; rear pair about 70 % of the front angle"),
          [("Turn", 12 if k < 2 else 9, THROTTLE, 7), ("Turn", -12 if k < 2 else -9, BRAKE, 7), ("Sway", 1.5, ALWAYS, None, 0.4 if k < 2 else 0.33)])
        m(f"Schwebekissen{k}", "spin", Y, 0, 1400, "rotor in the duct (left rotors are mirrored blades: mirror=true in the row)",
          [("Spin", 90, ALWAYS, None, None, None, True), ("Spin", 420, RIDDEN, 2, None, None, True), ("Spin", 900, SPEED, 3, None, None, True)])
    for k in range(6):
        m(f"Maulblatt{k}", "turn", petal_axis(k), -12, 40, "lip petal of the maw (0 = top, then clockwise seen from the front), + opens outwards about its own "
          "lip tangent. Open while parked (waiting for packs), shut for speed, breathing ripple always. A 'collect' pulse signal (pack taken) would fit best.",
          [("Turn", 32, PARKED, 3), ("Turn", 8, RIDDEN, 3), ("Turn", -12, SPEED, 4), ("Sway", 4, ALWAYS, None, 0.5, 0.17)])
    for s, t in ((-1, "L"), (1, "R")):
        m("Fuehler_" + t, "turn", Y, -8 if s > 0 else -22, 22 if s > 0 else 8,
          "cephalic fin, + (R) / - (L) spreads it outwards: spread while parked, laid in along the maw at speed",
          [("Turn", 22 * s, PARKED, 3), ("Turn", -6 * s, SPEED, 4), ("Sway", 3, ALWAYS, None, 0.35)])
        m("Fluegelspitze_" + t, "turn", Z, -12, 12, "outer wing, flexes about the hinge rib; + (R) / - (L) lifts the tip. Both "
          "tips dip into a curve on the outside (same sign for steering), flap slowly always",
          [("Sway", 5 * s, ALWAYS, None, 0.3), ("Turn", -10, STEER, 4), ("Turn", 5 * s, SPEED, 3), ("Turn", -6 * s, PARKED, 2)])
        m("Ruder_" + t, "turn", (ELEVON_AXIS.x, 0, ELEVON_AXIS.z * s), -20, 35, "elevon behind the inner trailing edge, + lifts its trailing edge: both up on braking, one each way in curves",
          [("Turn", 30, BRAKE, 10), ("Turn", 15 * s, STEER, 6)])
        for i in range(4):
            m(f"Tentakel_{t}{i}", "turn", X, -20, 20, f"gatherer tentacle segment {i} (pivot = its root joint, child of the one before). Row of the set "
              f"'Tentakel_{t}*': a travelling wave always, curled up (-) at speed, reaching forward/down while parked",
              [("Sway", 7, ALWAYS, None, 0.45, 0.22), ("Turn", -10, SPEED, 3), ("Turn", 10 if i else -6, PARKED, 2)])
        m("Stuetze_" + ("VR" if s > 0 else "VL"), "turn", X, 0, 90, "front landing leg: 0 = folded forward under the wing root, +90 = foot on the ground (y 0)",
          [("Turn", 90, PARKED, 4)])
        m("Stuetze_" + ("HR" if s > 0 else "HL"), "turn", X, -90, 0, "rear landing leg: 0 = folded backward, -90 = foot on the ground (y 0)",
          [("Turn", -90, PARKED, 4)])
    for i in range(3):
        m(f"Schwanz{i}", "turn", Y, -16, 16, "tail segment (chain Schwanz0 > 1 > 2): set 'Schwanz*' wags with a delay, swings out of the curve",
          [("Sway", 7, ALWAYS, None, 0.55, 0.20), ("Turn", -8, STEER, 4), ("Sway", 6, BOOST, None, 1.6, 0.20)])
    m("Kronenrad", "spin", Z, 0, 180, "emitter dish of the collecting crown (stage 3)", [("Spin", 45, ALWAYS), ("Spin", 120, PARKED, 2)])


# ------------------------------------------------------------------ preview and checks
OPEN = {**{f"Maulblatt{k}": 32 for k in range(6)}, "Fuehler_R": 22, "Fuehler_L": -22, "Lenker": 18, "Fluegelspitze_R": 10, "Fluegelspitze_L": -10,
        "Ruder_R": 30, "Ruder_L": 30, "Gondel0": 12, "Gondel1": 12, "Gondel2": 9, "Gondel3": 9, "Schwanz0": 10, "Schwanz1": 12, "Schwanz2": 14,
        **{f"Tentakel_{t}{i}": (10 if i else -6) for t in "LR" for i in range(4)}}
CLOSED = {**{f"Maulblatt{k}": -12 for k in range(6)}, "Fuehler_R": -8, "Fuehler_L": 8, "Lenker": -20, "Fluegelspitze_R": -12, "Fluegelspitze_L": 12,
          "Ruder_R": -20, "Ruder_L": -20, "Gondel0": -14, "Gondel1": -14, "Gondel2": -14, "Gondel3": -14, "Schwanz0": -16, "Schwanz1": -16, "Schwanz2": -16,
          **{f"Tentakel_{t}{i}": -10 for t in "LR" for i in range(4)}}
PARK = {"Stuetze_VL": 90, "Stuetze_VR": 90, "Stuetze_HL": -90, "Stuetze_HR": -90, **{f"Maulblatt{k}": 32 for k in range(6)}, "Fuehler_R": 22, "Fuehler_L": -22,
        "Fluegelspitze_R": -6, "Fluegelspitze_L": 6, **{f"Tentakel_{t}{i}": (10 if i else -6) for t in "LR" for i in range(4)}}
POSES = {
    "offen": dict(turns=OPEN),
    "zu": dict(turns=CLOSED),
    "bewegt": dict(turns={**OPEN, "Stuetze_VL": 90, "Stuetze_VR": 90, "Stuetze_HL": -90, "Stuetze_HR": -90}, scales={"Kern": (1.1, 1.1, 1.1)}),
    "geparkt": dict(turns=PARK),
}
CLEAR = [(pose, part, others) for pose in ("offen", "zu") for part, others in (
    ("Fuehler_R", ("Rumpf", "Maulblatt0", "Maulblatt1", "Maulblatt2", "Tentakel_R3", "Sammelkrone")),
    ("Fuehler_L", ("Rumpf", "Maulblatt0", "Maulblatt4", "Maulblatt5", "Tentakel_L3", "Sammelkrone")),
    ("Maulblatt0", ("Maulblatt1", "Maulblatt5", "Sammelkrone")), ("Maulblatt3", ("Maulblatt2", "Maulblatt4", "Ring")),
    ("Fluegelspitze_R", ("Rumpf",)), ("Ruder_R", ("Rumpf", "Stuetze_HR")), ("Lenker", ("Rumpf", "Kern")),
    ("Gondel1", ("Rumpf", "Grossspeicher")), ("Gondel3", ("Rumpf", "Stuetze_HR")), ("Schwanz0", ("Rumpf",)), ("Schwanz2", ("Rumpf", "Schwanz0")),
    ("Tentakel_R0", ("Rumpf", "Ring", "Stuetze_VR")), ("Tentakel_R2", ("Rumpf", "Fuehler_R")), ("Tentakel_R3", ("Rumpf", "Fuehler_R")))] + \
    [("geparkt", "Stuetze_VR", ("Rumpf", "Gondel1", "Tentakel_R0", "Ring")), ("geparkt", "Stuetze_HR", ("Rumpf", "Gondel3", "Ruder_R")),
     ("geparkt", "Tentakel_R1", ("Rumpf", "Stuetze_VR"))]

# seated figure of 1.8 m (right side, mirrored for the left): eyes at the game's camera
RIDER = {"hip": (0, 1.195, -0.265), "chest": (0, 1.500, -0.145), "head": (0, 1.790, -0.050), "thigh": (0.110, 1.175, -0.225), "knee": (0.330, 1.075, 0.120),
         "ankle": (0.560, 0.870, -0.080), "toe": (0.590, 0.835, 0.050), "shoulder": (0.190, 1.560, -0.115), "elbow": (0.300, 1.330, 0.040), "hand": (0.315, 1.170, 0.290)}
MID = (0, 0.62, -0.05)
SHOTS = (
    ("vorne", dict(target=MID, yaw=218, pitch=20, distance=6.4, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=3, distance=6.0, stage=0)),
    ("hinten", dict(target=MID, yaw=38, pitch=22, distance=6.4, stage=0)),
    ("oben", dict(target=MID, yaw=180, pitch=84, distance=6.6, stage=0)),
    ("maul", dict(target=(0, 0.62, 1.3), yaw=200, pitch=12, distance=2.6, stage=0)),
    ("ich", dict(eye=(0, 1.85, 0.0), target=(0, 1.15, 1.0), fov=70, stage=0)),
    ("ich_bewegt", dict(eye=(0, 1.85, 0.0), target=(0, 1.15, 1.0), fov=70, stage=4, pose="offen")),
    ("ausbau", dict(target=MID, yaw=142, pitch=24, distance=6.4, stage=4)),
    ("ausbau_hinten", dict(target=MID, yaw=-36, pitch=26, distance=6.4, stage=4)),
    ("bewegt", dict(target=MID, yaw=222, pitch=16, distance=6.2, stage=4, pose="bewegt")),
    ("zu", dict(target=MID, yaw=40, pitch=16, distance=6.2, stage=0, pose="zu")),
    ("geparkt", dict(target=MID, yaw=232, pitch=8, distance=6.2, stage=0, pose="geparkt")),
    ("fahrer", dict(target=(0, 0.95, 0), yaw=-112, pitch=8, distance=6.0, stage=1, dummy=True)),
    ("unten", dict(target=(0, 0.45, 0), eye=(2.8, 0.10, 3.6), fov=36, stage=0)),
    ("spitze", dict(target=(1.75, 0.62, 0.0), yaw=230, pitch=40, distance=2.4, stage=0)),
    ("fern", dict(target=MID, yaw=218, pitch=8, distance=50, stage=4)),
    ("lod0", dict(target=MID, yaw=218, pitch=20, distance=6.4, stage=4)),
    ("lod1", dict(target=MID, yaw=218, pitch=20, distance=6.4, stage=4, level=1)),
    ("lod2", dict(target=MID, yaw=218, pitch=20, distance=6.4, stage=4, level=2)),
)
# Geometry audit (fahrzeug_audit.py): right by design
AUDIT_ALLOW = ()
RIG = {"seat": list(SEAT_POINT), "eye": [0, 1.85, 0], "legFootY": 0.0, "groundClearance": 0.16, "petals": 6, "tentacleSegments": 4,
       "stages": {"1": "Seitenspeicher (800 m3)", "2": "Heckspeicher (1600 m3)", "3": "Sammelkrone + Kronenrad (25 %, 50 m)", "4": "Grossspeicher (4000 m3)"},
       "signals": "Always, Ridden, Parked, Speed, Steer, Throttle, Brake, Boost (VehicleRig); proposed: Collect (pulse when a pack is taken)"}
