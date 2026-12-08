"""r01 Praezisionsroboter (DrillRobot): six-legged walker with a folding drill arm, after Docs/Art/Referenzen/Referenz_Bergbau.png.

Light grey armour over a graphite frame, orange joints, cyan light strips. Right front: the sensor head on its neck, left front:
the mast with the status lamp, in between the slewing ring of the drill arm, behind it two deck fans and the open hopper with
the tailgate (Klappe, hinged at its LOWER edge: a negative turn about x lays it down to the back as a chute).

Unity space, metres, z = working direction, ground = y 0. Joint contract: robot_kit.py.

Numbers the game may need (all rest rotations are identity, so angles below are turns away from the rest pose):
  legs   hip axis (Huefte) -> pitch joint 0.105 m further out -> thigh 0.36 m -> shin 0.575 m -> ankle 0.113 m above the sole
  arm    shoulder -> elbow 0.70 m -> wrist 0.66 m -> tip 0.466 m; the elbow stays above the line shoulder - wrist
         turns about x: Arm0 0..+196 (beyond that it hits the hull), Arm1 0..-128, Kopf within +-60; slew within +-40 when the arm is low
         reach with upright drill: ground z 1.0..1.5, 0.4 m below ground z 1.0..1.1 (drill tilted up to 20 degrees forward: 1.3)
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K
from robot_kit import axis_frame, rounded_path, trs

NAME = "DrillRobot"
CATEGORY = ""
DESCRIPTION = "Praezisionsroboter: sechsbeiniger Laeufer mit faltbarem Bohrarm, Sensorkopf, Trichter mit Klappe. Pivot = Boden."
SIZE = 1.9
CHECK = dict(legs=6, arm=True)

# ------------------------------------------------------------------ dimensions
HIP_Y = 0.550
HIPS = ((0.336, 0.345, 38.0), (0.280, 0.0, 0.0), (0.336, -0.345, -38.0))   # (x, z of the hip axis, splay towards +z in degrees)
COXA, THIGH, SHIN = 0.105, 0.360, 0.575
THIGH_A, SHIN_A = 20.0, -77.0                           # bone directions in the leg plane, degrees above the horizontal

TURRET = Vector((0, 0.900, 0.290))
SHOULDER = Vector((0, 1.080, 0.330))
ARM0, ARM1, HEAD = 0.700, 0.660, 0.466
A0, A1 = 157.0, 2.0                                     # rest directions in the z-y plane, 0 = forward, 90 = up


def zy(angle, length=1.0):
    """Vector in the arm plane: angle 0 = +z, 90 = +y."""
    a = math.radians(angle)
    return Vector((0, math.sin(a) * length, math.cos(a) * length))


ELBOW = SHOULDER + zy(A0, ARM0)
WRIST = ELBOW + zy(A1, ARM1)
TIP = WRIST + Vector((0, 0, HEAD))

NECK = Vector((0.315, 1.045, 0.262))                    # pivot of the sensor head
LAMP = Vector((-0.315, 1.480, 0.262))                   # foot of the status lamp
HATCH = Vector((0, 0.748, -0.520))
AERIAL = Vector((0.380, 0.850, -0.425))
FANS = (Vector((-0.190, 0.886, 0.012)), Vector((0.190, 0.886, 0.012)))


# ------------------------------------------------------------------ drawing helper
def bone_frame(origin, u, v, w):
    m = Matrix((Vector(u), Vector(v), Vector(w))).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


SIDE = bone_frame((0, 0, 0), (0, 0, 1), (0, 1, 0), (1, 0, 0))    # (u, v, w) = (z, y, x)
PLAN = bone_frame((0, 0, 0), (1, 0, 0), (0, 0, 1), (0, 1, 0))    # (u, v, w) = (x, z, y)


def outline(*items, step=30):
    """Convex outline around points (u, v) and circles (u, v, r)."""
    pts = []
    for it in items:
        if len(it) == 3:
            pts += [(it[0] + it[2] * math.cos(math.radians(a)), it[1] + it[2] * math.sin(math.radians(a))) for a in range(0, 360, step)]
        else:
            pts.append(it)
    pts = sorted(set((round(x, 6), round(y, 6)) for x, y in pts))

    def half(seq):
        out = []
        for p in seq:
            while len(out) > 1 and (out[-1][0] - out[-2][0]) * (p[1] - out[-2][1]) - (out[-1][1] - out[-2][1]) * (p[0] - out[-2][0]) <= 1e-9:
                out.pop()
            out.append(p)
        return out[:-1]
    return half(pts) + half(pts[::-1])


def turned(profile, n):
    """Surface of revolution about z WITHOUT end caps: hidden ends cost nothing. r == 0 makes a pole."""
    verts, faces, rings = [], [], []
    for r, z in profile:
        if r <= 1e-7:
            rings.append([len(verts)])
            verts.append((0.0, 0.0, z))
        else:
            rings.append(list(range(len(verts), len(verts) + n)))
            verts += [(r * math.cos(2 * math.pi * (k + 0.5) / n), r * math.sin(2 * math.pi * (k + 0.5) / n), z) for k in range(n)]
    for a, b in zip(rings, rings[1:]):
        for k in range(n):
            j = (k + 1) % n
            if len(a) == 1:
                faces.append((a[0], b[j], b[k]))
            elif len(b) == 1:
                faces.append((a[k], a[j], b[0]))
            else:
                faces.append((a[k], a[j], b[j], b[k]))
    return verts, faces


class Pen:
    """Draws into a part in a local frame, with cheap chamfers. `lv` = lowest level of detail that still shows the shape
    (0 = only close up, 2 = always); without it the size decides."""

    def __init__(self, part, m=None):
        self.p, self.m = part, m if m is not None else Matrix.Identity(4)
        self.turn = self.m.to_3x3()
        self.lod = part.tool.lod

    def at(self, p):
        return self.m @ Vector(p)

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        if self.lod:
            pts = [m @ Vector(v) for v in geo[0]]
            size = max(max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3))
            if self.lod > (lv if lv is not None else 2 if size >= 0.26 else 1 if size >= 0.075 else 0):
                return
            if self.lod == 2 or size < 0.34:
                bevel = 0.0
        self.p.add(geo, m, color, bevel, angle, seg, keep=True)

    def out(self, *items):
        return outline(*items, step=(30, 45, 60)[self.lod])

    def box(self, pos, size, color, rot=(0, 0, 0), bevel=0.005, seg=1, lv=None):
        self.put(K.geo_box(), self.m @ trs(pos, rot, size), color, min(bevel, min(size) * 0.35), 45.0, seg, lv)

    def plate(self, poly, w0, w1, color, bevel=0.005, seg=1, lv=None):
        self.put(K.geo_prism(poly, w0, w1), self.m, color, min(bevel, abs(w1 - w0) * 0.35), 33.0, seg, lv)

    def pair(self, poly, w0, w1, color, bevel=0.005, seg=1, lv=None):
        self.plate(poly, w0, w1, color, bevel, seg, lv)
        self.plate(poly, -w1, -w0, color, bevel, seg, lv)

    def loft(self, sections, color, bevel=0.006, seg=1, angle=20.0, lv=None):
        n = len(sections[0])
        verts = [tuple(p) for s in sections for p in s]
        faces = [tuple(range(n))[::-1], tuple(range((len(sections) - 1) * n, len(sections) * n))]
        for k in range(len(sections) - 1):
            faces += [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for i in range(n)]
        self.put((verts, faces), self.m, color, bevel, angle, seg, lv)

    def lathe(self, c, axis, profile, color, n=20, lv=None):
        self.put(turned(profile, self.p._n(n)), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def tube(self, a, b, r, color, n=14, r1=None, chamfer=0.003, open=0, lv=None):
        """Round bar from a to b; open: bit 1 = end a is hidden, bit 2 = end b is hidden (no face there)."""
        a, b = self.at(a), self.at(b)
        h, r1 = (b - a).length, r if r1 is None else r1
        e = 0.0 if self.lod else min(chamfer, r * 0.3, h * 0.3)
        prof = [(r, 0)] if open & 1 else [(0, 0), (r - e, 0), (r, e)] if e else [(0, 0), (r, 0)]
        prof += [(r1, h)] if open & 2 else [(r1, h - e), (r1 - e, h), (0, h)] if e else [(r1, h), (0, h)]
        self.put(turned(prof, self.p._n(n)), axis_frame(a, b - a), color, lv=lv)

    def ring(self, c, axis, r_in, r_out, z0, z1, color, n=20, chamfer=0.002, lv=None):
        """Open ring (its hole is visible): outer wall, front face, inner wall."""
        e = 0.0 if self.lod else chamfer
        prof = [(r_out, z0), (r_out, z1 - e), (r_out - e, z1), (r_in, z1), (r_in, z0)] if e else [(r_out, z0), (r_out, z1), (r_in, z1), (r_in, z0)]
        self.put(K.geo_lathe_z(prof, self.p._n(n), closed=True), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def band(self, c, axis, r_in, r_out, z0, z1, color, n=20, lv=None):
        """Raised band around a cylinder of radius r_in."""
        e = min(0.003, (z1 - z0) * 0.25)
        self.lathe(c, axis, [(r_in, z0), (r_out, z0 + e), (r_out, z1 - e), (r_in, z1)], color, n, lv)

    def hose(self, points, r=0.010, color="hose", bend=0.06, n=7, lv=1):
        if self.lod <= lv:
            path = rounded_path([tuple(self.at(p)) for p in points], bend, 4 if self.lod == 0 else 1)
            self.p.add(K.geo_sweep(path, K.circle(r, n if self.lod == 0 else 4)), None, color, keep=True)

    bar = hose                                          # bent handles and cage bars: same geometry

    def screw(self, pos, axis, r=0.007, color="iron"):
        if self.lod == 0:
            m = axis_frame(self.at(pos), self.turn @ Vector(axis))
            self.p.add(turned([(r, -0.001), (r * 0.8, r * 0.6), (0, r * 0.6)], 6), m, color)

    def screws(self, c, axis, circle_r, count, r=0.006, color="iron", phase=0.0):
        m = axis_frame(Vector(c), Vector(axis))
        for i in range(count if self.lod == 0 else 0):
            a = phase + 2 * math.pi * i / count
            self.screw(m @ Vector((math.cos(a) * circle_r, math.sin(a) * circle_r, 0)), axis, r, color)

    def cap(self, pos, axis, r, color="graphite", h=0.010, n=16, bolts=5, lv=1):
        """Bearing cap on an outer face: disc, centre nut, bolts."""
        p, ax = Vector(pos), Vector(axis).normalized()
        self.tube(p - ax * 0.002, p + ax * h, r, color, n, open=1, lv=lv)
        self.tube(p + ax * (h - 0.001), p + ax * (h + 0.006), r * 0.36, "iron", 6, chamfer=0, open=1, lv=0)
        self.screws(p + ax * h, ax, r * 0.68, bolts, max(0.004, r * 0.11))

    def drum(self, c, axis, r, width, color="safety", n=20, grooves=0, lv=2):
        """Coloured joint drum centred on c, with running grooves."""
        c, ax = Vector(c), Vector(axis).normalized()
        h, e = width / 2, 0.0 if self.lod else r * 0.09
        prof = [(0, -h), (r - e, -h), (r, -h + e)] if e else [(0, -h), (r, -h)]
        for z in {0: (), 1: (0.0,), 2: (-h * 0.36, h * 0.36)}[grooves if self.lod == 0 else 0]:
            prof += [(r, z - 0.0055), (r - 0.005, z - 0.0030), (r - 0.005, z + 0.0030), (r, z + 0.0055)]
        self.lathe(c, ax, prof + ([(r, h - e), (r - e, h), (0, h)] if e else [(r, h), (0, h)]), color, n, lv)

    def hazard(self, pos, size, count, rot=(0, 0, 0)):
        """Slanted warning stripes on a dark plate (local x-y plane, thickness along z)."""
        w, h, t = size
        f = Pen(self.p, self.m @ trs(pos, rot))
        f.box((0, 0, 0), (w, h, t), "graphite_dark", bevel=0.0015, lv=1)
        step = (w - h * 0.5) / count
        for i in range(count):
            x = -w / 2 + step * (i + 0.28)
            f.plate([(x, -h * 0.44), (x + step * 0.52, -h * 0.44), (x + step * 0.52 + h * 0.5, h * 0.44), (x + h * 0.5, h * 0.44)],
                    t * 0.3, t * 0.5 + 0.0015, "hazard", 0, lv=1)


# ------------------------------------------------------------------ body
def section(widths, heights, z):
    """Cross section of the armour: half widths at the given heights, bottom to top."""
    right = list(zip(widths, heights))
    return [(x, y, z) for x, y in right] + [(-x, y, z) for x, y in right[::-1]]


SHELL = [(0.290, 0.655), (0.346, 0.655), (0.392, 0.712), (0.394, 0.762), (0.328, 0.873), (0.290, 0.873)]
BAND = [(0.300, 0.651), (0.348, 0.651), (0.3965, 0.710), (0.3990, 0.763), (0.331, 0.8775), (0.300, 0.8775)]


def slope_frame(s, z):
    """Frame on the sloped shoulder of the armour: u = +z, v = up the slope, w = outward."""
    up = Vector((-0.066 * s, 0.111, 0)).normalized()
    return bone_frame((s * 0.361, 0.8175, z), (0, 0, 1), up, (s * up.y, abs(up.x), 0))


def body_frame(r, body):
    """Graphite chassis with the hip brackets."""
    b = Pen(body)
    b.plate([(0.190, 0.455), (0.250, 0.505), (0.250, 0.650), (-0.250, 0.650), (-0.250, 0.505), (-0.190, 0.455)], -0.465, 0.465, "graphite", 0.010, lv=2)
    for s in (-1, 1):
        b.box((s * 0.105, 0.455, 0), (0.055, 0.018, 0.80), "graphite_dark", lv=1)
    b.box((0, 0.452, 0.0), (0.12, 0.010, 0.26), "hull_dark", lv=0)
    top = Pen(body, PLAN)
    for s in (-1, 1):
        for x, z, yaw in HIPS:
            poly = [(s * u, v) for u, v in b.out((x, z, 0.074), (0.21, z - 0.092), (0.21, z + 0.092))]
            top.plate(poly, 0.628, 0.652, "graphite", 0.004, lv=1)
            top.plate(poly, 0.449, 0.473, "graphite", 0.004, lv=1)
            b.tube((s * x, 0.450, z), (s * x, 0.441, z), 0.040, "safety", 12, open=1, lv=0)
        for z in (-0.172, 0.172):
            # pump block between the hips, its hoses end at the hip brackets
            b.box((s * 0.262, 0.565, z), (0.060, 0.105, 0.105), "hull_dark", bevel=0.010, lv=1)
            b.box((s * 0.293, 0.580, z), (0.006, 0.040, 0.062), "graphite_dark", bevel=0.002, lv=0)
            b.box((s * 0.297, 0.580, z), (0.004, 0.012, 0.048), "glow_cyan", bevel=0, lv=1)
            for e in (-1, 1):
                b.screw((s * 0.292, 0.532, z + e * 0.036), (s, 0, 0), 0.007)
                b.hose([(s * 0.270, 0.530, z + e * 0.020), (s * 0.275, 0.484, z + e * 0.030), (s * 0.245, 0.490, z + e * 0.100)], 0.010, n=6, lv=0)
    # bumper with warning stripes and two towing eyes, skid plate below
    b.loft([[(0.245, 0.545, 0.450), (0.245, 0.645, 0.450), (-0.245, 0.645, 0.450), (-0.245, 0.545, 0.450)],
            [(0.215, 0.565, 0.545), (0.215, 0.645, 0.545), (-0.215, 0.645, 0.545), (-0.215, 0.565, 0.545)]], "graphite", 0.008)
    b.hazard((0, 0.606, 0.547), (0.300, 0.054, 0.006), 6)
    b.box((0, 0.508, 0.467), (0.260, 0.052, 0.010), "hull_dark", bevel=0.004, lv=1)
    for s in (-1, 1):
        b.screw((s * 0.105, 0.508, 0.472), (0, 0, 1), 0.009)
        b.bar([(s * 0.190, 0.590, 0.535), (s * 0.190, 0.590, 0.582), (s * 0.190, 0.630, 0.582), (s * 0.190, 0.630, 0.535)], 0.0095, "safety", 0.02, lv=0)


def body_armour(r, body):
    b = Pen(body)
    # dark core behind the panel gaps
    b.box((0, 0.752, 0.165), (0.60, 0.205, 0.60), "graphite_dark", bevel=0, lv=2)
    b.box((0, 0.690, -0.300), (0.60, 0.080, 0.36), "graphite_dark", bevel=0, lv=2)
    for s in (-1, 1):
        shell = [(s * x, y) for x, y in SHELL]
        b.plate(shell, 0.166, 0.474, "hull", 0.008, 2, lv=2)
        b.plate(shell, -0.474, -0.142, "hull", 0.008, 2, lv=2)
        # orange bands left and right of the radiator
        band = [(s * x, y) for x, y in BAND]
        b.plate(band, 0.172, 0.202, "safety", 0.003, lv=1)
        b.plate(band, -0.182, -0.152, "safety", 0.003, lv=1)
        # radiator: upright fins in the gap over the middle leg
        b.plate([(s * x, y) for x, y in [(0.290, 0.660), (0.325, 0.660), (0.356, 0.715), (0.358, 0.756), (0.312, 0.866), (0.290, 0.866)]], -0.135, 0.160, "graphite_dark", 0, lv=2)
        fin = [(s * x, y) for x, y in [(0.300, 0.664), (0.344, 0.664), (0.388, 0.714), (0.390, 0.758), (0.333, 0.861), (0.300, 0.861)]]
        count = {0: 8, 1: 5, 2: 0}[r.lod]
        for i in range(count):
            z = -0.112 + 0.248 * i / (count - 1)
            b.plate(fin, z - 0.0065, z + 0.0065, "hull_dark", 0.0025 if r.lod == 0 else 0)
        # light strips on the upright flank, in a dark recess
        for z, w in ((0.345, 0.205), (-0.325, 0.235)):
            b.box((s * 0.3925, 0.737, z), (0.007, 0.030, w), "graphite_dark", bevel=0.002, lv=0)
            b.box((s * 0.3960, 0.737, z), (0.005, 0.015, w - 0.020), "glow_cyan", bevel=0, lv=2)
        # maintenance flap on the front shoulder: hinges, latch, screws
        f = Pen(body, slope_frame(s, 0.394))
        f.box((0, 0.0, 0.001), (0.142, 0.100, 0.006), "graphite_dark", bevel=0, lv=0)
        f.box((0, 0.0, 0.004), (0.130, 0.088, 0.009), "hull_shade", bevel=0.003, lv=1)
        for e in (-1, 1):
            f.tube((e * 0.040 - 0.014, 0.046, 0.008), (e * 0.040 + 0.014, 0.046, 0.008), 0.006, "graphite", 6, chamfer=0)
            f.screw((e * 0.052, -0.030, 0.0085), (0, 0, 1), 0.0055)
        f.box((0, -0.026, 0.011), (0.042, 0.016, 0.010), "safety", bevel=0.003, lv=0)
        # grab handle and vent slots on the rear shoulder
        f = Pen(body, slope_frame(s, -0.290))
        f.bar([(-0.080, -0.026, -0.005), (-0.080, -0.026, 0.036), (0.080, -0.026, 0.036), (0.080, -0.026, -0.005)], 0.0090, "safety", 0.022)
        for i in range(4):
            f.box((-0.054 + i * 0.036, 0.026, 0.0015), (0.022, 0.038, 0.006), "graphite_dark", bevel=0)
    # nose: chamfered block with headlights, light strip and grille, inspection panel on the slope
    b.loft([section((0.340, 0.388, 0.390, 0.322), (0.658, 0.712, 0.760, 0.870), 0.484),
            section((0.255, 0.296, 0.298, 0.250), (0.674, 0.712, 0.752, 0.822), 0.556)], "hull", 0.008, 2, lv=2)
    b.box((0, 0.747, 0.557), (0.470, 0.100, 0.008), "graphite_dark", bevel=0.003, lv=2)
    for s in (-1, 1):
        c = Vector((s * 0.172, 0.749, 0.556))
        b.tube(c, c + Vector((0, 0, 0.024)), 0.048, "graphite", 18, open=1, lv=1)
        b.ring(c, (0, 0, 1), 0.036, 0.051, 0.016, 0.036, "safety", 18, lv=1)
        b.lathe(c, (0, 0, 1), [(0.037, 0.024), (0.034, 0.033), (0.018, 0.0375), (0, 0.0385)], "glow_amber", 14, lv=2)
        b.box((s * 0.342, 0.738, 0.5205), (0.010, 0.044, 0.078), "safety", (0, -s * 52.0, 0), 0.004, lv=1)
        b.box((s * 0.190, 0.847, 0.5205), (0.060, 0.007, 0.056), "safety", (33.7, 0, 0), 0.002, lv=1)
    b.box((0, 0.846, 0.5200), (0.250, 0.008, 0.060), "hull_shade", (33.7, 0, 0), 0.003, lv=1)
    for s in (-1, 1):
        b.screw((s * 0.108, 0.8500, 0.5225), (0, 0.072, 0.048), 0.007)
    b.box((0, 0.777, 0.562), (0.165, 0.020, 0.010), "graphite", bevel=0.003, lv=0)
    b.box((0, 0.777, 0.566), (0.145, 0.010, 0.008), "glow_cyan", bevel=0, lv=1)
    for i in range(3):
        b.box((0, 0.749 - i * 0.017, 0.563), (0.150 - i * 0.02, 0.009, 0.010), "hull_dark", bevel=0.002, lv=0)
    # deck plates with gaps between them
    top = Pen(body, PLAN)
    top.plate([(-0.282, 0.112), (0.282, 0.112), (0.282, 0.440), (0.215, 0.474), (-0.215, 0.474), (-0.282, 0.440)], 0.850, 0.875, "hull", 0.006, lv=2)
    top.plate([(-0.282, -0.124), (0.282, -0.124), (0.282, 0.101), (-0.282, 0.101)], 0.846, 0.871, "hull_shade", 0.006, lv=2)
    for s in (-1, 1):
        b.screw((s * 0.235, 0.875, 0.135), (0, 1, 0), 0.008)
        b.screw((s * 0.235, 0.875, 0.432), (0, 1, 0), 0.008)
    # tail block below the hopper: exhausts, tail lights, towing hook
    b.loft([section((0.340, 0.386, 0.386), (0.658, 0.712, 0.735), -0.484), section((0.262, 0.300, 0.300), (0.668, 0.704, 0.724), -0.542)], "hull", 0.007, lv=2)
    for s in (-1, 1):
        b.box((s * 0.195, 0.698, -0.543), (0.130, 0.034, 0.006), "graphite_dark", bevel=0.002, lv=0)
        b.box((s * 0.195, 0.698, -0.546), (0.110, 0.015, 0.006), "glow_amber", bevel=0, lv=2)
        b.tube((s * 0.130, 0.590, -0.450), (s * 0.130, 0.590, -0.505), 0.034, "hull_dark", 14, open=3, lv=1)
        b.ring((s * 0.130, 0.590, -0.505), (0, 0, -1), 0.024, 0.037, -0.004, 0.020, "graphite_dark", 14, lv=1)
        b.tube((s * 0.130, 0.590, -0.500), (s * 0.130, 0.590, -0.508), 0.027, "vent", 10, chamfer=0, open=1, lv=0)
    b.box((0, 0.575, -0.480), (0.090, 0.070, 0.040), "safety", bevel=0.008, lv=1)
    b.bar([(-0.022, 0.575, -0.495), (-0.022, 0.575, -0.540), (0.022, 0.575, -0.540), (0.022, 0.575, -0.495)], 0.009, "iron", 0.02, lv=0)


def body_top(r, body):
    """Slewing ring seat, deck fans, neck of the sensor head, lamp mast, aerial bracket."""
    b = Pen(body)
    c = Vector((TURRET.x, 0, TURRET.z))
    b.tube(c + Vector((0, 0.868, 0)), c + Vector((0, 0.893, 0)), 0.186, "graphite", 30, open=1, lv=1)
    b.screws(c + Vector((0, 0.893, 0)), (0, 1, 0), 0.1775, 14, 0.0062)
    for f in FANS:
        b.ring((f.x, 0.866, f.z), (0, 1, 0), 0.074, 0.088, 0, 0.038, "graphite", 22, 0.003, lv=1)
        b.tube((f.x, 0.866, f.z), (f.x, 0.8735, f.z), 0.076 if r.lod < 2 else 0.086, "vent", 14, chamfer=0, open=1, lv=2)
        for a in (0, 60, 120):
            d = Vector((math.cos(math.radians(a)), 0, math.sin(math.radians(a)))) * 0.080
            o = Vector((f.x, 0.902, f.z))
            b.tube(o - d, o + d, 0.0038, "iron", 5, open=3, lv=0)
        b.band((f.x, 0, f.z), (0, 1, 0), 0.036, 0.042, 0.899, 0.906, "iron", 14, lv=0)
    # supply box between the fans; its hoses run to the fixed ring of the arm
    b.box((0, 0.888, -0.045), (0.130, 0.040, 0.090), "hull", bevel=0.008, lv=1)
    b.box((0, 0.909, -0.052), (0.070, 0.005, 0.040), "safety", bevel=0.002, lv=0)
    for s in (-1, 1):
        b.hose([(s * 0.040, 0.888, -0.005), (s * 0.052, 0.886, 0.050), (s * 0.052, 0.882, 0.118)], 0.011, lv=0)
    # neck: foot on the shoulder of the armour, rubber bellows
    n = NECK
    b.box((n.x - 0.004, 0.858, n.z), (0.112, 0.060, 0.106), "graphite", bevel=0.012, lv=1)
    b.tube((n.x, 0.884, n.z), (n.x, 0.908, n.z), 0.048, "safety", 16, open=1, lv=1)
    prof, folds = [(0.034, 0.0)], 5
    for i in range(folds):
        z = 0.112 * (i + 0.5) / folds
        prof += [(0.041, z - 0.004), (0.041, z + 0.004), (0.031, z + 0.056 / folds)]
    b.lathe((n.x, 0.902, n.z), (0, 1, 0), prof if r.lod == 0 else [(0.039, -0.020), (0.036, 0.150)], "hose", 14, lv=2)
    b.tube((n.x, 1.008, n.z), (n.x, 1.022, n.z), 0.043, "graphite", 14, lv=0)
    b.hose([(n.x - 0.030, 0.882, n.z - 0.045), (n.x - 0.016, 0.950, n.z - 0.074), (n.x - 0.006, 1.014, n.z - 0.034)], 0.006, lv=0)
    # lamp mast: orange socket, clamp with a cable box, caged lamp on top
    m = LAMP
    b.box((m.x + 0.004, 0.858, m.z), (0.112, 0.060, 0.106), "graphite", bevel=0.012, lv=1)
    b.tube((m.x, 0.884, m.z), (m.x, 0.908, m.z), 0.048, "safety", 16, open=1, lv=1)
    b.tube((m.x, 0.905 if r.lod < 2 else 0.850, m.z), (m.x, 1.130, m.z), 0.029, "graphite", 14, 0.025, open=1, lv=2)
    b.tube((m.x, 1.110, m.z), (m.x, 1.140, m.z), 0.033, "safety", 14, lv=1)
    b.tube((m.x, 1.135, m.z), (m.x, m.y - 0.028 if r.lod < 2 else m.y + 0.004, m.z), 0.0180, "hull_dark", 12, open=3, lv=2)
    b.box((m.x, 1.015, m.z - 0.036), (0.062, 0.096, 0.044), "hull", bevel=0.007, lv=1)
    b.box((m.x, 1.030, m.z - 0.0585), (0.034, 0.012, 0.004), "glow_cyan", bevel=0, lv=0)
    b.hose([(m.x, 1.058, m.z - 0.040), (m.x, 1.110, m.z - 0.044), (m.x, 1.200, m.z - 0.026), (m.x, 1.260, m.z - 0.014)], 0.0065, lv=0)
    b.tube((m.x, m.y - 0.040, m.z), (m.x, m.y, m.z), 0.030, "graphite", 14, 0.056, lv=1)
    b.tube((m.x, m.y + 0.118, m.z), (m.x, m.y + 0.136, m.z), 0.058, "graphite", 14, 0.042, lv=1)
    b.tube((m.x, m.y + 0.135, m.z), (m.x, m.y + 0.147, m.z), 0.018, "safety", 8, open=1, lv=0)
    for i in range(4):
        a = math.radians(45 + 90 * i)
        d = Vector((math.cos(a), 0, math.sin(a)))
        b.bar([m + d * 0.050 + Vector((0, -0.004, 0)), m + d * 0.064 + Vector((0, 0.026, 0)), m + d * 0.064 + Vector((0, 0.094, 0)),
               m + d * 0.051 + Vector((0, 0.124, 0))], 0.0050, "graphite", 0.012, 5, lv=1)
    # aerial bracket on the right rear shoulder
    a = AERIAL
    b.box((a.x - 0.006, a.y - 0.050, a.z), (0.046, 0.070, 0.052), "graphite", bevel=0.007, lv=1)
    b.tube((a.x, a.y - 0.020, a.z), (a.x, a.y - 0.004, a.z), 0.019, "safety", 12, open=1, lv=0)


def hopper(r, body):
    b = Pen(body)
    side = Pen(body, SIDE)
    z0, z1 = -0.512, -0.134
    for s in (-1, 1):
        b.plate([(s * x, y) for x, y in [(0.262, 0.728), (0.287, 0.728), (0.287, 0.868), (0.331, 1.022), (0.308, 1.022), (0.262, 0.872)]],
                z0, z1, "hull_dark", 0.003, lv=2)
        # rear posts left and right of the tailgate
        x = sorted((s * 0.216, s * 0.300))
        side.plate([(-0.494, 0.728), (-0.514, 0.728), (-0.514, 0.868), (-0.541, 1.022), (-0.518, 1.022), (-0.494, 0.872)], x[0], x[1], "hull", 0.003, lv=2)
        for z in (-0.440, -0.325, -0.210):
            b.plate([(s * x, y) for x, y in [(0.285, 0.860), (0.306, 0.872), (0.347, 1.018), (0.326, 1.018)]], z - 0.012, z + 0.012, "hull", 0.004, lv=1)
        b.box((s * 0.150, 0.946, -0.116), (0.020, 0.140, 0.018), "hull_dark", (9.5, 0, 0), 0.004, lv=1)
    side.plate([(-0.158, 0.728), (-0.136, 0.728), (-0.136, 0.868), (-0.110, 1.022), (-0.133, 1.022), (-0.158, 0.872)], -0.300, 0.300, "hull", 0.003, lv=2)
    # sloped floor towards the tailgate
    side.plate([(-0.150, 0.728), (-0.150, 0.852), (-0.500, 0.742), (-0.500, 0.728)], -0.264, 0.264, "iron", 0, lv=2)
    # orange rim frame with dark corner castings
    for s in (-1, 1):
        b.box((s * 0.327, 1.031, -0.324), (0.040, 0.030, 0.452), "safety", bevel=0.007, lv=2)
    b.box((0, 1.031, -0.114), (0.654, 0.030, 0.036), "safety", bevel=0.007, lv=2)
    b.box((0, 1.031, -0.534), (0.654, 0.030, 0.036), "safety", bevel=0.007, lv=2)
    for sx in (-1, 1):
        for z in (-0.114, -0.534):
            b.box((sx * 0.327, 1.031, z), (0.058, 0.044, 0.058), "graphite", bevel=0.008, lv=1)
            b.screw((sx * 0.327, 1.053, z), (0, 1, 0), 0.010)
    # grille
    for i in range(5):
        b.tube(((i - 2) * 0.104, 1.028, -0.522), ((i - 2) * 0.104, 1.028, -0.126), 0.0090, "iron", 7, open=3, lv=1)
    for z in (-0.240, -0.400):
        b.tube((-0.312, 1.020, z), (0.312, 1.020, z), 0.0090, "iron", 7, open=3, lv=1)
    for s in (-1, 1):       # hinge lugs of the tailgate
        for e in (-1, 1):
            b.box((s * 0.130 + e * 0.040, HATCH.y - 0.004, HATCH.z - 0.006), (0.014, 0.034, 0.044), "graphite", bevel=0.004, lv=0)


def tailgate(r, part):
    """Chute-like tailgate, leans back like the hopper walls; frame with its origin at the hinge."""
    f = Pen(part, trs(HATCH, (-5.5, 0, 0)))
    f.tube((-0.200, 0, 0), (0.200, 0, 0), 0.0125, "iron", 9, lv=0)
    f.box((0, 0.134, -0.006), (0.418, 0.252, 0.018), "safety", bevel=0.005, lv=2)
    for s in (-1, 1):
        f.box((s * 0.188, 0.134, -0.018), (0.030, 0.246, 0.018), "graphite", bevel=0.004, lv=1)
        f.box((s * 0.130, 0.026, -0.018), (0.046, 0.050, 0.014), "graphite", bevel=0.004, lv=0)
        f.screw((s * 0.130, 0.036, -0.025), (0, 0, -1), 0.008)
        f.box((s * 0.188, 0.246, -0.030), (0.022, 0.026, 0.014), "safety_dark", bevel=0.003, lv=0)
    f.hazard((0, 0.092, -0.0165), (0.318, 0.058, 0.006), 6, (0, 180, 0))
    f.box((0, 0.180, -0.0165), (0.240, 0.060, 0.008), "safety_dark", bevel=0.003, lv=1)
    f.bar([(-0.070, 0.180, -0.016), (-0.070, 0.180, -0.050), (0.070, 0.180, -0.050), (0.070, 0.180, -0.016)], 0.0085, "graphite", 0.016)


def fan(r, part, c):
    f = Pen(part, trs(c))
    f.tube((0, -0.010, 0), (0, 0.011, 0), 0.023, "safety", 12, open=1, lv=1)
    for i in range(6):
        Pen(part, trs(c, (0, 60 * i, 0)) @ trs((0, 0, 0.044), (0, 0, 28))).box((0, 0, 0), (0.030, 0.0035, 0.052), "hull_dark", bevel=0, lv=1)


def sensor_head(r, part):
    """Friendly face: two big lenses below a hood, round ears. Frame with its origin at the neck joint."""
    f = Pen(part, trs(NECK))
    f.lathe((0, -0.026, 0), (0, 1, 0), [(0, 0), (0.022, 0.004), (0.034, 0.018), (0.036, 0.030), (0.030, 0.048)], "graphite", 14, lv=0)

    def sec(w, h, z, y=0.092, c=0.30):
        k = h * c
        return [(w / 2, y - h / 2 + k, z), (w / 2, y + h / 2 - k, z), (w / 2 - k, y + h / 2, z), (-w / 2 + k, y + h / 2, z),
                (-w / 2, y + h / 2 - k, z), (-w / 2, y - h / 2 + k, z), (-w / 2 + k, y - h / 2, z), (w / 2 - k, y - h / 2, z)]
    shell = [sec(0.140, 0.092, -0.104), sec(0.196, 0.136, -0.074), sec(0.214, 0.146, 0.052), sec(0.200, 0.132, 0.072)]
    f.loft(shell if r.lod < 2 else [sec(0.180, 0.120, -0.100), sec(0.206, 0.138, 0.072)], "hull", 0.006, lv=2)
    f.loft([sec(0.184, 0.116, 0.070), sec(0.178, 0.110, 0.078)], "graphite_dark", 0, lv=2)
    for s in (-1, 1):
        c = Vector((s * 0.0455, 0.090, 0.076))
        f.ring(c, (0, 0, 1), 0.032, 0.0415, -0.004, 0.030, "graphite", 18, 0.003, lv=1)
        f.lathe(c, (0, 0, 1), [(0.0335, 0.002), (0.0330, 0.016), (0.027, 0.0225), (0.016, 0.0265), (0, 0.028)] if r.lod == 0 else [(0.036, 0.0), (0.030, 0.022), (0, 0.026)],
                "glow_cyan", 16, lv=2)
        f.lathe(c, (0, 0, 1), [(0.0170, 0.0240), (0.0165, 0.0285), (0.0125, 0.0285), (0.0120, 0.0250)], "glass", 14, lv=0)
        # ears: orange drums with a dark cap
        f.drum((s * 0.112, 0.092, -0.012), (1, 0, 0), 0.038, 0.030, n=16, lv=1)
        f.cap((s * 0.127, 0.092, -0.012), (s, 0, 0), 0.024, n=12, h=0.006, bolts=0, lv=0)
    # hood: roof plate with a lip, side blinkers, orange brow
    side = Pen(part, trs(NECK) @ SIDE)
    side.plate([(-0.070, 0.158), (-0.060, 0.176), (0.040, 0.184), (0.128, 0.164), (0.128, 0.150), (0.070, 0.158)], -0.112, 0.112, "hull", 0.005, 2, lv=2)
    side.pair([(0.030, 0.160), (0.120, 0.155), (0.092, 0.112), (0.056, 0.090), (0.030, 0.100)], 0.100, 0.110, "hull_shade", 0.003, lv=1)
    f.box((0, 0.1565, 0.130), (0.196, 0.015, 0.008), "safety", bevel=0.003, lv=2)
    side.plate([(-0.040, 0.176), (-0.034, 0.188), (0.030, 0.1935), (0.044, 0.184)], -0.034, 0.034, "safety", 0.003, lv=1)
    # chin, back vents, little aerial
    f.box((0, 0.034, 0.066), (0.070, 0.012, 0.014), "graphite", bevel=0.003, lv=0)
    for i in range(3):
        f.box((0, 0.072 + i * 0.020, -0.104), (0.084, 0.009, 0.006), "graphite_dark", bevel=0, lv=0)
    f.tube((-0.070, 0.160, -0.052), (-0.070, 0.238, -0.052), 0.0042, "graphite", 6, open=3, lv=0)
    f.tube((-0.070, 0.234, -0.052), (-0.070, 0.252, -0.052), 0.0085, "safety", 8, lv=0)


# ------------------------------------------------------------------ legs
def leg_plane(i):
    """Side, outward direction, forward-facing normal, hip axis and frame (outward, up, normal) of leg i."""
    x, z, yaw = HIPS[i // 2]
    s = -1 if i % 2 == 0 else 1
    a = math.radians(yaw)
    d = Vector((s * math.cos(a), 0, math.sin(a)))
    n = Vector((-s * math.sin(a), 0, math.cos(a)))
    axis = Vector((s * x, 0, z))
    return s, d, n, axis, bone_frame(axis, d, (0, 1, 0), n)


def plane_dir(angle):
    a = math.radians(angle)
    return Vector((math.cos(a), math.sin(a), 0))


HIP_L = Vector((COXA, HIP_Y, 0))
KNEE_L = HIP_L + plane_dir(THIGH_A) * THIGH
ANKLE_L = KNEE_L + plane_dir(SHIN_A) * SHIN


def bone(frame, origin, angle):
    u = plane_dir(angle)
    return frame @ bone_frame(origin, u, (-u.y, u.x, 0), (0, 0, 1))


def leg(r, body, i):
    s, d, n, axis, L = leg_plane(i)
    lod = r.lod
    hip = r.part(f"Huefte{i}", tuple(L @ Vector((0, HIP_Y, 0))), body)
    thigh = r.part(f"Oberschenkel{i}", tuple(L @ HIP_L), hip)
    shin = r.part(f"Unterschenkel{i}", tuple(L @ KNEE_L), thigh)
    foot = r.part(f"Fuss{i}", tuple(L @ ANKLE_L), shin)

    # hip: upright spindle between the brackets and a yoke around the pitch joint
    h = Pen(hip, L)
    h.tube((0, 0.474, 0), (0, 0.627, 0), 0.040, "iron", 10, open=3, lv=0)
    h.tube((0, 0.474, 0), (0, 0.489, 0), 0.062, "safety", 14, open=1, lv=0)
    h.tube((0, 0.626, 0), (0, 0.611, 0), 0.062, "safety", 14, open=1, lv=1)
    h.pair(h.out((COXA, HIP_Y, 0.052), (0.0, 0.497), (0.0, 0.603), (0.030, 0.492), (0.030, 0.608)) if lod < 2
           else [(0.0, 0.500), (0.140, 0.510), (0.155, 0.550), (0.140, 0.590), (0.0, 0.600)], 0.067, 0.086, "graphite", 0.004, lv=2)
    h.box((0.012, HIP_Y, 0), (0.030, 0.098, 0.150), "graphite", bevel=0.006, lv=1)
    for e in (-1, 1):
        h.cap((COXA, HIP_Y, e * 0.086), (0, 0, e), 0.040, "safety", 0.011, 14, 4)

    # thigh: orange drum, armoured beam, hydraulic below, fork around the knee
    t = Pen(thigh, bone(L, HIP_L, THIGH_A))
    t.drum((0, 0, 0), (0, 0, 1), 0.063, 0.128, n=18)
    t.plate([(0.030, -0.036), (0.030, 0.036), (0.300, 0.034), (0.300, -0.030)], -0.036, 0.036, "graphite", 0.004, lv=2)
    t.plate([(0.078, 0.004), (0.074, 0.032), (0.150, 0.074), (0.236, 0.074), (0.282, 0.046), (0.286, 0.004)], -0.061, 0.061, "hull", 0.007, lv=2)
    t.plate([(0.153, -0.002), (0.153, 0.0780), (0.177, 0.0780), (0.177, -0.002)], -0.0640, 0.0640, "safety", 0.003, lv=1)
    for e in (-1, 1):
        t.box((0.223, 0.036, e * 0.0610), (0.076, 0.034, 0.005), "graphite_dark", bevel=0, lv=0)
        t.box((0.223, 0.036, e * 0.0630), (0.060, 0.015, 0.004), "glow_cyan", bevel=0, lv=1)
        t.screw((0.112, 0.026, e * 0.061), (0, 0, e), 0.0080)
    t.pair(t.out((THIGH, 0, 0.056), (0.235, -0.026), (0.235, 0.014), (0.262, 0.036)) if lod < 2
           else [(0.240, -0.026), (0.360, -0.050), (0.414, 0.0), (0.360, 0.050), (0.240, 0.026)], 0.0625, 0.0805, "graphite", 0.004, lv=1)
    t.box((0.246, -0.012, 0), (0.030, 0.040, 0.134), "graphite", bevel=0.005, lv=0)
    for e in (-1, 1):
        t.cap((THIGH, 0, e * 0.0805), (0, 0, e), 0.043, "hull", 0.010, 16, 5)
    t.box((0.084, -0.048, 0), (0.026, 0.038, 0.044), "graphite_dark", bevel=0.004, lv=0)
    t.box((0.262, -0.046, 0), (0.024, 0.040, 0.036), "graphite_dark", bevel=0.004, lv=0)
    t.tube((0.080, -0.061, 0), (0.192, -0.061, 0), 0.0215, "safety_dark", 12, open=2, lv=1)
    t.tube((0.182, -0.061, 0), (0.198, -0.061, 0), 0.0245, "graphite", 12, lv=0)
    t.tube((0.196, -0.061, 0), (0.262, -0.061, 0), 0.0115, "chrome", 8, open=3, lv=1)

    # shin: big knee drum with a pad, armoured sleeve, chrome piston, ankle fork
    k = Pen(shin, bone(L, KNEE_L, SHIN_A))
    k.drum((0, 0, 0), (0, 0, 1), 0.084, 0.118, n=20, grooves=1)
    arc = [(math.cos(math.radians(a)), math.sin(math.radians(a))) for a in range(52, 173, (20, 40, 60)[lod])]
    k.plate([(c * 0.109, q * 0.109) for c, q in arc] + [(c * 0.088, q * 0.088) for c, q in arc[::-1]], -0.048, 0.048, "hull", 0.005, lv=1)
    k.plate([(0.050, -0.034), (0.050, 0.032), (0.330, 0.028), (0.330, -0.028)], -0.039, 0.039, "graphite", 0.004, lv=1)
    k.plate([(0.088, -0.012), (0.074, 0.056), (0.104, 0.073), (0.262, 0.061), (0.316, 0.036), (0.322, -0.012)], -0.056, 0.056, "hull", 0.008, 2, lv=2)
    k.plate([(0.232, -0.016), (0.232, 0.0680), (0.258, 0.0655), (0.258, -0.016)], -0.0595, 0.0595, "safety", 0.003, lv=1)
    k.box((0.164, 0.0695, 0), (0.092, 0.006, 0.052), "graphite_dark", (0, 0, -4.4), 0, lv=0)
    k.box((0.164, 0.0720, 0), (0.074, 0.005, 0.017), "glow_cyan", (0, 0, -4.4), 0, lv=1)
    for e in (-1, 1):
        k.box((0.160, 0.022, e * 0.0560), (0.100, 0.040, 0.006), "hull_shade", bevel=0.002, lv=0)
        k.screw((0.124, 0.022, e * 0.059), (0, 0, e), 0.0065)
        k.screw((0.196, 0.022, e * 0.059), (0, 0, e), 0.0065)
    k.tube((0.318, 0, 0), (0.354, 0, 0), 0.048, "safety", 16, lv=1)
    k.tube((0.352, 0, 0), (0.366, 0, 0), 0.037, "graphite", 14, open=1, lv=0)
    k.tube((0.340 if lod < 2 else 0.300, 0, 0), (0.500 if lod < 2 else 0.560, 0, 0), 0.0270 if lod < 2 else 0.033, "chrome", 14, open=3, lv=2)
    k.tube((0.470, 0, 0), (0.536, 0, 0), 0.040, "graphite", 14, 0.033, lv=1)
    # damper beside the piston, held at the sleeve and at the lower collar
    k.box((0.306, -0.042, 0), (0.030, 0.040, 0.030), "graphite_dark", bevel=0.004, lv=0)
    k.box((0.496, -0.040, 0), (0.026, 0.040, 0.026), "graphite_dark", bevel=0.004, lv=0)
    k.tube((0.300, -0.055, 0), (0.410, -0.055, 0), 0.0145, "graphite_dark", 9, lv=0)
    k.tube((0.408, -0.055, 0), (0.500, -0.055, 0), 0.0080, "chrome", 7, open=3, lv=0)
    k.hose([(0.130, -0.030, -0.026 * s), (0.180, -0.084, -0.026 * s), (0.240, -0.084, -0.026 * s), (0.286, -0.028, -0.026 * s)], 0.0090, bend=0.04, n=6, lv=0)
    k.pair(k.out((SHIN, 0, 0.032), (0.520, -0.028), (0.520, 0.028)), 0.029, 0.043, "graphite", 0.003, lv=1)
    for e in (-1, 1):
        k.cap((SHIN, 0, e * 0.043), (0, 0, e), 0.022, "safety", 0.007, 12, 0, lv=0)

    # foot: ankle drum, round pad with a rubber sole, three claws
    a = ANKLE_L
    f = Pen(foot, L @ Matrix.Translation((a.x, 0, 0)))
    f.drum((0, a.y, 0), (0, 0, 1), 0.036, 0.056, n=14, lv=1)
    f.lathe((0, 0, 0), (0, 1, 0), [(0, 0.098), (0.026, 0.096), (0.031, 0.077), (0.058, 0.067), (0.075, 0.044), (0.075, 0.020), (0.030, 0.020)] if lod < 2
            else [(0, 0.120), (0.034, 0.100), (0.086, 0.040), (0.086, 0.0)], "graphite", 16, lv=2)
    f.band((0, 0, 0), (0, 1, 0), 0.074, 0.0795, 0.034, 0.046, "safety", 16, lv=0)
    f.tube((0, 0.022, 0), (0, 0.004, 0), 0.066, "hose", 12, open=1, lv=0)
    for c in (0, 120, 240):
        q = Pen(foot, f.m @ trs((0, 0, 0), (0, c, 0)))
        q.plate([(0.040, 0.070), (0.052, 0.077), (0.081, 0.058), (0.094, 0.020), (0.090, 0.0), (0.070, 0.0), (0.060, 0.026), (0.040, 0.034)], -0.019, 0.019, "hull", 0.004, lv=1)
        q.plate([(0.073, 0.025), (0.0965, 0.025), (0.0945, 0.0), (0.067, 0.0)], -0.0215, 0.0215, "iron", 0.002, lv=0)


# ------------------------------------------------------------------ drill arm
PIN0 = Vector((0, 0.970, 0.330))                        # lower bolt of Zylinder0 on the turret
ROD0 = (0.255, 0.030)                                   # its rod on Arm0 (u along the bone, v across)
PIN1 = (0.330, 0.038)                                   # lower bolt of Zylinder1 on Arm0
ROD1 = (-0.094, 0.026)                                  # its rod on the horn of Arm1
CYL0_X, CYL1_X = 0.131, 0.106                           # twin cylinders left and right of the arm


def arm_bone(origin, angle):
    return bone_frame(origin, zy(angle), zy(angle + 90), (1, 0, 0))


F0, F1 = arm_bone(SHOULDER, A0), arm_bone(ELBOW, A1)
P0, Q0 = PIN0, F0 @ Vector((*ROD0, 0))
P1, Q1 = F0 @ Vector((*PIN1, 0)), F1 @ Vector((*ROD1, 0))


def truss(f, upper, lower, w_out, diagonals, color="safety"):
    """Open boom: two chords left and right of a dark web, orange diagonals in between (u, v) like the reference digger."""
    f.pair(upper, w_out - 0.020, w_out, "hull", 0.005, lv=2)
    f.pair(lower, w_out - 0.020, w_out, "hull", 0.005, lv=2)
    for (u0, v0), (u1, v1) in diagonals:
        a, b = Vector((u0, v0, 0)), Vector((u1, v1, 0))
        side = Vector((-(b - a).y, (b - a).x, 0)).normalized() * 0.0090
        f.pair([tuple((a - side)[:2]), tuple((b - side)[:2]), tuple((b + side)[:2]), tuple((a + side)[:2])], w_out - 0.018, w_out - 0.004, color, 0.003, lv=1)


def cylinder(part, a, b, x, length, r, color="hull_dark"):
    """Twin hydraulic cylinder from its bolt a towards b."""
    d = (b - a).normalized()
    f = Pen(part)
    for s in (-1, 1):
        o = Vector((s * x, 0, 0))
        f.drum(a + o, (1, 0, 0), r * 0.98, r * 1.5, "graphite", 12, lv=1)
        f.tube(a + o + d * r * 0.6, a + o + d * length, r, color, 14, open=1, lv=2)
        f.tube(a + o + d * (length - 0.020), a + o + d * (length + 0.004), r * 1.16, "safety", 14, lv=1)
        f.band(a + o, d, r, r * 1.12, r, r + 0.016, "graphite", 12, lv=0)
        up = d.cross(Vector((1, 0, 0)))
        f.tube(a + o + d * (length * 0.35) + up * r * 1.05, a + o + d * (length * 0.86) + up * r * 1.05, 0.0045, "hose", 5, lv=0)


def rod(part, a, b, x, length, r):
    """Twin rod with its eye at the bolt b, running back towards a."""
    d = (a - b).normalized()
    f = Pen(part)
    for s in (-1, 1):
        o = Vector((s * x, 0, 0))
        f.drum(b + o, (1, 0, 0), r * 1.75, r * 2.6, "graphite", 12, lv=1)
        f.tube(b + o, b + o + d * length, r, "chrome", 10, open=1, lv=2)


def arm(r, body):
    lod = r.lod
    turret = r.part("Drehkranz", tuple(TURRET), body)
    upper = r.part("Arm0", tuple(SHOULDER), turret)
    fore = r.part("Arm1", tuple(ELBOW), upper)
    head = r.part("Kopf", tuple(WRIST), fore)
    drill = r.part("Bohrkopf", tuple(WRIST + Vector((0, 0, 0.270))), head)

    # turret: orange ring, turntable, two cheeks around the shoulder
    t = Pen(turret)
    c = Vector((TURRET.x, 0, TURRET.z))
    t.tube(c + Vector((0, 0.894, 0)), c + Vector((0, 0.922, 0)), 0.170, "safety", 30, open=1, lv=2)
    t.tube(c + Vector((0, 0.921, 0)), c + Vector((0, 0.940, 0)), 0.160, "graphite", 30, open=1, lv=1)
    for i in range(18 if lod == 0 else 0):
        a = 2 * math.pi * i / 18
        e = Vector((math.cos(a), 0, math.sin(a)))
        t.p.add(K.geo_box(), axis_frame(c + e * 0.170 + Vector((0, 0.908, 0)), e) @ trs((0, 0, 0), (0, 0, 0), (0.020, 0.016, 0.006)), "safety_dark")
    q = Pen(turret, SIDE)
    cheek = q.out((SHOULDER.z, SHOULDER.y, 0.064), (0.190, 0.938), (0.418, 0.938), (0.190, 0.968), (0.418, 0.962))
    q.pair(cheek, 0.082, 0.102, "hull", 0.006, lv=2)
    q.pair([(0.192, 0.938), (0.414, 0.938), (0.408, 0.956), (0.396, 0.964), (0.212, 0.964), (0.200, 0.956)], 0.098, 0.1075, "graphite", 0.003, lv=0)
    for s in (-1, 1):
        t.ring((s * 0.102, SHOULDER.y, SHOULDER.z), (s, 0, 0), 0.034, 0.056, -0.002, 0.0035, "safety", 18, 0.0015, lv=1)
        t.screws((s * 0.1055, SHOULDER.y, SHOULDER.z), (s, 0, 0), 0.045, 6, 0.005)
        t.tube((s * 0.095, PIN0.y, PIN0.z), (s * 0.154, PIN0.y, PIN0.z), 0.0150, "iron", 10, open=1, lv=0)
        for z in (0.212, 0.392):
            t.screw((s * 0.1075, 0.952, z), (s, 0, 0), 0.0065)
        t.box((s * 0.1060, 0.990, 0.264), (0.014, 0.032, 0.030), "graphite", bevel=0.003, lv=0)
    # valve block behind the shoulder, hoses to both cheeks
    t.box((0, 0.964, 0.196), (0.120, 0.052, 0.060), "graphite", bevel=0.007, lv=1)
    t.box((0, 0.993, 0.196), (0.060, 0.010, 0.036), "safety", bevel=0.003, lv=0)
    for s in (-1, 1):
        t.hose([(s * 0.040, 0.968, 0.170), (s * 0.050, 0.966, 0.138), (s * 0.124, 0.960, 0.180), (s * 0.108, 0.985, 0.256)], 0.0085, bend=0.05, lv=0)

    # Arm0: root drum, open boom, elbow drum
    f = Pen(upper, F0)
    f.drum((0, 0, 0), (0, 0, 1), 0.060, 0.158, n=22, grooves=2)
    f.plate([(0.0, -0.046), (0.100, -0.044), (0.180, -0.032), (0.600, -0.018), (0.630, 0.004), (0.630, 0.062), (0.566, 0.092), (0.210, 0.092), (0.110, 0.060), (0.0, 0.046)],
            -0.036, 0.036, "graphite", 0.004, lv=2)
    f.plate([(0.0, -0.050), (0.110, -0.048), (0.172, -0.036), (0.196, 0.030), (0.176, 0.086), (0.110, 0.064), (0.0, 0.050)], -0.058, 0.058, "hull", 0.007, 2, lv=2)
    truss(f, [(0.168, -0.037), (0.606, -0.0225), (0.606, 0.004), (0.180, -0.009)], [(0.170, 0.066), (0.574, 0.068), (0.556, 0.097), (0.206, 0.097)],
          0.058, [((0.196, 0.066), (0.258, -0.004)), ((0.258, -0.004), (0.320, 0.066)), ((0.375, 0.066), (0.425, 0.000)), ((0.425, 0.000), (0.478, 0.066)), ((0.478, 0.066), (0.530, 0.002))])
    f.plate([(0.520, -0.026), (0.600, -0.024), (0.640, 0.006), (0.636, 0.062), (0.566, 0.097), (0.540, 0.097)], -0.0575, 0.0575, "hull", 0.006, 2, lv=1)
    f.plate([(0.548, -0.0285), (0.572, -0.0280), (0.572, 0.0985), (0.548, 0.1000)], -0.0590, 0.0590, "safety", 0.002, lv=1)
    f.plate(f.out((ARM0, 0, 0.058), (0.600, -0.010), (0.600, 0.056)), -0.046, 0.046, "graphite", 0.004, lv=1)
    f.drum((ARM0, 0, 0), (0, 0, 1), 0.078, 0.108, n=22, grooves=1)
    for e in (-1, 1):
        f.tube((*ROD0, e * 0.052), (*ROD0, e * 0.082), 0.030, "graphite", 12, open=1, lv=1)
        f.tube((*PIN1, e * 0.052), (*PIN1, e * 0.076), 0.030, "graphite", 12, open=1, lv=1)
        f.tube((*ROD0, e * 0.080), (*ROD0, e * 0.152), 0.0170, "iron", 10, open=1, lv=0)
        f.tube((*PIN1, e * 0.074), (*PIN1, e * 0.127), 0.0160, "iron", 10, open=1, lv=0)
        f.screw((0.120, 0.008, e * 0.058), (0, 0, e), 0.008)
        f.screw((0.606, 0.040, e * 0.0575), (0, 0, e), 0.007)
        f.hose([(0.120, 0.060, e * 0.020), (0.150, 0.120, e * 0.020), (0.585, 0.120, e * 0.020), (0.612, 0.062, e * 0.020)], 0.0100, bend=0.05, lv=1 if e > 0 else 0)
    f.box((0.385, 0.099, 0), (0.200, 0.010, 0.050), "hull_dark", bevel=0.003, lv=0)
    for u in (0.310, 0.460):
        f.box((u, 0.116, 0), (0.016, 0.032, 0.068), "graphite", bevel=0.004, lv=0)

    # Arm1: cheeks with the horns of the cylinder, armoured box boom, wrist fork
    g = Pen(fore, F1)
    g.pair(g.out((0, 0, 0.066), (*ROD1, 0.026), (0.205, -0.010), (0.205, 0.082), (0.120, 0.088)), 0.0585, 0.0785, "hull", 0.006, lv=2)
    for e in (-1, 1):
        g.ring((0, 0, e * 0.0785), (0, 0, e), 0.030, 0.050, -0.002, 0.0035, "safety", 18, 0.0015, lv=1)
        g.screws((0, 0, e * 0.0820), (0, 0, e), 0.040, 6, 0.005)
        g.tube((*ROD1, e * 0.072), (*ROD1, e * 0.124), 0.0130, "iron", 10, open=1, lv=0)
    g.plate([(0.098, -0.008), (0.200, -0.016), (0.500, -0.026), (0.592, -0.036), (0.592, 0.040), (0.520, 0.054), (0.300, 0.084), (0.112, 0.088)], -0.056, 0.056, "graphite", 0.004, lv=2)
    g.plate([(0.214, -0.020), (0.392, -0.026), (0.392, 0.076), (0.300, 0.089), (0.214, 0.090)], -0.0610, 0.0610, "hull", 0.008, 2, lv=2)
    g.plate([(0.404, -0.026), (0.590, -0.041), (0.590, 0.044), (0.520, 0.059), (0.404, 0.0750)], -0.0610, 0.0610, "hull", 0.008, 2, lv=2)
    g.plate([(0.424, -0.0315), (0.452, -0.0335), (0.452, 0.0725), (0.424, 0.0765)], -0.0640, 0.0640, "safety", 0.003, lv=1)
    for e in (-1, 1):
        g.box((0.304, 0.030, e * 0.0610), (0.138, 0.054, 0.006), "graphite_dark", bevel=0.002, lv=0)
        g.box((0.304, 0.042, e * 0.0640), (0.116, 0.015, 0.005), "glow_cyan", bevel=0, lv=1)
        for j in range(4):
            g.box((0.256 + j * 0.032, 0.018, e * 0.0640), (0.020, 0.014, 0.005), "hull_dark", bevel=0, lv=0)
        g.hazard((0.500, 0.010, e * 0.0610), (0.078, 0.052, 0.005), 3, (0, 0 if e > 0 else 180, 0))
    g.hose([(0.130, 0.080, 0), (0.170, 0.122, 0), (0.480, 0.108, 0), (0.575, 0.084, 0), (0.588, 0.034, 0)], 0.0110, bend=0.05, lv=1)
    for u, v in ((0.262, 0.104), (0.400, 0.096)):
        g.box((u, v, 0), (0.018, 0.038, 0.038), "graphite", bevel=0.004, lv=0)
    g.pair(g.out((ARM1, 0, 0.050), (0.556, -0.036), (0.556, 0.040)), 0.0530, 0.0715, "graphite", 0.004, lv=2)
    for e in (-1, 1):
        g.cap((ARM1, 0, e * 0.0715), (0, 0, e), 0.038, "hull", 0.009, 16, 5)

    drill_head(r, head)
    drill_bit(r, drill)
    r.anchor("Spitze", tuple(TIP), head)

    # hydraulics: both lie beside the boom, so they pass the joints in every position
    z0 = r.part("Zylinder0", tuple(P0), turret)
    s0 = r.part("Stange0", tuple(Q0), upper)
    z1 = r.part("Zylinder1", tuple(P1), upper)
    s1 = r.part("Stange1", tuple(Q1), fore)
    cylinder(z0, P0, Q0, CYL0_X, 0.190, 0.0250)
    rod(s0, P0, Q0, CYL0_X, 0.188, 0.0130)
    cylinder(z1, P1, Q1, CYL1_X, 0.245, 0.0225)
    rod(s1, P1, Q1, CYL1_X, 0.245, 0.0120)


def drill_head(r, part):
    """Wrist drum, neck, motor housing with ribs, work lights, rubber dust collar. Frame with its origin at the wrist, axis z."""
    f = Pen(part, trs(WRIST))
    o, z = (0, 0, 0), (0, 0, 1)
    f.drum(o, (1, 0, 0), 0.062, 0.102, n=20, grooves=1)
    f.box((0, 0, 0.070), (0.092, 0.086, 0.070), "graphite", bevel=0.008, lv=2)
    f.lathe(o, z, [(0.030, 0.088), (0.064, 0.090), (0.082, 0.106), (0.084, 0.110), (0.084, 0.228)] if r.lod < 2 else [(0.030, 0.088), (0.084, 0.108), (0.092, 0.240)], "hull", 22, lv=2)
    f.band(o, z, 0.084, 0.0895, 0.116, 0.138, "safety", 22, lv=1)
    for i in range(4):
        f.band(o, z, 0.083, 0.0905, 0.151 + i * 0.0165, 0.160 + i * 0.0165, "hull_dark", 22, lv=0)
    f.tube((0, 0, 0.240), (0, 0, 0.220), 0.110, "graphite", 24, open=1, lv=1)
    f.screws((0, 0, 0.220), (0, 0, -1), 0.100, 8, 0.0060)
    # dust collar: folded rubber skirt around the base of the drill
    out = [(0.103, 0.238), (0.115, 0.244), (0.111, 0.252), (0.127, 0.260), (0.123, 0.268), (0.139, 0.278), (0.142, 0.292)]
    f.lathe(o, z, out + [(0.131, 0.292), (0.120, 0.258), (0.056, 0.248)] if r.lod == 0 else [out[0], out[6], (0.131, 0.292), (0.056, 0.248)], "hose", 24, lv=2)
    f.ring(o, z, 0.131, 0.1455, 0.284, 0.298, "safety", 24, 0.002, lv=1)
    # gearbox on top with the work light, two hydraulic motors at the sides
    f.box((0, 0.100, 0.150), (0.086, 0.048, 0.106), "hull", bevel=0.008, lv=2)
    f.box((0, 0.126, 0.150), (0.052, 0.008, 0.070), "graphite_dark", bevel=0.002, lv=0)
    f.box((0, 0.136, 0.206), (0.118, 0.050, 0.038), "graphite", bevel=0.007, lv=1)
    for s in (-1, 1):
        f.tube((s * 0.029, 0.136, 0.220), (s * 0.029, 0.136, 0.2305), 0.0205, "glow_amber", 12, open=1, lv=1)
        f.tube((s * 0.098, -0.012, 0.118), (s * 0.098, -0.012, 0.208), 0.0260, "graphite", 12, lv=1)
        f.band((s * 0.098, -0.012, 0), z, 0.026, 0.0285, 0.142, 0.160, "safety", 12, lv=0)
        f.hose([(s * 0.098, -0.012, 0.122), (s * 0.098, -0.010, 0.068), (s * 0.044, 0.0, 0.066)], 0.0090, bend=0.03, lv=0)
    f.hose([(0, 0.100, 0.104), (0, 0.100, 0.064), (0, 0.040, 0.062)], 0.0100, bend=0.03, lv=0)


def drill_bit(r, part):
    """Tri-cone bit: three stepped cone rollers with chisel teeth between orange bearing legs, spinning about z. Origin at the wrist."""
    f = Pen(part, trs(WRIST))
    o, z = (0, 0, 0), (0, 0, 1)
    f.tube((0, 0, 0.240), (0, 0, 0.284), 0.052, "chrome", 14, open=3, lv=0)
    f.lathe(o, z, [(0.050, 0.268), (0.090, 0.268), (0.097, 0.275), (0.097, 0.298), (0.080, 0.312), (0.030, 0.400), (0, 0.410)], "graphite", 22, lv=2)
    f.band(o, z, 0.096, 0.1015, 0.280, 0.293, "iron", 22, lv=0)

    def tooth(m, size):
        """Chisel tooth: four-sided, wide across the cutting direction."""
        w, t = size * 0.40, size * 0.30
        v = [(-w, -t, -size * 0.2), (w, -t, -size * 0.2), (w, t, -size * 0.2), (-w, t, -size * 0.2),
             (-w * 0.62, -t * 0.22, size), (w * 0.62, -t * 0.22, size), (w * 0.62, t * 0.22, size), (-w * 0.62, t * 0.22, size)]
        f.p.add((v, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7)]), m, "tooth", keep=True)

    for k in range(3):
        # bearing leg between two rollers
        g = 2 * math.pi * (k + 0.5) / 3 + math.pi / 2
        eg = Vector((math.cos(g), math.sin(g), 0))
        tang = Vector((-eg.y, eg.x, 0))
        leg_pen = Pen(part, f.m @ bone_frame(eg * 0.066 + Vector((0, 0, 0.318)), tang, eg, z))
        leg_pen.loft([[(-0.028, -0.030, -0.026), (0.028, -0.030, -0.026), (0.022, 0.032, -0.026), (-0.022, 0.032, -0.026)],
                      [(-0.016, -0.034, 0.044), (0.016, -0.034, 0.044), (0.012, -0.004, 0.044), (-0.012, -0.004, 0.044)]], "safety", 0.004, lv=1)
        for j in (-1, 1) if r.lod == 0 else ():
            tooth(f.m @ axis_frame(eg * 0.094 + tang * 0.013 * j + Vector((0, 0, 0.312)), eg + Vector((0, 0, 0.45))), 0.022)
        # roller
        a = 2 * math.pi * k / 3 + math.pi / 2
        e = Vector((math.cos(a), math.sin(a), 0))
        c0, c1 = e * 0.052 + Vector((0, 0, 0.304)), e * 0.008 + Vector((0, 0, 0.452))
        m = f.m @ axis_frame(c0, (c1 - c0))
        prof = [(0.038, 0.0), (0.050, 0.008), (0.050, 0.032), (0.0425, 0.038), (0.0405, 0.064), (0.0325, 0.070), (0.0295, 0.094), (0.0210, 0.100), (0.0170, 0.122), (0, 0.134)]
        f.p.add(turned(prof if r.lod == 0 else [prof[0], prof[2], prof[5], prof[9]], f.p._n(14)), m, "iron", keep=True)
        rows = ((0.020, 0.0490, 8, 0.0270), (0.051, 0.0405, 7, 0.0240), (0.082, 0.0300, 5, 0.0215), (0.110, 0.0180, 3, 0.0180))
        for h, rad, count, size in (rows, ((0.026, 0.0450, 5, 0.0340), (0.074, 0.0300, 4, 0.0280)), ())[r.lod]:
            for j in range(count):
                b = 2 * math.pi * (j + 0.25 * k + (0.5 if count % 2 else 0.0)) / count
                tooth(m @ axis_frame(Vector((math.cos(b) * rad, math.sin(b) * rad, h)), (math.cos(b), math.sin(b), 0.32)), size)
        if r.lod == 0:
            tooth(m @ Matrix.Translation((0, 0, 0.128)), 0.018)
    centre = K.B(WRIST + Vector((0, 0, 0.268)))         # drawn at 1 : 1.12, the bit fills the dust collar
    for v in part.bm.verts:
        v.co = centre + (v.co - centre) * 1.12


# ------------------------------------------------------------------ the robot
def build(r):
    body = r.part("Rumpf", (0, 0.655, 0))
    body_frame(r, body)
    body_armour(r, body)
    body_top(r, body)
    hopper(r, body)
    tailgate(r, r.part("Klappe", tuple(HATCH), body))
    r.anchor("Auswurf", (0, 0.700, -0.740), body)
    for i, c in enumerate(FANS):
        fan(r, r.part(f"Luefter{i}", tuple(c), body), c)
    sensor_head(r, r.part("Sensorkopf", tuple(NECK), body))
    lamp = Pen(r.part("Statusleuchte", tuple(LAMP), body), trs(LAMP))
    lamp.lathe((0, 0, 0), (0, 1, 0), [(0.046, -0.002), (0.046, 0.078), (0.038, 0.102), (0.020, 0.114), (0, 0.116)], "lamp", 18, lv=2)
    aerial = Pen(r.part("Antenne0", tuple(AERIAL), body), trs(AERIAL))
    aerial.tube((0, -0.008, 0), (0, 0.070, 0), 0.0125, "graphite", 10, 0.0085, open=1, lv=1)
    aerial.tube((0, 0.060, 0), (0, 1.010, 0), 0.0058, "graphite_dark", 6, 0.0036, open=3, lv=2)
    aerial.tube((0, 0.985, 0), (0, 1.035, 0), 0.0110, "safety", 10, lv=1)
    for i in range(6):
        leg(r, body, i)
    arm(r, body)


# ------------------------------------------------------------------ preview poses
def signed(a, b):
    """Angle from a to b in the arm plane, degrees (0 = +z, 90 = +y)."""
    return math.degrees(math.atan2(b.y, b.z) - math.atan2(a.y, a.z))


def wrap(a):
    return (a + 180.0) % 360.0 - 180.0


def turn_zy(v, a):
    c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
    return Vector((0, v.y * c + v.z * s, v.z * c - v.y * s))


def arm_pose(tip_y, tip_z, drill=-90.0, slew=0.0):
    """Joint turns that put the tip at (tip_y, tip_z) in front of the turret with the drill pointing along `drill` degrees."""
    wrist = Vector((0, tip_y, tip_z)) - zy(drill, HEAD)
    v = wrist - SHOULDER
    d = min(v.length, ARM0 + ARM1 - 1e-4)
    a0 = math.degrees(math.atan2(v.y, v.z)) + math.degrees(math.acos((ARM0 ** 2 + d * d - ARM1 ** 2) / (2 * ARM0 * d)))
    elbow = SHOULDER + zy(a0, ARM0)
    a1 = math.degrees(math.atan2((wrist - elbow).y, (wrist - elbow).z))
    t0 = a0 - A0                       # turns in the plane sense (z -> y), Unity pitch about x is the opposite sign
    t1 = wrap(a1 - A1 - t0)
    t2 = wrap(drill - t0 - t1)
    q0 = SHOULDER + turn_zy(Q0 - SHOULDER, t0)
    q1 = ELBOW + turn_zy(Q1 - ELBOW, t1)                  # in the frame of Arm0
    c0 = wrap(signed(Q0 - P0, q0 - P0))
    c1 = wrap(signed(Q1 - P1, q1 - P1))
    x = (1, 0, 0)
    return {"Drehkranz": ((0, 1, 0), slew), "Arm0": (x, -t0), "Arm1": (x, -t1), "Kopf": (x, -t2),
            "Zylinder0": (x, -c0), "Stange0": (x, -(c0 - t0)), "Zylinder1": (x, -c1), "Stange1": (x, -(c1 - t1))}


def leg_pose(i, move=(0, 0, 0)):
    """Joint turns that move the ankle of leg i by `move` (metres, body space); the sole stays level."""
    s, d, n, axis, L = leg_plane(i)
    goal = L @ ANKLE_L + Vector(move)
    flat = Vector((goal.x - axis.x, 0, goal.z - axis.z))
    yaw = math.degrees(math.atan2(flat.x, flat.z) - math.atan2(d.x, d.z))
    x, y = flat.length - COXA, goal.y - HIP_Y
    dist = min(math.hypot(x, y), THIGH + SHIN - 1e-4)
    a = math.degrees(math.atan2(y, x) + math.acos((THIGH ** 2 + dist ** 2 - SHIN ** 2) / (2 * THIGH * dist)))
    knee = plane_dir(a) * THIGH
    b = math.degrees(math.atan2(y - knee.y, x - knee.x))
    t0 = a - THIGH_A
    t1 = b - SHIN_A - t0
    pitch = tuple(d.cross(Vector((0, 1, 0))))             # + lifts the bone in the (outward, up) plane
    return {f"Huefte{i}": ((0, 1, 0), wrap(yaw)), f"Oberschenkel{i}": (pitch, t0), f"Unterschenkel{i}": (pitch, t1), f"Fuss{i}": (pitch, -t0 - t1)}


def legs_pose(moves):
    out = {}
    for i, m in moves.items():
        out.update(leg_pose(i, m))
    return out


POSES = {
    "arbeit": {**arm_pose(0.0, 1.28), "Sensorkopf": ((1, 0, 0), 18.0)},
    "schritt": {**legs_pose({0: (0, 0.20, 0.14), 3: (0, 0.22, 0.12), 4: (0, 0.18, 0.12), 1: (0, 0, -0.12), 2: (0, 0, -0.12), 5: (0, 0, -0.12)}),
                "Sensorkopf": ((0, 1, 0), 30.0)},
    "tief": {**arm_pose(-0.40, 1.15, slew=20.0), "Klappe": ((1, 0, 0), -100.0)},
}
