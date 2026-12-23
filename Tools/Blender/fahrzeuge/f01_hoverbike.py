"""f01 hover bike (HoverBike): a squat, muscular mining bike of thick bent steel plates over a cast iron frame.

Two fat hover cushions stand in for the wheels. The front one hangs in a heavy angular fork that steers, the rear one in a
swing arm with two coil springs; both tilt on gimbals. A two-cylinder engine sits between them, twin lamp eyes look out below
orange lids, the tail kicks up over a jet with six petals. Bare worn metal, orange only as accent, cyan light.
Stage parts: Turbo (stage 1), Satteltasche_L/R (stage 2), Sprintmodul (stage 3).

Unity space, metres, z = driving direction, ground = y 0 (the hover cushions stay 0.39 m above it). Conventions: fahrzeug_kit.py.

The game has no rider pose: the crew figure stands upright in the origin and the first-person eye is at (0, 1.85, 0)
(VehicleBay: model = rider centre - 1.05 m; camera 0.8 m above that centre). The saddle is placed so that a SEATED rider of
1.8 m has his eyes exactly there; grips, pegs and gauge are sized for the mittens and boots of the crew figures.

The drawing helpers on top (Block, Tool) are shared with f02_hoverhauler.py: a Block is a faceted hull whose armour plates
follow its facets exactly on every level of detail, so nothing sags or seeps through.
"""
import math

from mathutils import Vector

from fahrzeug_kit import (K, X, Y, Z, Pen, axis_frame, bone_frame, fan, helix, patch, sector, shell, trs, turned)
from robot_kit import hexc

NAME = "HoverBike"
CATEGORY = "Vehicles"
DESCRIPTION = "Schwebe-Bike: zwei dicke Schwebekissen in Gabel und Schwinge, Zweizylinder, Schubduese mit sechs Klappen, Satteltaschen, Turbo. Pivot = Boden."
SIZE = 2.7
OLD_SIZE = (0.998, 1.120, 2.570)
AO_REACH = 0.22
PARTS = ("Schweber0", "Schweber1", "Lenker", "Lenkgabel", "Satteltasche_L", "Satteltasche_R", "Turbo", "Sprintmodul")
ANCHORS = ("Sitzpunkt", "Hand_L", "Hand_R", "Fuss_L", "Fuss_R", "Schubpunkt", "Schwebepunkt0", "Schwebepunkt1")

# Bare metals and leather of the two hover vehicles. In the game Art/IndustrialPalette turns the greys into steel and cast iron.
K.PALETTE.update({
    "steel_plate": (hexc("#B7B8B8"), K.PAINTED),
    "steel_shade": (hexc("#878A8E"), K.PAINTED),
    "cast": (hexc("#50555D"), K.PAINTED),
    "cast_dark": (hexc("#33373D"), K.PAINTED),
    "leather": (hexc("#5A4640"), K.JOINT),
    "leather_dark": (hexc("#3A2F2E"), K.JOINT),
})


# ================================================================== shared drawing helpers
def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


class Tool(Pen):
    """Pen with the thick shapes of this style."""

    def rivet(self, pos, axis, r=0.010, color="iron", lv=0):
        """Big round rivet head; its foot reaches into the plate it sits on."""
        if self.lod <= lv:
            n = 8 if self.lod == 0 else 6
            prof = [(r, -r * 0.45), (r, r * 0.25), (r * 0.62, r * 0.62), (0, r * 0.74)]
            self.p.add(turned(prof if self.lod == 0 else [prof[0], prof[1], prof[3]], n), axis_frame(self.at(pos), self.turn @ Vector(axis)), color, keep=True)

    def rivets(self, a, b, count, axis, r=0.010, color="iron", lv=0):
        a, b = Vector(a), Vector(b)
        for i in range(count):
            self.rivet(a + (b - a) * (i / max(1, count - 1)), axis, r, color, lv)

    def girder(self, points, color, up=Y, cut=0.26, lv=2, bevel=0.0):
        """Angular beam: rows (x, y, z, width across, height), straight between them, section = rectangle with cut corners."""
        if self.lod > lv:
            return
        verts, faces, rings = [], [], []
        pts = [Vector(p[:3]) for p in points]
        for i, p in enumerate(points):
            d0 = (pts[i] - pts[i - 1]).normalized() if i else (pts[1] - pts[0]).normalized()
            d1 = (pts[i + 1] - pts[i]).normalized() if i < len(pts) - 1 else d0
            t = (d0 + d1).normalized()
            side = t.cross(Vector(up)).normalized()
            top = side.cross(t)
            w, h, c = p[3] / 2, p[4] / 2, min(p[3], p[4]) * cut
            sec = [(w, h - c), (w - c, h), (c - w, h), (-w, h - c), (-w, c - h), (c - w, -h), (w - c, -h), (w, c - h)] if self.lod < 2 else [(w, h), (-w, h), (-w, -h), (w, -h)]
            rings.append([len(verts) + k for k in range(len(sec))])
            verts += [tuple(self.at(pts[i] + side * u + top * v)) for u, v in sec]
        m = len(rings[0])
        for a, b in zip(rings, rings[1:]):
            faces += [(a[k], a[(k + 1) % m], b[(k + 1) % m], b[k]) for k in range(m)]
        faces += [tuple(reversed(rings[0])), tuple(rings[-1])]
        self.p.add((verts, faces), None, color, bevel if self.lod == 0 else 0.0, 50.0, 1, keep=True)

    def lamp(self, pos, size, color="glow_cyan", frame="cast_dark", rot=(0, 0, 0), lv=2, rim=0.010):
        """Light bar in a dark frame lying in the local x-y plane, looking along z."""
        q = Tool(self.p, self.m @ trs(pos, rot))
        w, h, t = size
        q.box((0, 0, 0), (w + 2 * rim, h + 2 * rim, t * 2), frame, bevel=0.003, lv=1)
        q.box((0, 0, t * (0.75 if self.lod < 2 else 0.3)), (w, h, t * 1.5 if self.lod < 2 else t * 2.6), color, bevel=0, lv=lv)


class Block(Pen):       # a Pen only so that the audit names the line that draws the plate, not this class
    """Faceted hull along z, mirror-symmetric. Sections (z, top, shoulder y, lower y, bottom, half widths: top, shoulder, lower, bottom).
    Corners 0..7: bottom right, lower right, shoulder right, top right, top left, shoulder left, lower left, bottom left;
    facets 0 lower chamfer, 1 flank, 2 shoulder (right side), 3 top, 4..6 left side, 7 bottom. x0 shifts the hull sideways.
    A place on the surface is (s, t): s counts sections, t counts corners, both with fractions."""

    def __init__(self, sections, x0=0.0):
        self.zs = [q[0] for q in sections]
        self.x0 = x0
        self.rings = []
        for z, top, y1, y2, bot, wt, w1, w2, wb in sections:
            right = [(wb, bot), (w2, y2), (w1, y1), (wt, top)]
            self.rings.append([Vector((x0 + x, y, z)) for x, y in right] + [Vector((x0 - x, y, z)) for x, y in right[::-1]])

    def s_of(self, z):
        i = max(0, min(len(self.zs) - 2, next((k for k in range(len(self.zs) - 1) if z <= self.zs[k + 1]), len(self.zs) - 2)))
        return i + (z - self.zs[i]) / (self.zs[i + 1] - self.zs[i])

    def at(self, s, t):
        k = max(0, min(len(self.rings) - 2, int(math.floor(s + 1e-9))))
        i = int(math.floor(t + 1e-9))
        a, b = s - k, t - i
        p = lambda q, j: self.rings[q][j % 8]
        return (p(k, i) * (1 - b) + p(k, i + 1) * b) * (1 - a) + (p(k + 1, i) * (1 - b) + p(k + 1, i + 1) * b) * a

    def facet(self, k, i):
        a, b, c, d = self.at(k, i), self.at(k, i + 1), self.at(k + 1, i + 1), self.at(k + 1, i)
        n = (c - a).cross(d - b)
        mid = (a + b + c + d) / 4
        out = mid - Vector((self.x0, (self.rings[k][0].y + self.rings[k][3].y) / 2, mid.z))
        return (n if n.dot(out) > 0 else -n).normalized()

    def core(self, part, color, off=0.0, k0=0, k1=None, bevel=0.0, lv=2):
        """The closed body itself; off < 0 draws it smaller."""
        k1 = len(self.rings) - 1 if k1 is None else k1
        rows = []
        for k in range(k0, k1 + 1):
            c = Vector((self.x0, (self.rings[k][0].y + self.rings[k][3].y) / 2, self.zs[k]))
            row = []
            for p in self.rings[k]:
                d = p - c
                row.append(tuple(c + Vector((d.x + math.copysign(off, d.x), d.y + math.copysign(off, d.y), 0))))
            rows.append(row)
        Tool(part).loft(rows, color, bevel, 2, 30.0, lv)

    def frame(self, z, t, lift=0.0, s=1):
        """Local frame on the surface: u = forward, v = round the section (right side: up), w = outward; s = -1: left side."""
        q = self.s_of(z)
        k = max(0, min(len(self.rings) - 2, int(math.floor(q + 1e-9))))
        n = self.facet(k, int(math.floor(t)))
        o = self.at(q, t) + n * lift
        u = Vector((0, 0, 1)) - n * n.z
        u.normalize()
        v = u.cross(n)
        if v.dot(self.at(q, math.floor(t) + 0.9) - self.at(q, math.floor(t) + 0.1)) < 0:
            v = -v
        f = lambda w: Vector((w.x * s, w.y, w.z))
        return bone_frame(f(o), f(u), f(v), f(n))

    def panel(self, part, z0, z1, t0, t1, color, lift=0.014, gap=0.006, cut=0.022, bevel=0.007, sink=0.012, both=True, seg=2, lv=2):
        """Thick bent plate over the facets t0..t1 between two z (each a number or a pair: at t0, at t1 for a slanted edge).
        `gap` = distance kept from its borders, `cut` = chamfered corners."""
        lod = part.tool.lod
        if lod > lv:
            return
        z0 = z0 if isinstance(z0, tuple) else (z0, z0)
        z1 = z1 if isinstance(z1, tuple) else (z1, z1)
        ts = [t0] + [float(i) for i in range(int(math.floor(t0)) + 1, int(math.ceil(t1)))] + [t1]
        lo, hi = max(z0), min(z1)
        inner = [z for z in self.zs if lo + 0.012 < z < hi - 0.012]
        nz = len(inner) + 2
        across = [0.0]
        zm = (lo + hi) / 2
        for a, b in zip(ts, ts[1:]):
            across.append(across[-1] + (self.at(self.s_of(zm), b) - self.at(self.s_of(zm), a)).length)

        def near(t, e):
            """t moved by e metres round the section."""
            i = int(math.floor(t + (1e-6 if e > 0 else -1e-6)))
            w = (self.at(self.s_of(zm), i + 0.999) - self.at(self.s_of(zm), i)).length
            return t + e / max(w, 1e-4)
        ends = (near(t0, gap), near(t1, -gap))
        nodes = [ends[0]] + ts[1:-1] + [ends[1]]
        f_lo, f_hi = int(math.floor(t0 + 1e-6)), int(math.ceil(t1 - 1e-6)) - 1

        def normal(s, t):
            ks = {max(0, min(len(self.rings) - 2, int(math.floor(s - 1e-6)))), max(0, min(len(self.rings) - 2, int(math.floor(s + 1e-6))))}
            js = {max(f_lo, min(f_hi, int(math.floor(t - 1e-6)))), max(f_lo, min(f_hi, int(math.floor(t + 1e-6))))}
            ns = [self.facet(k, j) for k in ks for j in js]
            n = sum(ns, Vector()).normalized()
            return n, 1.0 / max(0.6, min(n.dot(q) for q in ns))

        cut = cut if lod < 2 else 0.0
        top, low = [], []

        def add(z, t):
            s = self.s_of(z)
            p, (n, k) = self.at(s, t), normal(s, t)
            top.append(p + n * lift * k)
            low.append(p - n * sink * k)
            return len(top) - 1
        grid, m = [], len(nodes)
        for c, t in enumerate(nodes):
            q = across[c] / max(1e-6, across[-1])
            a, b = z0[0] + (z0[1] - z0[0]) * q + gap, z1[0] + (z1[1] - z1[0]) * q - gap
            grid.append([add(z, t) for z in [a] + inner + [b]])
        corner = {}
        if cut:
            for c, r in ((0, 0), (0, nz - 1), (m - 1, 0), (m - 1, nz - 1)):
                t, dz = nodes[c], 1 if r == 0 else -1
                q = across[c] / max(1e-6, across[-1])
                z = (z0[0] + (z0[1] - z0[0]) * q + gap) if r == 0 else (z1[0] + (z1[1] - z1[0]) * q - gap)
                along = add(z + dz * cut, t)
                room = 0.45 * abs(across[1] - across[0] if c == 0 else across[-1] - across[-2])     # never past the next bend
                t2 = near(t, min(cut, room) if c == 0 else -min(cut, room))
                slope = ((z0[1] - z0[0]) if r == 0 else (z1[1] - z1[0])) * (cut / max(1e-6, across[-1])) * (1 if c == 0 else -1)
                corner[grid[c][r]] = (along, add(z + slope, t2))
        faces = []
        for c in range(m - 1):
            for r in range(nz - 1):
                loop = []
                quad = [(c, r), (c, r + 1), (c + 1, r + 1), (c + 1, r)]
                for j, (cc, rr) in enumerate(quad):
                    g = grid[cc][rr]
                    if g not in corner:
                        loop.append(g)
                        continue
                    along, round_ = corner[g]
                    before = quad[j - 1]
                    loop += [along, round_] if before[0] == cc else [round_, along]
                faces.append(tuple(loop))
        n = len(top)
        rim = {}
        for f in faces:
            for a, b in zip(f, f[1:] + f[:1]):
                rim[(a, b)] = True
        edge = [(a, b) for a, b in rim if (b, a) not in rim]
        every = faces + [tuple(n + i for i in reversed(f)) for f in faces] + [(b, a, n + a, n + b) for a, b in edge]
        for s in ((1, -1) if both else (1,)):
            part.add(([(p.x * s, p.y, p.z) for p in top + low], every), None, color, bevel if lod == 0 else 0.0, 32.0, seg, keep=True)


