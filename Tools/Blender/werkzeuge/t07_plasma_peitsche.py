"""07 Plasma-Peitsche (AlienTool_PlasmaLash) after Werkzeuge/bilder_neu/07_Plasma-Peitsche_*.png.

Alien pistol: an organically swelling violet shell (slim neck, full belly, drawn-in rear; wave and scale ridges) caged
by broad pale-gold frames around almond windows (violet or glowing cyan), a nearly closed gold C-claw with broad sickle
horns around the emitter (violet hood over the upper horn, violet blade under the lower one, cyan inlays), a large
pointed-oval faceted gem in the belly, a rear cap with a prong-set gem, and a backwards-curved grip of thick violet ring
bulges with a gold back strap and a gold butt collar (three prongs, three cyan arcs, violet gem). A short cyan plasma thread leaves the emitter in an
S-curve and hangs below the barrel.

Unity space, metres, +Z = working direction, pivot = centre of the grip axis. Dimensions are read off the side view
(1 px = 0.00055 m, origin at side-view pixel (760, 436)) and the two oblique views.

Moving parts: Faden_01..Faden_12 (the plasma thread as a joint chain, each segment hangs under the previous one with
its pivot on the joint; swing about X), Emitter_Kern (glowing emitter core) and Leuchtadern (cyan inlays), both glow
only. Everything else is the static Gehaeuse.
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "AlienTool_PlasmaLash"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienPlasmaLash"

K.PALETTE.update({
    "lash_gold": ((0.97, 0.86, 0.66), K.METAL),
    "lash_gold_dark": ((0.74, 0.60, 0.42), K.METAL),
    "lash_violet": ((0.46, 0.15, 0.56), K.PAINTED),
    "lash_violet_light": ((0.64, 0.33, 0.76), K.PAINTED),
    "lash_violet_dark": ((0.27, 0.10, 0.38), K.PAINTED),
    "lash_indigo": ((0.30, 0.16, 0.46), K.JOINT),
    "lash_indigo_dark": ((0.14, 0.07, 0.24), K.JOINT),
    "lash_gem": ((0.34, 0.16, 0.86), K.CRYSTAL),
    "lash_gem_light": ((0.66, 0.46, 1.00), K.CRYSTAL),
    "lash_socket": ((0.09, 0.06, 0.15), K.JOINT),
    "glow_lash": ((0.04, 0.76, 0.88), K.CRYSTAL),
})

# review cameras matching the three reference images (tag, yaw, pitch; Unity Euler(pitch, yaw, 0))
VIEWS = (("1_vorne-schraeg", 128.0, 22.0), ("2_seite", 90.0, 5.0), ("3_hinten-oben", 40.0, 40.0))

PX = 0.00055
GX, GY = 760.0, 436.0


def P(x, y):
    """Side-view pixel (x right = backwards, y down) -> model (z, y)."""
    return ((GX - x) * PX, (GY - y) * PX)


def V(x_px, y_px, x=0.0):
    z, y = P(x_px, y_px)
    return Vector((x, y, z))


def sgn(v):
    return -1.0 if v < 0 else 1.0


def smooth(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


# ------------------------------------------------------------------ curves
def spline(ctrl, per=8):
    """Catmull-Rom through the control points (Vectors of any size)."""
    pts = [Vector(c) for c in ctrl]
    out = []
    for i in range(len(pts) - 1):
        p0 = pts[i - 1] if i > 0 else pts[0] * 2 - pts[1]
        p1, p2 = pts[i], pts[i + 1]
        p3 = pts[i + 2] if i + 2 < len(pts) else pts[-1] * 2 - pts[-2]
        for k in range(per):
            t = k / per
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t +
                              (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t))
    out.append(pts[-1].copy())
    return out


def resample(pts, n):
    """n + 1 points evenly spaced by arc length."""
    d = [0.0]
    for i in range(1, len(pts)):
        d.append(d[-1] + (pts[i] - pts[i - 1]).length)
    out, j = [], 0
    for k in range(n + 1):
        s = d[-1] * k / n
        while j < len(pts) - 2 and d[j + 1] < s:
            j += 1
        span = d[j + 1] - d[j]
        out.append(pts[j].lerp(pts[j + 1], (s - d[j]) / span if span > 0 else 0.0))
    return out


# ------------------------------------------------------------------ local geometry
def ribbon(points, normals, widths, thicks, n=12, center=False, power=4.0, caps=True):
    """Bar swept along `points`: superellipse section with half axes width/2 along t x normal and thick/2 along the
    normal. center=False puts the bar's inner face on the points (a band lying on a surface)."""
    verts, faces = [], []
    m = len(points)
    e = 2.0 / power
    for i in range(m):
        p = Vector(points[i])
        if i == 0:
            t = Vector(points[1]) - p
        elif i == m - 1:
            t = p - Vector(points[i - 1])
        else:
            t = Vector(points[i + 1]) - Vector(points[i - 1])
        t.normalize()
        nn = Vector(normals[i])
        nn = (nn - t * nn.dot(t)).normalized()
        b = t.cross(nn)
        hw, ht = max(widths[i], 1e-4) / 2, max(thicks[i], 1e-4) / 2
        off = 0.0 if center else ht
        for k in range(n):
            a = 2 * math.pi * (k + 0.5) / n
            c, s = math.cos(a), math.sin(a)
            u = hw * sgn(c) * abs(c) ** e
            v = ht * sgn(s) * abs(s) ** e
            verts.append(tuple(p + b * u + nn * (v + off)))
    for i in range(m - 1):
        a0, b0 = i * n, (i + 1) * n
        faces += [(a0 + k, a0 + (k + 1) % n, b0 + (k + 1) % n, b0 + k) for k in range(n)]
    if caps:
        faces.append(tuple(reversed(range(n))))
        faces.append(tuple(range((m - 1) * n, m * n)))
    return verts, faces


def taper(count, start=0.0, end=0.0, floor=0.08):
    """Width factors along a band: pointed over the first `start` / last `end` share of its length."""
    out = []
    for i in range(count):
        u = i / (count - 1)
        f = 1.0
        if start > 0:
            f = min(f, floor + (1 - floor) * smooth(0, start, u) ** 0.6)
        if end > 0:
            f = min(f, floor + (1 - floor) * smooth(0, end, 1 - u) ** 0.6)
        out.append(f)
    return out


