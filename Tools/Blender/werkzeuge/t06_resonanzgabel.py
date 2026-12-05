"""06 Resonanzgabel (AlienResonanceFork) after Werkzeuge/bilder_neu/06_Resonanzgabel_*.png.

Alien tuning fork: two violet tines framed by raised cream edge rims (violet inlay, two swung cross arcs) that run
into a rounded cream pod at each tip holding a large faceted marquise gem; a cyan glow line along the inner side of
each tine; the tines join in a U arc in front of the body. Between them floats the resonance field (three concentric
horizontal rings, a crystal spike, two anchor diamonds towards the tines and a gyro ring). The body is a small warm
pearl dome with a rose shimmer and raised lilac arc ridges on a violet under-body carrying a big faceted marquise eye
gem with a swept cream frame on each flank, then a double cream collar with a glow ring and the drooping indigo handle
with diagonal ribs, side straps and a cream end cuff with two glowing rings around an end crystal.

Decisions on contradicting reference views: the tines sit side by side (views 1 and 3, field orientation), the
handle droops as in the side profile (view 3 shows it straight).

Unity space, metres, +Z = working direction, pivot = middle of the handle where the hand grips.

Moving parts:
  Zinke_L / Zinke_R   the tines, pivot at the fork base on their axis, swing about Y in counter phase
  Resonanzfeld        glow field between the tines (pulses, contracts on use), pivot = field centre
  Feldring            gyro ring of the field (child of Resonanzfeld), spins about Y
  Wellenimpuls        sonic cone pulse (three hoops opening along +Z); modelled as a tiny seed at scale 1 (invisible)
                      and blown up by the rig (idle 0, work SEED), so the exported rest scale stays 1
  Endring             two glow rings on the end cuff (recharge indicator)
"""
import math

import bmesh
import bpy
from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "AlienTool_ResonanceFork"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienResonanceFork"

# the reference views: 1 looks from front left above, 3 straight from behind and above
VIEWS = (("1_vorne-schraeg", 125.0, 42.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 0.0, 32.0))

K.PALETTE.update({
    "alien_pearl": ((0.90, 0.84, 0.80), K.GLASS),
    "alien_pearl_rose": ((0.89, 0.79, 0.82), K.GLASS),
    "alien_pearl_rib": ((0.78, 0.68, 0.87), K.GLASS),
    "alien_cream": ((0.84, 0.76, 0.65), K.PAINTED),
    "alien_cream_dark": ((0.72, 0.64, 0.54), K.PAINTED),
    "alien_violet": ((0.48, 0.27, 0.71), K.PAINTED),
    "alien_violet_rib": ((0.40, 0.22, 0.62), K.PAINTED),
    "alien_indigo": ((0.33, 0.29, 0.58), K.PAINTED),
    "alien_indigo_rib": ((0.23, 0.20, 0.45), K.PAINTED),
    "alien_slot": ((0.10, 0.08, 0.17), K.JOINT),
    "gem_cyan": ((0.08, 0.70, 0.74), K.CRYSTAL),
    "gem_cyan_light": ((0.48, 0.93, 0.92), K.CRYSTAL),
    "gem_cyan_deep": ((0.03, 0.46, 0.56), K.CRYSTAL),
})

# ---- layout (Unity space)
TINE_X = 0.058          # tine axis offset from the centre line
TINE_Z0 = 0.252         # tine start (inside the socket)
TINE_PIVOT_Z = 0.262    # swing pivot of the tines (fork base)
TINE_TIP = 0.515        # front end of the tines
TINE_R = (0.0185, 0.0200)
FIELD = Vector((0.0, 0.0, 0.360))   # centre of the resonance field
SEED = 60.0             # Wellenimpuls: modelled at 1/SEED of its full size

# ---- motion (the Blender take uses the same numbers as RIG)
SHOT_RISE, SHOT_FALL = 0.06, 0.5
TINE_HZ = (2.0, 7.0)
TINE_AMP = (0.35, 3.0)          # degrees
FIELD_HZ = 1.0
FIELD_SCALE = (1.0, 0.85)
FIELD_PULSE = (0.04, 0.0)
GYRO_SPEED = (180.0, 900.0)     # deg/s

