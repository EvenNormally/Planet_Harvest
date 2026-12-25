"""f05 drift collector · dimensions, joints, colours, the curve of the crescent and the surface of the boat (Unity space, metres)."""
import math

from mathutils import Vector

from fahrzeug_kit import K, Hull, hexc, smooth
from f05_form import mir

SHELL = 10                                               # Field Finish class "alien shell" (uv1.x = 11)
K.PALETTE.update({
    "moon": (hexc("#F0EDF3"), SHELL),                    # crescent and boat, upper side
    "moon_ice": (hexc("#CFE6EC"), SHELL),
    "moon_dusk": (hexc("#8FA9CF"), SHELL),
    "tide": (hexc("#2F5F86"), SHELL),                    # lower side, deep water
    "tide_deep": (hexc("#1B3A5C"), SHELL),
    "abyss": (hexc("#111E33"), K.JOINT),                 # joints, wells, inside of the throat
    "cushion": (hexc("#27496B"), K.JOINT),
    "cargo": (hexc("#A9EEF6"), K.CRYSTAL),
})
GLOW = "glow_cyan"

# ------------------------------------------------------------------ the axis the material travels: mouth, throat, heart
MOUTH = Vector((0, 0.680, 1.420))                        # centre of both gimbal rings of the mouth
MOUTH_R = (0.355, 0.420)                                 # outer gimbal ring, inner and outer radius
INNER_R = (0.262, 0.332)                                 # inner gimbal ring
FANGS, IRIS = 6, 7
FANG_R = 0.392                                           # hinges of the petals on the outer ring
FANG_Z = 0.074
IRIS_R = 0.292                                           # hinges of the iris blades on the inner ring
IRIS_Z = 0.084
THROAT = (                                               # rings of the throat: centre, inner radius, outer radius, half depth
    (Vector((0, 0.690, 1.088)), 0.302, 0.355, 0.060),
    (Vector((0, 0.708, 0.914)), 0.250, 0.302, 0.053),
    (Vector((0, 0.728, 0.758)), 0.200, 0.250, 0.046))
WHIRL = ((Vector((0, 0.690, 1.088)), 0.276), (Vector((0, 0.708, 0.914)), 0.226), (Vector((0, 0.728, 0.760)), 0.176))
HEART = Vector((0, 0.755, 0.435))
HEART_R = 0.098
CAGE_R = ((0.136, 0.158), (0.178, 0.203))                # two gimbal rings round the heart

# ------------------------------------------------------------------ rider
SEAT_POINT = Vector((0, 1.082, -0.270))
HEAD = Vector((0, 0.990, 0.095))                         # steering head
GRIP = Vector((0.315, 1.150, 0.300))
FOOT = Vector((0.585, 0.800, -0.020))
BACK = Vector((0, 1.035, -0.640))                        # hinge of the back leaf
LEAF = Vector((0.212, 0.980, -0.360))                    # hinge of the right saddle leaf

BOAT = Hull([                                            # z, top, waist, bottom, half width, exponents
    (0.235, 0.915, 0.755, 0.560, 0.195, 2.0, 2.0), (0.120, 0.955, 0.735, 0.470, 0.290, 2.1, 2.1), (-0.120, 0.982, 0.722, 0.425, 0.365, 2.3, 2.2),
    (-0.430, 0.985, 0.722, 0.425, 0.370, 2.3, 2.2), (-0.780, 0.968, 0.742, 0.495, 0.295, 2.2, 2.1), (-1.080, 0.940, 0.785, 0.610, 0.185, 2.0, 2.0),
    (-1.300, 0.918, 0.830, 0.735, 0.100, 2.0, 2.0)])
VALVE = Vector((0, 0.828, -1.375))                       # mouth of the stern valve
VALVES = 4
VALVE_R = 0.062
TAIL = Vector((0, 0.652, -1.330))                        # common root of the tail feathers
FEATHERS = 5