# ================================================================== the bike
STEER = Vector((0, 0.800, 0.440))                       # steering axis (vertical)
HEAD = Vector((0, 1.215, 0.440))                        # handlebar clamp, on the same axis
FRONT, REAR = Vector((0, 0.490, 0.800)), Vector((0, 0.490, -0.790))
AX = 0.476                                              # gimbal joints left and right
ARM = Vector((0, 0.610, -0.270))                        # pivot of the swing arm
JET = Vector((0, 0.935, -1.085))                        # hinge plane of the jet petals
PETAL_R = 0.122
GRIP = Vector((0.365, 1.270, 0.330))                    # centre of the right grip
EYE = Vector((0.088, 0.945, 0.930))                     # right lamp
LID_Z = 0.032                                           # turning axis of the lids in front of EYE
PEG = Vector((0.200, 0.520, -0.150))
STAND = Vector((0.185, 0.440, 0.150))
SHOCK = (0.262, 0.860, -0.405)                          # upper eye of the right spring
FLAP = Vector((0.240, 1.052, -1.030))
NACELLE = Vector((0.292, 0.955, 0.560))
GILL = Vector((0.196, 0.610, 0.335))

BODY = Block([                                          # z, top, shoulder, lower, bottom, half widths
    (-1.000, 1.056, 1.000, 0.870, 0.820, 0.090, 0.150, 0.146, 0.090), (-0.640, 1.040, 0.985, 0.860, 0.790, 0.110, 0.170, 0.160, 0.100),
    (-0.400, 1.000, 0.955, 0.845, 0.785, 0.105, 0.150, 0.146, 0.100), (0.020, 1.000, 0.955, 0.840, 0.775, 0.105, 0.150, 0.146, 0.100),
    (0.130, 1.116, 1.036, 0.862, 0.770, 0.110, 0.218, 0.186, 0.100), (0.320, 1.184, 1.090, 0.862, 0.770, 0.122, 0.250, 0.204, 0.105),
    (0.560, 1.146, 1.062, 0.866, 0.782, 0.116, 0.206, 0.184, 0.105), (0.900, 1.044, 1.000, 0.868, 0.828, 0.104, 0.166, 0.160, 0.105)])
ENGINE = Block([
    (-0.310, 0.640, 0.610, 0.500, 0.460, 0.100, 0.135, 0.130, 0.090), (-0.230, 0.670, 0.630, 0.480, 0.436, 0.120, 0.160, 0.156, 0.110),
    (0.120, 0.670, 0.630, 0.480, 0.436, 0.120, 0.160, 0.156, 0.110), (0.180, 0.650, 0.620, 0.490, 0.446, 0.110, 0.150, 0.146, 0.100)])


def frame(r, body):
    """Cast iron backbone with the armour on it."""
    BODY.core(body, "cast_dark")
    P = BODY.panel
    # tank: orange crown, steel shoulders bent down over the flanks
    P(body, 0.135, 0.560, 2.62, 4.38, "safety", 0.016, both=False, gap=0.005, cut=0.040)
    P(body, (0.225, 0.145), (0.490, 0.585), 0.72, 2.60, "steel_plate", 0.020, cut=0.036, bevel=0.010)
    # cowl over the lamps, cheeks beside them
    P(body, 0.572, 0.894, 2.30, 4.70, "steel_plate", 0.018, both=False, cut=0.040, bevel=0.009)
    P(body, (0.512, 0.605), 0.894, 0.72, 2.26, "steel_shade", 0.014, cut=0.026)
    P(body, 0.660, 0.860, 3.30, 3.70, "safety", 0.026, both=False, gap=0.0, cut=0.012, bevel=0.004, lv=1)
    # knee hollow, seat rail, tail
    P(body, 0.030, (0.208, 0.135), 0.80, 1.99, "cast", 0.024, cut=0.016, lv=1)
    P(body, -0.395, 0.015, 0.75, 1.99, "steel_shade", 0.012, cut=0.022)
    P(body, (-0.925, -0.960), (-0.440, -0.405), 0.75, 2.40, "steel_plate", 0.016, cut=0.034, bevel=0.008)
    P(body, -0.905, -0.650, 2.62, 4.38, "safety", 0.014, both=False, cut=0.030)
    b = Tool(body)
    for s in (-1, 1):
        for z, t in ((0.255, 1.30), (0.465, 1.30), (0.200, 2.36), (0.535, 2.36)):
            Tool(body, BODY.frame(z, t, 0.0195, s)).rivet((0, 0, 0), Z, 0.0135)
        for z, t in ((0.655, 1.22), (0.865, 1.22), (0.865, 1.82), (-0.355, 1.80), (-0.025, 1.80)):
            Tool(body, BODY.frame(z, t, 0.0135, s)).rivet((0, 0, 0), Z, 0.0120)
        for z, t in ((-0.895, 1.18), (-0.480, 1.18), (-0.905, 1.86), (-0.460, 1.86)):
            Tool(body, BODY.frame(z, t, 0.016, s)).rivet((0, 0, 0), Z, 0.0120)
        # light bars: flank of the tank, below the seat, tail
        Tool(body, BODY.frame(0.290, 1.56, 0.020, s)).lamp((0, 0, 0), (0.125, 0.030, 0.008))
        Tool(body, BODY.frame(-0.190, 1.52, 0.012, s)).lamp((0, 0, 0), (0.240, 0.026, 0.006), lv=1)
    # filler cap on the crown
    f = Tool(body, BODY.frame(0.225, 3.5, 0.016))
    f.tube((0, 0, -0.006), (0, 0, 0.012), 0.046, "cast", 16, lv=1)
    f.tube((0, 0, 0.010), (0, 0, 0.019), 0.030, "iron", 8, open=1, lv=0)
    # neck: sleeve of the steering column below, collar on the tank
    b.tube((0, 0.735, STEER.z), (0, 0.800, STEER.z), 0.078, "cast", 20, open=2, lv=1)
    b.tube((0, 1.120, STEER.z), (0, 1.208, STEER.z), 0.056, "cast", 18, 0.050, open=1, lv=1)