PROFILE = {"shot_rise": SHOT_RISE, "shot_fall": SHOT_FALL, "spin_up": 0.1, "spin_down": 0.6, "hold": 0.3}
# Longest dimension 0.67 m like the old model in the hand.
HAND = {"scale": 1.0}
# Part motions in the hand (Player/ToolRig.cs). Every successful use (cone cut, at most once per 1.0 s) fires one
# shot: rise SHOT_RISE s, fall SHOT_FALL s. Charge refills over the tool's cooldown.
RIG = [
    {"part": "Zinke_L", "kind": "swing", "by": "shot", "axis": [0, 1, 0], "idle": 0, "work": 0,
     "pulse_idle": TINE_AMP[0], "pulse_work": TINE_AMP[1], "hz_idle": TINE_HZ[0], "hz_work": TINE_HZ[1]},
    {"part": "Zinke_R", "kind": "swing", "by": "shot", "axis": [0, -1, 0], "idle": 0, "work": 0,
     "pulse_idle": TINE_AMP[0], "pulse_work": TINE_AMP[1], "hz_idle": TINE_HZ[0], "hz_work": TINE_HZ[1]},
    {"part": "Resonanzfeld", "kind": "glow", "by": "shot", "idle": 2.0, "work": 4.0, "pulse_idle": 0.6,
     "pulse_work": 0.2, "hz_idle": FIELD_HZ, "hz_work": FIELD_HZ},
    {"part": "Resonanzfeld", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": FIELD_SCALE[0],
     "work": FIELD_SCALE[1], "pulse_idle": FIELD_PULSE[0], "pulse_work": FIELD_PULSE[1], "hz_idle": FIELD_HZ,
     "hz_work": FIELD_HZ},
    {"part": "Feldring", "kind": "spin", "by": "shot", "axis": [0, 1, 0], "idle": GYRO_SPEED[0],
     "work": GYRO_SPEED[1]},
    {"part": "Feldring", "kind": "glow", "by": "shot", "idle": 2.0, "work": 4.0, "pulse_idle": 0.6,
     "pulse_work": 0.2, "hz_idle": FIELD_HZ, "hz_work": FIELD_HZ},
    {"part": "Wellenimpuls", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 0, "work": SEED},
    {"part": "Wellenimpuls", "kind": "glow", "by": "shot", "idle": 1.0, "work": 4.0},
    {"part": "Endring", "kind": "glow", "by": "charge", "idle": 0.6, "work": 2.4, "pulse_idle": 0.0,
     "pulse_work": 0.3, "hz_idle": 0.5, "hz_work": 0.5},
]


# ------------------------------------------------------------------ local geometry helpers
def ease(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def add_colored(part, verts, faces, colors):
    """Like Part.add, with one colour per face (closed meshes with several materials)."""
    bm = part.bm
    new = [bm.verts.new(K.B(Vector(v))) for v in verts]
    made = []
    for f, col in zip(faces, colors):
        try:
            face = bm.faces.new([new[i] for i in f])
        except ValueError:
            continue
        face.material_index = part._slot(col)
        face.smooth = True
        made.append(face)
    bmesh.ops.recalc_face_normals(bm, faces=made)


def catmull(ctrl, steps=8):
    """Smooth path through the control points (Catmull-Rom); works for 2D or 3D tuples."""
    pts = [Vector(c) for c in ctrl]
    out = []
    for i in range(len(pts) - 1):
        p0 = pts[max(i - 1, 0)]
        p1, p2 = pts[i], pts[i + 1]
        p3 = pts[min(i + 2, len(pts) - 1)]
        for k in range(steps):
            t = k / steps
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t +
                              (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t))
    out.append(pts[-1])
    return out


class Tube:
    """Lofted body along a centre line with an elliptic section (radius a along the frame normal n, b along
    t x n). Surface points are addressed by (u, theta): u in [0, 1] along the line, theta around it."""

    def __init__(self, centre, radii, normal0):
        self.c = [Vector(p) for p in centre]
        self.r = [Vector(r) for r in radii]
        n = len(self.c)
        self.t = [(self.c[min(i + 1, n - 1)] - self.c[max(i - 1, 0)]).normalized() for i in range(n)]
        self.n = []
        nv = Vector(normal0)
        for t in self.t:
            nv = (nv - t * nv.dot(t)).normalized()
            self.n.append(nv.copy())
        self.b = [t.cross(nv) for t, nv in zip(self.t, self.n)]

    def _at(self, arr, u):
        x = min(max(u, 0.0), 1.0) * (len(arr) - 1)
        i = min(int(x), len(arr) - 2)
        f = x - i
        return arr[i] * (1 - f) + arr[i + 1] * f

    def frame(self, u):
        t = self._at(self.t, u).normalized()
        n = self._at(self.n, u)
        n = (n - t * n.dot(t)).normalized()
        return self._at(self.c, u), t, n, t.cross(n), self._at(self.r, u)

    def point(self, u, th, off=0.0):
        c, t, n, b, r = self.frame(u)
        p = c + n * r[0] * math.cos(th) + b * r[1] * math.sin(th)
        return p + self.normal(u, th) * off if off else p

    def normal(self, u, th):
        c, t, n, b, r = self.frame(u)
        return (n * math.cos(th) * r[1] + b * math.sin(th) * r[0]).normalized()

    def loft(self, nth=32, colour=None, pole0=False, pole1=False, pole_ext=0.0015):
        """Closed loft over all samples. `colour(u, theta)` picks the colour per face."""
        verts, faces, cols = [], [], []
        m = len(self.c)
        for i in range(m):
            c, n, b, r = self.c[i], self.n[i], self.b[i], self.r[i]
            for j in range(nth):
                a = 2 * math.pi * j / nth
                verts.append(tuple(c + n * r[0] * math.cos(a) + b * r[1] * math.sin(a)))
        for i in range(m - 1):
            for j in range(nth):
                j1 = (j + 1) % nth
                faces.append((i * nth + j, i * nth + j1, (i + 1) * nth + j1, (i + 1) * nth + j))
                cols.append(colour((i + 0.5) / (m - 1), 2 * math.pi * (j + 0.5) / nth))
        for end, pole in ((0, pole0), (m - 1, pole1)):
            ring = [end * nth + j for j in range(nth)]
            u = end / (m - 1)
            if pole:
                verts.append(tuple(self.c[end] + self.t[end] * (-pole_ext if end == 0 else pole_ext)))
                k = len(verts) - 1
                for j in range(nth):
                    faces.append((ring[j], ring[(j + 1) % nth], k))
                    cols.append(colour(u, 2 * math.pi * (j + 0.5) / nth))
            else:
                faces.append(tuple(ring))
                cols.append(colour(u, 0.0))
        return verts, faces, cols