def sphere(part, center, r, color, n=10, rings=6):
    prof = [(r * math.sin(math.pi * i / rings), -r * math.cos(math.pi * i / rings)) for i in range(rings + 1)]
    part.lathe(Matrix.Translation(center), prof, color, n=n)


# ------------------------------------------------------------------ body shell (tapering superellipse loft)
# side-view stations: (x px, top px, bottom px, half width px)
# organic swelling: slim neck behind the claw, full belly under the gem, drawn in again towards the rear cap
BODY = [(398, 270, 366, 24), (412, 252, 384, 32), (440, 238, 397, 42), (480, 229, 401, 51), (530, 226, 398, 57),
        (580, 231, 390, 57), (625, 243, 377, 50), (665, 258, 364, 41), (705, 272, 354, 34), (745, 282, 351, 31),
        (785, 289, 353, 31), (806, 293, 356, 32), (818, 296, 357, 32)]
BODY_POW = 2.4
_ROWS = sorted(((GX - x) * PX, (GY - (t + b) / 2) * PX, (b - t) / 2 * PX, w * PX) for x, t, b, w in BODY)


def body_section(z):
    """(centre y, half height, half width) at z, Catmull-Rom through the stations."""
    rows = _ROWS
    if z <= rows[0][0]:
        return rows[0][1:]
    if z >= rows[-1][0]:
        return rows[-1][1:]
    i = max(k for k in range(len(rows) - 1) if rows[k][0] <= z)
    r0, r1, r2, r3 = rows[max(i - 1, 0)], rows[i], rows[i + 1], rows[min(i + 2, len(rows) - 1)]
    t = (z - r1[0]) / (r2[0] - r1[0])
    out = []
    for c in (1, 2, 3):
        p0, p1, p2, p3 = r0[c], r1[c], r2[c], r3[c]
        out.append(0.5 * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t +
                          (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    return tuple(out)


def body_point(z, theta, lift=0.0):
    """Point on the shell at z and section angle theta (0 = +X side, 90 deg = top) and its outward normal."""
    yc, hh, hw = body_section(z)
    e, p = 2.0 / BODY_POW, BODY_POW
    c, s = math.cos(theta), math.sin(theta)
    x, y = hw * sgn(c) * abs(c) ** e, hh * sgn(s) * abs(s) ** e
    n = Vector((sgn(c) * abs(c) ** (e * (p - 1)) / hw, sgn(s) * abs(s) ** (e * (p - 1)) / hh, 0.0))
    n = n.normalized() if n.length > 1e-9 else Vector((c, s, 0.0))
    return Vector((x, yc + y, z)) + n * lift, n


def side_theta(z, y, side):
    yc, hh, _ = body_section(z)
    v = max(-0.998, min(0.998, (y - yc) / hh))
    th = math.asin(sgn(v) * abs(v) ** (BODY_POW / 2))
    return th if side > 0 else math.pi - th


def body_loft(nz=44, nt=36):
    z0, z1 = _ROWS[0][0], _ROWS[-1][0]
    verts, faces = [], []
    for i in range(nz + 1):
        z = z0 + (z1 - z0) * i / nz
        for k in range(nt):
            verts.append(tuple(body_point(z, 2 * math.pi * k / nt)[0]))
    for i in range(nz):
        a, b = i * nt, (i + 1) * nt
        faces += [(a + k, b + k, b + (k + 1) % nt, a + (k + 1) % nt) for k in range(nt)]
    faces.append(tuple(range(nt)))
    faces.append(tuple(reversed(range(nz * nt, (nz + 1) * nt))))
    return verts, faces


def side_band(px, side, lift=-0.0006, per=6):
    """Band path drawn in the side view, laid onto the shell on one side: (points, normals)."""
    curve = spline([Vector(P(x, y)) for x, y in px], per)
    pts, nrm = [], []
    for c in curve:
        p, n = body_point(c[0], side_theta(c[0], c[1], side), lift)
        pts.append(p)
        nrm.append(n)
    return pts, nrm


def crest_band(px, lift=-0.0006, per=6):
    """Band drawn on the +X side up to the top, mirrored to -X and joined over the crest."""
    pr, nr = side_band(px, 1, lift, per)
    pl, nl = side_band(px, -1, lift, per)
    z = pr[-1].z
    apex, an = body_point(z, math.pi / 2, lift)
    return list(reversed(pl)) + [apex] + pr, list(reversed(nl)) + [an] + nr


def top_point(z, x, lift=0.0):
    """Point on the upper shell at z with lateral offset x."""
    yc, hh, hw = body_section(z)
    c = min(0.999, abs(x) / hw) ** (BODY_POW / 2)
    th = math.acos(c) if x >= 0 else math.pi - math.acos(c)
    return body_point(z, th, lift)


def put_band(part, path, color, width, thick, start=0.0, end=0.0, n=10):
    pts, nrm = path
    f = taper(len(pts), start, end)
    part.add(ribbon(pts, nrm, [width * k for k in f], [thick * (0.5 + 0.5 * k) for k in f], n=n), None, color)


# ------------------------------------------------------------------ C-claw around the emitter
C_Z, C_Y = P(325, 320)          # claw centre = emitter axis
C_RZ, C_RY = 72 * PX, 86 * PX    # centre line of the gold band (half axes)
C_A0, C_A1 = 30.0, 330.0         # horn tips (deg from +Z towards +Y): the C is open only 60 deg at the front


def claw_radius(a):
    """Both horns swell outwards and curl back in at their sickle tips."""
    d = min(a - C_A0, C_A1 - a)
    return 1.0 + 0.05 * smooth(80, 40, d) - 0.11 * smooth(26, 0, d)


def claw_point(a, extra=0.0, x=0.0):
    r = claw_radius(a)
    ar = math.radians(a)
    return Vector((x, C_Y + (C_RY * r + extra) * math.sin(ar), C_Z + (C_RZ * r + extra) * math.cos(ar)))


CLAW_T = 0.0115   # extra X thickness of the gold band away from the tips
# radial width of the gold band by angle: broad sickle horns at the front, a slimmer rim under the hood
CLAW_W = [(30, 0.0008), (36, 0.0100), (48, 0.0180), (64, 0.0215), (84, 0.0185), (108, 0.0115), (160, 0.0095),
          (180, 0.0110), (200, 0.0095), (250, 0.0115), (276, 0.0190), (296, 0.0215), (312, 0.0180),
          (324, 0.0100), (330, 0.0008)]
HOOD_A = (66.0, 174.0)    # violet shell over the upper horn (front .. back)
LOW_A = (192.0, 276.0)    # violet blade under the lower horn (back .. front)


def table(tab, x):
    if x <= tab[0][0]:
        return tab[0][1]
    for (x0, y0), (x1, y1) in zip(tab, tab[1:]):
        if x <= x1:
            u = (x - x0) / (x1 - x0)
            u = u * u * (3 - 2 * u)
            return y0 + (y1 - y0) * u
    return tab[-1][1]


def claw_thick(a):
    return 0.0040 + CLAW_T * min(smooth(0, 55, a - C_A0), smooth(0, 55, C_A1 - a)) ** 0.5


def hood_frame(a, lower=False):
    """Centre offset (radial, beyond the gold centre line), radial width and X width of the violet shells."""
    a0, a1 = LOW_A if lower else HOOD_A
    u = (a - a0) / (a1 - a0)
    g = 1 - u if lower else u                     # 0 at the front end .. 1 where it meets the head
    front = smooth(0.0, 0.40, g) if not lower else smooth(0.0, 0.25, g)
    hw = 0.0020 + (0.0095 if not lower else 0.0060) * front
    if lower:
        xw = 0.014 + 0.020 * g ** 1.3
    else:
        xw = 0.016 + 0.026 * smooth(0.0, 1.0, g) ** 0.8
    xw *= 0.30 + 0.70 * front
    # the shell's thin front end lies on the outer edge of the gold horn, further back it sits outside it
    return table(CLAW_W, a) * (0.20 + 0.30 * front) + hw / 2 - 0.0010, hw, xw


def claw(body, glow):
    steps = 72
    ang = [C_A0 + (C_A1 - C_A0) * i / steps for i in range(steps + 1)]
    pts = [claw_point(a) for a in ang]
    body.add(ribbon(pts, [(1, 0, 0)] * len(pts), [table(CLAW_W, a) for a in ang], [claw_thick(a) for a in ang],
                    n=14, center=True, power=3.0), None, "lash_gold")
    # violet shell over the upper horn (widens into the head) and the blade under the lower horn
    for lower in (False, True):
        a0, a1 = LOW_A if lower else HOOD_A
        hs = 40
        hp, hw, xw = [], [], []
        for i in range(hs + 1):
            a = a0 + (a1 - a0) * i / hs
            off, w, x = hood_frame(a, lower)
            hp.append(claw_point(a, off))
            hw.append(w)
            xw.append(x)
        body.add(ribbon(hp, [(1, 0, 0)] * len(hp), hw, xw, n=16, center=True, power=2.6), None, "lash_violet")
    # cyan inlays on both faces of the gold band where it meets the shells
    for a0, a1 in ((HOOD_A[0] - 22, HOOD_A[1] - 14), (LOW_A[0] + 14, LOW_A[1] + 20)):
        cs = 30
        for s in (-1, 1):
            cp = []
            for i in range(cs + 1):
                a = a0 + (a1 - a0) * i / cs
                cp.append(claw_point(a, table(CLAW_W, a) * 0.28, s * (claw_thick(a) / 2 - 0.0002)))
            f = taper(len(cp), 0.2, 0.2)
            glow.add(ribbon(cp, [(s, 0, 0)] * len(cp), [0.0028 * k for k in f], [0.0010] * len(cp), n=8), None,
                     "glow_lash")


# ------------------------------------------------------------------ emitter (lathe along +Z on the claw centre)
EMIT_Z = C_Z - 0.0070   # emitter face sits inside the claw, on its centre


def emitter(body, core):
    M = Matrix.Translation((0.0, C_Y, EMIT_Z))
    # violet bulb behind the emitter, coming out of the shell nose
    body.lathe(M, [(0, -0.032), (0.016, -0.032), (0.0240, -0.025), (0.0275, -0.017), (0.0262, -0.010),
                   (0.0200, -0.005), (0, -0.005)], "lash_violet", n=32)
    for k in range(8):   # ribbed segments on the housing
        a = 2 * math.pi * (k + 0.5) / 8
        pts = [Vector((math.cos(a) * r, C_Y + math.sin(a) * r, EMIT_Z + z)) for r, z in
               ((0.0170, -0.0300), (0.0245, -0.0240), (0.0280, -0.0170), (0.0266, -0.0100), (0.0205, -0.0055))]
        rad = Vector((math.cos(a), math.sin(a), 0))
        body.add(ribbon(pts, [rad] * 5, [0.0016] * 5, [0.0012] * 5, n=6), None, "lash_violet_light")
    # gold rosette flange with four spikes
    body.ring(M, 0.0110, 0.0215, -0.0105, -0.0060, "lash_gold", n=28)
    body.ring(M, 0.0200, 0.0235, -0.0095, -0.0070, "lash_gold_dark", n=28, bevel=0.0006)
    for k in range(4):
        a = math.pi / 2 * k
        radial = Vector((math.cos(a), math.sin(a), 0.0))
        tang = Vector((-math.sin(a), math.cos(a), 0.0))
        up = (radial + Vector((0, 0, 0.35))).normalized()
        m = Matrix((tang, up, tang.cross(up))).transposed().to_4x4()
        m.translation = Vector((0.0, C_Y, EMIT_Z)) + radial * 0.0215 + Vector((0, 0, -0.0085))
        body.frustum(m, (0.0060, 0.0050), (0.0008, 0.0008), 0.0070, "lash_gold", bevel=0.0006)
    # gold nozzle ring, dark socket, studs
    body.lathe(M, [(0.0080, -0.0080), (0.0135, -0.0080), (0.0150, -0.0050), (0.0150, 0.0030), (0.0128, 0.0062),
                   (0.0080, 0.0062)], "lash_gold", n=28, closed=True)
    body.cyl(M, 0.0082, -0.0090, 0.0012, "lash_socket", n=24)
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        sphere(body, Vector((math.cos(a) * 0.0141, C_Y + math.sin(a) * 0.0141, EMIT_Z + 0.0040)), 0.0011,
               "lash_gold_dark", n=6, rings=3)
    # glowing core: a short dome with a ring around it
    core.lathe(M, [(0, -0.003), (0.0068, -0.003), (0.0066, 0.0016), (0.0040, 0.0046), (0, 0.0054)], "glow_lash",
               n=24)
    core.ring(M, 0.0076, 0.0081, -0.0040, 0.0020, "glow_lash", n=24, bevel=0.0)
    for k in range(4):
        a = math.pi / 2 * k + math.pi / 4
        sphere(core, Vector((math.cos(a) * 0.0160, C_Y + math.sin(a) * 0.0160, EMIT_Z - 0.0060)), 0.0016, "glow_lash",
               n=8, rings=4)


# ------------------------------------------------------------------ gold exoskeleton on the shell
BAND_T = 0.0058
FRAME_W = 0.0135


def almond(p0, p1, up, down, n=22):
    """Closed pointed-oval outline in side-view pixels, from p0 to p1, bulging `up` above and `down` below the chord."""
    upper, lower = [], []
    for i in range(n + 1):
        u = i / n
        bx, by = p0[0] + (p1[0] - p0[0]) * u, p0[1] + (p1[1] - p0[1]) * u
        b = math.sin(math.pi * u) ** 0.8
        upper.append((bx, by - up * b))
        lower.append((bx, by + down * b))
    return upper, lower


def almond_inset(up_lo, k):
    """The almond shrunk towards its chord by factor k (window fills and wave arcs)."""
    upper, lower = up_lo
    mid = [((a[0] + b[0]) / 2, (a[1] + b[1]) / 2) for a, b in zip(upper, lower)]
    return ([(m[0] + (a[0] - m[0]) * k, m[1] + (a[1] - m[1]) * k) for a, m in zip(upper, mid)],
            [(m[0] + (b[0] - m[0]) * k, m[1] + (b[1] - m[1]) * k) for b, m in zip(lower, mid)])


def frame_loop(body, outline, side, width=FRAME_W):
    upper, lower = outline
    loop = upper + list(reversed(lower[1:-1])) + [upper[0], upper[1]]
    pts, nrm = side_band(loop, side, lift=-0.0008, per=1)
    # broad at the waist of the window, narrower where two frames run together at the points
    n = len(pts)
    wid = [width * (0.80 + 0.20 * abs(math.sin(math.pi * 2 * i / (n - 2)))) for i in range(n)]
    body.add(ribbon(pts, nrm, wid, [BAND_T] * n, n=10, caps=False), None, "lash_gold")


def window_fill(part, outline, side, color, k=0.86, cols=16, rows=4, lift=0.0004):
    """Surface patch inside an almond (a glowing window); shrunk by k so the frame covers its edge."""
    upper, lower = almond_inset(outline, k)
    idx = [round(i * (len(upper) - 1) / cols) for i in range(cols + 1)]
    verts, faces = [], []
    for i in idx:
        for j in range(rows + 1):
            v = j / rows
            x = upper[i][0] + (lower[i][0] - upper[i][0]) * v
            y = upper[i][1] + (lower[i][1] - upper[i][1]) * v
            z, yy = P(x, y)
            verts.append(tuple(body_point(z, side_theta(z, yy, side), lift)[0]))
    for i in range(cols):
        for j in range(rows):
            a = i * (rows + 1) + j
            faces.append((a, a + 1, a + rows + 2, a + rows + 1))
    part.add((verts, faces), None, color)


def wave_arcs(body, outline, side, count=3):
    """Raised wave arcs inside a violet window, following its upper edge."""
    for k in range(count):
        upper, _ = almond_inset(outline, 0.78 - 0.22 * k)
        pts, nrm = side_band(upper[2:-2], side, lift=-0.0003, per=1)
        f = taper(len(pts), 0.25, 0.25)
        body.add(ribbon(pts, nrm, [0.0017 * q for q in f], [0.0013] * len(pts), n=6), None, "lash_violet_light")


# windows of the cage (side-view pixels): violet ones carry wave arcs, cyan ones glow
# neighbouring windows overlap by about a frame width, so their frames merge into one flowing cage
WIN_VIOLET = [((406, 302), (566, 270), 26, 22),      # front upper, under the gem
              ((566, 296), (724, 290), 22, 18),      # middle upper, behind the gem
              ((430, 383), (590, 377), 9, 10)]       # belly
WIN_CYAN = [((410, 334), (606, 346), 15, 14),        # long front lower window
            ((598, 330), (704, 326), 10, 9),         # middle lower window
            ((738, 318), (800, 326), 5, 6)]          # slit in the rear frame


def exoskeleton(body, glow):
    # front V over the crest, in front of the gem
    put_band(body, crest_band([(388, 268), (412, 254), (446, 240), (480, 230), (500, 227)]), "lash_gold",
             0.0135, BAND_T, 0.08, 0.0)
    for s in (-1, 1):
        for p0, p1, up, dn in WIN_VIOLET:
            frame_loop(body, almond(p0, p1, up, dn), s)
            wave_arcs(body, almond(p0, p1, up, dn), s)
        for p0, p1, up, dn in WIN_CYAN:
            outline = almond(p0, p1, up, dn)
            frame_loop(body, outline, s, FRAME_W * 0.85)
            window_fill(glow, outline, s, "glow_lash")
        # rear frame: arch over the grip from the belly to the rear node, then up to the top
        put_band(body, side_band([(620, 370), (640, 354), (668, 346), (700, 342), (735, 341), (770, 340),
                                  (796, 324), (803, 300)], s), "lash_gold", 0.0150, BAND_T, 0.12, 0.0)
    # rear top crest of the frame
    put_band(body, crest_band([(803, 308), (804, 293)]), "lash_gold", 0.0150, BAND_T)
    # pointed fin on the crest behind the gem
    fin, fn = body_point(P(712, 0)[0], math.pi / 2, -0.001)
    m = Matrix((Vector((1, 0, 0)), fn, Vector((1, 0, 0)).cross(fn))).transposed().to_4x4()
    m.translation = fin
    body.add(K.geo_prism([(0.016, -0.002), (0.004, 0.005), (-0.016, 0.011), (-0.008, -0.002)], -0.0040, 0.0040),
             m @ SWAP_UVW, "lash_gold", 0.0014)


SWAP_UVW = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))  # (u, v, w) -> (x=w, y=v, z=u)


