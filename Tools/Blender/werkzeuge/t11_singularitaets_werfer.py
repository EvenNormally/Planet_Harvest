"""11 Singularitaets-Werfer (AlienTool_SingularityLauncher) after Werkzeuge/bilder_neu/11_Singularitaets-Werfer_*.png.

Alien pistol: fat violet hull with pearl trim (front collar that runs out into two forward horns, chevron wings and a
spine on top, swoosh bands on the flanks), teal crystal inlays, a domed rear cap with a diamond, an indigo wrapped
pistol grip with a flared pearl pommel and a trigger guard. In front of a stepped violet emitter floats an armillary
cage of three nested pearl rings around a black micro-singularity with a cyan rim.

Unity space, metres, +Z = throw direction, pivot = middle of the grip axis. Dimensions are read off the side view
(1 px = 0.001 m, grip middle at px (763, 490)) and the two oblique views.

Moving parts (all pivots on the cage centre unless noted):
  Ring_Aussen   horizontal ring, rolls about +Z (mounted on the emitter axle at its rear node)
  Ring_Mitte    front-facing band, child of Ring_Aussen, hinged about X (gem bearings at +-X)
  Ring_Innen    thin side ring, child of Ring_Mitte, hinged about Y (bearings at +-Y)
  Kugel         black singularity (scale: gone at the throw, grows back over the cooldown)
  Kugel_Halo    inverted glow shell behind the ball = cyan rim from every side (scale + glow)
  Ladering      pearl ring on the emitter (pivot on the emitter axis), spins while recharging
  Ladering_Licht  glow dashes on the Ladering (child), charge lights
  Ladeleuchten  static charge lights: rear cap ring and diamond arcs, flank slits
"""
import math

import bpy
from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "AlienTool_SingularityLauncher"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienSingularityLauncher"

# the reference sheet looks lower from the front and straight down the barrel from behind
VIEWS = (("1_vorne-schraeg", 130.0, 18.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 0.0, 20.0))

K.PALETTE.update({
    "pearl": ((0.91, 0.85, 0.81), K.GLASS),
    "pearl_dark": ((0.74, 0.66, 0.64), K.GLASS),
    "violet": ((0.42, 0.18, 0.55), K.PAINTED),
    "violet_dark": ((0.27, 0.10, 0.37), K.PAINTED),
    "violet_light": ((0.50, 0.27, 0.66), K.PAINTED),
    "indigo": ((0.21, 0.19, 0.44), K.JOINT),
    "indigo_dark": ((0.13, 0.11, 0.29), K.JOINT),
    "void": ((0.012, 0.012, 0.020), K.GLASS),
    "glow_teal": ((0.04, 0.70, 0.66), K.CRYSTAL),
    "glow_halo": ((0.02, 0.70, 0.95), K.CRYSTAL),
})

CAGE = Vector((0.0, 0.165, 0.520))     # centre of the armillary cage and the singularity
BALL_R = 0.040
HALO_R = 0.052
# nested rings: (inner radius, outer radius, axial width); each sweeps a sphere inside the next one
INNEN = (0.089, 0.097, 0.014)
MITTE = (0.101, 0.111, 0.030)
AUSSEN = (0.114, 0.127, 0.030)          # outer diameter ~ hull height behind the collar
EMIT_Y = CAGE.y                         # emitter / Ladering axis (0, EMIT_Y, z)
LADERING_Z = 0.347
CAP_Y = 0.183                           # rear cap axis height
CAP_S = 0.90                            # rear cap scale across (the hull bulges wider than the cap)

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
RECHARGE = 8.0                          # MiningTools: Singularitaets-Werfer cooldown (charge source runs over it)
# shot: the rings snap into one plane right at the throw (0.12 s) and fall back into their tumble over 0.8 s
PROFILE = {"spin_up": 0.4, "spin_down": 1.0, "hold": 0.3, "shot_rise": 0.12, "shot_fall": 0.8}
# longest dimension 0.775 m -> 0.44 m in the hand like the old model
HAND = {"scale": 0.567}
IDLE_SPIN = 30.0                        # deg/s roll of the outer ring while held (one turn per idle loop)
RIG = [
    # outer ring rolls slowly about the throw axis and stops while the shot envelope is up
    {"part": "Ring_Aussen", "kind": "spin", "by": "shot", "axis": [0, 0, 1], "idle": IDLE_SPIN, "work": 0.0},
    # middle and inner ring tumble about their hinges; at the throw they swing into the outer ring's plane
    {"part": "Ring_Mitte", "kind": "swing", "by": "shot", "axis": [1, 0, 0], "idle": 0.0, "work": 90.0,
     "pulse_idle": 55.0, "pulse_work": 0.0, "hz_idle": 1 / 6, "hz_work": 1 / 6},
    {"part": "Ring_Innen", "kind": "swing", "by": "shot", "axis": [0, 1, 0], "idle": 0.0, "work": 90.0,
     "pulse_idle": 70.0, "pulse_work": 0.0, "hz_idle": 0.25, "hz_work": 0.25},
    # the singularity is there when loaded, vanishes at the throw and grows back over the cooldown, breathing a little
    {"part": "Kugel", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": 0.0, "work": 1.0,
     "pulse_idle": 0.0, "pulse_work": 0.035, "hz_idle": 0.75, "hz_work": 0.75},
    {"part": "Kugel_Halo", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": 0.0, "work": 1.0,
     "pulse_idle": 0.0, "pulse_work": 0.06, "hz_idle": 0.75, "hz_work": 0.75},
    {"part": "Kugel_Halo", "kind": "glow", "by": "charge", "idle": 4.0, "work": 2.6, "pulse_idle": 0.0,
     "pulse_work": 0.5, "hz_idle": 0.75, "hz_work": 0.75},
    # holder in charge mode: the emitter ring whirls right after the throw and slows down as the charge fills,
    # the charge lights go dark at the throw and glow up (flickering) until the next singularity is ready
    {"part": "Ladering", "kind": "spin", "by": "charge", "axis": [0, 0, 1], "idle": 300.0, "work": 15.0},
    {"part": "Ladering_Licht", "kind": "glow", "by": "charge", "idle": 0.5, "work": 2.4, "pulse_idle": 0.4,
     "pulse_work": 0.25, "hz_idle": 1.6, "hz_work": 0.35},
    {"part": "Ladeleuchten", "kind": "glow", "by": "charge", "idle": 0.5, "work": 2.4, "pulse_idle": 0.4,
     "pulse_work": 0.25, "hz_idle": 1.6, "hz_work": 0.35},
]


