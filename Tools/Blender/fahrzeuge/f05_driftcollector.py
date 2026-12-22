"""f05 drift collector (AlienVehicle_DriftCollector): a manta-shaped hover glider of alien make in the colours of the hover bike.

Petrol back with light armour, pearl belly, aubergine membranes, orange joints, cyan bioluminescent veins. The wide wings carry
four hover gondolas (ball joint above, ducted rotor), the wing tips flex. At the front an oval collecting maw with six lip
petals and a turning vortex in its throat, two rolled cephalic fins beside it and two four-segment gatherer tentacles below.
A crystal core turns in a bone cage in front of the rider, a collector ring turns under the belly. Four landing legs fold
out while parked. Stage parts: Seitenspeicher (1), Heckspeicher (2), Sammelkrone with Kronenrad (3), Grossspeicher (4).

Unity space, metres, z = driving direction, ground = y 0. Conventions: fahrzeug_kit.py. The game spawns hover vehicles
unscaled (VehicleBay.Show: ModelLibrary.Spawn, not SpawnFitted); the footprint of the spec box (4.4 x 3.6 m) is used for
assembly zones and the mount reach, so the model keeps exactly that footprint. Ridden, the model origin is the rider centre
- 1.05 m and the first-person eye is at (0, 1.85, 0); the saddle is placed so that a SEATED rider of 1.8 m has his eyes there.
"""
import math

from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

from fahrzeug_kit import (K, X, Y, Z, Hull, Pen, add_faces, add_open, axis_frame, ball, bone_frame, circle, fan, hexc, limb,  # noqa: F401
                          monotone, patch, sector, shell, smooth, trs, turned)

NAME = "AlienVehicle_DriftCollector"
CATEGORY = "AlienTech"
DESCRIPTION = ("Schwebe-Sammler: Manta-Gleiter mit Sammelmaul (sechs Lippenblaetter, Wirbel), Fuehlern, zwei Greiftentakeln, "
               "vier Schwebegondeln, Kristallkern, Sammelring und Landestuetzen. Pivot = Boden.")
SIZE = 4.4
# x and z: footprint of the spec box (VehicleBay: 4.4 x 0.9 x 3.6 m, not fitted); y: height of the old model (0.955 m).
# The old model measured 4.6 x 0.955 x 4.9 m because of its 1.6 m tail spike.
OLD_SIZE = (4.4, 0.955, 3.6)
AO_REACH = 0.30
PARTS = ("Ring", "Wirbel", "Kern", "Lenker", "Schwebekissen0", "Schwebekissen1", "Schwebekissen2", "Schwebekissen3",
         "Gondel0", "Gondel1", "Gondel2", "Gondel3", "Fuehler_L", "Fuehler_R", "Fluegelspitze_L", "Fluegelspitze_R",
         "Seitenspeicher", "Heckspeicher", "Sammelkrone", "Kronenrad", "Grossspeicher")
ANCHORS = ("Sitzpunkt", "Augpunkt", "Hand_L", "Hand_R", "Fuss_L", "Fuss_R", "Sammelpunkt", "Strahlpunkt",
           "Schwebepunkt0", "Schwebepunkt1", "Schwebepunkt2", "Schwebepunkt3")

K.PALETTE.update({
    "pearl": (hexc("#E7E3F0"), K.PAINTED),
    "pearl_shade": (hexc("#C6BFD8"), K.PAINTED),
    "bone": (hexc("#EBDDC2"), K.PAINTED),
    "membrane": (hexc("#7B62B3"), K.PAINTED),
    "glow_ice": (hexc("#A6F7FF"), K.CRYSTAL),
})


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


def lod(r):
    return r.lod


# ------------------------------------------------------------------ dimensions
MOUTH = Vector((0, 0.600, 1.395))                        # centre of the lip plane
MA, MB = 0.390, 0.215                                    # half axes of the lip centre line
CORE = Vector((0, 0.985, 0.700))                         # crystal core in its cage
HEAD = Vector((0, 1.035, 0.400))                         # steering column top
GRIP = Vector((0.315, 1.150, 0.300))                     # right grip centre
SEAT_POINT = Vector((0, 1.102, -0.260))
FOOT = Vector((0.585, 0.800, -0.020))                    # right foot rest
PODS = [Vector((-1.180, 0.255, 0.300)), Vector((1.180, 0.255, 0.300)), Vector((-0.920, 0.255, -0.780)), Vector((0.920, 0.255, -0.780))]
BALL_UP = 0.165                                          # gondola ball joint above the duct centre
LEGS = [("VL", Vector((-0.625, 0.500, 0.040)), 1), ("VR", Vector((0.625, 0.500, 0.040)), 1),
        ("HL", Vector((-0.625, 0.500, -0.980)), -1), ("HR", Vector((0.625, 0.500, -0.980)), -1)]
LEG_LEN = 0.500
TENTACLE = [Vector((0.530, 0.505, 1.000)), Vector((0.560, 0.375, 1.075)), Vector((0.580, 0.290, 1.190)), Vector((0.580, 0.272, 1.330)),
            Vector((0.560, 0.315, 1.445))]                # right side: root, three joints, tip
FIN = Vector((0.495, 0.640, 1.285))                      # root of the right cephalic fin
RING = Vector((0, 0.300, 0.560))                         # collector ring under the belly
TAIL = [Vector((0, 0.628, -1.560)), Vector((0, 0.622, -1.668)), Vector((0, 0.616, -1.772))]
TAIL_END = -1.880
SPLIT = 1.565                                            # hinge of the wing tips
SPLIT_GAP = 0.0015                                       # half the gap between the two wing pieces, below the seam rib

BODY = Hull([                                            # z, top, waist, bottom, half width, exponents
    (1.255, 0.860, 0.610, 0.395, 0.400, 2.2, 2.2), (1.100, 0.925, 0.620, 0.378, 0.500, 2.3, 2.3), (0.850, 0.972, 0.640, 0.370, 0.560, 2.4, 2.5),
    (0.550, 0.995, 0.655, 0.370, 0.580, 2.5, 2.6), (0.250, 0.990, 0.665, 0.375, 0.570, 2.5, 2.6), (-0.100, 0.972, 0.670, 0.385, 0.540, 2.5, 2.6),
    (-0.450, 0.952, 0.665, 0.400, 0.500, 2.5, 2.5), (-0.800, 0.922, 0.655, 0.420, 0.440, 2.4, 2.4), (-1.150, 0.848, 0.640, 0.455, 0.340, 2.3, 2.3),
    (-1.420, 0.760, 0.628, 0.510, 0.220, 2.2, 2.2), (-1.585, 0.690, 0.622, 0.560, 0.105, 2.0, 2.0)])
SEAT = Hull([
    (0.030, 1.070, 1.030, 0.945, 0.075, 2.2, 2.5), (-0.020, 1.092, 1.038, 0.940, 0.130, 2.3, 2.5), (-0.120, 1.098, 1.032, 0.935, 0.165, 2.6, 3),
    (-0.260, 1.098, 1.028, 0.930, 0.188, 2.8, 3), (-0.400, 1.108, 1.032, 0.925, 0.198, 2.9, 3), (-0.520, 1.145, 1.048, 0.920, 0.188, 2.8, 3),
    (-0.610, 1.180, 1.068, 0.918, 0.162, 2.6, 3), (-0.660, 1.186, 1.088, 0.922, 0.128, 2.4, 3)])


# ------------------------------------------------------------------ wing
def foil(t):
    """Symmetric section, 1 at its thickest (30 % of the chord)."""
    t = min(max(t, 0.0), 1.0)
    return 10 * (0.2969 * math.sqrt(t) - 0.1260 * t - 0.3516 * t * t + 0.2843 * t ** 3 - 0.1015 * t ** 4)


class Wing:
    """Manta wing over |x|: leading and trailing edge (z), mean line height and half thickness, all monotone curves."""

    def __init__(self, le, te, mid, half):
        self.le, self.te, self.mid, self.th = monotone(le), monotone(te), monotone(mid), monotone(half)

    def chord(self, x):
        x = abs(x)
        a, b = self.le(x)[0], self.te(x)[0]
        if a - b < 0.03:
            m = (a + b) / 2
            a, b = m + 0.015, m - 0.015
        return a, b

    def z(self, x, t):
        a, b = self.chord(x)
        return a - (a - b) * t

    def point(self, x, t, side):
        a, b = self.chord(x)
        y = self.mid(abs(x))[0] + 0.028 * min(1.0, (a - b) / 1.6) * math.sin(math.pi * t) + side * max(0.0022, self.th(abs(x))[0] * foil(t))
        return Vector((x, y, a - (a - b) * t))

    def surface(self, x, z, side):
        a, b = self.chord(x)
        p = self.point(x, min(1.0, max(0.0, (a - z) / (a - b))), side)
        p.z = z
        return p


WING = Wing([(0.40, 1.150), (0.80, 1.030), (1.20, 0.800), (1.60, 0.440), (1.90, 0.120), (2.10, -0.140), (2.20, -0.290)],
            [(0.40, -1.300), (0.80, -1.160), (1.20, -0.930), (1.60, -0.680), (1.90, -0.500), (2.10, -0.390), (2.20, -0.320)],
            [(0.40, 0.655), (1.00, 0.668), (1.60, 0.640), (2.00, 0.600), (2.20, 0.565)],
            [(0.40, 0.120), (1.00, 0.080), (1.60, 0.046), (2.00, 0.026), (2.20, 0.010)])


class Sheet(Hull):
    """Upper (side 1) or lower (-1) wing skin as a Hull, so the kit's skins and frames work on it:
    z = world z, a = -100 x (upper) or 100 x (lower), which makes the Hull normal point away from the wing."""

    def __init__(self, wing, side):
        self.w, self.side = wing, side
        self.z0, self.z1 = -3.0, 3.0

    def raw(self, z, a):
        return self.w.surface(-a / 100 if self.side > 0 else a / 100, z, self.side)

    def a(self, x):
        return -100 * x if self.side > 0 else 100 * x