def band(part, tube, path, width, height, colour, sink=0.0015, taper=0.15, steps=6):
    """Raised strap lying on the tube surface along (u, theta) control points (smoothed). Ends taper."""
    pts2 = catmull([(u, th, 0.0) for u, th in path], steps)
    P = [tube.point(p.x, p.y) for p in pts2]
    N = [tube.normal(p.x, p.y) for p in pts2]
    verts, faces, rings = [], [], []
    count = len(P)
    for i in range(count):
        T = (P[min(i + 1, count - 1)] - P[max(i - 1, 0)]).normalized()
        n = (N[i] - T * N[i].dot(T)).normalized()
        w = n.cross(T).normalized()
        s = i / (count - 1)
        k = 1.0
        if taper > 0:
            k = min(1.0, 0.35 + 0.65 * min(s, 1 - s) / taper)
        hw, h = width * 0.5 * k, height * (0.6 + 0.4 * k)
        sec = [(-hw, -sink), (-hw, h * 0.55), (-hw * 0.55, h), (hw * 0.55, h), (hw, h * 0.55), (hw, -sink)]
        ring = []
        for sx, sy in sec:
            verts.append(tuple(P[i] + w * sx + n * sy))
            ring.append(len(verts) - 1)
        rings.append(ring)
    ns = 6
    for a, b in zip(rings, rings[1:]):
        faces += [(a[j], a[(j + 1) % ns], b[(j + 1) % ns], b[j]) for j in range(ns)]
    faces.append(tuple(reversed(rings[0])))
    faces.append(tuple(rings[-1]))
    part.add((verts, faces), None, colour, 0.0)


def arcs_on(part, tube, centre_u, centre_th, radii, a0, a1, width, height, colour, scale_th=None):
    """Concentric engraved arcs around (u, theta) on a tube, radii in metres (approximate metric)."""
    c, t, n, b, r = tube.frame(centre_u)
    length = sum((tube.c[i + 1] - tube.c[i]).length for i in range(len(tube.c) - 1))
    rad = scale_th or (r[0] + r[1]) / 2
    for R in radii:
        path = []
        for k in range(9):
            a = math.radians(a0 + (a1 - a0) * k / 8)
            path.append((centre_u + R * math.cos(a) / length, centre_th + R * math.sin(a) / rad))
        band(part, tube, path, width, height, colour, sink=0.001, taper=0.2, steps=2)


def place(origin, xdir, normal):
    """Matrix with local x along `xdir`, local z along `normal` (both made orthogonal), origin."""
    z = Vector(normal).normalized()
    x = (Vector(xdir) - z * Vector(xdir).dot(z)).normalized()
    y = z.cross(x)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def marquise(length, width, n=16):
    """Outline of a navette / marquise (pointed at both ends), x along the length."""
    pts = []
    for k in range(n):
        a = 2 * math.pi * k / n
        x = math.cos(a)
        y = math.copysign(max(0.0, 1 - x * x) ** 0.8, math.sin(a))
        pts.append((x * length / 2, y * width / 2))
    return pts


def facet_gem(part, m, out, height, depth):
    """Brilliant-style cut over an outline: girdle, crown ring, flat table, pavilion point; three-tone facets."""
    n = len(out)
    verts = [(x, y, 0.0) for x, y in out]
    verts += [(x * 0.66, y * 0.66, height * 0.62) for x, y in out]
    verts += [(x * 0.34, y * 0.34, height) for x, y in out]
    verts.append((0.0, 0.0, -depth))
    bot = 3 * n
    tones = ("gem_cyan", "gem_cyan_light", "gem_cyan_deep")
    faces, cols = [], []
    for k in range(n):
        k1 = (k + 1) % n
        faces += [(k, k1, n + k1), (k, n + k1, n + k)]
        cols += [tones[k % 3], tones[(k + 1) % 3]]
        faces += [(n + k, n + k1, 2 * n + k1), (n + k, 2 * n + k1, 2 * n + k)]
        cols += [tones[(k + 1) % 2], tones[k % 2]]
        faces.append((k1, k, bot))
        cols.append("gem_cyan_deep")
    faces.append(tuple(range(2 * n, 3 * n)))
    cols.append("gem_cyan_light")
    add_colored(part, [tuple(m @ Vector(v)) for v in verts], faces, cols)