# ------------------------------------------------------------------ local geometry helpers (Unity space)
def V(*a):
    return Vector(a)


def superellipse(hw, hh, n=16, e=2.0, start=0.0):
    pts = []
    for k in range(n):
        a = 2 * math.pi * (k + start) / n
        c, s = math.cos(a), math.sin(a)
        pts.append((hw * math.copysign(abs(c) ** (2 / e), c), hh * math.copysign(abs(s) ** (2 / e), s)))
    return pts


def geo_loft(rings, cap0=True, cap1=True):
    """Rings of equal length (closed polygons, 3D) joined into a tube; caps as n-gons."""
    n = len(rings[0])
    verts = [tuple(p) for r in rings for p in r]
    faces = []
    for i in range(len(rings) - 1):
        a, b = i * n, (i + 1) * n
        faces += [(a + k, a + (k + 1) % n, b + (k + 1) % n, b + k) for k in range(n)]
    if cap0:
        faces.append(tuple(range(n - 1, -1, -1)))
    if cap1:
        faces.append(tuple(range((len(rings) - 1) * n, len(rings) * n)))
    return verts, faces


def frames_along(points, sides, closed=False):
    """(point, tangent, side, binormal) per point; `side` is projected perpendicular to the tangent."""
    pts = [Vector(p) for p in points]
    n = len(pts)
    out = []
    for i, p in enumerate(pts):
        if closed:
            t = pts[(i + 1) % n] - pts[i - 1]
        elif i == 0:
            t = pts[1] - pts[0]
        elif i == n - 1:
            t = pts[-1] - pts[-2]
        else:
            t = pts[i + 1] - pts[i - 1]
        t.normalize()
        s = Vector(sides[i])
        s = (s - t * s.dot(t)).normalized()
        out.append((p, t, s, t.cross(s)))
    return out


def geo_sweep_frames(points, sections, sides, closed=False, caps=True):
    """Sweeps per-point sections (sx along `side`, sy along tangent x side) along a 3D polyline."""
    rings = []
    for (p, t, s, b), sec in zip(frames_along(points, sides, closed), sections):
        rings.append([p + s * sx + b * sy for sx, sy in sec])
    if closed:
        rings.append(rings[0])
        v, f = geo_loft(rings, False, False)
        return v, f
    return geo_loft(rings, caps, caps)


def catmull(points, steps=6):
    pts = [Vector(p) for p in points]
    out = []
    for i in range(len(pts) - 1):
        p0 = pts[i - 1] if i > 0 else pts[i] * 2 - pts[i + 1]
        p1, p2 = pts[i], pts[i + 1]
        p3 = pts[i + 2] if i + 2 < len(pts) else pts[i + 1] * 2 - pts[i]
        for k in range(steps):
            t = k / steps
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                              + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t))
    out.append(pts[-1])
    return out


def bolt(part, pos, axis, radius, height, color="pearl", n=8):
    m = K.axis_frame(pos, axis)
    part.lathe(m, [(0, -0.002), (radius, -0.002), (radius, height * 0.5), (radius * 0.7, height), (0, height)],
               color, n=n)


def gem(part, pos, axis, radius, height, color="glow_teal", n=6, base=0.0):
    """Faceted cut stone (table + crown) standing on `pos` along `axis`."""
    m = K.axis_frame(pos, axis)
    part.lathe(m, [(0, base - 0.002), (radius, base - 0.002), (radius, base + height * 0.35),
                   (radius * 0.55, base + height), (0, base + height)], color, n=n)


# ------------------------------------------------------------------ hull (violet body)
# (z, centre height, half width, half height) of the egg-shaped hull, from the side view and the rear view
HULL = [(0.352, 0.160, 0.086, 0.118), (0.336, 0.166, 0.092, 0.124), (0.300, 0.161, 0.090, 0.119),
        (0.240, 0.173, 0.097, 0.128), (0.160, 0.180, 0.106, 0.132), (0.085, 0.183, 0.112, 0.128),
        (0.020, 0.188, 0.110, 0.118), (-0.022, 0.189, 0.098, 0.102), (-0.048, 0.184, 0.079, 0.081)]
HULL_N = 2.35
_TABLE = [tuple(v) for v in catmull([V(*r) for r in HULL], 6)]


def hull_at(z):
    """(centre y, half width, half height) of the hull section at z (clamped to the hull)."""
    tab = _TABLE
    if z >= tab[0][0]:
        return tab[0][1:]
    if z <= tab[-1][0]:
        return tab[-1][1:]
    for (z0, *a), (z1, *b) in zip(tab, tab[1:]):
        if z1 <= z <= z0:
            t = (z0 - z) / (z0 - z1)
            return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))
    return tab[-1][1:]


def _hull_field(x, y, z):
    yc, a, b = hull_at(z)
    return abs(x / a) ** HULL_N + abs((y - yc) / b) ** HULL_N


def hull_normal(x, y, z, e=0.0015):
    """Outward normal of the hull (numerical gradient of its implicit superellipse field)."""
    g = Vector((_hull_field(x + e, y, z) - _hull_field(x - e, y, z),
                _hull_field(x, y + e, z) - _hull_field(x, y - e, z),
                _hull_field(x, y, z + e) - _hull_field(x, y, z - e)))
    return g.normalized() if g.length > 1e-9 else Vector((0, 1, 0))


def surf_side(z, y, side, off=0.0):
    """Point on the flank (side -1 / +1) at height y, pushed `off` along the normal; returns (point, normal)."""
    yc, a, b = hull_at(z)
    s = max(-0.985, min(0.985, (y - yc) / b))
    x = side * a * (1 - abs(s) ** HULL_N) ** (1 / HULL_N)
    n = hull_normal(x, y, z)
    return Vector((x, y, z)) + n * off, n


