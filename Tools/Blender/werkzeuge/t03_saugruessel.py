"""03 Saugruessel (SuctionTrunk) after Werkzeuge/bilder_neu/03_Saugruessel_*.png.

A wide scoop nozzle (steel rim, orange shell, cream side panels with three slots, ribbed dark interior) hangs on a short
corrugated hose that arcs up into the separator: an upright canister with a window onto the cream cyclone screw, a cyan
light band and cream / dark bands. Behind it a horizontal motor (cream with slots, orange rear cap with a cyan ring), a
display with four cyan bars on the left (-X, the side the player sees), an orange carry handle on top and an orange
grip frame with a rubber grip below.

Unity space, metres, +Z = working direction, pivot = centre of the rubber grip. Dimensions are read off the side view
(1 px = 0.001 m, grip centre at px (655, 520)), widths from the two oblique views.

Moving parts: Schlauch_1..4 (hose segments, a parent chain from the canister inlet to the nozzle, pivots on the hose
axis, swing about X and Y), Duese (nozzle with its collar, child of the last hose segment), Zyklon (cyclone screw in the
window, spins about Y) and the glow parts Glow_Duese (nozzle collar, child of Duese), Glow_Einlass (canister inlet),
Glow_Kopf (light band on the canister), Anzeige (display) and Glow_Heck (ring on the rear cap). Everything else is the
static Gehaeuse.
"""
import math

import bmesh
import mathutils.geometry as G
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import werkzeug_kit as K

NAME = "SuctionTrunk"
CATEGORY = "Tools"

K.PALETTE["hose"] = ((0.48, 0.42, 0.38), K.METAL)
K.PALETTE["cream_light"] = ((1.00, 0.95, 0.84), K.PAINTED)
K.PALETTE["steel_warm"] = ((0.58, 0.53, 0.48), K.METAL)
K.PALETTE["glass_amber"] = ((0.80, 0.56, 0.22), K.GLASS)

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
GAME_MODEL = "SuctionTrunk"
# Drive: comes up over spin_up s after a successful cut, holds while cuts keep coming (the tool cuts every 0.3 s,
# hold covers one missed beat), runs out over spin_down s.
PROFILE = {"spin_up": 8 / 24, "spin_down": 1.0, "hold": 0.45, "shot_rise": 0.05, "shot_fall": 0.3}
# The old model was 0.53 m long in the hand: 0.53 / 0.676 m.
HAND = {"scale": 0.78}
# Camera angles matching the three reference images (tag, yaw, pitch), see werkzeug_kit.render_views.
VIEWS = (("1_vorne-schraeg", 138.0, 28.0), ("2_seite", 90.0, 3.0), ("3_hinten-oben", 25.0, 30.0))

SEGMENTS = 4
SWAY_X = 1.4        # idle sway of a hose segment about X (deg) ...
SWAY_Y = 1.0        # ... and about Y
STRETCH = -1.2      # per segment while working: the hose straightens (negative X = the nozzle end comes up)
SWAY_PHASE = (0.0, 0.5, 0.5, 0.0)   # standing wave: + - - + keeps the nozzle's orientation in the idle sway
ZYKLON_IDLE = 90.0
ZYKLON_WORK = 1080.0


def _rig():
    rig = []
    for i in range(SEGMENTS):
        name = f"Schlauch_{i + 1}"
        rig.append({"part": name, "kind": "swing", "axis": [1, 0, 0], "idle": 0.0, "work": STRETCH,
                    "pulse_idle": SWAY_X, "pulse_work": 0.0, "hz_idle": 0.5, "hz_work": 0.5, "phase": SWAY_PHASE[i]})
        rig.append({"part": name, "kind": "swing", "axis": [0, 1, 0], "idle": 0.0, "work": 0.0,
                    "pulse_idle": SWAY_Y, "pulse_work": 0.0, "hz_idle": 0.25, "hz_work": 0.25,
                    "phase": SWAY_PHASE[i]})
    # the nozzle turns back by what the stretched hose turned it, so it keeps pointing at the target
    rig.append({"part": "Duese", "kind": "swing", "axis": [1, 0, 0], "idle": 0.0, "work": -STRETCH * SEGMENTS})
    rig.append({"part": "Zyklon", "kind": "spin", "axis": [0, 1, 0], "idle": ZYKLON_IDLE, "work": ZYKLON_WORK})
    # suction: one light wave per beat runs from the nozzle over the inlet and the light band to the rear ring
    for part, phase in (("Glow_Duese", 0.0), ("Glow_Einlass", -0.15), ("Glow_Kopf", -0.30), ("Glow_Heck", -0.45)):
        rig.append({"part": part, "kind": "glow", "idle": 1.5, "work": 3.0, "pulse_idle": 0.25, "pulse_work": 0.9,
                    "hz_idle": 0.5, "hz_work": 3.0, "phase": phase})
    rig.append({"part": "Anzeige", "kind": "glow", "idle": 1.5, "work": 3.0, "pulse_idle": 0.4, "pulse_work": 0.3,
                "hz_idle": 0.5, "hz_work": 2.0})
    return rig


# Part motions in the hand (Player/ToolRig.cs). value = base + pulse * sin(2*pi*(phase_accumulator + phase)), with
# base = lerp(idle, work, weight) and pulse = lerp(pulse_idle, pulse_work, weight); spin integrates idle/work as deg/s.
RIG = _rig()