UP, DOWN = Sheet(WING, 1), Sheet(WING, -1)


def wing_mesh(part, x0, x1, nx, nt, color, cap=(True, True)):
    """Closed wing piece between |x| = x0 and x1 (sign of x0 = side); color(x, t, side) per face."""
    share = (1.0, 0.5, 0.3)[part.tool.lod]
    nx, nt = max(2, int(round(nx * share))), max(5, int(round(nt * share)))
    ts = sorted(set([round(0.5 - 0.5 * math.cos(math.pi * i / nt), 5) for i in range(nt + 1)] + [0.11, 0.86]))
    ts = [t for t in ts if t in (0.11, 0.86) or min(abs(t - 0.11), abs(t - 0.86)) > 0.03]        # no needle strips beside the colour seams
    n = len(ts) - 1
    verts, faces, colors, rings = [], [], [], []
    for i in range(nx + 1):
        x = x0 + (x1 - x0) * i / nx
        ring = [len(verts)]
        verts.append(tuple(WING.point(x, 0.0, 1)))
        for t in ts[1:]:
            ring.append(len(verts))
            verts.append(tuple(WING.point(x, t, 1)))
        for t in reversed(ts[1:]):
            ring.append(len(verts))
            verts.append(tuple(WING.point(x, t, -1)))
        rings.append(ring)
    m = len(rings[0])
    for i in range(nx):
        xm = abs(x0 + (x1 - x0) * (i + 0.5) / nx)
        for k in range(m):
            j = (k + 1) % m
            faces.append((rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]))
            if k < n:
                side, t = 1, (ts[k] + ts[k + 1]) / 2
            elif k == n:
                side, t = 0, 1.0
            else:
                q = m - 1 - k
                side, t = -1, (ts[q] + ts[q + 1]) / 2
            colors.append(color(xm, t, side))
    for shut, ring, x in ((cap[0], rings[0], x0), (cap[1], rings[-1], x1)):
        for k in range(n if shut else 0):                   # end faces as strips from top to bottom: no needles, a buried strip can go
            low = [ring[m - k]] if k else []
            faces.append((ring[k], ring[k + 1], ring[m - 1 - k], *low))
            colors.append(color(abs(x), 0.5, 0))
    add_faces(part, verts, faces, colors)
    if part.tool.lod == 2:                                  # the panels seat their hidden rims in the wing as it is really drawn
        tree = BVHTree.FromPolygons([Vector(v) for v in verts], faces, all_triangles=False, epsilon=0.0)
        for sheet in (UP, DOWN):
            part.tool.__dict__.setdefault("hull_cores", {}).setdefault((id(sheet), 2), []).append(tree)


def seam_point(x, t, side, off=0.0045):
    """Point `off` above the wing skin (side 0: behind the trailing edge), in the section plane x."""
    if side == 0:
        return WING.point(x, 1.0, 0) + Vector((0, 0, -off))
    if t == 0.0:
        return WING.point(x, 0.0, 0) + Vector((0, 0, off))
    d = WING.point(x, min(1.0, t + 0.004), side) - WING.point(x, max(0.0, t - 0.004), side)
    n = Vector((0, -d.z, d.y)).normalized()
    return WING.point(x, t, side) + n * (off if n.y * side > 0 else -off)


def wing_color(x, t, side):
    if side == 0:
        return "petrol_dark"
    if side > 0:
        return "hull" if t < 0.11 else "petrol_dark" if t > 0.86 else "petrol"
    return "pearl_shade" if t < 0.11 or t > 0.86 else "pearl"


def wing_skin(part, sheet, x0, x1, t0, t1, color, lift=0.010, corner=0.04, res=0.05, lv=2, mirror=True, sink=0.006, bevel=0.004):
    """Panel on the wing between span stations x0, x1 and chord shares t0 < t1 (follows the sweep)."""
    z0, z1 = WING.z(x0, t1), WING.z(x0, t0)
    slant = (WING.z(x1, t1) - z0, WING.z(x1, t0) - z1)
    sheet.skin(part, z0, z1, sheet.a(x0), sheet.a(x1), color, lift, sink, corner, bevel, slant, res, mirror, lv)


def wing_vein(part, sheet, path, radius, color="glow_cyan", off=0.004, lv=1, coarse=0.006):
    """Glowing vein lying on the wing along (x, t) stations."""
    if part.tool.lod > lv:
        return
    pts = [(x, t) for x, t in path]
    if part.tool.lod == 0:
        pts = smooth(pts, 3)
    line = []
    for x, t in pts:
        z = WING.z(x, t)
        line.append(tuple(sheet.at(z, sheet.a(x), off + (0.0 if part.tool.lod == 0 else coarse))))
    if line[-1][0] > line[0][0]:                            # both sides run the same way, so their sections mirror each other
        line.reverse()
    part.add(K.geo_sweep(line, circle(radius, 4 if part.tool.lod == 0 else 3)), None, color, keep=True)


def wing_frame(sheet, x, t, off=0.0):
    return sheet.frame(WING.z(x, t), sheet.a(x), off)


# ------------------------------------------------------------------ helpers
def crystal(part, base, axis, r, h, color, sides=6, lv=1, tip=None):
    """Hexagonal crystal standing on `base` along `axis`."""
    if part.tool.lod > lv:
        return
    m = axis_frame(base, axis)
    rows = [(r * 0.62, -h * 0.05), (r, h * 0.16), (r * 0.9, h * 0.70)]
    verts = [(0, 0, -h * 0.12)]
    for rr, z in rows:
        verts += [(rr * math.cos(2 * math.pi * (k + 0.5) / sides), rr * math.sin(2 * math.pi * (k + 0.5) / sides), z) for k in range(sides)]
    verts.append((0, 0, h))
    faces, colors = [], []
    for k in range(sides):
        j = (k + 1) % sides
        faces.append((0, 1 + j, 1 + k))
        colors.append(color)
        for row in range(2):
            a, b = 1 + row * sides, 1 + (row + 1) * sides
            faces.append((a + k, a + j, b + j, b + k))
            colors.append(color)
        top = 1 + 3 * sides
        faces.append((1 + 2 * sides + k, 1 + 2 * sides + j, top))
        colors.append(tip or color)
    add_faces(part, [tuple(m @ Vector(v)) for v in verts], faces, colors)


def oval_shell(part, centre, a, b, profile, n=48, lv=2):
    """Closed ring round +z about an ellipse (a, b): profile rows (offset outward, z, colour of the stretch to the next row)."""
    if part.tool.lod > lv:
        return
    n = max(12, part._n(n))
    if part.tool.lod == 2 and len(profile) > 8:
        profile = profile[::2]
    c = Vector(centre)
    verts = []
    for d, z, _ in profile:
        for k in range(n):
            p = 2 * math.pi * k / n
            nx, ny = b * math.cos(p), a * math.sin(p)
            ln = math.hypot(nx, ny)
            verts.append(tuple(c + Vector((a * math.cos(p) + nx / ln * d, b * math.sin(p) + ny / ln * d, z))))
    faces, colors = [], []
    for i in range(len(profile)):
        j = (i + 1) % len(profile)
        for k in range(n):
            l = (k + 1) % n
            faces.append((i * n + k, i * n + l, j * n + l, j * n + k))
            colors.append(profile[i][2])
    add_faces(part, verts, faces, colors)


def ellipse(p, a=MA, b=MB):
    """Point, outward normal and tangent (counter-clockwise seen from the front) of the lip line at angle p (degrees)."""
    p = math.radians(p)
    e = Vector((a * math.cos(p), b * math.sin(p), 0))
    n = Vector((b * math.cos(p), a * math.sin(p), 0)).normalized()
    return e, n, Vector((-n.y, n.x, 0))


def blob(part, centre, axis, profile, color, n=24, scale=(1, 1), lv=2):
    """Turned body (radius, height) along `axis`, squashed across by `scale`."""
    if part.tool.lod > lv:
        return
    m = axis_frame(centre, axis) @ Matrix.Diagonal((scale[0], scale[1], 1, 1))
    part.add(turned(profile, part._n(n)), m, color, keep=True)


def beyond(a, b, d):
    """Point d behind b on the line from a: ends of edge tubes stand clear of the end face of the plate they run along."""
    a, b = Vector(a), Vector(b)
    return b + (b - a).normalized() * d


def numeric(fn):
    """Patch function from a point function: adds the normal by finite differences."""
    def f(u, v):
        e = 1e-3
        p = Vector(fn(u, v))
        du = Vector(fn(min(1, u + e), v)) - Vector(fn(max(0, u - e), v))
        dv = Vector(fn(u, min(1, v + e))) - Vector(fn(u, max(0, v - e)))
        n = du.cross(dv)
        return p, n if n.length > 1e-9 else Vector((0, 1, 0))
    return f


# ------------------------------------------------------------------ body
def core(r, b):
    BODY.core(b, -1.585, 1.255, (-0.004, -0.011, -0.026)[r.lod], "graphite_dark", 20, 30)