def surf_top(z, x, off=0.0, sign=1):
    """Point on the top (sign 1) or bottom (sign -1) at lateral x; returns (point, normal)."""
    yc, a, b = hull_at(z)
    s = max(-0.985, min(0.985, x / a))
    y = yc + sign * b * (1 - abs(s) ** HULL_N) ** (1 / HULL_N)
    n = hull_normal(x, y, z)
    return Vector((x, y, z)) + n * off, n


def hull(part):
    rings = []
    zs = [r[0] for r in _TABLE]
    for z in zs:
        yc, a, b = hull_at(z)
        rings.append([V(a * math.copysign(abs(c) ** (2 / HULL_N), c), yc + b * math.copysign(abs(s) ** (2 / HULL_N), s), z)
                      for c, s in ((math.cos(2 * math.pi * k / 56), math.sin(2 * math.pi * k / 56)) for k in range(56))])
    part.add(geo_loft(rings), None, "violet")


def band_section(w, h, n=8, sink=0.003):
    """Raised band on a surface: x = height above the surface (normal), y = across."""
    top = []
    for k in range(n + 1):
        a = math.pi * k / n
        top.append((h * (0.55 + 0.45 * math.sin(a)) if 0 < k < n else h * 0.35, -w * math.cos(a)))
    return [(-sink, w * 0.98)] + list(reversed(top)) + [(-sink, -w * 0.98)]


def surface_band(part, samples, width, height, color, taper=(0.15, 0.15), n=8):
    """samples = [(point, normal)], width/height may be callables of t in [0, 1]."""
    pts = [p for p, _ in samples]
    secs = []
    m = len(samples)
    for i in range(m):
        t = i / (m - 1)
        k = 1.0
        if t < taper[0]:
            k = 0.12 + 0.88 * math.sin(0.5 * math.pi * t / taper[0])
        elif t > 1 - taper[1]:
            k = 0.12 + 0.88 * math.sin(0.5 * math.pi * (1 - t) / taper[1])
        w = width(t) if callable(width) else width
        h = height(t) if callable(height) else height
        secs.append(band_section(w * k, h * (0.5 + 0.5 * k), n))
    part.add(geo_sweep_frames(pts, secs, [nn for _, nn in samples]), None, color)


def engraving(part, samples, radius=0.0019, color="pearl"):
    pts = [p for p, _ in samples]
    sec = K.circle(radius, 6)
    part.add(geo_sweep_frames(pts, [sec] * len(pts), [nn for _, nn in samples]), None, color)


def explode(geo):
    """Every face gets its own vertices, so the crystal shades flat per facet."""
    verts, faces = geo
    out_v, out_f = [], []
    for f in faces:
        idx = []
        for i in f:
            out_v.append(verts[i])
            idx.append(len(out_v) - 1)
        out_f.append(tuple(idx))
    return out_v, out_f


def lens_crystal(part, frame, color="glow_teal", rim_color="pearl", nu=7, nv=4, height=0.012, rim=True,
                 rim_w=0.0065, rim_h=0.0075):
    """Pointed-oval crystal plate, raised and cut into flat facets, in a pearl setting; frame(u, v) -> (point, normal)
    on the hull for u in [0, 1] along and v in [-1, 1] across."""
    rings = []
    for i in range(nu + 1):
        u = 0.02 + 0.96 * i / nu
        bulge = math.sin(math.pi * u) ** 0.5
        ring = []
        for j in range(nv + 1):
            v = -1 + 2 * j / nv
            p, n = frame(u, v)
            ridge = 1 - 0.85 * abs(v) ** 1.2
            # alternate the facet heights a little so neighbouring facets catch the light differently
            jitter = 1 + 0.30 * ((i + j) % 2)
            ring.append(p + n * (0.0012 + height * bulge * ridge * jitter))
        for j in range(nv, -1, -1):
            v = -1 + 2 * j / nv
            p, n = frame(u, v)
            ring.append(p - n * 0.004)
        rings.append(ring)
    part.add(explode(geo_loft(rings)), None, color)
    if rim:
        outline = [frame(u / 28, 1.0) for u in range(29)] + [frame(1 - u / 28, -1.0) for u in range(1, 28)]
        pts = [p for p, _ in outline]
        sec = band_section(rim_w, rim_h, 6)
        part.add(geo_sweep_frames(pts, [sec] * len(pts), [n for _, n in outline], closed=True), None, rim_color)


def blade_band(part, samples, width, height, color="pearl", spike=0.30, blunt=0.06):
    """Broad domed pearl band that starts blunt and runs out into a sharp spike (sickle / blade shape)."""
    def w(t):
        if t > 1 - spike:
            return 0.0012 + (width - 0.0012) * ((1 - t) / spike) ** 1.2
        if t < blunt:
            return width * (0.55 + 0.45 * t / blunt)
        return width
    surface_band(part, samples, w, lambda t: height * (0.55 + 0.45 * min(1.0, (1 - t) / spike)), color,
                 taper=(0.0, 0.0))


