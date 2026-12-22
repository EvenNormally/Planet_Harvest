"""f06 crystal crab: the two claws and the face with the dissolving field, jaws, palps, eyes and antennae.

Claws are drawn in a frame of their own (o = outer side, u = up, d = towards the claw tip) that is mirrored for the left side:
left the crusher with bone molars, right the cutter with a crystal saw. The moving finger is modelled CLOSED (its teeth meet
those of the hand) and drawn opened by REST_OPEN degrees, so the table's 8 degrees plus the breathing close it exactly.

Depth of the face, measured from FIELD along z: lens up to -0.05, iris blades -0.036 .. 0.056 (each blade in a layer of its
own), both rings from 0.064 forward; so open blades slide behind the rings and never meet them, each other or the lens.
"""
import math

from mathutils import Matrix, Vector

from fahrzeug_kit import K, X, Y, Z, add_faces, axis_frame, ball, monotone, sector, shell
from f06_mass import (ANTENNA, CLAW_TIP, ELBOW, EYE, EYEBALL, FIELD, FLAP, IRIS_COUNT, JAW, PALP, SHOULDER, SIDES, WRIST,
                      blob, claw_dir, crystal, finger_hinge, iris_hinge, mir, tapered, vein)

REST_OPEN = 10.6                                          # degrees the moving finger stands open at rest
SHARE_T, SHARE_A = (1.0, 0.52, 0.30), (1.0, 0.55, 0.33)   # rings along / corners round a form on the three levels


# ------------------------------------------------------------------ organic form along a bent axis
def frame(origin, forward, s):
    """Limb frame (o, u, d) -> Unity: d along `forward`, o to the outer side of the vehicle, u up."""
    d = Vector(forward).normalized()
    o = Vector(Y).cross(d).normalized()
    m = Matrix((o * s, d.cross(o), d)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def opened(m, h, degrees):
    """Frame m turned about the level axis through the local point h: + lifts what lies in front of it."""
    c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    turn = Matrix(((1, 0, 0, 0), (0, c, s, 0), (0, -s, c, 0), (0, 0, 0, 1)))
    return m @ Matrix.Translation(Vector(h)) @ turn @ Matrix.Translation(-Vector(h))


class Form:
    """Keys: (t, o, u, d, half width, height above, height below, exponent). Angle 0 = outer side, 90 = top, -90 = bottom."""

    def __init__(self, keys, m=None):
        self.m = m if m is not None else Matrix.Identity(4)
        self.turn = self.m.to_3x3()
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
        return self.m @ (p + self.normal_local(t, a) * off if off else p)

    def normal(self, t, a):
        return (self.turn @ self.normal_local(t, a)).normalized()

    def core(self, part, nt, na, color, off=0.0, t0=None, t1=None, dense=1.0, lv=2):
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

    def shield(self, part, t, ht, a, ha, color, lift=0.03, dome=0.012, sink=0.03, rim=None, m=2.8, taper=0.0, skew=0.0, n=26, lv=2):
        """Rounded armour plate lying on the form: centre (t, a), half length ht, half angle ha; `rim` colours its edge."""
        lod = part.tool.lod
        if lod > lv:
            return
        n = (n, max(9, int(n * 0.50)), max(6, int(n * 0.27)))[lod]
        lift = lift + (0, 0.010, 0.052)[lod]
        rows = (((0.36, 0), (0.64, 0), (0.86, 0), (0.965, -0.10), (1.0, -0.55)), ((0.55, 0), (0.88, 0), (1.0, -0.35)), ((0.68, 0), (1.0, -0.1)))[lod]
        if ha < 50 and lod == 0:                          # flat plates need one ring less
            rows = ((0.48, 0),) + rows[2:]
        verts, faces, colors = [tuple(self.at(t, a, lift + dome))], [], []

        def ring(rho, off):
            for k in range(n):
                w = 2 * math.pi * k / n
                c, s = math.cos(w), math.sin(w)
                p, q = math.copysign(abs(c) ** (2 / m), c) * rho, math.copysign(abs(s) ** (2 / m), s) * rho
                verts.append(tuple(self.at(t + ht * p, a + ha * q * (1 + taper * p) + skew * p, off)))
        for rho, low in rows:
            ring(rho, lift * (1 + low) + dome * (1 - rho * rho))
        ring(0.985, -sink - (0, 0.008, 0.02)[lod])
        faces += [(0, 1 + k, 1 + (k + 1) % n) for k in range(n)]
        colors += [color] * n
        for i in range(len(rows)):
            edge = rim if rim and i >= len(rows) - (3, 2, 1)[lod] else color
            o = 1 + i * n
            faces += [(o + k, o + n + k, o + n + (k + 1) % n, o + (k + 1) % n) for k in range(n)]
            colors += [edge] * n
        faces.append(tuple(range(1 + len(rows) * n, 1 + (len(rows) + 1) * n))[::-1])
        add_faces(part, verts, faces, colors + [color])

    def collar(self, part, t, rows, na, lv=2):
        """Closed ring round the form; rows (distance along the axis from t, height above the surface, colour to the next)."""
        lod = part.tool.lod
        if lod > lv:
            return
        na = max(6, int(round(na * SHARE_A[lod])))     # like core(): the same corners as the form, so nothing sags through
        length = (self.centre(min(self.t1, t + 0.02)) - self.centre(max(self.t0, t - 0.02))).length / (min(self.t1, t + 0.02) - max(self.t0, t - 0.02))
        verts, faces, colors = [], [], []
        for h, off, _ in rows:
            verts += [tuple(self.at(t + h / length, 360.0 * k / na, off)) for k in range(na)]
        for i in range(len(rows)):
            j = (i + 1) % len(rows)
            faces += [(i * na + k, i * na + (k + 1) % na, j * na + (k + 1) % na, j * na + k) for k in range(na)]
            colors += [rows[i][2]] * na
        add_faces(part, verts, faces, colors)

    def vein(self, part, pts, r=0.012, color="glow_pink", steps=4, lv=1):
        """Glowing line on the surface through (t, angle); both ends dive below it."""
        if part.tool.lod > lv:
            return
        steps = steps if part.tool.lod == 0 else 2
        line = [(pts[i][0] + (pts[i + 1][0] - pts[i][0]) * k / steps, pts[i][1] + (pts[i + 1][1] - pts[i][1]) * k / steps) for i in range(len(pts) - 1) for k in range(steps)] + [pts[-1]]
        path = [self.at(t, a, r * (0.25 if part.tool.lod == 0 else 0.6)) for t, a in line]
        path[0], path[-1] = self.at(*line[0], -2.5 * r), self.at(*line[-1], -2.5 * r)
        n = 5 if part.tool.lod == 0 else 3
        part.add(K.geo_sweep([tuple(p) for p in path], K.circle(r, n)), None, color, keep=True)


# ------------------------------------------------------------------ small shapes
def spun(part, c, axis, rows, n, lv=2, ring=False):
    """Turned body with a colour per stretch: rows (radius, height, colour to the next row); radius 0 = pole. The first and the
    last row are closed by a disc, with `ring` they are joined to each other."""
    lod = part.tool.lod
    if lod > lv:
        return
    n = (n, max(7, int(n * 0.6)), max(6, int(n * 0.36)))[lod]
    m = axis_frame(c, axis)
    verts, faces, colors, rings = [], [], [], []
    for r, h, _ in rows:
        count = 1 if r < 1e-6 else n
        rings.append(list(range(len(verts), len(verts) + count)))
        verts += [tuple(m @ Vector((r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n), h))) for k in range(count)]
    for i in range(len(rows) if ring else len(rows) - 1):
        a, b = rings[i], rings[(i + 1) % len(rows)]
        for k in range(n):
            j = (k + 1) % n
            faces.append((a[0], b[j], b[k]) if len(a) == 1 else (a[k], a[j], b[0]) if len(b) == 1 else (a[k], a[j], b[j], b[k]))
            colors.append(rows[i][2])
    if not ring:
        for loop, color in ((rings[0], rows[0][2]), (rings[-1], rows[-1][2])):
            if len(loop) > 1:
                faces.append(tuple(loop))
                colors.append(color)
    add_faces(part, verts, faces, colors)


