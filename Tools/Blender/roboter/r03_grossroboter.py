"""Giant mining robot (MiningMech): four-legged walking excavator with a bucket wheel on a folding arm.

Style: bucket-wheel excavator and bridge legs of Docs/Art/Referenzen/Referenz_Bergbau.png (light grey armour with triangular
cut-outs, orange joints, graphite frame, cyan and amber light). Unity space, metres, +z = working direction.

Side view (z, y), arm angles are elevations from +z towards +y:
  legs   hip axis (1.30, 1.30) from the centre, hip joint 0.60 m outside, bones 2.00 + 2.50 m, ankle 0.62 m above the sole
  arm    shoulder (0.85, 5.10), boom 4.00 m, stick 3.10 m, head 1.95 m to the wheel centre, wheel radius 1.32 m
Rest pose: boom leans back over the house (135 deg), the stick lies on top of it (3 deg), the wheel hangs above the bow (-45 deg).

The wheel is built for a NEGATIVE turn about x (Unity): the buckets cut upwards at the front and empty over the top.
Besides the hydraulics 0..3 of the arm every leg has its own knee cylinder: Zylinder4..7 / Stange4..7 (leg 0..3).
"""
import math

from mathutils import Matrix, Vector
from mathutils.geometry import tessellate_polygon

import werkzeug_kit as K
from werkzeug_kit import axis_frame, trs

NAME = "MiningMech"
CATEGORY = "Vehicles"
DESCRIPTION = ("Grossroboter: vierbeiniger Schreitbagger mit Schaufelrad, Ursprung am Boden unter dem Rumpf, +Z = Arbeitsrichtung. "
               "Beine 0..3, Drehkranz, Arm0, Arm1, Kopf, Bohrkopf (dreht negativ um x), Zylinder/Stange 0..7.")
SIZE = 9
CHECK = dict(legs=4, arm=True)

LOD = 0            # level under construction, set by build()

# ------------------------------------------------------------------ kinematics
SIGNS = ((-1, 1), (1, 1), (-1, -1), (1, -1))     # front left, front right, rear left, rear right
HIP_AXIS = 1.30                                  # |x| and |z| of the vertical hip axis
HIP_Y = 2.85
HIP_R = 0.60                                     # hip joint outside the hip axis
THIGH, SHIN = 2.00, 2.50
ANKLE_R, ANKLE_Y = 2.60, 0.62                    # ankle, seen from the hip axis

SHOULDER = (0.85, 5.10)                          # (z, y)
BOOM, STICK, HEAD, WHEEL = 4.00, 3.10, 1.95, 1.32
REST = (135.0, 3.0, -45.0)                       # elevations of boom, stick, head in the rest pose
TIP_ANGLE = -15.0                                # cutting point on the wheel, seen from the head axis


def polar(origin, length, degrees):
    a = math.radians(degrees)
    return origin[0] + length * math.cos(a), origin[1] + length * math.sin(a)


def local(origin, degrees, z, y):
    """Point (z, y) of a bone frame in the side view."""
    a = math.radians(degrees)
    return origin[0] + z * math.cos(a) - y * math.sin(a), origin[1] + z * math.sin(a) + y * math.cos(a)


def two_bone(a, b, l0, l1):
    """Elevations of two bones from a to b, joint bent upwards."""
    dz, dy = b[0] - a[0], b[1] - a[1]
    d = min(math.hypot(dz, dy), l0 + l1 - 1e-6)
    first = math.atan2(dy, dz) + math.acos((l0 * l0 + d * d - l1 * l1) / (2 * l0 * d))
    knee = (a[0] + l0 * math.cos(first), a[1] + l0 * math.sin(first))
    return math.degrees(first), math.degrees(math.atan2(b[1] - knee[1], b[0] - knee[0]))


LEG_REST = two_bone((HIP_R, HIP_Y), (ANKLE_R, ANKLE_Y), THIGH, SHIN)
KNEE = polar((HIP_R, HIP_Y), THIGH, LEG_REST[0])
# hydraulic bolts: (frame, (z, y) in that frame) for cylinder and rod; frames 0 = house, 1 = boom, 2 = stick, 3 = head
ARM_RAMS = {0: ((0, (0.85, 4.40)), (1, (1.60, -0.15))), 2: ((1, (1.50, 0.64)), (2, (-0.918, 0.246))),
            3: ((2, (1.30, 0.60)), (3, (-0.10, 0.54)))}
KNEE_RAM = ((0.62, -0.05), (0.82, -0.05))        # on the thigh, on the shin


def arm_frames(angles):
    e = polar(SHOULDER, BOOM, angles[0])
    w = polar(e, STICK, angles[1])
    return ((0.0, 0.0), 0.0), (SHOULDER, angles[0]), (e, angles[1]), (w, angles[2])


def ram_ends(k, angles):
    f = arm_frames(angles)
    (fa, a), (fb, b) = ARM_RAMS[k]
    return local(*f[fa], *a), local(*f[fb], *b)


def arm_pose(angles, slew=0.0, spin=0.0):
    """Preview pose of the whole arm, hydraulics included, from the three elevations."""
    turn = [0.0] + [angles[i] - REST[i] for i in range(3)]
    x = (1, 0, 0)
    out = {"Drehkranz": ((0, 1, 0), slew), "Arm0": (x, -turn[1]), "Arm1": (x, turn[1] - turn[2]), "Kopf": (x, turn[2] - turn[3]),
           "Bohrkopf": (x, spin)}
    for k in (0, 1, 2, 3):
        key = 0 if k == 1 else k
        a0, b0 = ram_ends(key, REST)
        a1, b1 = ram_ends(key, angles)
        t = math.degrees(math.atan2(b1[1] - a1[1], b1[0] - a1[0]) - math.atan2(b0[1] - a0[1], b0[0] - a0[0]))
        out[f"Zylinder{k}"] = (x, -(t - turn[ARM_RAMS[key][0][0]]))
        out[f"Stange{k}"] = (x, -(t - turn[ARM_RAMS[key][1][0]]))
    return out


def reach(tip, head):
    """Elevations (boom, stick, head) that put the cutting point on tip = (z, y)."""
    r = local((0, 0), head, HEAD + WHEEL * math.cos(math.radians(TIP_ANGLE)), WHEEL * math.sin(math.radians(TIP_ANGLE)))
    b, s = two_bone(SHOULDER, (tip[0] - r[0], tip[1] - r[1]), BOOM, STICK)
    return b, s, head


def leg_pose(i, swing=0.0, lift=0.0, out=0.0):
    """Preview pose of one leg: hip swing in degrees, foot lifted and moved outwards, sole level."""
    sx, sz = SIGNS[i]
    n = (sz, 0, -sx)
    a = two_bone((HIP_R, HIP_Y), (ANKLE_R + out, ANKLE_Y + lift), THIGH, SHIN)
    t0, t1 = a[0] - LEG_REST[0], a[1] - LEG_REST[1]

    def bolts(angles):
        knee = polar((HIP_R, HIP_Y), THIGH, angles[0])
        return local((HIP_R, HIP_Y), angles[0], *KNEE_RAM[0]), local(knee, angles[1], *KNEE_RAM[1])
    (p0, q0), (p1, q1) = bolts(LEG_REST), bolts(a)
    t = math.degrees(math.atan2(q1[1] - p1[1], q1[0] - p1[0]) - math.atan2(q0[1] - p0[1], q0[0] - p0[0]))
    return {f"Huefte{i}": ((0, 1, 0), swing), f"Oberschenkel{i}": (n, -t0), f"Unterschenkel{i}": (n, t0 - t1), f"Fuss{i}": (n, t1),
            f"Zylinder{4 + i}": (n, -(t - t0)), f"Stange{4 + i}": (n, -(t - t1))}


WORK = reach((6.2, 0.0), -70.0)
DEEP = reach((5.2, -3.0), -80.0)
POSES = {
    "arbeit": {**arm_pose(WORK, 0.0, -10.0), "Sensorkopf": ((1, 0, 0), 14)},
    "schritt": {**arm_pose((112.0, -12.0, -58.0), 35.0), **leg_pose(0, 16, 0.75), **leg_pose(3, 18, 0.55), **leg_pose(1, -14), **leg_pose(2, -14),
                "Sensorkopf": ((0, 1, 0), -25)},
    "tief": {**arm_pose(DEEP, -20.0), "Klappe": ((1, 0, 0), -88), **leg_pose(0, 0, -1.0), **leg_pose(1, 0, 1.4), "Sensorkopf": ((1, 0, 0), 20)},
}

# ------------------------------------------------------------------ frames
ALONG_X = Matrix.Rotation(math.pi / 2, 4, 'Y')                                              # local z -> x
ALONG_Y = Matrix.Rotation(-math.pi / 2, 4, 'X')                                             # local z -> y
SIDE = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))                     # outline (z, y), extruded along x
PLAN = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))                     # outline (x, z), extruded along y
I4 = Matrix.Identity(4)


def T(x=0.0, y=0.0, z=0.0):
    return Matrix.Translation((x, y, z))


def RX(d):
    return Matrix.Rotation(math.radians(d), 4, 'X')


def RY(d):
    return Matrix.Rotation(math.radians(d), 4, 'Y')


def RZ(d):
    return Matrix.Rotation(math.radians(d), 4, 'Z')


def leg_frame(i):
    """x across the leg plane, y up, z outwards; origin on the ground below the hip axis."""
    sx, sz = SIGNS[i]
    return trs((sx * HIP_AXIS, 0, sz * HIP_AXIS), (0, math.degrees(math.atan2(sx, sz)), 0))


def bone(frame, point, degrees):
    """z along a bone that starts at point = (z, y) with the given elevation, y = its upper side, x across."""
    return frame @ T(0, point[1], point[0]) @ RX(-degrees)


def at(frame, x, y, z):
    return tuple(frame @ Vector((x, y, z)))


# ------------------------------------------------------------------ shapes
def share(n, low=2):
    return max(low, int(round(n * (1.0, 0.5, 0.3)[LOD])))


def arc(cx, cy, r, a0, a1, n=8):
    n = share(n)
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n)))
            for i in range(n + 1)]


def rnd(pts, r, steps=None):
    """Closed outline with rounded corners (chamfers on level 1, sharp on level 2)."""
    steps = (3, 1, 0)[LOD] if steps is None else min(steps, (3, 1, 0)[LOD])
    if steps == 0:
        return list(pts)
    out = []
    for i, c in enumerate(pts):
        a, p, b = Vector(pts[i - 1]), Vector(c), Vector(pts[(i + 1) % len(pts)])
        da, db = a - p, b - p
        rr = min(r, da.length * 0.45, db.length * 0.45)
        s, e = p + da.normalized() * rr, p + db.normalized() * rr
        for k in range(steps + 1):
            t = k / steps
            q = (1 - t) ** 2 * s + 2 * (1 - t) * t * p + t * t * e
            out.append((q.x, q.y))
    return out


def geo_holed(outer, holes, w0, w1):
    """Plate with openings: outline (u, v), holes as further outlines, extruded along w."""
    loops = [list(outer)] + [list(h) for h in holes]
    flat = [p for l in loops for p in l]
    n = len(flat)
    tris = tessellate_polygon([[Vector((u, v, 0)) for u, v in l] for l in loops])
    verts = [(u, v, w0) for u, v in flat] + [(u, v, w1) for u, v in flat]
    faces = [tuple(t) for t in tris] + [tuple(n + i for i in reversed(t)) for t in tris]
    base = 0
    for l in loops:
        m = len(l)
        faces += [(base + i, base + (i + 1) % m, n + base + (i + 1) % m, n + base + i) for i in range(m)]
        base += m
    return verts, faces


def emit(p, geo, M, color, bevel=0.0, angle=45.0, seg=1, keep=False):
    """Adds a shape; levels 1 and 2 have no bevels and lose everything small that is not protected."""
    if LOD and not keep:
        pts = [M @ Vector(v) for v in geo[0]] if M is not None else geo[0]
        if max(max(q[i] for q in pts) - min(q[i] for q in pts) for i in range(3)) < (0.0, 0.26, 0.95)[LOD]:
            return p
    return p.add(geo, M, color, 0.0 if LOD else bevel, angle, seg, keep=True)


def extrude(p, M, outline, w0, w1, color, bevel=0.012, holes=(), keep=False, seg=1):
    w0, w1 = min(w0, w1), max(w0, w1)
    if holes and LOD < 2:
        return emit(p, geo_holed(outline, holes, w0, w1), M, color, bevel, keep=keep)
    return emit(p, K.geo_prism(outline, w0, w1), M, color, bevel, seg=seg, keep=keep)


def side(p, M, outline, x0, x1, color, **kw):
    """Plate drawn in the side view (z, y), thickness along x."""
    return extrude(p, M @ SIDE, outline, x0, x1, color, **kw)


def plan(p, M, outline, y0, y1, color, **kw):
    """Plate drawn from above (x, z), thickness along y."""
    return extrude(p, M @ PLAN, outline, y0, y1, color, **kw)


def loft(p, M, a, z0, b, z1, color, bevel=0.012, keep=False, seg=1):
    """Solid between two outlines (x, y) with the same number of points."""
    n = len(a)
    verts = [(x, y, z0) for x, y in a] + [(x, y, z1) for x, y in b]
    faces = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    return emit(p, (verts, faces), M, color, bevel, 25, seg, keep)