# ------------------------------------------------------------------ front: collar with horns, emitter
def collar(part):
    """Pearl collar around the hull front; a top and a bottom horn grow out of it and frame the cage (side view: C)."""
    yc = 0.164
    n = 56
    pts, secs, sides, inner = [], [], [], []
    for k in range(n):
        phi = 2 * math.pi * k / n
        c, sn = math.cos(phi), math.sin(phi)
        # follows the hull edge at the flanks and flares forward towards top and bottom where the horns start,
        # so the side view shows one C from horn tip to horn tip
        z = 0.338 + 0.050 * abs(sn) ** 3
        pts.append(V(0.116 * c, yc + 0.148 * sn, z))
        sides.append(V(c / 0.116, sn / 0.148, 0.0))
        w = 0.030 - 0.013 * abs(sn) ** 2
        secs.append(superellipse(0.0085, w, 14, 1.6))
        inner.append(V(0.107 * c, yc + 0.139 * sn, z - 0.004))
    part.add(geo_sweep_frames(pts, secs, sides, closed=True), None, "pearl")
    # violet bell lining between the hull edge and the flared collar
    yc0, a0, b0 = hull_at(0.334)
    edge = [V(a0 * 0.99 * math.copysign(abs(math.cos(2 * math.pi * k / n)) ** (2 / HULL_N), math.cos(2 * math.pi * k / n)),
              yc0 + b0 * 0.99 * math.copysign(abs(math.sin(2 * math.pi * k / n)) ** (2 / HULL_N),
                                              math.sin(2 * math.pi * k / n)), 0.334) for k in range(n)]
    part.add(geo_loft([edge, inner], False, False), None, "violet_dark")
    claws(part)
    # spine on top from the crystal forward into the collar, keel underneath
    for sign, zs in ((1, (0.270, 0.290, 0.310, 0.330)), (-1, (0.250, 0.280, 0.310, 0.335))):
        path = [surf_top(z, 0.0, 0.003, sign)[0] for z in zs]
        m = len(path)
        hsecs = []
        for i in range(m):
            k = 0.5 + 0.5 * i / (m - 1)
            hsecs.append([(-0.006, -0.010 * k), (0.004 + 0.008 * k, -0.004), (0.006 + 0.010 * k, 0.0),
                          (0.004 + 0.008 * k, 0.004), (-0.006, 0.010 * k)])
        part.add(geo_sweep_frames(path, hsecs, [V(0, sign, 0)] * m), None, "pearl")


def claws(part):
    """Two heavy sickle claws (top, bottom) in the side plane that grip around the cage: about a third of the hull
    height wide at the root, running out into sharp tips. Their inner edge stays outside the sphere and the gem ring
    the rolling outer ring sweeps."""
    for sign in (1, -1):
        n = 26
        pts, secs, sides = [], [], []
        for i in range(n + 1):
            u = i / n
            th = math.radians(154 + (80 - 154) * u)          # polar angle around the cage, 0 = forward
            r_in = 0.152 + 0.010 * (1 - u)
            width = 0.003 + 0.080 * (1 - u) ** 0.85
            radial = V(0.0, sign * math.sin(th), math.cos(th))
            pts.append(CAGE + radial * (r_in + width / 2))
            sides.append(radial)
            thick = 0.0025 + 0.019 * (1 - u) ** 0.6
            secs.append(superellipse(width / 2, thick, 18, 1.7))
        part.add(geo_sweep_frames(pts, secs, sides), None, "pearl")
        # raised ridge along the claw
        ridge = [CAGE + V(0.0, sign * math.sin(math.radians(150 + (86 - 150) * k / 16)),
                          math.cos(math.radians(150 + (86 - 150) * k / 16))) * (0.178 - 0.018 * k / 16)
                 for k in range(17)]
        rsecs = []
        for k in range(17):
            f = 1 - k / 16
            rsecs.append(superellipse(0.0045 * f + 0.001, 0.0040 * f + 0.0012, 8, 2.0))
        rpts = ridge
        for sx in (-1, 1):
            offs = []
            for k, p in enumerate(rpts):
                f = 1 - k / 16
                offs.append(p + V(sx * (0.0025 + 0.017 * f ** 0.6), 0, 0))
            part.add(geo_sweep_frames(offs, rsecs, [V(sx, 0, 0)] * len(offs)), None, "pearl_dark")


def emitter(part):
    """Stepped violet funnel in front of the hull with the pearl axle that carries the cage."""
    m = Matrix.Translation((0, EMIT_Y, 0))
    part.lathe(m, [(0, 0.318), (0.088, 0.318), (0.088, 0.334), (0.086, 0.340), (0.072, 0.341), (0.072, 0.0)],
               "violet_dark", n=48, bevel=0.0)
    part.lathe(m, [(0, 0.338), (0.070, 0.338), (0.068, 0.356), (0.064, 0.360), (0.054, 0.361), (0, 0.361)],
               "violet", n=48)
    part.lathe(m, [(0, 0.359), (0.052, 0.359), (0.050, 0.368), (0.045, 0.371), (0.034, 0.372), (0, 0.372)],
               "violet_dark", n=40)
    part.lathe(m, [(0, 0.370), (0.032, 0.370), (0.030, 0.376), (0.022, 0.380), (0, 0.380)], "pearl", n=32)
    part.ring(m, 0.042, 0.046, 0.3705, 0.3725, "pearl", n=40, bevel=0.0)
    part.cyl(m, 0.0075, 0.378, 0.394, "pearl_dark", n=16, bevel=0.0)


def ladering(ring, light):
    m = Matrix.Translation((0, EMIT_Y, 0))
    ring.lathe(m, [(0.071, 0.341), (0.083, 0.341), (0.086, 0.344), (0.086, 0.350), (0.083, 0.353), (0.071, 0.353)],
               "pearl", n=56, closed=True)
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        radial = V(math.cos(a), math.sin(a), 0)
        tang = V(-math.sin(a), math.cos(a), 0)
        mm = Matrix((tang, radial, V(0, 0, 1))).transposed().to_4x4()
        mm.translation = V(0, EMIT_Y, 0) + radial * 0.0865 + V(0, 0, 0.347)
        ring.box((0, 0, 0), (0.010, 0.006, 0.012), "pearl_dark", bevel=0.0015, matrix=mm)
        a2 = 2 * math.pi * k / 8
        radial = V(math.cos(a2), math.sin(a2), 0)
        tang = V(-math.sin(a2), math.cos(a2), 0)
        mm = Matrix((tang, radial, V(0, 0, 1))).transposed().to_4x4()
        mm.translation = V(0, EMIT_Y, 0) + radial * 0.0775 + V(0, 0, 0.3535)
        light.box((0, 0, 0), (0.018, 0.0040, 0.0030), "glow_teal", bevel=0.0010, matrix=mm)