def ridges(body):
    """Fine raised scale arcs on the open shell (rear section and the top behind the claw)."""
    for x0, x1, th0, th1, rows in ((708, 796, 18, 162, 5), (402, 470, 40, 140, 3)):
        z0, z1 = P(x0, 0)[0], P(x1, 0)[0]
        for r in range(rows):
            z = z0 + (z1 - z0) * (r + 0.5) / rows
            cols = 7
            for c in range(cols):
                tc = math.radians(th0 + (th1 - th0) * (c + 0.5 * (r % 2) + 0.25) / cols)
                if tc > math.radians(th1):
                    continue
                pts, nrm = [], []
                for i in range(7):
                    ph = math.radians(-75 + 150 * i / 6)
                    zz = z - 0.0045 * math.cos(ph) + 0.0030
                    p, n = body_point(zz, tc + math.radians(9) * math.sin(ph), -0.0003)
                    pts.append(p)
                    nrm.append(n)
                f = taper(7, 0.3, 0.3)
                body.add(ribbon(pts, nrm, [0.0015 * q for q in f], [0.0011] * 7, n=6), None, "lash_violet_light")
    # concentric ridges on the hood over the claw (top and both flanks)
    for k in range(3):
        for s in (-1, 0, 1):
            pts, nrm = [], []
            a0, a1 = HOOD_A[0] + 14 + 8 * k, HOOD_A[1] - 6
            for i in range(14):
                a = a0 + (a1 - a0) * i / 13
                off, hw, xw = hood_frame(a)
                if s == 0:
                    pts.append(claw_point(a, off + hw / 2 * 0.93, 0.0))
                    ar = math.radians(a)
                    nrm.append((0, math.sin(ar), math.cos(ar)))
                else:
                    pts.append(claw_point(a, off + hw * (0.30 - 0.22 * k), s * xw / 2 * 0.97))
                    nrm.append((s, 0, 0))
            f = taper(len(pts), 0.3, 0.3)
            body.add(ribbon(pts, nrm, [0.0016 * q for q in f], [0.0011] * len(pts), n=6), None, "lash_violet_light")
            if s == 0:
                break