def rim(part, m, out, colour, r, lift=0.0, grow=1.12):
    pts = [tuple(m @ Vector((x * grow, y * grow, lift))) for x, y in out]
    part.add(K.geo_sweep(pts, K.rounded_rect(r * 2.2, r * 1.7, r * 0.75, 2), caps=False, closed=True), None, colour,
             0.0)


def torus(part, m, R, r, colour, n=48, k=8, z=0.0):
    """Thin ring around the local z axis of matrix m at height z."""
    prof = [(R + r * math.cos(2 * math.pi * i / k), z + r * math.sin(2 * math.pi * i / k)) for i in range(k)]
    part.lathe(m, prof, colour, n=n, closed=True)


# ------------------------------------------------------------------ assemblies
def tine_tube(side):
    x = side * TINE_X
    zs = [TINE_Z0 + (TINE_TIP - TINE_Z0) * i / 56 for i in range(57)]
    nose = TINE_TIP - 0.020
    centre, radii = [], []
    for z in zs:
        k = 1.0 - 0.10 * (z - TINE_Z0) / (TINE_TIP - TINE_Z0)
        if z > nose:
            k *= math.sqrt(max(0.0, 1 - ((z - nose) / (TINE_TIP + 0.003 - nose)) ** 2))
        centre.append((x, 0.0, z))
        radii.append((TINE_R[0] * k, TINE_R[1] * k))
    return Tube(centre, radii, (1, 0, 0))


def mirror_th(side, deg):
    """Angle on the tine of `side` for an angle given on the right tine (theta 0 = +X, 90 = up)."""
    a = math.radians(deg)
    return a if side > 0 else math.pi - a


POD = 0.074          # length of the cream gem pod at the tine tip


def pod_tube(side):
    """Rounded cream pod around the tine nose that holds the marquise gem (tail flows out of the tine)."""
    x = side * TINE_X
    z0, z1 = TINE_TIP - POD + 0.006, TINE_TIP + 0.006
    centre, radii = [], []
    for i in range(41):
        s_ = i / 40
        z = z0 + (z1 - z0) * s_
        bulge = math.sin(min(1.0, s_ / 0.62) * math.pi / 2)
        rx, ry = 0.0172 + 0.0058 * bulge, 0.0186 + 0.0024 * bulge
        if s_ > 0.62:
            k = math.sqrt(max(0.0, 1 - ((s_ - 0.62) / 0.385) ** 2))
            rx, ry = rx * k, ry * k
        centre.append((x, 0.0, z))
        radii.append((rx, ry))
    return Tube(centre, radii, (1, 0, 0))


def tine(part, side):
    tube = tine_tube(side)
    v, f, c = tube.loft(28, lambda u, th: "alien_violet", pole0=False, pole1=True)
    add_colored(part, v, f, c)
    M = lambda deg: mirror_th(side, deg)  # noqa: E731
    u_pod = (TINE_TIP - POD + 0.010 - TINE_Z0) / (TINE_TIP - TINE_Z0)
    # raised cream rims along the tine edges framing the violet inlay; they run into the gem pod
    for a in (55, -55):
        band(part, tube, [(0.0, M(a)), (0.35, M(a * 1.05)), (0.70, M(a)), (u_pod + 0.03, M(a * 0.8))], 0.0100,
             0.0046, "alien_cream", taper=0.04)
    for a in (132, -132):
        band(part, tube, [(0.0, M(a)), (0.45, M(a)), (u_pod + 0.03, M(a))], 0.0080, 0.0040, "alien_cream",
             taper=0.04)
    # two swung cross arcs over the outer flank
    band(part, tube, [(0.30, M(55)), (0.37, M(25)), (0.44, M(-20)), (0.52, M(-55))], 0.0085, 0.0040, "alien_cream",
         taper=0.0)
    band(part, tube, [(0.06, M(-55)), (0.12, M(-15)), (0.17, M(25)), (0.22, M(55))], 0.0075, 0.0036, "alien_cream",
         taper=0.0)
    # glow line in a dark slot on the inner side
    band(part, tube, [(0.02, M(180)), (0.40, M(180)), (u_pod - 0.02, M(180))], 0.0075, 0.0006, "alien_slot",
         taper=0.04)
    band(part, tube, [(0.03, M(180)), (0.40, M(180)), (u_pod - 0.03, M(180))], 0.0030, 0.0016, "glow_cyan",
         taper=0.05)
    # engraved violet swirls in the inlay
    arcs_on(part, tube, 0.62, M(10), (0.007, 0.013, 0.019), 110, 290, 0.0022, 0.0012, "alien_violet_rib")
    arcs_on(part, tube, 0.20, M(90), (0.006, 0.012), -70, 110, 0.0022, 0.0012, "alien_violet_rib")
    # gem pod with the big marquise gem in a raised cream setting, leaning slightly outwards
    pod = pod_tube(side)
    v, f, c = pod.loft(32, lambda u, th: "alien_cream", pole0=False, pole1=True, pole_ext=0.0)
    add_colored(part, v, f, c)
    u, th = 0.56, M(82)
    m = place(pod.point(u, th, -0.0030), (0, 0, -1), pod.normal(u, th))
    out = marquise(0.060, 0.029, 18)
    facet_gem(part, m, out, 0.0110, 0.006)
    rim(part, m, out, "alien_cream", 0.0034, lift=0.0006, grow=1.10)