# ------------------------------------------------------------------ layout (Unity space)
CZ = 0.045          # canister axis (vertical) at x = 0, z = CZ
MY = 0.192          # motor axis (along Z) at x = 0, y = MY
BODY_R = 0.080      # orange canister body: upright cylinder
WALL = 0.010        # its wall around the chamber
WIN_Z = 0.050       # half width of the window (z) and its height range
WIN_Y = (0.135, 0.245)
INLET_Y = 0.217     # hose inlet on the canister front (axis along Z)

NZ0, NZ1 = 0.490, 0.228                    # mouth and heel of the nozzle (z)
NOZ_REAR = Vector((0.0, 0.105, 0.295))      # centre of the sloped rear face the collar sits on
NOZ_AXIS = Vector((0.0, 0.80, -0.60)).normalized()   # its normal = collar axis, from the nozzle up into the hose
NOZ_COLLAR = NOZ_REAR + NOZ_AXIS * 0.024
NOZ_T = 0.008       # shell thickness
NOZ_SCALE = 0.73    # the scoop (not its collar) is scaled about the rear face centre after building
NOZ_TILT = 0.12     # the mouth leans: its bottom edge sits further forward (dz per dy)



# ------------------------------------------------------------------ local geometry helpers
def bez(P, t):
    s = 1 - t
    return P[0] * s ** 3 + P[1] * 3 * s * s * t + P[2] * 3 * s * t * t + P[3] * t ** 3


def bez_d(P, t):
    s = 1 - t
    return (P[1] - P[0]) * 3 * s * s + (P[2] - P[1]) * 6 * s * t + (P[3] - P[2]) * 3 * t * t


def lerp(a, b, t):
    return a + (b - a) * t


def ease(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def geo_tube(sections, closed=False, caps=True):
    """Quads between consecutive closed sections (lists of 3D points of equal count), n-gon caps at the ends."""
    n = len(sections[0])
    verts = [tuple(p) for s in sections for p in s]
    m = len(sections)
    faces = []
    for a, b in [(i, i + 1) for i in range(m - 1)] + ([(m - 1, 0)] if closed else []):
        faces += [(a * n + k, a * n + (k + 1) % n, b * n + (k + 1) % n, b * n + k) for k in range(n)]
    if caps and not closed:
        faces.append(tuple(reversed(range(n))))
        faces.append(tuple(range((m - 1) * n, m * n)))
    return verts, faces


def add_faces(part, verts, faces, colors):
    """Like Part.add, but one colour per face (closed shells with a differently coloured inside)."""
    bm = part.bm
    new = [bm.verts.new(K.B(Vector(v))) for v in verts]
    made = []
    for f, c in zip(faces, colors):
        try:
            face = bm.faces.new([new[i] for i in f])
        except ValueError:
            continue
        face.material_index = part._slot(c)
        face.smooth = True
        made.append(face)
    bmesh.ops.recalc_face_normals(bm, faces=made)


def rr_ring(W, H, R, steps=6):
    """Rounded rectangle (u, v, nu, nv) counter-clockwise, outward normals; always the same point count."""
    R = min(R, W / 2 * 0.94, H / 2 * 0.94)
    out = []
    for cx, cy, a0 in ((W / 2 - R, H / 2 - R, 0), (-W / 2 + R, H / 2 - R, 90), (-W / 2 + R, -H / 2 + R, 180),
                       (W / 2 - R, -H / 2 + R, 270)):
        for i in range(steps + 1):
            a = math.radians(a0 + 90 * i / steps)
            out.append((cx + R * math.cos(a), cy + R * math.sin(a), math.cos(a), math.sin(a)))
    return out


def geo_sector(r0, r1, a0, a1, z0, z1, steps=8):
    """Annular sector about local Z (angles in degrees), a closed solid."""
    secs = []
    for i in range(steps + 1):
        a = math.radians(lerp(a0, a1, i / steps))
        c, s = math.cos(a), math.sin(a)
        secs.append([(r0 * c, r0 * s, z0), (r1 * c, r1 * s, z0), (r1 * c, r1 * s, z1), (r0 * c, r0 * s, z1)])
    return geo_tube(secs)


def bolt(part, pos, axis, radius=0.0055, height=0.0035, color="steel"):
    m = K.axis_frame(pos, axis)
    part.lathe(m, [(0, -0.002), (radius, -0.002), (radius, height * 0.55), (radius * 0.72, height), (0, height)],
               color, n=12)
    # cross slot
    for rot in (0, 90):
        mm = m @ K.trs((0, 0, height * 0.95), (0, 0, rot))
        part.box((0, 0, 0), (radius * 1.1, radius * 0.22, height * 0.5), "steel_dark", bevel=0.0, matrix=mm)


def point_in_poly(p, poly):
    x, y = p
    inside = False
    n = len(poly)
    for i in range(n):
        x0, y0 = poly[i]
        x1, y1 = poly[(i + 1) % n]
        if (y0 > y) != (y1 > y) and x < x0 + (y - y0) * (x1 - x0) / (y1 - y0):
            inside = not inside
    return inside


def densify(poly, step):
    out = []
    n = len(poly)
    for i in range(n):
        a, b = Vector(poly[i]), Vector(poly[(i + 1) % n])
        k = max(1, int(math.ceil((b - a).length / step)))
        out += [tuple(a.lerp(b, j / k)) for j in range(k)]
    return out


def plate_on(part, bvh, outline, side, lift0, lift1, color, grid=0.007):
    """Plate that follows a surface: outline (z, y) projected along X onto the BVH from the `side` (+1 / -1),
    between lift0 and lift1 above the surface (constrained Delaunay with interior points, so it hugs curves)."""
    ring = densify(outline, grid * 0.8)
    n = len(ring)
    pts = list(ring)
    zs = [p[0] for p in ring]
    ys = [p[1] for p in ring]
    gz = min(zs) + grid / 2
    while gz < max(zs):
        gy = min(ys) + grid / 2
        while gy < max(ys):
            if point_in_poly((gz, gy), ring) and min((Vector((gz, gy)) - Vector(q)).length for q in ring) > grid * 0.45:
                pts.append((gz, gy))
            gy += grid
        gz += grid
    res = G.delaunay_2d_cdt([Vector(p) for p in pts], [(i, (i + 1) % n) for i in range(n)], [], 0, 1e-7)
    cverts, cfaces = res[0], res[2]
    tris = []
    for f in cfaces:
        c = sum((cverts[i] for i in f), Vector((0, 0))) / len(f)
        if point_in_poly(tuple(c), ring):
            tris.append(f)
    hits = {}
    for f in tris:
        for i in f:
            if i in hits:
                continue
            z, y = cverts[i]
            loc, nrm, _, _ = bvh.ray_cast(Vector((side * 0.6, y, z)), Vector((-side, 0, 0)))
            hits[i] = None if loc is None else (loc, nrm if nrm.x * side > 0 else -nrm)
    tris = [f for f in tris if all(hits[i] for i in f)]
    index = {}
    verts = []
    for f in tris:
        for i in f:
            if i not in index:
                loc, nrm = hits[i]
                index[i] = len(verts)
                verts.append(tuple(loc + nrm * lift1))
                verts.append(tuple(loc + nrm * lift0))
    faces = []
    count = {}
    for f in tris:
        a, b, c = (index[i] for i in f)
        faces.append((a, b, c))
        faces.append((c + 1, b + 1, a + 1))
        for e in ((a, b), (b, c), (c, a)):
            key = tuple(sorted(e))
            count[key] = count.get(key, 0) + 1
    for (a, b), k in count.items():
        if k == 1:
            faces.append((a, b, b + 1, a + 1))
    part.add((verts, faces), None, color, 0.0)


def bolt_on(part, bvh, origin, direction, radius=0.0050, color="steel"):
    loc, nrm, _, _ = bvh.ray_cast(Vector(origin), Vector(direction).normalized())
    if loc is None:
        return
    if nrm.dot(Vector(direction)) > 0:
        nrm = -nrm
    bolt(part, loc - nrm * 0.0005, nrm, radius, 0.0032, color)


# ------------------------------------------------------------------ nozzle
def nozzle_frame(t):
    """Sections are planes across Z, from the mouth (t = 0, z = NZ0) back to the heel (t = 1, z = NZ1)."""
    c = Vector((0.0, 0.0, lerp(NZ0, NZ1, t)))
    W, H, R, y = nozzle_size(t)
    c.y = y
    return c, Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, -1))