# ------------------------------------------------------------------ gems
def gem_top(body):
    """Large pointed-oval violet gem sunk into the belly of the shell: girdle, two facet rings, table, alternating
    dark and light facets; gold setting with pointed ends and a gold arrow behind it."""
    z0, z1 = P(668, 0)[0], P(505, 0)[0]
    zc, half_w = (z0 + z1) / 2, 0.0215
    half = 6
    outline = [(z1, 0.0)]
    for i in range(1, half):
        u = i / half
        outline.append((z1 + (z0 - z1) * u, half_w * math.sin(math.pi * u) ** 0.85))
    outline.append((z0, 0.0))
    for i in range(half - 1, 0, -1):
        u = i / half
        outline.append((z1 + (z0 - z1) * u, -half_w * math.sin(math.pi * u) ** 0.85))
    n = len(outline)
    up = Vector((0, 1, 0))
    top_c = top_point(zc, 0.0, 0.0)[0]
    base = [top_point(z, x, -0.0010)[0] for z, x in outline]
    ring_a = [top_c + (b - top_c) * 0.72 + up * 0.0085 for b in base]
    ring_b = [top_c + (b - top_c) * 0.38 + up * 0.0140 for b in base]
    table = top_c + up * 0.0152
    deep = top_c - up * 0.010
    verts = [tuple(v) for v in base + ring_a + ring_b + [table, deep]]
    dark, light = [], []
    for k in range(n):
        k1 = (k + 1) % n
        (dark if k % 2 else light).append((k, k1, n + k))
        (light if k % 2 else dark).append((k1, n + k1, n + k))
        (dark if k % 2 else light).append((n + k, n + k1, 2 * n + k1, 2 * n + k))
        (light if k % 2 else dark).append((2 * n + k, 2 * n + k1, 3 * n))
        dark.append((k1, k, 3 * n + 1))
    body.add((verts, dark), None, "lash_gem")
    body.add((verts, light), None, "lash_gem_light")
    # setting: thick gold rim on the outline
    rim = [Vector((x * 1.08, 0.0, z1 + (z - z1) * 1.0)) for z, x in outline] + []
    rim = spline([Vector((x * 1.08, 0.0, z)) for z, x in outline + outline[:1]], 3)
    pts, nrm = [], []
    for v in rim:
        p, nn = top_point(v.z, v.x, -0.0008)
        pts.append(p)
        nrm.append(nn)
    body.add(ribbon(pts, nrm, [0.0100] * len(pts), [0.0085] * len(pts), n=10, caps=False), None, "lash_gold")
    for s in (-1, 1):
        arrow = [top_point(z0 - 0.002 - 0.004 * i, s * (0.018 * (1 - i / 7) + 0.002), -0.0006) for i in range(8)]
        put_band(body, ([a[0] for a in arrow], [a[1] for a in arrow]), "lash_gold", 0.0090, 0.0050, 0.0, 0.3)