def armour(r, b):
    deep = 0.006 if r.lod < 2 else 0.045                    # the far level has so few facets that the hidden rims need more depth
    S = lambda *a, **k: BODY.skin(*a, sink=deep, **k)
    # back: petrol shells with panel gaps, light shoulders, pearl belly
    S(b, 0.440, 1.235, 38, 142, "petrol", 0.016, corner=0.06, mirror=False, res=0.085)
    S(b, -0.690, 0.420, 44, 136, "petrol", 0.014, corner=0.05, mirror=False, res=0.10)
    S(b, -1.560, -0.710, 40, 140, "petrol", 0.015, corner=0.05, slant=(0.0, 0.0), mirror=False, res=0.085)
    S(b, 0.470, 1.210, 14, 34, "hull", 0.014, corner=0.045, slant=(0.02, -0.03), res=0.07)
    S(b, -0.680, 0.420, 16, 40, "hull", 0.013, corner=0.04, res=0.08)
    S(b, -1.450, -0.710, 12, 36, "hull", 0.013, corner=0.04, slant=(0.04, 0.0), res=0.075)
    S(b, -1.520, 1.200, -150, -30, "pearl", 0.012, corner=0.06, mirror=False, res=0.11)
    # gill slits under the belly (manta), glowing
    for i in range(5):
        z = 0.200 - i * 0.150
        S(b, z - 0.016, z + 0.016, -78, -50, "membrane", 0.0145, corner=0.010, bevel=0.0, res=0.06, lv=1)
        S(b, z - 0.008, z + 0.008, -75, -53, "glow_cyan", 0.0172, corner=0.006, bevel=0.0, res=0.06, lv=1)
    # cyan veins along the shoulders (the bike's side rails)
    for z0, z1, a in ((0.560, 1.120, 24), (-0.600, 0.300, 28), (-1.360, -0.800, 24)):
        fine = 0.042 if z0 > 0.5 else 0.08                  # the head bends more: a coarse strip would dip into its plate
        S(b, z0 - 0.012, z1 + 0.012, a - 2.6, a + 2.6, "graphite_dark", 0.0170, corner=0.010, bevel=0.0, res=fine, lv=0)
        S(b, z0, z1, a - 1.5, a + 1.5, "glow_cyan", 0.0200, corner=0.006, bevel=0.0, res=fine, lv=2)
    # spine ridge on the back with bone scutes
    foot, wide = (0.0, 0.020) if r.lod == 0 else (-0.016, 0.034)       # the coarser back sags below the scutes
    if r.lod < 2:
        for i in range(9 if r.lod == 0 else 5):
            z = -1.480 + i * (0.090 if r.lod == 0 else 0.162)
            if -0.70 < z < 0.44:
                continue
            f = Pen(b, BODY.frame(z, 90, 0.014))
            f.loft([[(-0.022, -wide, foot), (0.022, -wide, foot), (0.016, wide, foot), (-0.016, wide, foot)],
                    [(-0.010, -0.012, 0.026), (0.010, -0.012, 0.026), (0.006, 0.010, 0.020), (-0.006, 0.010, 0.020)]], "bone", 0.004, lv=1)
    for z in (1.080, 0.940):
        f = Pen(b, BODY.frame(z, 90, 0.016))
        f.loft([[(-0.030, -0.030, foot), (0.030, -0.030, foot), (0.020, 0.030, foot), (-0.020, 0.030, foot)],
                [(-0.012, -0.018, 0.036), (0.012, -0.018, 0.036), (0.006, 0.014, 0.028), (-0.006, 0.014, 0.028)]], "bone", 0.004, lv=1)
    # light lenses beside the maw and the tail light
    for s in (-1, 1):
        f = Pen(b, BODY.frame(1.130, 90 - s * 52, 0.016))
        f.box((0, 0, 0.002), (0.090, 0.034, 0.010), "graphite", bevel=0.004, lv=1)
        f.box((0, 0, 0.007), (0.074, 0.020, 0.006), "glow_ice", bevel=0.002, lv=1)
    # manta eyes on the sides of the head
    for s in (-1, 1):
        f = Pen(b, BODY.frame(1.000, 34 if s > 0 else 146, 0.010))
        f.tube((0, 0, -0.046), (0, 0, 0.026), 0.058, "graphite_dark", 24, 0.056, open=1, lv=1)
        f.ring((0, 0, 0.000), Z, 0.044, 0.064, 0.016, 0.036, "safety", 24, 0.003, lv=1)
        f.lathe((0, 0, 0.018), Z, [(0.045, 0.0 if r.lod < 2 else -0.110), (0.042, 0.012), (0.028, 0.022), (0, 0.026)], "glow_ice", 20, lv=2)
        f.lathe((0.010, 0.006, 0.0422), (0.1225, 0.0735, 1), [(0.0125, -0.003), (0, 0.0045)], "glow_cyan", 10, lv=0)
        f.bar([(-0.070, 0.050, 0.020), (0.0, 0.074, 0.026), (0.070, 0.050, 0.020)], 0.009, "bone", 0.03, 6, lv=1)
    f = Pen(b, BODY.frame(-1.490, 90, 0.015))
    f.box((0, 0, 0.002), (0.040, 0.120, 0.012), "graphite", bevel=0.004, lv=1)
    f.box((-0.006, 0, 0.007), (0.010, 0.100, 0.008), "glow_red", bevel=0.002, lv=1)


def maw(r, b):
    """Oval collecting maw: lip, throat, back plate. The petals and the vortex are parts of their own."""
    back = [(0.092, -0.330, "petrol"), (0.1160, -0.270, "petrol")] if r.lod < 2 else [(0.095, -0.330, "petrol")]      # dives into the hull
    oval_shell(b, MOUTH, MA, MB, back + [(0.105, -0.140, "petrol"), (0.088, -0.040, "bone"), (0.070, 0.010, "bone"),
                                  (0.045, 0.034, "bone"), (0.012, 0.038, "bone"), (-0.016, 0.026, "membrane"), (-0.030, 0.000, "membrane"),
                                  (-0.050, -0.090, "aubergine_dark"), (-0.075, -0.190, "graphite_dark"), (-0.080, -0.280, "graphite_dark")], 44)
    # throat floor with radial ribs, glowing between them
    blob(b, MOUTH + Vector((0, 0, -0.270)), Z, [(0, -0.010), (0.300, -0.010), (0.300, 0.004), (0, 0.004)], "graphite_dark", 40,
         ((MA - 0.08) / 0.300, (MB - 0.08) / 0.300 * 1.06), lv=2)
    blob(b, MOUTH + Vector((0, 0, -0.268)), Z, [(0, 0.0), (0.170, 0.0), (0.100, 0.012), (0, 0.016)], "glow_cyan", 28, (1.25, 0.62), lv=2)
    for k in range(8 if r.lod < 2 else 0):
        p = 360 * k / 8 + 22.5
        e, n, t = ellipse(p, MA - 0.08, MB - 0.08)
        Pen(b).hose([MOUTH + Vector((0, 0, -0.262)) + e * 0.35, MOUTH + Vector((0, 0, -0.230)) + e * 0.92, MOUTH + Vector((0, 0, -0.10)) + e * 1.08],
                    0.009, "bone", 0.03, 5, lv=1)
    # hinge knuckles of the petals on the lip
    for k in range(6):
        e, n, t = ellipse(90 - 60 * k)
        h = MOUTH + e + n * 0.062 + Vector((0, 0, 0.012))
        Pen(b).tube(h - t * 0.060, h + t * 0.060, 0.016, "safety", 14, lv=1)
        Pen(b).tube(h - t * 0.075, h - t * 0.058, 0.019, "graphite", 14, lv=0)
        Pen(b).tube(h + t * 0.058, h + t * 0.075, 0.019, "graphite", 14, lv=0)


def cage(r, b):
    """Bone cage of the crystal core on the front hump."""
    f = Pen(b, BODY.frame(CORE.z, 90, 0.012))
    f.tube((0, 0, -0.030), (0, 0, 0.022), 0.150, "graphite", 28, open=1, lv=2)
    f.ring((0, 0, 0.010), Z, 0.128, 0.162, 0, 0.022, "safety", 36, 0.003, lv=1)
    f.tube((0, 0, 0.020), (0, 0, 0.030), 0.125, "aubergine_dark", 32, chamfer=0, open=1, lv=1)
    f.lathe((0, 0, 0.028), Z, [(0.106, -0.006), (0.094, 0.006), (0, 0.014)], "glow_cyan", 28, lv=1)
    for k in range(5):
        a = math.radians(90 + 72 * k)
        c, s = math.cos(a), math.sin(a)
        pts = [(c * 0.150, s * 0.150, 0.016), (c * 0.166, s * 0.166, 0.070), (c * 0.146, s * 0.146, 0.128), (c * 0.090, s * 0.090, 0.160), (c * 0.045, s * 0.045, 0.170)]
        f.bar(pts, 0.0125, "bone", 0.05, 6, lv=1)
        f.tube((c * 0.150, s * 0.150, 0.008), (c * 0.150, s * 0.150, 0.0345), 0.020, "bone", 12, lv=0)
    f.lathe((0, 0, 0.160), Z, [(0, 0.000), (0.052, 0.000), (0.060, 0.008), (0.046, 0.017), (0.016, 0.023), (0, 0.024)], "bone", 20, lv=1)
    f.lathe((0, 0, 0.160), (0, 0, -1), [(0.033, -0.004), (0.020, 0.008), (0, 0.011)], "glow_cyan", 14, lv=0)


def kern(r, g):
    c = CORE + Vector((0, -0.020, 0))
    crystal(g, c, Y, 0.050, 0.160, "glow_cyan", lv=2, tip="glow_ice")
    for k in range(5):
        a = math.radians(30 + 72 * k)
        d = Vector((math.cos(a) * 0.55, 1, math.sin(a) * 0.55)).normalized()
        crystal(g, c + Vector((math.cos(a), 0, math.sin(a))) * 0.030, d, 0.028, 0.105 + 0.012 * (k % 2), "glow_cyan", lv=1, tip="glow_ice")
    Pen(g).lathe(c, Y, [(0, -0.040), (0.050, -0.030), (0.058, -0.004), (0.040, 0.012)], "membrane", 18, lv=1)