def nozzle_size(t):
    """Straight top and bottom edges of the side view (scoop), width tapering; returns W, H, R, centre y."""
    top, bottom = lerp(0.162, 0.140, t), lerp(-0.058, 0.032, t)
    return lerp(0.262, 0.130, t), top - bottom, lerp(0.104, 0.060, t), (top + bottom) / 2


def tilt(p, t, cy):
    """Leans the sections near the mouth: below the centre forward, above it back."""
    return p + Vector((0, 0, -NOZ_TILT * (1 - t) ** 2 * (p.y - cy)))


def clamp_rear(p, offset=0.0):
    """Points behind the sloped rear face move forward (+Z) onto it: the collar sits on that face."""
    s = NOZ_AXIS.dot(p - (NOZ_REAR + NOZ_AXIS * offset))
    if s > 0:
        p = p + Vector((0, 0, s / -NOZ_AXIS.z))
    return p


def nozzle_ring(t, offset=0.0, steps=6):
    c, X, U, T = nozzle_frame(t)
    W, H, R, _ = nozzle_size(t)
    return [clamp_rear(tilt(c + X * (u + nu * offset) + U * (v + nv * offset), t, c.y), offset)
            for u, v, nu, nv in rr_ring(W, H, R, steps)]


def nozzle_band(t, r0, r1, d0, d1, steps=6):
    """Closed band around the nozzle section at t: radial r0..r1 from the outer surface, d0..d1 along the path."""
    c, X, U, T = nozzle_frame(t)
    W, H, R, _ = nozzle_size(t)
    secs = []
    for u, v, nu, nv in rr_ring(W, H, R, steps):
        base = c + X * u + U * v
        n = X * nu + U * nv
        secs.append([tilt(q, t, c.y) for q in (base + n * r0 + T * d0, base + n * r1 + T * d0,
                                                base + n * r1 + T * d1, base + n * r0 + T * d1)])
    return geo_tube(secs, closed=True)


