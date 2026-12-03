"""09 Phasen-Zerleger (AlienTool_PhaseSplitter) after Werkzeuge/bilder_neu/09_Phasen-Zerleger_*.png.

Alien pistol: a cylindrical, engraved purple drum ring at the front with a glowing bore (the free centre axis), three
sickle-shaped hooked claws held by bone mounts (arched bone back, domed faceted teal crystal blade with veins, hooked
bone tip; top, lower left, lower right), a bellied purple pod behind the ring with an indigo belly and flowing bone
ribs, glowing side windows and slits, brilliant-cut gems in bone settings (big marquise on the back, round one in the
rear cap, crystal knob in the butt) and a swept-back, bellied indigo grip with a bone backstrap and trigger spur.

Unity space, metres, +Z = working direction, origin = centre of the grip. Dimensions are read off the side view
(1 px = 0.000725 m, overall length 0.52 m incl. the rear gem) and the two oblique views.

Moving parts:
  Lamelle_1..3   claw frames, swing about their tangential root axis (pivot on the ring front face)
  Kristall_1..3  crystal lamellae (glow only), children of their Lamelle; glow pulses out of phase while held
  Kern           bore tunnel, glow rings, windows, slits and gems (glow only); flashes with every use
  Schnittfeld    tube-shaped cut field (glow only) between the lamellae around the free axis; scale 0 -> 1 per use
Everything else is the static Gehaeuse.

Rest pose (frame 0) is the modelled pose with the Schnittfeld at scale 1, because the game reads its rest scale from
the imported transform and multiplies the rig value onto it (FieldEquipment.Bind). Frame 0 hides the field for the
review renders (hide_render) and lies outside the clips; the preview clips start at frame 1 with the field at ~0.
"""
import math

import bmesh  # noqa: F401  (kept for local geometry work)
from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "AlienTool_PhaseSplitter"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienPhaseSplitter"

K.PALETTE.update({
    "ps_purple": ((0.45, 0.25, 0.59), K.PAINTED),
    "ps_purple_dark": ((0.27, 0.14, 0.38), K.PAINTED),
    "ps_indigo": ((0.17, 0.16, 0.31), K.PAINTED),
    "ps_indigo_dark": ((0.08, 0.08, 0.15), K.JOINT),
    "ps_bone": ((0.89, 0.80, 0.67), K.PAINTED),
    "ps_vein": ((0.04, 0.30, 0.30), K.CRYSTAL),
    "glow_ps_teal": ((0.03, 0.56, 0.50), K.CRYSTAL),
    "glow_ps_teal_lt": ((0.18, 0.76, 0.68), K.CRYSTAL),      # second facet tone: cut facets read even while glowing
    "glow_ps_field": ((0.35, 1.00, 0.80), K.CRYSTAL),
})

AY = 0.076           # height of the bore axis (free centre axis) above the grip centre
Z_ROOT = 0.262       # claw roots on the ring front face
CLAW_LEN = 0.190     # claw length along +Z
ANGLES = (90.0, 225.0, 315.0)   # claw positions around the bore axis (deg from +X towards +Y)

# ---- motion (the game uses the same numbers through RIG below)
HZ = 0.5             # out-of-phase breathing of the lamellae while held (one period = the 48-frame Idle loop)
SWING_PULSE = 1.4    # deg, idle breathing of each claw
SWING_WORK = 3.0     # deg, claws open slightly and hold still (synchronised) while working

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
# drive: synchronises the lamellae after a successful cut and holds while the held button keeps cutting (cooldown
# 1.6 s < hold 1.9 s); shot: one cut field per use (rise 0.2 s, fall 1.0 s).
PROFILE = {"spin_up": 0.25, "spin_down": 0.6, "hold": 1.9, "shot_rise": 0.2, "shot_fall": 1.0}
# The old model was ~0.50 m long in the hand; this one is modelled life-size at that length.
HAND = {"scale": 0.96}
# review cameras matching the three reference images (tag, yaw, pitch; Unity Euler(pitch, yaw, 0))
VIEWS = (("1_vorne-schraeg", 136.0, 14.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 22.0, 30.0))


def swing_axis(theta):
    """Tangential axis of a claw root: a positive angle (Unity AngleAxis) moves the claw tip away from the axis."""
    a = math.radians(theta)
    return [round(-math.sin(a), 5), round(math.cos(a), 5), 0.0]


RIG = []
for _k, _theta in enumerate(ANGLES):
    RIG.append({"part": f"Lamelle_{_k + 1}", "kind": "swing", "by": "drive", "axis": swing_axis(_theta),
                "idle": 0.0, "work": SWING_WORK, "pulse_idle": SWING_PULSE, "pulse_work": 0.0,
                "hz_idle": HZ, "hz_work": HZ, "phase": round(_k / 3, 5)})
for _k in range(3):
    RIG.append({"part": f"Kristall_{_k + 1}", "kind": "glow", "by": "drive", "idle": 1.7, "work": 3.6,
                "pulse_idle": 0.7, "pulse_work": 0.0, "hz_idle": HZ, "hz_work": HZ, "phase": round(_k / 3, 5)})
RIG += [
    {"part": "Kern", "kind": "glow", "by": "shot", "idle": 1.9, "work": 3.8, "pulse_idle": 0.25, "pulse_work": 0.0,
     "hz_idle": HZ, "hz_work": HZ},
    {"part": "Schnittfeld", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 0.0, "work": 1.0},
    {"part": "Schnittfeld", "kind": "glow", "by": "shot", "idle": 3.2, "work": 3.2, "pulse_idle": 0.0,
     "pulse_work": 0.5, "hz_idle": 4.0, "hz_work": 4.0},
]


