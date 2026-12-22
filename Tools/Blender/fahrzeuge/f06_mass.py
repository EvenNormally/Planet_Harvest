"""f06 crystal crab: dimensions, joints and small shapes shared by f06_kristallkrabbe, f06_beine, f06_scheren, f06_panzer.

Unity space, metres, z = walking direction, ground = y 0. Frame of the rest pose: 9.0 x 4.5 x 8.8 m (the game fits the
model into 9 x 4.5 x 10 m, so it keeps its scale). s = -1 left, +1 right. Pivots in this file are the contract between the
three shape files and the movements in f06_kristallkrabbe.motions: a shape may change, a pivot may not.
"""
import math

from mathutils import Matrix, Vector

from fahrzeug_kit import K, X, Y, Z, Hull, Pen, add_faces, axis_frame, circle, hexc, smooth, turned  # noqa: F401

K.PALETTE.update({
    "pearl": (hexc("#E7E3F0"), K.PAINTED),
    "pearl_shade": (hexc("#C6BFD8"), K.PAINTED),
    "bone": (hexc("#EBDDC2"), K.PAINTED),
    "membrane": (hexc("#7B62B3"), K.PAINTED),
    "glow_ice": (hexc("#A6F7FF"), K.CRYSTAL),
    "glow_pink": (hexc("#FF4FC8"), K.CRYSTAL),
    "glow_rose": (hexc("#FFB8EE"), K.CRYSTAL),
    "rose_quartz": (hexc("#E58BD0"), K.CRYSTAL),
})

SIDES = ((-1, "L"), (1, "R"))


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


# ------------------------------------------------------------------ body: broad, flat, heart shaped (widest before the middle)
BODY = Hull([                                             # z, top, waist, bottom, half width, exponents above / below the waist
    (2.05, 2.46, 2.12, 1.72, 0.95, 2.1, 2.1), (1.70, 2.76, 2.12, 1.48, 1.72, 2.2, 2.2), (1.05, 3.04, 2.12, 1.28, 2.36, 2.3, 2.3),
    (0.30, 3.18, 2.12, 1.20, 2.56, 2.3, 2.4), (-0.60, 3.18, 2.12, 1.20, 2.46, 2.3, 2.4), (-1.55, 3.04, 2.10, 1.28, 1.96, 2.3, 2.3),
    (-2.35, 2.78, 2.08, 1.46, 1.34, 2.2, 2.2), (-2.85, 2.48, 2.05, 1.72, 0.78, 2.1, 2.1)])
BODY_PIVOT = Vector((0, 2.1, 0))

# ------------------------------------------------------------------ eight legs: rows from rear (0) to front (3)
ROWS = ((2.02, 1.72, -1.22, -38.0, 2.30), (2.32, 1.70, -0.46, -14.0, 2.15),  # hip x, y, z, plane angle from the side axis to +z, reach
        (2.38, 1.70, 0.30, 8.0, 2.10), (2.18, 1.72, 1.02, 30.0, 2.25))
KNEE = (1.05, 2.80)                                       # (distance from the hip, height) in the leg plane
ANKLE = (1.85, 0.80)
LEGS = 8
STROKE, STEP = 0.5, 0.42                                  # half the way of a standing claw, height of a step
PIVOT_ARM = 4.5                                           # VehicleRig.PivotArm: distance of the claws from the centre when turning


def leg(i):
    """(side, row) of leg i. Even and odd legs step in turn, so neighbours and opposite legs never share a parity."""
    row = i // 2
    right = (i % 2 == 1) != (row % 2 == 1)
    return (1 if right else -1), row


def leg_frame(i):
    """Hip, level direction d of the leg plane, its normal t (+ turns the leg outwards and up)."""
    s, row = leg(i)
    x, y, z, angle, _ = ROWS[row]
    a = math.radians(angle)
    d = Vector((s * math.cos(a), 0, math.sin(a)))
    return Vector((s * x, y, z)), d, d.cross(Vector((0, 1, 0))).normalized()