def tine_socket(part, side):
    m = K.axis_frame((side * TINE_X, 0.0, 0.0), (0, 0, 1))
    part.lathe(m, [(0.0180, 0.249), (0.0225, 0.2505), (0.0242, 0.257), (0.0238, 0.268), (0.0205, 0.2745),
                   (0.0180, 0.2745)], "alien_cream", n=32, closed=True)
    part.lathe(m, [(0.0220, 0.2600), (0.0250, 0.2610), (0.0250, 0.2650), (0.0220, 0.2660)], "alien_cream_dark",
               n=32, closed=True)


def roots(part):
    """Static tine roots: they leave the shell flanks and run forward into the sockets."""
    for s in (-1, 1):
        ctrl = [(s * 0.034, 0.008, 0.140), (s * 0.048, 0.003, 0.192), (s * TINE_X, 0.0, 0.232),
                (s * TINE_X, 0.0, 0.258)]
        pts = catmull(ctrl, 8)
        n = len(pts)
        radii = []
        for i in range(n):
            k = i / (n - 1)
            radii.append((0.0150 + (TINE_R[0] - 0.0150) * k, 0.0170 + (TINE_R[1] - 0.0170) * k))
        tube = Tube(pts, radii, (1, 0, 0))
        v, f, c = tube.loft(28, lambda u, th: "alien_violet")
        add_colored(part, v, f, c)
        M = lambda deg, s=s: mirror_th(s, deg)  # noqa: E731
        for a in (55, -55):
            band(part, tube, [(0.30, M(a)), (0.7, M(a)), (1.0, M(a))], 0.0100, 0.0046, "alien_cream", taper=0.0)
        for a in (132, -132):
            band(part, tube, [(0.35, M(a)), (0.7, M(a)), (1.0, M(a))], 0.0080, 0.0040, "alien_cream", taper=0.0)


def web(part):
    """U-shaped crotch between the roots in front of the shell nose."""
    ctrl = [(-TINE_X, 0.0, 0.262), (-TINE_X, 0.0, 0.246), (-0.043, 0.0, 0.226), (-0.020, 0.0, 0.215),
            (0.0, 0.0, 0.213), (0.020, 0.0, 0.215), (0.043, 0.0, 0.226), (TINE_X, 0.0, 0.246), (TINE_X, 0.0, 0.262)]
    pts = catmull(ctrl, 6)
    tube = Tube(pts, [(0.0170, 0.0150)] * len(pts), (0, 1, 0))
    v, f, c = tube.loft(24, lambda u, th: "alien_violet")
    add_colored(part, v, f, c)
    for a in (0.45, -0.45, math.pi / 2 + 0.2, math.pi / 2 - 0.2 + 0.0, math.pi - 0.45, math.pi + 0.45):
        band(part, tube, [(0.0, a), (0.5, a), (1.0, a)], 0.0090, 0.0042, "alien_cream", taper=0.0, steps=10)


def bulb_tube():
    # (z, rx, ry, y centre) along the body from the collar (back) to the nose (front)
    prof = [(0.064, 0.044, 0.046, 0.020), (0.088, 0.051, 0.058, 0.023), (0.116, 0.054, 0.062, 0.024),
            (0.148, 0.053, 0.060, 0.025), (0.176, 0.047, 0.052, 0.027), (0.198, 0.037, 0.040, 0.029),
            (0.212, 0.025, 0.027, 0.031), (0.220, 0.012, 0.013, 0.032), (0.223, 0.0, 0.0, 0.033)]
    pts = catmull([(0.0, y, z) for z, rx, ry, y in prof], 6)
    rad = catmull([(rx, ry, 0.0) for z, rx, ry, y in prof], 6)
    radii = [(max(r.x, 0.0), max(r.y, 0.0)) for r in rad]
    return Tube(pts, radii, (1, 0, 0))


SEAM = math.radians(11)        # where the dome sinks into the violet under-body (right side; left mirrored)
EYE_U, EYE_TH = 0.42, math.radians(24)


def underbody_tube():
    prof = [(0.064, 0.050, 0.044, 0.004), (0.095, 0.066, 0.052, 0.000), (0.135, 0.080, 0.054, -0.004),
            (0.175, 0.079, 0.047, -0.004), (0.200, 0.068, 0.036, -0.002), (0.214, 0.046, 0.025, 0.0),
            (0.222, 0.022, 0.014, 0.0), (0.225, 0.0, 0.0, 0.0)]
    pts = catmull([(0.0, y, z) for z, rx, ry, y in prof], 6)
    rad = catmull([(rx, ry, 0.0) for z, rx, ry, y in prof], 6)
    return Tube(pts, [(max(r.x, 0.0), max(r.y, 0.0)) for r in rad], (1, 0, 0))