def nose(r, body):
    """Dark face with the twin lamps, a jaw guard below."""
    b = Tool(body)
    b.loft([[(-0.150, 0.868, 0.880), (0.150, 0.868, 0.880), (0.150, 0.996, 0.880), (0.092, 1.030, 0.880), (-0.092, 1.030, 0.880), (-0.150, 0.996, 0.880)],
            [(-0.140, 0.880, 0.944), (0.140, 0.880, 0.944), (0.140, 0.984, 0.944), (0.086, 1.012, 0.944), (-0.086, 1.012, 0.944), (-0.140, 0.984, 0.944)]], "cast_dark", 0.006, lv=2)
    for s in (-1, 1):
        c = mir(EYE, s)
        b.tube(c + Vector((0, 0, 0.011)), c + Vector((0, 0, 0.040)), 0.0635, "cast", 18, lv=1)
        b.ring(c, Z, 0.047, 0.062, 0.030, 0.056, "steel_plate", 18, 0.003, lv=1)
        b.lathe(c, Z, [(0.0485, 0.010), (0.0485, 0.046), (0.036, 0.058), (0, 0.064)] if r.lod < 2 else [(0.056, 0.006), (0.052, 0.048), (0, 0.062)], "glow_amber", 18, lv=2)
    b.box((0, 0.945, 0.950), (0.022, 0.090, 0.018), "glow_cyan", bevel=0, lv=1)
    # jaw: orange bull bar
    b.girder([(-0.138, 0.900, 0.850, 0.034, 0.052), (-0.160, 0.868, 0.930, 0.036, 0.056), (-0.090, 0.856, 0.985, 0.036, 0.056), (0.090, 0.856, 0.985, 0.036, 0.056),
              (0.160, 0.868, 0.930, 0.036, 0.056), (0.138, 0.900, 0.850, 0.034, 0.052)], "safety")
    for s in (-1, 1):
        b.rivet((s * 0.060, 0.856, 1.002), Z, 0.010)


def gauge_frame():
    """Dashboard frame: x = rider's right, y = up the panel, z = out of the panel towards his eyes."""
    c = Vector((0, 1.205, 0.590))
    w = (Vector((0, 1.85, 0.0)) - c).normalized()
    return bone_frame(c, Vector((1, 0, 0)), Vector((0, -w.z, w.y)), w)


GAUGE_AXIS = tuple((Vector((0, 1.85, 0.0)) - Vector((0, 1.205, 0.590))).normalized())


def cockpit(r, body):
    """One big round gauge between two display bars, a short armoured windscreen."""
    b = Tool(body)
    g = Tool(body, gauge_frame())
    g.plate([(-0.144, -0.036), (-0.124, -0.058), (0.124, -0.058), (0.144, -0.036), (0.144, 0.034), (0.122, 0.054), (0.050, 0.074), (-0.050, 0.074), (-0.122, 0.054), (-0.144, 0.034)], -0.042, -0.002, "cast", 0.008, 2, lv=2)
    g.ring((0, 0, -0.006), Z, 0.054, 0.069, 0, 0.022, "safety", 22, 0.003, lv=1)
    g.tube((0, 0, -0.004), (0, 0, 0.0095), 0.0555, "dial", 22, chamfer=0, open=1, lv=1)
    for k in range(9):
        a = math.radians(210 - 30 * k)
        m = trs((math.cos(a) * 0.045, math.sin(a) * 0.045, 0.0105), (0, 0, 210 - 30 * k))
        Tool(body, g.m @ m).box((0, 0, 0), (0.012, 0.0045, 0.004), "glow_red" if k > 6 else "glow_cyan", bevel=0, lv=0)
    for s in (-1, 1):
        g.lamp((s * 0.106, 0.004, -0.002), (0.028, 0.066, 0.005), "glow_cyan" if s > 0 else "glow_mint", lv=1, rim=0.008)
    # windscreen: three flat panes in a steel frame
    def pane(v, lift=0.0):
        """Outline of the screen at height share v, outer side of a sheet."""
        z, y, w = 0.775 - 0.135 * v, 1.062 + 0.268 * v, 1.0 - 0.10 * v
        return [Vector((x * w, y, z + d + lift)) for x, d in ((-0.186, -0.054), (-0.094, 0.0), (0.094, 0.0), (0.186, -0.054))]
    def sheet(v0, v1, t, color, lv):
        rows = []
        for v in (v0, v1):
            p = pane(v)
            back = [q + Vector((-math.copysign(0.8, q.x) * t if abs(q.x) > 0.12 else 0, 0, -t)) for q in p]
            rows.append([tuple(q) for q in p] + [tuple(q) for q in back[::-1]])
        b.loft(rows, color, 0.003 if t > 0.015 else 0.0, 1, 30.0, lv)
    sheet(0.0, 0.90, 0.010, "visor", 2)
    line = [pane(0.08)[0], pane(0.94)[0], pane(1.0)[1], pane(1.0)[2], pane(0.94)[3], pane(0.08)[3]]
    b.girder([tuple(p) + (0.022, 0.024) for p in line], "steel_plate", up=Z, cut=0.05, lv=1)
    b.girder([tuple(p) + (0.050, 0.040) for p in pane(0.10)], "cast", lv=1)
    for s in (-1, 1):
        b.hose([(s * 0.062, 1.110, 0.530), (s * 0.066, 1.176, 0.512), (s * 0.034, 1.178, 0.462)], 0.0085, n=6, lv=0)


def saddle(r, body):
    """Thick upholstery: rider's cushion, hump behind him, orange grab loop."""
    b = Tool(body)

    def cushion(rows, color, bevel, lv=2):
        """rows (z, bottom, top, half width at the bottom, half width at the top)"""
        b.loft([[(-w0, y0, z), (w0, y0, z), (w0 + 0.008, y0 + (y1 - y0) * 0.55, z), (w1, y1, z), (-w1, y1, z), (-w0 - 0.008, y0 + (y1 - y0) * 0.55, z)] for z, y0, y1, w0, w1 in rows], color, bevel, 2, 24.0, lv)
    cushion([(-0.640, 0.985, 1.060, 0.150, 0.130), (-0.440, 0.980, 1.040, 0.160, 0.140), (-0.060, 0.980, 1.036, 0.140, 0.120), (0.086, 0.990, 1.075, 0.100, 0.070)], "leather_dark", 0.010)
    for z0, z1, h0, h1, w0, w1 in ((-0.405, -0.268, 1.122, 1.112, 0.158, 0.156), (-0.256, -0.122, 1.111, 1.108, 0.155, 0.146), (-0.110, 0.056, 1.108, 1.128, 0.143, 0.098)):
        cushion([(z0, 1.018, h0, w0 + 0.010, w0 - 0.030), (z1, 1.018, h1, w1 + 0.010, w1 - 0.030)], "leather", 0.020)
    cushion([(-0.628, 1.022, 1.196, 0.146, 0.092), (-0.530, 1.022, 1.206, 0.160, 0.108), (-0.420, 1.022, 1.136, 0.166, 0.128)], "leather", 0.024)
    b.girder([(-0.158, 1.000, -0.560, 0.026, 0.030), (-0.162, 1.110, -0.668, 0.026, 0.030), (-0.112, 1.210, -0.712, 0.028, 0.032), (0.112, 1.210, -0.712, 0.028, 0.032),
              (0.162, 1.110, -0.668, 0.026, 0.030), (0.158, 1.000, -0.560, 0.026, 0.030)], "safety", up=Z, lv=1)


def engine(r, body):
    """Crankcase with two finned cylinders in a V, clutch cover, radiator cores behind the gills, brackets."""
    b = Tool(body)
    ENGINE.core(body, "cast", bevel=0.010)
    ENGINE.panel(body, -0.222, 0.112, 7.0, 8.0, "steel_shade", 0.012, both=False, cut=0.030, lv=1)
    # cylinders: four thick fins round a dark barrel, orange head
    for tilt, foot in ((-30, 0.014), (30, -0.112)):
        c = Tool(body, trs((0, 0.610, foot), (-tilt, 0, 0)))
        c.box((0, 0.110, 0), (0.200, 0.200, 0.105), "cast_dark", bevel=0, lv=2)
        for i in range(4):
            c.box((0, 0.070 + i * 0.030, 0), (0.372 - 0.010 * i, 0.018, 0.150), "steel_plate" if i % 2 else "steel_shade", bevel=0.005, lv=1)
        c.box((0, 0.194, 0), (0.350, 0.036, 0.138), "safety", bevel=0.010, seg=2, lv=1)
    # radiator in front
    b.box((0, 0.612, 0.253), (0.340, 0.205, 0.166), "cast_dark", bevel=0.012, lv=2)
    b.box((0, 0.612, 0.338), (0.290, 0.160, 0.014), "steel_shade", bevel=0.005, lv=1)
    for i in range(4):
        b.box((0, 0.557 + i * 0.037, 0.345), (0.250, 0.016, 0.014), "glow_cyan" if i in (1, 2) else "vent", bevel=0, lv=0 if i in (0, 3) else 1)
    b.box((0, 0.740, 0.262), (0.200, 0.080, 0.120), "cast_dark", bevel=0, lv=1)
    for s in (-1, 1):
        for i in range(4):
            b.box((s * 0.172, 0.610, 0.190 + i * 0.036), (0.014, 0.130, 0.018), "glow_cyan", bevel=0, lv=0)
        # clutch cover: big hexagon with a cyan eye
        c = Vector((s * 0.158, 0.556, 0.012))
        b.tube(c - Vector((s * 0.02, 0, 0)), c + Vector((s * 0.024, 0, 0)), 0.092, "steel_plate", 8, 0.084, chamfer=0.006, open=1, lv=2)
        b.ring(c, (s, 0, 0), 0.036, 0.056, 0.016, 0.036, "safety", 16, 0.003, lv=1)
        b.tube(c + Vector((s * 0.018, 0, 0)), c + Vector((s * 0.031, 0, 0)), 0.0375, "glow_cyan", 14, chamfer=0, open=1, lv=1)
        for k in range(4):
            a = math.radians(45 + 90 * k)
            b.rivet(c + Vector((s * 0.024, math.sin(a) * 0.065, math.cos(a) * 0.065)), (s, 0, 0), 0.0085)
        # brackets: foot peg, stand
        b.box((s * 0.172, 0.520, PEG.z), (0.054, 0.076, 0.094), "cast_dark", bevel=0.010, lv=1)
        b.box((s * 0.156, 0.458, STAND.z), (0.040, 0.062, 0.080), "cast_dark", bevel=0.008, lv=1)
        # swing arm bearing
        b.tube((s * 0.080, ARM.y, ARM.z), (s * 0.182, ARM.y, ARM.z), 0.062, "cast_dark", 16, lv=1)
        # spring tower: bracket out of the tail, upper seat and the damper tube
        x, y, z = SHOCK
        b.box((s * (x - 0.067), y + 0.024, z), (0.200, 0.044, 0.090), "cast", bevel=0.010, lv=1)
        b.tube((s * x, y + 0.006, z), (s * x, y - 0.012, z), 0.046, "safety", 16, lv=1)
        b.tube((s * x, y - 0.010, z), (s * x, y - 0.120, z), 0.022, "iron", 12, open=1, lv=1)
        # mounting rail of the saddlebags
        b.box((s * 0.176, 0.930, -0.735), (0.036, 0.040, 0.240), "cast", bevel=0.008, lv=1)