def saddle(r, b):
    SEAT.core(b, -0.655, 0.025, (-0.006, -0.013, -0.030)[r.lod], "aubergine_dark", 10, 16)
    bands = [(-0.648, -0.528), (-0.520, -0.410), (-0.402, -0.292), (-0.284, -0.176), (-0.168, -0.060), (-0.052, 0.020)]
    for z0, z1 in bands:
        SEAT.skin(b, z0, z1, 22, 158, "aubergine", 0.010, 0.004 if r.lod < 2 else 0.045, 0.018, 0.007, mirror=False, res=0.075, lv=2)
    if r.lod == 0:
        for s in (-1, 1):
            a = 19.5 if s > 0 else 160.5
            line = [tuple(SEAT.at(-0.645 + 0.660 * i / 17, a, 0.006)) for i in range(18)]
            b.add(K.geo_sweep(line, circle(0.0045, 4)), None, "safety", keep=True)
            for i in range(19):
                p = Pen(b, SEAT.frame(-0.632 + 0.636 * i / 18, a + 8 * s, 0.0100))
                p.box((0, 0, 0), (0.012, 0.0032, 0.0034), "thread", bevel=0, lv=0)
    # foot rests: pads in the shoulders
    for s in (-1, 1):
        p = mir(FOOT, s)
        b.add(K.geo_box(), trs(p + Vector((0, -0.020, 0)), (0, 0, -s * 28), (0.150, 0.050, 0.240)), "graphite", 0.010, 45, 1, keep=True)
        for i in range(5):
            Pen(b, trs(p + Vector((0, 0.008, 0)), (0, 0, -s * 28))).box((0, 0, -0.088 + i * 0.044), (0.130, 0.012, 0.022), "rubber", bevel=0.003, lv=0)
        Pen(b, trs(p, (0, 0, -s * 28))).box((s * 0.000, -0.010, 0.128), (0.150, 0.044, 0.016), "safety", bevel=0.005, lv=1)


def wings(r, b):
    """Inner wings (fixed) up to the hinge of the tips."""
    for s in (-1, 1):
        wing_mesh(b, s * 0.40, s * (SPLIT - SPLIT_GAP), 13, 17, wing_color, cap=(True, True))
        # seam rib at the hinge: hides the joint when the tip flexes
        if r.lod < 2:
            loop = [(t, 1) for t in (0.0, 0.05, 0.15, 0.3, 0.5, 0.7, 0.9, 0.97)] + [(1.0, 0)] + [(t, -1) for t in (0.97, 0.9, 0.7, 0.5, 0.3, 0.15, 0.05)]
            loop = [tuple(seam_point(s * (SPLIT - 0.004), t, side)) for t, side in loop]
            steps = 3 if r.lod == 0 else 1
            path = smooth(loop[-1:] + loop + loop[:2], steps)[steps:-steps - 1]            # smooth across the joint of the ring
            b.add(K.geo_sweep(path, circle(0.009, 6 if r.lod == 0 else 4), closed=True), None, "bone", keep=True)
    # upper armour: light leading band, petrol shells with gaps, dark trailing band (mirror=True gives both sides)
    wing_skin(b, UP, 0.62, 1.52, 0.035, 0.150, "hull", 0.011, corner=0.03, res=0.075)
    wing_skin(b, UP, 0.62, 1.04, 0.190, 0.620, "petrol", 0.010, corner=0.05, res=0.10)
    wing_skin(b, UP, 1.08, 1.52, 0.190, 0.620, "petrol", 0.010, corner=0.05, res=0.10)
    wing_skin(b, UP, 0.62, 1.04, 0.660, 0.840, "aubergine", 0.009, corner=0.04, res=0.09, lv=1)
    wing_skin(b, UP, 1.08, 1.52, 0.660, 0.840, "hull", 0.009, corner=0.04, res=0.09, lv=1)
    # lower: membrane panels on the pearl belly
    wing_skin(b, DOWN, 0.70, 1.48, 0.200, 0.460, "pearl_shade", 0.008, corner=0.05, res=0.12, lv=1)
    wing_skin(b, DOWN, 0.70, 1.48, 0.520, 0.780, "membrane", 0.008, corner=0.05, res=0.12, lv=1)
    for s in (-1, 1):
        q = lambda path: [(s * x, t) for x, t in path]
        # bioluminescent veins: one along the wing, branches to the leading edge
        wing_vein(b, UP, q([(0.58, 0.170), (0.90, 0.170), (1.20, 0.170), (1.54, 0.170)]), 0.0075, off=0.012, lv=2)
        wing_vein(b, UP, q([(0.62, 0.640), (0.95, 0.645), (1.25, 0.650), (1.54, 0.650)]), 0.0065, off=0.011, lv=1, coarse=0.0)
        for x in (0.80, 1.05, 1.30):
            wing_vein(b, UP, q([(x, 0.170), (x + 0.07, 0.30), (x + 0.10, 0.45), (x + 0.12, 0.62)]), 0.0050, off=0.012, lv=0)
        # scute rows along the panel gap
        for i in range(8 if r.lod == 0 else 0):
            x = 0.66 + i * 0.11
            f = Pen(b, wing_frame(UP, s * x, 0.640 + 0.010, 0.010))
            f.box((0, 0, 0.002), (0.040, 0.024, 0.010), "bone", bevel=0.003, lv=0)
        # nav light in the leading band
        f = Pen(b, wing_frame(UP, s * 1.40, 0.075, 0.011))
        f.box((0, 0, 0.002), (0.070, 0.022, 0.008), "graphite", bevel=0.003, lv=1)
        f.box((0, 0, 0.006), (0.056, 0.012, 0.006), "glow_amber", bevel=0.001, lv=1)


def tip(r, g, s):
    """Outer wing piece (moving): flexes about z at SPLIT."""
    wing_mesh(g, s * (SPLIT + SPLIT_GAP), s * 2.20, 9, 17, wing_color, cap=(True, True))
    q = lambda path: [(s * x, t) for x, t in path]
    wing_skin(g, UP, 1.60, 1.98, 0.040, 0.200, "hull", 0.010, corner=0.03, res=0.075, mirror=False) if s > 0 else \
        _left_skin(g, UP, 1.60, 1.98, 0.040, 0.200, "hull", 0.010, corner=0.03, res=0.075)
    wing_skin(g, UP, 1.60, 1.92, 0.250, 0.700, "petrol", 0.009, corner=0.04, res=0.09, mirror=False) if s > 0 else \
        _left_skin(g, UP, 1.60, 1.92, 0.250, 0.700, "petrol", 0.009, corner=0.04, res=0.09)
    wing_skin(g, UP, 1.60, 1.86, 0.740, 0.900, "aubergine", 0.008, corner=0.03, res=0.08, mirror=False, lv=1) if s > 0 else \
        _left_skin(g, UP, 1.60, 1.86, 0.740, 0.900, "aubergine", 0.008, corner=0.03, res=0.08)
    wing_vein(g, UP, q([(1.575, 0.170), (1.80, 0.200), (2.00, 0.260), (2.16, 0.40)]), 0.0065, off=0.0115, lv=2)
    wing_vein(g, UP, q([(1.575, 0.650), (1.75, 0.640), (1.95, 0.600)]), 0.0055, off=0.009, lv=1)
    # bone claw and the nav light at the tip
    c = WING.point(s * 2.165, 0.5, 0)
    Pen(g).bar([WING.point(s * 2.192, 0.5, 0) + Vector((0, 0.0035, 0.002)), c + Vector((s * 0.0475, -0.012, -0.040))], 0.010, "bone", 0.03, 8, lv=1)
    f = Pen(g, wing_frame(UP, s * 1.96, 0.20, 0.010))
    f.box((0, 0, 0.003), (0.060, 0.026, 0.010), "graphite", bevel=0.003, lv=1)
    f.box((0, 0, 0.007), (0.048, 0.016, 0.008), "glow_mint" if s > 0 else "glow_red", bevel=0.002, lv=1)


def _left_skin(part, sheet, x0, x1, t0, t1, color, lift, corner, res):
    """Skin on the left side only: the mirrored half of the kit's skin."""
    z0, z1 = WING.z(x0, t1), WING.z(x0, t0)
    slant = (WING.z(x1, t1) - z0, WING.z(x1, t0) - z1)
    if part.tool.lod > 2:
        return
    sheet._skin(part, z0, z1, sheet.a(x0), sheet.a(x1), color, lift, 0.006, corner, 0.004, slant, res * (1.14, 2.4, 3.8)[part.tool.lod], True)


def pylons(r, b):
    """Stalks from the wing underside down to the ball joints of the gondolas."""
    for k, c in enumerate(PODS):
        s = 1 if c.x > 0 else -1
        ball_c = c + Vector((0, BALL_UP, 0))
        a, bb = WING.chord(c.x)
        top = WING.point(c.x, (a - c.z) / (a - bb), -1)
        p = Pen(b)
        p.lathe(Vector((c.x, top.y + 0.030, c.z)), (0, -1, 0), [(0.085, 0.0), (0.080, 0.022), (0.050, 0.040), (0.0235, 0.050)], "graphite", 24, lv=1)
        p.band(Vector((c.x, 0, c.z)), Y, 0.0245 if r.lod == 0 else 0.0205, 0.050, top.y - 0.040, top.y - 0.020, "safety", 20, lv=1)
        limb(b, [(c.x, top.y + 0.010, c.z, 0.074, 0.074), (c.x, (top.y + ball_c.y) / 2 + 0.01, c.z - 0.006, 0.060, 0.060), (c.x, ball_c.y + 0.035, c.z, 0.052, 0.052)],
             "bone", 2, 2, 0.5, up=Z, lv=2)
        p.hose([(c.x + s * 0.050, top.y - 0.010, c.z + 0.030), (c.x + s * 0.070, (top.y + ball_c.y) / 2, c.z + 0.040), (c.x + s * 0.040, ball_c.y + 0.040, c.z + 0.025)], 0.008, n=6, lv=0)
        ball(b, ball_c, 0.046, "safety", 16, lv=2)