def facet_gem(part, M, r, h, color="lash_gem", light="lash_gem_light", n=8):
    """Round faceted gem on the local +Z of M: girdle, crown ring, table, pavilion into the mount."""
    girdle = [M @ Vector((r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n), 0)) for k in range(n)]
    crown = [M @ Vector((0.58 * r * math.cos(2 * math.pi * (k + 0.5) / n),
                         0.58 * r * math.sin(2 * math.pi * (k + 0.5) / n), 0.65 * h)) for k in range(n)]
    table = M @ Vector((0, 0, h))
    bottom = M @ Vector((0, 0, -0.6 * h))
    verts = [tuple(v) for v in girdle + crown + [table, bottom]]
    faces = []
    for k in range(n):
        k1 = (k + 1) % n
        faces.append((k, k1, n + k))
        faces.append((k1, n + k1, n + k))
        faces.append((n + k, n + k1, 2 * n))
        faces.append((k1, k, 2 * n + 1))
    part.add((verts, faces), None, color)
    inner = [M @ Vector((0.30 * r * math.cos(2 * math.pi * k / n), 0.30 * r * math.sin(2 * math.pi * k / n),
                         h + 0.0004)) for k in range(n)]
    part.add(([tuple(v) for v in inner] + [tuple(M @ Vector((0, 0, h + 0.0012)))],
              [(k, (k + 1) % n, n) for k in range(n)]), None, light)