def tail(r, body):
    """Jet housing, winglets with upright tips, tail light."""
    b = Tool(body)
    q = lambda z: Vector((0, JET.y, z))
    rows = [(0.104, 0.950, "cast_dark"), (0.150, 0.930, "cast"), (0.166, 0.965, "steel_plate"), (0.166, 1.034, "cast"), (0.150, 1.076, "cast_dark"), (0.112, 1.076, "vent")]
    shell(body, q(0), (0, 0, -1), rows if r.lod < 2 else rows[:1] + rows[2:], 26)
    b.tube(q(-0.990), q(-1.002), 0.110, "vent", 20, chamfer=0, open=1, lv=2)
    for k in range(6 if r.lod == 0 else 0):
        a = math.radians(30 + 60 * k)
        d = Vector((math.cos(a), math.sin(a), 0))
        b.rivet(q(-1.000) + d * 0.1625, d, 0.0105)
    for s in (-1, 1):
        plane = [(s * 0.080, -0.925), (s * 0.200, -0.925), (s * 0.372, -0.950), (s * 0.372, -1.004), (s * 0.080, -1.004)]
        Tool(body, bone_frame((0, 1.052, 0), X, Z, Y)).plate(plane, -0.015, 0.015, "steel_plate", 0.006, 1, lv=2)
        side = Tool(body, bone_frame((s * 0.382, 0, 0), Z, Y, X))
        fin = [(-0.920, 0.996), (-0.920, 1.050), (-1.030, 1.250), (-1.130, 1.250), (-1.150, 1.224), (-1.080, 1.050), (-1.050, 0.996)]
        side.plate(fin, -0.016, 0.016, "safety", 0.008, 2, lv=2)
        side.plate([(-1.030, 1.140), (-1.046, 1.178), (-1.118, 1.178), (-1.102, 1.140)], -0.0205, 0.0205, "steel_plate", 0.002, lv=0)
        b.box((s * 0.382, 1.095, -0.946), (0.020, 0.088, 0.016), "glow_cyan", (-28.8, 0, 0), 0, lv=1)
        b.box((s * 0.382, 1.030, -1.066), (0.024, 0.060, 0.018), "glow_red", (24, 0, 0), 0, lv=1)
    # bearers of the sprint module
    for s in (-1, 1):
        b.box((s * 0.060, 1.062, -0.790), (0.030, 0.024, 0.170), "cast_dark", (2.6, 0, 0), 0.006, lv=1)
    b.tube((-0.130, 0.985, -0.690), (-0.112, 1.072, -0.690), 0.024, "cast", 12, 0.018, open=1, lv=1)


# ------------------------------------------------------------------ chassis
def fork(r, g):
    """Steering column with the angular arch over the front cushion; the cushion hangs in the sliders."""
    b = Tool(g)
    b.tube((0, 0.700, STEER.z), (0, 0.845, STEER.z), 0.056, "cast_dark", 18, open=2, lv=2)
    b.box((0, 0.727, 0.446), (0.230, 0.064, 0.134), "cast", bevel=0.014, seg=2, lv=2)
    for s in (-1, 1):
        b.girder([(s * 0.060, 0.722, 0.446, 0.094, 0.060), (s * 0.215, 0.722, 0.462, 0.094, 0.060), (s * 0.392, 0.722, 0.592, 0.084, 0.060), (s * AX, 0.716, 0.712, 0.080, 0.064),
                  (s * AX, 0.716, 0.850, 0.080, 0.064)], "steel_plate")
        b.girder([(s * 0.236, 0.748, 0.477, 0.050, 0.020), (s * 0.376, 0.748, 0.580, 0.046, 0.020)], "safety", lv=1)
        b.rivet((s * 0.258, 0.757, 0.493), Y, 0.010)
        b.rivet((s * 0.354, 0.757, 0.564), Y, 0.010)
        b.tube((s * AX, 0.640, FRONT.z), (s * AX, 0.752, FRONT.z), 0.049, "cast", 16, lv=2)
        b.tube((s * AX, 0.750, FRONT.z), (s * AX, 0.768, FRONT.z), 0.034, "safety", 8, open=1, lv=1)
        b.tube((s * AX, 0.560, FRONT.z), (s * AX, 0.664, FRONT.z), 0.027, "chrome", 14, open=3, lv=2)


def slider(r, g):
    b = Tool(g)
    for s in (-1, 1):
        b.tube((s * AX, 0.470, FRONT.z), (s * AX, 0.604, FRONT.z), 0.036, "steel_shade", 16, 0.034, lv=2)
        axle(b, s, FRONT)


def axle(b, s, c):
    """Gimbal joint of a hover cushion: fat orange drum with an iron cap."""
    b.drum((s * AX, c.y, c.z), X, 0.066, 0.082, "safety", 18, 0)
    b.tube((s * (AX + 0.038), c.y, c.z), (s * (AX + 0.056), c.y, c.z), 0.046, "cast", 8, open=1, lv=1)
    b.rivet((s * (AX + 0.056), c.y, c.z), (s, 0, 0), 0.018)


def swing(r, g):
    """Rear swing arm with the lower spring cups."""
    b = Tool(g)
    for s in (-1, 1):
        b.drum((s * (0.216 if r.lod < 2 else 0.190), ARM.y, ARM.z), X, 0.070, 0.076 if r.lod < 2 else 0.128, "safety", 18, 0)
        b.tube((s * 0.252, ARM.y, ARM.z), (s * 0.268, ARM.y, ARM.z), 0.048, "cast", 8, open=1, lv=1)
        b.girder([(s * 0.220, 0.606, -0.285, 0.056, 0.088), (s * 0.222, 0.596, -0.375, 0.056, 0.086), (s * 0.400, 0.545, -0.505, 0.058, 0.082), (s * AX, 0.496, -0.650, 0.058, 0.080),
                  (s * AX, 0.490, -0.800, 0.058, 0.080)], "steel_plate")
        b.girder([(s * 0.322, 0.612, -0.448, 0.034, 0.022), (s * 0.386, 0.592, -0.495, 0.034, 0.022)], "safety", lv=1)
        axle(b, s, REAR)
        x, y, z = SHOCK
        b.ring((s * x, 0.616, z), Y, 0.0420, 0.0500, 0, 0.056, "cast", 16, lv=1)
        b.tube((s * x, 0.622, z), (s * x, 0.641, z), 0.0450, "cast_dark", 16, chamfer=0, lv=1)
        b.tube((s * x, 0.636, z), (s * x, 0.757, z), 0.012, "chrome", 10, 0.0080, open=1, lv=0)


def pod(r, g, c, mid, k=1.0, kh=1.0, stub=(-1, 1), stub_to=0.4335):
    """Hover cushion: fat steel tyre with a cyan seam all round, clamped by bumper blocks; stator with the motor inside.
    k, kh scale radius and height (the hauler uses the same cushion), mid = direction of the orange bumper, stub = sides with a
    gimbal stub, stub_to = where the stub ends (share of k)."""
    b = Tool(g)
    rows = [(0.300, -0.058, "cast_dark"), (0.322, -0.086, "cast"), (0.382, -0.086, "steel_shade"), (0.414, -0.056, "steel_shade"), (0.414, -0.020, "cast_dark"), (0.402, -0.016, "glow_cyan"),
            (0.402, 0.010, "cast_dark"), (0.414, 0.014, "steel_plate"), (0.414, 0.066, "steel_plate"), (0.382, 0.102, "cast"), (0.328, 0.102, "cast_dark"), (0.300, 0.074, "cast_dark")]
    if r.lod == 2:
        rows = [(0.310, -0.086, "steel_shade"), (0.410, -0.060, "steel_shade"), (0.410, -0.020, "glow_cyan"), (0.410, 0.012, "steel_plate"), (0.410, 0.066, "steel_plate"), (0.374, 0.102, "cast"), (0.310, 0.100, "cast_dark")]
    shell(g, c, Y, [(a * k, h * kh, q) for a, h, q in rows], 44 if r.lod < 2 else 50)
    lip = [(0.396, -0.072), (0.420, -0.064), (0.4285, -0.052), (0.4285, 0.070), (0.390, 0.115), (0.336, 0.115), (0.336, 0.090), (0.396, 0.040)]
    small = [(0.396, -0.062), (0.4235, -0.054), (0.4235, 0.068), (0.387, 0.110), (0.346, 0.110), (0.346, 0.090), (0.396, 0.040)]
    sector(g, c, Y, [(x * k, h * kh) for x, h in lip], mid - 17, mid + 17, "safety", 4, lv=1, bevel=0.005 * k)
    for e in (-11, 11):
        d = Vector((math.sin(math.radians(mid + e)), 0, math.cos(math.radians(mid + e))))
        b.rivet(c + d * 0.4270 * k + Vector((0, 0.036 * kh, 0)), d, 0.0115 * k)
    if mid == 180 and k == 1:                           # stop light in the rear bumper
        b.box(c + Vector((0, -0.024, -0.4265)), (0.130, 0.034, 0.014), "glow_red", bevel=0, lv=1)
    for a in (45, 135, 225, 315):
        sector(g, c, Y, [(x * k, h * kh) for x, h in small], a - 5, a + 5, "cast", 1, lv=1)
    for s in stub:
        b.tube(c + Vector((s * 0.385 * k, 0, 0)), c + Vector((s * stub_to * k, 0, 0)), 0.044 * k, "cast", 16, open=1, lv=1)
        b.box(c + Vector((s * 0.4085 * k, 0, 0)), (0.030 * k, 0.110 * kh, 0.150 * k), "cast", bevel=0.010, lv=1)
    for i in range(3):
        a = math.radians(60 + 120 * i)
        d = Vector((math.sin(a), 0, math.cos(a)))
        b.girder([tuple(c + d * 0.050 * k + Vector((0, -0.052 * kh, 0))) + (0.050 * k, 0.030 * kh), tuple(c + d * 0.314 * k + Vector((0, -0.052 * kh, 0))) + (0.040 * k, 0.028 * kh)], "cast", lv=1)
    b.lathe(c, Y, [(0, -0.094 * kh), (0.050 * k, -0.094 * kh), (0.080 * k, -0.066 * kh), (0.080 * k, -0.020 * kh), (0, -0.020 * kh)], "cast", 16, lv=2)
    b.lathe(c, Y, [(0, -0.0985 * kh), (0.030 * k, -0.0985 * kh), (0.036 * k, -0.0900 * kh)], "glow_cyan", 12, lv=0)