def gondola(r, g, c):
    """Hover gondola: duct with pearl armour, three bone arms to the socket of the ball joint, glow ring underneath."""
    shell(g, c, Y, [(0.180, -0.078, "graphite_dark"), (0.232, -0.088, "pearl_shade"), (0.264, -0.064, "pearl"), (0.273, -0.010, "pearl"), (0.266, 0.046, "petrol"),
                    (0.232, 0.078, "petrol"), (0.200, 0.076, "graphite_dark"), (0.180, 0.020, "graphite_dark")], 44)
    for k in range(6):
        a = 30 + 60 * k
        sector(g, c, Y, [(0.268, -0.040), (0.2805, -0.036), (0.2805, 0.016), (0.268, 0.020)], a - 9, a + 9, "hull", 3, lv=1)
        sector(g, c, Y, [(0.279, -0.016), (0.2845, -0.014), (0.2845, -0.004), (0.279, -0.002)], a - 4, a + 4, "glow_cyan", 2, lv=0)
    # socket round the ball and three arms down to the rim
    ball_c = c + Vector((0, BALL_UP, 0))
    p = Pen(g)
    p.lathe(ball_c, (0, -1, 0), [(0.030, -0.027), (0.060, -0.020), (0.065, 0.004), (0.056, 0.030), (0.023, 0.032)], "graphite", 24, lv=1)
    p.band(ball_c, Y, 0.060, 0.067, -0.012, 0.006, "bone", 24, lv=0)
    for k in range(3):
        a = math.radians(30 + 120 * k)
        d = Vector((math.sin(a), 0, math.cos(a)))
        p.bar([ball_c + d * 0.050 + Vector((0, -0.020, 0)), ball_c + d * 0.140 + Vector((0, -0.070, 0)), c + d * 0.222 + Vector((0, 0.074, 0))], 0.0145, "bone", 0.05, 6, lv=1)
    # stator under the rotor, glow ring under the duct
    for k in range(3):
        a = math.radians(90 + 120 * k)
        d = Vector((math.sin(a), 0, math.cos(a)))
        limb(g, [tuple(c + d * 0.050 + Vector((0, -0.050, 0))) + (0.026, 0.018), tuple(c + d * 0.188 + Vector((0, -0.058, 0))) + (0.022, 0.016)], "graphite", 1, 1, lv=1)
    p.lathe(c, Y, [(0, -0.078), (0.030, -0.078), (0.052, -0.060), (0.056, -0.040), (0, -0.040) if r.lod < 2 else (0.040, -0.002)], "aubergine_dark", 20, lv=2)      # far level: no stator, held by the rotor hub
    p.lathe(c, Y, [(0, -0.0795), (0.022, -0.0795), (0.026, -0.076)], "glow_cyan", 14, lv=0)
    shell(g, c, Y, [(0.196, -0.086, "graphite_dark"), (0.198, -0.098, "graphite_dark"), (0.240, -0.098, "graphite_dark"), (0.242, -0.086, "graphite_dark")], 44, lv=1)
    if r.lod == 2:
        shell(g, c, Y, [(0.202, -0.090, "glow_cyan"), (0.202, -0.103, "glow_cyan"), (0.236, -0.103, "glow_cyan"), (0.236, -0.090, "glow_cyan")], 12)
    else:
        for k in range(8):
            sector(g, c, Y, [(0.203, -0.096), (0.206, -0.103), (0.232, -0.103), (0.235, -0.096)], k * 45 - 17, k * 45 + 17, "glow_cyan", 3, lv=1)


def rotor(r, g, c, turn):
    fan(g, c + Vector((0, 0.004, 0)), Y, 0.050, 0.172, 6, (0.080, 0.110), (40 * turn, 22 * turn), "pearl", "glow_cyan", sweep=-18 * turn, thick=0.11)
    p = Pen(g)
    p.lathe(c, Y, ([(0, -0.016), (0.054, -0.016)] if r.lod == 0 else [(0, -0.014)]) + [(0.058, -0.004), (0.058, 0.022), (0.048, 0.040), (0.026, 0.052), (0, 0.056)], "petrol", 24, lv=2)
    p.band(c, Y, 0.057, 0.061, 0.000, 0.010, "safety", 24, lv=0)
    crystal(g, c + Vector((0, 0.046, 0)), Y, 0.016, 0.040, "glow_cyan", lv=1, tip="glow_ice")


def legs(r, b):
    """Hinge brackets of the landing legs below the wing roots."""
    for name, h, fold in LEGS:
        s = 1 if h.x > 0 else -1
        a, bb = WING.chord(h.x)
        top = WING.point(h.x, (a - h.z) / (a - bb), -1)
        p = Pen(b)
        p.loft([[(h.x - 0.050, top.y + 0.010, h.z - 0.060), (h.x + 0.050, top.y + 0.010, h.z - 0.060), (h.x + 0.050, top.y + 0.010, h.z + 0.060), (h.x - 0.050, top.y + 0.010, h.z + 0.060)],
                [(h.x - 0.040, h.y + 0.030, h.z - 0.040), (h.x + 0.040, h.y + 0.030, h.z - 0.040), (h.x + 0.040, h.y + 0.030, h.z + 0.040), (h.x - 0.040, h.y + 0.030, h.z + 0.040)]],
               "graphite", 0.006, lv=1)
        for e in (-1, 1):
            p.box(h + Vector((e * 0.046, 0.010, 0)), (0.016, 0.070, 0.070), "graphite_dark", bevel=0.005, lv=1)


def leg(r, g, h, fold):
    p = Pen(g)
    p.drum(h, X, 0.036, 0.074, "safety", 22, 1)
    foot = h + Vector((0, 0, fold * (LEG_LEN - 0.030)))
    d = Vector((0, 0, fold))
    limb(g, [(h.x, h.y - 0.004, h.z + fold * 0.020, 0.050, 0.046), (h.x, h.y - 0.014, h.z + fold * 0.170, 0.044, 0.040), (h.x, h.y - 0.010, h.z + fold * 0.330, 0.036, 0.034),
             (foot.x, foot.y, foot.z - fold * 0.016, 0.034, 0.034)], "bone", 3, 2, 0.45, up=Y)
    limb(g, [(h.x, h.y + 0.022, h.z + fold * 0.150, 0.012, 0.006), (h.x, h.y + 0.016, h.z + fold * 0.300, 0.010, 0.006)], "glow_cyan", 2, 1, lv=0)
    # foot pad: faces the ground once the leg is down
    p.tube(foot - d * 0.010, foot + d * 0.012, 0.042, "graphite", 20, 0.058, lv=1)
    p.tube(foot + d * 0.012, foot + d * 0.0278, 0.064, "aubergine_dark", 22, lv=1)
    p.ring(foot + d * 0.020, d, 0.022, 0.034, 0, 0.010, "glow_cyan", 14, lv=0)
    p.hose([h + Vector((0.026, 0.024, fold * 0.030)), h + Vector((0.030, 0.026, fold * 0.200)), h + Vector((0.020, 0.018, fold * 0.380))], 0.006, n=5, lv=0)


def tentacle_root(r, b):
    for s in (-1, 1):
        p0 = mir(TENTACLE[0], s)
        a, bb = WING.chord(p0.x)
        top = WING.point(p0.x, (a - p0.z) / (a - bb), -1)
        p = Pen(b)
        h = top.y + 0.038 - p0.y                                   # its lower rim ends inside the first ball, clear of the equator
        p.lathe(Vector((p0.x, top.y + 0.038, p0.z)), (0, -1, 0), [((0.075, 0.066, 0.036)[r.lod], 0.0), (0.070, 0.048), (0.060, h - 0.034), (0.040, h - 0.016) if r.lod < 2 else (0.010, h + 0.004)],
                "petrol_dark", 22, lv=2)
        p.band(Vector((p0.x, 0, p0.z)), Y, 0.047, 0.067, p0.y + 0.020, p0.y + 0.036, "safety", 22, lv=1)


def segment(r, g, a, b, ra, rb, rn):
    """One tentacle segment from joint a to joint b: knuckle, tapered skin with rings, suction pads below. rn = radius of the
    next segment at joint b (0 = this is the last one): the skin comes out of its own ball clear of the equator and ends as a
    cup with a turned-in lip round the next one."""
    a, b = Vector(a), Vector(b)
    d = b - a
    L, last = d.length, not rn
    p = Pen(g)
    ball(g, a, ra * 1.06, "membrane", 12, lv=1)
    prof = [(ra * 0.84, 0.0), (ra, L * 0.22), (ra * 0.97 + rb * 0.03, L * 0.50), (rb * 1.05, L * 0.86), (rn * 1.12, L - rn * 0.10), (rn * 0.86, L - rn * 0.06)]
    if last:
        prof = [(ra * 0.84, 0.0), (ra, L * 0.22), (ra * 0.86, L * 0.62), (ra * 0.55, L * 0.88), (ra * 0.25, L * 1.04), (0, L * 1.08)]
    if r.lod == 2:                                          # no balls there: closed front, the end sits in the next segment
        prof = [(0, -ra * 0.35), (ra, L * 0.15)] + ([(ra * 0.55, L * 0.88), (0, L * 1.08)] if last else [(rb * 1.05, L * 0.97), (rn * 0.20, L + rn * 0.1)])
    p.lathe(a, d, prof, "aubergine", 14, lv=2)
    for k in range(1):
        z = L * 0.70
        rr = ra + (rb - ra) * z / L
        p.band(a, d, ra * 0.60 if last else rr * 0.97, rr * 1.10, z, z + 0.014, "bone", 14, lv=0)
    if last:
        ball(g, a + d.normalized() * L * 1.04, ra * 0.42, "glow_cyan", 14, lv=2)
        crystal(g, a + d.normalized() * L * 0.98, d, ra * 0.20, ra * 0.95, "glow_ice", 5, lv=0)
    # suction pads on the underside (local down of the segment)
    side = d.normalized().cross(Vector((0, 1, 0)))
    down = side.cross(d.normalized()).normalized()
    if down.y > 0:
        down = -down
    for k in range(2 if r.lod == 0 else 0):
        z = L * (0.40 + 0.32 * k)
        rr = ra + (rb - ra) * z / L
        c = a + d.normalized() * z + down * rr * 0.86
        p.tube(c, c + down * 0.012, rr * 0.42, "pearl", 8, chamfer=0.002, lv=0)
        p.tube(c + down * 0.010, c + down * 0.0135, rr * 0.22, "membrane", 8, chamfer=0, open=1, lv=0)