def nozzle(part, glow):
    M = 34
    ts = [i / (M - 1) for i in range(M)]
    outer = [nozzle_ring(t) for t in ts]
    inner = [nozzle_ring(t, -NOZ_T) for t in ts]
    n = len(outer[0])
    verts = [tuple(p) for r in outer for p in r] + [tuple(p) for r in inner for p in r]
    off = M * n
    faces, colors = [], []
    for i in range(M - 1):
        for k in range(n):
            k1 = (k + 1) % n
            faces.append((i * n + k, i * n + k1, (i + 1) * n + k1, (i + 1) * n + k))
            colors.append("orange")
            faces.append((off + i * n + k, off + (i + 1) * n + k, off + (i + 1) * n + k1, off + i * n + k1))
            colors.append("steel_dark")
    for k in range(n):
        k1 = (k + 1) % n
        faces.append((k, off + k, off + k1, k1))
        colors.append("steel_warm")
        last = (M - 1) * n
        faces.append((last + k, last + k1, off + last + k1, off + last + k))
        colors.append("gunmetal_dark")
    add_faces(part, verts, faces, colors)
    bvh = BVHTree.FromPolygons([Vector(v) for v in verts[:off]],
                               [f for f, c in zip(faces, colors) if c == "orange"], all_triangles=False)
    # heavy steel rim around the mouth
    part.add(nozzle_band(0.0, -NOZ_T - 0.005, 0.006, -0.004, 0.020), None, "steel_warm", 0.0035)
    # ribbed interior: frames standing off the inner wall
    for t in (0.09, 0.19, 0.29, 0.39):
        part.add(nozzle_band(t, -NOZ_T - 0.009, -NOZ_T + 0.002, -0.0035, 0.0035), None, "steel", 0.0016)
    # cream side panels with three slanted slots, bolts
    panel = [(0.452, 0.100), (0.345, 0.088), (0.292, 0.048), (0.405, -0.020), (0.452, -0.030)]
    for side in (-1, 1):
        plate_on(part, bvh, panel, side, -0.0015, 0.0032, "cream")
        for i in range(3):
            zc = 0.404 - i * 0.020
            slot = []
            for k in range(8):
                a = math.pi * k / 7
                slot.append((zc - 0.010 + 0.0036 * math.cos(a), 0.058 + 0.0036 * math.sin(a)))
            for k in range(8):
                a = math.pi + math.pi * k / 7
                slot.append((zc + 0.0036 * math.cos(a), 0.020 + 0.0036 * math.sin(a)))
            plate_on(part, bvh, slot, side, 0.0, 0.0042, "vent", grid=0.004)
        for z, y in ((0.465, 0.120), (0.465, -0.020), (0.300, 0.095), (0.340, 0.002)):
            bolt_on(part, bvh, (side * 0.6, y, z), (-side, 0, 0))
    for x in (-0.060, 0.060):
        bolt_on(part, bvh, (x, 0.6, 0.455), (0, -1, 0))
    # steel cap on the heel
    part.box((0, 0.040, 0.236), (0.112, 0.034, 0.026), "steel_warm", bevel=0.008)
    # the scoop is built at full size and scaled about the rear face, the collar keeps its size
    pivot = K.B(NOZ_REAR)
    for v in part.bm.verts:
        v.co = pivot + (v.co - pivot) * NOZ_SCALE
    # collar on the neck (hose ferrule on top), six light windows
    MC = K.axis_frame(NOZ_COLLAR, NOZ_AXIS)
    part.lathe(MC, [(0, -0.028), (0.056, -0.028), (0.059, -0.024), (0.059, 0.022), (0, 0.022)], "gunmetal_dark",
               n=36)
    part.ring(MC, 0.056, 0.0645, -0.017, 0.013, "steel_warm", n=40, bevel=0.0018)
    part.ring(MC, 0.056, 0.0630, -0.025, -0.019, "steel_dark", n=40, bevel=0.0010)
    part.ring(MC, 0.056, 0.0630, 0.015, 0.020, "steel_dark", n=40, bevel=0.0010)
    part.ring(MC, 0.047, 0.0580, 0.020, 0.031, "steel", n=36, bevel=0.0015)
    for k in range(6):
        a = 30 + 60 * k
        glow.add(geo_sector(0.0630, 0.0655, a - 13, a + 13, -0.009, 0.005, 5), MC, "glow_cyan", 0.0006)
        rad = math.radians(a + 30)
        bolt(part, MC @ Vector((0.0645 * math.cos(rad), 0.0645 * math.sin(rad), -0.002)),
             MC.to_3x3() @ Vector((math.cos(rad), math.sin(rad), 0)), 0.0034, 0.0022, "steel")


# ------------------------------------------------------------------ hose
HOSE_PITCH = 0.0105
HOSE_RV, HOSE_RC = 0.0445, 0.0515


def hose_path():
    p0 = Vector((0.0, INLET_Y, 0.180))
    p3 = NOZ_COLLAR + NOZ_AXIS * 0.016
    return [p0, p0 + Vector((0, 0, 0.070)), p3 + NOZ_AXIS * 0.062, p3]