def arc_ridges(part, tube, C, radii, th0, th1, width, height, colour):
    """Curves on the tube at distance R from point C (nested shell ridges)."""
    for R in radii:
        path = []
        for k in range(21):
            th = math.radians(th0 + (th1 - th0) * k / 20)
            us = [i / 60 for i in range(61)]
            dist = [(tube.point(u, th) - C).length for u in us]
            i0 = min(range(61), key=lambda i: dist[i])
            if dist[i0] > R or dist[-1] < R:
                continue
            lo, hi = us[i0], 1.0
            for _ in range(30):
                mid = (lo + hi) / 2
                if (tube.point(mid, th) - C).length < R:
                    lo = mid
                else:
                    hi = mid
            path.append((lo, th))
        if len(path) > 4:
            band(part, tube, path, width, height, colour, sink=0.001, taper=0.2, steps=2)


def body_shell(part):
    tube = bulb_tube()

    # warm pearl with a rose shimmer on the flanks
    v, f, c = tube.loft(40, lambda u, th: "alien_pearl" if math.sin(th) > 0.62 else "alien_pearl_rose",
                        pole0=False, pole1=True, pole_ext=0.0)
    add_colored(part, v, f, c)
    under = underbody_tube()
    v, f, c = under.loft(36, lambda u, th: "alien_violet", pole0=False, pole1=True, pole_ext=0.0)
    add_colored(part, v, f, c)
    for side in (1, -1):
        def T(a, s=side):
            return a if s > 0 else math.pi - a
        # seam strap where the dome sinks into the under-body, running forward into the root
        band(part, tube, [(0.02, T(SEAM)), (0.30, T(SEAM)), (0.58, T(SEAM)), (0.78, T(SEAM + 0.10)),
                          (0.93, T(0.45))], 0.0135, 0.0044, "alien_cream", taper=0.06)
        # lower strap along the under-body flank, from the collar to the root bottom
        band(part, under, [(0.02, T(-0.70)), (0.35, T(-0.62)), (0.62, T(-0.50)), (0.80, T(-0.30)),
                           (0.90, T(-0.15))], 0.0130, 0.0042, "alien_cream", taper=0.06)
        # eye gem with its heavy frame on the widest point of the under-body
        p = under.point(EYE_U, T(EYE_TH), -0.0025)
        nrm = under.normal(EYE_U, T(EYE_TH))
        m = place(p, (0, -0.25, 1), nrm)
        out = marquise(0.080, 0.040, 20)
        facet_gem(part, m, out, 0.0130, 0.008)
        rim(part, m, out, "alien_cream", 0.0050, lift=0.0010, grow=1.10)
        # swept tail of the frame from the rear tip of the eye back towards the collar
        band(part, under, [(EYE_U - 0.24, T(EYE_TH + 0.02)), (EYE_U - 0.33, T(EYE_TH + 0.22)),
                           (0.03, T(EYE_TH + 0.48))], 0.0100, 0.0044, "alien_cream", taper=0.25)
        band(part, under, [(EYE_U + 0.22, T(EYE_TH - 0.05)), (EYE_U + 0.30, T(EYE_TH - 0.30)),
                           (EYE_U + 0.36, T(EYE_TH - 0.60))], 0.0090, 0.0040, "alien_cream", taper=0.25)
        # glow sliver on the dome flank towards the collar
        band(part, tube, [(0.05, T(0.75)), (0.13, T(0.62)), (0.21, T(0.55))], 0.0045, 0.0018, "glow_cyan")
        # violet engraving behind the eye and below it
        arcs_on(part, under, 0.14, T(-0.25), (0.008, 0.015), 0, 180, 0.0024, 0.0013, "alien_violet_rib")
        arcs_on(part, under, 0.55, T(-0.75), (0.008, 0.015, 0.022), 90, 270, 0.0024, 0.0013, "alien_violet_rib")
    # nested arc ridges of the shell around the rear top (seen from behind they open forwards)
    arc_ridges(part, tube, Vector((0.0, 0.084, 0.090)), (0.026, 0.042, 0.058, 0.074, 0.090), 20, 160,
               0.0040, 0.0019, "alien_pearl_rib")
    # small crystal on the nose between the roots, pointing forward and up
    m = K.axis_frame(tube.point(0.97, math.pi / 2, -0.004), (0, 0.5, 1))
    part.lathe(m, [(0.0, -0.004), (0.0070, 0.0), (0.0, 0.017)], "gem_cyan", n=4)
    return tube


COLLAR_AXIS = (0, 0.18, 1)