def fin(r, g, s):
    """Rolled cephalic fin beside the maw (manta horn)."""
    root = mir(FIN, s)
    L = 0.430

    def fn(u, v):
        roll = math.radians(15 + 78 * v ** 1.5)
        w = 0.175 * (1 - 0.50 * v) * (1 - 0.35 * v * v)
        cu = (u - 0.5) * w
        c = root + Vector((s * (0.030 * math.sin(math.pi * v) - 0.020 * v), -0.030 * v, L * v))
        across = Vector((s * -math.sin(roll), math.cos(roll), 0))
        out = Vector((s * math.cos(roll), math.sin(roll), 0))
        return c + across * cu + out * (0.040 * (2 * u - 1) ** 2 * (0.4 + v))
    patch(g, numeric(fn), 8, 12, 0.024, "petrol")
    edge = [fn(1.0, v / 12) for v in range(13)]
    edge[0], edge[-1] = beyond(edge[1], edge[0], 0.003), beyond(edge[-2], edge[-1], 0.003)
    if r.lod < 2:
        g.add(K.geo_sweep(edge if r.lod == 0 else edge[::3], circle(0.0085, 6 if r.lod == 0 else 4)), None, "bone", keep=True)
    mid = [Vector(fn(0.5, v / 12)) for v in range(1, 12)]
    if r.lod < 2:
        g.add(K.geo_sweep([tuple(p + Vector((s * math.cos(math.radians(15 + 78 * (i / 12) ** 1.5)), math.sin(math.radians(15 + 78 * (i / 12) ** 1.5)), 0)) * 0.014)
                           for i, p in enumerate(mid, 1)], circle(0.0050, 5)), None, "glow_cyan", keep=True)
    p = Pen(g)
    p.drum(root, (0, 0, 1), 0.052, 0.060, "safety", 22, 1)
    p.cap(root + Vector((0, 0, -0.030)), (0, 0, -1), 0.036, "graphite", 0.008, 18, 0)


def petal(r, g, k):
    """Lip petal of the maw: leaf on the lip, hinged on the lip tangent. Rest = half closed."""
    p0 = 90 - 60 * k
    span = 32.0

    def fn(u, v):
        w = (1 - v ** 1.6) * (0.92 + 0.08 * math.sin(math.pi * v))
        pu = p0 + (u - 0.5) * 2 * span * w
        e, n, t = ellipse(pu)
        base = MOUTH + e + n * 0.062 + Vector((0, 0, 0.012))
        d = (Vector((0, 0, 1)) * math.cos(math.radians(32)) - n * math.sin(math.radians(32)))
        cup = 0.030 * (1 - (2 * u - 1) ** 2) * math.sin(math.pi * min(1.0, v * 1.15))
        return base + d * 0.215 * v + n * cup
    patch(g, numeric(fn), 9, 7, 0.018, "petrol")
    if r.lod < 2:
        e, n, t = ellipse(p0)
        mid = [Vector(fn(0.5, v / 8)) for v in range(1, 8)]
        g.add(K.geo_sweep([tuple(p - n * (0.011 if r.lod == 0 else 0.013)) for p in mid], circle(0.0055, 5 if r.lod == 0 else 3)), None, "glow_cyan", keep=True)
        edge = [fn(u / 10, 1 - (abs(u / 10 - 0.5) * 2) ** 1.4 * 0.7 - 0.025) for u in range(11)]
        if r.lod == 0:
            g.add(K.geo_sweep(edge, circle(0.0060, 5)), None, "bone", keep=True)


def petal_axis(k):
    e, n, t = ellipse(90 - 60 * k)
    return tuple(Vector((0, 0, 1)).cross(n).normalized())


def petal_hinge(k):
    e, n, t = ellipse(90 - 60 * k)
    return MOUTH + e + n * 0.062 + Vector((0, 0, 0.012))


def vortex(r, g):
    c = MOUTH + Vector((0, 0, -0.240))
    fan(g, c, Z, 0.040, 0.145, 6, (0.050, 0.080), (34, 18), "bone", "glow_cyan", sweep=40, thick=0.12)
    Pen(g).lathe(c, Z, [(0.046, -0.020), (0.050, 0.004), (0.036, 0.024), (0, 0.034)], "glow_cyan", 20, lv=2)
    Pen(g).band(c, Z, 0.048, 0.053, -0.012, 0.000, "safety", 20, lv=0)


def collector_lens(r, b):
    """Fixed hub of the collector ring under the belly."""
    p = Pen(b)
    p.lathe(RING, Y, [(0, 0.120), (0.170, 0.120), (0.190, 0.080), (0.170, 0.040), (0.132, 0.030)], "graphite", 32, lv=2)
    p.lathe(RING, (0, -1, 0), [(0.150, -0.036), (0.120, -0.010), (0.080, 0.010), (0, 0.020)], "glow_cyan", 32, lv=2)
    p.band(RING, Y, 0.142, 0.172, 0.030, 0.050, "safety", 30, lv=1)


def collector_ring(r, g):
    """Turning halo with curved vanes round the lens."""
    shell(g, RING, Y, [(0.300, -0.050, "pearl_shade"), (0.350, -0.062, "pearl"), (0.392, -0.040, "pearl"), (0.400, 0.000, "petrol"), (0.385, 0.030, "petrol"),
                       (0.340, 0.040, "graphite_dark"), (0.300, 0.030, "graphite_dark"), (0.290, -0.020, "graphite_dark")], 48)
    for k in range(8):
        a = 22.5 + 45 * k
        sector(g, RING, Y, [(0.392, -0.030), (0.4045, -0.026), (0.4045, 0.008), (0.392, 0.012)], a - 7, a + 7, "glow_cyan", 2, lv=1)
    for k in range(6):
        a = math.radians(60 * k)
        pts = []
        for i in range(5):
            t = i / 4
            ang = a + 0.55 * t
            rad = 0.180 + 0.115 * t
            pts.append((RING.x + rad * math.sin(ang), RING.y - 0.012 - 0.010 * math.sin(math.pi * t), RING.z + rad * math.cos(ang)))
        Pen(g).bar(pts if r.lod < 2 else pts[::4], 0.012, "bone", 0.03, 5, lv=2)


def yoke(r, g):
    """Steering horns with grips and a crystal display."""
    p = Pen(g)
    p.tube((0, 0.975, HEAD.z), (0, HEAD.y + 0.020, HEAD.z), 0.034, "graphite", 20, lv=2)
    p.band((0, 0, HEAD.z), Y, 0.034, 0.040, 0.990, 1.006, "safety", 20, lv=1)
    ball(g, HEAD + Vector((0, 0.040, 0)), 0.050, "petrol", 20, (1.2, 0.8, 0.9), lv=2)
    for s in (-1, 1):
        g0 = mir(GRIP, s)
        limb(g, [(s * 0.030, HEAD.y + 0.040, HEAD.z, 0.036, 0.034), (s * 0.120, HEAD.y + 0.060, HEAD.z - 0.010, 0.030, 0.030), (s * 0.205, g0.y + 0.004, g0.z + 0.040, 0.028, 0.028),
                 (s * 0.250, g0.y, g0.z + 0.004, 0.028, 0.028)], "bone", 2, 2, 0.45, lv=2)
        prof = [(0.006, -0.009), (0.0215, 0.003)]
        for i in range(3):
            z = 0.016 + i * 0.030
            prof += [(0.0200, z), (0.0182, z + 0.004), (0.0182, z + 0.010), (0.0200, z + 0.014)]
        prof += [(0.0215, 0.112), (0.0215, 0.118), (0.006, 0.117)]
        p.lathe((s * 0.250, g0.y, g0.z), (s, 0, 0), prof if r.lod == 0 else [(0.003, -0.006), (0.020, 0.002), (0.020, 0.118), (0.006, 0.117)], "rubber", 16, lv=1)
        # horn tip curling up with a glowing bud
        p.bar([(s * 0.360, g0.y, g0.z), (s * 0.390, g0.y + 0.008, g0.z + 0.004), (s * 0.402, g0.y + 0.026, g0.z + 0.016)], 0.0120, "bone", 0.02, 6, lv=1)
        crystal(g, (s * 0.402, g0.y + 0.024, g0.z + 0.016), (s * 0.5, 0.6, 0.6), 0.010, 0.026, "glow_cyan", 5, lv=0)
        p.tube((s * 0.250, g0.y + 0.012, g0.z + 0.020), (s * 0.250, g0.y + 0.030, g0.z + 0.020), 0.007, "glow_cyan", 10, chamfer=0.001, lv=0)
    # display: glowing plate tilted to the rider
    m = trs(HEAD + Vector((0, 0.0815, 0.014)), (-38, 0, 0))
    q = Pen(g, m)
    q.box((0, 0, 0), (0.150, 0.070, 0.016), "graphite_dark", bevel=0.006, lv=1)
    q.box((0, 0, -0.006), (0.128, 0.052, 0.008), "dial", bevel=0.002, lv=1)
    for i in range(5):
        h = 0.010 + 0.006 * i
        q.box((-0.040 + i * 0.014, -0.016 + h / 2, -0.0105), (0.008, h, 0.0032), "glow_cyan", bevel=0, lv=0)
    q.lathe((0.038, 0.0, -0.010), (0, 0, -1), [(0.0195, -0.003), (0.012, 0.0025), (0, 0.0035)], "glow_mint", 16, lv=0)