# ------------------------------------------------------------------ top: spine plates, crystal, chevron wings
def top_details(body):
    # big pointed-oval crystal plate on the top, in a pearl setting
    def top_frame(u, v, z0=0.278, z1=0.092, w=0.040):
        z = z0 + (z1 - z0) * u
        x = v * w * math.sin(math.pi * u) ** 0.8
        return surf_top(z, x, 0.0)
    lens_crystal(body, top_frame, height=0.016, nu=7, nv=4)
    # two sickle blades along the top shoulders that run back into spikes over the rear rim
    for s in (-1, 1):
        ctrl = [V(s * x, 0, z) for z, x in ((0.300, 0.020), (0.250, 0.046), (0.185, 0.062), (0.120, 0.070),
                                            (0.055, 0.073), (0.000, 0.071), (-0.040, 0.064), (-0.062, 0.056))]
        blade_band(body, [surf_top(p.z, p.x, 0.001) for p in catmull(ctrl, 3)], 0.015, 0.013, spike=0.35)
    # small chevron in front of the crystal, crescent behind it
    for pts_xz, width, height, color in (
            (((-0.046, 0.226), (-0.034, 0.262), (-0.016, 0.290), (0.0, 0.302)), 0.012, 0.012, "pearl"),
            (((-0.052, -0.030), (-0.046, 0.010), (-0.032, 0.050), (0.0, 0.082)), 0.022, 0.016, "pearl")):
        ctrl = [V(x, 0, z) for x, z in pts_xz] + [V(-x, 0, z) for x, z in reversed(pts_xz[:-1])]
        path = catmull(ctrl, 3)
        samples = [surf_top(p.z, p.x, 0.001) for p in path]
        surface_band(body, samples, lambda t, w=width: 0.0015 + w * math.sin(math.pi * t) ** 1.3,
                     lambda t, h=height: h * (0.45 + 0.55 * math.sin(math.pi * t)), color, taper=(0.02, 0.02))
    # rear spine between the wings
    spine = [surf_top(z, 0.0, 0.002) for z in (0.074, 0.045, 0.015, -0.015)]
    surface_band(body, spine, 0.005, 0.012, "pearl", taper=(0.05, 0.5))


def flank_details(body, lights):
    for s in (-1, 1):
        # broad diagonal blade from the collar foot up to the rear rim, running out into a spike over the rim
        ctrl = [(0.336, 0.060), (0.290, 0.084), (0.220, 0.117), (0.150, 0.145), (0.080, 0.168),
                (0.020, 0.188), (-0.030, 0.200), (-0.066, 0.206)]
        pts = catmull([V(0, y, z) for z, y in ctrl], 3)
        blade_band(body, [surf_side(p.z, p.y, s, 0.001) for p in pts], 0.021, 0.013, spike=0.32)
        # lower chine blade back to the rim
        ctrl = [(0.334, 0.042), (0.260, 0.036), (0.190, 0.042), (0.120, 0.055), (0.060, 0.072),
                (0.010, 0.092), (-0.030, 0.110), (-0.062, 0.122)]
        pts = catmull([V(0, y, z) for z, y in ctrl], 3)
        blade_band(body, [surf_side(p.z, p.y, s, 0.001) for p in pts], 0.013, 0.011, spike=0.30)

        # big faceted crystal plate on the lower flank, between the two blades
        def side_frame(u, v, s=s):
            za, ya, zb, yb = 0.255, 0.074, 0.040, 0.128
            z = za + (zb - za) * u
            yy = ya + (yb - ya) * u
            w = 0.027 * math.sin(math.pi * u) ** 0.8
            return surf_side(z - v * w * 0.25, yy + v * w, s, 0.0)
        lens_crystal(body, side_frame, height=0.014, nu=7, nv=4)

        # rainbow engraving (three nested arcs) on the upper flank
        for r in (0.018, 0.032, 0.046):
            arc = [surf_side(0.115 + r * math.cos(a), 0.215 + r * math.sin(a), s, 0.0005)
                   for a in (math.pi * k / 14 for k in range(15))]
            engraving(body, arc, 0.0024)
        # darker layer lines in the violet shell
        for ctrl in (((0.330, 0.160), (0.280, 0.176), (0.220, 0.182), (0.170, 0.178), (0.130, 0.172)),
                     ((0.070, 0.150), (0.020, 0.160), (-0.030, 0.172)),
                     ((0.260, 0.014), (0.190, 0.020), (0.120, 0.034), (0.070, 0.050)),
                     ((0.230, 0.255), (0.170, 0.275), (0.100, 0.282), (0.040, 0.278))):
            pts = catmull([V(0, y, z) for z, y in ctrl], 4)
            surface_band(body, [surf_side(p.z, p.y, s, 0.0) for p in pts], 0.0045, 0.0022, "violet_dark",
                         taper=(0.3, 0.3), n=4)
        # small crescent scale behind the collar
        cres = []
        for k in range(9):
            t = k / 8
            cres.append(surf_side(0.298 - 0.018 * math.sin(math.pi * t), 0.225 - 0.090 * t, s, 0.001))
        surface_band(body, cres, 0.008, 0.011, "pearl", taper=(0.35, 0.35))
        # two glow slits low on the front flank (charge lights)
        for (za, ya), (zb, yb) in (((0.322, 0.100), (0.266, 0.110)), ((0.318, 0.062), (0.272, 0.064))):
            pts = [V(0, ya + (yb - ya) * t, za + (zb - za) * t) for t in (k / 6 for k in range(7))]
            samples = [surf_side(p.z, p.y, s, 0.0) for p in pts]
            surface_band(lights, samples, 0.0032, 0.0035, "glow_teal", taper=(0.4, 0.4), n=6)