def collar(part):
    for z, r0, r1, w in ((0.084, 0.050, 0.062, 0.0085), (0.064, 0.047, 0.059, 0.0085)):
        m = K.axis_frame((0.0, 0.016, z), COLLAR_AXIS)
        prof = []
        for i in range(10):
            a = math.pi * i / 9
            prof.append((r0 + (r1 - r0) * (0.55 + 0.45 * math.sin(a)), -w + 2 * w * i / 9))
        prof += [(r0, w), (r0, -w)]
        part.lathe(m, prof, "alien_cream", n=48, closed=True)
    m = K.axis_frame((0.0, 0.016, 0.074), COLLAR_AXIS)
    part.lathe(m, [(0.047, -0.004), (0.0540, -0.004), (0.0540, 0.004), (0.047, 0.004)], "glow_cyan", n=48,
               closed=True)
    # pointed tab on top of the collar, over the handle
    tab = [(0.0, -0.034), (0.019, 0.004), (0.012, 0.014), (-0.012, 0.014), (-0.019, 0.004)]
    swap = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    m = Matrix.Translation((0.0, 0.0680, 0.062)) @ K.trs((0, 0, 0), (-16, 0, 0)) @ swap
    part.add(K.geo_prism(tab, -0.0035, 0.0035), m, "alien_cream", 0.0020)


HANDLE = [(0.074, 0.014), (0.040, 0.010), (0.008, 0.002), (-0.024, -0.012), (-0.050, -0.033),
          (-0.072, -0.059), (-0.090, -0.085)]


def handle_tube():
    pts = catmull([(0.0, y, z) for z, y in HANDLE], 8)
    n = len(pts)
    radii = []
    for i in range(n):
        s = i / (n - 1)
        rx = 0.045 - 0.010 * min(1.0, s / 0.5) + 0.002 * max(0.0, (s - 0.75) / 0.25)
        radii.append((rx, rx * 0.92))
    return Tube(pts, radii, (-1, 0, 0))   # theta 0 = -X, 90 = up/outside of the bend, 180 = +X


def handle(part, endring):
    tube = handle_tube()
    v, f, c = tube.loft(40, lambda u, th: "alien_indigo")
    add_colored(part, v, f, c)
    # diagonal ribs across the top and the flanks
    for k in range(5):
        u0 = 0.10 + k * 0.135
        band(part, tube, [(u0, math.radians(165)), (u0 + 0.06, math.radians(125)), (u0 + 0.12, math.radians(75)),
                          (u0 + 0.17, math.radians(35))], 0.0065, 0.0026, "alien_indigo_rib", taper=0.3)
    # cream side straps from the collar down to the cuff
    for a in (-30, 210):
        band(part, tube, [(0.03, math.radians(a)), (0.45, math.radians(a)), (0.86, math.radians(a))], 0.0095,
             0.0034, "alien_cream", taper=0.12)
    # swoosh straps on the upper flanks behind the collar
    for a, d in ((30, 1), (150, -1)):
        band(part, tube, [(0.04, math.radians(a)), (0.16, math.radians(a + d * 20)), (0.30, math.radians(a + d * 48))],
             0.0080, 0.0030, "alien_cream", taper=0.25)
    # end cuff: flared cream sleeve, recessed face with two glowing rings and the end crystal
    c, t, n, b, r = tube.frame(1.0)
    m = K.axis_frame(c, t)
    part.lathe(m, [(0.0330, -0.026), (0.0372, -0.022), (0.0392, -0.010), (0.0398, -0.003), (0.0388, 0.004),
                   (0.0360, 0.006), (0.0350, 0.001), (0.0300, 0.001), (0.0290, 0.004), (0.0235, 0.004),
                   (0.0220, 0.001), (0.0165, 0.001), (0.0155, 0.003), (0.0, 0.003)], "alien_cream", n=40)
    torus(endring, m, 0.0325, 0.0019, "glow_cyan", n=40, z=0.003)
    torus(endring, m, 0.0195, 0.0017, "glow_cyan", n=40, z=0.003)
    part.lathe(m, [(0.0, 0.002), (0.0122, 0.002), (0.0122, 0.006), (0.0066, 0.0135), (0.0, 0.0150)], "gem_cyan",
               n=8)
    part.lathe(m, [(0.0, 0.0135), (0.0068, 0.0133), (0.0, 0.0153)], "gem_cyan_light", n=8)
    # pointed shield on top of the cuff
    for a in (55, 125):
        band(part, tube, [(0.78, math.radians(90)), (0.87, math.radians(a)), (0.97, math.radians(a + (a - 90) * 0.6))],
             0.0100, 0.0036, "alien_cream", taper=0.15)
    return tube


def field(fld, gyro):
    up = K.axis_frame(FIELD, (0, 1, 0))
    for R in (0.011, 0.019, 0.027):
        torus(fld, up, R, 0.0009, "glow_cyan", n=48, k=6)
    fld.lathe(up, [(0.0, -0.019), (0.0042, 0.0), (0.0, 0.019)], "glow_cyan", n=6)
    side = K.axis_frame(FIELD, (1, 0, 0))
    for s in (-1, 1):
        fld.lathe(side, [(0.0, s * 0.0285 - 0.0055), (0.0042, s * 0.0285), (0.0, s * 0.0285 + 0.0055)],
                  "glow_cyan", n=4)
    fld.cyl(side, 0.0006, -0.024, 0.024, "glow_cyan", n=6, bevel=0.0)
    torus(gyro, side, 0.023, 0.0009, "glow_cyan", n=48, k=6)