# ------------------------------------------------------------------ small math helpers
def smooth(table, x):
    """Cubic Hermite interpolation through (x, value) or (x, (values...)) points, x ascending; clamped ends."""
    xs = [p[0] for p in table]
    scalar = not isinstance(table[0][1], (tuple, list))
    ys = [(p[1],) if scalar else tuple(p[1]) for p in table]
    n = len(xs)
    if x <= xs[0]:
        out = ys[0]
    elif x >= xs[-1]:
        out = ys[-1]
    else:
        i = max(k for k in range(n - 1) if xs[k] <= x)
        h = xs[i + 1] - xs[i]
        s = (x - xs[i]) / h

        def tangent(k):
            a, b = max(0, k - 1), min(n - 1, k + 1)
            return [(ys[b][c] - ys[a][c]) / (xs[b] - xs[a]) for c in range(len(ys[0]))]

        m0, m1 = tangent(i), tangent(i + 1)
        h00, h10, h01, h11 = 2 * s ** 3 - 3 * s ** 2 + 1, s ** 3 - 2 * s ** 2 + s, -2 * s ** 3 + 3 * s ** 2, s ** 3 - s ** 2
        out = tuple(h00 * ys[i][c] + h10 * h * m0[c] + h01 * ys[i + 1][c] + h11 * h * m1[c] for c in range(len(ys[0])))
    return out[0] if scalar else out


def se(c, n=2.3):
    """Superellipse component: slightly boxy, organic sections."""
    return math.copysign(abs(c) ** (2.0 / n), c)


def ellipse(a, b, n=10, lift=0.0):
    return [(a * math.cos(2 * math.pi * k / n), lift + b * math.sin(2 * math.pi * k / n)) for k in range(n)]


def geo_loft(rings, cap0=True, cap1=True):
    """Quads between closed rings of equal size; optional end caps."""
    verts, faces = [], []
    n = len(rings[0])
    for r in rings:
        verts.extend(tuple(v) for v in r)
    for i in range(len(rings) - 1):
        a, b = i * n, (i + 1) * n
        faces += [(a + k, a + (k + 1) % n, b + (k + 1) % n, b + k) for k in range(n)]
    if cap0:
        faces.append(tuple(reversed(range(n))))
    if cap1:
        last = (len(rings) - 1) * n
        faces.append(tuple(range(last, last + n)))
    return verts, faces


def geo_sweep_up(points, ups, sections, caps=True):
    """Sweeps per-point sections along a path; the section's y axis follows `ups` (e.g. the surface normal), so flat
    ribs lie on the surface. sections: one 2D polygon per point (same vertex count) or a single polygon."""
    pts = [Vector(p) for p in points]
    rings = []
    for i, p in enumerate(pts):
        if i == 0:
            t = pts[1] - pts[0]
        elif i == len(pts) - 1:
            t = pts[i] - pts[i - 1]
        else:
            t = (pts[i] - pts[i - 1]).normalized() + (pts[i + 1] - pts[i]).normalized()
        t.normalize()
        up = Vector(ups[i] if isinstance(ups, list) else ups)
        x = up.cross(t)
        if x.length < 1e-6:
            x = t.orthogonal()
        x.normalize()
        y = t.cross(x).normalized()
        sec = sections[i] if isinstance(sections[0][0], (tuple, list)) else sections
        rings.append([p + x * sx + y * sy for sx, sy in sec])
    return geo_loft(rings, caps, caps)


def add_multi(part, verts, faces, colors, matrix=None):
    """Like Part.add, but one colour per face, so a closed shell can carry two paints with shared vertices."""
    m = matrix if matrix is not None else Matrix.Identity(4)
    bm = part.bm
    new = [bm.verts.new(K.B(m @ Vector(v))) for v in verts]
    made = []
    for f, c in zip(faces, colors):
        try:
            face = bm.faces.new([new[i] for i in f])
        except ValueError:
            continue
        face.material_index = part._slot(c)
        face.smooth = True
        made.append(face)
    import bmesh as _bm
    _bm.ops.recalc_face_normals(bm, faces=made)


# ------------------------------------------------------------------ body surface
# (z, (centre height, half height, half width)) of the bellied pod: a short neck behind the ring, the belly swelling
# almost to the ring height, then tapering to the rear cap (side view for heights, oblique views for the width)
BODY = [(-0.044, (0.106, 0.034, 0.037)), (-0.015, (0.108, 0.040, 0.044)), (0.020, (0.109, 0.046, 0.052)),
        (0.060, (0.106, 0.055, 0.063)), (0.100, (0.100, 0.066, 0.074)), (0.140, (0.093, 0.076, 0.083)),
        (0.168, (0.087, 0.081, 0.086)), (0.190, (0.082, 0.079, 0.081)), (0.205, (0.078, 0.075, 0.076)),
        (0.218, (0.076, 0.080, 0.080))]
BODY_Z = (-0.044, 0.218)


def body_sec(z):
    return smooth(BODY, z)


def body_point(z, phi, off=0.0, side=1):
    """Point on the pod at height angle phi (deg, 0 = flank, 90 = top, -90 = belly) on side +1 (+X) / -1 (-X),
    pushed `off` outwards. Returns (point, outward normal)."""
    yc, hh, hw = body_sec(z)
    a = math.radians(phi)
    x, y = side * hw * se(math.cos(a)), yc + hh * se(math.sin(a))
    n = Vector((x / hw ** 2, (y - yc) / hh ** 2, 0.0))
    n = n.normalized() if n.length > 1e-9 else Vector((0, 1, 0))
    return Vector((x, y, z)) + n * off, n


def surf_curve(ctrl, side, n=20, off=0.0):
    """Densifies control points (z, phi) into a smooth path on the pod surface; returns (points, normals)."""
    table = [(i, c) for i, c in enumerate(ctrl)]
    pts, ups = [], []
    for k in range(n + 1):
        z, phi = smooth(table, (len(ctrl) - 1) * k / n)
        p, nrm = body_point(z, phi, off, side)
        pts.append(p)
        ups.append(nrm)
    return pts, ups


def rib(part, ctrl, side, color="ps_bone", a=0.0075, b=0.0045, n=24, segs=10):
    """Flowing rib lying on the pod: control points (z, phi[, width factor]) on a smooth spline, the flat section
    follows the surface normal, the width swells and thins along the rib."""
    table = [(i, (c[0], c[1], c[2] if len(c) > 2 else 1.0)) for i, c in enumerate(ctrl)]
    pts, ups, secs = [], [], []
    for k in range(n + 1):
        z, phi, f = smooth(table, (len(ctrl) - 1) * k / n)
        p, nrm = body_point(z, phi, 0.0, side)
        pts.append(p)
        ups.append(nrm)
        secs.append(ellipse(a * f, b * (0.6 + 0.4 * f), segs, lift=b * 0.30))
    part.add(geo_sweep_up(pts, ups, secs), None, color, 0.0)