def rotor(r, g, c, turn, k=1.0, kh=1.0, blades=6):
    b = Tool(g)
    fan(g, c + Vector((0, 0.024 * kh, 0)), Y, 0.064 * k, 0.288 * k, blades, (0.105 * k, 0.150 * k), (38 * turn, 20 * turn), "chrome", "safety", sweep=-14 * turn, thick=0.13)
    b.lathe(c, Y, [(0.060 * k, -0.017 * kh), (0.078 * k, -0.013 * kh), (0.078 * k, 0.040 * kh), (0.056 * k, 0.066 * kh), (0, 0.072 * kh)] if r.lod < 2 else
            [(0.078 * k, -0.024 * kh), (0.078 * k, 0.040 * kh), (0, 0.072 * kh)], "steel_plate", 16, lv=2)
    b.tube(c + Vector((0, 0.062 * kh, 0)), c + Vector((0, 0.084 * kh, 0)), 0.030 * k, "safety", 6, open=1, lv=1)


def light_ring(r, g, c, k=1.0, kh=1.0):
    """The glowing air cushion below the tyre: a fat cyan ring with dark breaks, so its turning can be seen."""
    rows = [(0.322, -0.072, "glow_cyan"), (0.334, -0.104, "glow_cyan"), (0.366, -0.104, "glow_cyan"), (0.378, -0.072, "glow_cyan")]
    shell(g, c, Y, [(a * k, h * kh, q) for a, h, q in rows], 40 if r.lod < 2 else 44)
    for i in range(4):
        sector(g, c, Y, [(0.318 * k, -0.074 * kh), (0.329 * k, -0.1075 * kh), (0.371 * k, -0.1075 * kh), (0.382 * k, -0.074 * kh)], i * 90 + 38, i * 90 + 52, "cast_dark", 2, lv=1)


# ------------------------------------------------------------------ rider's controls
def handlebar(r, g):
    b = Tool(g)
    b.tube((0, (1.164, 1.164, 1.135)[r.lod], HEAD.z), (0, 1.226, HEAD.z), 0.034, "cast_dark", 16, open=1, lv=2)
    b.box((0, 1.236, HEAD.z - 0.004), (0.170, 0.046, 0.082), "steel_plate", bevel=0.012, seg=2, lv=2)
    b.box((0, 1.258, HEAD.z - 0.004), (0.056, 0.014, 0.050), "safety", bevel=0.004, lv=1)
    for s in (-1, 1):
        b.rivet((s * 0.058, 1.258, HEAD.z - 0.004), Y, 0.012)
        bar = [(s * 0.040, 1.236, HEAD.z - 0.010), (s * 0.130, 1.246, HEAD.z - 0.016), (s * 0.225, GRIP.y, GRIP.z + 0.024), (s * 0.290, GRIP.y, GRIP.z), (s * 0.446, GRIP.y, GRIP.z)]
        b.bar(bar if r.lod < 2 else [bar[0], bar[1], bar[3], bar[4]], 0.0165, "iron", 0.05, 8, lv=2)
        b.box((s * 0.280, GRIP.y, GRIP.z), (0.040, 0.060, 0.060), "cast", bevel=0.010, lv=1)
        b.tube((s * 0.280, GRIP.y + 0.022, GRIP.z - 0.012), (s * 0.280, GRIP.y + 0.037, GRIP.z - 0.012), 0.012, "glow_cyan" if s > 0 else "glow_red", 10, chamfer=0, open=1, lv=0)
        # hand guard: bent steel plate in front of the mitten
        b.girder([(s * 0.262, GRIP.y, GRIP.z + 0.062, 0.018, 0.050), (s * 0.330, GRIP.y, GRIP.z + 0.098, 0.018, 0.088), (s * 0.430, GRIP.y, GRIP.z + 0.092, 0.018, 0.088),
                  (s * 0.486, GRIP.y, GRIP.z + 0.030, 0.018, 0.056)], "steel_plate", lv=1)
        b.box((s * 0.262, GRIP.y, GRIP.z + 0.040), (0.030, 0.036, 0.050), "cast", bevel=0.005, lv=1)
        b.box((s * 0.380, GRIP.y + 0.016, GRIP.z + 0.1005), (0.070, 0.022, 0.012), "safety", (0, s * 3.4, 0), 0.003, lv=1)
        b.tube((s * 0.433, GRIP.y, GRIP.z), (s * 0.4900, GRIP.y, GRIP.z), 0.021, "safety", 12, open=1, lv=1)
        # mirror: thick block on a bent stalk
        b.girder([(s * 0.254, GRIP.y + 0.014, GRIP.z + 0.012, 0.018, 0.018), (s * 0.282, 1.350, GRIP.z + 0.056, 0.016, 0.016), (s * 0.330, 1.398, GRIP.z + 0.052, 0.016, 0.016)], "cast", up=Z, lv=1)
        m = Tool(g, axis_frame(Vector((s * 0.366, 1.408, GRIP.z + 0.046)), Vector((-s * 0.14, 0.12, -1))))
        shape = [(-0.062, -0.020), (-0.044, -0.038), (0.044, -0.038), (0.062, -0.020), (0.062, 0.020), (0.044, 0.038), (-0.044, 0.038), (-0.062, 0.020)]
        m.plate(shape, -0.022, 0.008, "steel_shade", 0.006, lv=1)
        m.plate([(x * 0.80, y * 0.78) for x, y in shape], 0.004, 0.011, "chrome", 0, lv=0)
        b.hose([(s * 0.262, GRIP.y - 0.016, GRIP.z + 0.030), (s * 0.200, 1.232, GRIP.z + 0.128), (s * 0.095, 1.214, HEAD.z + 0.034), (s * 0.034, 1.204, HEAD.z + 0.010)], 0.0075, n=6, lv=0)
    grip(b, -1)                                         # the left grip is fixed, the right one is the throttle


def grip(b, s):
    prof = [(0.0140, 0.0), (0.0280, 0.0), (0.0280, 0.008)]
    for i in range(4):
        z = 0.016 + i * 0.029
        prof += [(0.0255, z), (0.0225, z + 0.005), (0.0225, z + 0.010), (0.0255, z + 0.015)]
    prof += [(0.0280, 0.128), (0.0280, 0.136), (0.0140, 0.136)]
    b.lathe((s * 0.301, GRIP.y, GRIP.z), (s, 0, 0), prof if b.lod == 0 else [(0.0140, 0.0), (0.0265, 0.0), (0.0265, 0.136), (0.0140, 0.136)], "rubber", 14, lv=1)


def lever(g, s):
    p = Vector((s * 0.290, GRIP.y, GRIP.z + 0.036))
    b = Tool(g)
    b.tube(p + Vector((0, -0.016, 0)), p + Vector((0, 0.018, 0)), 0.013, "iron", 10, lv=0)
    b.girder([(p.x, p.y, p.z - (0.020 if b.lod else 0.0), 0.016, 0.016), (s * 0.330, p.y, p.z + 0.026, 0.014, 0.016), (s * 0.420, p.y, p.z + 0.036, 0.014, 0.016)], "chrome", lv=1)


def lid(g, s):
    """Upper lamp lid: thick slice of a ball shell that turns about x through the lamp."""
    c = mir(EYE, s) + Vector((0, 0, LID_Z))
    ro, ri, lo, hi = 0.0860, 0.0745, 38.0, 128.0

    def fn(u, v):
        th, ph = math.radians(20 + 140 * u), math.radians(lo + (hi - lo) * v)
        n = Vector((math.cos(th), math.sin(th) * math.sin(ph), math.sin(th) * math.cos(ph)))
        return c + n * (ro + ri) / 2, n
    patch(g, fn, 8, 4, ro - ri, "safety")
    for e in (-1, 1):
        Tool(g).tube(c + Vector((e * 0.064, 0, 0)), c + Vector((e * 0.084, 0, 0)), 0.021, "cast", 10, chamfer=0, lv=0)


def gill(g, s):
    """Radiator cover: thick steel frame with three slats, hinged at its front edge."""
    b = Tool(g)
    x, z0, z1, y0, y1 = s * GILL.x, 0.166, 0.328, 0.526, 0.694
    if g.tool.lod == 2:
        b.box((x - s * 0.013, 0.610, (z0 + z1) / 2), (0.036, y1 - y0, z1 - z0), "steel_plate", bevel=0, lv=2)
        return
    b.box((x, y1 - 0.014, (z0 + z1) / 2), (0.018, 0.028, z1 - z0), "steel_plate", bevel=0.005, lv=1)
    b.box((x, y0 + 0.014, (z0 + z1) / 2), (0.018, 0.028, z1 - z0), "steel_plate", bevel=0.005, lv=1)
    for i in range(3):
        b.box((x, 0.610, z0 + 0.026 + i * 0.047), (0.012, 0.132, 0.036), "steel_shade", (0, s * 24, 0), 0.003, lv=1)
    b.tube((x, 0.535, GILL.z), (x, 0.685, GILL.z), 0.013, "safety", 10, lv=1)