# ------------------------------------------------------------------ rear cap
def rear_cap(body, lights):
    m = Matrix.Translation((0, CAP_Y, 0)) @ Matrix.Diagonal((CAP_S, CAP_S, 1.0, 1.0))
    body.lathe(m, [(0.074, -0.042), (0.088, -0.044), (0.092, -0.049), (0.092, -0.064), (0.088, -0.070),
                   (0.074, -0.070)], "pearl", n=56, closed=True)
    lights.lathe(m, [(0.078, -0.069), (0.087, -0.069), (0.087, -0.075), (0.078, -0.076)], "glow_teal", n=56,
                 closed=True)
    body.lathe(m, [(0.0, -0.068), (0.081, -0.068), (0.080, -0.078), (0.074, -0.088), (0.060, -0.097),
                   (0.040, -0.103), (0.0, -0.106)], "violet", n=56)
    # pearl ring on the dome, inner glow arcs, pearl arcs and the diamond
    body.lathe(m, [(0.058, -0.0955), (0.066, -0.0925), (0.068, -0.0945), (0.060, -0.0995)], "pearl", n=48,
               closed=True)

    def arc_band(part, r, z, w, h, color, a0, a1, n=12):
        pts = [V(CAP_S * r * math.cos(a), CAP_Y + CAP_S * r * math.sin(a), z) for a in
               (math.radians(a0 + (a1 - a0) * k / n) for k in range(n + 1))]
        secs = [band_section(w, h, 4, 0.002)] * len(pts)
        part.add(geo_sweep_frames(pts, secs, [V(0, 0, -1)] * len(pts)), None, color)
    for a0, a1 in ((28, 152), (208, 332)):
        arc_band(lights, 0.048, -0.1010, 0.0030, 0.0030, "glow_teal", a0, a1)
        arc_band(body, 0.036, -0.1040, 0.0030, 0.0035, "pearl", a0 + 8, a1 - 8)
    # diamond (vertical, faceted) in the centre
    dm = K.trs((0, CAP_Y, -0.1035), (0, 0, 0), (0.024, 0.052, 0.020))
    verts = [(0, 0.5, 0), (0.5, 0, 0), (0, -0.5, 0), (-0.5, 0, 0), (0.22, 0.20, -0.5), (0.22, -0.20, -0.5),
             (-0.22, -0.20, -0.5), (-0.22, 0.20, -0.5), (0, 0, 0.3)]
    faces = [(0, 1, 4), (1, 5, 4), (1, 2, 5), (2, 6, 5), (2, 3, 6), (3, 7, 6), (3, 0, 7), (0, 4, 7), (4, 5, 6, 7),
             (0, 8, 1), (1, 8, 2), (2, 8, 3), (3, 8, 0)]
    lights.add((verts, faces), dm, "glow_teal")
    body.lathe(K.trs((0, CAP_Y, -0.1035), (0, 0, 0), (0.6, 1.25, 1)),
               [(0.016, -0.001), (0.021, -0.001), (0.021, 0.002), (0.016, 0.003)], "pearl", n=4, closed=True)


# ------------------------------------------------------------------ grip, pommel, trigger
GRIP_U = Vector((0.0, 0.956, 0.294))     # up along the grip axis (top leans forward)
GRIP_F = Vector((0.0, -0.294, 0.956))    # forward, perpendicular to the axis


def grip_ring(t, hw, hd, shift=0.0, n=20):
    c = GRIP_U * t + GRIP_F * shift
    return [c + V(1, 0, 0) * x + GRIP_F * y for x, y in superellipse(hw, hd, n, 2.4)]


def grip(body):
    # wrapped indigo grip: six pillowed bands
    bands = [(0.082, 0.058), (0.058, 0.034), (0.034, 0.010), (0.010, -0.014), (-0.014, -0.040), (-0.040, -0.068)]
    for i, (t0, t1) in enumerate(bands):
        rings = []
        for k, f in enumerate((0.0, 0.12, 0.5, 0.88, 1.0)):
            t = t0 + (t1 - t0) * f
            pinch = (0.90, 0.985, 1.0, 0.985, 0.90)[k]
            belly = 1.0 + 0.05 * math.sin(math.pi * (0.5 - t / 0.16))
            rings.append(grip_ring(t, 0.032 * pinch * belly, 0.041 * pinch * belly, 0.002 * math.sin(t * 30)))
        body.add(geo_loft(rings, i == 0, i == len(bands) - 1), None, "indigo" if i % 2 == 0 else "indigo")
    # inner core so the grooves read dark
    body.add(geo_loft([grip_ring(0.084, 0.028, 0.036), grip_ring(-0.070, 0.028, 0.036)]), None, "indigo_dark")
    # flared pearl pommel that kicks back, with a crystal underneath
    rings = [grip_ring(-0.058, 0.0335, 0.0425), grip_ring(-0.062, 0.0355, 0.0450, -0.001),
             grip_ring(-0.078, 0.0370, 0.0490, -0.008), grip_ring(-0.094, 0.0375, 0.0545, -0.016),
             grip_ring(-0.104, 0.0355, 0.0530, -0.018), grip_ring(-0.107, 0.0320, 0.0490, -0.018)]
    body.add(geo_loft(rings), None, "pearl")
    # violet groove ring around the cuff
    body.add(geo_loft([grip_ring(-0.085, 0.0378, 0.0515, -0.011), grip_ring(-0.088, 0.0381, 0.0525, -0.012)],
                      False, False), None, "violet_dark")
    m = Matrix((V(1, 0, 0), GRIP_F, GRIP_U)).transposed().to_4x4()
    m.translation = GRIP_U * -0.1075 + GRIP_F * -0.018
    body.lathe(m @ K.trs((0, 0, 0), (0, 0, 0), (0.75, 1.0, 1.0)),
               [(0, 0.001), (0.042, 0.001), (0.040, -0.004), (0, -0.006)], "violet_dark", n=24)
    lightm = m @ K.trs((0, 0, -0.004), (180, 0, 0), (0.62, 0.92, 1.0))
    body.lathe(lightm, [(0, -0.001), (0.036, -0.001), (0.028, 0.005), (0, 0.007)], "glow_teal", n=8)
    # pearl collar where the grip enters the hull
    body.add(geo_loft([grip_ring(0.092, 0.038, 0.047), grip_ring(0.080, 0.037, 0.046),
                       grip_ring(0.071, 0.034, 0.043)]), None, "pearl")