def body_shell(part):
    """Closed pod (open at the front, hidden inside the ring): purple top, indigo belly with a shared seam that the
    main rib covers."""
    n = 48
    zs = [BODY_Z[0] + (BODY_Z[1] - BODY_Z[0]) * i / 36 for i in range(37)]
    rings = []
    for z in zs:
        yc, hh, hw = body_sec(z)
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n
            ring.append((hw * se(math.cos(a)), yc + hh * se(math.sin(a)), z))
        rings.append(ring)
    verts, faces = geo_loft(rings, cap0=True, cap1=False)
    colors = []
    for fi in range(len(faces)):
        if fi >= (len(rings) - 1) * n:
            colors.append("ps_indigo")
            continue
        k = fi % n
        colors.append("ps_purple" if 2 <= k <= 21 else "ps_indigo")
    add_multi(part, verts, faces, colors)


def surface_patch(part, side, z0, z1, p0, p1, color, out=0.0018, inner=0.003, nz=8, np_=5, lens=False):
    """Closed slab on the pod surface (windows): top at +out, bottom at -inner. lens=True narrows the angle range
    towards the rear (leaf-shaped window, blunt at the front)."""
    top, bot = [], []
    for i in range(nz + 1):
        z = z0 + (z1 - z0) * i / nz
        row_t, row_b = [], []
        u = i / nz
        f = max(0.08, math.sin(math.pi * (0.25 + 0.75 * (1 - u))) ** 0.6) if lens else 1.0
        pc, ph = (p0 + p1) / 2, (p1 - p0) / 2 * f
        for j in range(np_ + 1):
            phi = pc - ph + 2 * ph * j / np_
            row_t.append(tuple(body_point(z, phi, out, side)[0]))
            row_b.append(tuple(body_point(z, phi, -inner, side)[0]))
        top.append(row_t)
        bot.append(row_b)
    verts, faces = [], []
    w = np_ + 1

    def idx(layer, i, j):
        return layer * (nz + 1) * w + i * w + j

    for layer in (top, bot):
        for row in layer:
            verts.extend(row)
    for i in range(nz):
        for j in range(np_):
            faces.append((idx(0, i, j), idx(0, i, j + 1), idx(0, i + 1, j + 1), idx(0, i + 1, j)))
            faces.append((idx(1, i, j), idx(1, i + 1, j), idx(1, i + 1, j + 1), idx(1, i, j + 1)))
    border = [(i, 0) for i in range(nz)] + [(nz, j) for j in range(np_)] + \
             [(i, np_) for i in range(nz, 0, -1)] + [(0, j) for j in range(np_, 0, -1)]
    for k in range(len(border)):
        (i0, j0), (i1, j1) = border[k], border[(k + 1) % len(border)]
        faces.append((idx(0, i0, j0), idx(1, i0, j0), idx(1, i1, j1), idx(0, i1, j1)))
    part.add((verts, faces), None, color, 0.0)


def geo_tube_closed(points, ups, section):
    """Closed loop sweep (a rim around an outline)."""
    pts = [Vector(p) for p in points]
    n = len(pts)
    rings = []
    for i in range(n):
        t = (pts[(i + 1) % n] - pts[i - 1]).normalized()
        up = Vector(ups[i] if isinstance(ups, list) else ups)
        x = up.cross(t)
        x = x.normalized() if x.length > 1e-6 else t.orthogonal().normalized()
        y = t.cross(x).normalized()
        rings.append([pts[i] + x * sx + y * sy for sx, sy in section])
    m = len(section)
    verts = [tuple(v) for r in rings for v in r]
    faces = []
    for i in range(n):
        a, b = i * m, ((i + 1) % n) * m
        faces += [(a + k, a + (k + 1) % m, b + (k + 1) % m, b + k) for k in range(m)]
    return verts, faces


# ------------------------------------------------------------------ cut gems (brilliant / marquise) in bone settings
def gem_xy(rho, ang, length=1.0, point=0.0):
    c, s = math.cos(ang), math.sin(ang)
    return rho * c * length, rho * s * (1.0 - point * abs(c) ** 1.5)


def geo_brilliant(r, crown, pavilion, n=8, length=1.0, point=0.0):
    """Brilliant on local +Z: octagonal table, star, bezel and upper-girdle facets on a high crown, girdle band and
    a pavilion below. `length` stretches local x, `point` pinches the ends (marquise / pointed oval)."""
    verts = []

    def ring(rho, z, count, off):
        start = len(verts)
        for k in range(count):
            x, y = gem_xy(rho, 2 * math.pi * (k + off) / count, length, point)
            verts.append((x, y, z))
        return list(range(start, start + count))

    G = ring(r, 0.0, 2 * n, 0.0)
    G2 = ring(r, -0.15 * crown, 2 * n, 0.0)
    C = ring(0.80 * r, 0.55 * crown, n, 0.5)
    T = ring(0.50 * r, crown, n, 0.0)
    verts.append((0.0, 0.0, -pavilion))
    P = len(verts) - 1
    faces = [tuple(T)]
    for k in range(n):
        k1 = (k + 1) % n
        faces.append((T[k], C[k], T[k1]))                                   # star
        faces.append((T[k1], C[k], G[(2 * k + 2) % (2 * n)]))               # bezel (two halves)
        faces.append((T[k1], G[(2 * k + 2) % (2 * n)], C[k1]))
        faces.append((C[k], G[2 * k], G[2 * k + 1]))                        # upper girdle
        faces.append((C[k], G[2 * k + 1], G[(2 * k + 2) % (2 * n)]))
    for j in range(2 * n):
        j1 = (j + 1) % (2 * n)
        faces.append((G[j], G2[j], G2[j1], G[j1]))
        faces.append((G2[j1], G2[j], P))
    return verts, faces