def stand(g, s):
    b = Tool(g)
    p = mir(STAND, s)
    b.drum(p + Vector((s * 0.008, 0, 0)), X, 0.034, 0.042, "safety", 14, 0)
    foot = Vector((s * 0.262, p.y - 0.008, p.z - 0.415))
    b.girder([(p.x + s * 0.006, p.y, p.z - 0.010, 0.032, 0.042), (s * 0.214, p.y - 0.001, p.z - 0.130, 0.036, 0.038), (foot.x, foot.y, foot.z, 0.030, 0.030)], "steel_shade")
    b.tube(foot + Vector((0, 0, 0.014)), foot + Vector((0, 0, -0.006)), 0.034, "cast", 12, 0.046, open=2, lv=1)
    b.tube(foot + Vector((0, 0, -0.004)), foot + Vector((0, 0, -0.018)), 0.050, "rubber", 12, lv=1)


def peg(g, s):
    """Wide tread for the boots of the crew."""
    b = Tool(g)
    p = mir(PEG, s)
    b.drum(p + Vector((s * 0.008, 0, 0)), Z, 0.021, 0.076, "safety", 12, 0, lv=1)
    b.box(p + Vector((s * 0.086, 0.000, 0)), (0.128, 0.020, 0.080), "cast", bevel=0.006, lv=1)
    for i in range(3):
        b.box(p + Vector((s * (0.048 + i * 0.036), 0.012, 0)), (0.020, 0.012, 0.084), "rubber", bevel=0, lv=0)


# ------------------------------------------------------------------ jet
def petal(g, k):
    """One of six thick petals: iron leaf with a steel back plate and an orange lip."""
    a0 = 90 + 60 * k
    c, z, lod = Vector((0, JET.y, 0)), -JET.z, g.tool.lod
    # axis -z: the angle of the slice runs the other way round, the middle of the first one is on top
    sector(g, c, (0, 0, -1), [(0.1160, z - 0.003), (0.1360, z - 0.003 if lod < 2 else z - 0.012), (0.1360, z + 0.070), (0.1140, z + 0.168), (0.0980, z + 0.168), (0.1140, z + 0.070)], a0 - 27, a0 + 27, "cast", 4 if lod < 1 else 8, lv=2)
    sector(g, c, (0, 0, -1), [(0.1300, z + 0.014), (0.1450, z + 0.016), (0.1440, z + 0.068), (0.1310, z + 0.118), (0.1200, z + 0.116), (0.1300, z + 0.068)], a0 - 18, a0 + 18, "steel_plate", 3 if lod < 1 else 6, lv=1)
    sector(g, c, (0, 0, -1), [(0.1120, z + 0.140), (0.1260, z + 0.138), (0.1180, z + 0.172), (0.0960, z + 0.1725), (0.0960, z + 0.160), (0.1060, z + 0.158)], a0 - 28, a0 + 28, "safety", 4 if lod < 1 else 8, lv=1)


def petal_dir(k):
    """Direction of petal k seen from the jet axis (0 = top)."""
    a = math.radians(90 + 60 * k)
    return Vector((-math.cos(a), math.sin(a), 0))       # axis_frame of -z has its x axis at -x


def petal_axis(k):
    d = petal_dir(k)
    return (d.y, -d.x, 0)


# ------------------------------------------------------------------ stage parts
def turbo(r, g):
    """Stage 1: two fat turbines at the shoulders of the tank."""
    b = Tool(g)
    for s in (-1, 1):
        c = mir(NACELLE, s)
        rows = [(0.058, 0.190, "safety"), (0.070, 0.212, "safety"), (0.082, 0.212, "safety"), (0.092, 0.186, "safety"), (0.092, 0.140, "steel_plate"), (0.092, -0.040, "cast"), (0.070, -0.130, "cast"),
                (0.056, -0.166, "cast_dark"), (0.046, -0.150, "cast_dark"), (0.058, 0.110, "cast_dark")]
        shell(g, c, Z, rows if r.lod < 2 else [rows[0], rows[2], rows[4], rows[5], rows[7], rows[8]], 22)
        b.lathe(c, (0, 0, -1), [(0.0545, 0.100), (0.052, 0.146), (0.030, 0.172), (0, 0.180)], "glow_cyan", 14, lv=2)
        b.tube(c + Vector((0, 0, 0.116)), c + Vector((0, 0, 0.126)), 0.0590, "vent", 16, chamfer=0, open=1, lv=1)
        b.band(c, Z, 0.092, 0.1005, -0.030, 0.006, "cast", 22, lv=1)
        for k in range(4):
            a = math.radians(45 + 90 * k)
            d = Vector((math.cos(a), math.sin(a), 0))
            b.rivet(c + d * 0.0985 + Vector((0, 0, -0.012)), d, 0.009)
        b.box((s * 0.200, c.y, c.z + 0.050), (0.050, 0.070, 0.150), "cast_dark", bevel=0.010, lv=1)
        b.hose([(s * 0.300, c.y - 0.070, c.z + 0.020), (s * 0.296, c.y - 0.122, c.z + 0.010), (s * 0.240, c.y - 0.132, c.z - 0.050), (s * 0.150, c.y - 0.110, c.z - 0.080)], 0.021, "iron", 0.04, 8, lv=1)
        Tool(g, bone_frame(c + Vector((s * 0.0905, 0, 0.075)), Z, Y, X)).hazard((0, 0, 0), (0.090, 0.034, 0.006), 4)


def turbo_wheel(g, s):
    c = mir(NACELLE, s) + Vector((0, 0, 0.160))
    fan(g, c, Z, 0.014, 0.0560, 7, (0.022, 0.040), (46, 30), "chrome", sweep=14, thick=0.18, lv=1, fine=False)
    Tool(g).lathe(c, Z, [(0.018, -0.036), (0.020, 0.008), (0.012, 0.030), (0, 0.036)], "safety", 10, lv=1)


def case(b, s, rows, y0, y1, color, bevel, cut_low=0.0, cut_high=0.0, lv=2):
    """Box of the saddlebag: rows (z, inner x, outer x), corners cut below or above."""
    out = []
    for z, xi, xo in rows:
        sec = [(xi + cut_low, y0), (xo - cut_low, y0), (xo, y0 + cut_low), (xo, y1 - cut_high), (xo - cut_high, y1), (xi + cut_high * 0.5, y1), (xi, y1 - cut_high * 0.5), (xi, y0 + cut_low)]
        pts = []
        for p in sec:
            if not pts or (Vector(p) - Vector(pts[-1])).length > 1e-5:
                pts.append(p)
        if (Vector(pts[0]) - Vector(pts[-1])).length < 1e-5:
            pts.pop()
        out.append([(s * x, y, z) for x, y in pts])
    b.loft(out, color, bevel, 2, 32.0, lv)


def bag(r, g, s):
    """Stage 2: hard case; the lid is a part of its own."""
    b = Tool(g)
    case(b, s, [(-0.905, 0.218, 0.420), (-0.880, 0.214, 0.444), (-0.590, 0.214, 0.444), (-0.565, 0.218, 0.420)], 0.762, 0.964, "steel_plate", 0.007, cut_low=0.036)
    for z in (-0.830, -0.640):
        case(b, s, [(z - 0.026, 0.300, 0.4565), (z + 0.026, 0.300, 0.4565)], 0.750, 0.950, "safety", 0.004, cut_low=0.036, lv=1)
        b.box((s * 0.458, 0.905, z), (0.020, 0.044, 0.034), "cast", bevel=0.004, lv=1)
    f = Tool(g, bone_frame((s * 0.444, 0.868, -0.735), Z, Y, (s, 0, 0)))
    f.lamp((0, 0, 0), (0.060, 0.080, 0.006), lv=1)
    b.box((s * 0.330, 0.870, -0.907), (0.120, 0.034, 0.016), "glow_red", bevel=0, lv=1)
    b.box((s * 0.202, 0.930, -0.735), (0.040, 0.060, 0.170), "cast", bevel=0.008, lv=1)


def bag_lid(r, g, s):
    b = Tool(g)
    case(b, s, [(-0.908, 0.232, 0.424), (-0.884, 0.226, 0.452), (-0.586, 0.226, 0.452), (-0.562, 0.232, 0.424)], 0.970, 1.036, "steel_shade", 0.007, cut_high=0.030)
    b.tube((s * 0.219, 1.000, -0.850), (s * 0.219, 1.000, -0.620), 0.013, "cast", 10, lv=1)
    for z in (-0.830, -0.640):
        b.box((s * 0.456, 0.985, z), (0.016, 0.034, 0.036), "safety", bevel=0.004, lv=1)
    b.girder([(s * 0.340, 1.026, -0.795, 0.020, 0.014), (s * 0.340, 1.062, -0.775, 0.020, 0.014), (s * 0.340, 1.062, -0.695, 0.020, 0.014), (s * 0.340, 1.026, -0.675, 0.020, 0.014)], "cast", up=X, lv=0)


def sprint(r, g):
    """Stage 3: twin booster on the tail deck."""
    b = Tool(g)
    cy = 1.172
    b.loft([[(-0.092, 1.050, -0.730), (0.092, 1.050, -0.730), (0.060, 1.136, -0.765), (-0.060, 1.136, -0.765)],
            [(-0.092, 1.056, -0.890), (0.092, 1.056, -0.890), (0.060, 1.140, -0.880), (-0.060, 1.140, -0.880)]], "cast", 0.010, lv=2)
    for s in (-1, 1):
        c = Vector((s * 0.078, cy, -0.900))
        rows = [(0.028, -0.146, "steel_plate"), (0.066, -0.112, "steel_plate"), (0.074, -0.076, "steel_plate"), (0.074, 0.040, "safety"), (0.074, 0.076, "cast"), (0.050, 0.112, "cast_dark"),
                (0.066, 0.184, "vent"), (0.052, 0.184, "vent"), (0.034, 0.112, "vent")]
        shell(g, c, (0, 0, -1), rows if r.lod < 2 else [rows[0], rows[2], rows[4], rows[5], rows[6], rows[8]], 20)
        b.lathe(c, Z, [(0.034, 0.138), (0.026, 0.158), (0, 0.166)], "safety", 12, lv=1)
        b.lathe(c, (0, 0, -1), [(0.040, 0.108), (0.044, 0.132), (0.022, 0.166), (0, 0.176)], "glow_cyan", 14, lv=2)
        b.band(c, Z, 0.074, 0.0815, -0.022, 0.010, "cast", 20, lv=1)
        for a in (40,) if s > 0 else (140,):
            d = Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
            Tool(g, bone_frame(c, d, (0, 0, 1), Vector((-d.y, d.x, 0)))).plate([(0.066, 0.040), (0.106, -0.050), (0.106, -0.100), (0.060, -0.080)], -0.007, 0.007, "safety", 0.003, lv=1)
    b.box((0, cy + 0.042, -0.850), (0.072, 0.040, 0.150), "cast", bevel=0.010, lv=1)
    b.box((0, cy + 0.062, -0.850), (0.030, 0.010, 0.100), "glow_cyan", bevel=0, lv=1)