def box(p, M, pos, size, color, bevel=0.012, rot=(0, 0, 0), keep=False, seg=1):
    return emit(p, K.geo_box(), M @ trs(pos, rot, size), color, min(bevel, min(size) * 0.3), seg=seg, keep=keep)


def span(p, M, x, y, z, color, bevel=0.012, **kw):
    """Box from three (low, high) pairs."""
    return box(p, M, ((x[0] + x[1]) / 2, (y[0] + y[1]) / 2, (z[0] + z[1]) / 2),
               (abs(x[1] - x[0]), abs(y[1] - y[0]), abs(z[1] - z[0])), color, bevel, **kw)


def cyl(p, M, r, z0, z1, color, n=24, r1=None, bevel=0.0, keep=False, seg=1):
    z0, z1 = (z0, z1) if z0 < z1 else (z1, z0)
    r1 = r if r1 is None else r1
    return emit(p, K.geo_lathe_z([(r, z0), (r1, z1)], p._n(n)), M, color, bevel, seg=seg, keep=keep)


def xcyl(p, M, y, z, r, x0, x1, color, n=24, **kw):
    return cyl(p, M @ T(0, y, z) @ ALONG_X, r, x0, x1, color, n, **kw)


def ycyl(p, M, x, z, r, y0, y1, color, n=24, **kw):
    return cyl(p, M @ T(x, 0, z) @ ALONG_Y, r, y0, y1, color, n, **kw)


def tube(p, M, a, b, r, color, n=8, keep=False):
    a, b = M @ Vector(a), M @ Vector(b)
    return cyl(p, axis_frame(a, b - a), r, 0, (b - a).length, color, n, keep=keep)


def bar(p, M, a, b, w, h, color, bevel=0.01, keep=False):
    """Rectangular bar from a to b: w along x, h square to both."""
    a, b = Vector(a), Vector(b)
    z = (b - a).normalized()
    ref = Vector((1, 0, 0)) if abs(z.x) < 0.9 else Vector((0, 0, 1))
    y = z.cross(ref).normalized()
    x = y.cross(z)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = (a + b) / 2
    return box(p, M @ m, (0, 0, 0), (w, h, (b - a).length), color, bevel, keep=keep)


def bolt(p, M, pos, axis, r, color="iron"):
    """Tapered hexagon head without a bottom face (16 triangles), level 0 only."""
    if LOD:
        return
    m = axis_frame(M @ Vector(pos), M.to_3x3() @ Vector(axis))
    ring = [(math.cos(math.radians(60 * i)), math.sin(math.radians(60 * i))) for i in range(6)]
    verts = [(x * r, y * r, 0) for x, y in ring] + [(x * r * 0.8, y * r * 0.8, r * 0.75) for x, y in ring]
    p.add((verts, [tuple(range(6, 12))] + [(i, (i + 1) % 6, 6 + (i + 1) % 6, 6 + i) for i in range(6)]), m, color)


def bolt_ring(p, M, centre, axis, ring, count, r, color="iron", phase=0.0):
    if LOD:
        return
    m = axis_frame(Vector(centre), Vector(axis))
    for i in range(count):
        a = phase + 2 * math.pi * i / count
        bolt(p, M, m @ Vector((math.cos(a) * ring, math.sin(a) * ring, 0)), axis, r, color)


def cap(p, M, y, z, x, s, r, bolts=8, thick=0.06, color="safety"):
    """Joint cover on one flank (s = -1 / +1) that starts at |x|: orange disc, graphite cover, iron pin, bolts."""
    xcyl(p, M, y, z, r, s * x, s * (x + thick), color, 28, bevel=0.015, keep=LOD < 2 or r > 0.36)
    if LOD == 2:
        return
    xcyl(p, M, y, z, r * 0.66, s * (x + thick), s * (x + thick * 1.8), "graphite", 24, bevel=0.012)
    xcyl(p, M, y, z, r * 0.27, s * (x + thick * 1.8), s * (x + thick * 2.5), "iron", 12)
    bolt_ring(p, M, (s * (x + thick), y, z), (s, 0, 0), r * 0.83, bolts, r * 0.075)


def glow(p, M, pos, size, color="glow_cyan", rot=(0, 0, 0), rim="graphite_dark", keep=False):
    """Light strip in a dark rim; the thin local axis is z."""
    if rim and LOD == 0:
        box(p, M, pos, (size[0] + 0.05, size[1] + 0.05, size[2] * 0.7), rim, 0.006, rot)
    box(p, M, pos, size, color, 0, rot, keep=keep or LOD == 1)


def spot(p, M, r, color="glow_amber", depth=0.12):
    """Work light looking along local z: housing, orange rim, glowing lens."""
    cyl(p, M, r * 1.15, -depth, 0, "graphite", 16, bevel=0.008)
    p.add(K.geo_ring_z(r * 0.86, r * 1.2, 0, r * 0.22, p._n(16)), M, "safety")
    cyl(p, M, r * 0.88, 0, r * 0.12, color, 16, keep=LOD == 1)