def leg_joints(i):
    """Hip, knee, ankle, claw tip (on the ground)."""
    hip, d, _ = leg_frame(i)
    reach = ROWS[leg(i)[1]][4]
    return [hip] + [Vector((hip.x + d.x * h, y, hip.z + d.z * h)) for h, y in (KNEE, ANKLE, (reach, 0.0))]


# ------------------------------------------------------------------ claws (chelae): left = heavy crusher, right = slim cutter
SHOULDER = Vector((1.55, 1.75, 1.55))
ELBOW = Vector((2.46, 1.96, 2.28))
WRIST = Vector((2.28, 1.92, 2.74))
CLAW_TIP = {-1: Vector((1.36, 1.56, 4.46)), 1: Vector((1.26, 1.60, 4.62))}     # x mirrored by the side
HINGE_AT = {-1: 0.42, 1: 0.40}                            # share of the way wrist -> tip where the moving finger is hinged
HINGE_UP = {-1: 0.34, 1: 0.22}


def claw_dir(s):
    return (mir(CLAW_TIP[s], s) - mir(WRIST, s)).normalized()


def finger_hinge(s):
    w, t = mir(WRIST, s), mir(CLAW_TIP[s], s)
    return w + (t - w) * HINGE_AT[s] + Vector((0, HINGE_UP[s], 0))


def finger_axis(s):
    """Hinge of the moving finger (level, across the hand): - opens it upwards."""
    return Vector((0, 1, 0)).cross(claw_dir(s)).normalized()


# ------------------------------------------------------------------ face
FIELD = Vector((0, 1.80, 2.42))                           # centre of the dissolving field, looks along +z
RING_R, RING2_R = (0.50, 0.62), (0.35, 0.46)              # inner and outer radius of the two rings
IRIS_R, IRIS_COUNT = 0.335, 6                             # the blades close the hole of the inner ring; hinges on this radius
FIELD_REACH = 2.62                                        # nothing of the face (except claws, jaws, palps) lies further in front
JAW = Vector((0.40, 1.08, 1.98))
FLAP = Vector((0.17, 1.02, 2.06))
PALP = (Vector((0.76, 1.22, 1.92)), Vector((0.86, 0.96, 2.36)))
EYE = Vector((0.82, 2.70, 1.58))                          # root of the eye stalk
EYEBALL = Vector((0.98, 3.20, 1.80))
ANTENNA = (Vector((0.40, 2.62, 1.86)), Vector((0.62, 3.22, 2.72)))


def iris_hinge(k):
    a = 2 * math.pi * k / IRIS_COUNT
    return FIELD + Vector((math.cos(a) * IRIS_R, math.sin(a) * IRIS_R, 0.03))


# ------------------------------------------------------------------ back
PLATES = ((1.08, 0.20), (0.12, -0.76), (-0.84, -1.72))    # z front, z rear of the vent plates, front to rear
PLATE_A = (33.0, 76.0)                                    # angle of the outer and inner edge on BODY (right side)


def plate_pivot(k, s):
    z = sum(PLATES[k]) / 2
    return mir(BODY.at(z, PLATE_A[1], 0.02), s)


def cluster_base(k, s):
    """Foot point and direction of the crystal cluster on plate k."""
    z = sum(PLATES[k]) / 2 - 0.10
    a = 52.0
    return mir(BODY.at(z, a, 0.07), s), (mir(BODY.normal(z, a), s) + Vector((0, 0.5, 0))).normalized()


CROWN = Vector((0, 2.98, -1.62))                          # foot of the big crystal; its tip is the highest point (4.50)
CROWN_TIP = 4.50
TAIL_CRYSTAL = Vector((0, 2.62, -2.58))
SEAT = Vector((0, 3.52, 0.12))                            # top of the saddle; the rider KNEELS on it (clip "Ride"), shins flat
SEAT_PAD = (0.36, -0.36, 0.42)                            # flat part of the saddle: half width, z behind, z in front
YOKE = Vector((0, 3.30, 0.92))
GRIP = Vector((0.34, 4.33, 0.53))                          # the hands of the kneeling rider
GILL = ((-1.78, 14.0), (-2.08, 14.0), (-2.36, 14.0))      # z and angle on BODY
TAIL = (Vector((0, 2.02, -2.80)), Vector((0, 1.92, -3.42)), Vector((0, 1.46, -3.82)), Vector((0, 0.98, -3.62)))
HEART = Vector((0, 1.22, -0.10))
POD = Vector((1.06, 1.86, -3.02))                         # stage 1 storage sacs beside the tail
WREATH = Vector((0, 3.55, -1.62))                         # stage 2 storage ring round the crown
WREATH_R = 0.78
FIELD_ARM = BODY.at(1.36, 42.0, 0.04)                    # stage 3 field arms, root and wheel
FIELD_WHEEL = Vector((1.78, 3.22, 2.72))


