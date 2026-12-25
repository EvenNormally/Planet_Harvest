"""Shared parts of the two hover vehicles (f01_hoverbike.py, f02_hoverhauler.py): colours, drawing tools, hover cushion,
coil-over strut, barrel lamp with its lid, thrust nozzle and the seated rider used by the clearance checks.

Design language "Rohrrahmen und Spule" (tube frame and coil):
  * the machine is carried by welded steel tubes that stay visible; machined blocks hang in them, armour lies on top;
  * a hover cushion is an electric ring motor: a cast ring wound with coil packs over a glowing cyan gap, a polished inlet
    lip, a wire guard, a swept rotor and a light ring below. The bike has it in size 1, the hauler larger and taller;
  * lamps are glass barrels lying across with a turning cylinder shell as eyelid;
  * bare and dark steel everywhere, orange only on things one grabs, opens or must not touch, cyan = powered.

Unity space, metres. Not a vehicle module: build_fahrzeug.py is never called with it.
"""
import math
from fnmatch import fnmatchcase

from mathutils import Vector

from fahrzeug_kit import K, X, Y, Z, Pen, axis_frame, bone_frame, fan, sector, shell, trs, turned
from robot_kit import hexc

K.PALETTE.update({
    "steel_plate": (hexc("#B7B8B8"), K.PAINTED),
    "steel_shade": (hexc("#878A8E"), K.PAINTED),
    "cast": (hexc("#50555D"), K.PAINTED),
    "cast_dark": (hexc("#33373D"), K.PAINTED),
    "leather": (hexc("#5A4640"), K.JOINT),
    "leather_dark": (hexc("#3A2F2E"), K.JOINT),
    "rubble": (hexc("#8A6A55"), K.PAINTED),
    "rubble_dark": (hexc("#5F4A40"), K.PAINTED),
})


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


def side_frame(x, s=1):
    """Plates in the y-z plane: local x = z, local y = y, thickness along x, outwards on either side."""
    return bone_frame((x, 0, 0), Z, Y, (s, 0, 0))


def front_frame(z):
    return bone_frame((0, 0, z), X, Y, Z)


def level_frame(y):
    """Plates lying flat: local x = x, local y = z, thickness along y."""
    return bone_frame((0, y, 0), X, Z, Y)