def add_gem(part, matrix, geo):
    """Gem with alternating facet tones (both glow colours, so the whole gem stays one glowing renderer)."""
    verts, faces = geo
    add_multi(part, verts, faces, ["glow_ps_teal_lt" if i % 2 else "glow_ps_teal" for i in range(len(faces))],
              matrix)


def setting(part, matrix, r, length=1.0, point=0.0, prongs=6, depth=0.010, color="ps_bone"):
    """Bone setting for a gem on local +Z: a cup below the girdle, a raised rim around it and prongs over the
    girdle edge onto the crown."""
    n = 32

    def outline(scale, z):
        return [(*gem_xy(r * scale, 2 * math.pi * k / n, length, point), z) for k in range(n)]

    part.add(geo_loft([outline(1.10, -depth), outline(1.24, -0.45 * depth), outline(1.18, 0.0005)]), matrix, color,
             0.0)
    rim = outline(1.10, 0.0010)
    part.add(geo_tube_closed(rim, (0, 0, 1), ellipse(0.0024, 0.0030, 8)), matrix, color, 0.0)
    for k in range(prongs):
        if point == 0:
            a = 2 * math.pi * (k + 0.5) / prongs
        else:
            a = (0.0, math.pi, 0.5 * math.pi, 1.5 * math.pi)[k % 4]
        pts = [(*gem_xy(r * sc, a, length, point), z) for sc, z in ((1.16, -0.002), (1.08, 0.0035), (0.93, 0.0060))]
        secs = [ellipse(0.0024, 0.0016, 6), ellipse(0.0020, 0.0014, 6), ellipse(0.0010, 0.0008, 6)]
        part.add(geo_sweep_up(pts, (0, 0, 1), secs), matrix, color, 0.0)


# ------------------------------------------------------------------ front ring with the bore
M_AXIS = Matrix.Translation((0.0, AY, 0.0))
RING_R = 0.094
RING_PROFILE = [(0.052, 0.215), (0.089, 0.215), (0.094, 0.219), (0.094, 0.259), (0.089, 0.263), (0.064, 0.263),
                (0.064, 0.256), (0.058, 0.251), (0.058, 0.243), (0.052, 0.240)]


def front_ring(body, kern):
    """Cylindrical drum (bone rims, engraved whorls in eight panels), glowing front rings, bone lip and the conical
    glowing tunnel of the bore."""
    body.lathe(M_AXIS, RING_PROFILE, "ps_purple", n=72, closed=True, bevel=0.0)
    body.lathe(M_AXIS, [(0.086, 0.2575), (0.0945, 0.2575), (0.0972, 0.2610), (0.0945, 0.2655), (0.0860, 0.2655)],
               "ps_bone", n=72, closed=True)
    body.lathe(M_AXIS, [(0.084, 0.2115), (0.0950, 0.2115), (0.0982, 0.2167), (0.0950, 0.2220), (0.0840, 0.2220)],
               "ps_bone", n=72, closed=True)
    r = RING_R + 0.0002
    body.ring(M_AXIS, r - 0.0020, r + 0.0006, 0.2245, 0.2258, "ps_purple_dark", n=72, bevel=0.0)
    body.ring(M_AXIS, r - 0.0020, r + 0.0006, 0.2537, 0.2550, "ps_purple_dark", n=72, bevel=0.0)
    for k in range(8):
        m = M_AXIS @ Matrix.Rotation(math.radians(45 * k), 4, 'Z')
        body.box((r, 0, 0.2398), (0.0024, 0.0034, 0.0285), "ps_purple_dark", bevel=0.0007, matrix=m)
        pc = math.radians(45 * k + 22.5)
        zc, sgn = (0.2270, 1) if k % 2 == 0 else (0.2525, -1)   # whorls open alternately to the front / back
        for rad in (0.0055, 0.0105, 0.0155, 0.0205):
            pts = []
            for i in range(15):
                a = math.pi * i / 14
                ang = pc + rad * math.cos(a) / r
                pts.append((r * math.cos(ang), AY + r * math.sin(ang), zc + sgn * rad * math.sin(a) * 1.15))
            body.add(K.geo_sweep(pts, K.circle(0.0012, 5)), None, "ps_purple_dark", 0.0)
    # front face: dark inner annulus with two glow lines, a raised bone ring, the bone lip of the bore
    body.ring(M_AXIS, 0.0620, 0.0745, 0.2610, 0.2638, "ps_indigo_dark", n=64, bevel=0.0006)
    body.lathe(M_AXIS, [(0.0745, 0.2615), (0.0805, 0.2615), (0.0815, 0.2640), (0.0790, 0.2665), (0.0755, 0.2665)],
               "ps_bone", n=64, closed=True)
    kern.ring(M_AXIS, 0.0690, 0.0712, 0.2630, 0.2650, "glow_ps_teal", n=64, bevel=0.0)
    kern.ring(M_AXIS, 0.0643, 0.0662, 0.2630, 0.2650, "glow_ps_teal", n=64, bevel=0.0)
    kern.ring(M_AXIS, 0.0595, 0.0632, 0.2535, 0.2555, "glow_ps_teal", n=64, bevel=0.0)
    body.lathe(M_AXIS, [(0.0500, 0.2360), (0.0590, 0.2360), (0.0600, 0.2420), (0.0575, 0.2475), (0.0500, 0.2475)],
               "ps_bone", n=64, closed=True)

    def tr(z):
        return 0.036 + (0.050 - 0.036) * (z - 0.156) / (0.240 - 0.156)

    kern.lathe(M_AXIS, [(0.0500, 0.2400), (0.0545, 0.2400), (0.0405, 0.1560), (0.0360, 0.1560)], "glow_ps_teal",
               n=48, closed=True)
    for i in range(7):
        z = 0.1640 + i * 0.0108
        body.ring(M_AXIS, tr(z) - 0.0024, tr(z) + 0.0010, z, z + 0.0020, "ps_vein", n=48, bevel=0.0005)
    body.cyl(M_AXIS, 0.0410, 0.1500, 0.1575, "ps_indigo_dark", n=48)
    kern.ring(M_AXIS, 0.0150, 0.0205, 0.1570, 0.1590, "glow_ps_teal", n=40, bevel=0.0)
    kern.cyl(M_AXIS, 0.0060, 0.1570, 0.1610, "glow_ps_teal", n=16)