def horn(part, base, axis, r, h, color, bend=(0, 0, 0), n=8, sink=0.6, lv=1, tip=None):
    """Thorn standing on a surface; `bend` moves its tip."""
    lod = part.tool.lod
    if lod > lv:
        return
    n = (n, 5, 4)[lod]
    base, axis, bend = Vector(base), Vector(axis).normalized(), Vector(bend)
    m = axis_frame((0, 0, 0), axis)
    rows = ((-sink * r, 1.0), (0.12 * h, 0.96), (0.45 * h, 0.66), (0.78 * h, 0.32)) if lod == 0 else ((-sink * r, 1.0), (0.45 * h, 0.66))
    verts, faces, colors = [], [], []
    for z, k in rows:
        q = max(0.0, z / h)
        verts += [tuple(base + axis * z + bend * (q * q) + m @ Vector((r * k * math.cos(2 * math.pi * i / n), r * k * math.sin(2 * math.pi * i / n), 0))) for i in range(n)]
    verts.append(tuple(base + axis * h + bend))
    top = len(rows) - 1
    for j in range(top):
        faces += [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for i in range(n)]
        colors += [color] * n
    faces += [(top * n + i, top * n + (i + 1) % n, len(verts) - 1) for i in range(n)] + [tuple(range(n))[::-1]]
    add_faces(part, verts, faces, colors + [tip or color] * n + [color])


def molar(part, base, axis, r, h, color="bone", scale=(1, 1), n=14, lv=1):
    """Big round tooth."""
    prof = [(0, -r * 0.7), (r * 0.92, -r * 0.7), (r, h * 0.20), (r * 0.90, h * 0.60), (r * 0.55, h * 0.92), (0, h)] if part.tool.lod == 0 else \
        [(0, -r * 0.7), (r * 0.95, -r * 0.7), (r * 0.95, h * 0.45), (0, h)]
    blob(part, base, axis, prof, color, n, scale, lv)


def bead(part, centre, axis, r, w, h, color, n=9, lv=0):
    """Rounded ring round a stalk of radius r: width w, height h; its inner side lies inside the stalk."""
    spun(part, centre, axis, [(r * 0.6, -w * 0.5, color), (r + h * 0.6, -w * 0.5, color), (r + h, 0, color), (r + h * 0.6, w * 0.5, color), (r * 0.6, w * 0.5, color)], n, lv, True)