def hose(t, parent):
    """Corrugated hose in SEGMENTS parts (a parent chain), split at rib valleys; returns the last part."""
    P = hose_path()
    N = 800
    pts = [bez(P, i / N) for i in range(N + 1)]
    cum = [0.0]
    for i in range(N):
        cum.append(cum[-1] + (pts[i + 1] - pts[i]).length)
    L = cum[-1]

    def at(s):
        s = min(max(s, 0.0), L)
        lo, hi = 0, N
        while hi - lo > 1:
            mid = (lo + hi) // 2
            if cum[mid] <= s:
                lo = mid
            else:
                hi = mid
        u = (lo + (s - cum[lo]) / max(1e-9, cum[hi] - cum[lo])) / N
        return bez(P, u), bez_d(P, u).normalized()

    def radius(s):
        f = 0.5 - 0.5 * math.cos(2 * math.pi * s / HOSE_PITCH)
        return HOSE_RV + (HOSE_RC - HOSE_RV) * f ** 0.8

    ribs = L / HOSE_PITCH
    bounds = [round(ribs * i / SEGMENTS) * HOSE_PITCH for i in range(SEGMENTS)] + [L]
    X = Vector((1, 0, 0))
    n = 24
    prev = parent
    for j in range(SEGMENTS):
        s0, s1 = bounds[j], bounds[j + 1]
        steps = max(2, int(round((s1 - s0) / (HOSE_PITCH / 8))))
        secs = []
        for i in range(steps + 1):
            s = lerp(s0, s1, i / steps)
            c, T = at(s)
            U = X.cross(T).normalized()
            r = radius(s)
            secs.append([c + (X * math.cos(2 * math.pi * k / n) + U * math.sin(2 * math.pi * k / n)) * r
                         for k in range(n)])
        part = t.part(f"Schlauch_{j + 1}", tuple(at(s0)[0]), parent=prev)
        part.add(geo_tube(secs), None, "hose", 0.0)
        prev = part
    return prev


# ------------------------------------------------------------------ canister (separator)
WIN_A = math.degrees(math.asin(WIN_Z / BODY_R))   # half angle of the window opening