def claw_mount(body, theta):
    """Static bone mount of a claw: a clasp gripping the front rim from the drum surface, with two short fingers
    reaching back over the engraving."""
    M = claw_matrix(theta)
    for dx, wide in ((0.0, 1.0), (-0.0105, 0.45), (0.0105, 0.45)):
        pts = [(dx, 0.0950, 0.2330 if wide == 1.0 else 0.2400), (dx, 0.0960, 0.2480), (dx, 0.0958, 0.2600),
               (dx, 0.0905, 0.2665), (dx, 0.0830, 0.2680)]
        ups = [(0, 1, 0), (0, 1, 0), (0, 1, 0.7), (0, 0.4, 1), (0, 0.1, 1)]
        if wide < 1.0:
            pts, ups = pts[:3], ups[:3]
        n = len(pts)
        secs = []
        for i in range(n):
            f = (0.35 + 0.65 * i / (n - 1)) if wide < 1.0 else (0.55 + 0.45 * min(1.0, i / 2))
            secs.append(ellipse(0.0125 * wide * f + 0.0008, 0.0032 * f + 0.0008, 10, lift=0.0010))
        body.add(geo_sweep_up(pts, ups, secs), M, "ps_bone", 0.0)


# ------------------------------------------------------------------ claws (Lamellen): sickle-shaped hooked claws
# outer (arched back) and inner edge of a claw in its radial plane, (u = distance from the bore axis, w = z)
OUTER = [(0.086, 0.256), (0.0905, 0.290), (0.0895, 0.325), (0.0835, 0.358), (0.0725, 0.388), (0.0565, 0.413),
         (0.0385, 0.434), (0.0225, 0.450), (0.0120, 0.458)]
INNER = [(0.042, 0.256), (0.038, 0.292), (0.035, 0.328), (0.032, 0.360), (0.028, 0.388), (0.024, 0.413),
         (0.019, 0.435), (0.015, 0.450), (0.0120, 0.458)]
FACET_S = (0.0, 0.16, 0.5, 0.84, 1.0)        # facet break lines across the blade (inner -> outer)
FACET_V = (0.30, 0.74, 1.0, 0.74, 0.30)      # relative thickness on them (gabled, domed crystal)


def edge(table, t):
    """(u, w) on a claw edge at t (0 = root, 1 = tip); extrapolated straight below the root."""
    n = len(table) - 1
    tab = [(i / n, p) for i, p in enumerate(table)]
    if t < 0:
        p0, p1 = smooth(tab, 0.0), smooth(tab, 0.05)
        return tuple(p0[c] + (p1[c] - p0[c]) * t / 0.05 for c in range(2))
    return smooth(tab, t)


def claw_matrix(theta):
    """Local claw frame: x = tangential, y = radial (away from the bore axis), z = +Z."""
    return M_AXIS @ Matrix.Rotation(math.radians(theta - 90.0), 4, 'Z')


def crystal_th(t):
    """Half thickness of the crystal blade: fat at the root, domed in the middle, thin at the tip."""
    return 0.0030 + 0.0042 * max(0.0, 1 - t) ** 0.7 + 0.0016 * math.sin(math.pi * min(1.0, max(0.0, t)))


def facet_v(s, ridge):
    """Relative thickness across the blade with the ridge moved to `ridge` (zig-zag facets)."""
    ss = list(FACET_S)
    ss[2] = ridge
    for i in range(len(ss) - 1):
        if s <= ss[i + 1]:
            k = (s - ss[i]) / max(1e-6, ss[i + 1] - ss[i])
            return FACET_V[i] + (FACET_V[i + 1] - FACET_V[i]) * k
    return FACET_V[-1]


def geo_blade(t0, t1, nt, th, s0=0.0, s1=1.0, zig=0.08):
    """Faceted lens blade between the inner and outer claw edge (local claw frame)."""
    rings = []
    for i in range(nt + 1):
        t = t0 + (t1 - t0) * i / nt
        (ui, wi), (uo, wo) = edge(INNER, t), edge(OUTER, t)
        ridge = 0.5 + zig * (1 if i % 2 == 0 else -1)
        ss = list(FACET_S)
        ss[2] = ridge
        top, bot = [], []
        for s in ss:
            se_ = s0 + (s1 - s0) * s
            u, w = ui + (uo - ui) * se_, wi + (wo - wi) * se_
            v = th(t) * facet_v(s, ridge)
            top.append((v, u, w))
            bot.append((-v, u, w))
        rings.append(top + bot[::-1])
    return geo_loft(rings)


def edge_normal(table, t, outward=1.0):
    """In-plane normal of an edge at t (pointing away from the blade for outward=+1 on OUTER)."""
    a, b = edge(table, max(-0.05, t - 0.01)), edge(table, min(1.0, t + 0.01))
    du, dw = b[0] - a[0], b[1] - a[1]
    ln = math.hypot(du, dw) or 1.0
    return outward * dw / ln, -outward * du / ln