def gill_pivot(j, s):
    return mir(BODY.at(*GILL[j], 0.02), s)


# ------------------------------------------------------------------ small shapes
def crystal(part, base, axis, r, h, color="glow_pink", sides=6, lv=1, tip="glow_rose", twist=0.0):
    """Hexagonal crystal standing on `base` along `axis`."""
    if part.tool.lod > lv:
        return
    m = axis_frame(base, axis)
    sides = sides if part.tool.lod == 0 else min(sides, 5)
    rows = [(r * 0.62, -h * 0.05), (r, h * 0.16), (r * 0.9, h * 0.70)]
    verts = [(0, 0, -h * 0.12)]
    for rr, z in rows:
        verts += [(rr * math.cos(2 * math.pi * (k + 0.5) / sides + twist), rr * math.sin(2 * math.pi * (k + 0.5) / sides + twist), z) for k in range(sides)]
    verts.append((0, 0, h))
    faces, colors = [], []
    for k in range(sides):
        j = (k + 1) % sides
        faces.append((0, 1 + j, 1 + k))
        colors.append(color)
        for row in range(2):
            a, b = 1 + row * sides, 1 + (row + 1) * sides
            faces.append((a + k, a + j, b + j, b + k))
            colors.append(color)
        faces.append((1 + 2 * sides + k, 1 + 2 * sides + j, 1 + 3 * sides))
        colors.append(tip or color)
    add_faces(part, [tuple(m @ Vector(v)) for v in verts], faces, colors)


def blob(part, centre, axis, profile, color, n=24, scale=(1, 1), lv=2):
    """Turned body (radius, height) along `axis`, squashed across by `scale`."""
    if part.tool.lod > lv:
        return
    m = axis_frame(centre, axis) @ Matrix.Diagonal((scale[0], scale[1], 1, 1))
    part.add(turned(profile, part._n(n)), m, color, keep=True)


def vein(part, pts, r, color="glow_pink", lv=1, steps=3):
    """Glowing line along points (smoothed)."""
    if part.tool.lod > lv:
        return
    line = smooth([tuple(p) for p in pts], steps if part.tool.lod == 0 else 1)
    part.add(K.geo_sweep(line, circle(r, 5 if part.tool.lod == 0 else 3)), None, color, keep=True)


def tapered(part, points, color, n=16, steps=4, lv=2, squash=1.0, up=Y):
    """Round limb through points (x, y, z, radius), smooth between them; squash < 1 flattens it along `up`."""
    lod = part.tool.lod
    if lod > lv:
        return
    path = smooth(points, (steps, 2, 1)[lod])
    n = max(5, int(round(n * (1.0, 0.6, 0.38)[lod])))
    verts, faces = [], []
    for i, p in enumerate(path):
        a, b = Vector(path[max(0, i - 1)][:3]), Vector(path[min(len(path) - 1, i + 1)][:3])
        t = (b - a).normalized()
        side = t.cross(Vector(up)).normalized()
        top = side.cross(t)
        for k in range(n):
            w = 2 * math.pi * k / n
            verts.append(tuple(Vector(p[:3]) + side * (math.cos(w) * p[3]) + top * (math.sin(w) * p[3] * squash)))
    m = len(path)
    for i in range(m - 1):
        faces += [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for k in range(n)]
    faces += [tuple(range(n))[::-1], tuple(range((m - 1) * n, m * n))]
    part.add((verts, faces), None, color, keep=True)