def hazard(p, M, w, h, t, count):
    """Dark plate with slanted yellow stripes in the local x-y plane, z outwards."""
    box(p, M, (0, 0, 0), (w, h, t), "graphite_dark" if LOD < 2 else "hazard", 0, keep=LOD == 1)
    if LOD == 2:
        return
    count = count if LOD == 0 else max(2, count // 2)
    step = (w - h) / count
    for i in range(count):
        x = -w / 2 + step * (i + 0.25)
        e = h * 0.46
        p.add(K.geo_prism([(x, -e), (x + step * 0.5, -e), (x + step * 0.5 + h * 0.92, e), (x + h * 0.92, e)], 0, t / 2 + 0.006), M, "hazard", keep=LOD == 1)


def grille(p, M, w, h, slats, frame="graphite", slat="hull_dark", depth=0.07):
    """Louvred opening in the local x-y plane, z outwards."""
    box(p, M, (0, 0, 0.005), (w, h, 0.02), "vent", 0, keep=LOD < 2)
    if LOD == 2:
        return
    f = 0.05
    for s in (-1, 1):
        box(p, M, (s * (w / 2 + f / 2), 0, depth / 2), (f, h + 2 * f, depth), frame, 0.01)
        box(p, M, (0, s * (h / 2 + f / 2), depth / 2), (w, f, depth), frame, 0.01)
    n = slats if LOD == 0 else max(2, slats // 2)
    for i in range(n):
        box(p, M, (0, -h / 2 + h * (i + 0.5) / n, depth * 0.5), (w, 0.016, h / n * 0.72), slat, 0, (38, 0, 0), keep=LOD == 1)


def railing(p, M, points, height=1.0, spacing=0.8, color="safety"):
    """Railing along floor points: square posts, hand rail, knee rail, toe board."""
    pts = [Vector(q) for q in points]
    up = Vector((0, height, 0))
    for a, b in zip(pts, pts[1:]):
        count = max(1, round((b - a).length / spacing))
        if LOD == 2:
            count = 1
        for i in range(count):
            q = a.lerp(b, i / count)
            bar(p, M, q, q + up, 0.045, 0.045, color, 0)
        if LOD == 2:
            bar(p, M, a + up, b + up, 0.06, 0.06, color, 0, keep=True)
            continue
        if LOD == 1:
            bar(p, M, a + up, b + up, 0.05, 0.05, color, 0)
            bar(p, M, a + up * 0.55, b + up * 0.55, 0.035, 0.035, color, 0)
            continue
        tube(p, M, a + up, b + up, 0.028, color, 8)
        tube(p, M, a + up * 0.55, b + up * 0.55, 0.02, color, 6)
        bar(p, M, a + Vector((0, 0.06, 0)), b + Vector((0, 0.06, 0)), 0.02, 0.12, "safety_dark", 0)
    bar(p, M, pts[-1], pts[-1] + up, 0.045, 0.045, color, 0)


def ladder(p, M, foot, top, across, width=0.42, color="safety", rungs="iron"):
    """Ladder between two points, rungs every 0.3 m along `across`."""
    a, b, w = Vector(foot), Vector(top), Vector(across).normalized() * width / 2
    for s in (-1, 1):
        bar(p, M, a + w * s, b + w * s, 0.05, 0.05, color, 0)
    if LOD == 2:
        return
    n = int((b - a).length / (0.3 if LOD == 0 else 0.6))
    for i in range(n):
        q = a.lerp(b, (i + 0.5) / n)
        tube(p, M, q - w, q + w, 0.018, rungs, 6)


def hose(p, M, points, r, color="hose", bend=0.15):
    if LOD == 2:
        return
    pts = K.rounded_path([tuple(M @ Vector(q)) for q in points], bend, 4 if LOD == 0 else 1)
    p.add(K.geo_sweep(pts, K.circle(r, 8 if LOD == 0 else 5)), None, color)


def ram(r, k, owner, partner, a, b, barrel, rod, radius, across):
    """Hydraulic cylinder k: Zylinder{k} on `owner` with its bolt at a, Stange{k} on `partner` with its bolt at b."""
    a, b, across = Vector(a), Vector(b), Vector(across)
    d = b - a
    c = r.part(f"Zylinder{k}", tuple(a), owner)
    m = axis_frame(a, d)
    cyl(c, axis_frame(a - across * radius * 1.05, across), radius * 1.05, 0, radius * 2.1, "iron", 14, bevel=0.008)
    cyl(c, m, radius, radius * 0.6, barrel, "graphite", 20, bevel=0.01, keep=True)
    cyl(c, m, radius * 1.16, barrel - radius * 1.1, barrel, "safety", 20, bevel=0.01)
    cyl(c, m, radius * 1.12, radius * 0.9, radius * 1.7, "graphite_dark", 20, bevel=0.01)
    if LOD == 0:
        for s in (-1, 1):
            tube(c, I4, a + d.normalized() * radius * 1.4 + across * s * radius * 1.12, a + d.normalized() * (barrel - radius * 0.8) + across * s * radius * 1.12,
                 radius * 0.14, "hull_dark", 6)
    s = r.part(f"Stange{k}", tuple(b), partner)
    cyl(s, axis_frame(b, -d), radius * 0.56, 0, rod, "chrome", 16, keep=LOD < 2)
    cyl(s, axis_frame(b - across * radius * 0.95, across), radius * 0.95, 0, radius * 1.9, "iron", 14, bevel=0.008)


# ------------------------------------------------------------------ legs
def hip(p, F):
    """Huefte: vertical turret in the body's corner pocket, neck and orange hip drum."""
    ycyl(p, F, 0, 0, 0.40, 2.37, 3.46, "graphite", 28, keep=True)
    for y0, y1 in ((2.40, 2.58), (3.24, 3.42)):
        ycyl(p, F, 0, 0, 0.455, y0, y1, "safety", 28, bevel=0.02)
    if LOD == 0:
        for k in range(10):
            m = F @ T(0, 2.91, 0) @ RY(95 + k * 19)
            box(p, m, (0, 0, 0.405), (0.06, 0.56, 0.05), "graphite_dark", 0.01)
    side(p, F, [(0.05, 2.46), (0.45, 2.42), (0.62, 2.55), (0.62, 3.15), (0.45, 3.28), (0.05, 3.24)], -0.36, 0.36, "graphite", bevel=0.03, keep=True)
    # drum with a centre groove
    xcyl(p, F, HIP_Y, HIP_R, 0.42, -0.10, 0.10, "graphite_dark", 28)
    for s in (-1, 1):
        xcyl(p, F, HIP_Y, HIP_R, 0.50, s * 0.09, s * 0.43, "safety", 32, bevel=0.03, keep=True)
        if LOD == 0:
            xcyl(p, F, HIP_Y, HIP_R, 0.508, s * 0.22, s * 0.28, "safety_dark", 32)


def thigh_plate():
    n = 12 if LOD < 2 else 10
    return arc(0, 0, 0.45, 85, 265, n) + [(0.55, -0.43), (1.35, -0.40)] + arc(THIGH, 0, 0.47, -95, 95, n) + [(1.38, 0.43), (0.52, 0.47)]


def thigh(p, M):
    """Oberschenkel: two armour cheeks with triangular openings around an inner beam; carries both joint covers."""
    holes = [rnd(h, 0.05) for h in ([(0.56, 0.19), (0.56, -0.31), (0.95, -0.30)], [(0.68, 0.33), (1.36, 0.31), (1.03, -0.17)],
                                    [(1.12, -0.29), (1.42, -0.28), (1.42, 0.17)])]
    for s in (-1, 1):
        side(p, M, thigh_plate(), s * 0.45, s * 0.57, "hull", bevel=0.016, holes=holes, keep=True)
        cap(p, M, 0, 0, 0.57, s, 0.40)
        cap(p, M, 0, THIGH, 0.57, s, 0.43, 10)
        # lower chord
        span(p, M, (s * 0.40, s * 0.60), (-0.46, -0.39), (0.62, 1.32), "hull_dark", 0.012)
    span(p, M, (-0.34, 0.34), (0.13, 0.40), (0.50, 1.42), "graphite", 0.02, keep=True)
    for z in (0.56, 1.36):
        span(p, M, (-0.45, 0.45), (0.16, 0.34), (z - 0.05, z + 0.05), "graphite_dark", 0.01)
    # clevis of the knee cylinder
    for s in (-1, 1):
        side(p, M, [(0.46, 0.14), (0.46, -0.10), (0.56, -0.17), (0.70, -0.17), (0.80, -0.08), (0.86, 0.14)], s * 0.14, s * 0.20, "graphite_dark", bevel=0.01)
    xcyl(p, M, -0.05, 0.62, 0.06, -0.45, 0.45, "iron", 12)
    # armour roof in three pieces, the middle one orange
    roof = [(-0.61, 0.36), (-0.61, 0.48), (-0.43, 0.61), (0.43, 0.61), (0.61, 0.48), (0.61, 0.36)]
    for z0, z1, c, k in ((0.63, 0.97, "hull", 1.0), (0.995, 1.12, "safety", 1.04), (1.145, 1.50, "hull", 1.0)):
        extrude(p, M, [(x * k, y + (k - 1) * 0.5) for x, y in roof], z0, z1, c, bevel=0.018, keep=True)
    for s in (-1, 1):
        glow(p, M @ T(0, 0, 1.31) @ RX(-90), (s * 0.22, 0, 0.612), (0.22, 0.05, 0.02))
        bolt(p, M, (s * 0.34, 0.61, 0.68), (0, 1, 0), 0.028)
        bolt(p, M, (s * 0.34, 0.61, 0.92), (0, 1, 0), 0.028)
    side(p, M, [(0.66, 0.60), (0.70, 0.67), (0.87, 0.67), (0.93, 0.60)], -0.22, 0.22, "graphite", bevel=0.012)
    hose(p, M, [(0.28, 0.30, 0.30), (0.37, 0.08, 0.55), (0.38, 0.02, 1.0), (0.37, 0.10, 1.40), (0.20, 0.20, 1.44)], 0.032)
    hose(p, M, [(-0.28, 0.30, 0.30), (-0.37, 0.02, 0.55), (-0.38, -0.05, 1.0), (-0.37, 0.08, 1.40), (-0.20, 0.20, 1.44)], 0.032)


def shin(p, M):
    """Unterschenkel: huge orange knee drum, armoured housing, chrome piston, ankle block. +y = outer side."""
    xcyl(p, M, 0, 0, 0.30, -0.16, 0.16, "graphite_dark", 24)
    for s in (-1, 1):
        xcyl(p, M, 0, 0, 0.55, s * 0.145, s * 0.43, "safety", 36, bevel=0.035, keep=True)
        if LOD == 0:
            xcyl(p, M, 0, 0, 0.558, s * 0.24, s * 0.31, "safety_dark", 36)
    outline = [(0.10, 0.40), (0.62, 0.44), (1.36, 0.40), (1.62, 0.28), (1.62, -0.26), (1.36, -0.35), (0.55, -0.40), (0.10, -0.36)]
    holes = [rnd(h, 0.05) for h in ([(0.70, 0.02), (0.98, -0.28), (0.68, -0.29)], [(0.80, 0.10), (1.12, -0.24), (1.36, 0.16)],
                                    [(1.22, -0.25), (1.50, -0.20), (1.50, 0.12)])]
    for s in (-1, 1):
        side(p, M, outline, s * 0.31, s * 0.43, "hull", bevel=0.016, holes=holes, keep=True)
        side(p, M, rnd([(0.50, 0.40), (1.40, 0.40), (1.40, 0.22), (0.50, 0.26)], 0.03), s * 0.43, s * 0.47, "hull_dark", bevel=0.01)
        bolt(p, M, (s * 0.43, -0.34, 1.10), (s, 0, 0), 0.026)
        bolt(p, M, (s * 0.43, -0.22, 1.56), (s, 0, 0), 0.026)
    span(p, M, (-0.31, 0.31), (0.10, 0.40), (0.50, 1.58), "graphite", 0.02, keep=True)
    xcyl(p, M, -0.05, 0.82, 0.06, -0.31, 0.31, "iron", 12)

    def shell(k, y):
        out = [(-0.60 * k, 0.06), (-0.60 * k, 0.36 + y), (-0.37 * k, 0.60 + y), (0.37 * k, 0.60 + y), (0.60 * k, 0.36 + y), (0.60 * k, 0.06)]
        return out if LOD == 2 else out + [
                (0.50 * k, 0.06), (0.50 * k, 0.32 + y), (0.31 * k, 0.48 + y), (-0.31 * k, 0.48 + y), (-0.50 * k, 0.32 + y), (-0.50 * k, 0.06)]
    # shin guard: two bent shells below an orange brow
    loft(p, M, shell(1.0, 0.02), 0.64, shell(1.05, 0.04), 0.80, "safety", 0.016, keep=True)
    if LOD == 2:
        loft(p, M, shell(1.03, 0.03), 0.80, shell(0.76, -0.08), 1.80, "hull", keep=True)
    else:
        loft(p, M, shell(1.03, 0.03), 0.825, shell(0.94, 0.0), 1.32, "hull", 0.016, keep=True)
        loft(p, M, shell(0.94, 0.0), 1.345, shell(0.76, -0.08), 1.80, "hull", 0.016, keep=True)
    span(p, M, (-0.14, 0.14), (0.58, 0.66), (0.90, 1.22), "graphite", 0.02)
    glow(p, M @ T(0, 0.665, 1.06) @ RX(-90), (0, 0, 0), (0.07, 0.24, 0.02), rim=None)
    for s in (-1, 1):
        bolt(p, M, (s * 0.27, 0.60, 0.90), (0, 1, 0), 0.026)
        bolt(p, M, (s * 0.25, 0.60, 1.26), (0, 1, 0), 0.026)
    # suspension: sleeve, gland, chrome piston, two guide rods
    cyl(p, M, 0.35, 1.36, 1.78, "graphite", 24 if LOD < 2 else 20, bevel=0.015, keep=True)
    cyl(p, M, 0.395, 1.70, 1.84, "safety", 28, bevel=0.02, keep=LOD == 1)
    cyl(p, M, 0.27, 1.76, 2.16, "chrome", 28 if LOD < 2 else 20, keep=True)
    for s in (-1, 1):
        cyl(p, M @ T(s * 0.45, 0, 0), 0.095, 1.60, 1.84, "graphite", 14, bevel=0.01)
        tube(p, M, (s * 0.45, 0, 1.80), (s * 0.45, 0, 2.16), 0.058, "chrome", 12)
    # ankle block with the tongue of the foot joint
    side(p, M, rnd([(2.04, 0.36), (2.04, -0.34), (2.28, -0.36), (2.44, -0.20), (2.44, 0.22), (2.28, 0.39)], 0.03), -0.54, 0.54, "hull", bevel=0.018, keep=True)
    span(p, M, (-0.56, 0.56), (-0.14, 0.16), (2.11, 2.25), "graphite", 0.012)
    span(p, M, (-0.30, 0.30), (0.36, 0.41), (2.10, 2.24), "safety", 0.012)
    xcyl(p, M, 0, SHIN, 0.31, -0.33, 0.33, "safety", 28 if LOD < 2 else 20, bevel=0.02, keep=True)


def octagon(r):
    return [(r * math.cos(math.radians(22.5 + 45 * i)) / math.cos(math.radians(22.5)), r * math.sin(math.radians(22.5 + 45 * i)) / math.cos(math.radians(22.5)))
            for i in range(8)]


def foot(p, F):
    """Fuss: yoke around the ankle, armoured pad with grousers, four hinged toes with claws. F = leg frame moved to the ankle."""
    up = ALONG_Y
    for s in (-1, 1):
        side(p, F, arc(0, ANKLE_Y, 0.31, 10, 170, 8 if LOD < 2 else 6) + [(-0.46, 0.40), (-0.46, 0.32), (0.46, 0.32), (0.46, 0.40)], s * 0.35, s * 0.49, "hull", bevel=0.016, keep=True)
        cap(p, F, ANKLE_Y, 0, 0.49, s, 0.25, 6, 0.045)
        for k in (-1, 1):
            tube(p, F, (s * 0.60, 0.38, k * 0.34), (s * 0.50, 0.57, k * 0.18), 0.042, "chrome", 8)
    if LOD < 2:
        ycyl(p, F, 0, 0, 0.58, 0.28, 0.37, "graphite", 28, bevel=0.015)
    loft(p, F @ up, octagon(0.79), 0.12, octagon(0.60), 0.30, "hull", 0.02, keep=True)
    if LOD < 2:
        loft(p, F @ up, octagon(0.74), 0.05, octagon(0.83), 0.125, "graphite", 0.012, keep=True)
    for k in range(4):
        m = F @ RY(45 + 90 * k)
        box(p, m, (0, 0.225, 0.715), (0.34, 0.02, 0.10), "graphite", 0, (-46, 0, 0))
        for x in (-0.23, 0.23):
            bolt(p, m, (x, 0.22, 0.71), (0, 0.7, 0.7), 0.024)
    for z in (-0.48, -0.16, 0.16, 0.48):
        span(p, F, (-0.52, 0.52), (0, 0.07), (z - 0.05, z + 0.05), "iron", 0)
    for k in range(4):
        m = F @ RY(90 * k)
        if LOD == 2:
            side(p, m, [(0.74, 0.02), (0.74, 0.34), (0.94, 0.32), (1.14, 0.0)], -0.18, 0.18, "hull", bevel=0, keep=True)
            continue
        xcyl(p, m, 0.21, 0.79, 0.14, -0.22, 0.22, "safety", 16, bevel=0.015, keep=LOD == 1)
        for s in (-1, 1):
            side(p, m, [(0.56, 0.10), (0.56, 0.28), (0.78, 0.36), (0.89, 0.30), (0.89, 0.10)], s * 0.22, s * 0.30, "graphite", bevel=0.01)
        side(p, m, [(0.78, 0.09), (0.78, 0.34), (0.93, 0.33), (1.05, 0.22), (1.05, 0.06)], -0.19, 0.19, "hull", bevel=0.016, keep=True)
        for s in (-1, 1):
            side(p, m, [(0.95, 0.06), (0.97, 0.26), (1.08, 0.21), (1.15, 0.0), (1.07, 0.0)], s * 0.04, s * 0.18, "tooth", bevel=0.008, keep=True)


def leg(r, i):
    F = leg_frame(i)
    side_axis = F.to_3x3() @ Vector((1, 0, 0))
    h = r.part(f"Huefte{i}", at(F, 0, HIP_Y, 0), "Rumpf")
    hip(h, F)
    t = r.part(f"Oberschenkel{i}", at(F, 0, HIP_Y, HIP_R), h)
    thigh(t, bone(F, (HIP_R, HIP_Y), LEG_REST[0]))
    s = r.part(f"Unterschenkel{i}", at(F, 0, KNEE[1], KNEE[0]), t)
    shin(s, bone(F, KNEE, LEG_REST[1]))
    f = r.part(f"Fuss{i}", at(F, 0, ANKLE_Y, ANKLE_R), s)
    foot(f, F @ T(0, 0, ANKLE_R))
    a = local((HIP_R, HIP_Y), LEG_REST[0], *KNEE_RAM[0])
    b = local(KNEE, LEG_REST[1], *KNEE_RAM[1])
    ram(r, 4 + i, t, s, at(F, 0, a[1], a[0]), at(F, 0, b[1], b[0]), 1.0, 1.13, 0.115, side_axis)


# ------------------------------------------------------------------ body
def quadrants(points):
    """Repeats the outline points (x, z) of the first quadrant around the centre."""
    out = []
    for k in range(4):
        for x, z in points:
            for _ in range(k):
                x, z = -z, x
            out.append((x, z))
    return out


def body(r):
    p = r.part("Rumpf")
    core = quadrants([(1.60, 0.72), (1.02, 0.72), (0.72, 1.02), (0.72, 1.60)])
    plan(p, I4, core, 2.36, 3.48, "graphite", bevel=0.02, keep=True)
    lobes = quadrants([(1.72, 0.80)] + arc(HIP_AXIS, HIP_AXIS, 0.52, -36, 126, 12) + [(0.80, 1.72)])
    plan(p, I4, lobes, 3.48, 3.62, "hull", bevel=0.02, keep=True)
    plan(p, I4, lobes, 2.22, 2.36, "hull_shade", bevel=0.02, keep=True)
    inner = quadrants([(1.55, 0.70), (0.70, 1.55)])
    plan(p, I4, inner, 3.60, 3.66, "graphite", bevel=0.01)
    for sx, sz in SIGNS:
        F = T(sx * HIP_AXIS, 0, sz * HIP_AXIS)
        ycyl(p, F, 0, 0, 0.38, 3.62, 3.69, "safety", 28, bevel=0.015)
        ycyl(p, F, 0, 0, 0.24, 3.69, 3.74, "graphite", 20, bevel=0.01)
        bolt_ring(p, F, (0, 3.69, 0), (0, 1, 0), 0.31, 8, 0.028)
        ycyl(p, F, 0, 0, 0.36, 2.15, 2.22, "safety", 24, bevel=0.015)
        ycyl(p, F, 0, 0, 0.20, 2.10, 2.15, "graphite", 16)
        bolt_ring(p, F, (0, 2.15, 0), (0, -1, 0), 0.28, 8, 0.025)
        # pipes in the pocket behind the turret
        m = trs((0, 0, 0), (0, math.degrees(math.atan2(sx, sz)), 0))
        for x in ((-0.16, -0.05, 0.06, 0.17), (-0.12, 0.12), ())[LOD]:
            tube(p, m, (x, 2.40, 1.27), (x, 3.46, 1.27), 0.035, "hull_dark" if abs(x) > 0.1 else "safety_dark", 8)
    body_bow(p)
    body_flank(p, -1)
    body_flank(p, 1)
    body_belly(p)
    body_hopper(r, p)
    # lower half of the slewing ring with its gear rim
    ycyl(p, I4, 0, 0, 1.34, 3.64, 3.75, "graphite", 48, bevel=0.015, keep=True)
    ycyl(p, I4, 0, 0, 1.22, 3.75, 3.87, "iron", 40 if LOD < 2 else 24)
    if LOD == 0:
        for k in range(44):
            box(p, RY(k * 360 / 44), (0, 3.805, 1.235), (0.085, 0.10, 0.07), "iron", 0)
        bolt_ring(p, I4, (0, 3.75, 0), (0, 1, 0), 1.29, 32, 0.022)


def body_bow(p):
    """Front face: radiator, head lights, armour, bumper with hazard stripes."""
    grille(p, T(0, 3.07, 1.60), 0.58, 0.56, 7, "hull_dark")
    for s in (-1, 1):
        face = rnd([(s * 0.37, 2.74), (s * 0.37, 3.40), (s * 0.62, 3.40), (s * 0.72, 3.28), (s * 0.72, 2.74)], 0.03)
        extrude(p, I4, face, 1.58, 1.71, "hull", bevel=0.014, keep=True)
        spot(p, T(s * 0.545, 3.21, 1.80), 0.115)
        box(p, I4, (s * 0.545, 3.03, 1.74), (0.20, 0.06, 0.10), "graphite", 0.01)
        glow(p, I4, (s * 0.545, 2.86, 1.71), (0.22, 0.05, 0.03))
        # tow hooks
        side(p, I4, arc(1.97, 2.44, 0.11, -100, 100, 8) + [(1.82, 2.55), (1.82, 2.33)], s * 0.44 - 0.05, s * 0.44 + 0.05, "safety", bevel=0.012,
             holes=[arc(1.97, 2.44, 0.05, 0, 330, 9)])
    side(p, I4, [(1.55, 2.38), (1.55, 2.70), (1.74, 2.70), (1.86, 2.60), (1.86, 2.40), (1.80, 2.34)], -0.68, 0.68, "graphite", bevel=0.02, keep=True)
    hazard(p, T(0, 2.50, 1.865), 1.28, 0.15, 0.02, 8)
    glow(p, I4, (0, 3.55, 1.722), (0.9, 0.045, 0.03), keep=True)
    for x in (-0.54, -0.18, 0.18, 0.54):
        bolt(p, I4, (x, 2.66, 1.80), (0, 0.6, 0.8), 0.028)


def body_flank(p, s):
    """Side face with service door and the catwalk a person can stand on; ladder on the left."""
    M = RY(90 * s)          # local z = outwards; local x = -s * world z
    door = rnd([(-0.34, 2.50), (-0.34, 3.36), (0.34, 3.36), (0.34, 2.50)], 0.06)
    extrude(p, M, door, 1.58, 1.665, "hull", bevel=0.012, keep=True)
    extrude(p, M, rnd([(-0.26, 2.60), (-0.26, 3.02), (0.26, 3.02), (0.26, 2.60)], 0.05), 1.66, 1.685, "hull_shade", bevel=0.006)
    grille(p, M @ T(0, 3.19, 1.665), 0.42, 0.18, 4, "hull_dark", depth=0.035)
    tube(p, M, (0.20, 2.82, 1.73), (0.29, 2.82, 1.73), 0.02, "safety", 6)
    tube(p, M, (0.29, 2.72, 1.73), (0.29, 2.96, 1.73), 0.02, "safety", 6)
    for y in (2.70, 3.16):
        tube(p, M, (-0.36, y - 0.06, 1.66), (-0.36, y + 0.06, 1.66), 0.035, "iron", 8)
    for k in (-1, 1):
        plate = rnd([(k * 0.40, 2.46), (k * 0.40, 3.42), (k * 0.72, 3.42), (k * 0.72, 2.46)], 0.03)
        extrude(p, M, plate, 1.58, 1.69, "hull", bevel=0.014, keep=True)
        glow(p, M, (k * 0.56, 3.10, 1.69), (0.05, 0.40, 0.03))
        for y in (2.54, 3.35):
            bolt(p, M, (k * 0.56, y, 1.69), (0, 0, 1), 0.026)
    hazard(p, M @ T(0, 3.55, 1.722), 0.9, 0.09, 0.02, 7)
    # catwalk with brackets
    span(p, M, (-0.70, 0.70), (2.34, 2.40), (1.60, 2.28), "graphite", 0.01, keep=True)
    span(p, M, (-0.72, 0.72), (2.31, 2.43), (2.27, 2.32), "safety", 0.01)
    if LOD == 0:
        for i in range(11):
            box(p, M, (-0.6 + i * 0.12, 2.405, 1.98), (0.035, 0.02, 0.54), "hull_dark", 0)
    for k in (-1, 1):
        side(p, M, [(1.70, 2.30), (2.24, 2.34), (2.24, 2.26), (1.78, 2.10), (1.70, 2.12)], k * 0.58 - 0.03, k * 0.58 + 0.03, "graphite", bevel=0.008)
    if s < 0:
        railing(p, M, [(-0.69, 2.42, 1.80), (-0.69, 2.42, 2.26), (0.10, 2.42, 2.26)], 1.0, 0.8)
        railing(p, M, [(0.69, 2.42, 2.26), (0.69, 2.42, 1.80)], 1.0, 0.8)
        ladder(p, M, (0.40, 0.85, 2.36), (0.40, 3.38, 2.36), (1, 0, 0), 0.44)
        for x in (0.18, 0.62):
            bar(p, M, (x, 2.37, 2.26), (x, 2.37, 2.36), 0.05, 0.05, "graphite", 0)
    else:
        railing(p, M, [(-0.69, 2.42, 1.80), (-0.69, 2.42, 2.26), (0.69, 2.42, 2.26), (0.69, 2.42, 1.80)], 1.0, 0.7)
        span(p, M, (0.36, 0.64), (2.42, 2.86), (1.76, 2.04), "safety", 0.02)
        span(p, M, (0.34, 0.66), (2.84, 2.90), (1.74, 2.06), "graphite", 0.015)


def body_belly(p):
    """Underside: a person walking below sees the rotary joint, work lights, a hatch and pipes."""
    ycyl(p, I4, 0, 0, 0.62, 2.10, 2.23, "graphite", 36, bevel=0.02, keep=True)
    if LOD < 2:
        emit(p, K.geo_ring_z(0.43, 0.50, 2.07, 2.11, p._n(32)), ALONG_Y, "glow_cyan", keep=True)
    ycyl(p, I4, 0, 0, 0.36, 2.02, 2.11, "hull", 28, bevel=0.02)
    ycyl(p, I4, 0, 0, 0.16, 1.96, 2.03, "iron", 16)
    bolt_ring(p, I4, (0, 2.10, 0), (0, -1, 0), 0.56, 16, 0.024)
    bolt_ring(p, I4, (0, 2.02, 0), (0, -1, 0), 0.26, 8, 0.024)
    for k in range(4):
        m = RY(45 + 90 * k)
        span(p, m, (-0.10, 0.10), (2.14, 2.23), (0.66, 1.42), "graphite", 0.015)
    for sx in (-1, 1):
        spot(p, T(sx * 1.10, 2.17, 0.52) @ RX(90), 0.10, depth=0.06)
        spot(p, T(sx * 1.10, 2.17, -0.52) @ RX(90), 0.10, depth=0.06)
        hose(p, I4, [(sx * 0.50, 2.17, 0.20), (sx * 0.85, 2.17, 0.20), (sx * 0.85, 2.17, 0.95), (sx * 0.50, 2.17, 1.25), (sx * 0.50, 2.17, 1.55)], 0.045)
    plan(p, I4, rnd([(-0.34, 0.80), (0.34, 0.80), (0.34, 1.44), (-0.34, 1.44)], 0.06), 2.16, 2.23, "hull", bevel=0.012)
    tube(p, I4, (-0.12, 2.12, 1.34), (0.12, 2.12, 1.34), 0.02, "safety", 6)
    for x in (-0.22, -0.07, 0.08):
        tube(p, I4, (x, 2.185, -0.58), (x, 2.185, -1.62), 0.045, "hull_dark" if x < 0 else "safety_dark", 10)
    for z in (-0.80, -1.40):
        span(p, I4, (-0.32, 0.18), (2.12, 2.23), (z - 0.05, z + 0.05), "graphite", 0.012)
    plan(p, I4, rnd([(0.30, -0.78), (0.82, -0.78), (0.82, -1.24), (0.30, -1.24)], 0.06), 2.17, 2.23, "hull", bevel=0.012)
    tube(p, I4, (0.46, 2.13, -0.86), (0.66, 2.13, -0.86), 0.02, "safety", 6)


def body_hopper(r, p):
    """Ore hopper at the stern: grizzly on top, barred windows, chute and the flap Klappe."""
    w = 0.69
    wall = [(-1.55, 3.60), (-2.50, 3.60), (-2.50, 3.32), (-2.22, 2.42), (-1.55, 2.42)]
    window = rnd([(-1.74, 3.36), (-2.30, 3.36), (-2.16, 2.78), (-1.74, 2.78)], 0.05)
    for s in (-1, 1):
        side(p, I4, wall, s * (w - 0.10), s * w, "hull", bevel=0.014, holes=[window], keep=True)
        side(p, I4, [(-1.70, 3.40), (-2.36, 3.40), (-2.20, 2.74), (-1.70, 2.74)], s * (w - 0.16), s * (w - 0.12), "vent", bevel=0)
        if LOD < 2:
            for i in range(5):
                z = -1.80 - i * 0.115
                bar(p, I4, (s * (w - 0.05), 2.76, z + 0.02), (s * (w - 0.05), 3.38, z), 0.035, 0.035, "safety", 0, keep=LOD == 1)
        span(p, I4, (s * (w - 0.02), s * (w + 0.035)), (2.50, 2.60), (-2.20, -1.58), "graphite", 0.012)
        glow(p, RY(90 * s), (s * 1.86, 3.50, w + 0.005), (0.40, 0.045, 0.03))
    # funnel inside and the rim with the grizzly bars
    bar(p, I4, (0, 3.36, -1.60), (0, 2.50, -2.18), 1.22, 0.06, "graphite_dark", 0, keep=True)
    for s in (-1, 1):
        span(p, I4, (s * 0.58, s * 0.73), (3.58, 3.67), (-2.56, -1.66), "safety", 0.014)
    span(p, I4, (-0.73, 0.73), (3.58, 3.67), (-2.58, -2.44), "safety", 0.014, keep=True)
    for i in range(7):
        x = -0.48 + 0.16 * i
        span(p, I4, (x - 0.02, x + 0.02), (3.56, 3.64), (-2.46, -1.64), "iron", 0)
    if LOD < 2:
        tube(p, I4, (-0.58, 3.56, -2.05), (0.58, 3.56, -2.05), 0.03, "iron", 8)
    span(p, I4, (-0.64, 0.64), (3.38, 3.60), (-2.50, -2.44), "hull", 0.012, keep=True)
    hazard(p, T(0, 3.49, -2.505) @ RY(180), 1.10, 0.13, 0.02, 8)
    # chute
    span(p, I4, (-0.67, 0.67), (2.22, 2.42), (-2.24, -1.60), "graphite", 0.015, keep=True)
    for s in (-1, 1):
        side(p, I4, [(-2.16, 2.34), (-2.28, 2.52), (-2.88, 2.22), (-2.88, 2.02), (-2.16, 2.26)], s * 0.56, s * 0.64, "safety", bevel=0.012, keep=True)
    bar(p, I4, (0, 2.36, -2.10), (0, 2.08, -2.90), 1.12, 0.06, "iron", 0.008, keep=True)
    for s in (-1, 1):
        bar(p, I4, (s * 0.45, 2.24, -1.90), (s * 0.45, 2.10, -2.62), 0.07, 0.07, "graphite", 0.01)
    # tail gate: hinge along the lower edge, a negative turn about x lays it back onto the chute (90 deg = parallel to it)
    hinge = (0, 2.49, -2.27)
    k = r.part("Klappe", hinge, p)
    M = T(*hinge) @ RX(-17.3)
    for s in (-1, 1):
        box(p, M, (s * 0.60, 0.42, -0.02), (0.085, 0.92, 0.10), "graphite", 0.012)
        tube(p, M, (s * 0.56, 0, -0.03), (s * 0.66, 0, -0.03), 0.06, "safety", 12)
    tube(k, M, (-0.55, 0, 0), (0.55, 0, 0), 0.045, "iron", 12)
    extrude(k, M, rnd([(-0.545, 0.02), (0.545, 0.02), (0.545, 0.93), (-0.545, 0.93)], 0.04), -0.05, 0.02, "hull", bevel=0.014, keep=True)
    for x in (-0.40, 0.0, 0.40):
        span(k, M, (x - 0.04, x + 0.04), (-0.03, 0.84), (-0.10, -0.04), "graphite", 0.012)
    for x in (-0.20, 0.20):
        hazard(k, M @ T(x, 0.75, -0.055) @ RY(180), 0.29, 0.13, 0.02, 3)
        span(k, M, (x - 0.12, x + 0.12), (0.12, 0.48), (-0.075, -0.04), "hull_shade", 0.01)
    tube(k, M, (-0.36, 0.60, -0.13), (0.36, 0.60, -0.13), 0.022, "safety", 8)
    r.anchor("Auswurf", (0, 2.10, -2.95), p)


# ------------------------------------------------------------------ house
WALL = 1.46                      # half width of the machine house


def house(r):
    p = r.part("Drehkranz", (0, 3.86, 0), "Rumpf")
    ycyl(p, I4, 0, 0, 1.40, 3.88, 3.99, "safety", 48, bevel=0.018, keep=True)
    if LOD == 0:
        bolt_ring(p, I4, (0, 3.885, 0), (0, -1, 0), 1.33, 24, 0.02)
    deck = [(1.00, 1.52), (1.14, 1.30), (1.80, 1.30), (1.80, -1.92), (1.42, -2.50), (-1.42, -2.50), (-1.80, -1.92), (-1.80, 1.30), (-1.14, 1.30), (-1.00, 1.52)]
    plan(p, I4, deck, 3.98, 4.16, "graphite", bevel=0.02, keep=True)
    for s in (-1, 1):
        span(p, I4, (s * 1.78, s * 1.86), (3.96, 4.15), (-0.30, 1.26), "hull", 0.014, keep=True)
        span(p, I4, (s * 1.78, s * 1.86), (3.96, 4.15), (-1.90, -0.34), "hull", 0.014, keep=True)
        glow(p, RY(90 * s), (-s * 0.5, 4.055, 1.862), (0.9, 0.045, 0.02))
        glow(p, RY(90 * s), (s * 1.12, 4.055, 1.862), (0.9, 0.045, 0.02))
    span(p, I4, (-0.98, 0.98), (3.95, 4.17), (1.50, 1.58), "safety", 0.015, keep=True)
    hazard(p, T(0, 4.06, 1.585), 1.80, 0.14, 0.02, 11)
    shoulder(p)
    machine_house(r, p)
    counterweight(p)
    cab(r, p)
    power_module(p)
    walkways(p)
    mast(r, p)
    sensor_head(r, p)


def shoulder(p):
    """Two bearing cheeks for the boom, bolts for the boom cylinders."""
    z, y = SHOULDER
    cheek = arc(z, y, 0.44, -8, 172, 12) + [(z - 0.80, 4.62), (z - 1.10, 4.14), (z + 0.62, 4.14), (z + 0.56, 4.70)]
    hole = rnd([(z - 0.78, 4.26), (z + 0.02, 4.26), (z - 0.36, 4.76)], 0.06)
    hole2 = rnd([(z + 0.16, 4.28), (z + 0.46, 4.28), (z + 0.44, 4.60), (z - 0.10, 4.62)], 0.05)
    for s in (-1, 1):
        side(p, I4, cheek, s * 0.48, s * 0.60, "hull", bevel=0.018, holes=[hole, hole2], keep=True)
        xcyl(p, I4, y, z, 0.34, s * 0.60, s * 0.635, "safety", 28, bevel=0.01)
        xcyl(p, I4, y, z, 0.20, s * 0.60, s * 0.655, "graphite", 20)
        bolt_ring(p, I4, (s * 0.635, y, z), (s, 0, 0), 0.27, 8, 0.025)
        # clevis of the boom cylinder
        for k in (0.605, 0.98):
            side(p, I4, arc(z, 4.40, 0.16, 0, 180, 8) + [(z - 0.26, 4.15), (z + 0.26, 4.15)], s * k, s * (k + 0.05), "safety", bevel=0.01, keep=LOD == 1)
        xcyl(p, I4, 4.40, z, 0.065, s * 0.60, s * 1.05, "iron", 12)
        span(p, I4, (s * 0.60, s * 1.05), (4.14, 4.19), (z - 0.36, z + 0.36), "graphite_dark", 0.01)
    span(p, I4, (-0.48, 0.48), (4.14, 4.40), (z - 1.00, z - 0.80), "graphite", 0.015)
    span(p, I4, (-0.48, 0.48), (4.14, 4.24), (z + 0.48, z + 0.60), "graphite", 0.015)
    # ore funnel below the boom: conveyor of the boom -> slewing axis -> hopper
    ycyl(p, I4, 0, 0.12, 0.30, 4.14, 4.34, "iron", 20)
    ycyl(p, I4, 0, 0.12, 0.40, 4.30, 4.42, "safety", 20, r1=0.44)


def window(p, M, outline, t=0.03):
    """Amber window: dark rim, glowing pane (outline in local x-y, z outwards)."""
    cx = sum(u for u, _ in outline) / len(outline)
    cy = sum(v for _, v in outline) / len(outline)
    big = [(cx + (u - cx) * 1.0 + math.copysign(0.045, u - cx), v + math.copysign(0.045, v - cy)) for u, v in outline]
    extrude(p, M, rnd(big, 0.05), -0.02, t, "graphite_dark", bevel=0.008, keep=LOD == 1)
    extrude(p, M, rnd(outline, 0.04), 0, t + 0.012, "glow_amber", bevel=0, keep=True)


def machine_house(r, p):
    prof = [(-0.50, 4.14), (-0.50, 4.92), (-1.36, 5.90), (-2.30, 5.90), (-2.42, 5.78), (-2.42, 4.14)]
    side(p, I4, prof, -1.36, 1.36, "graphite", bevel=0.02, keep=True)
    # sloped front: armour with warning stripes, engine hatch; roof plates
    slope = math.degrees(math.atan2(0.98, 0.86))
    M = T(0, 4.92, -0.50) @ RX(-(90 - slope) + 0)       # local y up the slope, z outwards
    length = math.hypot(0.98, 0.86)
    for s in (-1, 1):
        extrude(p, M, rnd([(s * 0.72, 0.04), (s * 1.42, 0.04), (s * 1.42, length - 0.02), (s * 0.72, length - 0.02)], 0.03), -0.02, 0.07, "hull", bevel=0.014, keep=True)
        grille(p, M @ T(s * 1.07, 0.70, 0.07), 0.48, 0.62, 7, "graphite", depth=0.04)
        glow(p, M, (s * 1.07, 0.22, 0.072), (0.44, 0.05, 0.02))
    extrude(p, M, [(-0.68, 0.10), (0.68, 0.10), (0.68, length - 0.02), (-0.68, length - 0.02)], -0.02, 0.03, "hull_shade", bevel=0.01)
    for i in range(6 if LOD < 2 else 0):
        box(p, M, (0, 0.22 + i * 0.18, 0.035), (1.1, 0.05, 0.03), "graphite_dark", 0)
    span(p, I4, (-1.44, 1.44), (4.18, 4.88), (-0.52, -0.45), "hull", 0.014, keep=True)
    for x in (-0.98, 0.98):
        box(p, I4, (x, 4.54, -0.445), (0.56, 0.42, 0.03), "hull_shade", 0.01)
    span(p, I4, (-1.46, 1.46), (5.88, 5.96), (-2.44, -1.34), "hull", 0.016, keep=True)
    # rear wall above the counterweight
    grille(p, T(0, 5.58, -2.42) @ RY(180), 1.9, 0.30, 4, "hull_dark")
    for s in (-1, 1):
        wall_side(p, s)
        # fan housings on the roof
        fan(r, p, s)
    # exhaust stacks on the right wall
    for z in (-2.02, -2.28):
        pts = [(1.34, 5.15, z), (1.66, 5.15, z), (1.66, 7.00, z), (1.66, 7.22, z - 0.20)]
        p.add(K.geo_sweep(K.rounded_path(pts, 0.14, 4 if LOD == 0 else 1), K.circle(0.085, p._n(14))), None, "iron", keep=True)
        if LOD == 0:
            end = axis_frame((1.66, 7.22, z - 0.20), Vector((0, 0.22, -0.20)))
            emit(p, K.geo_ring_z(0.07, 0.10, -0.05, 0.02, 14), end, "graphite")
            cyl(p, end, 0.072, -0.02, 0.006, "vent", 14)
        ycyl(p, I4, 1.66, z, 0.12, 5.55, 6.35, "graphite", 16, bevel=0.01, keep=LOD == 1)
        for y in (5.52, 6.33):
            ycyl(p, I4, 1.66, z, 0.13, y, y + 0.06, "safety", 16)
        if LOD == 0:
            for j in range(5):
                for q in range(6):
                    m = T(1.66, 5.70 + j * 0.13, z) @ RY(q * 60)
                    box(p, m, (0, 0, 0.12), (0.045, 0.06, 0.012), "vent", 0)
    span(p, I4, (1.44, 1.64), (6.02, 6.08), (-2.36, -1.94), "graphite", 0.01)
    span(p, I4, (1.40, 1.50), (5.80, 6.08), (-2.30, -2.00), "graphite", 0.01)


def wall_side(p, s):
    """Flank of the machine house: cooling grilles on the right, door and tool lockers on the left."""
    M = RY(90 * s)           # local x = -s * world z
    u = -s

    def panel(z0, z1, y0, y1, color="hull", out=0.10, r=0.04):
        extrude(p, M, rnd([(u * z0, y0), (u * z1, y0), (u * z1, y1), (u * z0, y1)], r), 1.34, 1.36 + out, color, bevel=0.014, keep=True)
    # front wedge follows the slope
    extrude(p, M, [(u * -0.52, 4.20), (u * -0.52, 4.88), (u * -1.10, 5.54), (u * -1.10, 4.20)], 1.34, 1.46, "hull", bevel=0.014, keep=True)
    panel(-1.125, -2.40, 5.62, 5.86)
    extrude(p, M, [(u * -1.125, 5.60), (u * -1.34, 5.86), (u * -1.34, 5.60)], 1.34, 1.45, "hull", bevel=0)
    glow(p, M, (u * -1.80, 5.74, 1.46), (0.80, 0.05, 0.03))
    if s > 0:
        panel(-1.125, -2.40, 4.20, 5.595, "hull_dark", 0.04)
        grille(p, M @ T(u * -1.47, 4.94, 1.40), 0.52, 1.10, 12, "hull")
        box(p, M, (u * -2.12, 4.55, 1.42), (0.50, 0.62, 0.06), "hull", 0.014)
        for i in range(3):
            box(p, M, (u * -2.12, 4.40 + i * 0.14, 1.452), (0.36, 0.04, 0.012), "vent", 0)
        cyl(p, M @ T(u * -0.82, 4.66, 1.46), 0.17, 0, 0.05, "safety", 20, bevel=0.012)
        cyl(p, M @ T(u * -0.82, 4.66, 1.46), 0.10, 0.05, 0.08, "graphite", 16)
    else:
        panel(-1.125, -1.90, 4.20, 5.595, "hull", 0.07)
        door = rnd([(u * -1.19, 4.22), (u * -1.84, 4.22), (u * -1.84, 5.53), (u * -1.19, 5.53)], 0.07)
        extrude(p, M, door, 1.42, 1.465, "safety", bevel=0.012)
        window(p, M @ T(0, 0, 1.465), [(u * -1.36, 5.06), (u * -1.67, 5.06), (u * -1.67, 5.36), (u * -1.36, 5.36)], 0.015)
        box(p, M, (u * -1.515, 4.56, 1.47), (0.44, 0.48, 0.02), "safety_dark", 0.006)
        tube(p, M, (u * -1.77, 4.78, 1.53), (u * -1.77, 5.00, 1.53), 0.02, "iron", 6)
        for y in (4.40, 4.86, 5.36):
            tube(p, M, (u * -1.18, y - 0.05, 1.46), (u * -1.18, y + 0.05, 1.46), 0.03, "iron", 8)
        panel(-1.925, -2.40, 4.20, 5.595, "hull", 0.10)


def fan(r, p, s):
    x, z, y = s * 0.86, -1.86, 5.96
    m = T(x, y, z) @ ALONG_Y
    ycyl(p, I4, x, z, 0.38, y - 0.01, y + 0.02, "vent", 28)
    emit(p, K.geo_ring_z(0.395, 0.46, -0.01, 0.17, p._n(32)), m, "graphite" if LOD < 2 else "safety", 0.012, keep=True)
    if LOD < 2:
        p.add(K.geo_ring_z(0.39, 0.475, 0.13, 0.18, p._n(32)), m, "safety", keep=True)
    if LOD < 2:
        for a in range(4 if LOD == 0 else 2):
            q = math.radians(a * 45)
            tube(p, I4, (x - 0.42 * math.cos(q), y + 0.20, z - 0.42 * math.sin(q)), (x + 0.42 * math.cos(q), y + 0.20, z + 0.42 * math.sin(q)), 0.011, "iron", 6)
        for rr in ((0.16, 0.30) if LOD == 0 else ()):
            p.add(K.geo_ring_z(rr - 0.01, rr + 0.01, 0.19, 0.21, 24), m, "iron")
    f = r.part(f"Luefter{0 if s < 0 else 1}", (x, y + 0.09, z), p)
    ycyl(f, I4, x, z, 0.10, y + 0.03, y + 0.15, "safety", 14)
    for k in range(6):
        b = T(x, y + 0.09, z) @ RY(k * 60)
        box(f, b @ T(0, 0, 0.22) @ RZ(28), (0, 0, 0), (0.17, 0.014, 0.30), "hull_dark", 0, keep=LOD == 1)


def counterweight(p):
    """Rounded ballast block that follows the slewing radius, orange centre piece, hazard band, tail lights."""
    def block(a0, a1, rad, zin, y0, y1, color, bevel=0.025):
        out = arc(0, 0, rad, -90 + a0, -90 + a1, 6)
        plan(p, I4, out + [(out[-1][0], zin), (out[0][0], zin)], y0, y1, color, bevel=bevel, keep=True)
    block(-27, 27, 2.98, -2.40, 4.00, 4.34, "graphite")
    for a0, a1, c, rad in ((-28, -10.4, "hull", 3.04), (-9.8, 9.8, "safety", 3.08), (10.4, 28, "hull", 3.04)):
        block(a0, a1, rad, -2.44, 4.36, 5.22, c)
    block(-25, 25, 2.90, -2.40, 5.20, 5.30, "graphite", 0.015)
    for a in (-22, -13, -4.4, 4.4, 13, 22):
        hazard(p, RY(180 - a) @ T(0, 4.17, 2.985), 0.45, 0.20, 0.03, 2)
    for s in (-1, 1):
        m = RY(180 + s * 19)
        box(p, m, (0, 4.80, 3.035), (0.60, 0.50, 0.05), "hull_shade", 0.015)
        glow(p, m, (0, 5.02, 3.065), (0.44, 0.06, 0.02), "glow_amber")
        for x in (-0.24, 0.24):
            bolt(p, m, (x, 4.62, 3.06), (0, 0, 1), 0.035)
        # lifting eyes
        side(p, I4, arc(-2.70, 5.36, 0.10, 0, 180, 8) + [(-2.82, 5.28), (-2.58, 5.28)], s * 0.80 - 0.035, s * 0.80 + 0.035, "safety", bevel=0.01,
             holes=[arc(-2.70, 5.36, 0.045, 0, 320, 8)])
    # number 3 of the machine family as raised bars on the orange centre piece
    m = RY(180) @ T(0, 4.80, 3.085)
    for y in (-0.24, 0.0, 0.24):
        box(p, m, (-0.02, y, 0), (0.30, 0.075, 0.03), "hull", 0.006, keep=LOD == 1)
    box(p, m, (-0.15, 0, 0), (0.08, 0.555, 0.03), "hull", 0.006, keep=LOD == 1)


def cab(r, p):
    """Unmanned control cab on the left: slanted windscreen, warm windows, roof hatch, light bar."""
    x0, x1 = -2.08, -1.10
    xc, w = (x0 + x1) / 2, x1 - x0
    prof = [(-0.34, 4.30), (1.06, 4.30), (1.36, 4.82), (1.18, 5.84), (1.06, 5.98), (-0.34, 5.98)]
    side(p, I4, prof, x0, x1, "hull", bevel=0.035, keep=True, seg=2)
    span(p, I4, (x0 + 0.06, x1 - 0.06), (4.14, 4.32), (-0.28, 1.02), "graphite", 0.02, keep=True)
    for z in (-0.05, 0.45, 0.95):
        extrude(p, T(0, 0, z - 0.04), [(-1.80, 4.31), (x0 + 0.04, 4.31), (x0 + 0.04, 4.25), (-1.80, 4.04)], 0, 0.08, "graphite", bevel=0)
    # windscreen (upper), chin window (lower)
    up = math.degrees(math.atan2(0.18, 1.02))
    m = T(xc, 4.82, 1.36) @ RX(-up)
    window(p, m, [(-0.40, 0.13), (0.40, 0.13), (0.40, 0.92), (-0.40, 0.92)])
    box(p, m, (0.0, 0.52, 0.03), (0.035, 0.80, 0.05), "graphite_dark", 0)
    chin = math.degrees(math.atan2(0.30, 0.52))
    m2 = T(xc, 4.30, 1.06) @ RX(chin)
    window(p, m2, [(-0.36, 0.15), (0.36, 0.15), (0.36, 0.48), (-0.36, 0.48)], 0.02)
    # side windows left, small one right
    for s, x in ((-1, x0), (1, x1)):
        M = T(x, 0, 0) @ RY(90 * s)
        u = -s
        window(p, M, [(u * 0.46, 4.96), (u * 1.18, 4.96), (u * 1.06, 5.74), (u * 0.46, 5.74)], 0.02)
        window(p, M, [(u * -0.22, 4.96), (u * 0.34, 4.96), (u * 0.34, 5.74), (u * -0.22, 5.74)], 0.02)
        extrude(p, M, rnd([(u * -0.28, 4.40), (u * 0.98, 4.40), (u * 1.16, 4.72), (u * -0.28, 4.72)], 0.04), -0.01, 0.025, "safety", bevel=0.008, keep=LOD == 1)
        box(p, M, (u * 0.40, 4.56, 0.03), (0.50, 0.05, 0.02), "graphite_dark", 0)
        for z in (-0.22, 0.92):
            bolt(p, M, (u * z, 4.56, 0.025), (0, 0, 1), 0.022)
        if LOD == 0:
            console = [(0.62, 4.935), (0.62, 5.14), (0.69, 5.33), (0.84, 5.37), (0.87, 5.16), (1.13, 5.12), (1.165, 4.935)]
            seat = [(-0.12, 4.935), (-0.17, 5.50), (-0.05, 5.54), (0.01, 5.18), (0.25, 5.15), (0.25, 4.935)]
            for shape in (console, seat):
                extrude(p, M, [(u * z, y) for z, y in shape], 0.028, 0.037, "graphite_dark", bevel=0)
    if LOD == 0:
        for x, w, h in ((-0.20, 0.26, 0.20), (0.16, 0.18, 0.27)):
            extrude(p, m, [(x - w / 2, 0.10), (x + w / 2, 0.10), (x + w / 2 - 0.02, 0.135 + h), (x - w / 2 + 0.02, 0.135 + h)], 0.038, 0.046, "graphite_dark", bevel=0)
    # door towards the walkway behind the cab
    m = T(-1.72, 0, -0.34) @ RY(180)
    extrude(p, m, rnd([(-0.29, 4.34), (0.29, 4.34), (0.29, 5.86), (-0.29, 5.86)], 0.06), -0.01, 0.035, "hull_shade", bevel=0.01)
    window(p, m @ T(0, 0, 0.035), [(-0.17, 5.20), (0.17, 5.20), (0.17, 5.70), (-0.17, 5.70)], 0.012)
    tube(p, m, (0.22, 4.92, 0.09), (0.22, 5.12, 0.09), 0.018, "safety", 6)
    # roof: visor, light bar, hatch, cooler
    side(p, I4, [(-0.40, 5.96), (1.30, 5.96), (1.36, 6.01), (1.22, 6.09), (-0.40, 6.09)], x0 - 0.05, x1 + 0.05, "graphite", bevel=0.018, keep=True)
    span(p, I4, (x0 + 0.08, x1 - 0.08), (6.08, 6.15), (-0.30, 0.86), "hull", 0.02)
    for i in range(4):
        spot(p, T(xc + (i - 1.5) * 0.23, 6.17, 1.20) @ RX(6), 0.07, depth=0.12)
    span(p, I4, (xc - 0.45, xc + 0.45), (6.07, 6.12), (1.02, 1.18), "graphite_dark", 0.008)
    ycyl(p, I4, -1.42, 0.30, 0.24, 6.14, 6.20, "safety", 20, bevel=0.012)
    ycyl(p, I4, -1.42, 0.30, 0.17, 6.20, 6.23, "graphite", 16)
    span(p, I4, (-1.98, -1.70), (6.14, 6.34), (0.10, 0.62), "hull_shade", 0.025)
    grille(p, T(-1.84, 6.24, 0.62), 0.18, 0.10, 3, "graphite", depth=0.02)
    tube(p, I4, (x0, 5.86, 1.02), (x0 - 0.22, 5.80, 1.16), 0.02, "graphite", 6)
    box(p, I4, (x0 - 0.24, 5.62, 1.18), (0.05, 0.34, 0.18), "graphite", 0.015)
    a = r.part("Antenne0", (-1.96, 6.14, -0.18), p)
    antenna(a, -1.96, 6.14, -0.18, 1.55)


def antenna(a, x, y, z, length):
    ycyl(a, I4, x, z, 0.055, y, y + 0.08, "graphite", 10)
    ycyl(a, I4, x, z, 0.032, y + 0.08, y + 0.30, "hose", 8)
    ycyl(a, I4, x, z, 0.014 if LOD == 0 else 0.02, y + 0.28, y + length, "graphite_dark", 6, r1=0.009 if LOD == 0 else 0.02)
    ycyl(a, I4, x, z, 0.03, y + length - 0.02, y + length + 0.07, "safety", 8)


def power_module(p):
    """Right bow: hydraulic unit with pumps, accumulators and hoses; carries the neck of the sensor head."""
    x0, x1 = 1.08, 1.78
    side(p, I4, [(-0.36, 4.14), (1.14, 4.14), (1.26, 4.30), (1.26, 4.74), (1.14, 4.90), (-0.36, 4.90)], x0, x1, "hull", bevel=0.03, keep=True)
    M = T(x1, 0, 0) @ RY(90)
    grille(p, M @ T(-0.80, 4.52, 0), 0.56, 0.44, 6, "graphite", depth=0.045)
    extrude(p, M, rnd([(0.28, 4.22), (-0.42, 4.22), (-0.42, 4.82), (0.28, 4.82)], 0.05), -0.01, 0.03, "safety", bevel=0.01, keep=LOD == 1)
    box(p, M, (-0.07, 4.52, 0.035), (0.50, 0.36, 0.02), "safety_dark", 0.006)
    tube(p, M, (-0.17, 4.52, 0.09), (0.03, 4.52, 0.09), 0.018, "iron", 6)
    extrude(p, T(0, 0, 1.26), rnd([(x0 + 0.06, 4.34), (x1 - 0.06, 4.34), (x1 - 0.06, 4.70), (x0 + 0.06, 4.70)], 0.04), -0.01, 0.02, "graphite", bevel=0.008)
    for x in (x0 + 0.20, x1 - 0.20):
        spot(p, T(x, 4.52, 1.33), 0.10, depth=0.08)
    # pressure accumulators
    for i, z in enumerate((-0.16, 0.10)):
        ycyl(p, I4, 1.22, z, 0.105, 4.88, 5.50, "safety", 18, keep=True)
        p.add(K.geo_lathe_z([(0.105, 0), (0.085, 0.05), (0.04, 0.085)], p._n(18)), T(1.22, 5.50, z) @ ALONG_Y, "safety")
        ycyl(p, I4, 1.22, z, 0.115, 5.05, 5.10, "graphite", 18)
        ycyl(p, I4, 1.22, z, 0.115, 5.34, 5.39, "graphite", 18)
        hose(p, I4, [(1.22, 5.56, z), (1.22, 5.70, z), (1.50, 5.70, z), (1.56, 5.10, z), (1.56, 4.90, z)], 0.028)
    box(p, I4, (1.56, 4.98, -0.02), (0.24, 0.18, 0.50), "graphite", 0.02)
    # hoses to the shoulder and the boom cylinders
    for z in (0.10, 0.22):
        hose(p, I4, [(1.10, 4.50, z - 0.2), (1.00, 4.50, z - 0.2), (1.00, 4.22, z - 0.2), (0.90, 4.22, z + 0.10), (0.82, 4.22, z + 0.36)], 0.032, bend=0.08)
    # neck
    ycyl(p, I4, 1.50, 0.76, 0.27, 4.89, 4.99, "graphite", 24, bevel=0.015)
    ycyl(p, I4, 1.50, 0.76, 0.17, 4.98, 5.46, "graphite_dark", 20, keep=True)
    for y in (5.06, 5.16, 5.26):
        ycyl(p, I4, 1.50, 0.76, 0.195, y, y + 0.05, "hull_dark", 20)
    ycyl(p, I4, 1.50, 0.76, 0.24, 5.38, 5.47, "safety", 24, bevel=0.015)


def sensor_head(r, p):
    """Sensorkopf: the face of the machine, two large cyan lenses under a brow."""
    px, py, pz = 1.50, 5.53, 0.76
    h = r.part("Sensorkopf", (px, py, pz), p)
    M = T(px, py, pz)
    ball = [(0.17 * math.cos(math.radians(a)), 0.17 * math.sin(math.radians(a))) for a in (-60, -30, 0, 30, 60)]
    emit(h, K.geo_lathe_z(ball, h._n(20)), M @ ALONG_Y, "graphite")
    shell = [(-0.28, 0.10), (0.26, 0.10), (0.40, 0.20), (0.40, 0.58), (0.24, 0.70), (-0.26, 0.70), (-0.42, 0.56), (-0.42, 0.22)]
    side(h, M, shell, -0.44, 0.44, "hull", bevel=0.035, keep=True, seg=2)
    # face plate, lenses, brow
    extrude(h, M, rnd([(-0.40, 0.16), (0.40, 0.16), (0.40, 0.58), (-0.40, 0.58)], 0.07), 0.38, 0.44, "graphite_dark", bevel=0.012, keep=LOD == 1)
    for s in (-1, 1):
        L = M @ T(s * 0.20, 0.37, 0.42)
        h.add(K.geo_lathe_z([(0.125, 0), (0.185, 0), (0.185, 0.11), (0.165, 0.14), (0.145, 0.14), (0.125, 0.05)], h._n(28), closed=True), L, "graphite", 0, keep=LOD == 1)
        h.add(K.geo_lathe_z([(0.15, 0.03), (0.135, 0.07), (0.09, 0.10), (0.03, 0.112)], h._n(24 if LOD < 2 else 20)), L, "glow_cyan", keep=True)
        xcyl(h, M, 0.40, -0.02, 0.20, s * 0.44, s * 0.52, "safety", 24, bevel=0.015, keep=LOD == 1)
        xcyl(h, M, 0.40, -0.02, 0.12, s * 0.52, s * 0.555, "graphite", 18)
        bolt_ring(h, M, (s * 0.52, 0.40, -0.02), (s, 0, 0), 0.16, 6, 0.018)
    side(h, M, [(0.20, 0.64), (0.52, 0.60), (0.60, 0.565), (0.60, 0.61), (0.46, 0.72), (0.18, 0.76)], -0.47, 0.47, "safety", bevel=0.015, keep=True)
    side(h, M, [(0.30, 0.10), (0.50, 0.12), (0.50, 0.16), (0.34, 0.19)], -0.30, 0.30, "hull_dark", bevel=0.01)
    grille(h, M @ T(0, 0.40, -0.42) @ RY(180), 0.50, 0.22, 4, "graphite", depth=0.03)
    span(h, M, (-0.16, 0.16), (0.69, 0.78), (-0.22, 0.10), "graphite", 0.02)
    box(h, M, (0, 0.74, 0.11), (0.22, 0.045, 0.02), "glow_cyan", 0)


def walkways(p):
    """Catwalks on both flanks, roof railing, ladder from the catwalk to the roof."""
    for s in (-1, 1):
        x = (s * 1.48, s * 2.07)
        z0, z1 = -1.66, (-0.42 if s < 0 else -0.44)
        span(p, I4, x, (4.09, 4.16), (z0, z1), "graphite", 0.01, keep=True)
        span(p, I4, (s * 2.05, s * 2.10), (4.06, 4.19), (z0 - 0.02, z1 + 0.02), "safety", 0.01)
        if LOD == 0:
            n = 11
            for i in range(n):
                box(p, I4, (s * 1.94, 4.165, z0 + (z1 - z0) * (i + 0.5) / n), (0.24, 0.02, 0.035), "hull_dark", 0)
        for z in (z0 + 0.2, z1 - 0.2):
            extrude(p, T(0, 0, z - 0.03), [(s * 1.80, 4.10), (s * 2.07, 4.10), (s * 2.07, 4.03), (s * 1.80, 3.90)], 0, 0.06, "graphite", bevel=0)
        if s < 0:
            railing(p, I4, [(-1.60, 4.17, z0 + 0.03), (-2.04, 4.17, z0 + 0.03), (-2.04, 4.17, z1 - 0.02)], 1.0, 0.65)
        else:
            railing(p, I4, [(1.60, 4.17, z0 + 0.03), (2.04, 4.17, z0 + 0.03), (2.04, 4.17, z1), (1.84, 4.17, z1)], 1.0, 0.65)
    # roof railing: sides and rear, open towards the boom
    for s in (-1, 1):
        railing(p, I4, [(s * 1.40, 5.96, -1.42), (s * 1.40, 5.96, -2.38), (s * 0.62, 5.96, -2.38)], 0.9, 0.8)
    ladder(p, I4, (-1.55, 4.17, -0.80), (-1.55, 5.95, -0.80), (0, 0, 1), 0.40)
    for z in (-1.0, -0.60):
        bar(p, I4, (-1.40, 5.93, z), (-1.55, 5.93, z), 0.05, 0.05, "safety", 0)
        bar(p, I4, (-1.40, 5.93, z), (-1.40, 5.10, z), 0.05, 0.05, "safety", 0)


def mast(r, p):
    """Lattice mast at the left rear corner: highest fixed point, carries the status beacon in its cage."""
    x, z, b = -1.66, -1.96, 0.17
    y0, y1 = 4.14, 8.14
    for sx in (-1, 1):
        for sz in (-1, 1):
            bar(p, I4, (x + sx * b, y0, z + sz * b), (x + sx * b * 0.85, y1, z + sz * b * 0.85), 0.055, 0.055, "hull", 0.008 if LOD == 0 else 0, keep=True)
    bays = 6
    h = (y1 - y0) / bays
    for i in range(bays):
        y = y0 + h * i
        e = b * 0.95
        f = 1 if i % 2 else -1
        for k in range(4):
            m = T(x, 0, z) @ RY(90 * k)
            if LOD < 2:
                bar(p, m, (-e * f, y + 0.03, e), (e * f, y + h - 0.03, e), 0.03, 0.03, "safety", 0)
            if LOD == 0:
                bar(p, m, (-e, y + h, e), (e, y + h, e), 0.035, 0.035, "hull", 0)
    for y in (4.9, 5.7):
        span(p, I4, (-1.46, -1.40 - 0.15), (y, y + 0.08), (z - 0.12, z + 0.12), "graphite", 0.01)
    span(p, I4, (x - 0.22, x + 0.22), (y0, y0 + 0.07), (z - 0.22, z + 0.22), "graphite", 0.01)
    ycyl(p, I4, x, z, 0.36, y1, y1 + 0.07, "safety", 28, bevel=0.015, keep=True)
    ycyl(p, I4, x, z, 0.28, y1 + 0.07, y1 + 0.17, "graphite", 24, bevel=0.012)
    top = y1 + 0.17
    s = r.part("Statusleuchte", (x, top, z), p)
    s.add(K.geo_lathe_z([(0.225, 0.0), (0.24, 0.05), (0.24, 0.40), (0.20, 0.50), (0.10, 0.555)], s._n(28)), T(x, top, z) @ ALONG_Y, "lamp", 0, keep=True)
    # cage
    if LOD < 2:
        for k in range(6):
            a = math.radians(30 + 60 * k)
            c, d = math.cos(a), math.sin(a)
            pts = [(x + c * 0.31, y1 + 0.06, z + d * 0.31), (x + c * 0.31, top + 0.46, z + d * 0.31), (x + c * 0.12, top + 0.62, z + d * 0.12)]
            p.add(K.geo_sweep(K.rounded_path(pts, 0.08, 2) if LOD == 0 else pts, K.circle(0.018, 6 if LOD == 0 else 3)), None, "graphite", keep=True)
        for y, q in ((top + 0.14, 0.31), (top + 0.36, 0.31)):
            p.add(K.geo_ring_z(q - 0.012, q + 0.012, 0, 0.024, p._n(24)), T(x, y, z) @ ALONG_Y, "graphite", keep=LOD == 0)
    ycyl(p, I4, x, z, 0.16, top + 0.59, top + 0.65, "graphite", 14, keep=True)
    a = r.part("Antenne1", (1.10, 5.28, -2.72), p)
    antenna(a, 1.10, 5.28, -2.72, 2.1)


# ------------------------------------------------------------------ arm
def boom(r):
    a = r.part("Arm0", (0, SHOULDER[1], SHOULDER[0]), "Drehkranz")
    M = bone(I4, SHOULDER, REST[0])
    # shoulder drum between the cheeks of the house
    for s in (-1, 1):
        xcyl(a, M, 0, 0, 0.42, s * 0.12, s * 0.46, "safety", 32, bevel=0.025, keep=True)
    xcyl(a, M, 0, 0, 0.36, -0.14, 0.14, "graphite_dark", 28)
    root = [(0.10, 0.40), (0.95, 0.47), (1.80, 0.47), (1.92, 0.38), (1.92, -0.38), (1.80, -0.47), (0.95, -0.47), (0.10, -0.40)]
    holes = [rnd(h, 0.06) for h in ([(0.56, -0.28), (0.56, 0.24), (1.00, -0.30)], [(0.68, 0.32), (1.28, 0.33), (1.06, -0.12)])]
    end = [(3.12, 0.38), (3.22, 0.45), (3.36, 0.43)] + arc(BOOM, 0, 0.42, 88, -88, 12) + [(3.36, -0.43), (3.22, -0.45), (3.12, -0.38)]
    end_hole = rnd([(3.24, 0.28), (3.50, 0.26), (3.50, -0.02), (3.24, -0.28)], 0.05)
    for s in (-1, 1):
        side(a, M, root, s * 0.35, s * 0.46, "hull", bevel=0.018, holes=holes, keep=True)
        side(a, M, end, s * 0.345, s * 0.46, "hull", bevel=0.018, holes=[end_hole], keep=True)
        cap(a, M, 0, BOOM, 0.46, s, 0.37, 8)
        # chords and orange lattice
        for y in (0.385, -0.385):
            span(a, M, (s * 0.335, s * 0.45), (y - 0.07, y + 0.07), (1.86, 3.18), "hull", 0.016, keep=True)
        for i in range(3):
            z0, z1 = 1.95 + i * 0.39, 2.34 + i * 0.39
            f = -1 if i % 2 else 1
            bar(a, M, (s * 0.385, -0.31 * f, z0 + 0.02), (s * 0.385, 0.31 * f, z1 - 0.02), 0.085, 0.085, "safety", 0.01, keep=True)
            if i:
                bar(a, M, (s * 0.385, -0.32, z0), (s * 0.385, 0.32, z0), 0.10, 0.06, "safety", 0.01, keep=LOD == 1)
        # boss of the boom cylinder
        xcyl(a, M, -0.15, 1.60, 0.21, s * 0.46, s * 0.56, "safety", 24, bevel=0.015, keep=LOD == 1)
        bolt_ring(a, M, (s * 0.56, -0.15, 1.60), (s, 0, 0), 0.16, 6, 0.02)
        # light field
        extrude(a, M @ T(s * 0.46, 0, 0) @ RY(90 * s), rnd([(-s * 1.40, 0.15), (-s * 1.78, 0.15), (-s * 1.78, 0.37), (-s * 1.40, 0.37)], 0.04), 0, 0.03, "graphite", bevel=0.008)
        box(a, M @ T(s * 0.46, 0, 0) @ RY(90 * s), (-s * 1.59, 0.26, 0.034), (0.28, 0.13, 0.012), "glow_cyan", 0, keep=LOD == 1)
    xcyl(a, M, -0.15, 1.60, 0.085, -0.99, 0.99, "iron", 14)
    # conveyor trough inside the girder
    span(a, M, (-0.30, 0.30), (-0.12, 0.04), (0.44, 3.34), "graphite", 0.015, keep=True)
    span(a, M, (-0.22, 0.22), (0.03, 0.07), (0.44, 3.34), "hose", 0)
    if LOD == 0:
        for i in range(14):
            xcyl(a, M, -0.15, 0.60 + i * 0.20, 0.04, -0.34, 0.34, "iron", 8)
    # armour on the belly (faces up and forward while folded) and on top
    for z0, z1, c in ((0.84, 1.16, "hull"), (1.18, 1.30, "safety"), (1.32, 1.88, "hull")):
        extrude(a, M, [(-0.49, -0.42), (0.49, -0.42), (0.49, -0.47), (0.38, -0.52), (-0.38, -0.52), (-0.49, -0.47)], z0, z1, c, bevel=0.014, keep=True)
    box(a, M, (0, -0.525, 1.60), (0.44, 0.03, 0.40), "hull_shade", 0.01)
    for x in (-0.10, 0.10):
        box(a, M, (x, -0.543, 1.60), (0.05, 0.016, 0.30), "glow_cyan", 0)
    for z0, z1 in ((0.62, 1.20), (1.78, 1.90)):
        span(a, M, (-0.46, 0.46), (0.44, 0.50), (z0, z1), "hull", 0.014)
    for z, y in ((1.96, 0.385), (2.54, 0.385), (3.00, 0.385), (1.96, -0.385), (2.40, -0.385), (2.80, -0.385)):
        span(a, M, (-0.35, 0.35), (y - 0.05, y + 0.05), (z - 0.05, z + 0.05), "graphite", 0.01)
    # bracket of the stick cylinder
    for s in (-1, 1):
        side(a, M, arc(1.50, 0.64, 0.14, 20, 160, 6) + [(1.20, 0.44), (1.80, 0.44)], s * 0.165, s * 0.235, "safety", bevel=0.012, keep=LOD == 1)
    xcyl(a, M, 0.64, 1.50, 0.06, -0.26, 0.26, "iron", 12)
    # work lights near the elbow, hoses along the upper chord
    for s in (-1, 1):
        box(a, M, (s * 0.41, -0.49, 2.52), (0.10, 0.10, 0.12), "graphite", 0.01)
        spot(a, M @ T(s * 0.41, -0.57, 2.58) @ RX(35), 0.09, depth=0.12)
        hose(a, M, [(s * 0.28, 0.20, 0.30), (s * 0.40, 0.52, 0.62), (s * 0.40, 0.53, 1.6), (s * 0.40, 0.52, 2.80), (s * 0.28, 0.46, 3.02), (s * 0.26, 0.20, 3.16)], 0.033)
    e = polar(SHOULDER, BOOM, REST[0])
    return a, e


def stick(r, e):
    a = r.part("Arm1", (0, e[1], e[0]), "Arm0")
    M = bone(I4, e, REST[1])
    qz, qy = ARM_RAMS[2][1][1]
    for s in (-1, 1):
        xcyl(a, M, 0, 0, 0.40, s * 0.10, s * 0.335, "safety", 32, bevel=0.02, keep=True)
    xcyl(a, M, 0, 0, 0.32, -0.12, 0.12, "graphite_dark", 24)
    outline = arc(qz, qy, 0.16, 75, 255, 8) + [(-0.36, -0.22)] + arc(0, 0, 0.385, 225, 275, 4) + [(0.50, -0.41), (2.30, -0.34)] + \
        arc(STICK, 0, 0.27, -88, 88, 10) + [(2.30, 0.34), (0.70, 0.43), (0.10, 0.42)]
    holes = [rnd(h, 0.05) for h in ([(0.52, 0.29), (0.52, -0.22), (0.92, 0.27)], [(0.66, -0.29), (1.42, -0.25), (1.06, 0.18)], [(1.18, 0.25), (1.56, -0.16), (1.90, 0.22)],
                                    [(1.68, -0.24), (2.32, -0.21), (2.02, 0.13)])]
    for s in (-1, 1):
        side(a, M, outline, s * 0.22, s * 0.32, "hull", bevel=0.016, holes=holes, keep=True)
        span(a, M, (s * 0.31, s * 0.36), (-0.30, -0.22), (2.46, 2.66), "graphite", 0.01)
        glow(a, M @ T(s * 0.32, 0, 0) @ RY(90 * s), (-s * 2.56, 0.02, 0.005), (0.16, 0.22, 0.02))
    xcyl(a, M, qy, qz, 0.06, -0.34, 0.34, "iron", 12)
    span(a, M, (-0.22, 0.22), (-0.16, 0.0), (0.42, 2.80), "graphite", 0.015, keep=True)
    span(a, M, (-0.17, 0.17), (0.0, 0.03), (0.42, 2.80), "hose", 0)
    if LOD == 0:
        for i in range(11):
            xcyl(a, M, -0.18, 0.58 + i * 0.20, 0.035, -0.225, 0.225, "iron", 8)
    # covers on the upper and lower chord, orange collar
    top = [(-0.35, 0.0), (-0.35, 0.035), (-0.26, 0.075), (0.26, 0.075), (0.35, 0.035), (0.35, 0.0)]
    fall = -math.degrees(math.atan2(0.09, 1.60))
    for z0, z1, c in ((0.52, 1.02, "hull"), (1.60, 2.10, "hull"), (2.12, 2.28, "safety")):
        extrude(a, M @ T(0, 0.43, 0.50) @ RX(-fall), top, z0 - 0.50, z1 - 0.50, c, bevel=0.012, keep=True)
    for z0, z1, c in ((1.12, 1.50, "hull"), (1.52, 1.66, "safety"), (1.68, 2.30, "hull")):
        extrude(a, M @ T(0, -0.40, 0.50) @ RX(-2.2) @ Matrix.Diagonal((1, -1, 1, 1)), top, z0 - 0.50, z1 - 0.50, c, bevel=0.012, keep=True)
    # bracket of the head cylinder
    nz, ny = ARM_RAMS[3][0][1]
    for s in (-1, 1):
        side(a, M, arc(nz, ny, 0.12, 15, 165, 6) + [(nz - 0.26, 0.36), (nz + 0.26, 0.36)], s * 0.13, s * 0.19, "safety", bevel=0.01, keep=LOD == 1)
    xcyl(a, M, ny, nz, 0.05, -0.21, 0.21, "iron", 12)
    span(a, M, (-0.30, 0.30), (0.34, 0.42), (nz - 0.24, nz + 0.24), "graphite", 0.012)
    xcyl(a, M, 0, STICK, 0.275, -0.315, 0.315, "safety", 28, bevel=0.02, keep=True)
    for s in (-1, 1):
        hose(a, M, [(s * 0.10, 0.36, 0.30), (s * 0.24, 0.60, 0.60), (s * 0.24, 0.56, 1.6), (s * 0.24, 0.48, 2.50), (s * 0.12, 0.24, 2.86)], 0.028)
    return a, polar(e, STICK, REST[1])


def head(r, w):
    a = r.part("Kopf", (0, w[1], w[0]), "Arm1")
    M = bone(I4, w, REST[2])
    lz, ly = ARM_RAMS[3][1][1]
    # cheeks outside the stick with the lever of the head cylinder
    cheek = arc(lz, ly, 0.12, 10, 190, 8) + arc(0, 0, 0.30, 160, 270, 8) + [(0.50, -0.30), (0.50, 0.30), (0.20, 0.34)]
    for s in (-1, 1):
        side(a, M, cheek, s * 0.345, s * 0.46, "hull", bevel=0.016, keep=True)
        cap(a, M, 0, 0, 0.46, s, 0.25, 6, 0.045)
        bolt(a, M, (s * 0.46, 0.38, -0.02), (s, 0, 0), 0.03)
    xcyl(a, M, ly, lz, 0.055, -0.36, 0.36, "iron", 12)
    # cross beam with the gear box
    cross = [(0.33, -0.27), (0.33, 0.27), (0.42, 0.34), (0.60, 0.34), (0.60, -0.34), (0.42, -0.34)]
    side(a, M, cross, -0.88, 0.88, "hull", bevel=0.02, keep=True)
    for s in (-1, 1):
        side(a, M, [(z + (0.012 if z > 0.5 else -0.012), y * 1.06) for z, y in cross], s * 0.50, s * 0.64, "safety", bevel=0.012)
    # fork arms
    arm = [(0.36, 0.30), (0.80, 0.34), (1.50, 0.40)] + arc(HEAD, 0, 0.42, 100, -100, 12) + [(1.50, -0.40), (0.80, -0.34), (0.36, -0.30)]
    holes = [rnd(h, 0.05) for h in ([(0.70, 0.20), (0.70, -0.20), (0.98, -0.20)], [(0.82, 0.23), (1.40, 0.27), (1.10, -0.16)], [(1.20, -0.22), (1.48, -0.26), (1.48, 0.18)])]
    for s in (-1, 1):
        side(a, M, arm, s * 0.70, s * 0.86, "hull", bevel=0.018, holes=holes, keep=True)
        # drive: orange flange, finned motor
        xcyl(a, M, 0, HEAD, 0.40, s * 0.86, s * 0.94, "safety", 32, bevel=0.02, keep=True)
        bolt_ring(a, M, (s * 0.94, 0, HEAD), (s, 0, 0), 0.345, 12, 0.026)
        xcyl(a, M, 0, HEAD, 0.27, s * 0.94, s * 1.16, "graphite", 24, bevel=0.015, keep=True)
        for i in range(3):
            xcyl(a, M, 0, HEAD, 0.295, s * (0.975 + i * 0.06), s * (1.00 + i * 0.06), "hull_dark", 24)
        xcyl(a, M, 0, HEAD, 0.17, s * 1.16, s * 1.20, "safety", 18, bevel=0.01)
        box(a, M, (s * 1.04, 0.30, HEAD - 0.02), (0.16, 0.12, 0.24), "graphite", 0.015)
        hose(a, M, [(s * 1.04, 0.34, HEAD - 0.10), (s * 1.02, 0.40, 1.50), (s * 0.94, 0.40, 0.90), (s * 0.80, 0.42, 0.62), (s * 0.70, 0.36, 0.52)], 0.03)
        # work lights above and below the cross beam
        box(a, M, (s * 0.72, 0.40, 0.46), (0.12, 0.14, 0.10), "graphite", 0.01)
        spot(a, M @ T(s * 0.72, 0.52, 0.52) @ RX(-8), 0.105, depth=0.14)
        spot(a, M @ T(s * 0.72, -0.46, 0.52) @ RX(8), 0.085, depth=0.12)
        glow(a, M @ T(s * 0.86, 0, 0) @ RY(90 * s), (-s * 1.62, 0.22, 0.005), (0.20, 0.05, 0.02))
    # hood over the wheel and scraper lip
    hood = arc(HEAD, 0, 1.47, 118, 196, 12)
    side(a, M, hood + arc(HEAD, 0, 1.40, 196, 118, 12), -0.64, 0.64, "hull", bevel=0.01, keep=True)
    for a0, a1 in ((116, 121), (192, 198)):
        side(a, M, arc(HEAD, 0, 1.50, a0, a1, 2) + arc(HEAD, 0, 1.385, a1, a0, 2), -0.67, 0.67, "safety", bevel=0.01)
    for s in (-1, 1):
        side(a, M, arc(HEAD, 0, 1.50, 121, 192, 12) + arc(HEAD, 0, 1.36, 192, 121, 12), s * 0.62, s * 0.67, "graphite", bevel=0)
    hazard(a, M @ T(0, 0, HEAD) @ RX(-(140 - 0)) @ T(0, 0, 1.475), 0.90, 0.16, 0.02, 6)
    centre = polar(w, HEAD, REST[2])
    tip = polar(centre, WHEEL, REST[2] + TIP_ANGLE)
    r.anchor("Spitze", (0, tip[1], tip[0]), a)
    return a, centre


def ring_points(r, n, phase=0.0):
    return [(r * math.cos(phase + 2 * math.pi * i / n), r * math.sin(phase + 2 * math.pi * i / n)) for i in range(n)]


def wheel(r, c):
    """Bohrkopf: ten toothed buckets on a spoked drum, orange hub. Cuts with a negative turn about x."""
    b = r.part("Bohrkopf", (0, c[1], c[0]), "Kopf")
    M = T(0, c[1], c[0])
    openings = []
    for k in range(5):
        h = [(rr * math.cos(math.radians(72 * k + q)), rr * math.sin(math.radians(72 * k + q)))
             for rr, w in ((0.44, (-16, 0, 16)), (0.66, (24, 8, -8, -24))) for q in w]
        openings.append(rnd(h, 0.05, 1) if LOD == 0 else h)
    for s in (-1, 1):
        side(b, M, ring_points(0.84, share(40, 10)), s * 0.45, s * 0.53, "graphite", bevel=0.012, holes=openings, keep=True)
        if LOD < 2:
            emit(b, K.geo_ring_z(0.70, 0.79, 0.52, 0.565, b._n(40)), M @ RY(90 * s), "hull_dark", keep=True)
        bolt_ring(b, M, (s * 0.565, 0, 0), (s, 0, 0), 0.745, 20, 0.022)
        xcyl(b, M, 0, 0, 0.39, s * 0.52, s * 0.60, "safety", 32, bevel=0.015, keep=True)
        xcyl(b, M, 0, 0, 0.26, s * 0.60, s * 0.69, "safety_dark", 28)
        bolt_ring(b, M, (s * 0.60, 0, 0), (s, 0, 0), 0.33, 10, 0.026)
        for k in range(5):
            side(b, M @ RX(-(72 * k + 36)), [(0.36, 0.095), (0.72, 0.065), (0.72, -0.065), (0.36, -0.095)], s * 0.52, s * 0.575, "hull", bevel=0.012)
    emit(b, K.geo_ring_z(0.69, 0.80, -0.46, 0.46, b._n(40)), M @ ALONG_X, "hull_dark", keep=True)
    xcyl(b, M, 0, 0, 0.22, -0.46, 0.46, "graphite_dark", 20, keep=LOD == 1)
    for k in range(10):
        bucket(b, M @ RX(-36 * k))


def bucket(b, m):
    """One bucket at the front of the wheel: local z = radius, local y = cutting direction (the mouth is open towards +y)."""
    if LOD == 2:
        side(b, m, [(0.78, 0.04), (1.24, 0.17), (1.31, 0.35), (1.24, -0.07), (1.12, -0.26), (0.78, -0.40)], -0.57, 0.57, "hull_shade", bevel=0, keep=True)
        return
    for s in (-1, 1):
        side(b, m, [(0.78, 0.06), (1.00, 0.06), (1.23, 0.17), (1.23, -0.06), (1.12, -0.25), (0.92, -0.385), (0.78, -0.385)], s * 0.52, s * 0.58, "hull", bevel=0.012, keep=True)
    back = [(1.235, 0.17), (1.24, -0.07), (1.13, -0.27), (0.92, -0.405), (0.78, -0.42), (0.78, -0.35), (0.90, -0.34), (1.08, -0.215), (1.175, -0.045), (1.17, 0.16)]
    side(b, m, back, -0.525, 0.525, "hull_shade", bevel=0.01, keep=True)
    for x in (-0.26, 0.26) if LOD == 0 else ():
        side(b, m, [(1.262, 0.10), (1.266, -0.08), (1.15, -0.285), (0.94, -0.42), (0.92, -0.38), (1.12, -0.25), (1.22, -0.06), (1.22, 0.10)], x - 0.04, x + 0.04, "graphite", bevel=0)
    side(b, m, [(1.155, 0.10), (1.255, 0.10), (1.262, 0.20), (1.175, 0.19)], -0.59, 0.59, "graphite", bevel=0.01, keep=True)
    for i in range(5):
        x = (i - 2) * 0.262
        if LOD == 0:
            side(b, m, [(1.165, 0.13), (1.278, 0.13), (1.285, 0.235), (1.18, 0.225)], x - 0.085, x + 0.085, "graphite_dark", bevel=0.008)
        # chisel: wide at the holder, narrow at the tip
        v = [(x + sx * w, y, z) for (z, y, w) in ((1.185, 0.21, 0.068), (1.275, 0.22, 0.068), (1.275, 0.365, 0.030), (1.235, 0.365, 0.030)) for sx in (-1, 1)]
        f = [(0, 1, 3, 2), (2, 3, 5, 4), (4, 5, 7, 6), (6, 7, 1, 0), (0, 2, 4, 6), (1, 7, 5, 3)]
        emit(b, (v, f), m, "tooth", 0.008, keep=LOD == 1)


def arm(r):
    a0, e = boom(r)
    a1, w = stick(r, e)
    k, c = head(r, w)
    wheel(r, c)
    x = (1, 0, 0)
    for i, s in ((0, -1), (1, 1)):
        p, q = ram_ends(0, REST)
        ram(r, i, "Drehkranz", a0, (s * 0.82, p[1], p[0]), (s * 0.82, q[1], q[0]), 1.16, 1.30, 0.145, x)
    p, q = ram_ends(2, REST)
    ram(r, 2, a0, a1, (0, p[1], p[0]), (0, q[1], q[0]), 1.62, 1.80, 0.145, x)
    p, q = ram_ends(3, REST)
    ram(r, 3, a1, k, (0, p[1], p[0]), (0, q[1], q[0]), 1.15, 1.10, 0.11, x)


def build(r):
    global LOD
    LOD = r.lod
    body(r)
    for i in range(4):
        leg(r, i)
    house(r)
    arm(r)