def claw(frame, crystal, theta):
    M = claw_matrix(theta)
    nt = 12
    # crystal blade (glow): domed, faceted, zig-zag ridge
    verts, faces = geo_blade(0.0, 0.93, nt, crystal_th, 0.04, 0.96)
    ring = 2 * len(FACET_S)
    half = len(FACET_S) - 1          # facet strips per face of the blade

    def tone(fi):
        i, k = divmod(fi, ring)
        if i >= nt:                    # end caps
            return "glow_ps_teal"
        j = k if k < half else (2 * half - k if half < k < 2 * half + 1 else -1)
        # the two strips next to the zig-zag ridge alternate light / dark per station: diamond facets
        return "glow_ps_teal_lt" if j in (1, 2) and j == 1 + i % 2 else "glow_ps_teal"

    tones = [tone(fi) for fi in range(len(faces))]
    add_multi(crystal, verts, faces, tones, M)
    # bone root knuckle on the ring face
    frame.add(geo_blade(-0.06, 0.10, 3, lambda t: 0.0120, -0.18, 1.12, zig=0.0), M, "ps_bone", 0.0)
    # arched back (outer horn spine), thick at the root, running into the hooked tip
    n = 24
    pts, secs = [], []
    for i in range(n + 1):
        t = -0.03 + 1.025 * i / n
        (u, w), (nu, nw) = edge(OUTER, t), edge_normal(OUTER, t)
        f = max(0.0, 1 - min(1.0, max(0.0, t))) ** 0.75
        b = 0.0074 * f + 0.0006
        pts.append((0.0, u + nu * b * 0.35, w + nw * b * 0.35))
        secs.append(ellipse(0.0108 * f + 0.0008, b, 10))
    frame.add(geo_sweep_up(pts, (0, 1, 0), secs), M, "ps_bone", 0.0)
    # inner rim
    pts, secs = [], []
    for i in range(n + 1):
        t = 0.97 * i / n
        (u, w), (nu, nw) = edge(INNER, t), edge_normal(INNER, t, -1.0)
        f = 1 - 0.6 * t
        b = 0.0036 * f + 0.0008
        pts.append((0.0, u + nu * b * 0.3, w + nw * b * 0.3))
        secs.append(ellipse(0.0080 * f + 0.0012, b, 8))
    frame.add(geo_sweep_up(pts, (0, 1, 0), secs), M, "ps_bone", 0.0)
    # solid bone hook at the tip
    frame.add(geo_blade(0.84, 0.998, 6, lambda t: 0.0068 * (1 - 0.88 * (t - 0.84) / 0.16) + 0.0005, -0.08, 1.08,
                        zig=0.0), M, "ps_bone", 0.0)
    # veins on both faces: mid rib along the ridge, side veins sweeping forward to both rims
    for sign in (1, -1):
        def vp(t, s):
            (ui, wi), (uo, wo) = edge(INNER, t), edge(OUTER, t)
            s2 = 0.04 + 0.92 * s
            return (sign * (crystal_th(t) * facet_v(s, 0.5) + 0.0008), ui + (uo - ui) * s2, wi + (wo - wi) * s2)

        frame.add(K.geo_sweep([vp(0.04 + 0.82 * i / 16, 0.5) for i in range(17)], K.circle(0.0010, 4)), M,
                  "ps_vein", 0.0)
        for tk in (0.08, 0.19, 0.30, 0.41, 0.52, 0.63, 0.74):
            for s_end, dt in ((0.90, 0.10), (0.10, 0.08)):
                pts = [vp(tk + dt * k / 4, 0.5 + (s_end - 0.5) * k / 4) for k in range(5)]
                frame.add(K.geo_sweep(pts, K.circle(0.0007, 4)), M, "ps_vein", 0.0)


# ------------------------------------------------------------------ cut field (Schnittfeld)
def cut_field(field):
    """Glowing tube around the free axis between the lamellae: segmented rings (arcs in the gaps between the claws)
    and three field lines along +Z. Ends just behind the claw tips, so the target stays clear."""
    # gaps between neighbouring claws: (centre, half span) leaving 16 deg clear of each claw
    order = sorted(ANGLES)
    spans = []
    for i, a in enumerate(order):
        b = order[(i + 1) % len(order)] + (360.0 if i == len(order) - 1 else 0.0)
        spans.append((math.radians((a + b) / 2), math.radians((b - a) / 2 - 16.0)))
    gaps = [c for c, _ in spans]

    def radius(z):
        return 0.042 - 0.040 * (z - Z_ROOT)

    for i in range(6):
        z = Z_ROOT + 0.022 + i * 0.033
        r = radius(z)
        for g, half in spans:
            pts = []
            for j in range(15):
                a = g + half * (2 * j / 14 - 1)
                pts.append((r * math.cos(a), AY + r * math.sin(a), z))
            field.add(K.geo_sweep(pts, K.circle(0.0017 - 0.0001 * i, 6)), None, "glow_ps_field", 0.0)
    for g in gaps:
        pts = []
        for j in range(13):
            z = Z_ROOT + 0.010 + 0.178 * j / 12
            r = radius(z)
            pts.append((r * math.cos(g), AY + r * math.sin(g), z))
        field.add(K.geo_sweep(pts, K.circle(0.0011, 5)), None, "glow_ps_field", 0.0)