# ------------------------------------------------------------------ rear cap
def prong_cap(body, glow, M, r_ring, r_gem, h_gem, depth):
    """Gem mount on the local -Z face of M: gold ring, dark seat, faceted gem, three gold prongs bent over the gem
    (12, 4 and 8 o'clock) and three cyan arcs on the ring between them."""
    body.lathe(M, [(r_ring * 0.74, 0.0040), (r_ring * 0.94, 0.0030), (r_ring, -0.0010), (r_ring * 0.99, -depth * 0.6),
                   (r_ring * 0.93, -depth), (r_ring * 0.74, -depth)], "lash_gold", n=40, closed=True)
    body.lathe(M, [(0, -depth * 0.55), (r_ring * 0.76, -depth * 0.55), (r_ring * 0.76, 0.0), (0, 0.0)],
               "lash_violet_dark", n=32)
    facet_gem(body, M @ Matrix.Translation((0, 0, -depth * 0.55)) @ Matrix.Rotation(math.pi, 4, 'Y'), r_gem, h_gem)
    flip = M @ Matrix.Rotation(math.pi, 4, 'Y')   # local +Z now points out of the face
    for k in range(3):
        a = math.pi / 2 + 2 * math.pi * k / 3
        radial = Vector((math.cos(a), math.sin(a), 0))
        pts, nrm, wid, thk = [], [], [], []
        for i in range(9):
            u = i / 8
            r = r_ring * (0.97 - 0.50 * u)
            z = depth + (depth * 0.55 + h_gem * 0.80 - depth) * u + 0.0030 * math.sin(math.pi * u)
            pts.append(flip @ (radial * r + Vector((0, 0, z))))
            nrm.append((flip.to_3x3() @ (Vector((0, 0, 1)) * 0.7 + radial * 0.3)).normalized())
            wid.append(r_ring * (0.30 - 0.18 * u))
            thk.append(0.0040 * (1 - 0.4 * u))
        body.add(ribbon(pts, nrm, wid, thk, n=10, center=True), None, "lash_gold")
        arc, an = [], []
        for i in range(10):
            aa = a + math.radians(22 + 76 * i / 9)
            arc.append(flip @ Vector((math.cos(aa) * r_ring * 0.87, math.sin(aa) * r_ring * 0.87, depth + 0.0003)))
            an.append((flip.to_3x3() @ Vector((0, 0, 1))).normalized())
        f = taper(10, 0.25, 0.25)
        glow.add(ribbon(arc, an, [r_ring * 0.16 * q for q in f], [0.0012] * 10, n=8), None, "glow_lash")


def rear_cap(body, glow):
    zc, yc = P(812, 342)
    M = Matrix.Translation((0.0, yc, zc))
    # violet collar where the slim rear body widens into the cap
    body.lathe(M, [(0.0150, 0.0140), (0.0205, 0.0110), (0.0240, 0.0040), (0.0240, -0.0010), (0, -0.0010),
                   (0, 0.0140)], "lash_violet", n=36)
    prong_cap(body, glow, M @ Matrix.Translation((0, 0, -0.0010)), 0.0262, 0.0150, 0.0085, 0.0120)
    # small spikes on both sides of the ring (side view), cyan slits above and below them
    for s in (-1, 1):
        radial = Vector((s, 0, 0))
        d = (radial + Vector((0, 0, -0.6))).normalized()
        m = Matrix((Vector((0, 1, 0)), d, Vector((0, 1, 0)).cross(d))).transposed().to_4x4()
        m.translation = Vector((s * 0.0255, yc, zc - 0.0060))
        body.frustum(m, (0.0070, 0.0060), (0.0008, 0.0008), 0.0085, "lash_gold", bevel=0.0006)
        for a in (34, -34):
            ar = math.radians(a)
            pts = []
            for i in range(6):
                aa = ar + math.radians(18) * (i / 5 - 0.5) * sgn(a)
                pts.append(Vector((s * math.cos(aa) * 0.0263, yc + math.sin(aa) * 0.0263, zc - 0.0060)))
            nrm = [Vector((p.x, p.y - yc, 0)).normalized() for p in pts]
            f = taper(6, 0.3, 0.3)
            glow.add(ribbon(pts, nrm, [0.0030 * q for q in f], [0.0012] * 6, n=8), None, "glow_lash")


# ------------------------------------------------------------------ grip
# centre line in the side view: grows out of the belly under the arch and bends backwards towards the butt
GRIP_PX = [(708, 340), (726, 382), (748, 422), (774, 459), (806, 492)]
RIB0, RIB1, RIBS = 0.20, 0.93, 5


def _grip_line(n=60):
    pts = resample(spline([Vector((0.0, *reversed(P(x, y)))) for x, y in GRIP_PX], 10), n)
    out = []
    for i, c in enumerate(pts):
        t = (pts[min(i + 1, n)] - pts[max(i - 1, 0)]).normalized()
        front = Vector((0.0, t.z, -t.y))          # perpendicular in the side plane, pointing forwards
        out.append((c, t, front))
    return out


GRIP_LINE = _grip_line()


def grip_frame(t):
    i = t * (len(GRIP_LINE) - 1)
    k = min(int(i), len(GRIP_LINE) - 2)
    u = i - k
    (c0, t0, f0), (c1, t1, f1) = GRIP_LINE[k], GRIP_LINE[k + 1]
    return c0.lerp(c1, u), t0.lerp(t1, u).normalized(), f0.lerp(f1, u).normalized()


def grip_rib(t):
    """Thick rounded ring bulges with sharp grooves between them (1 = base radius)."""
    if t < RIB0 or t > RIB1:
        return 1.0
    u = (t - RIB0) / (RIB1 - RIB0) * RIBS
    return 1.0 + 0.14 * math.sin(math.pi * (u - math.floor(u))) ** 0.5


def grip_half(t):
    flare = smooth(0.30, 0.0, t)     # flows out of the body: deep at the top, under the arch
    return 0.0255 + 0.0040 * smooth(0.5, 1.0, t) + 0.0150 * flare, 0.0165 + 0.0025 * smooth(0.4, 1.0, t)