def canister(part, glow_head, zyklon):
    MC = K.axis_frame((0, 0, CZ), (0, 1, 0))   # local x = +Z, local y = +X, local z = up
    # bottom bulb, cream and dark rings
    part.lathe(MC, [(0, 0.040), (0.028, 0.040), (0.040, 0.047), (0.054, 0.064), (0.060, 0.080), (0, 0.080)],
               "gunmetal_dark", n=36, bevel=0.001)
    part.lathe(MC, [(0, 0.079), (0.069, 0.079), (0.072, 0.082), (0.072, 0.101), (0.069, 0.104), (0, 0.104)],
               "cream", n=40)
    part.lathe(MC, [(0, 0.103), (0.068, 0.103), (0.069, 0.106), (0.069, 0.113), (0.066, 0.116), (0, 0.116)],
               "gunmetal", n=40)
    # orange body: upright cylinder, closed below and above the window band, open wall at the window (-X = 270)
    ro, ri = BODY_R, BODY_R - WALL
    part.lathe(MC, [(0, 0.115), (ro - 0.003, 0.115), (ro, 0.118), (ro, 0.135), (0, 0.135)], "orange", n=48)
    part.lathe(MC, [(0, 0.245), (ro, 0.245), (ro, 0.262), (ro - 0.003, 0.265), (0, 0.265)], "orange", n=48)
    part.add(geo_sector(ri, ro, -90 + WIN_A, 270 - WIN_A, WIN_Y[0], WIN_Y[1], 40), MC, "orange", 0.0)
    # chamber behind the window: amber liner, floor and ceiling
    part.add(geo_sector(ri - 0.004, ri + 0.0005, -90 + WIN_A - 2, 270 - WIN_A + 2, WIN_Y[0], WIN_Y[1], 40), MC,
             "glass_amber", 0.0)
    part.cyl(MC, ri, WIN_Y[1] - 0.004, WIN_Y[1] - 0.0005, "glass_amber", n=40, bevel=0.0)
    part.cyl(MC, ri, WIN_Y[0] + 0.0005, WIN_Y[0] + 0.004, "glass_amber", n=40, bevel=0.0)
    # square window frames that follow the curve (window on -X, closed hatch on +X), bolted at the corners
    fa = WIN_A + 11
    for c in (270, 90):
        part.add(geo_sector(ro - 0.004, ro + 0.0075, c - fa, c + fa, 0.2450, 0.2630, 16), MC, "orange", 0.0035)
        part.add(geo_sector(ro - 0.004, ro + 0.0075, c - fa, c + fa, 0.1170, 0.1350, 16), MC, "orange", 0.0035)
        for a0, a1 in ((c - fa, c - WIN_A), (c + WIN_A, c + fa)):
            part.add(geo_sector(ro - 0.004, ro + 0.0075, a0, a1, 0.1340, 0.2460, 4), MC, "orange", 0.0035)
        for da in (-1, 1):
            for y in (0.126, 0.254):
                r = math.radians(c + da * (WIN_A + 5.5))
                d = MC.to_3x3() @ Vector((math.cos(r), math.sin(r), 0))
                bolt(part, MC @ Vector(((ro + 0.007) * math.cos(r), (ro + 0.007) * math.sin(r), y)), d, 0.0060,
                     0.0036)
        if c == 270:
            # steel lip around the glass opening
            part.add(geo_sector(ro - 0.006, ro + 0.0025, c - WIN_A, c + WIN_A, WIN_Y[1] - 0.004, WIN_Y[1], 12), MC,
                     "steel_warm", 0.0008)
            part.add(geo_sector(ro - 0.006, ro + 0.0025, c - WIN_A, c + WIN_A, WIN_Y[0], WIN_Y[0] + 0.004, 12), MC,
                     "steel_warm", 0.0008)
            for a0, a1 in ((c - WIN_A, c - WIN_A + 3), (c + WIN_A - 3, c + WIN_A)):
                part.add(geo_sector(ro - 0.006, ro + 0.0025, a0, a1, WIN_Y[0], WIN_Y[1], 1), MC, "steel_warm", 0.0008)
        else:
            part.add(geo_sector(ro - 0.002, ro + 0.003, c - WIN_A, c + WIN_A, WIN_Y[0] + 0.001, WIN_Y[1] - 0.001,
                                12), MC, "cream", 0.0015)
    # top: cream band with bolts, flange, light band with six windows, cap with an orange ring
    part.lathe(MC, [(0, 0.264), (0.071, 0.264), (0.074, 0.267), (0.074, 0.290), (0.071, 0.293), (0, 0.293)],
               "cream", n=40)
    for a in (180, 220, 260, 300, 0):
        r = math.radians(a)
        d = MC.to_3x3() @ Vector((math.cos(r), math.sin(r), 0))
        bolt(part, MC @ Vector((0.074 * math.cos(r), 0.074 * math.sin(r), 0.2785)), d, 0.0048, 0.003, "steel")
    part.lathe(MC, [(0, 0.292), (0.072, 0.292), (0.0745, 0.295), (0.073, 0.302), (0.062, 0.306), (0, 0.306)],
               "gunmetal", n=40)
    part.cyl(MC, 0.0560, 0.305, 0.323, "gunmetal_dark", n=36, bevel=0.0)
    part.ring(MC, 0.050, 0.0585, 0.3045, 0.3080, "steel_warm", n=36, bevel=0.0008)
    part.ring(MC, 0.050, 0.0585, 0.3200, 0.3235, "steel_warm", n=36, bevel=0.0008)
    for k in range(6):
        a = 270 + 60 * k
        glow_head.add(geo_sector(0.0552, 0.0578, a - 19, a + 19, 0.3095, 0.3185, 6), MC, "glow_cyan", 0.0008)
        part.add(geo_sector(0.0552, 0.0582, a + 24, a + 36, 0.3080, 0.3200, 2), MC, "steel_warm", 0.0006)
    part.lathe(MC, [(0, 0.322), (0.054, 0.322), (0.0565, 0.3255), (0.0545, 0.332), (0.047, 0.3365), (0, 0.3365)],
               "gunmetal_dark", n=40, bevel=0.0)
    part.ring(MC, 0.026, 0.0335, 0.3355, 0.3380, "orange", n=36, bevel=0.0006)
    # inlet on the front: dark sleeve, steel bands with light windows, ferrule for the hose
    MI = K.axis_frame((0, INLET_Y, 0), (0, 0, 1))
    part.cyl(MI, 0.054, 0.120, 0.188, "gunmetal_dark", n=36, bevel=0.001)
    part.ring(MI, 0.050, 0.0600, 0.128, 0.146, "steel_warm", n=40, bevel=0.0018)
    part.ring(MI, 0.050, 0.0605, 0.154, 0.186, "steel_warm", n=40, bevel=0.0020)
    part.ring(MI, 0.046, 0.0565, 0.186, 0.194, "steel", n=36, bevel=0.0012)
    part.box((-0.061, INLET_Y - 0.040, 0.137), (0.008, 0.016, 0.012), "steel_dark", bevel=0.002)
    bolt(part, (-0.0645, INLET_Y - 0.040, 0.137), (-1, 0, 0), 0.0035, 0.0025)
    return MC


def zyklon_screw(part, MC):
    """Cream cyclone screw in the chamber: tapering helical flight on a steel shaft."""
    part.cyl(MC, 0.0085, WIN_Y[0] + 0.001, WIN_Y[1] - 0.001, "steel", n=16, bevel=0.0)
    y0, y1 = 0.240, 0.142
    turns = 3.5
    steps = int(turns * 28)
    th = 0.0150
    secs = []
    for i in range(steps + 1):
        f = i / steps
        a = 2 * math.pi * turns * f
        y = lerp(y0, y1, f)
        ro = lerp(0.049, 0.034, f)
        ri = 0.007
        c, s = math.cos(a), math.sin(a)
        secs.append([(ri * c, ri * s, y + th / 2), (ro * c, ro * s, y + th / 2 - 0.0035),
                     (ro * c, ro * s, y - th / 2 + 0.0015), (ri * c, ri * s, y - th / 2)])
    part.add(geo_tube(secs), MC, "cream_light", 0.0032)