# ------------------------------------------------------------------ body details
def body_details(body, kern):
    for s in (-1, 1):
        # main rib: from the ring's upper flank in an S down to the flank, along it and up into the rear collar
        rib(body, [(0.218, 70, 1.30), (0.204, 54, 1.15), (0.186, 34, 1.0), (0.162, 18, 0.9), (0.130, 12, 0.85),
                   (0.090, 13, 0.80), (0.050, 19, 0.80), (0.012, 27, 0.88), (-0.020, 33, 1.0), (-0.034, 35, 1.15)],
            s, a=0.0100, b=0.0060, n=36)
        # lower rib: from the ring's lower flank sweeping up and back, flowing into the main rib
        rib(body, [(0.218, -70, 1.30), (0.204, -52, 1.15), (0.186, -32, 1.0), (0.165, -12, 0.85), (0.142, 3, 0.70),
                   (0.122, 10, 0.55)], s, a=0.0100, b=0.0060)
        # belly rib branching off the lower rib down to the trigger spur
        rib(body, [(0.194, -42, 0.85), (0.170, -56, 0.8), (0.138, -69, 0.75), (0.106, -80, 0.75), (0.080, -90, 0.95)],
            s, a=0.0085, b=0.0050)
        # upper rib: from the ring top into the top gem setting, and from its rear end into the collar
        rib(body, [(0.218, 90, 1.1), (0.190, 80, 0.85), (0.150, 72, 0.75), (0.105, 72, 0.75), (0.075, 80, 0.85),
                   (0.064, 88, 1.0)], s, a=0.0072, b=0.0045)
        rib(body, [(-0.018, 82, 1.0), (-0.027, 66, 0.9), (-0.035, 52, 1.1)], s, a=0.0072, b=0.0045, n=12)
        # soft swelling where the lower rib flows into the main rib
        p, nrm = body_point(0.127, 12, 0.0, s)
        knot = K.axis_frame(p, nrm) @ Matrix.Diagonal((1.8, 1.0, 1.0, 1.0))
        body.lathe(knot, [(0, -0.004), (0.0110, -0.003), (0.0100, 0.0040), (0.0060, 0.0072), (0, 0.0080)],
                   "ps_bone", n=16)
        # engraved flow lines on the purple shell
        for ctrl in ([(0.090, 45), (0.065, 52), (0.040, 46), (0.012, 52), (-0.015, 47)],
                     [(0.092, 62), (0.062, 67), (0.032, 61), (0.004, 67)],
                     [(0.150, 66), (0.128, 69), (0.104, 66)]):
            rib(body, ctrl, s, "ps_purple_dark", a=0.0016, b=0.0009, n=16, segs=6)
        rib(body, [(0.130, -52), (0.095, -44), (0.055, -38), (0.015, -32)], s, "ps_indigo_dark",
            a=0.0030, b=0.0009, n=16, segs=6)
        # glowing window between the main and the upper rib, arcs behind the ring, long slit on the belly
        surface_patch(kern, s, 0.098, 0.188, 27, 61, "glow_ps_teal", lens=True)
        for ctrl in ([(0.207, 34), (0.201, 6), (0.207, -26)],
                     [(0.196, 26), (0.190, 3), (0.196, -18)],
                     [(0.150, -40), (0.120, -34), (0.085, -28), (0.045, -22), (0.002, -16)]):
            pts, ups = surf_curve(ctrl, s, 16, 0.0004)
            kern.add(geo_sweep_up(pts, ups, ellipse(0.0024, 0.0016, 8)), None, "glow_ps_teal", 0.0)
    # strip from the top gem setting back to the collar
    rib(body, [(-0.020, 90), (-0.027, 90), (-0.034, 90)], 1, a=0.0080, b=0.0040, n=8)
    # big pointed-oval (marquise) gem on the back, brilliant cut, in a bone setting with four prongs
    yc, hh, _ = body_sec(0.018)
    m = K.axis_frame((0.0, yc + hh - 0.002, 0.018), (0, 1, 0))
    setting(body, m, 0.0190, length=1.90, point=0.6, prongs=4, depth=0.014)
    add_gem(kern, m, geo_brilliant(0.0190, 0.0200, 0.006, n=8, length=1.90, point=0.6))
    # rear cap: bone collar, purple dome with grooves, round brilliant in a six-prong setting
    yc = body_sec(-0.036)[0]
    mr = Matrix.Translation((0.0, yc, 0.0))
    body.lathe(mr, [(0.030, -0.027), (0.0425, -0.0280), (0.0465, -0.0340), (0.0455, -0.0400), (0.0400, -0.0445),
                    (0.030, -0.0445)], "ps_bone", n=40, closed=True)
    body.lathe(mr, [(0, -0.040), (0.0400, -0.040), (0.0390, -0.047), (0.0335, -0.054), (0.0220, -0.0590),
                    (0, -0.0612)], "ps_purple", n=40)
    for r, z in ((0.0390, -0.0480), (0.0345, -0.0530), (0.0275, -0.0568)):
        body.ring(mr, r - 0.0015, r + 0.0004, z - 0.0009, z + 0.0006, "ps_purple_dark", n=40, bevel=0.0)
    back = mr @ Matrix.Rotation(math.pi, 4, 'Y') @ Matrix.Translation((0.0, 0.0, 0.0595))
    setting(body, back, 0.0175, prongs=6, depth=0.008)
    add_gem(kern, back, geo_brilliant(0.0175, 0.0150, 0.004))


# ------------------------------------------------------------------ grip
RAKE = 0.27                    # dz/dy of the grip axis at the top (about 15 deg) ...
BEND = 1.6                     # ... sweeping further back towards the butt
G_UP = Vector((0.0, 1.0, RAKE)).normalized()
G_FWD = Vector((0.0, -RAKE, 1.0)).normalized()
# y on the grip axis -> (depth along G_FWD, width, shift back); the belly bulges forward below the middle
GRIP = [(-0.0815, (0.040, 0.030, 0.008)), (-0.0770, (0.058, 0.043, 0.008)), (-0.0700, (0.066, 0.048, 0.007)),
        (-0.0620, (0.065, 0.048, 0.005)), (-0.0500, (0.064, 0.047, 0.001)), (-0.0250, (0.065, 0.046, -0.003)),
        (0.0000, (0.061, 0.045, -0.0015)), (0.0300, (0.056, 0.043, 0.0)), (0.0550, (0.052, 0.041, 0.0)),
        (0.0750, (0.052, 0.041, 0.0)), (0.0920, (0.050, 0.040, 0.0))]


def grip_center(y):
    return Vector((0.0, y, RAKE * y - BEND * min(0.0, y) ** 2)) - G_FWD * smooth(GRIP, y)[2]


def grip_ring(y, scale=1.0, n=28, tilt=0.0):
    """Section of the grip at height y; `tilt` slants it (front end higher), for the diagonal finger grooves."""
    d, w, _ = smooth(GRIP, y)
    c = grip_center(y)
    ring = []
    for k in range(n):
        a = 2 * math.pi * k / n
        fwd = d / 2 * scale * se(math.sin(a), 2.6)
        ring.append(tuple(c + Vector((1, 0, 0)) * (w / 2 * scale * se(math.cos(a), 2.6)) + G_FWD * fwd
                          + G_UP * (tilt * fwd)))
    return ring