def wave(part):
    """Sonic cone pulse: three softly rippled hoops opening along +Z, modelled at 1/SEED of their full size
    (full size: 0.20 / 0.29 / 0.40 m in front of the field, cone half angle ~12 degrees like the cut)."""
    for i, d in enumerate((0.20, 0.29, 0.40)):
        R, r = 0.21 * d, 0.0019 - 0.0002 * i
        pts = []
        for k in range(72):
            a = 2 * math.pi * k / 72
            rr = R * (1 + 0.025 * math.sin(10 * a + i))
            pts.append(tuple(FIELD + Vector((rr * math.cos(a), rr * math.sin(a), d)) / SEED))
        part.add(K.geo_sweep(pts, K.circle(r / SEED, 6), caps=False, closed=True), None, "glow_cyan", 0.0)


def build():
    t = K.Tool(NAME, CATEGORY, "Resonanzgabel v3: zwei Zinken mit Resonanzfeld, Perlmutt-Koerper, Hakengriff; "
                               "Pivot = Griff, +Z. Zinke_L/R schwingen gegenphasig um Y, Resonanzfeld pulsiert, "
                               "Feldring dreht um Y, Wellenimpuls oeffnet sich entlang +Z, Endring leuchtet.")
    body = t.part("Gehaeuse")
    body_shell(body)
    roots(body)
    web(body)
    for s in (-1, 1):
        tine_socket(body, s)
    collar(body)
    endring = t.part("Endring", tuple(handle_tube().frame(1.0)[0]))
    handle(body, endring)
    for s, name in ((-1, "L"), (1, "R")):
        z = t.part("Zinke_" + name, (s * TINE_X, 0.0, TINE_PIVOT_Z))
        tine(z, s)
    fld = t.part("Resonanzfeld", tuple(FIELD))
    gyro = t.part("Feldring", tuple(FIELD), parent=fld)
    field(fld, gyro)
    w = t.part("Wellenimpuls", tuple(FIELD))
    wave(w)
    t.build()
    for mat in bpy.data.materials:   # like Unity: back faces are not drawn
        mat.use_backface_culling = True
    animate(t)
    return t


# ------------------------------------------------------------------ preview take (same envelopes as ToolRig)
def shot_weight(t):
    if t < 0:
        return 0.0
    if t < SHOT_RISE:
        return ease(t / SHOT_RISE)
    return ease(1 - (t - SHOT_RISE) / SHOT_FALL)


def animate(t):
    """Idle 0-48 (2 s: tines 4 periods, field 2 periods, gyro ring one turn), Einsatz 48-72 (one use, 1 s)."""
    fps = K.FPS
    idle_end, end = 48, 72
    sub = 24
    acc_t = acc_f = gyro = 0.0
    for f in range(0, end + 1):
        if f > 0:
            for k in range(sub):
                tt = (f - 1 + (k + 0.5) / sub) / fps - idle_end / fps
                w = shot_weight(tt) if f > idle_end else 0.0
                dt = 1 / fps / sub
                acc_t += (TINE_HZ[0] + (TINE_HZ[1] - TINE_HZ[0]) * w) * dt
                acc_f += FIELD_HZ * dt
                gyro += (GYRO_SPEED[0] + (GYRO_SPEED[1] - GYRO_SPEED[0]) * w) * dt
        if f <= idle_end:   # exact loop
            acc_t, acc_f, gyro = TINE_HZ[0] * f / fps, FIELD_HZ * f / fps, GYRO_SPEED[0] * f / fps
        w = shot_weight((f - idle_end) / fps) if f > idle_end else 0.0
        amp = TINE_AMP[0] + (TINE_AMP[1] - TINE_AMP[0]) * w
        swing = amp * math.sin(2 * math.pi * acc_t)
        # the kit's B() is a mirror: key_angle(theta) is AngleAxis(-theta) in Unity, so the take keys -RIG angle
        t.key_angle("Zinke_L", f, (0, 1, 0), -swing)
        t.key_angle("Zinke_R", f, (0, -1, 0), -swing)
        sc = FIELD_SCALE[0] + (FIELD_SCALE[1] - FIELD_SCALE[0]) * w
        sc += (FIELD_PULSE[0] + (FIELD_PULSE[1] - FIELD_PULSE[0]) * w) * math.sin(2 * math.pi * acc_f)
        t.key_scale("Resonanzfeld", f, sc)
        t.key_angle("Feldring", f, (0, 1, 0), -gyro)
        # rest scale 1 = the tiny seed (invisible); the game hides it completely through the rig (idle 0)
        t.key_scale("Wellenimpuls", f, max(1.0, SEED * w))
    t.section("Idle", 0, True)
    t.section("Einsatz", idle_end, False)
    t.end(end)
    t.name_actions("Resonanzgabel")