def saw(part, form, t0, t1, a, count, h, colors=("rose_quartz", "glow_rose"), wide=0.020):
    """Crystal edge of a cutting finger: a wedge along the line `a` of the form with a row of teeth raked to the front."""
    lod = part.tool.lod
    n = (10, 5, 2)[lod]
    verts, faces = [], []
    for i in range(n + 1 if lod != 1 else 0):
        q = i / n
        t = t0 + (t1 - t0) * q
        p, up = form.at(t, a), form.normal(t, a)
        side = up.cross((form.at(min(form.t1, t + 0.01), a) - form.at(t - 0.01, a)).normalized())
        e = h * 0.46 * math.sin(math.pi * min(1, 0.14 + 0.80 * q)) ** 0.6
        w = wide * (1.25 - 0.55 * q)
        verts += [tuple(p + side * w - up * 0.03), tuple(p + side * w + up * e * 0.25), tuple(p + up * e), tuple(p - side * w + up * e * 0.25), tuple(p - side * w - up * 0.03)]
    for i in range(n if verts else 0):
        faces += [(i * 5 + k, i * 5 + (k + 1) % 5, i * 5 + 5 + (k + 1) % 5, i * 5 + 5 + k) for k in range(5)]
    faces += [tuple(range(5))[::-1], tuple(range(n * 5, n * 5 + 5))]
    if verts:
        part.add((verts, faces), None, colors[0], keep=True)
    if lod > 1:
        return
    count, wide = (count, wide) if lod == 0 else (count // 2 + 1, wide * 1.5)
    for i in range(count):
        q = (i + 0.5) / count
        t, dt = t0 + (t1 - t0) * q, (t1 - t0) / count * 0.45
        up = form.normal(t, a)
        b0, b1 = form.at(t - dt, a, -0.004 - 0.012 * lod), form.at(t + dt, a, -0.004 - 0.012 * lod)
        ahead = (b1 - b0).normalized()
        side = up.cross(ahead)
        e = h * (0.72 + 0.28 * math.sin(math.pi * q)) * (1 if i % 2 == 0 else 0.78)
        mid = (b0 + b1) / 2
        w = wide * (0.92 - 0.40 * q)
        add_faces(part, [tuple(b0 - up * 0.004), tuple(mid + side * w + up * h * 0.12), tuple(b1 - up * 0.004), tuple(mid - side * w + up * h * 0.12), tuple(mid + ahead * (dt * 1.1) + up * e)],
                  [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (0, 3, 2, 1)], [colors[1]] * 5)


# ------------------------------------------------------------------ fixed parts of the face (drawn into Rumpf)
HOUSE = Form([                                            # t = z; grows out of the shell and carries the field
    (1.20, 0, 2.04, 1.20, 1.10, 0.62, 0.60, 2.2), (1.55, 0, 1.94, 1.55, 1.10, 0.58, 0.68, 2.3), (1.88, 0, 1.87, 1.88, 1.02, 0.73, 0.83, 2.4),
    (2.10, 0, 1.82, 2.10, 0.95, 0.87, 0.84, 2.35), (2.40, 0, 1.80, 2.40, 0.84, 0.84, 0.84, 2.0)])
HOUSE_FRONT = 2.36


def housing(b):
    """One closed body: skirt out of the hull, pearl lip, dark throat with a glowing seam."""
    lod = b.tool.lod
    na = (40, 22, 12)[lod]
    rows = []                                             # (points of the ring, colour to the next)
    for z in ((1.24, 1.50, 1.72, 1.92, 2.08, 2.22, HOUSE_FRONT), (1.24, 1.72, 2.08, HOUSE_FRONT), (1.24, 1.90, HOUSE_FRONT))[lod]:
        rows.append(([HOUSE.at(z, 360.0 * k / na) for k in range(na)], "aubergine"))
        lip = ((0.858, 0.02, "aubergine"), (0.838, 0.090, "aubergine"), (0.795, 0.128, "pearl"), (0.760, 0.160, "pearl"), (0.710, 0.150, "pearl_shade"), (0.672, 0.095, "aubergine_dark"),
           (0.660, -0.085, "aubergine_dark"), (0.612, -0.142, "glow_pink"), (0.592, -0.160, "aubergine_dark"), (0.36, -0.345, "aubergine_dark"))
    for r, h, color in (lip, lip[1:3] + lip[4:7] + lip[9:], (lip[2], lip[5], lip[9]))[lod]:
        rows.append(([FIELD + Vector((math.cos(2 * math.pi * k / na) * r, math.sin(2 * math.pi * k / na) * r, h)) for k in range(na)], color))
    verts = [tuple(p) for ring, _ in rows for p in ring] + [tuple(FIELD + Vector((0, 0, -0.36)))]
    faces, colors = [tuple(range(na))[::-1]], ["aubergine"]
    for i in range(len(rows) - 1):
        faces += [(i * na + k, i * na + (k + 1) % na, (i + 1) * na + (k + 1) % na, (i + 1) * na + k) for k in range(na)]
        colors += [rows[i][1]] * na
    last = (len(rows) - 1) * na
    faces += [(last + k, last + (k + 1) % na, len(verts) - 1) for k in range(na)]
    add_faces(b, verts, faces, colors + ["aubergine_dark"] * na)


def socket(b, s):
    """Shoulder: a collar that flares out of the hull and holds the ball."""
    c, axis = mir(SHOULDER, s), (mir(ELBOW, s) - mir(SHOULDER, s)).normalized()
    spun(b, c, axis, [(0.30, 0.05, "pearl"), (0.365, 0.125, "pearl"), (0.42, 0.105, "pearl"), (0.445, 0.03, "pearl_shade"), (0.425, -0.02, "aubergine"), (0.485, -0.16, "aubergine"),
                      (0.60, -0.42, "aubergine_dark"), (0.24, -0.42, "aubergine_dark")] if b.tool.lod < 2 else
         [(0.30, 0.05, "pearl"), (0.41, 0.115, "aubergine"), (0.50, -0.20, "aubergine"), (0.24, -0.20, "aubergine_dark")], 24, 2, True)
    m = frame(c, axis, s)
    for a in (62, 118):                                   # bone struts from the rim down into the shell
        w = math.radians(a)
        d = Vector((math.cos(w), math.sin(w), 0))
        tapered(b, [(*(m @ (d * 0.405 + Vector((0, 0, 0.080)))), 0.032), (*(m @ (d * 0.478 + Vector((0, 0, -0.05)))), 0.046), (*(m @ (d * 0.57 + Vector((0, 0, -0.26)))), 0.040)], "bone", 8, 2, lv=0)


def face(r, b):
    """Fixed parts of the face, drawn into Rumpf: housing of the field, brow, cheeks, jaw joints and the shoulder sockets."""
    housing(b)
    # crown of petals round the field, the two brow plates are the largest; bone prongs hold the lip like the setting of a gem
    for a, ha, t, ht in ((63, 21, 2.04, 0.31), (15, 19, 2.07, 0.27), (-32, 19, 2.07, 0.25)):
        for e in (a, 180 - a):
            HOUSE.shield(b, t, ht, e, ha, "aubergine", 0.040, 0.016, 0.035, "pearl", 2.6, taper=0.10, n=22)
    for a in (39, -8, -60):
        for e in (a, 180 - a):
            w = math.radians(e)
            out = Vector((math.cos(w), math.sin(w), 0))
            q = [HOUSE.at(2.12, e, -0.02)] + [FIELD + out * rad + Vector((0, 0, z)) for rad, z in ((0.888, -0.06), (0.860, 0.090), (0.780, 0.165), (0.668, 0.160))]
            tapered(b, [(*p, k) for p, k in zip(q, (0.046, 0.052, 0.050, 0.040, 0.012))], "bone", 7, 2, lv=1)
    for a in (39, -8):
        for e in (a, 180 - a):
            HOUSE.vein(b, [(2.08, e), (1.96, e), (1.84, e + (4 if e < 90 else -4))], 0.013, lv=0)
    # rostrum: the horn between the eyes
    p, n = HOUSE.at(1.98, 90, -0.02), Vector((0, 0.62, 1.0)).normalized()
    horn(b, p, n, 0.115, 0.50, "pearl", (0, 0.05, -0.02), 10, 1.0, 2)
    bead(b, p + n * 0.125, n, 0.092, 0.06, 0.034, "bone", 12)
    for s, _ in SIDES:
        horn(b, HOUSE.at(2.06, 90 - s * 13, 0.0), (s * 0.30, 0.80, 0.9), 0.050, 0.20, "bone", (0, 0.03, 0), 7, lv=0)
        # joints of jaws, flaps and palps
        for c, axis, rad in ((mir(JAW, s), (s * 0.25, -0.75, 0.45), 0.125), (mir(PALP[0], s), (s * 0.45, -0.45, 0.75), 0.098)):
            spun(b, c, axis, [(rad * 0.78, 0.015, "pearl"), (rad * 1.02, 0.040, "pearl"), (rad * 1.26, 0.010, "pearl_shade"), (rad * 1.34, -0.05, "aubergine_dark"), (rad * 1.40, -0.16, "aubergine_dark"),
                              (rad * 0.6, -0.16, "aubergine_dark")], 14, 1, True)
        socket(b, s)
        # eye and antenna roots
        for c, to, rad in ((mir(EYE, s), mir(EYEBALL, s), 0.135), (mir(ANTENNA[0], s), mir(ANTENNA[1], s), 0.070)):
            spun(b, c, to - c, [(rad * 0.70, 0.02, "pearl"), (rad * 0.95, 0.050, "pearl"), (rad * 1.22, 0.030, "pearl_shade"), (rad * 1.40, -0.05, "aubergine_dark"), (rad * 1.55, -0.20, "aubergine_dark"),
                                 (rad * 0.55, -0.20, "aubergine_dark")], 14, 1, True)


# ------------------------------------------------------------------ claw arms
def upper_arm(r, g, s):
    a, c = mir(SHOULDER, s), mir(ELBOW, s)
    m, k, length = frame(a, c - a, s), 1.0 if s < 0 else 0.86, (c - a).length
    ball(g, a, 0.34, "safety", 26, lv=2)
    f = Form([(0.16, 0, 0, 0.16, 0.20 * k, 0.20 * k, 0.20 * k, 2.0), (0.34, 0, 0, 0.34, 0.225 * k, 0.225 * k, 0.225 * k, 2.0), (0.58, -0.045, 0.03, 0.58, 0.250 * k, 0.310 * k, 0.285 * k, 2.2),
              (0.80, -0.015, 0.02, 0.80, 0.250 * k, 0.280 * k, 0.260 * k, 2.1), (0.96, 0, 0, 0.96, 0.20, 0.20, 0.20, 2.0), (length - 0.205, 0, 0, length - 0.205, 0.195, 0.195, 0.195, 2.0)], m)
    f.core(g, 12, 22, lambda t, w: "membrane" if t < 0.40 else "pearl_shade" if -140 < w < -40 or t > 0.93 else "aubergine_dark")
    f.shield(g, 0.655, 0.205, 100, 80, "aubergine", 0.034, 0.014, 0.03, "pearl", 3.0, taper=0.10, n=28)
    f.shield(g, 0.64, 0.17, -62, 27, "aubergine", 0.028, 0.008, 0.03, None, 2.6, n=18, lv=1)
    f.collar(g, 0.935, [(-0.035, -0.02, "pearl"), (-0.022, 0.028, "pearl"), (0.012, 0.036, "pearl"), (0.036, 0.018, "pearl_shade"), (0.036, -0.03, "pearl_shade")], 22, 1)
    f.collar(g, 0.385, [(-0.022, -0.02, "pearl_shade"), (-0.012, 0.020, "pearl_shade"), (0.012, 0.020, "pearl_shade"), (0.022, -0.02, "pearl_shade")], 22, 0)
    for t, w, h in ((0.56, 72, 0.10), (0.70, 68, 0.14), (0.82, 64, 0.10)):
        horn(g, f.at(t, w, 0.03), f.normal(t, w), 0.042 * k, h * k, "bone", m.to_3x3() @ Vector((0, 0.01, 0.05)), 7)


def fore_arm(r, g, s):
    a, c = mir(ELBOW, s), mir(WRIST, s)
    m, k, length = frame(a, c - a, s), 1.0 if s < 0 else 0.88, (c - a).length
    ball(g, a, 0.285, "safety", 24, lv=2)
    f = Form([(0.12, 0, 0, 0.12, 0.185, 0.185, 0.185, 2.0), (0.22, 0, 0, 0.22, 0.20 * k, 0.20 * k, 0.20 * k, 2.0), (0.33, 0, 0, 0.33, 0.275 * k, 0.285 * k, 0.275 * k, 2.0),
              (0.42, 0, 0, 0.42, 0.262 * k, 0.27 * k, 0.262 * k, 2.0), (length - 0.045, 0, 0, length - 0.045, 0.225 * k, 0.225 * k, 0.225 * k, 2.0)], m)
    f.core(g, 9, 24, lambda t, w: "membrane" if t < 0.245 else "pearl_shade" if t > 0.405 else "pearl")
    f.shield(g, 0.345, 0.085, 58, 66, "aubergine", 0.026, 0.010, 0.025, None, 2.6, n=22, lv=1)
    out = (-((c - a).normalized() + (mir(SHOULDER, s) - a).normalized()).normalized() + Vector((0, 0, 0.30))).normalized()      # clear of the front knee
    spun(g, a, out, [(0, 0.13, "pearl"), (0.200, 0.13, "pearl"), (0.226, 0.195, "pearl"), (0.218, 0.238, "aubergine"), (0.160, 0.278, "aubergine"), (0.075, 0.305, "aubergine"), (0, 0.312, "aubergine")]
         if g.tool.lod < 2 else [(0.10, 0.16, "aubergine"), (0.265, 0.175, "aubergine"), (0.17, 0.335, "aubergine"), (0, 0.375, "aubergine")], 18)
    for w in (-8, 38):
        horn(g, f.at(0.34, w, 0.015), f.normal(0.34, w), 0.036 * k, 0.12 * k, "bone", m.to_3x3() @ Vector((0, 0, 0.03)), 7)


def hand_frame(s):
    m = frame(mir(WRIST, s), claw_dir(s), s)
    return m, m.inverted() @ finger_hinge(s), (mir(CLAW_TIP[s], s) - mir(WRIST, s)).length


def bow(d, o, u, w, hu, hd, n=2.1):
    return (d, o, u, d, w, hu, hd, n)


def crusher(r, g, s):
    """Left hand: a bulb with a blunt fixed finger and four bone molars."""
    m, h, length = hand_frame(s)
    ball(g, m.translation, 0.215, "safety", 22, lv=2)
    f = Form([bow(0.09, 0, 0, 0.150, 0.150, 0.150, 2.0), bow(0.18, 0, 0, 0.235, 0.235, 0.235, 2.0), bow(0.38, 0.03, 0.02, 0.450, 0.470, 0.465), bow(0.62, 0.05, 0.0, 0.535, 0.515, 0.570),
              bow(0.82, 0.07, -0.05, 0.510, 0.355, 0.560), bow(0.98, 0.09, -0.12, 0.445, 0.225, 0.485), bow(1.16, 0.145, -0.20, 0.350, 0.200, 0.365), bow(1.42, 0.185, -0.235, 0.280, 0.195, 0.285),
              bow(1.68, 0.160, -0.195, 0.225, 0.165, 0.220), bow(1.84, 0.115, -0.125, 0.165, 0.130, 0.160), bow(1.94, 0.070, -0.060, 0.112, 0.092, 0.108), bow(1.982, 0.055, -0.038, 0.070, 0.058, 0.068), bow(length + 0.012, 0.045, -0.030, 0.004, 0.004, 0.004)], m)
    f.core(g, 18, 26, lambda t, w: "membrane" if t < 0.24 else "pearl" if t > 1.62 else "pearl_shade" if -135 < w < -48 else "aubergine_dark" if t < 1.05 else "aubergine", dense=1.5)
    # back shell in two layers, a flank plate and the knuckles round the hinge
    f.shield(g, 0.475, 0.200, 66, 92, "aubergine", 0.034, 0.016, 0.035, "pearl", 3.0, taper=0.05, n=32)
    f.shield(g, 0.86, 0.27, -2, 40, "aubergine", 0.050, 0.018, 0.035, "pearl", 2.8, taper=-0.22, skew=-9, n=28)
    f.shield(g, 0.80, 0.23, 186, 36, "aubergine", 0.044, 0.014, 0.035, "pearl", 2.8, taper=-0.22, skew=8, n=24)
    f.shield(g, 1.38, 0.23, -32, 46, "aubergine", 0.034, 0.012, 0.03, "pearl_shade", 2.6, taper=-0.15, n=20, lv=1)
    f.collar(g, 0.225, [(-0.034, -0.02, "pearl"), (-0.022, 0.030, "pearl"), (0.010, 0.036, "pearl"), (0.030, -0.03, "pearl")], 26, 1)
    for e in (-1, 1):                                     # condyles: the finger turns between them
        c = m @ (h + Vector((e * 0.232, 0.030, -0.020)))
        blob(g, c, m.to_3x3() @ Vector((e, 0, 0)), [(0, -0.10), (0.166, -0.10), (0.172, -0.02), (0.150, 0.045), (0.085, 0.075), (0, 0.080)], "pearl", 22, lv=2)
        blob(g, c, m.to_3x3() @ Vector((e, 0, 0)), [(0, 0.03), (0.058, 0.03), (0.050, 0.098), (0, 0.104)], "bone", 12, lv=0)
    # molars along the inner edge, big ones at the back where the force is
    for t, rad, hh in ((1.10, 0.128, 0.145), (1.355, 0.120, 0.135), (1.575, 0.094, 0.150), (1.745, 0.070, 0.105)):
        molar(g, f.at(t, 104, -0.01), f.normal(t, 104), rad, hh, scale=(1.25, 0.92), n=16)
    # spikes on the outer lower edge, growing to the front
    for t, w, hh in ((0.50, -42, 0.13), (0.72, -44, 0.18), (0.95, -46, 0.20), (1.17, -50, 0.15)):
        horn(g, f.at(t, w, 0.0), f.normal(t, w), 0.066, hh, "bone", m.to_3x3() @ Vector((0, 0, 0.07)), 8)
    f.vein(g, [(0.690, 118), (0.700, 80), (0.690, 50), (0.640, 30), (0.560, -34)], 0.014, steps=4)
    f.vein(g, [(1.14, 40), (1.32, 34), (1.52, 32), (1.66, 38)], 0.012)
    f.vein(g, [(1.10, 152), (1.32, 150), (1.54, 148)], 0.012, lv=0)
    # crystals grown on the back
    for t, w, rad, hh, tilt in ((0.44, 74, 0.062, 0.30, 0.15), (0.35, 100, 0.044, 0.19, -0.35), (0.50, 104, 0.038, 0.15, 0.45), (0.37, 50, 0.036, 0.14, -0.1)):
        n = (f.normal(t, w) + m.to_3x3() @ Vector((0.0, 0, tilt - 0.35))).normalized()
        crystal(g, f.at(t, w, 0.02), n, rad, hh, "glow_pink" if hh > 0.16 else "rose_quartz", lv=1 if hh > 0.16 else 0)


def crusher_finger(r, g, s):
    m, h, length = hand_frame(s)
    m = opened(m, h, REST_OPEN)
    ball(g, m @ h, 0.218, "safety", 22, lv=2)
    f = Form([bow(0.74, 0, h.y, 0.150, 0.150, 0.150, 2.0), bow(0.90, 0, 0.375, 0.215, 0.200, 0.175), bow(1.06, -0.040, 0.415, 0.270, 0.230, 0.195), bow(1.28, -0.100, 0.420, 0.265, 0.225, 0.180),
              bow(1.52, -0.125, 0.355, 0.230, 0.200, 0.155), bow(1.74, -0.100, 0.255, 0.180, 0.160, 0.130), bow(1.88, -0.070, 0.170, 0.130, 0.120, 0.100), bow(1.955, -0.050, 0.115, 0.078, 0.070, 0.062), bow(length + 0.005, -0.040, 0.085, 0.004, 0.004, 0.004)], m)
    f.core(g, 16, 22, lambda t, w: "pearl" if t > 1.56 else "pearl_shade" if -150 < w < -30 else "aubergine_dark" if t < 1.0 else "aubergine", dense=1.5)
    f.shield(g, 1.235, 0.265, 90, 90, "aubergine", 0.034, 0.016, 0.03, "pearl", 2.6, taper=-0.14, n=28)
    for t, rad, hh in ((1.225, 0.118, 0.130), (1.465, 0.104, 0.150), (1.660, 0.080, 0.125)):
        molar(g, f.at(t, -76, -0.01), f.normal(t, -76), rad, hh, scale=(1.25, 0.92), n=16)
    for t, hh in ((1.12, 0.11), (1.27, 0.14), (1.41, 0.11)):
        horn(g, f.at(t, 78, 0.035), f.normal(t, 78), 0.052, hh, "bone", m.to_3x3() @ Vector((0, 0, 0.06)), 7)
    f.vein(g, [(1.02, 4), (1.22, -6), (1.42, -6), (1.55, 2)], 0.012)
    f.vein(g, [(1.02, 176), (1.22, 186), (1.42, 186), (1.55, 178)], 0.012, lv=0)


def cutter(r, g, s):
    """Right hand: slim, the fixed finger a long blade with a crystal saw."""
    m, h, length = hand_frame(s)
    ball(g, m.translation, 0.190, "safety", 20, lv=2)
    f = Form([bow(0.09, 0, 0, 0.130, 0.130, 0.130, 2.0), bow(0.19, 0, 0, 0.190, 0.190, 0.190, 2.0), bow(0.40, 0.01, 0.01, 0.290, 0.335, 0.310), bow(0.62, 0.02, 0.0, 0.305, 0.345, 0.350),
              bow(0.84, 0.035, -0.04, 0.275, 0.225, 0.345), bow(1.02, 0.05, -0.095, 0.220, 0.145, 0.275), bow(1.24, 0.090, -0.150, 0.160, 0.120, 0.190), bow(1.58, 0.120, -0.175, 0.115, 0.100, 0.140),
              bow(1.88, 0.090, -0.130, 0.080, 0.075, 0.095), bow(2.06, 0.045, -0.055, 0.045, 0.045, 0.055), bow(length + 0.01, 0.015, 0.015, 0.003, 0.003, 0.003)], m)
    f.core(g, 19, 22, lambda t, w: "membrane" if t < 0.22 else "pearl" if t > 1.72 else "pearl_shade" if -135 < w < -52 else "aubergine_dark" if t < 1.0 else "aubergine")
    f.shield(g, 0.455, 0.195, 72, 88, "aubergine", 0.028, 0.012, 0.03, "pearl", 3.0, taper=0.04, n=28)
    f.shield(g, 0.90, 0.30, -4, 38, "aubergine", 0.040, 0.014, 0.03, "pearl", 2.6, taper=-0.25, skew=-8, n=24)
    f.shield(g, 0.84, 0.26, 188, 34, "aubergine", 0.036, 0.012, 0.03, "pearl", 2.6, taper=-0.25, skew=8, n=22)
    f.shield(g, 1.47, 0.24, -40, 46, "aubergine", 0.024, 0.008, 0.025, "pearl_shade", 2.4, taper=-0.2, n=18, lv=1)
    f.collar(g, 0.205, [(-0.030, -0.02, "pearl"), (-0.020, 0.024, "pearl"), (0.010, 0.030, "pearl"), (0.028, -0.03, "pearl")], 22, 1)
    for e in (-1, 1):
        c = m @ (h + Vector((e * 0.140, -0.005, -0.01)))
        blob(g, c, m.to_3x3() @ Vector((e, 0, 0)), [(0, -0.07), (0.106, -0.07), (0.120, -0.01), (0.106, 0.035), (0.060, 0.056), (0, 0.060)], "pearl", 20, lv=2)
        blob(g, c, m.to_3x3() @ Vector((e, 0, 0)), [(0, 0.02), (0.042, 0.02), (0.036, 0.074), (0, 0.079)], "bone", 10, lv=0)
    saw(g, f, 1.10, 2.06, 104, 11, 0.110)
    for t, w, hh in ((0.52, -42, 0.10), (0.72, -44, 0.13), (0.92, -46, 0.15), (1.12, -50, 0.12)):
        horn(g, f.at(t, w, 0.0), f.normal(t, w), 0.040, hh, "bone", m.to_3x3() @ Vector((0, 0, 0.07)), 7)
    f.vein(g, [(0.665, 122), (0.675, 84), (0.665, 52), (0.620, 32), (0.560, -30)], 0.012, steps=4)
    f.vein(g, [(1.22, 30), (1.44, 24), (1.66, 26)], 0.010)
    for t, w, rad, hh, tilt in ((0.42, 76, 0.048, 0.25, 0.1), (0.33, 98, 0.034, 0.15, -0.35), (0.50, 100, 0.030, 0.13, 0.4)):
        n = (f.normal(t, w) + m.to_3x3() @ Vector((0.0, 0, tilt - 0.35))).normalized()
        crystal(g, f.at(t, w, 0.02), n, rad, hh, "glow_pink" if hh > 0.2 else "rose_quartz", lv=1 if hh > 0.2 else 0)


def cutter_finger(r, g, s):
    m, h, length = hand_frame(s)
    m = opened(m, h, REST_OPEN)
    ball(g, m @ h, 0.150, "safety", 20, lv=2)
    f = Form([bow(h.z - 0.03, 0, h.y, 0.100, 0.100, 0.100, 2.0), bow(0.92, 0, 0.250, 0.135, 0.130, 0.110), bow(1.08, -0.02, 0.285, 0.160, 0.150, 0.125), bow(1.32, -0.070, 0.285, 0.142, 0.140, 0.110),
              bow(1.62, -0.095, 0.230, 0.108, 0.115, 0.090), bow(1.88, -0.080, 0.150, 0.075, 0.080, 0.065), bow(2.06, -0.050, 0.080, 0.045, 0.048, 0.042), bow(length + 0.01, -0.02, 0.040, 0.003, 0.003, 0.003)], m)
    f.core(g, 16, 20, lambda t, w: "pearl" if t > 1.66 else "pearl_shade" if -150 < w < -30 else "aubergine_dark" if t < 1.0 else "aubergine")
    f.shield(g, 1.28, 0.29, 90, 88, "aubergine", 0.026, 0.012, 0.025, "pearl", 2.5, taper=-0.16, n=28)
    saw(g, f, 1.12, 2.06, -78, 11, 0.110)
    for t, hh in ((1.14, 0.09), (1.30, 0.12), (1.45, 0.09)):
        horn(g, f.at(t, 78, 0.028), f.normal(t, 78), 0.034, hh, "bone", m.to_3x3() @ Vector((0, 0, 0.06)), 7)
    f.vein(g, [(1.04, 6), (1.24, -4), (1.44, -4), (1.60, 2)], 0.010)


# ------------------------------------------------------------------ the dissolving field
def rings(r, b):
    lod = b.tool.lod
    if lod:                                               # plain rings, the pattern is painted on them
        def painted(name, prof, angles, tone):
            g, n = r.part(name, FIELD, b), len(angles)
            verts = [tuple(FIELD + Vector((q * math.cos(math.radians(a)), q * math.sin(math.radians(a)), h))) for q, h in prof for a in angles]
            faces = [(i * n + k, i * n + (k + 1) % n, (i + 1) % len(prof) * n + (k + 1) % n, (i + 1) % len(prof) * n + k) for i in range(len(prof)) for k in range(n)]
            add_faces(g, verts, faces, [tone(k) for _ in prof for k in range(n)])
        if lod == 2:
            painted("Ring", [(0.525, 0.08), (0.628, 0.08), (0.580, 0.186)], [72 * i + e for i in range(5) for e in (-15, 15, 36)], lambda k: "pearl" if k % 3 else "aubergine")
            painted("Ring2", [(0.360, 0.076), (0.462, 0.076), (0.410, 0.150)], [60 * i + e for i in range(6) for e in (-22, 22)], lambda k: "glow_pink" if k % 2 else "bone")
            return
        painted("Ring", [(0.525, 0.085), (0.612, 0.070), (0.630, 0.125), (0.585, 0.188), (0.532, 0.160)], [72 * i + e for i in range(5) for e in (-14, 0, 14, 28, 43)],
                lambda k: "aubergine" if k % 5 < 2 else "pearl")
        painted("Ring2", [(0.358, 0.085), (0.405, 0.068), (0.460, 0.095), (0.415, 0.152)], [45 * i + e for i in range(8) for e in (-15, 0, 15)], lambda k: "bone" if k % 3 < 2 else "glow_pink")
        return
    g = r.part("Ring", FIELD, b)                          # pearl, crystal teeth pointing inwards, dark saddles that show the turning
    shell(g, FIELD, Z, [(0.532, 0.072, "pearl_shade"), (0.600, 0.068, "pearl"), (0.630, 0.100, "pearl"), (0.622, 0.158, "pearl"), (0.585, 0.186, "pearl"), (0.540, 0.166, "pearl_shade"),
                        (0.518, 0.112, "aubergine_dark")], 44)
    count = 10
    for k in range(count if lod < 2 else 0):
        a = 2 * math.pi * (k + 0.5) / count
        out = Vector((math.cos(a), math.sin(a), 0))
        horn(g, FIELD + out * 0.530 + Vector((0, 0, 0.118)), -out, 0.034, 0.056, "glow_pink" if k % 2 else "rose_quartz", (0, 0, 0.02), 5, 0.5, 1, "glow_rose")
    for k in range(5):
        a = 72 * k
        sector(g, FIELD, Z, [(0.560, 0.082), (0.637, 0.092), (0.637, 0.150), (0.592, 0.1945), (0.532, 0.1755)], a - 13, a + 13, "aubergine", 4, 0)
        if lod == 0:
            c = math.radians(a)
            blob(g, FIELD + Vector((math.cos(c) * 0.592, math.sin(c) * 0.592, 0.186)), Z, [(0, -0.02), (0.024, -0.02), (0.020, 0.008), (0, 0.0125)], "glow_rose", 14, lv=0)
    g = r.part("Ring2", FIELD, b)                         # eight bone segments on a glowing core
    shell(g, FIELD, Z, [(0.376, 0.084, "glow_pink"), (0.438, 0.084, "glow_pink"), (0.442, 0.118, "glow_rose"), (0.374, 0.118, "glow_pink")], 40)
    for k in range(8):
        a = 45 * k
        wide = 17.5 if k % 2 else 14.5
        sector(g, FIELD, Z, [(0.353, 0.082), (0.400, 0.066), (0.452, 0.076), (0.462, 0.120), (0.425, 0.158 if k % 2 else 0.146), (0.366, 0.138)], a - wide, a + wide, "bone", 4, 0)


def iris(r, b, k):
    """Sickle blade, hinged on the rim: its front edge ends just past the centre, the next blade covers the seam. Depth: a layer each."""
    h, lod = iris_hinge(k), b.tool.lod
    g = r.part(f"Iris{k}", h, b)
    back = -0.036 + 0.0165 * k
    turn = 2 * math.pi * k / IRIS_COUNT
    edge = [(0.366, 0.018), (0.285, -0.026), (0.200, -0.032), (0.110, -0.018), (0.035, -0.003), (-0.036, 0.004)]
    far = [(0.142, -0.334), (0.112, -0.282), (0.071, -0.212), (0.031, -0.142), (-0.005, -0.081), (-0.045, -0.026)]
    if lod:
        keep = (0, 2, 5) if lod == 1 else (0, 5)
        edge, far = [edge[i] for i in keep], [far[i] for i in keep]
    shares = ((0.0, 0.05, 0.16, 0.21, 0.55, 1.0), (0.0, 0.16, 0.55, 1.0), (0.0, 1.0))[lod]
    tones = (("pearl", "pearl", "glow_pink", "aubergine", "membrane"), ("pearl", "aubergine", "aubergine"), ("aubergine",))[lod]
    raise_ = ((0.004, 0.0105, 0.0105, 0.0095, 0.0105, 0.004), (0.006, 0.010, 0.010, 0.006), (0.009, 0.009))[lod]
    w = len(shares)
    front, rear = [], []
    for i, (e, f) in enumerate(zip(edge, far)):
        for q, up in zip(shares, raise_):
            x, y = e[0] + (f[0] - e[0]) * q, e[1] + (f[1] - e[1]) * q
            if i == 0:                                    # rounded outer end
                rad = 0.366 / math.hypot(x, y)
                x, y = x * rad, y * rad
            p = FIELD + Vector((x * math.cos(turn) - y * math.sin(turn), x * math.sin(turn) + y * math.cos(turn), back))
            rear.append(tuple(p))
            front.append(tuple(p + Vector((0, 0, up))))
    n = len(front)
    faces, colors = [], []
    for i in range(len(edge) - 1):
        for j in range(w - 1):
            q = (i * w + j, i * w + j + 1, (i + 1) * w + j + 1, (i + 1) * w + j)
            faces += [q, tuple(n + v for v in reversed(q))]
            colors += [tones[j], "aubergine_dark"]
    loop = list(range(w)) + [i * w + w - 1 for i in range(1, len(edge))] + [(len(edge) - 1) * w + j for j in reversed(range(w - 1))] + [i * w for i in reversed(range(1, len(edge) - 1))]
    faces += [(loop[i], loop[(i + 1) % len(loop)], n + loop[(i + 1) % len(loop)], n + loop[i]) for i in range(len(loop))]
    add_faces(g, front + rear, faces, colors + ["pearl_shade"] * len(loop))


def field(r, b):
    rings(r, b)
    c = FIELD + Vector((0, 0, -0.18))
    g = r.part("Feldkern", c, b)
    rows = [(0, -0.085, "glow_pink"), (0.13, -0.075, "glow_pink"), (0.205, -0.03, "rose_quartz"), (0.222, 0.0, "rose_quartz"), (0.205, 0.030, "glow_pink"), (0.150, 0.066, "glow_pink"),
            (0.085, 0.084, "glow_rose"), (0, 0.092, "glow_rose")]
    spun(g, c, Z, rows if g.tool.lod < 2 else [rows[0], rows[3], rows[6], rows[7]], 24)
    for k in range(IRIS_COUNT):
        iris(r, b, k)


# ------------------------------------------------------------------ mouth
def mouth(r, b, s, t):
    j = mir(JAW, s)
    g = r.part("Kiefer_" + t, j, b)
    blob(g, j, (s * 0.25, -0.75, 0.45), [(0, -0.10), (0.08, -0.08), (0.112, 0.0), (0.085, 0.07), (0, 0.10)], "membrane", 16, lv=1)
    line = [(s * 0.405, 1.05, 2.02, 0.062), (s * 0.47, 0.985, 2.17, 0.088), (s * 0.455, 0.955, 2.33, 0.082), (s * 0.35, 0.930, 2.46, 0.058), (s * 0.165, 0.915, 2.52, 0.012)]
    tapered(g, line, "bone", 10, 2, squash=0.82)
    tapered(g, [(s * 0.485, 1.025, 2.09, 0.026), (s * 0.550, 1.000, 2.20, 0.062), (s * 0.540, 0.978, 2.32, 0.060), (s * 0.405, 0.935, 2.420, 0.022)], "aubergine", 9, 2, lv=1, squash=1.25)
    for (x, y, z), h in (((0.385, 0.955, 2.27), 0.085), ((0.350, 0.945, 2.37), 0.080), ((0.270, 0.930, 2.445), 0.060)):
        horn(g, (s * x, y, z), (-s, -0.10, 0.12), 0.026, h, "pearl", (0, 0, 0.02), 6, 1.2, 0)
    f = mir(FLAP, s)
    g = r.part("Mundklappe_" + t, f, b)
    tapered(g, [(f.x, f.y + 0.03, f.z - 0.03, 0.050), (s * 0.170, 0.955, 2.095, 0.078), (s * 0.160, 0.870, 2.140, 0.074), (s * 0.145, 0.795, 2.160, 0.018)], "membrane", 10, 2, squash=0.62, up=Z)
    tapered(g, [(s * 0.172, 0.985, 2.125, 0.022), (s * 0.168, 0.930, 2.150, 0.046), (s * 0.158, 0.868, 2.176, 0.040), (s * 0.150, 0.818, 2.182, 0.012)], "aubergine", 9, 2, lv=0, squash=0.8, up=Z)
    # two-part palp
    p, q = mir(PALP[0], s), mir(PALP[1], s)
    g = r.part(f"Taster_{t}0", p, b)
    ball(g, p, 0.088, "membrane", 16, lv=1)
    tapered(g, [(*p, 0.055), (*p.lerp(q, 0.40), 0.076), (*p.lerp(q, 0.72), 0.064), (*q, 0.040)], "aubergine", 10, 2)
    for w in (0.36, 0.80):
        bead(g, p.lerp(q, w), q - p, 0.070 if w < 0.5 else 0.056, 0.040, 0.016, "pearl", 9)
    horn(g, p.lerp(q, 0.55) + Vector((s * 0.055, 0.02, 0)), (s, 0.35, 0.3), 0.026, 0.09, "bone", n=6, lv=0)
    g = r.part(f"Taster_{t}1", q, g)
    e = Vector((s * 0.80, 0.74, 2.70))
    ball(g, q, 0.066, "safety", 14, lv=1)
    tapered(g, [(*q, 0.040), (*(q.lerp(e, 0.35) + Vector((s * 0.02, 0.015, 0))), 0.055), (*q.lerp(e, 0.70), 0.040), (*e, 0.008)], "pearl", 9, 2)
    horn(g, q.lerp(e, 0.55) + Vector((0, -0.03, 0)), (-s * 0.3, -1, 0.25), 0.020, 0.075, "bone", n=6, lv=0)


# ------------------------------------------------------------------ eyes and antennae
EYE_R = 0.190
GAZE = Vector((0.09, -0.03, 1.0))                         # right eye: ahead and a little outwards


def eye(r, b, s, t):
    a, c = mir(EYE, s), mir(EYEBALL, s)
    look = mir(GAZE, s).normalized()
    lod = b.tool.lod
    g = r.part("Auge_" + t, a, b)
    ball(g, a, 0.108, "safety", 14, lv=1)
    up = (c - a).normalized()
    foot = c - up * 0.10
    tapered(g, [(*a, 0.080), (*(a.lerp(foot, 0.35) + Vector((s * 0.012, 0, -0.012))), 0.066), (*a.lerp(foot, 0.75), 0.070), (*foot, 0.082)], "aubergine", 10, 2)
    for q, rad in ((0.30, 0.066), (0.46, 0.064), (0.62, 0.066)):
        bead(g, a.lerp(foot, q) + Vector((s * 0.010, 0, -0.010)), up, rad, 0.042, 0.022, "pearl" if q != 0.46 else "membrane", 9)
    # cup below the ball, the ball itself: dark socket, bright ring, glowing iris round a dark pupil
    spun(g, c, up, [(0.03, -0.225, "pearl_shade"), (0.080, -0.216, "pearl"), (0.103, -0.186, "pearl"), (0.094, -0.158, "pearl_shade"), (0.03, -0.15, "pearl_shade")], 16, 1, True)
    zone = (((0, "aubergine_dark"), (15, "glow_pink"), (27, "glow_pink"), (38, "aubergine_dark"), (46, "pearl"), (62, "pearl"), (82, "aubergine_dark"), (112, "aubergine_dark"), (146, "aubergine_dark"), (180, "aubergine_dark")),
            ((0, "aubergine_dark"), (15, "glow_pink"), (38, "aubergine_dark"), (47, "pearl"), (82, "aubergine_dark"), (130, "aubergine_dark"), (180, "aubergine_dark")),
            ((0, "glow_pink"), (40, "pearl"), (85, "aubergine_dark"), (180, "aubergine_dark")))[lod]
    spun(g, c, look, [(EYE_R * math.sin(math.radians(w)) if 0 < w < 180 else 0, EYE_R * math.cos(math.radians(w)), color) for w, color in zone], 24)
    if lod == 0:                                          # spark in the pupil: the eye looks awake
        d = (look + Vector((-s * 0.05, 0.19, 0))).normalized()
        blob(g, c + d * (EYE_R - 0.004), d, [(0, -0.01), (0.018, -0.01), (0.014, 0.005), (0, 0.007)], "glow_rose", 10, lv=0)
    g = r.part("Lid_" + t, c, g)
    lid(g, c, s)


def lid(g, c, s):
    """Half shell behind the ball, its front edge is the brow, a little lower on the inside; +105 degrees about x lay it over the front."""
    lod = g.tool.lod
    axis = Vector((-s * 0.17, 1.0, -0.80))
    r0, r1 = EYE_R + (0.013, 0.018, 0.034)[lod], EYE_R + (0.036, 0.040, 0.054)[lod]
    outer = ((0, 0, "aubergine"), (24, 0, "aubergine"), (46, 0, "aubergine"), (66, 0, "aubergine"), (74, 0.009, "pearl"), (83, 0.009, "pearl"), (87, 0.002, "pearl"))
    outer = (outer, (outer[0], outer[1], outer[3], outer[4], outer[6]), (outer[0], outer[2], outer[6]))[lod]
    inner = ((87, "aubergine_dark"), (66, "aubergine_dark"), (34, "aubergine_dark"), (0, "aubergine_dark"))
    inner = (inner, inner, (inner[0], inner[2], inner[3]))[lod]
    rows = [(w, r1 + more, color) for w, more, color in outer] + [(w, r0, color) for w, color in inner]
    spun(g, c, axis, [(rad * math.sin(math.radians(w)) if w else 0, rad * math.cos(math.radians(w)), color) for w, rad, color in rows], 24)
    axis.normalize()
    front = Vector((0, 0.8, 1.0)).normalized()
    for a, h in ((40, 0.060), (14, 0.085), (-12, 0.060)):  # crest over the back of the lid
        d = (axis * math.cos(math.radians(a)) + front * math.sin(math.radians(a))).normalized()
        horn(g, c + d * r1, d, 0.027, h, "bone", front * -0.02, 6, 0.4, 0)
    for e in (-1, 1):                                     # the lid hangs on two round ears
        blob(g, c + Vector((e * (r1 - 0.012), 0, 0)), (e, 0, 0), [(0, 0.0), (0.056, 0.0), (0.050, 0.026), (0, 0.032)], "pearl_shade", 14, lv=0)


def antenna(r, b, s, t):
    a, c, e = mir(ANTENNA[0], s), mir(ANTENNA[1], s), Vector((s * 0.95, 3.45, 3.60))
    g = r.part(f"Fuehler_{t}0", a, b)
    ball(g, a, 0.060, "safety", 14, lv=1)
    bow_ = [a, a.lerp(c, 0.35) + Vector((0, 0.05, -0.02)), a.lerp(c, 0.70) + Vector((0, 0.05, -0.02)), c]
    tapered(g, [(*p, w) for p, w in zip(bow_, (0.044, 0.040, 0.032, 0.026))], "aubergine", 8, 2)
    for i, (q, w) in enumerate(((0.35, 0.040), (0.70, 0.032))):
        bead(g, bow_[i + 1], bow_[i + 2] - bow_[i], w, 0.045, 0.015, "pearl", 9)
    g = r.part(f"Fuehler_{t}1", c, g)
    ball(g, c, 0.041, "safety", 12, lv=1)
    mid = c.lerp(e, 0.5) + Vector((0, 0.06, 0))
    tapered(g, [(*c, 0.024), (*mid, 0.020), (*e, 0.011)], "pearl", 7, 4)
    for q in (0.25, 0.52, 0.78):
        p = c.lerp(e, q) + Vector((0, 0.06 * math.sin(math.pi * q), 0))
        bead(g, p, e - c, 0.026 - 0.013 * q, 0.032, 0.011, "aubergine", 7)
    crystal(g, e, e - mid, 0.026, 0.13, lv=2)


# ------------------------------------------------------------------ everything
def build(r, b):
    face(r, b)
    field(r, b)
    for s, t in SIDES:
        g = r.part("Scherenschulter_" + t, mir(SHOULDER, s), b)
        upper_arm(r, g, s)
        g = r.part("Scherenarm_" + t, mir(ELBOW, s), g)
        fore_arm(r, g, s)
        g = r.part("Schere_" + t, mir(WRIST, s), g)
        (crusher if s < 0 else cutter)(r, g, s)
        g = r.part("Scherenfinger_" + t, finger_hinge(s), g)
        (crusher_finger if s < 0 else cutter_finger)(r, g, s)
        mouth(r, b, s, t)
        eye(r, b, s, t)
        antenna(r, b, s, t)