def grip(body, glow):
    nt, ns = 32, 84
    verts, faces = [], []
    e = 2 / 2.3
    side = Vector((1, 0, 0))
    for i in range(ns + 1):
        t = i / ns
        c, _, front = grip_frame(t)
        d, w = grip_half(t)
        k = grip_rib(t)
        for j in range(nt):
            a = 2 * math.pi * j / nt
            ca, sa = math.cos(a), math.sin(a)
            verts.append(tuple(c + front * (d * k * sgn(ca) * abs(ca) ** e) + side * (w * k * sgn(sa) * abs(sa) ** e)))
    for i in range(ns):
        a0, b0 = i * nt, (i + 1) * nt
        faces += [(a0 + j, a0 + (j + 1) % nt, b0 + (j + 1) % nt, b0 + j) for j in range(nt)]
    faces.append(tuple(reversed(range(nt))))
    faces.append(tuple(range(ns * nt, (ns + 1) * nt)))
    body.add((verts, faces), None, "lash_indigo")
    # dark grooves between the ring bulges
    for r in range(0, RIBS + 1):
        t = RIB0 + (RIB1 - RIB0) * r / RIBS
        c, ax, _ = grip_frame(t)
        d, w = grip_half(t)
        m = K.axis_frame(c, ax) @ Matrix.Diagonal((w / d, 1.0, 1.0, 1.0))
        body.ring(m, d * 0.98, d * 1.025, -0.0010, 0.0010, "lash_indigo_dark", n=32, bevel=0.0)
    # gold back strap from the frame node down to the butt collar
    pts, nrm, widths = [], [], []
    for i in range(30):
        t = 0.04 + 0.94 * i / 29
        c, _, front = grip_frame(t)
        d, _ = grip_half(t)
        pts.append(c - front * (d * (1.13 if RIB0 <= t <= RIB1 else 1.02)))
        nrm.append(-front)
        widths.append(0.0175 + 0.016 * smooth(0.25, 0.04, t))
    body.add(ribbon(pts, nrm, widths, [0.0058] * 30, n=12), None, "lash_gold")
    # butt collar, face, prongs, cyan arcs, gem
    cb, ax, _ = grip_frame(1.0)
    d, w = grip_half(1.0)
    sx = w / d
    M = K.axis_frame(cb, ax) @ Matrix.Diagonal((sx, 1.0, 1.0, 1.0))
    body.lathe(M, [(d * 0.92, -0.0170), (d * 1.12, -0.0150), (d * 1.24, -0.0090), (d * 1.24, 0.0010),
                   (d * 1.14, 0.0055), (d * 0.86, 0.0055)], "lash_gold", n=40, closed=True)
    body.lathe(M, [(0, 0.0030), (d * 0.90, 0.0030), (d * 0.88, 0.0060), (0, 0.0060)], "lash_violet_dark", n=40)
    for k in range(3):
        a = math.pi / 2 + 2 * math.pi * k / 3
        radial = Vector((math.cos(a), math.sin(a), 0))
        local = Matrix((radial, radial.cross(Vector((0, 0, -1))), Vector((0, 0, 1)))).transposed().to_4x4()
        local.translation = radial * (d * 0.62) + Vector((0, 0, 0.0068))
        body.box((0, 0, 0), (d * 0.62, 0.0050, 0.0038), "lash_gold", bevel=0.0012, matrix=M @ local)
        pts, nrm = [], []
        for i in range(10):
            aa = a + math.radians(18 + 84 * i / 9)
            pts.append(M @ Vector((math.cos(aa) * d * 0.70, math.sin(aa) * d * 0.70, 0.0061)))
            nrm.append((M.to_3x3() @ Vector((0, 0, 1))).normalized())
        f = taper(10, 0.25, 0.25)
        glow.add(ribbon(pts, nrm, [0.0042 * q for q in f], [0.0012] * 10, n=8), None, "glow_lash")
    facet_gem(body, K.axis_frame(cb + ax * 0.0055, ax), 0.0115, 0.0068)
    body.lathe(K.axis_frame(cb + ax * 0.0050, ax), [(0.0108, 0.0), (0.0132, 0.0), (0.0132, 0.0028),
                                                    (0.0108, 0.0028)], "lash_gold", n=24, closed=True)


# ------------------------------------------------------------------ plasma thread (joint chain)
SEG = 12
SUB = 5
# S-curve of the resting thread in the side view (leaves the emitter, loops forward and down, hooks back under)
THREAD_PX = [(337, 321), (306, 323), (268, 330), (238, 341), (212, 357), (193, 381), (184, 406), (187, 432),
             (200, 457), (222, 479), (255, 498), (300, 514), (350, 527), (395, 542), (430, 561), (454, 582),
             (462, 600), (446, 611)]
THREAD_R = 0.0064


def _thread():
    ctrl = [Vector((0.0, *reversed(P(x, y)))) for x, y in THREAD_PX]
    pts = resample(spline(ctrl, 10), SEG * SUB)
    joints = [pts[i * SUB] for i in range(SEG + 1)]
    elev, prev = [], 0.0
    for i in range(SEG):
        d = joints[i + 1] - joints[i]
        e = math.degrees(math.atan2(d.y, d.z))
        while e - prev > 180:
            e -= 360
        while e - prev < -180:
            e += 360
        elev.append(e)
        prev = e
    bends = [elev[0]] + [elev[i] - elev[i - 1] for i in range(1, SEG)]
    return pts, joints, bends


THREAD_PTS, THREAD_JOINTS, THREAD_BENDS = _thread()


def thread_radius(s):
    if s < 0.78:
        return THREAD_R * (1.0 - 0.28 * s)
    return max(0.00035, THREAD_R * 0.78 * ((1.0 - s) / 0.22) ** 0.85)


def thread(t):
    parts = []
    parent = None
    total = SEG * SUB
    for i in range(SEG):
        name = f"Faden_{i + 1:02d}"
        seg = t.part(name, tuple(THREAD_JOINTS[i]), parent=parent)
        idx = list(range(i * SUB, (i + 1) * SUB + 1))
        pts = [THREAD_PTS[j] for j in idx]
        rr = [thread_radius(j / total) for j in idx]
        seg.add(ribbon(pts, [(1, 0, 0)] * len(pts), [2 * r for r in rr], [2 * r * 0.82 for r in rr], n=10,
                       center=True, power=2.0, caps=(i == SEG - 1)), None, "glow_lash")
        sphere(seg, pts[0], rr[0] * 0.80, "glow_lash", n=10, rings=5)
        parts.append(seg)
        parent = seg
    return parts