# ------------------------------------------------------------------ motor, handles
def motor(part, glow_rear, glow_disp):
    MM = K.axis_frame((0, MY, 0), (0, 0, 1))   # local x = +X, local y = +Y, local z = +Z
    part.lathe(MM, [(0, -0.062), (0.081, -0.062), (0.085, -0.059), (0.085, -0.037), (0.081, -0.034), (0, -0.034)],
               "orange", n=44)
    part.lathe(MM, [(0, -0.076), (0.079, -0.076), (0.079, -0.061), (0, -0.061)], "steel_dark", n=44)
    # fan drum: dark core behind a round cage of cream ribs between two cream rings
    part.cyl(MM, 0.0700, -0.150, -0.077, "vent", n=44, bevel=0.0)
    part.lathe(MM, [(0.060, -0.153), (0.0775, -0.153), (0.0805, -0.150), (0.0805, -0.1385), (0.060, -0.1385)],
               "cream", n=48, closed=True)
    part.lathe(MM, [(0.060, -0.0895), (0.0805, -0.0895), (0.0805, -0.078), (0.0775, -0.075), (0.060, -0.075)],
               "cream", n=48, closed=True)
    for k in range(24):
        a = 360 * k / 24
        part.add(geo_sector(0.066, 0.0800, a - 3.6, a + 3.6, -0.1390, -0.0890, 1), MM, "cream", 0.0016)
    # rear cap with a raised disc, slots, bolts and the cyan ring
    part.lathe(MM, [(0, -0.150), (0.0815, -0.150), (0.0835, -0.155), (0.0835, -0.199), (0.0815, -0.2065),
                    (0.0765, -0.2110), (0.070, -0.2125), (0, -0.2125)], "orange", n=48)
    part.lathe(MM, [(0, -0.2120), (0.045, -0.2120), (0.045, -0.2160), (0.0420, -0.2190), (0, -0.2190)], "orange",
               n=44)
    part.lathe(MM, [(0, -0.2185), (0.0320, -0.2185), (0.0320, -0.2215), (0.0300, -0.2235), (0, -0.2235)],
               "steel_dark", n=40)
    part.lathe(MM, [(0, -0.2230), (0.0195, -0.2230), (0.0195, -0.2245), (0.0175, -0.2255), (0, -0.2255)],
               "steel", n=32)
    glow_rear.ring(MM, 0.0205, 0.0270, -0.2250, -0.2228, "glow_cyan", n=40, bevel=0.0004)
    for c in (0, 90, 180, 270):
        for d in (-21, 0, 21):
            part.add(geo_sector(0.0490, 0.0650, c + d - 8, c + d + 8, -0.2140, -0.2110, 3), MM, "vent", 0.0012)
    for c in (45, 135, 225, 315):
        r = math.radians(c)
        bolt(part, (0.0640 * math.cos(r), MY + 0.0640 * math.sin(r), -0.2122), (0, 0, -1), 0.0074, 0.0042)
    # display on the left (-X) flank, low on the motor
    part.box((-0.071, 0.146, -0.098), (0.030, 0.052, 0.104), "gunmetal_dark", bevel=0.005)
    part.box((-0.0862, 0.146, -0.094), (0.0030, 0.036, 0.074), "screen", bevel=0.0012)
    for i in range(4):
        glow_disp.box((-0.0878, 0.146, -0.077 - i * 0.0115), (0.0026, 0.026, 0.0068), "glow_cyan", bevel=0.0009)
    part.box((-0.0870, 0.146, -0.1405), (0.006, 0.020, 0.010), "steel_dark", bevel=0.002)
    bolt(part, (-0.0865, 0.164, -0.135), (-1, 0, 0), 0.0030, 0.0022)
    # orange tab with a bolt on the strap ring, bolts on the strap
    part.box((-0.0855, 0.172, -0.048), (0.010, 0.028, 0.020), "orange", bevel=0.003)
    bolt(part, (-0.0905, 0.172, -0.048), (-1, 0, 0), 0.0045, 0.003)
    for y in (0.255, 0.128):
        dx = -math.sqrt(max(0.0, 0.085 ** 2 - (y - MY) ** 2))
        bolt(part, (dx, y, -0.048), (dx, y - MY, 0), 0.0045, 0.003)
    # rail under the motor
    part.box((0, 0.104, -0.068), (0.052, 0.022, 0.160), "gunmetal_dark", bevel=0.005)


def carry_handle(part):
    corners = [(0, 0.331, 0.010), (0, 0.331, -0.110), (0, 0.268, -0.118)]
    part.sweep(K.rounded_path(corners, 0.034, 7), K.rounded_rect(0.025, 0.021, 0.007, 3), "orange", caps=True)
    part.box((0, 0.330, 0.012), (0.026, 0.024, 0.026), "orange", bevel=0.006)
    part.box((0, 0.2715, -0.118), (0.036, 0.010, 0.046), "gunmetal_dark", bevel=0.003)


def grip(part):
    MG = K.axis_frame((0, 0, 0), (0, 0, 1))
    part.lathe(MG, [(0, -0.074), (0.021, -0.074), (0.0255, -0.069), (0.0255, 0.063), (0.021, 0.068), (0, 0.068)],
               "rubber", n=32)
    for z in (-0.048, -0.016, 0.016, 0.048):
        part.ring(MG, 0.020, 0.0272, z - 0.007, z + 0.007, "rubber_light", n=32, bevel=0.0025)
    # front fork: two orange plates from the canister bracket down and under the grip end
    for s in (-1, 1):
        corners = [(s * 0.034, 0.092, 0.0985), (s * 0.034, 0.0, 0.0985), (s * 0.034, 0.0, 0.056)]
        part.sweep(K.rounded_path(corners, 0.030, 7), K.rounded_rect(0.030, 0.016, 0.005, 2), "orange", caps=True)
        bolt(part, (s * 0.0425, 0.070, 0.0985), (s, 0, 0), 0.0052, 0.0032)
        bolt(part, (s * 0.0425, -0.001, 0.071), (s, 0, 0), 0.0052, 0.0032)
    MA = K.axis_frame((0, -0.001, 0.071), (1, 0, 0))
    part.cyl(MA, 0.011, -0.034, 0.034, "steel_dark", n=20, bevel=0.0)
    part.box((0, 0.076, 0.096), (0.086, 0.030, 0.034), "gunmetal_dark", bevel=0.006)
    # rear leg: wide orange plate with a dark inset on its back
    part.box((0, 0.044, -0.0850), (0.066, 0.126, 0.028), "orange", bevel=0.008)
    part.box((0, 0.040, -0.0988), (0.042, 0.088, 0.004), "gunmetal_dark", bevel=0.0015)
    for s in (-1, 1):
        for y in (0.078, 0.000):
            bolt(part, (s * 0.033, y, -0.0850), (s, 0, 0), 0.0048, 0.003)