def grip(body, kern):
    ys = [-0.0560 + (0.0920 + 0.0560) * i / 20 for i in range(21)]
    body.add(geo_loft([grip_ring(y) for y in ys]), None, "ps_indigo", 0.0)
    # soft diagonal ribs (finger grooves read between them)
    for yb in (0.046, 0.025, 0.004, -0.017, -0.037):
        rings = [grip_ring(yb - 0.0060, 0.99, tilt=0.45), grip_ring(yb - 0.0040, 1.022, tilt=0.45),
                 grip_ring(yb + 0.0040, 1.022, tilt=0.45), grip_ring(yb + 0.0060, 0.99, tilt=0.45)]
        body.add(geo_loft(rings), None, "ps_indigo", 0.0)
    # bone butt cup and the crystal knob in it
    rings = [grip_ring(-0.0520, 1.0), grip_ring(-0.0570, 1.07), grip_ring(-0.0720, 1.08), grip_ring(-0.0790, 0.95),
             grip_ring(-0.0815, 0.74)]
    body.add(geo_loft(rings), None, "ps_bone", 0.0)
    down = -Vector((0.0, 1.0, RAKE + 2 * BEND * 0.080)).normalized()
    knob = K.axis_frame(grip_center(-0.0800), down) @ Matrix.Diagonal((1.0, 1.3, 1.0, 1.0))
    setting(body, knob, 0.0160, prongs=6, depth=0.008)
    add_gem(kern, knob, geo_brilliant(0.0160, 0.0150, 0.004))
    # bone backstrap: broad where it leaves the rear collar and where it meets the butt cup, slim in between
    path = [Vector((0.0, 0.0700, -0.0390)), Vector((0.0, 0.0610, -0.0300))]
    ups = [Vector((0, -0.5, -1)).normalized()] * 2
    widths = [0.030, 0.030]
    for i in range(13):
        y = 0.050 - (0.050 + 0.056) * i / 12
        d = smooth(GRIP, y)[0]
        path.append(grip_center(y) - G_FWD * (d / 2 + 0.0010))
        ups.append(-G_FWD)
        u = i / 12
        widths.append(0.018 + 0.010 * (1 - u) ** 3 + 0.014 * u ** 3)
    secs = [K.rounded_rect(w, 0.0075, 0.0034, 2) for w in widths]
    body.add(geo_sweep_up(path, ups, secs), None, "ps_bone", 0.0)
    # trigger spur below the belly in front of the grip, hooked forward
    yb = body_sec(0.070)[0] - body_sec(0.070)[1]
    ctrl = [(yb + 0.006, 0.064), (yb - 0.010, 0.067), (yb - 0.021, 0.075), (yb - 0.027, 0.087), (yb - 0.026, 0.096)]
    table = [(i, c) for i, c in enumerate(ctrl)]
    n = 12
    path, secs = [], []
    for i in range(n + 1):
        y, z = smooth(table, (len(ctrl) - 1) * i / n)
        path.append(Vector((0.0, y, z)))
        f = 1 - 0.8 * i / n
        secs.append(ellipse(0.0062 * f + 0.0008, 0.0078 * f + 0.0008, 8))
    body.add(geo_sweep_up(path, (1, 0, 0), secs), None, "ps_bone", 0.0)


# ------------------------------------------------------------------ assembly
def build():
    t = K.Tool(NAME, CATEGORY, "Phasen-Zerleger (Alien T9) v3: Trommelring mit freier Mittelachse, drei Kristall"
                               "lamellen, Pivot = Griffmitte, +Z. Lamellen pulsieren versetzt, Schnittfeld je Einsatz.")
    body = t.part("Gehaeuse")
    kern = t.part("Kern", (0.0, AY, 0.200))
    body_shell(body)
    front_ring(body, kern)
    body_details(body, kern)
    grip(body, kern)
    for k, theta in enumerate(ANGLES):
        a = math.radians(theta)
        pivot = (0.072 * math.cos(a), AY + 0.072 * math.sin(a), Z_ROOT)
        claw_mount(body, theta)
        frame = t.part(f"Lamelle_{k + 1}", pivot)
        crystal = t.part(f"Kristall_{k + 1}", pivot, parent=frame)
        claw(frame, crystal, theta)
    field = t.part("Schnittfeld", (0.0, AY, Z_ROOT))
    cut_field(field)
    t.build()
    animate(t)
    return t


# ------------------------------------------------------------------ preview take (same formulas as Player/ToolRig.cs)
IDLE0, IDLE1, END = 1, 49, 109


def _ease(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def _weights(since):
    """(drive, shot) weights `since` seconds after one successful use (None = never used)."""
    if since is None:
        return 0.0, 0.0
    p = PROFILE
    if since <= p["hold"]:
        drive = min(1.0, since / p["spin_up"])
    else:
        drive = max(0.0, min(1.0, p["hold"] / p["spin_up"]) - (since - p["hold"]) / p["spin_down"])
    if since < p["shot_rise"]:
        shot = _ease(since / p["shot_rise"])
    else:
        shot = _ease(1 - (since - p["shot_rise"]) / p["shot_fall"])
    return _ease(drive), shot


def animate(t):
    """Frame 0 rest pose (outside the clips). Idle 1-49: the lamellae breathe a third of a period apart (one period,
    loops). Einsatz 49-109: one cut at frame 49: the lamellae synchronise and open slightly, the cut field grows out
    of the bore (0.2 s) and fades (1.0 s), the lamellae fall back out of sync after the 1.9 s hold."""
    fps = K.FPS
    for k in range(3):
        t.key_angle(f"Lamelle_{k + 1}", 0, swing_axis(ANGLES[k]), 0.0)
    t.key_scale("Schnittfeld", 0, 1.0)
    field = t.obj("Schnittfeld")
    field.hide_render = True
    field.keyframe_insert("hide_render", frame=0)
    for f in range(IDLE0, END + 1):
        acc = HZ * (f - IDLE0) / fps
        since = None if f < IDLE1 else (f - IDLE1) / fps
        wd, ws = _weights(since)
        for k in range(3):
            v = SWING_WORK * wd + SWING_PULSE * (1 - wd) * math.sin(2 * math.pi * (acc + k / 3))
            # key_angle turns the other way round than Unity's AngleAxis (Unity <-> Blender is a mirror), hence -v
            t.key_angle(f"Lamelle_{k + 1}", f, swing_axis(ANGLES[k]), -v)
        t.key_scale("Schnittfeld", f, max(0.001, ws))
        field.hide_render = ws < 0.002
        field.keyframe_insert("hide_render", frame=f)
    t.section("Idle", IDLE0, True)
    t.section("Einsatz", IDLE1, False)
    t.end(END)
    t.name_actions("PhasenZerleger")