# ------------------------------------------------------------------ assembly
def build(r):
    body = r.part("Rumpf", pivot=(0, 0.900, 0))
    frame(r, body), nose(r, body), cockpit(r, body), saddle(r, body), engine(r, body), tail(r, body)

    fk = r.part("Lenkgabel", STEER, body)
    fork(r, fk)
    sl = r.part("Tauchgabel", (0, 0.690, FRONT.z), fk)
    slider(r, sl)
    g0 = r.part("Gondel0", FRONT, sl)
    pod(r, g0, FRONT, 0)
    rotor(r, r.part("Schweber0", FRONT, g0), FRONT, 1)
    light_ring(r, r.part("Ring0", FRONT, g0), FRONT)
    sw = r.part("Schwinge", ARM, body)
    swing(r, sw)
    g1 = r.part("Gondel1", REAR, sw)
    pod(r, g1, REAR, 180)
    rotor(r, r.part("Schweber1", REAR, g1), REAR, 1)
    light_ring(r, r.part("Ring1", REAR, g1), REAR)
    x, y, z = SHOCK
    for s, t in ((-1, "L"), (1, "R")):
        helix(r.part("Feder_" + t, (s * x, y - 0.012, z), body), (s * x, y - 0.012, z), (s * x, 0.648, z), 0.0340, 0.0078, 3.5, "safety", 8)

    bar = r.part("Lenker", HEAD, body)
    handlebar(r, bar)
    grip(Tool(r.part("Gasgriff", GRIP, bar)), 1)
    for s, t in ((-1, "L"), (1, "R")):
        lever(r.part("Hebel_" + t, (s * 0.290, GRIP.y, GRIP.z + 0.036), bar), s)
    q = Tool(r.part("Zeiger", gauge_frame().translation, body), gauge_frame())
    q.plate([(-0.0040, -0.012), (0.0040, -0.012), (0.0018, 0.040), (-0.0018, 0.040)], 0.0145, 0.0180, "glow_red", 0, lv=0)
    q.tube((0, 0, 0.0085), (0, 0, 0.0205), 0.0100, "safety", 10, chamfer=0.001, open=1, lv=0)

    for s, t in ((-1, "L"), (1, "R")):
        lid(r.part("Lid_" + t, mir(EYE, s) + Vector((0, 0, LID_Z)), body), s)
        gill(r.part("Kieme_" + t, (s * GILL.x, GILL.y, GILL.z), body), s)
        stand(r.part("Staender_" + t, mir(STAND, s), body), s)
        peg(r.part("Fussraste_" + t, mir(PEG, s), body), s)
        f = r.part("Bremsklappe_" + t, mir(FLAP, s), body)
        Tool(f, bone_frame((0, FLAP.y, 0), X, Z, Y)).plate([(s * 0.190, -1.030), (s * 0.352, -1.030), (s * 0.352, -1.140), (s * 0.206, -1.120)], -0.011, 0.011, "steel_shade", 0.004, lv=2)
        Tool(f).tube((s * 0.180, FLAP.y, FLAP.z), (s * 0.360, FLAP.y, FLAP.z), 0.019, "safety", 8, lv=1)

    for k in range(6):
        petal(r.part(f"Schubklappe{k}", Vector((0, JET.y, JET.z)) + petal_dir(k) * PETAL_R, body), k)
    w = r.part("Schubrad", (0, JET.y, -1.050), body)
    fan(w, (0, JET.y, -1.050), (0, 0, -1), 0.030, 0.1020, 9, (0.032, 0.052), (44, 28), "chrome", sweep=12, thick=0.16, lv=1, fine=False)
    Tool(w).lathe((0, JET.y, -1.050), (0, 0, -1), [(0.036, -0.050), (0.036, 0.008), (0, 0.018)], "safety", 14, lv=1)
    j = r.part("Schubkern", (0, JET.y, -1.081), body)
    Tool(j).lathe((0, JET.y, -1.081), (0, 0, -1), [(0, 0.026), (0.052, 0.026), (0.058, 0.044), (0.034, 0.100), (0, 0.140)], "glow_cyan", 14, lv=2)

    q = Tool(r.part("Antenne0", (-0.112, 1.072, -0.690), body))
    q.tube((-0.112, 1.062, -0.690), (-0.112, 1.110, -0.690), 0.013, "safety", 10, 0.008, lv=1)
    q.tube((-0.112, 1.100, -0.690), (-0.112, 1.480, -0.690), 0.0050, "cast_dark", 6, 0.0035, open=3, lv=1)
    q.tube((-0.112, 1.470, -0.690), (-0.112, 1.510, -0.690), 0.0130, "safety", 8, lv=1)

    tb = r.part("Turbo", (0, NACELLE.y, NACELLE.z), body, stage=1)
    turbo(r, tb)
    for s, t in ((-1, "L"), (1, "R")):
        turbo_wheel(r.part("Turborad_" + t, mir(NACELLE, s) + Vector((0, 0, 0.160)), tb), s)
        bg = r.part("Satteltasche_" + t, (s * 0.200, 0.968, -0.733), body, stage=2)
        bag(r, bg, s)
        bag_lid(r, r.part("Taschendeckel_" + t, (s * 0.219, 1.000, -0.733), bg), s)
    sprint(r, r.part("Sprintmodul", (0, 1.080, -0.790), body, stage=3))

    motions(r)
    r.anchor("Sitzpunkt", (0, 1.112, -0.230), body)
    for s, t in ((-1, "L"), (1, "R")):
        r.anchor("Hand_" + t, (s * GRIP.x, GRIP.y, GRIP.z), bar)
        r.anchor("Fuss_" + t, (s * (PEG.x + 0.075), PEG.y + 0.018, PEG.z), body)
        r.anchor("Turbopunkt_" + t, (s * NACELLE.x, NACELLE.y, NACELLE.z - 0.170), tb)
        r.anchor("Sprintpunkt_" + t, (s * 0.072, 1.168, -1.090), "Sprintmodul")
    r.anchor("Augpunkt", (0, 1.850, 0), body)
    r.anchor("Schubpunkt", (0, JET.y, JET.z - 0.170), body)
    r.anchor("Schwebepunkt0", FRONT - Vector((0, 0.104, 0)), g0)
    r.anchor("Schwebepunkt1", REAR - Vector((0, 0.104, 0)), g1)
    r.anchor("Lichtpunkt", (0, EYE.y, EYE.z + 0.090), body)


# Signals of the game's vehicle rig (Vehicles/VehicleRig.cs)
ALWAYS, RIDDEN, PARKED, SPEED, STEERING, THROTTLE, BRAKE, SPRINT = "always", "ridden", "parked", "speed", "steering", "throttle", "brake", "sprint"