def elevon_frame(s):
    """Hinge line of the elevon behind the inner trailing edge: start, end, outward back direction."""
    a = Vector((s * 0.660, 0, WING.z(0.660, 0.985)))
    b = Vector((s * 1.240, 0, WING.z(1.240, 0.985)))
    a.y = WING.point(0.660, 0.99, 0).y
    b.y = WING.point(1.240, 0.99, 0).y
    along = (b - a).normalized()
    back = Vector((0, 1, 0)).cross(along).normalized()
    if back.z > 0:
        back = -back
    return a, b, along, back


def elevon(r, g, s):
    a, b, along, back = elevon_frame(s)

    def fn(u, v):
        p = a.lerp(b, u)
        return p + back * (0.020 + 0.150 * v * (1 - 0.25 * (2 * u - 1) ** 2)) + Vector((0, 0.0035 - 0.0135 * v, 0))                  # front edge clear of the wing skin it reaches over
    patch(g, numeric(fn), 10, 3, 0.022, "petrol")
    p = Pen(g)
    p.tube(a + along * 0.020, b - along * 0.020, 0.0125, "graphite", 6, lv=1)
    if r.lod < 2:
        edge = [fn(u / 10, 1.0) for u in range(11)]
        edge[0], edge[-1] = beyond(edge[1], edge[0], 0.003), beyond(edge[-2], edge[-1], 0.003)
        g.add(K.geo_sweep(edge, circle(0.0060, 5 if r.lod == 0 else 3)), None, "glow_cyan", keep=True)


def elevon_axis(s):
    a, b, along, back = elevon_frame(s)
    ax = back.cross(Vector((0, 1, 0)))       # + turns the trailing edge up
    return tuple(ax.normalized())


def tail(r, b):
    """Dorsal fin and the elevon hinge fairings."""
    side = Pen(b, bone_frame((0, 0, 0), Z, Y, X))
    fin_poly = [(-1.240, 0.840), (-1.300, 0.900), (-1.400, 0.955), (-1.470, 0.960), (-1.520, 0.900), (-1.540, 0.760), (-1.300, 0.780)]
    side.plate(fin_poly, -0.016, 0.016, "petrol", 0.008, 2, lv=2)
    side.plate([(-1.330, 0.880), (-1.410, 0.930), (-1.460, 0.932), (-1.490, 0.900), (-1.380, 0.870)], -0.0185, 0.0185, "aubergine", 0.002, lv=1)
    if r.lod < 2:
        line = [(0, 0.890 + 0.040 * math.sin(math.pi * i / 6), -1.290 - 0.200 * i / 6) for i in range(7)]
        b.add(K.geo_sweep([(0.0, y, z) for _, y, z in line], circle(0.006, 5)), None, "glow_cyan", keep=True)
    for s in (-1, 1):
        a, bb, along, back = elevon_frame(s)
        for e in (0.0, 1.0):
            c = a.lerp(bb, e) + along * (0.030 if e == 0 else -0.030)
            Pen(b).box(c + Vector((0, -0.001, 0.006 - 0.008 * e)), (0.030, 0.036, 0.060), "graphite", bevel=0.006, lv=1)


def tail_segment(r, g, i):
    a = TAIL[i]
    b = TAIL[i + 1] if i + 1 < len(TAIL) else Vector((0, 0.610, TAIL_END))
    ra = (0.050, 0.038, 0.027)[i]
    p = Pen(g)
    ball(g, a, ra * 1.05, "bone" if i else "safety", 14, lv=1)
    L = (a - b).length
    if i < 2:                                               # a cup round the next ball, its lip turned in
        rn = (0.038, 0.027)[i]
        prof = [(ra * 0.80, 0.0), (ra, L * 0.3), (rn * 1.12, L - rn * 0.10), (rn * 0.85, L - rn * 0.06)]
    else:
        prof = [(ra * 0.80, 0.0), (ra, 0.03), (ra * 0.6, 0.080), (0, 0.104 if r.lod < 2 else 0.112)]
    if r.lod == 2:                                          # no balls there: closed front, the end sits in the next segment
        prof = [(0, -ra * 0.35)] + prof[1:3] + ([(rn * 0.20, L + rn * 0.1)] if i < 2 else prof[3:])
    p.lathe(a, b - a, prof, "petrol" if i < 2 else "petrol_dark", 16, lv=2)
    p.band(a, b - a, ra * (0.87 if i < 2 else 0.64), ra * 1.06, L * 0.55, L * 0.55 + 0.012, "glow_cyan" if i < 2 else "bone", 16, lv=0)
    if i == 2:
        side = Pen(g, bone_frame((0, 0, 0), Z, Y, X))
        side.plate([(-1.800, 0.616), (-1.860, 0.700), (-1.885, 0.700), (-1.870, 0.616), (-1.885, 0.530), (-1.860, 0.530)], -0.008, 0.008, "petrol", 0.003, lv=1)
        ball(g, (0, 0.610, TAIL_END + 0.010), 0.014, "glow_cyan", 12, lv=1)


# ------------------------------------------------------------------ stage parts
def side_pods(r, g):
    """Stage 1 (800 m3): two membrane cargo capsules on the wing roots."""
    for s in (-1, 1):
        c = Vector((s * 0.840, 0.845, -0.480))
        prof = [(0, -0.380), (0.050, -0.372), (0.090, -0.340), (0.115, -0.280), (0.125, -0.180), (0.126, 0.080), (0.118, 0.200), (0.094, 0.290), (0.056, 0.345), (0, 0.360)]
        blob(g, c, Z, prof, "pearl", 22)
        p = Pen(g)
        for z in (-0.200, 0.020, 0.220):
            p.band(c, Z, 0.105 if z > 0.2 else 0.124, 0.134, z, z + 0.030, "petrol", 22, lv=1)
        # windows with the glowing cargo
        for a in (60, 120) if s > 0 else (60, 120):
            sector(g, c, Z, [(0.120, -0.170), (0.1305, -0.166), (0.1305, -0.012), (0.120, -0.008)], a - 18, a + 18, "glow_cyan", 3, lv=1)
            sector(g, c, Z, [(0.120, 0.050), (0.1305, 0.054), (0.1305, 0.190), (0.120, 0.194)], a - 18, a + 18, "glow_cyan", 3, lv=1)
        p.lathe(c + Vector((0, 0, 0.355)), Z, [(0.034, -0.008), (0.022, 0.016), (0, 0.020)], "safety", 14, lv=1)
        p.lathe(c + Vector((0, 0, -0.375)), (0, 0, -1), [(0.046, -0.008), (0.030, 0.012), (0, 0.016)], "glow_cyan", 14, lv=1)
        # bone straps into the wing
        for z in (-0.130, 0.170):
            pts = [(c.x - s * 0.150, 0.735, c.z + z), (c.x - s * 0.120, 0.860, c.z + z), (c.x, 0.990, c.z + z), (c.x + s * 0.120, 0.860, c.z + z), (c.x + s * 0.150, 0.725, c.z + z)]
            p.bar(pts, 0.012, "bone", 0.06, 6, lv=1)


def rear_store(r, g):
    """Stage 2 (1600 m3): egg-shaped cargo store on the rear deck."""
    c = Vector((0, 0.975, -0.950))
    prof = [(0, -0.300), (0.080, -0.288), (0.140, -0.240), (0.170, -0.150), (0.178, 0.000), (0.168, 0.130), (0.130, 0.230), (0.070, 0.290), (0, 0.305)]
    blob(g, c, Z, prof, "pearl", 26, (1.45, 1.0))
    p = Pen(g)
    wide = lambda z: next(p0[0] + (p1[0] - p0[0]) * (z - p0[1]) / (p1[1] - p0[1]) for p0, p1 in zip(prof, prof[1:]) if z <= p1[1])
    for k in (0, 1, 3, 4):                                  # hoops follow the egg: rims below its skin, crest 4 mm above
        z = -0.200 + k * 0.100
        blob(g, c + Vector((0, 0, z)), Z, [(wide(z + d) + h, d) for d, h in ((-0.014, -0.005), (-0.006, 0.004), (0.006, 0.004), (0.014, -0.005))],
             "petrol" if k % 2 == 0 else "bone", 26, (1.45, 1.0), lv=1)

    # membrane window on top, laid on the egg: rows (radius, height above its skin), squashed to an oval
    def on_egg(rows, color, n, lv):
        if r.lod > lv:
            return
        n, geo = g._n(n), []
        for rad, up in rows:
            for q in range(n if rad else 1):
                w = 2 * math.pi * (q + 0.5) / n
                x, z = rad * 0.80 * math.cos(w), -0.010 + rad * 1.30 * math.sin(w)
                geo.append((c.x + x, c.y + math.sqrt(wide(z) ** 2 - (x / 1.45) ** 2) + up, c.z + z))
        faces = []
        for i in range(len(rows) - 1):
            for q in range(n):
                e = (q + 1) % n
                faces.append((i * n + q, i * n + e, (i + 1) * n + e, (i + 1) * n + q) if rows[i + 1][0] else (i * n + q, i * n + e, (i + 1) * n))
        add_open(g, geo, faces, color, n, Y)
    on_egg([(0.120, -0.010), (0.116, 0.0075), (0.060, 0.0095), (0, 0.0100)], "glow_cyan", 24, 2)
    on_egg([(0.150, -0.010), (0.146, 0.0080), (0.130, 0.0135), (0.114, 0.0050)], "bone", 24, 1)
    # feet on the deck
    for s in (-1, 1):
        for z in (-0.160, 0.130):
            p.box((s * 0.180, 0.860, c.z + z), (0.060, 0.090, 0.060), "graphite", bevel=0.010, lv=1)
            p.box((s * 0.2015, 0.896, c.z + z), (0.022, 0.030, 0.065), "safety", bevel=0.005, lv=0)
    p.hose([(0.000, 1.000, c.z + 0.300), (0.000, 1.030, c.z + 0.380), (0.000, 1.000, c.z + 0.420)], 0.012, "glow_cyan", 0.03, 8, lv=1)