# ------------------------------------------------------------------ game data
IDLE_HZ = 0.5          # idle wave: one period = 2 s = the 48-frame Idle loop
WORK_HZ = 2.5          # ripple running down the extended thread
PHASE_STEP = 0.065     # phase lag per segment, the wave travels from the emitter to the tip
LASH_SCALE = 1.30      # the whole thread lashes out longer (uniform scale about the emitter)

# Single action: every successful cut (at most every 0.5 s, a held button repeats) is one shot cycle.
PROFILE = {"shot_rise": 0.08, "shot_fall": 0.35}
# longest extent 0.375 m (resting thread to rear gem) x 1.15 = 0.43 m, as large in the hand as the old model
HAND = {"scale": 1.15}


def _rig():
    rig = [
        {"part": "Emitter_Kern", "kind": "glow", "by": "shot", "idle": 2.4, "work": 4.2, "pulse_idle": 0.45,
         "pulse_work": 0.0, "hz_idle": IDLE_HZ, "hz_work": IDLE_HZ},
        {"part": "Leuchtadern", "kind": "glow", "by": "shot", "idle": 1.8, "work": 3.2, "pulse_idle": 0.35,
         "pulse_work": 0.0, "hz_idle": IDLE_HZ, "hz_work": IDLE_HZ, "phase": 0.25},
    ]
    for i in range(SEG):
        name = f"Faden_{i + 1:02d}"
        phase = round((-PHASE_STEP * i) % 1.0, 4)
        amp = round(1.6 + 0.30 * i, 2)
        # the idle base cancels the wave at accumulator 0, so the game starts (and the take's frame 0 is) exactly in
        # the modelled pose; the wave then wanders through it
        rig.append({"part": name, "kind": "swing", "by": "shot", "axis": [1, 0, 0],
                    "idle": round(-amp * math.sin(2 * math.pi * phase), 3), "work": round(THREAD_BENDS[i], 2),
                    "pulse_idle": amp, "pulse_work": 3.0,
                    "hz_idle": IDLE_HZ, "hz_work": WORK_HZ, "phase": phase})
        if i == 0:
            rig.append({"part": name, "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 1.0,
                        "work": LASH_SCALE})
        rig.append({"part": name, "kind": "glow", "by": "shot", "idle": 2.4, "work": 3.8, "pulse_idle": 0.3,
                    "pulse_work": 0.0, "hz_idle": IDLE_HZ, "hz_work": IDLE_HZ, "phase": phase})
    return rig


RIG = _rig()


def build():
    t = K.Tool(NAME, CATEGORY, "Plasma-Peitsche (Alien) v3: goldene C-Klaue um den Emitter, violette Schale, "
                               "Pivot = Griffachse, +Z. Faden_01..12 = Gelenkkette (Schwenk um X), "
                               "Emitter_Kern und Leuchtadern leuchten.")
    body = t.part("Gehaeuse")
    glow = t.part("Leuchtadern", (0.0, 0.050, 0.080))
    core = t.part("Emitter_Kern", (0.0, C_Y, EMIT_Z))
    body.add(body_loft(), None, "lash_violet")
    claw(body, glow)
    emitter(body, core)
    exoskeleton(body, glow)
    ridges(body)
    gem_top(body)
    rear_cap(body, glow)
    grip(body, glow)
    thread(t)
    t.build()
    animate(t)
    return t


# ------------------------------------------------------------------ preview take (same maths as Player/ToolRig.cs)
def _ease(x):
    return x * x * (3 - 2 * x)


def _shot(tt):
    if tt is None:
        return 0.0
    rise, fall = PROFILE["shot_rise"], PROFILE["shot_fall"]
    if tt < rise:
        return _ease(tt / rise)
    return _ease(min(1.0, max(0.0, 1 - (tt - rise) / fall)))


def simulate(frames, strike_frame=None, fps=K.FPS, sub=8):
    """Steps the rig like ToolRig.Step (accumulators integrate the eased weight) -> values per frame and channel."""
    acc = [0.0] * len(RIG)
    out = []
    since = None
    dt = 1.0 / fps / sub
    for f in range(frames + 1):
        if strike_frame is not None and f == strike_frame:
            since = 0.0
        w = _shot(since)
        vals = []
        for c, ch in enumerate(RIG):
            pulse = ch.get("pulse_idle", 0) + (ch.get("pulse_work", 0) - ch.get("pulse_idle", 0)) * w
            base = ch["idle"] + (ch["work"] - ch["idle"]) * w
            vals.append(base + pulse * math.sin(2 * math.pi * (acc[c] + ch.get("phase", 0))))
        out.append(vals)
        for _ in range(sub):
            w0 = _shot(since)
            for c, ch in enumerate(RIG):
                hz = ch.get("hz_idle", 0) + (ch.get("hz_work", 0) - ch.get("hz_idle", 0)) * w0
                acc[c] = (acc[c] + hz * dt) % 1.0
            if since is not None:
                since += dt
    return out


def animate(t):
    """Idle 0-48 (one wave period, loops), Einsatz 48-62 (strike at 48: unfold, ripple, curl back)."""
    idle_end, end = 48, 62
    values = simulate(end, strike_frame=idle_end)
    for f in range(end + 1):
        vals = values[f]
        if f == idle_end:
            # the idle wave has run exactly one period: frame 48 equals frame 0
            vals = values[0]
        for c, ch in enumerate(RIG):
            if ch["kind"] == "swing":
                # Unity AngleAxis(v, X) is a Blender turn of -v about the mirrored axis (the kit maps points with
                # an improper transform), so the preview keys the negated angle to show the game's motion
                t.key_angle(ch["part"], f, ch["axis"], -vals[c])
            elif ch["kind"] == "scale":
                t.key_scale(ch["part"], f, vals[c])
    t.section("Idle", 0, True)
    t.section("Einsatz", idle_end, False)
    t.end(end)
    t.name_actions("PlasmaPeitsche")