# ------------------------------------------------------------------ build
def build():
    t = K.Tool(NAME, CATEGORY, "Saugruessel (T2) v3: Schaufelduese am Faltenschlauch, Zyklon-Abscheider mit Fenster, "
                               "Pivot = Griff, +Z. Schlauch_1-4 (Kette) schwingen, Duese am Kettenende, Zyklon dreht "
                               "um Y, Glow_* / Anzeige leuchten.")
    body = t.part("Gehaeuse")
    last = hose(t, None)
    duese = t.part("Duese", tuple(NOZ_COLLAR + NOZ_AXIS * 0.016), parent=last)
    glow_noz = t.part("Glow_Duese", tuple(NOZ_COLLAR), parent=duese)
    nozzle(duese, glow_noz)
    glow_inlet = t.part("Glow_Einlass", (0.0, INLET_Y, 0.170))
    glow_head = t.part("Glow_Kopf", (0.0, 0.314, CZ))
    MC = canister(body, glow_head, None)
    for k, a in enumerate((180, 0, 90)):
        MI = K.axis_frame((0, INLET_Y, 0), (0, 0, 1))
        glow_inlet.add(geo_sector(0.0598, 0.0620, a - 32, a + 32, 0.1635, 0.1755, 8), MI, "glow_cyan", 0.0008)
    zyklon = t.part("Zyklon", (0.0, 0.190, CZ))
    zyklon_screw(zyklon, MC)
    glow_rear = t.part("Glow_Heck", (0.0, MY, -0.224))
    glow_disp = t.part("Anzeige", (-0.088, 0.146, -0.094))
    motor(body, glow_rear, glow_disp)
    carry_handle(body)
    grip(body)
    t.build()
    animate(t)
    return t


# ------------------------------------------------------------------ preview take (same motion as the game rig)
IDLE_END, RUN_END, WORK_END, STOP_END = 96, 104, 128, 152


def weight(f):
    if f <= IDLE_END:
        return 0.0
    if f <= RUN_END:
        return ease((f - IDLE_END) / (RUN_END - IDLE_END))
    if f <= WORK_END:
        return 1.0
    return ease(1 - (f - WORK_END) / (STOP_END - WORK_END))


def animate(t):
    """Idle 0-96 (4 s: two sway periods, one slow screw turn), Anlauf 96-104, Betrieb 104-128 (1 s: hose stretched,
    three screw turns, loops), Auslauf 128-152. Evaluates RIG exactly like Player/ToolRig.cs (glow is game-only)."""
    fps = K.FPS
    acc = [0.0] * len(RIG)
    parts = []
    for ch in RIG:
        if ch["part"] not in parts:
            parts.append(ch["part"])
    for f in range(STOP_END + 1):
        if f > 0:
            w0, w1 = weight(f - 1), weight(f)
            for c, ch in enumerate(RIG):
                if ch["kind"] == "spin":
                    r0 = lerp(ch["idle"], ch["work"], w0)
                    r1 = lerp(ch["idle"], ch["work"], w1)
                else:
                    r0 = lerp(ch.get("hz_idle", 0), ch.get("hz_work", 0), w0)
                    r1 = lerp(ch.get("hz_idle", 0), ch.get("hz_work", 0), w1)
                acc[c] += (r0 + r1) / 2 / fps
        w = weight(f)
        turns = {p: [] for p in parts}
        for c, ch in enumerate(RIG):
            if ch["kind"] == "spin":
                turns[ch["part"]].append((ch["axis"], acc[c]))
            elif ch["kind"] == "swing":
                base = lerp(ch["idle"], ch["work"], w)
                pulse = lerp(ch.get("pulse_idle", 0), ch.get("pulse_work", 0), w)
                v = base + pulse * math.sin(2 * math.pi * (acc[c] + ch.get("phase", 0)))
                turns[ch["part"]].append((ch["axis"], v))
        for p, rot in turns.items():
            if rot:
                # werkzeug_kit.B is a mirror: a keyed angle shows as AngleAxis(-angle) in Unity, so the take keys the
                # negated rig angles (same order of rotations as Player/FieldEquipment)
                t.key_turns(p, f, [(axis, -v) for axis, v in rot])
    t.section("Idle", 0, True)
    t.section("Anlauf", IDLE_END, False)
    t.section("Betrieb", RUN_END, True)
    t.section("Auslauf", WORK_END, False)
    t.end(STOP_END)
    t.name_actions("Saugruessel")