def trigger(body):
    # round pearl guard ring from the hull underside around the trigger into the grip front
    zc, yc, r = 0.104, 0.024, 0.044
    path = [V(0, yc + r * math.sin(a), zc + r * math.cos(a))
            for a in (math.radians(84 - 262 * k / 30) for k in range(31))]
    sec = superellipse(0.0080, 0.0072, 12, 2.2)
    body.add(geo_sweep_frames(path, [sec] * len(path), [V(1, 0, 0)] * len(path)), None, "pearl")
    pts = catmull([V(0, 0.068, 0.092), V(0, 0.046, 0.084), V(0, 0.028, 0.086), V(0, 0.018, 0.098)], 4)
    secs = [superellipse(0.0055, 0.0042 * (1 - 0.5 * i / (len(pts) - 1)), 10, 2.5) for i in range(len(pts))]
    body.add(geo_sweep_frames(pts, secs, [V(1, 0, 0)] * len(pts)), None, "pearl")


# ------------------------------------------------------------------ armillary cage
def ring_band(part, axis, r_in, r_out, width, color="pearl", n=72, rib=None):
    m = K.axis_frame(CAGE, axis)
    t = r_out - r_in
    prof = [(r_in + t / 2 + u, v) for u, v in K.rounded_rect(t, width, min(t, width) * 0.38, 3)]
    part.lathe(m, prof, color, n=n, closed=True)
    if rib:
        for off in rib:
            part.lathe(m, [(r_out - 0.0005, off - 0.0016), (r_out + 0.0012, off - 0.0010),
                           (r_out + 0.0012, off + 0.0010), (r_out - 0.0005, off + 0.0016)], "pearl_dark", n=n,
                       closed=True)


def housing(part, axis, r0, r1, radius, color="pearl", n=8):
    m = K.axis_frame(CAGE, axis)
    part.lathe(m, [(0, r0), (radius * 0.9, r0), (radius, r0 + 0.002), (radius, r1 - 0.003),
                   (radius * 0.8, r1), (0, r1)], color, n=n, bevel=0.0)


def gem_set(part, pos, axis, radius, height):
    """Cut stone in a pearl bezel with four prongs."""
    m = K.axis_frame(pos, axis)
    part.lathe(m, [(radius * 0.80, -0.001), (radius * 1.32, -0.001), (radius * 1.32, 0.0025), (radius * 1.15, 0.0042),
                   (radius * 0.95, 0.0042), (radius * 0.80, 0.002)], "pearl_dark", n=16, closed=True)
    gem(part, pos, axis, radius, height, base=0.001)
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        part.box((radius * 1.02 * math.cos(a), radius * 1.02 * math.sin(a), 0.0045),
                 (radius * 0.28, radius * 0.28, 0.006), "pearl", bevel=radius * 0.08, matrix=m)


def cage(aussen, mitte, innen):
    ai, ao, aw = AUSSEN
    mi, mo, mw = MITTE
    ii, io, iw = INNEN
    # outer ring: horizontal (normal Y), gem bearings at +-X for the middle ring, gem node in front, mount at the back
    ring_band(aussen, (0, 1, 0), *AUSSEN, rib=(-0.0075, 0.0075))
    for sx in (-1, 1):
        housing(aussen, (sx, 0, 0), ai + 0.0005, ao + 0.012, 0.021)
        gem_set(aussen, CAGE + V(sx * (ao + 0.011), 0, 0), (sx, 0, 0), 0.0130, 0.0085)
    housing(aussen, (0, 0, 1), ai + 0.0005, ao + 0.009, 0.017)
    gem_set(aussen, CAGE + V(0, 0, ao + 0.008), (0, 0, 1), 0.0100, 0.0070)
    housing(aussen, (0, 0, -1), ai + 0.0005, ao + 0.010, 0.018)
    aussen.ring(K.axis_frame(CAGE, (0, 0, -1)), 0.0080, 0.0190, ao + 0.001, ao + 0.005, "pearl_dark", n=8, bevel=0.0)

    # middle ring: front-facing band (normal Z), axle stubs at +-X into the outer bearings, bearings at +-Y
    ring_band(mitte, (0, 0, 1), *MITTE, rib=(-0.0095, 0.0095))
    for sx in (-1, 1):
        mitte.cyl(K.axis_frame(CAGE, (sx, 0, 0)), 0.0060, mo - 0.004, ai + 0.010, "pearl_dark", n=12, bevel=0.0)
    for sy in (-1, 1):
        housing(mitte, (0, sy, 0), io + 0.0012, ai - 0.0015, 0.0115)
        gem(mitte, CAGE + V(0, sy * (ai - 0.0025), 0), (0, sy, 0), 0.0060, 0.0016)

    # inner ring: thin side ring (normal X), axle stubs at +-Y into the middle bearings, studs front and back
    ring_band(innen, (1, 0, 0), *INNEN)
    for sy in (-1, 1):
        innen.cyl(K.axis_frame(CAGE, (0, sy, 0)), 0.0045, io - 0.004, mo - 0.004, "pearl_dark", n=10, bevel=0.0)
    for sz in (-1, 1):
        gem(innen, CAGE + V(0, 0, sz * (io - 0.0005)), (0, 0, sz), 0.0050, 0.0030, n=6)


def sphere(part, radius, color, n=40, rings=20):
    prof = [(radius * math.sin(math.pi * k / rings), -radius * math.cos(math.pi * k / rings)) for k in range(rings + 1)]
    prof[0] = (0.0, prof[0][1])
    prof[-1] = (0.0, prof[-1][1])
    part.lathe(Matrix.Translation(CAGE), prof, color, n=n)