class Tool(Pen):
    """Pen with the shapes of this family."""

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        """Shapes below 4.4 % of the vehicle's length (17 cm at most) keep sharp edges: the 32 extra triangles per box would go unseen."""
        if bevel and not self.lod:
            pts = [m @ Vector(v) for v in geo[0]]
            if max(max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3)) < min(0.044 * self.p.tool.size, 0.17):
                bevel = 0.0
        if self.lod and self.p.tool.size > 4:               # the hauler's edges are bare from level 1 on
            bevel = 0.0
        super().put(geo, m, color, bevel, angle, seg, lv)

    def tube(self, a, b, r, color, n=14, r1=None, chamfer=0.003, open=0, lv=None):
        super().tube(a, b, r, color, n, r1, chamfer if r > min(0.0125 * self.p.tool.size, 0.045) else 0, open, lv)

    def ring(self, c, axis, r_in, r_out, z0, z1, color, n=20, chamfer=0.002, lv=None):
        super().ring(c, axis, r_in, r_out, z0, z1, color, n, chamfer if r_out > min(0.020 * self.p.tool.size, 0.07) else 0, lv)

    def sub(self, m):
        return Tool(self.p, self.m @ m)

    def rivet(self, pos, axis, r=0.010, color="iron", lv=0):
        """Round head; its foot reaches into the plate it sits on."""
        if self.lod <= lv:
            self.p.add(turned([(r, -r * 0.80), (r * 0.9, r * 0.36), (0, r * 0.70)], 7 if self.lod == 0 else 5),
                       axis_frame(self.at(pos), self.turn @ Vector(axis)), color, keep=True)

    def nut(self, pos, axis, r=0.012, h=None, color="iron", lv=0):
        """Hexagon nut on a washer."""
        if self.lod > lv:
            return
        h = h or r * 0.8
        m = axis_frame(self.at(pos), self.turn @ Vector(axis))
        if r > min(0.004 * self.p.tool.size, 0.014):
            self.p.add(turned([(r * 1.35, -r * 0.4), (r * 1.35, r * 0.18), (0, r * 0.18)], 10), m, "steel_shade", keep=True)
            self.p.add(turned([(r, -r * 0.3), (r, r * 0.18 + h * 0.8), (r * 0.8, r * 0.18 + h), (0, r * 0.18 + h)], 6), m, color, keep=True)
        else:
            self.p.add(turned([(r, -r * 0.6), (r, h), (0, h)], 6), m, color, keep=True)

    def rivets(self, a, b, count, axis, r=0.010, color="iron", lv=0):
        a, b = Vector(a), Vector(b)
        for i in range(count):
            self.rivet(a + (b - a) * (i / max(1, count - 1)), axis, r, color, lv)

    def girder(self, points, color, up=Y, cut=0.26, lv=2, bevel=0.0):
        """Angular beam: rows (x, y, z, width across, height), straight between them, rectangle with cut corners."""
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
            sec = [(w, h - c), (w - c, h), (c - w, h), (-w, h - c), (-w, c - h), (c - w, -h), (w - c, -h), (w, c - h)] \
                if self.lod < 2 else [(w, h), (-w, h), (-w, -h), (w, -h)]
            rings.append([len(verts) + k for k in range(len(sec))])
            verts += [tuple(self.at(pts[i] + side * u + top * v)) for u, v in sec]
        m = len(rings[0])
        for a, b in zip(rings, rings[1:]):
            faces += [(a[k], a[(k + 1) % m], b[(k + 1) % m], b[k]) for k in range(m)]
        faces += [tuple(reversed(rings[0])), tuple(rings[-1])]
        self.p.add((verts, faces), None, color, bevel if self.lod == 0 else 0.0, 50.0, 1, keep=True)

    def pipe(self, points, r, color="iron", bend=0.05, n=8, lv=1, steps=3):
        """Bent steel tube with round corners; on level 2 a square one through the bare corners."""
        if self.lod > lv:
            return
        pts = [tuple(self.at(p)) for p in points]
        if self.lod < 2 and len(pts) > 2:
            pts = K.rounded_path(pts, bend, steps if self.lod == 0 else 1)
        self.p.add(K.geo_sweep(pts, K.circle(r, (n, max(5, n // 2), 4)[self.lod])), None, color, keep=True)

    def window(self, outer, inner, w0, w1, color, bevel=0.004, lv=1):
        """Plate with a hole: two outlines with the same number of corners in the local x-y plane, thickness along z."""
        n = len(outer)
        verts = [(u, v, w) for w in (w0, w1) for poly in (outer, inner) for u, v in poly]
        faces = []
        for k in range(n):
            j = (k + 1) % n
            faces += [(k, n + k, n + j, j), (2 * n + k, 2 * n + j, 3 * n + j, 3 * n + k), (k, j, 2 * n + j, 2 * n + k), (n + k, 3 * n + k, 3 * n + j, n + j)]
        self.put((verts, faces), self.m, color, min(bevel, abs(w1 - w0) * 0.3), 40.0, 1, lv)

    def lamp(self, pos, size, color="glow_cyan", frame="cast_dark", rot=(0, 0, 0), lv=1, rim=0.010):
        """Light bar in a dark frame lying in the local x-y plane, looking along z."""
        q = self.sub(trs(pos, rot))
        w, h, t = size
        q.box((0, 0, 0), (w + 2 * rim, h + 2 * rim, t * 2), frame, bevel=0.003, lv=lv)
        q.box((0, 0, t * 0.75), (w, h, t * 1.5), color, bevel=0, lv=lv)

    def arc(self, c, profile, a0, a1, color, n=6, lv=2, bevel=0.0, axis=X):
        """Slice of a turned ring about the x axis: angle 0 = forward (z), 90 = up. profile = (radius, x)."""
        if self.lod > lv:
            return
        n = max(1, int(round(n * (1.0, 0.5, 0.4)[self.lod])))
        m, c = len(profile), Vector(c)
        verts, faces = [], []
        for i in range(n + 1):
            a = math.radians(a0 + (a1 - a0) * i / n)
            verts += [tuple(self.at(c + Vector((x, r * math.sin(a), r * math.cos(a))))) for r, x in profile]
        for i in range(n):
            faces += [(i * m + k, i * m + (k + 1) % m, (i + 1) * m + (k + 1) % m, (i + 1) * m + k) for k in range(m)]
        faces += [tuple(range(m))[::-1], tuple(range(n * m, (n + 1) * m))]
        self.p.add((verts, faces), None, color, bevel if self.lod == 0 else 0.0, 50.0, 1, keep=True)

    def torus(self, c, axis, R, r, color, n=36, k=6, lv=1):
        """Closed wire ring."""
        if self.lod > lv:
            return
        k = k if self.lod == 0 else 4
        self.p.add(K.geo_torus(R, r, self.p._n(n), k), axis_frame(self.at(c), self.turn @ Vector(axis)), color, keep=True)


def around(centre, deg, r, h=0.0):
    """Point beside a vertical axis: 0 = +z, 90 = +x."""
    a = math.radians(deg)
    return Vector(centre) + Vector((math.sin(a) * r, h, math.cos(a) * r))


def slab(part, c, profile, a0, a1, color, n=4, lv=1, bevel=0.0):
    """Slice of a ring about the vertical axis; profile = (radius, height), angles like around()."""
    sector(part, c, Y, profile, a0, a1, color, n, lv, bevel)


# ================================================================== hover cushion
def cushion(r, g, c, mid, k=1.0, kh=1.0, joints=(-1, 1), coils=22, joint_to=0.456, light="glow_cyan"):
    """Stator of a hover cushion around c. k and kh scale radius and height, mid = direction of the orange buffer (0 = front,
    180 = rear, 90 = right), joints = sides with a gimbal stub, which ends at joint_to * k."""
    b, lod = Tool(g), r.lod
    rows = [(0.300, -0.060, "cast_dark"), (0.326, -0.090, "cast"), (0.394, -0.090, "cast"), (0.405, -0.079, "cast_dark"), (0.405, -0.052, "cast_dark"),
            (0.374, -0.046, "glow_cyan"), (0.374, 0.024, "cast_dark"), (0.408, 0.031, "steel_plate"),
            (0.412, 0.062, "steel_plate"), (0.392, 0.100, "steel_plate"), (0.352, 0.112, "steel_plate"), (0.312, 0.098, "cast_dark"), (0.300, 0.068, "cast_dark")]
    if lod == 1:
        rows = [rows[i] for i in (0, 2, 4, 5, 6, 7, 9, 10, 12)]
    if lod == 2:
        rows = [(0.306, -0.080, "cast"), (0.402, -0.080, "cast"), (0.402, -0.046, "glow_cyan"), (0.402, 0.020, "steel_plate"), (0.398, 0.106, "cast_dark")]
    shell(g, c, Y, [(a * k, h * kh, q) for a, h, q in rows], 44)
    buffer = [(0.388, -0.070), (0.421, -0.064), (0.4285, -0.050), (0.4285, 0.060), (0.418, 0.092), (0.394, 0.118), (0.356, 0.126), (0.356, 0.096), (0.388, 0.060)]
    slab(g, c, [(x * k, h * kh) for x, h in buffer], mid - 21, mid + 21, "safety", 5, lv=1, bevel=0.004 * k)
    for e in (-15, 15):
        d = around((0, 0, 0), mid + e, 1)
        b.nut(c + d * 0.4275 * k + Vector((0, 0.030 * kh, 0)), d, 0.0085 * k)
    d = around((0, 0, 0), mid, 1)
    # light bar in the buffer: white-amber in front, red behind
    f = Tool(g, axis_frame(c + d * 0.4275 * k + Vector((0, 0.030 * kh, 0)), d))
    f.box((0, 0, 0), (0.120 * k, 0.026 * kh, 0.014), light, bevel=0, lv=1)
    # coil packs over the glowing gap, a steel strap every fifth
    coils = coils // 2 if lod else coils
    pitch = 360 / coils
    for i in range(coils):
        a = pitch * (i + 0.5)
        off = min(abs((a - m + 180) % 360 - 180) for m in [mid] + [90 * s for s in joints])
        if off < 21 + pitch * 0.32 and abs((a - mid + 180) % 360 - 180) < 21 + pitch * 0.32 or off < 14:
            continue
        slab(g, c, [(0.366 * k, -0.058 * kh), (0.399 * k, -0.058 * kh), (0.399 * k, 0.036 * kh), (0.366 * k, 0.036 * kh)], a - pitch * 0.34, a + pitch * 0.34, "iron" if i % 5 else "cast", 1, lv=1)
    for a in (mid + 45, mid + 135, mid + 225, mid + 315):
        slab(g, c, [(0.392 * k, 0.044 * kh), (0.4205 * k, 0.050 * kh), (0.4160 * k, 0.084 * kh), (0.392 * k, 0.1115 * kh), (0.354 * k, 0.1205 * kh), (0.354 * k, 0.096 * kh)], a - 4, a + 4, "cast", 1, lv=0)
    for s in joints:
        e = Vector((s, 0, 0))
        b.box(c + e * 0.398 * k, (0.050 * k, 0.128 * kh, 0.150 * k), "cast", bevel=0.010 * k, seg=2, lv=1)
        b.tube(c + e * 0.400 * k, c + e * joint_to * k, 0.040 * k, "chrome", 16, open=3, lv=1)
        for u in (-1, 1):
            b.rivet(c + e * 0.4225 * k + Vector((0, u * 0.040 * kh, u * 0.056 * k)), e, 0.0085 * k)
    # stator: motor pod on curved vanes below the rotor
    if lod < 1:
        for i in range(5):
            a = 36 + 72 * i
            b.girder([tuple(around(c, a, 0.050 * k, -0.050 * kh)) + (0.020 * k, 0.044 * kh), tuple(around(c, a + 16, 0.316 * k, -0.054 * kh)) + (0.014 * k, 0.040 * kh)], "cast", lv=1)
    b.lathe(c, Y, [(0, -0.098 * kh), (0.044 * k, -0.098 * kh), (0.072 * k, -0.074 * kh), (0.078 * k, -0.030 * kh), (0, -0.030 * kh)], "cast_dark", 18, lv=0)
    b.lathe(c, Y, [(0, -0.1035 * kh), (0.026 * k, -0.1035 * kh), (0.034 * k, -0.0930 * kh)], "glow_cyan", 12, lv=0)
    # wire guard: three rings on six bars, badge in the middle
    for R, h in ((0.250, 0.1130), (0.155, 0.1215)):
        b.torus(c + Vector((0, h * kh, 0)), Y, R * k, 0.0056 * k, "iron", 32, 3, lv=0)
    for i in range(6):
        a = 30 + 60 * i
        way = [around(c, a, 0.324 * k, 0.098 * kh), around(c, a, 0.250 * k, 0.1130 * kh), around(c, a, 0.050 * k, 0.1275 * kh)]
        b.pipe(way if lod == 0 else [way[0], way[2]], 0.0064 * k, "iron", 0.02 * k, 4, lv=1, steps=1)
    b.lathe(c, Y, [(0, 0.1150 * kh), (0.040 * k, 0.1160 * kh), (0.060 * k, 0.1190 * kh), (0.060 * k, 0.1330 * kh), (0.050 * k, 0.1400 * kh), (0, 0.1420 * kh)], "cast", 14, lv=1)
    b.lathe(c, Y, [(0.034 * k, 0.1350 * kh), (0.034 * k, 0.1450 * kh), (0.026 * k, 0.1480 * kh), (0, 0.1480 * kh)], "safety", 12, lv=0)


def rotor(r, g, c, turn=1, k=1.0, kh=1.0, blades=7, hub=2):
    """Swept rotor with orange tips and a spinner; turn = +1 clockwise seen from above."""
    b = Tool(g)
    fan(g, c + Vector((0, 0.020 * kh, 0)), Y, 0.060 * k, 0.288 * k, blades, (0.080 * k, 0.128 * k), (42 * turn, 20 * turn), "chrome", "safety", sweep=-22 * turn, thick=0.12)
    b.lathe(c, Y, [(0.058 * k, -0.022 * kh), (0.074 * k, -0.016 * kh), (0.074 * k, 0.040 * kh), (0.060 * k, 0.070 * kh), (0.030 * k, 0.092 * kh), (0, 0.098 * kh)] if r.lod < 1 else
            [(0, -0.022 * kh), (0.074 * k, -0.022 * kh), (0.074 * k, 0.040 * kh), (0, 0.092 * kh)], "steel_shade", 16, lv=hub)
    b.band(c, Y, 0.074 * k, 0.0785 * k, 0.004 * kh, 0.026 * kh, "safety", 16, lv=0)


def light_ring(r, g, c, k=1.0, kh=1.0, shoes=1):
    """The glowing field below the ring: a cyan hoop with six dark shoes, so its turning can be seen."""
    if r.lod == 2:
        return
    rows = [(0.334, -0.076, "glow_cyan"), (0.342, -0.106, "glow_cyan"), (0.368, -0.106, "glow_cyan"), (0.376, -0.076, "glow_cyan")]
    shell(g, c, Y, [(a * k, h * kh, q) for a, h, q in rows], 44)
    for i in range(6):
        slab(g, c, [(0.328 * k, -0.078 * kh), (0.337 * k, -0.1105 * kh), (0.373 * k, -0.1105 * kh), (0.382 * k, -0.078 * kh)], i * 60 + 24, i * 60 + 36, "cast_dark", 1, lv=shoes)


# ================================================================== suspension
def spring(part, a, d, length, radius, wire, turns, color="safety"):
    """Coil spring standing on two flat seats: from a along d. The end coils lie flat on their seats, so the wire neither
    dives into a perch nor lifts off when the game squeezes the part."""
    m, dead, n = axis_frame(a, d), 0.35, 11
    count = int(round(turns * n))
    rows = []
    for i in range(count + 1):
        t = turns * i / count
        h = wire * 1.08 + (length - 2.16 * wire) * min(max((t - dead) / (turns - 2 * dead), 0.0), 1.0)
        w = 2 * math.pi * t
        rows.append(tuple(m @ Vector((radius * math.cos(w), radius * math.sin(w), h))))
    part.add(K.geo_sweep(rows, K.circle(wire, 5)), None, color, keep=True)


def coil_over(r, n, body, mover, a, b, stroke, bore, rod, coil, wire, turns, perch, reach, eyes=None, can=None, sides=16):
    """Strut n of the suspension, coil spring over a damper: joint a on `body`, joint b on `mover` (Vehicle.strut).
    stroke = way of the joints (in, out); bore, rod = radii of cylinder and chrome rod; coil, wire = mean radius of the
    spring and of its wire; perch = distance of the two spring seats from a and b; reach = how far the cylinder reaches
    from a and the rod from b; eyes = width of the joint drums (axis x) or None where the ends are clamped;
    can = (offset, from, to, radius) of a gas bottle beside the cylinder. Level 1: plain bars and a sleeve, level 2: nothing."""
    a, b = Vector(a), Vector(b)
    rest = (b - a).length
    d = (b - a) / rest
    cyl, stem, sp = r.strut(n, body, mover, a, b, stroke, perch)
    if reach[0] + reach[1] < rest + stroke[1]:
        raise ValueError(f"strut {n}: the rod leaves its cylinder when it hangs out")
    if reach[0] > rest - stroke[0] - perch[1] or reach[1] > rest - stroke[0] + 0.006:
        raise ValueError(f"strut {n}: no room for the stroke {stroke}")
    if r.lod > 1:
        return
    c, q = Tool(cyl), Tool(stem)
    lip, flat = coil + wire * 1.25, bore * 0.34
    c.tube(a - d * 0.004, a + d * reach[0], bore, "cast_dark", sides, chamfer=0, lv=1)
    q.tube(b, b - d * reach[1], rod, "chrome", max(10, sides - 4), chamfer=0, lv=1)
    gap = 0.0008
    if r.lod == 0:
        for t, p, e, o, core in ((c, a, d, perch[0], bore), (q, b, -d, perch[1], rod)):
            t.lathe(p, e, [(core * 0.8, o - flat * 1.5), (core * 1.45, o - flat * 1.5), (lip, o - flat * 0.8), (lip, o - gap), (core * 0.8, o - gap)], "steel_plate", sides, lv=0)
        c.band(a, d, bore, min(bore * 1.13, (coil - wire) * 0.92), reach[0] - bore * 0.42, reach[0] - bore * 0.08, "steel_shade", sides, lv=0)          # gland
        spring(sp, a + d * perch[0], d, rest - perch[0] - perch[1], coil, wire, turns)
    else:
        for t, p, e, o in ((c, a, d, perch[0]), (q, b, -d, perch[1])):
            t.tube(p + e * (o - flat), p + e * (o - 0.002), lip, "steel_plate", 12, chamfer=0, lv=1)
        Tool(sp).tube(a + d * perch[0], b - d * perch[1], coil, "safety", 12, chamfer=0, lv=1)
    if eyes:
        for t, p in ((c, a), (q, b)):
            t.drum(p, X, bore * 1.2, eyes, "cast", 14, 0, lv=1)
    if can:
        off, z0, z1, rad = Vector(can[0]), can[1], can[2], can[3]
        c.tube(a + off + d * z0, a + off + d * z1, rad, "steel_plate", 12, lv=1)
        c.band(a + off, d, rad, rad * 1.14, z1 - rad * 1.1, z1 - rad * 0.4, "safety", 12, lv=0)
        c.tube(a + d * (z0 + rad * 0.7), a + off + d * (z0 + rad * 0.7), rad * 0.55, "cast", 8, chamfer=0, open=3, lv=1)


# ================================================================== barrel lamp
def barrel_lamp(b, c, w, r, color="glow_amber"):
    """Glass barrel lying across (axis x) between two cast cheeks, with steel hoops."""
    c, h = Vector(c), w / 2
    reach = h * (1.30 if b.p.tool.size < 4 else 1.14) if b.lod == 2 else h
    b.tube(c - Vector((reach, 0, 0)), c + Vector((reach, 0, 0)), r * 0.86, color, 18, chamfer=0, open=3 if b.lod < 2 else 0, lv=2)
    for s in (-1, 1):                                   # the inner cheek is longer: it is held by the bone between the lamps
        b.tube(c + Vector((s * h * 0.86, 0, 0)), c + Vector((s * h * (1.32 if s * c.x < 0 else 1.11), 0, 0)), r, "cast", 18, chamfer=0, lv=1)
    for x in (-0.28, 0.28):
        b.lathe(c + Vector((x * h, 0, 0)), X, [(r * 0.78, -r * 0.09), (r * 0.97, 0), (r * 0.78, r * 0.09)], "cast_dark", 18, lv=0)


def barrel_lid(g, c, w, r, lo=34.0, hi=126.0, brow=0.0):
    """Eyelid of a barrel lamp: cylinder shell about the lamp's own axis, with trunnion ears. brow = depth of the sun edge."""
    b, h = Tool(g), w / 2
    t = r * 0.16
    b.arc(c, [(r * 1.12, -h), (r * 1.12 + t, -h), (r * 1.12 + t, h), (r * 1.12, h)], lo, hi, "safety", 6, lv=2)
    b.arc(c, [(r * 1.12 + t * 0.4, -h * 0.55), (r * 1.12 + t * 1.6, -h * 0.55), (r * 1.12 + t * 1.6, h * 0.55), (r * 1.12 + t * 0.4, h * 0.55)], lo + 16, hi - 18, "steel_plate", 4, lv=0)


# ================================================================== thrust nozzle
def petal_dir(k, count):
    """Direction of petal k seen from the jet axis: 0 = top, then clockwise seen from behind (towards +x)."""
    a = math.radians(90 + 360 / count * k)
    return Vector((-math.cos(a), math.sin(a), 0))


def petal_axis(k, count):
    d = petal_dir(k, count)
    return (round(d.y, 4) + 0.0, round(-d.x, 4) + 0.0, 0.0)


def petal(g, centre, z, count, k, r, length, wall, gap=3.0, rib_lv=1):
    """Leaf k of a nozzle whose hinge plane lies at z: iron leaf, rib in the middle, orange lip. r = inner radius at the hinge."""
    lod, c = g.tool.lod, Vector((centre[0], centre[1], 0))
    a0, half, h, w = 90 + 360 / count * k, 180 / count - gap, -z, wall
    n = max(2, int(round(half / 9))) * (1, 2, 3)[lod]           # sector halves n on the lower levels
    n = n if lod < 2 else max(3, int(round(half / 12)) * 3)
    ax = (0, 0, -1)
    if lod == 2 and not rib_lv:
        sector(g, c, ax, [(r, h - w * 0.15), (r + w, h - w * 0.15), (r + w * 0.20, h + length), (r - w * 0.70, h + length)], a0 - half, a0 + half, "cast", 7, lv=2)
        return
    sector(g, c, ax, [(r, h - w * 0.15), (r + w, h - w * 0.15), (r + w, h + length * 0.42), (r + w * 0.10, h + length), (r - w * 0.70, h + length), (r - w * 0.02, h + length * 0.42)], a0 - half, a0 + half, "cast", n, lv=2)
    sector(g, c, ax, [(r + w * 0.6, h + length * 0.10), (r + w * 1.55, h + length * 0.13), (r + w * 1.50, h + length * 0.44), (r + w * 1.00, h + length * 0.70), (r + w * 0.10, h + length * 0.68), (r + w * 0.6, h + length * 0.42)],
           a0 - half * 0.62, a0 + half * 0.62, "steel_plate", n, lv=rib_lv)
    sector(g, c, ax, [(r + w * 0.02, h + length * 0.82), (r + w * 0.86, h + length * 0.80), (r + w * 0.40, h + length * 1.035), (r - w * 1.25, h + length * 1.040), (r - w * 1.25, h + length * 0.94), (r - w * 0.20, h + length * 0.86)],
           a0 - half * 1.06, a0 + half * 1.06, "safety", n, lv=1)


# ================================================================== the seated rider of the pictures (the check itself: common/rider.py)
def knee(hip, ankle, thigh, shin, pole):
    """Knee between hip and ankle, bent towards `pole`."""
    hip, ankle = Vector(hip), Vector(ankle)
    d = ankle - hip
    dist = min(d.length, (thigh + shin) * 0.995)
    d.normalize()
    along = (thigh * thigh + dist * dist - shin * shin) / (2 * dist)
    p = Vector(pole) - d * Vector(pole).dot(d)
    return hip + d * along + p.normalized() * math.sqrt(max(0.0, thigh * thigh - along * along))


def rider_joints(seat, hand, foot, spread, lean, pole, heel=-0.03):
    """Joints of a seated crew figure (1.9 m standing, legs 0.80 m, 0.9 m wide over the elbows) for the right side.
    seat = Sitzpunkt (underside of the thighs), foot = sole on the peg or pedal, spread = x of the hip joint, heel = z of the
    ankle from there."""
    s, hand, foot = Vector(seat), Vector(hand), Vector(foot)
    hip = s + Vector((0, 0.105, 0.0))
    chest = hip + Vector((0, 0.40 * math.cos(math.radians(lean)), 0.40 * math.sin(math.radians(lean))))
    head = chest + Vector((0, 0.330, 0.060))
    leg, ankle = hip + Vector((spread, 0, 0.02)), foot + Vector((0, 0.095, heel))
    shoulder = chest + Vector((0.250, 0.010, 0.01))
    return {"hip": tuple(hip), "chest": tuple(chest), "head": tuple(head), "thigh": tuple(leg), "knee": tuple(knee(leg, ankle, 0.375, 0.370, pole)), "ankle": tuple(ankle),
            "toe": tuple(foot + Vector((0, 0.055, 0.12))), "shoulder": tuple(shoulder), "elbow": tuple(knee(shoulder, hand, 0.300, 0.300, (0.9, -0.6, -0.1))), "hand": tuple(hand)}


# ================================================================== feel of the movements
FEEL = (                                                # part, move, signal (patterns) -> what the kit's motion() does not take
    ("Schweber*", "Spin", "*", dict(mirror=True)), ("Schweber*", "Spin", "Ridden", dict(ease=2)), ("Schweber*", "Spin", "Speed", dict(ease=3)),
    ("Schubrad*", "Spin", "Ridden", dict(ease=2)), ("Schubrad*", "Spin", "Throttle", dict(ease=3)), ("*rad_?", "Spin", "Ridden", dict(ease=2)), ("*rad_?", "Spin", "Speed", dict(ease=3)),
    ("Gondel*", "Turn", "*", dict(ease=7)), ("Gondel*", "Sway", "*", dict(rate=0.4, delay=0.17)),
    ("Lenker", "Turn", "*", dict(ease=9)), ("Steuerhorn", "Turn", "*", dict(ease=9)), ("Lenkgabel", "Turn", "*", dict(ease=5)), ("Traeger*", "Turn", "*", dict(ease=5)),
    ("Tauchgabel", "Bob", "*", dict(rate=1.3)), ("Schwinge", "Sway", "*", dict(rate=1.1)),
    ("Traeger*", "Slide", "Load", dict(ease=1.5)), ("Traeger*", "Bob", "*", dict(rate=0.8, delay=0.13)),
    ("Gasgriff", "Turn", "*", dict(ease=10)), ("Hebel_*", "Turn", "*", dict(ease=12)), ("Pedal_*", "Turn", "*", dict(ease=12)),
    ("Zeiger", "Turn", "*", dict(ease=6)), ("Drehzahl", "Turn", "*", dict(ease=6)), ("Zeiger", "Turn", "Always", dict(ease=50)), ("Drehzahl", "Turn", "Always", dict(ease=50)), ("Drehzahl", "Sway", "*", dict(rate=5)),
    ("Lid_*", "Turn", "Parked", dict(ease=3)), ("Kieme_*", "Sway", "*", dict(rate=6)), ("Staender_*", "Turn", "*", dict(ease=5)), ("Fussraste_*", "Turn", "*", dict(ease=5)),
    ("Bremsklappe_*", "Turn", "Brake", dict(ease=10)), ("Bremsklappe_*", "Turn", "Steer", dict(ease=6)), ("Schubklappe*", "Turn", "Throttle", dict(ease=9)), ("Schubklappe*", "Turn", "Boost", dict(ease=6)),
    ("Schubkern*", "Slide", "Throttle", dict(ease=8)), ("Antenne0", "Turn", "*", dict(ease=5)), ("Antenne0", "Sway", "*", dict(rate=0.9)),
    ("Haubenklappe_*", "Sway", "*", dict(rate=3)), ("Suchscheinwerfer", "Turn", "*", dict(ease=5)), ("Boosterklappe_*", "Turn", "*", dict(ease=8)), ("Sprintklappe_*", "Turn", "*", dict(ease=8)),
    ("Ladung*", "Slide", "*", dict(ease=1.5)), ("Ladeanzeige", "Slide", "*", dict(ease=1.5)), ("Fuellpegel_*", "Slide", "*", dict(ease=1.5)),
    ("Ladeklappe_*", "Turn", "*", dict(ease=3)), ("Heckklappe", "Turn", "*", dict(ease=2.5)), ("Taschendeckel_*", "Turn", "*", dict(ease=3)), ("Trittstufe_*", "Turn", "*", dict(ease=3)), ("Stuetze*", "Turn", "*", dict(ease=3)),
    ("*", "Slide", "Travel*", dict(ease=30)), ("*", "Turn", "Travel*", dict(ease=30)),      # the game has already damped this signal: follow it at once
    ("Strahlmast", "Slide", "*", dict(ease=2)), ("Strahlkopf", "Sway", "*", dict(rate=0.12)), ("Strahler", "Turn", "*", dict(ease=2)), ("Fangblatt*", "Turn", "*", dict(ease=2)),
)


def feel(r):
    """Adds ease, rate, delay and mirror to the drive rows: manifest_to_cs.py writes them, the kit's motion() keeps only move, amount and signal."""
    for name, m in r.motions.items():
        for row in m["drive"]:
            for part, move, signal, extra in FEEL:
                if row["move"] == move and fnmatchcase(name, part) and fnmatchcase(row["signal"], signal):
                    row.update(extra)