# ------------------------------------------------------------------ tide ring and lift lenses
RING = Vector((0, 0.290, -0.190))
RING_R = (0.780, 1.170)
LENS = (Vector((-1.370, 0.300, 0.930)), Vector((1.370, 0.300, 0.930)), Vector((-1.520, 0.300, -0.900)), Vector((1.520, 0.300, -0.900)))
LENS_R = ((0.236, 0.285), (0.182, 0.222), 0.166)         # outer ring, inner ring, rotor
LENS_LOW = 0.200                                         # lowest point of a lens at rest = the way it sinks to the ground

# suspension: a horn of the boat bends over the inner side of every lens, from its tip a bellows hangs down to a cup on the ring
LIFT_TRAVEL = (0.12, 0.10)                               # way of a lens towards the body / away from it
LIFT_PARKED, LIFT_BOB = 0.200, 0.006                     # what the ring moves besides: down to the ground while parked, breathing
STRUT_TOP = (Vector((0.950, 0.800, 0.930)), Vector((1.075, 0.815, -0.865)))      # right side, front and rear
STRUT_ARM = 0.375                                        # lower joint: this far inboard of the lens centre, ON the axis its ring tilts about
STRUT_SEAT = 0.065                                       # bellows begin this far from either joint


def strut_joints(k):
    """(joint on the horn, joint on the ring) of lens k."""
    c = LENS[k]
    s = 1 if c.x > 0 else -1
    return mir(STRUT_TOP[k // 2], s), c - Vector((s * STRUT_ARM, 0, 0))


def strut_stroke(k):
    """Metres the two joints come closer (fully in) and move apart (parked and hanging out)."""
    a, b = strut_joints(k)
    way = lambda y: (b + Vector((0, y, 0)) - a).length
    return round(way(0) - way(LIFT_TRAVEL[0] + LIFT_BOB), 3), round(way(-LIFT_TRAVEL[1] - LIFT_PARKED - LIFT_BOB) - way(0), 3)


# ------------------------------------------------------------------ the crescent
class Crescent:
    """Right half of the crescent as a smooth line with a section: rows (x, y, z, half width, half height, cant). Arc length runs
    from the horn at the mouth to the stern. Section axes: o outwards (level, then canted), u up."""
    ROWS = ((0.500, 0.680, 1.418, 0.040, 0.038, 0), (0.640, 0.678, 1.420, 0.062, 0.050, 0), (0.900, 0.664, 1.345, 0.108, 0.070, 3), (1.240, 0.648, 1.110, 0.165, 0.092, 6),
            (1.540, 0.652, 0.680, 0.222, 0.108, 9), (1.700, 0.680, 0.120, 0.262, 0.116, 11), (1.680, 0.722, -0.440, 0.258, 0.116, 14), (1.450, 0.772, -0.930, 0.216, 0.106, 18),
            (1.050, 0.818, -1.270, 0.160, 0.090, 22), (0.600, 0.850, -1.440, 0.108, 0.074, 24), (0.250, 0.862, -1.490, 0.066, 0.056, 24), (0.150, 0.864, -1.495, 0.050, 0.045, 24))

    def __init__(self):
        self.path = smooth(self.ROWS, 30)
        self.s = [0.0]
        for a, b in zip(self.path, self.path[1:]):
            self.s.append(self.s[-1] + (Vector(b[:3]) - Vector(a[:3])).length)
        self.length = self.s[-1]

    def row(self, d):
        d = min(max(d, 0.0), self.length)
        lo, hi = 0, len(self.s) - 1
        while hi - lo > 1:
            m = (lo + hi) // 2
            lo, hi = (m, hi) if self.s[m] <= d else (lo, m)
        t = (d - self.s[lo]) / max(1e-9, self.s[hi] - self.s[lo])
        return [a + (b - a) * t for a, b in zip(self.path[lo], self.path[hi])]

    def frame(self, d):
        """(centre, along, outwards, up, half width, half height) at arc length d."""
        r = self.row(d)
        t = (Vector(self.row(d + 0.02)[:3]) - Vector(self.row(d - 0.02)[:3])).normalized()
        o = t.cross(Vector((0, 1, 0))).normalized()
        u = o.cross(t)
        c, s = math.cos(math.radians(r[5])), math.sin(math.radians(r[5]))
        return Vector(r[:3]), t, o * c + u * s, u * c - o * s, r[3], r[4]

    def at(self, d, u, v):
        """Point of the section: u -1 (inner edge) … 1 (outer edge), v -1 … 1."""
        c, _, o, up, w, h = self.frame(d)
        return c + o * (u * w) + up * (v * h)


ARC = Crescent()
CUTS = (0.018, 0.150, 0.310, 0.480, 0.650, 0.820, 0.965) # borders of the six segments, share of the length
GAP = 0.046                                              # light between two segments
SEGMENTS = 6
CELLS = 5                                                # one storage cell on each of the segments 1 … 5 of a side


def segment_mid(i):
    return (CUTS[i] + CUTS[i + 1]) / 2 * ARC.length


def segment_pivot(i):
    return ARC.frame(segment_mid(i))[0]


def cell(k):
    """Storage cell k (even = right, odd = left, front to rear): foot on the crescent, scale, side, segment."""
    j, s = k // 2 + 1, 1 if k % 2 == 0 else -1
    d = segment_mid(j) + (0.0, -0.01, 0.0, 0.0, 0.0)[j - 1]
    u = -0.12
    w = ARC.frame(d)[4]
    c, q = ARC.at(d, u, 0.97), min(1.0, max(0.62, w / 0.24))
    # the well stands upright on a canted surface: lift it until the high side stays below its floor
    r = 0.118 * q
    high = max(ARC.at(d + r * math.sin(a), u + r / w * math.cos(a), 0.99 if abs(u + r / w * math.cos(a)) < 0.6 else 0.8).y for a in [math.radians(30 * i) for i in range(12)])
    c.y += max(0.0, high - c.y)
    return mir(c, s), q, s, j


# ribs between boat and crescent: control points (x, y, z, radius); the last one ends GAP2 before the crescent
RIB_AT = (0.330, 0.520, 0.755)                           # share of the crescent they point at


def rib(i):
    c, _, o, u, w, h = ARC.frame(RIB_AT[i] * ARC.length)
    end = c - o * (w + 0.060)
    if i == 0:
        pts = [(0.262, 0.770, 0.100, 0.060), (0.420, 0.835, 0.330, 0.054), (0.760, 0.850, 0.590, 0.044)]
    elif i == 1:
        pts = [(0.352, 0.780, -0.380, 0.064), (0.640, 0.880, -0.350, 0.058), (1.020, 0.868, -0.300, 0.046)]
    else:
        pts = [(0.262, 0.805, -0.840, 0.058), (0.500, 0.892, -0.985, 0.050), (0.830, 0.905, -1.020, 0.042)]
    way = (Vector(pts[-1][:3]) - end).normalized()
    mid = end + (Vector(pts[-1][:3]) - end) * 0.42 + Vector((0, 0.028, 0))
    return [Vector(p[:3]) for p in pts] + [mid, end], [p[3] for p in pts] + [0.032, 0.018], -way


FIN_AT = ((2, 0.445), (3, 0.560))                        # (segment that carries the fin, share of the crescent)

# ------------------------------------------------------------------ upgrades
SIDE = Vector((0.905, 0.905, -0.655))                    # centre of the right lantern (stage 1)
SIDE_R = (0.168, 0.200)
REAR = Vector((0, 1.080, -0.985))                        # lantern on the stern (stage 2)
REAR_R = (0.150, 0.140)
CROWN_R = (0.452, 0.500)                                 # stage 3: crescent of light over the mouth
SPIKES = 5
COLLAR = (0.560, 0.905)                                  # stage 4: collar above the rear half, shares of the crescent
BUBBLES = 8


def collar(t, s=1):
    """Point of the stage 4 collar and the direction outwards: t = 0 at the flank, 1 near the stern (the arc runs on through x = 0)."""
    d = (COLLAR[0] + (COLLAR[1] - COLLAR[0]) * t) * ARC.length
    c, _, o, u, w, h = ARC.frame(d)
    level = Vector((o.x, 0, o.z)).normalized()
    return mir(c + level * (w * 0.98 + 0.060) + Vector((0, 0.215 - 0.010 * t, 0)), s), mir(level, s)