def motions(r):
    """Axis, range and hint per moving part, plus the suggested rows (move, amount, signal) for Vehicles/VehicleMotions.cs."""
    m = r.motion
    m("Lenker", "turn", Y, -22, 22, "handlebar, + steers to the right", [("Turn", 22, STEERING)])
    m("Lenkgabel", "turn", Y, -22, 22, "fork with the front fan, follows the handlebar a little slower (ease 3 instead of 6)", [("Turn", 22, STEERING)])
    m("Tauchgabel", "slide", Y, -0.030, 0.030, "front suspension, + pushes the fan up into the fork: dives on braking, floats a little while riding",
      [("Slide", 0.025, BRAKE), ("Slide", -0.012, THROTTLE), ("Bob", 0.006, RIDDEN)])
    m("Gondel0", "turn", X, -14, 14, "front fan on its gimbal, + tips its front edge down: forward on throttle, back on braking",
      [("Turn", 12, THROTTLE), ("Turn", -12, BRAKE), ("Sway", 1.5, ALWAYS)])
    m("Gondel1", "turn", X, -14, 14, "rear fan, like Gondel0 with about 70 % of its angle", [("Turn", 9, THROTTLE), ("Turn", -9, BRAKE), ("Sway", 1.5, ALWAYS)])
    for i in (0, 1):
        m(f"Schweber{i}", "spin", Y, 0, 1400, "rotor; the old code turns it 60 deg/s parked and 360 deg/s ridden, faster looks better",
          [("Spin", 90, ALWAYS), ("Spin", 420, RIDDEN), ("Spin", 900, SPEED)])
        m(f"Ring{i}", "spin", Y, -90, 90, "light ring below the duct, slowly against the rotor (the old code turns it with the rotor)", [("Spin", -25, ALWAYS), ("Spin", -50, SPEED)])
    m("Schwinge", "turn", X, -5, 5, "rear suspension, + lifts the rear fan towards the body (spring compressed): squats on throttle",
      [("Turn", 3.5, THROTTLE), ("Turn", -3, BRAKE), ("Sway", 0.6, RIDDEN)])
    for t in "LR":
        m("Feder_" + t, "scale", Y, 0.93, 1.07, "coil spring, pivot = upper eye. No row needed: unscaled its lower end stays hidden in the cup of the swing arm. "
          "Exact: scale y = 1 - 0.0134 x Schwinge angle in degrees")
    m("Gasgriff", "turn", X, -40, 0, "throttle grip, - turns towards the rider", [("Turn", -40, THROTTLE)])
    m("Hebel_R", "turn", Y, 0, 14, "brake lever, + pulls it to the grip", [("Turn", 14, BRAKE)])
    m("Hebel_L", "turn", Y, -14, 0, "left lever, - pulls it to the grip", [("Turn", -14, BRAKE)])
    m("Zeiger", "turn", GAUGE_AXIS, -120, 120, "speed needle, + is clockwise for the rider; rest = straight up, so zero needs the constant row",
      [("Turn", -120, ALWAYS), ("Turn", 200, SPEED), ("Turn", 40, SPRINT)])
    for t in "LR":
        m("Lid_" + t, "turn", X, -15, 68, "lamp lid, + closes: half shut while parked, wide open on sprint (a blink would need a pulse signal)",
          [("Turn", 40, PARKED), ("Turn", -15, SPRINT)])
    m("Kieme_R", "turn", Y, -32, 0, "radiator gill, - opens outwards with speed, flutters on sprint", [("Turn", -26, SPEED), ("Sway", 4, SPRINT)])
    m("Kieme_L", "turn", Y, 0, 32, "mirror image of Kieme_R", [("Turn", 26, SPEED), ("Sway", 4, SPRINT)])
    for t in "LR":
        m("Staender_" + t, "turn", X, -90, 0, "stand leg: 0 = folded under the engine, -90 = foot on the ground (y 0.007 of the model)", [("Turn", -90, PARKED)])
    m("Fussraste_R", "turn", Z, 0, 50, "foot peg, + folds up while parked", [("Turn", 50, PARKED)])
    m("Fussraste_L", "turn", Z, -50, 0, "mirror image of Fussraste_R", [("Turn", -50, PARKED)])
    m("Bremsklappe_R", "turn", X, -25, 45, "air brake behind the winglet, + lifts its rear edge: both up on braking, against each other in curves",
      [("Turn", 45, BRAKE), ("Turn", 12, STEERING)])
    m("Bremsklappe_L", "turn", X, -25, 45, "like Bremsklappe_R, the steering part the other way", [("Turn", 45, BRAKE), ("Turn", -12, STEERING)])
    for k in range(6):
        m(f"Schubklappe{k}", "turn", petal_axis(k), 0, 24, "jet petal (0 = top, clockwise seen from behind), + opens; every petal has its own axis",
          [("Turn", 3, RIDDEN), ("Turn", 7, THROTTLE), ("Turn", 14, SPRINT)])
    m("Schubrad", "spin", Z, 0, 1800, "turbine wheel in the jet", [("Spin", 200, RIDDEN), ("Spin", 1400, THROTTLE)])
    m("Schubkern", "slide", Z, -0.075, 0.030, "glowing flame core: - pushes it out of the jet, + draws it in (dark jet while parked)",
      [("Slide", 0.030, PARKED), ("Slide", -0.035, THROTTLE), ("Slide", -0.040, SPRINT), ("Swell", 0.25, SPRINT)])
    m("Antenne0", "turn", X, -18, 18, "whip aerial, - bends it back: with speed, always trembling a little (a second Sway about z looks livelier)",
      [("Turn", -14, SPEED), ("Sway", 3, ALWAYS)])
    for t in "LR":
        m("Turborad_" + t, "spin", Z, 0, 1800, "compressor wheel of the turbo (stage 1)", [("Spin", 250, RIDDEN), ("Spin", 1300, SPEED)])
    m("Taschendeckel_R", "turn", Z, 0, 75, "lid of the case (stage 2), + opens. None of today's signals fits (it wants 'cargo is being moved'); leave it shut until there is one")
    m("Taschendeckel_L", "turn", Z, -75, 0, "mirror image of Taschendeckel_R")


# ------------------------------------------------------------------ preview and checks
OPEN = {"Lenkgabel": 20, "Lenker": 20, "Gondel0": 12, "Gondel1": 9, "Schwinge": 4, "Zeiger": 70, "Lid_L": -15, "Lid_R": -15, "Kieme_R": -30, "Kieme_L": 30, "Bremsklappe_L": 40,
        "Bremsklappe_R": 40, "Antenne0": -12, "Gasgriff": -30, "Taschendeckel_R": 70, "Taschendeckel_L": -70, **{f"Schubklappe{k}": 24 for k in range(6)}}
PARKED = {"Staender_L": -90, "Staender_R": -90, "Fussraste_R": 50, "Fussraste_L": -50, "Lid_L": 45, "Lid_R": 45}
POSES = {
    "offen": dict(turns=OPEN, slides={"Tauchgabel": (0, -0.02, 0), "Schubkern": (0, 0, -0.07)}),
    "bewegt": dict(turns={**OPEN, "Staender_L": -90, "Staender_R": -90}, slides={"Schubkern": (0, 0, -0.07)}),
    "gegen": dict(turns={"Lenkgabel": -22, "Lenker": -22, "Gondel0": -14, "Gondel1": -14, "Schwinge": -5, "Bremsklappe_L": -25, "Bremsklappe_R": -25, "Lid_L": 68, "Lid_R": 68}, slides={"Tauchgabel": (0, 0.03, 0)}),
    "geparkt": dict(turns=PARKED),
}
FIXED = ("Rumpf", "Lenkgabel", "Schwinge", "Turbo", "Satteltasche_L", "Satteltasche_R")
CLEAR = [(pose, part, others) for pose in ("offen", "gegen") for part, others in (
    ("Gondel0", ("Rumpf", "Lenkgabel", "Staender_L", "Staender_R", "Turbo")), ("Gondel1", ("Rumpf", "Satteltasche_L", "Satteltasche_R", "Staender_L", "Staender_R", "Schubklappe3")),
    ("Schweber0", ("Gondel0", "Ring0")), ("Schweber1", ("Gondel1", "Ring1")), ("Lenkgabel", ("Rumpf", "Turbo")), ("Lenker", ("Turbo", "Rumpf")), ("Schwinge", ("Satteltasche_L", "Satteltasche_R")),
    ("Bremsklappe_L", ("Schubklappe1", "Schubklappe2", "Schubklappe4", "Schubklappe5", "Sprintmodul", "Satteltasche_L")), ("Schubkern", ("Schubrad",)),
    ("Taschendeckel_R", ("Rumpf", "Sprintmodul")), ("Taschendeckel_L", ("Rumpf", "Sprintmodul")), ("Lid_R", ("Rumpf",)), ("Kieme_R", ("Lenkgabel",)),
    ("Schubklappe0", ("Sprintmodul", "Schubklappe1", "Schubklappe5")), ("Antenne0", ("Sprintmodul",)))] + \
    [("geparkt", "Staender_R", ("Gondel0", "Gondel1", "Schwinge")), ("geparkt", "Fussraste_R", ("Rumpf",))]

# Contacts that are the mechanism itself (fahrzeug_audit.py)
AUDIT_ALLOW = (
    ("motion", "Tauchgabel", "Lenkgabel", None, 0, "telescopic fork: the rod slides in its sleeve and its lower end dips into the closed joint drum, the brake hose into its box, out of sight"),
    ("motion", "Feder_?", "Schwinge", None, 0, "the coil only stretches together with the swing arm; alone its lower end sinks into the spring cup"),
    ("motion", "Schwinge", "Feder_?", None, 0, "the swing arm lifts the spring cup over the lower end of the coil, which stays hidden in the cup (see the hint of Feder_L/R)"),
)

# seated figure of 1.8 m (right side, mirrored for the left): eyes at the game's camera
RIDER = {"hip": (0, 1.205, -0.250), "chest": (0, 1.500, -0.135), "head": (0, 1.790, -0.050), "thigh": (0.105, 1.185, -0.220), "knee": (0.262, 1.010, 0.165), "ankle": (0.292, 0.610, -0.160),
         "toe": (0.300, 0.575, -0.020), "shoulder": (0.190, 1.560, -0.110), "elbow": (0.345, 1.340, 0.060), "hand": (0.365, 1.285, 0.320)}
MID = (0, 0.86, -0.02)
SHOTS = (
    ("vorne", dict(target=MID, yaw=218, pitch=16, distance=3.75, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=3, distance=3.75, stage=0)),
    ("hinten", dict(target=MID, yaw=38, pitch=20, distance=3.75, stage=0)),
    ("oben", dict(target=MID, yaw=90, pitch=78, distance=4.0, stage=0)),
    ("cockpit", dict(target=(0, 1.18, 0.42), yaw=24, pitch=38, distance=1.75, stage=0)),
    ("ausbau", dict(target=MID, yaw=142, pitch=18, distance=3.75, stage=3)),
    ("ausbau_hinten", dict(target=MID, yaw=-36, pitch=20, distance=3.75, stage=3)),
    ("bewegt", dict(target=MID, yaw=40, pitch=14, distance=3.75, stage=3, pose="bewegt")),
    ("bewegt_vorne", dict(target=MID, yaw=215, pitch=14, distance=3.75, stage=3, pose="bewegt")),
    ("geparkt", dict(target=MID, yaw=232, pitch=10, distance=3.75, stage=0, pose="geparkt")),
    ("fahrer", dict(target=(0, 1.02, 0), yaw=-112, pitch=8, distance=4.3, stage=1, dummy=True)),
    ("ich", dict(eye=(0, 1.85, 0.0), target=(0, 1.15, 1.0), fov=70, stage=1)),
    ("ich_bewegt", dict(eye=(0, 1.85, 0.0), target=(0, 1.15, 1.0), fov=70, stage=3, pose="offen")),
    ("unten", dict(target=(0, 0.75, 0), eye=(1.9, 0.12, 2.6), fov=32, stage=0)),
    ("duese", dict(target=(0, 0.95, -0.95), yaw=28, pitch=12, distance=1.9, stage=0)),
    ("nase", dict(target=(0, 0.85, 0.85), yaw=205, pitch=10, distance=2.0, stage=0)),
    ("lod1", dict(target=MID, yaw=218, pitch=16, distance=3.75, stage=3, level=1)),
    ("lod2", dict(target=MID, yaw=218, pitch=16, distance=3.75, stage=3, level=2)),
)
# Numbers the game needs besides the motion table
RIG = {"groundClearance": 0.386, "standFootY": 0.007, "springPerDegree": -0.0134, "petals": 6, "needleZero": -120, "needleFull": 120, "seat": [0, 1.112, -0.230], "eye": [0, 1.85, 0]}