def crown(r, g):
    """Stage 3 (25 % share, 50 m): emitter arch over the maw; the dish is a part of its own."""
    pts = [(-0.360, 0.835, 1.205, 0.040, 0.034), (-0.250, 0.945, 1.230, 0.036, 0.032), (-0.100, 1.010, 1.255, 0.034, 0.030), (0.0, 1.022, 1.262, 0.034, 0.030),
           (0.100, 1.010, 1.255, 0.034, 0.030), (0.250, 0.945, 1.230, 0.036, 0.032), (0.360, 0.835, 1.205, 0.040, 0.034)]
    limb(g, pts, "bone", 3, 2, 0.45, up=Z)
    p = Pen(g)
    for s in (-1, 1):
        p.lathe((s * 0.360, 0.820, 1.205), Y, [(0.056, -0.042), (0.050, 0.012), (0.032, 0.030), (0.008, 0.031)], "safety", 18, lv=1)
        for e, z in ((0.15, 1.212), (0.30, 1.242)):         # feet in the arch
            q = Vector((s * (0.360 - 0.360 * e * 1.8), 0.835 + 0.18 * math.sin(math.pi * e), z))
            crystal(g, q + Vector((0, 0.020, 0)), (s * 0.25, 1, 0.2), 0.016, 0.060, "glow_cyan", lv=1, tip="glow_ice")
    p.lathe((0, 1.022, 1.262), Z, [(0, -0.040), (0.050, -0.040), (0.058, -0.010), (0.050, 0.020), (0, 0.020)], "graphite", 20, lv=2)


def crown_dish(r, g):
    c = Vector((0, 1.022, 1.292))
    p = Pen(g)
    p.lathe(c, Z, [(0.020, -0.016), (0.072, -0.006), (0.080, 0.010), (0.070, 0.016), (0.034, 0.0064)], "petrol", 26, lv=2)
    p.lathe(c, Z, [(0.044, 0.0056), (0.030, 0.014), (0, 0.018)], "glow_cyan", 20, lv=2)
    for k in range(3):
        a = math.radians(90 + 120 * k)
        d = Vector((math.cos(a), math.sin(a), 0))
        crystal(g, c + d * 0.058 + Vector((0, 0, 0.012)), d * 0.4 + Vector((0, 0, 1)), 0.010, 0.040, "glow_ice", 5, lv=1)


def big_store(r, g):
    """Stage 4 (4000 m3): two long crystal tanks on the outer inner wings."""
    for s in (-1, 1):
        c = Vector((s * 1.280, 0.815, -0.300))
        prof = [(0, -0.460), (0.060, -0.440), (0.100, -0.390), (0.112, -0.300), (0.112, 0.300), (0.100, 0.380), (0.060, 0.430), (0, 0.445)]
        blob(g, c, Z, prof, "pearl", 6)
        sector_rows = (-0.270, -0.060, 0.150)
        for z in sector_rows:
            for a in range(0, 360, 60):
                if a in (240, 300):
                    continue
                sector(g, c, Z, [(0.104, z), (0.1155, z + 0.004), (0.1155, z + 0.180), (0.104, z + 0.184)], a + 12, a + 48, "glow_cyan", 1, lv=1)
        p = Pen(g)
        for z in (-0.300, -0.090, 0.120, 0.330):
            blob(g, c + Vector((0, 0, z)), Z, [(0.103, -0.016), (0.124, -0.008), (0.124, 0.008), (0.103, 0.016)], "petrol", 6, lv=1)
        p.lathe(c + Vector((0, 0, 0.440)), Z, [(0.040, -0.012), (0.026, 0.020), (0, 0.026)], "safety", 12, lv=1)
        crystal(g, c + Vector((0, 0, -0.455)), (0, 0, -1), 0.030, 0.090, "glow_cyan", lv=1, tip="glow_ice")
        for z in (-0.250, 0.250):
            a_, b_ = WING.chord(c.x)
            top = WING.point(c.x, (a_ - (c.z + z)) / (a_ - b_), 1)
            p.loft([[(c.x - 0.060, top.y - 0.010, c.z + z - 0.035), (c.x + 0.060, top.y - 0.010, c.z + z - 0.035), (c.x + 0.060, top.y - 0.010, c.z + z + 0.035), (c.x - 0.060, top.y - 0.010, c.z + z + 0.035)],
                    [(c.x - 0.040, c.y - 0.070, c.z + z - 0.025), (c.x + 0.040, c.y - 0.070, c.z + z - 0.025), (c.x + 0.040, c.y - 0.070, c.z + z + 0.025), (c.x - 0.040, c.y - 0.070, c.z + z + 0.025)]],
                   "graphite", 0.005, lv=1)


# ------------------------------------------------------------------ assembly
def build(r):
    b = r.part("Rumpf", pivot=(0, 0.700, 0))
    core(r, b), armour(r, b), maw(r, b), cage(r, b), saddle(r, b), wings(r, b), pylons(r, b), legs(r, b), tentacle_root(r, b), tail(r, b)
    collector_lens(r, b)

    kern(r, r.part("Kern", CORE, b))
    yoke(r, r.part("Lenker", HEAD, b))
    collector_ring(r, r.part("Ring", RING, b))
    vortex(r, r.part("Wirbel", MOUTH + Vector((0, 0, -0.240)), b))
    for k in range(6):
        petal(r, r.part(f"Maulblatt{k}", petal_hinge(k), b), k)
    for s, t in ((-1, "L"), (1, "R")):
        fin(r, r.part("Fuehler_" + t, mir(FIN, s), b), s)
        tip(r, r.part("Fluegelspitze_" + t, WING.point(s * SPLIT, 0.45, 0), b), s)
        a, bb, along, back = elevon_frame(s)
        elevon(r, r.part("Ruder_" + t, a.lerp(bb, 0.5), b), s)
        parent = b
        for i in range(4):
            seg = r.part(f"Tentakel_{t}{i}", mir(TENTACLE[i], s), parent)
            segment(r, seg, mir(TENTACLE[i], s), mir(TENTACLE[i + 1], s), (0.052, 0.042, 0.034, 0.027)[i], (0.044, 0.036, 0.028, 0.018)[i], (0.042, 0.034, 0.027, 0)[i])
            parent = seg
    for k, c in enumerate(PODS):
        g = r.part(f"Gondel{k}", c + Vector((0, BALL_UP, 0)), b)
        gondola(r, g, c)
        rotor(r, r.part(f"Schwebekissen{k}", c, g), c, 1 if c.x > 0 else -1)
    for name, h, fold in LEGS:
        leg(r, r.part("Stuetze_" + name, h, b), h, fold)
    parent = b
    for i in range(3):
        parent = r.part(f"Schwanz{i}", TAIL[i], parent)
        tail_segment(r, parent, i)

    side_pods(r, r.part("Seitenspeicher", (0, 0.845, -0.480), b, stage=1))
    rear_store(r, r.part("Heckspeicher", (0, 0.975, -0.950), b, stage=2))
    cr = r.part("Sammelkrone", (0, 1.022, 1.262), b, stage=3)
    crown(r, cr)
    crown_dish(r, r.part("Kronenrad", (0, 1.022, 1.292), cr))
    big_store(r, r.part("Grossspeicher", (0, 0.815, -0.300), b, stage=4))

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
        m("Ruder_" + t, "turn", elevon_axis(s), -20, 35, "elevon behind the inner trailing edge, + lifts its trailing edge: both up on braking, one each way in curves",
          [("Turn", 30, BRAKE, 10), ("Turn", 15 * s, STEER, 6)])
        for i in range(4):
            m(f"Tentakel_{t}{i}", "turn", X, -30, 20, f"gatherer tentacle segment {i} (pivot = its root joint, child of the one before). Row of the set "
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
    ("lod1", dict(target=MID, yaw=218, pitch=20, distance=6.4, stage=4, level=1)),
    ("lod2", dict(target=MID, yaw=218, pitch=20, distance=6.4, stage=4, level=2)),
)
# Geometry audit (fahrzeug_audit.py): right by design
AUDIT_ALLOW = (
    ("graze", "Rumpf", "Seitenspeicher", (0.9125, 0.767, -0.244), 0.080,
     "the wing vein runs in under the flank of the stage 1 capsule; only faces on the underside of the vein are concerned, turned to the wing"),
)
RIG = {"seat": list(SEAT_POINT), "eye": [0, 1.85, 0], "legFootY": 0.0, "groundClearance": 0.155, "petals": 6, "tentacleSegments": 4,
       "stages": {"1": "Seitenspeicher (800 m3)", "2": "Heckspeicher (1600 m3)", "3": "Sammelkrone + Kronenrad (25 %, 50 m)", "4": "Grossspeicher (4000 m3)"},
       "signals": "Always, Ridden, Parked, Speed, Steer, Throttle, Brake, Boost (VehicleRig); proposed: Collect (pulse when a pack is taken)"}