# ------------------------------------------------------------------ build
def build():
    t = K.Tool(NAME, CATEGORY, "Singularitaets-Werfer (T11) v3: Pistole mit Armillar-Kaefig aus drei Ringen um eine "
                               "schwarze Singularitaet, Pivot = Griffmitte, +Z. Ring_Aussen rollt um Z, Ring_Mitte "
                               "(X) und Ring_Innen (Y) taumeln und richten sich beim Wurf in eine Ebene aus, Kugel "
                               "verschwindet beim Wurf und waechst ueber die Abklingzeit nach.")
    body = t.part("Gehaeuse")
    hull(body)
    collar(body)
    emitter(body)
    top_details(body)
    grip(body)
    trigger(body)
    lights = t.part("Ladeleuchten", (0.0, CAP_Y, -0.08))
    flank_details(body, lights)
    rear_cap(body, lights)
    ring = t.part("Ladering", (0.0, EMIT_Y, LADERING_Z))
    ring_light = t.part("Ladering_Licht", (0.0, EMIT_Y, LADERING_Z), parent=ring)
    ladering(ring, ring_light)
    aussen = t.part("Ring_Aussen", tuple(CAGE))
    mitte = t.part("Ring_Mitte", tuple(CAGE), parent=aussen)
    innen = t.part("Ring_Innen", tuple(CAGE), parent=mitte)
    cage(aussen, mitte, innen)
    ball = t.part("Kugel", tuple(CAGE))
    sphere(ball, BALL_R, "void")
    halo = t.part("Kugel_Halo", tuple(CAGE))
    sphere(halo, HALO_R, "glow_halo", n=36, rings=18)
    t.build()
    # the halo is an inside-out shell: only its far half renders (Unity culls back faces), so it shows as a glowing
    # rim around the black ball from every side
    t.obj("Kugel_Halo").data.flip_normals()
    mat = t.material("glow_halo")
    mat.use_backface_culling = True
    preview_materials(t)
    animate(t)
    return t


def preview_materials(t):
    """Blender preview only (Unity renders every slot with Field Finish): glossy pearl like the GLASS class in game,
    glow at a strength that keeps its colour instead of burning out to white."""
    for name, rough in (("pearl", 0.24), ("pearl_dark", 0.30), ("void", 0.12)):
        bsdf = t.material(name).node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Roughness"].default_value = rough
    for name, strength in (("glow_teal", 0.8), ("glow_halo", 1.2)):
        bsdf = t.material(name).node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (0.0, 0.0, 0.0, 1.0)
            bsdf.inputs["Emission Strength"].default_value = strength


# ------------------------------------------------------------------ animation: the game's rig, sampled per frame
def _ease(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def _weight(by, t, strike):
    since = t - strike if strike is not None and t >= strike else None
    if by == "charge":
        return 1.0 if since is None else _ease(since / RECHARGE)
    if by == "shot":
        if since is None:
            return 0.0
        rise, fall = PROFILE["shot_rise"], PROFILE["shot_fall"]
        return _ease(since / rise) if since < rise else _ease(1 - (since - rise) / fall)
    return 0.0


def simulate(frames, strike_frame):
    """Values of every RIG channel per frame, exactly like Player/ToolRig.cs (one throw at strike_frame)."""
    fps = K.FPS
    strike = strike_frame / fps
    acc = [0.0] * len(RIG)
    sub = 12
    h = 1.0 / (fps * sub)
    out = []
    for f in range(frames + 1):
        t = f / fps
        vals = []
        for c, ch in enumerate(RIG):
            if ch["kind"] == "spin":
                vals.append(acc[c])
                continue
            w = _weight(ch["by"], t, strike)
            base = ch.get("idle", 0) + (ch.get("work", 0) - ch.get("idle", 0)) * w
            pulse = ch.get("pulse_idle", 0) + (ch.get("pulse_work", 0) - ch.get("pulse_idle", 0)) * w
            vals.append(base + pulse * math.sin(2 * math.pi * (acc[c] + ch.get("phase", 0))))
        out.append(vals)
        for k in range(sub):
            tt = t + (k + 0.5) * h
            for c, ch in enumerate(RIG):
                w = _weight(ch["by"], tt, strike)
                if ch["kind"] == "spin":
                    acc[c] += (ch["idle"] + (ch["work"] - ch["idle"]) * w) * h
                else:
                    acc[c] += (ch.get("hz_idle", 0) + (ch.get("hz_work", 0) - ch.get("hz_idle", 0)) * w) * h
    return out


IDLE_END = 288          # 12 s: one roll of the outer ring, 2 / 3 tumbles of middle / inner ring, 9 breaths
THROW = IDLE_END        # Einsatz starts exactly with the throw event (simulation time)
LADEN = THROW + 24      # the shot envelope is over after 0.92 s
END = THROW + int(RECHARGE * K.FPS)
CLIP0 = 1               # frame 0 = modelled rest pose (ball at scale 1), the clips start at frame 1


def animate(t):
    """Frame 0 rest pose; Idle 1-289 (loop), Einsatz 289-313 (throw at 289: rings align, ball gone),
    Laden 313-481 (ball grows back). The kit mirrors Unity into Blender, so key_angle(theta) shows up in Unity as
    AngleAxis(-theta): the take keys the negated rig angle, so clip and game turn the same way."""
    vals = simulate(END, THROW)
    index = {}
    for c, ch in enumerate(RIG):
        index.setdefault((ch["part"], ch["kind"]), c)
    for f in range(-1, END + 1):
        v = vals[max(0, f)]          # frame 0 (f = -1) is the rest pose = the state at the start of Idle
        k = f + CLIP0
        t.key_angle("Ring_Aussen", k, (0, 0, 1), -v[index[("Ring_Aussen", "spin")]])
        t.key_angle("Ring_Mitte", k, (1, 0, 0), -v[index[("Ring_Mitte", "swing")]])
        t.key_angle("Ring_Innen", k, (0, 1, 0), -v[index[("Ring_Innen", "swing")]])
        t.key_angle("Ladering", k, (0, 0, 1), -v[index[("Ladering", "spin")]])
        # never exactly 0: a zero scale breaks the FBX matrix bake (Unity's rig clamps to 1e-4 as well)
        t.key_scale("Kugel", k, max(0.002, v[index[("Kugel", "scale")]]))
        t.key_scale("Kugel_Halo", k, max(0.002, v[index[("Kugel_Halo", "scale")]]))
    t.section("Idle", CLIP0, True)
    t.section("Einsatz", THROW + CLIP0, False)
    t.section("Laden", LADEN + CLIP0, False)
    t.end(END + CLIP0)
    t.name_actions("SingularitaetsWerfer")
