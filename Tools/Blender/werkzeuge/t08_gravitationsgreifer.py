"""08 Gravitationsgreifer (AlienGravityGrapple) after Werkzeuge/bilder_neu/08_Gravitationsgreifer_*.png.

Alien tech: a large, thick emitter ring (pearl-beige core, purple shield panels with gold contour lines, four cyan
crystals in claw settings) with a glowing, eccentric field funnel inside. Four slender double struts with crystal
slivers carry it from a purple teardrop pod (crystal eyes on both flanks, nose crystal, rear emblem). Below the rear of the pod
a closed D-loop: the wrapped dark purple grip at the back, a pearl loop in front, a crystal at the bottom.

Unity space, metres, +Z = working direction (field axis), pivot = centre of the wrapped grip.
Dimensions read off the side view (1 px = 0.0008 m, grip centre at px (810, 450)) and the two oblique views.

Moving parts:
  Feld              field funnel (glow), pivot on the ring axis: slow spin of the eccentric pattern while held,
                    contracts concentrically (scale) and spins faster on a lift
  Welle             glowing rim band at the inner ring edge: on a lift it runs back to the pod nose and shrinks
  Strebenkristall_1/2/3, Kern
                    crystal slivers on the struts (ring -> pod) and the pod crystals: glow pulses that travel from
                    the ring to the grip (phase-shifted), strong on a lift
  Ringkristalle     the four ring crystals: drained by a lift, recharge over the 2 s cooldown
Everything else is the static Gehaeuse.
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "AlienTool_GravityGrapple"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienGravityGrapple"

K.PALETTE["alien_violett"] = ((0.40, 0.18, 0.60), K.PAINTED)
K.PALETTE["alien_violett_dunkel"] = ((0.24, 0.16, 0.42), K.PAINTED)
K.PALETTE["alien_perl"] = ((0.86, 0.63, 0.53), K.PAINTED)
K.PALETTE["alien_perl_dunkel"] = ((0.66, 0.48, 0.48), K.PAINTED)
K.PALETTE["alien_gold"] = ((0.88, 0.68, 0.38), K.METAL)
K.PALETTE["glow_alien"] = ((0.05, 0.68, 0.62), K.CRYSTAL)
K.PALETTE["glow_feld"] = ((0.00, 0.60, 0.64), K.CRYSTAL)
K.PALETTE["glow_feld_tief"] = ((0.01, 0.16, 0.24), K.CRYSTAL)
K.PALETTE["glow_feld_hell"] = ((0.05, 0.72, 0.72), K.CRYSTAL)
K.PALETTE["glow_feld_violett"] = ((0.20, 0.16, 0.45), K.CRYSTAL)

AY = 0.078                 # height of the common axis of ring and pod above the grip centre
RING_Z = 0.451             # centre plane of the ring
RING_IN, RING_OUT = 0.128, 0.166
RING_Z0, RING_Z1 = 0.421, 0.481
RC = Vector((0.0, AY, RING_Z))

# field motion (the game uses the same values through RIG below)
IDLE_SPIN = 45.0           # deg/s, one full turn of the eccentric pattern per 8 s idle loop
WORK_SPIN = 300.0
FIELD_SQUEEZE = 0.30       # field scale at the height of a lift
WAVE_BACK = 0.22           # how far the rim band runs back towards the grip (m)
WAVE_SQUEEZE = 0.28
SHOT_RISE, SHOT_FALL = 0.30, 1.10

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
# One lift every 2.0 s at most (held key repeats): every channel follows the single-use envelope `shot`, the ring
# crystals follow the recharge (`charge`, 0 right after a lift, full again after the cooldown).
PROFILE = {"shot_rise": SHOT_RISE, "shot_fall": SHOT_FALL}
# longest dimension 0.52 m (ring to grip) -> about 0.42 m in the hand (old model 0.37 m, the ring may read larger)
HAND = {"scale": 0.80}
# review cameras matching the three reference images (tag, yaw, pitch)
VIEWS = (("1_vorne-schraeg", 127.0, 12.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 0.0, 28.0))
_WAVE = {"kind": "glow", "by": "shot", "idle": 1.4, "work": 2.6, "pulse_idle": 0.35, "pulse_work": 1.3,
         "hz_idle": 0.25, "hz_work": 1.4}
RIG = [
    {"part": "Feld", "kind": "spin", "by": "shot", "axis": [0, 0, 1], "idle": IDLE_SPIN, "work": WORK_SPIN},
    {"part": "Feld", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 1.0, "work": FIELD_SQUEEZE},
    {"part": "Feld", "kind": "glow", "by": "shot", "idle": 1.8, "work": 3.6, "pulse_idle": 0.4, "pulse_work": 0.2,
     "hz_idle": 0.25, "hz_work": 0.25},
    {"part": "Welle", "kind": "slide", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": -WAVE_BACK},
    {"part": "Welle", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 1.0, "work": WAVE_SQUEEZE},
    {"part": "Welle", "kind": "glow", "by": "shot", "idle": 1.8, "work": 4.0, "pulse_idle": 0.3, "pulse_work": 0.0,
     "hz_idle": 0.25, "hz_work": 0.25},
    dict(_WAVE, part="Strebenkristall_1", phase=0.0),
    dict(_WAVE, part="Strebenkristall_2", phase=-0.12),
    dict(_WAVE, part="Strebenkristall_3", phase=-0.24),
    dict(_WAVE, part="Kern", phase=-0.36),
    {"part": "Ringkristalle", "kind": "glow", "by": "charge", "idle": 0.7, "work": 2.4},
]


# ------------------------------------------------------------------ local geometry helpers (Unity space)
def frame_m(origin, x, y, z):
    m = Matrix((Vector(x).normalized(), Vector(y).normalized(), Vector(z).normalized())).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def bezier(p0, p1, p2, p3, n):
    p0, p1, p2, p3 = (Vector(p) for p in (p0, p1, p2, p3))
    out = []
    for i in range(n + 1):
        t = i / n
        a = 1 - t
        out.append(a * a * a * p0 + 3 * a * a * t * p1 + 3 * a * t * t * p2 + t * t * t * p3)
    return out


def geo_tsweep(points, radius, n=10, squash=1.0, caps=True, closed=False, twist_ref=None):
    """Tube along a polyline with a radius function radius(t), t in [0, 1] (parallel transport frames). `squash`
    (number or function of t) flattens the section along the binormal; the wide axis starts as t0 x twist_ref."""
    pts = [Vector(p) for p in points]
    count = len(pts)
    t0 = (pts[1] - pts[0]).normalized()
    ref = Vector(twist_ref) if twist_ref else (Vector((0, 1, 0)) if abs(t0.y) < 0.9 else Vector((1, 0, 0)))
    normal = t0.cross(ref).normalized()
    verts, faces, rings = [], [], []
    for i, p in enumerate(pts):
        if closed:
            t = ((p - pts[i - 1]).normalized() + (pts[(i + 1) % count] - p).normalized()).normalized()
        elif i == 0:
            t = t0
        elif i == count - 1:
            t = (p - pts[i - 1]).normalized()
        else:
            t = ((p - pts[i - 1]).normalized() + (pts[i + 1] - p).normalized()).normalized()
        normal = (normal - t * normal.dot(t)).normalized()
        b = t.cross(normal)
        r = radius(i / (count - 1)) if callable(radius) else radius
        sq = squash(i / (count - 1)) if callable(squash) else squash
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n
            verts.append(tuple(p + normal * (math.cos(a) * r) + b * (math.sin(a) * r * sq)))
            ring.append(len(verts) - 1)
        rings.append(ring)
    links = list(zip(rings, rings[1:])) + ([(rings[-1], rings[0])] if closed else [])
    for a, b in links:
        faces += [(a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]) for k in range(n)]
    if caps and not closed:
        faces.append(tuple(reversed(rings[0])))
        faces.append(tuple(rings[-1]))
    return verts, faces


def geo_shell(top, bottom, nu, nv):
    """Closed solid between two surfaces top(u, v) and bottom(u, v), u, v in [-1, 1] (pillows, panels)."""
    verts, faces = [], []
    grid = {}
    for layer, fn in ((0, top), (1, bottom)):
        for i in range(nu + 1):
            for j in range(nv + 1):
                u, v = -1 + 2 * i / nu, -1 + 2 * j / nv
                verts.append(tuple(fn(u, v)))
                grid[layer, i, j] = len(verts) - 1
    for i in range(nu):
        for j in range(nv):
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            faces.append(tuple(grid[0, a, b] for a, b in q))
            faces.append(tuple(grid[1, a, b] for a, b in reversed(q)))
    border = [(i, 0) for i in range(nu)] + [(nu, j) for j in range(nv)] + \
             [(i, nv) for i in range(nu, 0, -1)] + [(0, j) for j in range(nv, 0, -1)]
    for k in range(len(border)):
        a, b = border[k], border[(k + 1) % len(border)]
        faces.append((grid[0, a[0], a[1]], grid[0, b[0], b[1]], grid[1, b[0], b[1]], grid[1, a[0], a[1]]))
    return verts, faces


def geo_gem(length, width, crown, pavilion, table=0.42, girdle=0.0015):
    """Faceted lens-shaped crystal: long axis local Y, width local X, crown towards local +Z."""
    L, W = length / 2, width / 2
    outline = [(0, L), (-0.72 * W, 0.55 * L), (-W, 0), (-0.72 * W, -0.55 * L), (0, -L), (0.72 * W, -0.55 * L),
               (W, 0), (0.72 * W, 0.55 * L)]
    n = len(outline)
    verts = [(x, y, 0.0) for x, y in outline] + [(x, y, girdle) for x, y in outline]
    verts += [(x * table, y * table, girdle + crown) for x, y in outline]
    verts.append((0, 0, -pavilion))
    apex = len(verts) - 1
    faces = []
    for k in range(n):
        k1 = (k + 1) % n
        faces.append((k, k1, n + k1, n + k))
        faces.append((n + k, n + k1, 2 * n + k1, 2 * n + k))
        faces.append((k1, k, apex))
    faces.append(tuple(range(2 * n, 3 * n)))
    return verts, faces


def torus(part, matrix, r0, r_tube, color, n=40, m=8):
    prof = [(r0 + r_tube * math.cos(2 * math.pi * k / m), r_tube * math.sin(2 * math.pi * k / m)) for k in range(m)]
    part.lathe(matrix, prof, color, n=n, closed=True)


def gold_line(part, pts, r=0.0010):
    if len(pts) > 1:
        part.add(geo_tsweep(pts, r, n=4), None, "alien_gold")


def smooth_table(table, x):
    """Catmull-Rom through (x, y) samples (x ascending)."""
    xs = [p[0] for p in table]
    if x <= xs[0]:
        return table[0][1]
    if x >= xs[-1]:
        return table[-1][1]
    i = max(k for k in range(len(xs) - 1) if xs[k] <= x)
    x0, x1 = xs[i], xs[i + 1]
    t = (x - x0) / (x1 - x0)
    y0 = table[max(i - 1, 0)][1]
    y1, y2 = table[i][1], table[i + 1][1]
    y3 = table[min(i + 2, len(table) - 1)][1]
    return 0.5 * ((2 * y1) + (-y0 + y2) * t + (2 * y0 - 5 * y1 + 4 * y2 - y3) * t * t +
                  (-y0 + 3 * y1 - 3 * y2 + y3) * t * t * t)


# ------------------------------------------------------------------ the emitter ring
def ring_pt(r, theta, z):
    return Vector((r * math.cos(theta), AY + r * math.sin(theta), z))


# ring cross-section: a rounded, bulging superellipse (not a flat cylinder), centre radius RS_R
RS_R, RS_IN, RS_OUT, RS_B, RS_N = 0.147, 0.019, 0.0215, 0.030, 2.6


def core_r(dz):
    """Outer (barrel) radius of the ring at axial offset dz from its centre plane."""
    return RS_R + RS_OUT * max(0.0, 1 - (abs(dz) / RS_B) ** RS_N) ** (1 / RS_N)


def core_z(dr, face):
    """Front (face +1) / rear (face -1) surface of the ring at radial offset dr from RS_R."""
    a = RS_OUT if dr > 0 else RS_IN
    return RING_Z + face * RS_B * max(0.0, 1 - (abs(dr) / a) ** RS_N) ** (1 / RS_N)


def ring_core(body):
    M = Matrix.Translation((0, AY, 0))
    sec = []
    for k in range(40):
        t = 2 * math.pi * k / 40
        c, sn = math.cos(t), math.sin(t)
        sec.append((RS_R + (RS_OUT if c > 0 else RS_IN) * math.copysign(abs(c) ** (2 / RS_N), c),
                    RING_Z + RS_B * math.copysign(abs(sn) ** (2 / RS_N), sn)))
    body.lathe(M, sec, "alien_perl", n=64, closed=True)
    # raised beads on the outer shoulders (front and rear) and the inner front lip frame the panels
    ca, sa = math.cos(math.radians(40)), math.sin(math.radians(40))
    rb = RS_R + RS_OUT * ca ** (2 / RS_N) + 0.0012
    zb = RS_B * sa ** (2 / RS_N) + 0.0012
    for face in (1, -1):
        torus(body, Matrix.Translation((0, AY, RING_Z + face * zb)), rb, 0.0046, "alien_perl", n=64, m=8)
    torus(body, Matrix.Translation((0, AY, RING_Z + 0.0215)), RING_IN + 0.0042, 0.0040, "alien_perl", n=64, m=8)
    torus(body, Matrix.Translation((0, AY, RING_Z - 0.0215)), RING_IN + 0.0035, 0.0030, "alien_perl_dunkel", n=64,
          m=6)


PANEL_SPAN = math.radians(23.0)


def barrel_panel(body, theta):
    """Purple shield set into the bulging barrel between two crystal settings (pearl frame round it, so it reads
    inset), with gold contour lines."""
    def hw(u):
        return 0.0182 * max(0.10, (1 - abs(u) ** 2.6)) ** 0.5

    def top_r(u, v):
        dz = v * hw(u)
        return core_r(dz) + 0.0004 + 0.0030 * (max(0.0, 1 - u * u) ** 0.30) * (max(0.0, 1 - v * v) ** 0.45)

    def top(u, v):
        return ring_pt(top_r(u, v), theta + u * PANEL_SPAN, RING_Z + v * hw(u))

    def bottom(u, v):
        return ring_pt(core_r(v * hw(u)) - 0.006, theta + u * PANEL_SPAN, RING_Z + v * hw(u))

    frame = [ring_pt(core_r(hw(math.cos(a)) * math.sin(a)) + 0.0010, theta + math.cos(a) * 1.04 * PANEL_SPAN,
                     RING_Z + 1.12 * hw(math.cos(a)) * math.sin(a)) for a in [2 * math.pi * k / 36 for k in range(36)]]
    body.add(geo_tsweep(frame, 0.0021, n=6, closed=True, caps=False), None, "alien_perl")
    body.add(geo_shell(top, bottom, 18, 6), None, "alien_violett")
    # gold lines: two parallel to the outline, nested arcs round the centre
    for s in (-0.72, 0.72):
        gold_line(body, [ring_pt(top_r(u, s) + 0.0010, theta + u * PANEL_SPAN, RING_Z + s * hw(u))
                         for u in [-0.80 + 1.6 * i / 16 for i in range(17)]])
    for k, rad in enumerate((0.25, 0.48)):
        pts = []
        for i in range(15):
            a = math.radians(-120 + 240 * i / 14) + (math.pi if theta % math.pi > math.pi / 2 else 0)
            u, v = rad * math.cos(a), rad * 1.3 * math.sin(a)
            pts.append(ring_pt(top_r(u, v) + 0.0010, theta + u * PANEL_SPAN, RING_Z + v * hw(u)))
        gold_line(body, pts)


def face_panel(body, theta, face):
    """Purple inset on the front (face +1) or rear (face -1) face of the ring, with two gold lines."""
    span = math.radians(29.0)
    def hw(u):
        return 0.0105 * max(0.12, (1 - abs(u) ** 2.4)) ** 0.5

    def top_z(u, v):
        return core_z(0.1465 + v * hw(u) - RS_R, face) + face * (
            0.0003 + 0.0030 * (max(0.0, 1 - u * u) ** 0.3) * (max(0.0, 1 - v * v) ** 0.5))

    def top(u, v):
        return ring_pt(0.1465 + v * hw(u), theta + u * span, top_z(u, v))

    def bottom(u, v):
        return ring_pt(0.1465 + v * hw(u), theta + u * span, core_z(0.1465 + v * hw(u) - RS_R, face) - face * 0.006)

    body.add(geo_shell(top, bottom, 14, 4), None, "alien_violett")
    for sv in (-0.55, 0.55):
        gold_line(body, [ring_pt(0.1465 + sv * hw(u), theta + u * span, top_z(u, sv) + face * 0.0009)
                         for u in [-0.75 + 1.5 * i / 12 for i in range(13)]], 0.0008)


def ring_frame(theta, r):
    """Frame at a crystal setting on the barrel: x = axial (+Z), y = tangential, z = radial out."""
    n = Vector((math.cos(theta), math.sin(theta), 0))
    t = Vector((-math.sin(theta), math.cos(theta), 0))
    return frame_m(RC + n * r, (0, 0, 1), t, n)


def side_setting(body, gems, theta):
    """Large oval setting on the flank of the ring (side view): dark back plate, pearl frame, long crystal."""
    def oval(off, u, v):
        dz = 0.0215 * v * max(0.0, 1 - u * u) ** 0.5
        r = core_r(dz) + off
        return ring_pt(r, theta + 0.046 * u / r, RING_Z + dz)

    body.add(geo_shell(lambda u, v: oval(0.0020, u, v), lambda u, v: oval(-0.008, u, v), 12, 6), None,
             "alien_violett_dunkel")
    path = []
    for i in range(32):
        a = 2 * math.pi * i / 32
        sv, dz = 0.050 * math.cos(a), 0.0255 * math.sin(a)
        r = core_r(dz) + 0.0030
        path.append(ring_pt(r, theta + sv / r, RING_Z + dz))
    body.add(geo_tsweep(path, 0.0050, n=8, closed=True, caps=False), None, "alien_perl")
    gems.add(geo_gem(0.066, 0.028, 0.0105, 0.004), ring_frame(theta, core_r(0) + 0.0015), "glow_alien")


def top_setting(body, gems, theta):
    """Crystal standing on the ring at the top / bottom in a pointed pearl saddle that wraps over both rims."""
    m = ring_frame(theta, core_r(0) - 0.005)

    def saddle(u, v, h):
        # u across the ring (axial, local x), v along the circumference (local y); pointed towards the rims
        w = 0.030 * (1 - 0.55 * abs(u) ** 1.5)
        return m @ Vector((0.036 * u, w * v, h))

    body.add(geo_shell(lambda u, v: saddle(u, v, 0.0030 + 0.0080 * (1 - u * u) ** 0.5 * (1 - v * v) ** 0.5),
                       lambda u, v: saddle(u, v, -0.006), 10, 6), None, "alien_perl")
    gems.add(geo_gem(0.042, 0.030, 0.013, 0.004), ring_frame(theta, core_r(0) + 0.0055), "glow_alien")
    # raised pearl collar round the crystal
    path = [m @ Vector((0.019 * math.cos(a), 0.025 * math.sin(a), 0.0105)) for a in
            [2 * math.pi * k / 24 for k in range(24)]]
    body.add(geo_tsweep(path, 0.0030, n=6, closed=True, caps=False), None, "alien_perl")


def ring(body, gems):
    ring_core(body)
    for k in range(4):
        theta = math.radians(45 + 90 * k)
        barrel_panel(body, theta)
        face_panel(body, theta, 1)
        face_panel(body, theta, -1)
    for theta in (0.0, math.pi):
        side_setting(body, gems, theta)
    for theta in (math.pi / 2, -math.pi / 2):
        top_setting(body, gems, theta)


# ------------------------------------------------------------------ the field inside the ring
FIELD_R = RING_IN + 0.0015
FIELD_RINGS = (0.116, 0.101, 0.087, 0.074, 0.062, 0.051, 0.041, 0.032, 0.024, 0.017)


def field_z(r):
    """Depth of the funnel membrane at distance r from the axis: from the front lip down to a wide, flat bottom
    just behind the ring (the glow seen behind the ring in the side view)."""
    x = min(1.0, r / FIELD_R)
    return RING_Z0 - 0.008 + (RING_Z1 - 0.012 - (RING_Z0 - 0.008)) * x ** 2.6


def field(feld, welle):
    """Funnel membrane (dark teal), a brighter outer band, thin bright contour rings whose centres drift off the axis
    in a spiral (so the turning pattern reads), crescents on some of them and a violet core."""
    M = Matrix.Translation((0, AY, 0))
    steps = 18
    front = [(FIELD_R * (1 - i / steps) ** 0.8, 0.0) for i in range(steps + 1)]
    front = [(r, field_z(r)) for r, _ in front]
    shell = front + [(r, z - 0.0018) for r, z in reversed(front)]
    feld.lathe(M, [p for p in shell if p[0] > 1e-5] + [], "glow_feld_tief", n=64, closed=True)
    band = [(r, field_z(r) + 0.0008) for r in [FIELD_R - (FIELD_R - 0.100) * i / 6 for i in range(7)]]
    feld.lathe(M, band + [(r, z - 0.0012) for r, z in reversed(band)], "glow_feld", n=64, closed=True)
    feld.lathe(M, [(0, field_z(0) + 0.0007), (0.0140, field_z(0.014) + 0.0007), (0.0140, field_z(0.014) - 0.0005),
                   (0, field_z(0) - 0.0005)], "glow_feld_violett", n=32, closed=True)

    def contour(i, rr):
        e = 0.0125 * (1 - rr / FIELD_R) ** 1.3
        ang = 0.65 * i
        return Vector((e * math.cos(ang), e * math.sin(ang)))

    for i, rr in enumerate(FIELD_RINGS):
        c = contour(i, rr)
        pts = []
        for k in range(44):
            a = 2 * math.pi * k / 44
            x, y = c.x + rr * math.cos(a), c.y + rr * math.sin(a)
            pts.append((x, AY + y, field_z(math.hypot(x, y)) + 0.0012))
        feld.add(geo_tsweep(pts[::-1], 0.0011 + 0.0003 * (i < 3), n=4, closed=True, caps=False), None,
                 "glow_feld_hell")
        # the same contour on the back face (the field reads from behind through the ring, view 3)
        back = [(x, y, z - 0.0042) for x, y, z in pts[::2]]
        feld.add(geo_tsweep(back, 0.0010, n=4, closed=True, caps=False), None, "glow_feld_hell")
    # asymmetric crescents (the part of the pattern that visibly wanders round while held)
    for (i, a0, a1, w) in ((1, 20, 160, 0.0034), (3, 200, 310, 0.0028), (5, 70, 150, 0.0024), (7, 250, 330, 0.002)):
        rr = (FIELD_RINGS[i] + FIELD_RINGS[i + 1]) / 2
        c = contour(i, rr)
        pts = []
        for k in range(17):
            a = math.radians(a0 + (a1 - a0) * k / 16)
            x, y = c.x + rr * math.cos(a), c.y + rr * math.sin(a)
            pts.append((x, AY + y, field_z(math.hypot(x, y)) + 0.0016))
        feld.add(geo_tsweep(pts, lambda t, w=w: 0.0004 + w * math.sin(math.pi * t), n=6, squash=0.35), None,
                 "glow_feld_hell")
    # rim band (its own part): the glowing inner edge of the ring that runs back on a lift
    torus(welle, Matrix.Translation((0, AY, RING_Z1 - 0.012)), RING_IN - 0.0015, 0.0034, "glow_feld_hell", n=64,
          m=8)


# ------------------------------------------------------------------ pod
POD = [(-0.006, 0.000), (-0.0045, 0.022), (-0.001, 0.035), (0.006, 0.0465), (0.018, 0.0570), (0.036, 0.0645),
       (0.060, 0.0690), (0.086, 0.0700), (0.112, 0.0670), (0.136, 0.0600), (0.158, 0.0505), (0.180, 0.0395),
       (0.200, 0.0285), (0.218, 0.0180), (0.233, 0.0090), (0.242, 0.0030), (0.246, 0.000)]


def pod_r(z):
    return max(0.0, smooth_table(POD, z))


def pod_pt(z, phi, lift=0.0):
    r = pod_r(z) + lift
    return Vector((r * math.cos(phi), AY + r * math.sin(phi), z))


def pod_lathe(part, z0, z1, color, lift=0.0, steps=26, n=48):
    prof = []
    for i in range(steps + 1):
        z = z0 + (z1 - z0) * i / steps
        prof.append((pod_r(z) + lift, z))
    if prof[0][0] > 1e-4:
        prof.insert(0, (0.0, z0))
    if prof[-1][0] > 1e-4:
        prof.append((0.0, z1))
    part.lathe(Matrix.Translation((0, AY, 0)), prof, color, n=n)


EYE_Z, EYE_LEN, EYE_H = 0.142, 0.058, 0.0270


def eye_h(zn):
    return EYE_H * max(0.0, 1 - zn * zn) ** 0.9


def eye(body, kern, phi0):
    side = 1 if math.cos(phi0) > 0 else -1

    def surf(zn, hn, lift):
        z = EYE_Z + EYE_LEN * zn
        return pod_pt(z, phi0 + side * hn * eye_h(zn) / max(0.01, pod_r(z)), lift)

    body.add(geo_shell(lambda u, v: surf(u, v, 0.0030), lambda u, v: surf(u, v, -0.006), 14, 4), None,
             "alien_violett_dunkel")
    path = [surf(math.cos(a), math.sin(a) * 1.18, 0.0034) for a in [2 * math.pi * k / 36 for k in range(36)]]
    body.add(geo_tsweep(path, 0.0046, n=8, closed=True, caps=False), None, "alien_perl")
    # crystal: long axis along Z, crown out of the flank
    n = (pod_pt(EYE_Z, phi0) - Vector((0, AY, EYE_Z))).normalized()
    m = frame_m(pod_pt(EYE_Z, phi0, 0.0022), Vector((0, 0, 1)).cross(n), (0, 0, 1), n)
    kern.add(geo_gem(0.100, 0.042, 0.0120, 0.004), m, "glow_alien")
    # gold contour arcs round the rear tip of the eye and parallel to it
    for rad in (0.016, 0.026, 0.036):
        pts = []
        for i in range(17):
            a = math.radians(105 + 150 * i / 16)
            z = EYE_Z - EYE_LEN + 0.004 + rad * math.cos(a)
            h = rad * math.sin(a)
            pts.append(pod_pt(z, phi0 + side * h / pod_r(z), 0.0010))
        gold_line(body, pts)
    for s in (-1, 1):
        pts = []
        for i in range(15):
            zn = -0.85 + 1.5 * i / 14
            z = EYE_Z + EYE_LEN * zn
            h = s * (eye_h(zn) + 0.0105)
            pts.append(pod_pt(z, phi0 + side * h / pod_r(z), 0.0010))
        gold_line(body, pts)


def pod_rib(body, phi_at, z0, z1, r0=0.0045):
    pts = []
    for i in range(19):
        t = i / 18
        z = z1 + (z0 - z1) * t
        pts.append(pod_pt(z, phi_at(t), 0.0012))
    body.add(geo_tsweep(pts, lambda t: 0.0010 + r0 * math.sin(math.pi * (0.08 + 0.84 * t)) ** 0.6, n=8,
                        squash=0.6), None, "alien_perl")


def pod(body, kern):
    pod_lathe(body, -0.006, 0.172, "alien_violett")
    pod_lathe(body, 0.166, 0.246, "alien_perl", lift=0.0014, steps=14)
    torus(body, Matrix.Translation((0, AY, 0.168)), pod_r(0.168) + 0.0010, 0.0042, "alien_perl", n=48, m=8)
    for phi0 in (0.0, math.pi):
        eye(body, kern, phi0)
    # longitudinal pearl ribs above and below the eyes, a spine on top and one underneath
    for phi0 in (0.0, math.pi):
        sgn = 1 if phi0 == 0.0 else -1
        for up in (1, -1):
            body_phi = phi0 + sgn * up * math.radians(42)
            pod_rib(body, lambda t, b=body_phi, u=up, s=sgn: b + s * u * math.radians(18) * t * t, 0.030, 0.170)
    pod_rib(body, lambda t: math.radians(-90), 0.025, 0.170, 0.0040)
    # gold contour arcs on the back of the pod, either side of the spine
    for side in (-1, 1):
        for rad in (0.016, 0.026, 0.036):
            pts = []
            for i in range(15):
                a = math.radians(-80 + 160 * i / 14)
                z = 0.060 - rad * math.cos(a) * 0.9
                h = 0.022 + rad * math.sin(a) * 0.55
                pts.append(pod_pt(z, math.pi / 2 - side * h / pod_r(z), 0.0010))
            gold_line(body, pts)
    # low pearl ridge along the top of the nose with a crystal lying on it (reads as the spike in the rear view)
    ridge = [pod_pt(0.110 + 0.128 * i / 16, math.pi / 2, 0.0010) for i in range(17)]
    body.add(geo_tsweep(ridge, lambda t: 0.0016 + 0.0052 * math.sin(math.pi * (0.1 + 0.8 * t)) ** 0.7, n=8,
                        squash=0.6), None, "alien_perl")
    zc = 0.196
    n = Vector((0, 1.0, 0.55)).normalized()
    kern.add(geo_gem(0.030, 0.012, 0.0060, 0.002), frame_m(pod_pt(zc, math.pi / 2, 0.0060), (1, 0, 0),
                                                           n.cross(Vector((1, 0, 0))), n), "glow_alien")
    # rear emblem: pearl ring, dark disc, gold rings, crystal facing the player
    zr = -0.0050
    torus(body, Matrix.Translation((0, AY, zr)), 0.0300, 0.0072, "alien_perl", n=40, m=10)
    body.lathe(Matrix.Translation((0, AY, 0)), [(0, zr - 0.0030), (0.0270, zr - 0.0030), (0.0270, zr + 0.004),
                                                (0, zr + 0.004)], "alien_violett_dunkel", n=36)
    for rr in (0.0165, 0.0225):
        torus(body, Matrix.Translation((0, AY, zr - 0.0030)), rr, 0.0009, "alien_gold", n=36, m=4)
    back = frame_m((0, AY, zr - 0.0032), (1, 0, 0), (0, 1, 0), (0, 0, -1))
    kern.add(geo_gem(0.026, 0.021, 0.0075, 0.002), back, "glow_alien")


# ------------------------------------------------------------------ struts (ring -> pod), double beams with crystals
STRUT_ANGLES = (36.0, 144.0, 216.0, 324.0)
STRUT_SPLIT = -16.0        # the second, thinner beam leaves the ring this many degrees closer to the vertical


def strut_paths(theta):
    """Main beam and the thinner fork beam of one strut as S-curves (cubic Bezier): they leave the ring rear
    bowing slightly outwards, swing in and enter the pod nose horizontally."""
    radial = Vector((math.cos(theta), math.sin(theta), 0))
    sx = 1 if math.cos(theta) > 0 else -1
    up = 1 if math.sin(theta) > 0 else -1
    p0 = RC + radial * 0.150 + Vector((0, 0, -0.022))
    p3 = Vector((0.020 * sx, AY + up * 0.040, 0.172))
    p1 = p0 + Vector((0, 0, -0.068)) + radial * 0.006
    p2 = p3 + Vector((0, 0, 0.090)) + radial * 0.004
    main = bezier(p0, p1, p2, p3, 24)
    phi = theta - up * sx * math.radians(STRUT_SPLIT)
    r2 = Vector((math.cos(phi), math.sin(phi), 0))
    q0 = RC + r2 * 0.148 + Vector((0, 0, -0.022))
    q3 = main[13]
    q1 = q0 + Vector((0, 0, -0.050)) + r2 * 0.004
    q2 = q3 + (main[11] - main[15]) * 1.6
    second = bezier(q0, q1, q2, q3, 14)
    return main, second, radial, r2


def rear_rib(body, theta):
    """Pearl rib on the rear face of the ring from a strut root to the top / bottom crystal setting (the 'heart'
    outline of the rear view)."""
    deg = math.degrees(theta) % 360
    top = 90.0 if deg < 180 else 270.0
    end = math.radians(top - 9.0 if deg < top else top + 9.0)
    pts = []
    for i in range(17):
        t = i / 16
        a = theta + (end - theta) * t
        pts.append(ring_pt(0.1575 - 0.006 * math.sin(math.pi * t), a, RING_Z0 - 0.0010 - 0.0020 * math.sin(math.pi * t)))
    body.add(geo_tsweep(pts, lambda t: 0.0062 - 0.0030 * t, n=8, squash=0.8), None, "alien_perl")


def strut(body, crystals, theta):
    main, second, radial, r2 = strut_paths(theta)
    rear_rib(body, theta)

    def width(t):          # half width across the strut (along the ring tangent at the root)
        return 0.0084 + 0.0120 * max(0.0, 1 - t / 0.30) ** 2 + 0.0030 * max(0.0, (t - 0.85) / 0.15) ** 2

    def thick(t):          # half thickness (radial at the root)
        return 0.0078 + 0.0016 * max(0.0, 1 - t / 0.30) + 0.0030 * max(0.0, (t - 0.85) / 0.15) ** 2

    body.add(geo_tsweep(main, width, n=14, squash=lambda t: thick(t) / width(t), twist_ref=radial), None,
             "alien_perl")
    body.add(geo_tsweep(second, lambda t: 0.0052 + 0.0070 * max(0.0, 1 - t / 0.30) ** 2,
                        n=10, squash=lambda t: (0.0050 + 0.0006 * (1 - t)) / (0.0052 + 0.0070 * max(
                            0.0, 1 - t / 0.30) ** 2), twist_ref=r2), None, "alien_perl")
    # crystal slivers in the windows between the beams (1: near the ring, 2: middle), each on a pearl bridge,
    # and one on the outside of the main beam near the pod (3)
    for idx, (k_main, k_sec) in enumerate(((5, 5), (9, 10))):
        a, b = main[k_main], second[k_sec]
        tang = (main[k_main + 1] - main[k_main - 1]).normalized()
        across = (a - b)
        normal = tang.cross(across).normalized()
        if normal.dot(Vector((math.cos(theta), math.sin(theta), 0)).cross(Vector((0, 0, 1)))) < 0:
            normal = -normal
        c = (a + b) / 2
        m = frame_m(c, tang.cross(normal), tang, normal)
        crystals[idx].add(geo_gem(0.046 - 0.010 * idx, min(0.012, across.length * 0.45), 0.0045, 0.0045), m,
                          "glow_alien")
        body.add(geo_tsweep([a + (b - a) * 0.08, b + (a - b) * 0.08], 0.0026, n=6), None, "alien_perl")
    k = 20
    a = main[k]
    tang = (main[k + 1] - main[k - 1]).normalized()
    out = (a - Vector((0, AY, a.z)))
    out = (out - tang * out.dot(tang)).normalized()
    m = frame_m(a + out * (thick(k / 24) + 0.0004), tang.cross(out), tang, out)
    crystals[2].add(geo_gem(0.032, 0.0100, 0.0045, 0.002), m, "glow_alien")


# ------------------------------------------------------------------ grip (closed D-loop under the rear of the pod)
GRIP = ((0, 0.0555, 0.051), (0, 0.0275, -0.013), (0, -0.0285, -0.011), (0, -0.0525, 0.019))


def grip(body, kern):
    pts = bezier(*GRIP, 40)
    # wrapped dark grip: the tube swells slightly at every wrap
    body.add(geo_tsweep(pts, lambda t: 0.0192 + 0.0009 * abs(math.sin(math.pi * t * 9)) ** 0.5, n=16,
                        twist_ref=(1, 0, 0)), None, "alien_violett_dunkel")
    # wrap seams
    for i in range(2, 38, 4):
        c = pts[i]
        tang = (pts[i + 1] - pts[i - 1]).normalized()
        torus(body, frame_m(c, Vector((1, 0, 0)), tang.cross(Vector((1, 0, 0))), tang), 0.0196, 0.0011,
              "alien_violett", n=20, m=4)
    # collar where the grip leaves the pod
    c = pts[6]
    tang = (pts[7] - pts[5]).normalized()
    torus(body, frame_m(c, Vector((1, 0, 0)), tang.cross(Vector((1, 0, 0))), tang), 0.0205, 0.0045, "alien_perl",
          n=24, m=8)
    # pearl end cap at the bottom with the crystal facing back and down
    end = pts[-1]
    tang = (pts[-1] - pts[-3]).normalized()
    cap = frame_m(end, Vector((1, 0, 0)), tang.cross(Vector((1, 0, 0))), tang)
    body.lathe(cap, [(0.0170, -0.016), (0.0200, -0.010), (0.0215, 0.000), (0.0200, 0.010), (0.0150, 0.018),
                     (0.0, 0.022)], "alien_perl", n=24, bevel=0.0)
    loop = bezier((0, -0.062, 0.030), (0, -0.080, 0.080), (0, -0.050, 0.126), (0, 0.026, 0.128), 24)
    body.add(geo_tsweep(loop, lambda t: 0.0095 + 0.0055 * max(0.0, 1 - t / 0.2) ** 2 + 0.0040 * max(
        0.0, (t - 0.8) / 0.2) ** 2, n=12, squash=0.85), None, "alien_perl")
    # small fin where the loop meets the pod
    body.add(K.geo_prism([(0.104, 0.026), (0.150, 0.028), (0.136, 0.012), (0.120, -0.004)], -0.0035, 0.0035),
             Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1))), "alien_perl", 0.0018)
    n = Vector((0, -0.55, -0.83)).normalized()
    pos = end + n * 0.0185 + Vector((0, 0.0, 0.004))
    kern.add(geo_gem(0.020, 0.013, 0.0055, 0.002), frame_m(pos, (1, 0, 0), n.cross(Vector((1, 0, 0))), n),
             "glow_alien")
    for sx in (-1, 1):
        nn = Vector((sx, 0, 0))
        kern.add(geo_gem(0.026, 0.011, 0.0045, 0.0015), frame_m(end + Vector((sx * 0.0205, 0.002, 0.004)),
                                                                (0, 1, 0) if sx > 0 else (0, -1, 0),
                                                                (0, -0.35, 1), nn), "glow_alien")


# ------------------------------------------------------------------ build / animate
def build():
    t = K.Tool(NAME, CATEGORY, "Gravitationsgreifer (Alien) v3: Emitterring mit Feldtrichter, vier Doppelstreben, "
                               "Kapsel mit Kristallaugen, D-Griff. Pivot = Griffmitte, +Z = Feldachse. Feld dreht und "
                               "zieht sich zusammen, Welle laeuft zum Griff, Kristalle leuchten nach.")
    body = t.part("Gehaeuse")
    ring_gems = t.part("Ringkristalle", tuple(RC))
    feld = t.part("Feld", tuple(RC))
    welle = t.part("Welle", (0.0, AY, RING_Z1 - 0.012))
    crystals = [t.part("Strebenkristall_%d" % (i + 1), (0.0, AY, z)) for i, z in enumerate((0.37, 0.30, 0.20))]
    kern = t.part("Kern", (0.0, AY, 0.10))
    ring(body, ring_gems)
    field(feld, welle)
    for a in STRUT_ANGLES:
        strut(body, crystals, math.radians(a))
    pod(body, kern)
    grip(body, kern)
    t.build()
    animate(t)
    return t


def shot_weight(time):
    """Same envelope as Player/ToolRig.cs (smoothstep rise and fall)."""
    def ease(x):
        return x * x * (3 - 2 * x)
    if time < SHOT_RISE:
        return ease(time / SHOT_RISE)
    return ease(min(1.0, max(0.0, 1 - (time - SHOT_RISE) / SHOT_FALL)))


IDLE_FRAMES = 192          # 8 s: exactly one turn at 45 deg/s
USE_FRAMES = 36            # 1.5 s: rise 0.3 s, fall 1.1 s, rest


def animate(t):
    """Idle 0-192 (field turns once, loops), Einsatz 192-228 (field contracts and whirls, rim band runs back)."""
    fps = K.FPS
    for f in range(IDLE_FRAMES + 1):
        # the kit's B() is a mirror: key_angle(theta) becomes AngleAxis(-theta) in Unity, so the take keys the
        # negated RIG angle to turn the same way as the game
        t.key_angle("Feld", f, (0, 0, 1), -IDLE_SPIN * f / fps)
        if f in (0, IDLE_FRAMES):
            t.key_scale("Feld", f, 1.0)
    t.key_offset("Welle", 0, (0, 0, 0))
    t.key_scale("Welle", 0, 1.0)
    t.key_offset("Welle", IDLE_FRAMES, (0, 0, 0))
    t.key_scale("Welle", IDLE_FRAMES, 1.0)
    angle = IDLE_SPIN * IDLE_FRAMES / fps
    prev_w = 0.0
    for i in range(1, USE_FRAMES + 1):
        f = IDLE_FRAMES + i
        w = shot_weight(i / fps)
        # trapezoid integral of the spin speed, like the game's integration over the frame
        angle += (IDLE_SPIN + (WORK_SPIN - IDLE_SPIN) * (prev_w + w) / 2) / fps
        prev_w = w
        t.key_angle("Feld", f, (0, 0, 1), -angle)
        t.key_scale("Feld", f, 1 + (FIELD_SQUEEZE - 1) * w)
        t.key_offset("Welle", f, (0, 0, -WAVE_BACK * w))
        t.key_scale("Welle", f, 1 + (WAVE_SQUEEZE - 1) * w)
    t.section("Idle", 0, True)
    t.section("Einsatz", IDLE_FRAMES, False)
    t.end(IDLE_FRAMES + USE_FRAMES)
    t.name_actions("Gravitationsgreifer")
