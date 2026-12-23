"""f06 crystal crab: the two claws and the face with the dissolving field, jaws, palps, eyes and antennae.

Claws are drawn in a frame of their own (o = outer side, u = up, d = towards the claw tip) that is mirrored for the left side:
left the crusher, a heavy heart of pearl with blunt crystal teeth, right the cutter, long and slim with a crystal saw. The
moving finger is modelled CLOSED (its teeth meet those of the hand) and drawn opened by REST_OPEN degrees, so the table's
8 degrees plus the breathing close it exactly.

Depth of the face, measured from FIELD along z: lens up to -0.05, iris blades -0.036 .. 0.056 (each blade in a layer of its
own), both rings from 0.064 forward; so open blades slide behind the rings and never meet them, each other or the lens.
"""
import math

from mathutils import Vector

from f06_mass import (ANTENNA, CLAW_TIP, ELBOW, EYE, EYEBALL, FIELD, FLAP, IRIS_COUNT, JAW, PALP, SHOULDER, SIDES, UP, WRIST, X, Y, Z, Limb, add_faces, claw_dir,
                      finger_hinge, frame, gem, ground, iris_hinge, leaf, lens, line, mir, opened, orb, puff, swollen, tapered, turn)

REST_OPEN = 10.6                                          # degrees the moving finger stands open at rest


# ------------------------------------------------------------------ fixed parts of the face (drawn into Rumpf)
HOUSE = Limb([                                            # t = z; grows out of the shell and carries the field
    (1.20, 0, 2.04, 1.20, 1.10, 0.62, 0.60, 2.2), (1.55, 0, 1.94, 1.55, 1.10, 0.58, 0.68, 2.3), (1.88, 0, 1.87, 1.88, 1.00, 0.72, 0.80, 2.4),
    (2.10, 0, 1.82, 2.10, 0.93, 0.85, 0.82, 2.35), (2.40, 0, 1.80, 2.40, 0.82, 0.82, 0.82, 2.0)])
HOUSE_FRONT = 2.34


def housing(b):
    """One closed body: throat of the field, a wide pearl lip like the mouth of a shell, dark funnel with a glowing seam."""
    lod = b.tool.lod
    na = (40, 22, 12)[lod]
    rows = [([HOUSE.at(z, 360.0 * k / na) for k in range(na)], "shell_deep") for z in ((1.24, 1.60, 1.92, 2.16, HOUSE_FRONT), (1.24, 1.80, HOUSE_FRONT), (1.24, HOUSE_FRONT))[lod]]
    lip = ((0.835, 0.00, "pearl"), (0.850, 0.060, "pearl"), (0.835, 0.120, "pearl"), (0.795, 0.165, "pearl"), (0.745, 0.180, "pearl_rose"), (0.700, 0.150, "pearl_rose"), (0.674, 0.080, "shell_night"),
           (0.660, -0.085, "shell_night"), (0.612, -0.142, "glow_pink"), (0.592, -0.160, "shell_night"), (0.36, -0.345, "shell_night"))
    for r, h, color in (lip, lip[1:3] + lip[4:5] + lip[6:7] + lip[10:], (lip[2], lip[6], lip[10]))[lod]:
        rows.append(([FIELD + Vector((math.cos(2 * math.pi * k / na) * r, math.sin(2 * math.pi * k / na) * r, h)) for k in range(na)], color))
    verts = [tuple(p) for ring, _ in rows for p in ring] + [tuple(FIELD + Vector((0, 0, -0.36)))]
    faces, colors = [tuple(range(na))[::-1]], ["shell_deep"]
    for i in range(len(rows) - 1):
        faces += [(i * na + k, i * na + (k + 1) % na, (i + 1) * na + (k + 1) % na, (i + 1) * na + k) for k in range(na)]
        colors += [rows[i][1]] * na
    last = (len(rows) - 1) * na
    faces += [(last + k, last + (k + 1) % na, len(verts) - 1) for k in range(na)]
    add_faces(b, verts, faces, colors + ["shell_night"] * na)
    ground(b, verts, faces)


def shoulder(b, s):
    """Pearl calyx that flares out of the hull and holds the ball of the claw arm; light on its floor."""
    c, axis = mir(SHOULDER, s), (mir(ELBOW, s) - mir(SHOULDER, s)).normalized()
    turn(b, c, axis, [(0.300, 0.030, "glow_pink"), (0.345, 0.060, "glow_pink"), (0.375, 0.120, "pearl"), (0.430, 0.155, "pearl"), (0.485, 0.105, "pearl"), (0.520, -0.050, "pearl"), (0.590, -0.180, "pearl_shade"),
                      (0.520, -0.420, "shell_deep"), (0.24, -0.420, "shell_deep")], 26, 2, (0, 4), ring=True)


def face(r, b):
    """Fixed parts of the face: housing of the field, its crown of petals, rostrum, jaw joints, shoulder and eye sockets."""
    housing(b)
    for a, ha, t0, t1 in ((27, 18, 1.74, 2.36), (-20, 17, 1.76, 2.36)):
        for e in (a, 180 - a):
            puff(b, HOUSE.patch(t0, t1, e - ha, e + ha, 0.0, 0.030, 0.05), 5, 6, "pearl", "pearl_shade", 0.045, 0.020, 0.10, (3, 0.022, "y"), sink=0.04, soft=0.45, lv=1)
    for e in (3.5, 176.5):                                      # light in the seams between the petals
        HOUSE.vein(b, [(2.30, e), (2.10, e), (1.90, e)], 0.022, lv=0)
    # rostrum: a leaf of pearl between the eyes that reaches over the lip, a crystal on it
    p = HOUSE.at(1.80, 90)
    leaf(b, [(p + Vector((0, -0.02, 0)), 0.36, UP), (HOUSE.at(2.12, 90, 0.045), 0.40, (0, 1, 0.1)), (HOUSE.at(2.36, 90, 0.085), 0.27, (0, 1, 0.1)), (Vector((0, 2.70, 2.70)), 0.0, (0, 1, 0.4))],
         "pearl", "pearl_shade", "pearl_rose", 0.09, -0.16, 8, 9)
    gem(b, HOUSE.at(2.08, 90, 0.08), (0, 1, 0.55), 0.085, 0.42, 2, 1)
    for s, _ in SIDES:
        gem(b, HOUSE.at(2.02, 90 - s * 9, 0.05), (s * 0.45, 1, 0.45), 0.055, 0.25, 4, 0)
        for c, axis, rad in ((mir(JAW, s), (s * 0.25, -0.75, 0.45), 0.125), (mir(PALP[0], s), (s * 0.45, -0.45, 0.75), 0.098)):
            turn(b, c, axis, [(rad * 0.78, 0.015, "pearl"), (rad * 1.05, 0.045, "pearl"), (rad * 1.35, 0.010, "pearl_shade"), (rad * 1.50, -0.16, "shell_deep"), (rad * 0.6, -0.16, "shell_deep")], 14, 1, ring=True)
        shoulder(b, s)
        for c, to, rad in ((mir(EYE, s), mir(EYEBALL, s), 0.150), (mir(ANTENNA[0], s), mir(ANTENNA[1], s), 0.075)):
            turn(b, c, to - c, [(rad * 0.72, 0.045, "pearl"), (rad * 0.98, 0.085, "pearl"), (rad * 1.30, 0.055, "pearl"), (rad * 1.42, -0.03, "pearl_shade"), (rad * 1.15, -0.24, "pearl_shade"),
                                (rad * 0.55, -0.24, "shell_deep")], 16, 1, ring=True)


# ------------------------------------------------------------------ claw arms
def upper_arm(g, s):
    a, c = mir(SHOULDER, s), mir(ELBOW, s)
    m, k, length = frame(a, c - a, s), 1.0 if s < 0 else 0.88, (c - a).length
    orb(g, a, 0.325, "shell_deep", 24, c - a)
    core = Limb([(0.16, 0, 0, 0.16, .20 * k, .20 * k, .20 * k, 2.0), (0.50, 0, 0, 0.50, .19 * k, .19 * k, .19 * k, 2.0), (length - 0.15, 0, 0, length - 0.15, .17 * k, .17 * k, .17 * k, 2.0)], m)
    core.core(g, 4, 14, "shell_deep")
    form = Limb([(0.30, 0, 0, 0.30, .235 * k, .235 * k, .235 * k, 2.1), (0.56, -.03, .02, 0.56, .285 * k, .320 * k, .30 * k, 2.2), (0.80, -.01, .02, 0.80, .270 * k, .290 * k, .27 * k, 2.2),
                 (0.96, 0, 0, 0.96, .215 * k, .220 * k, .215 * k, 2.1)], m)
    puff(g, form.patch(0.36, 0.88, 12, 176, 0.0, 0.0), 6, 9, "pearl", "pearl_shade", 0.036, 0.015, 0.09, (3, 0.032, "x"), sink=0.13, soft=0.35)
    puff(g, form.patch(0.38, 0.92, 200, 348, 0.0, 0.0), 5, 7, "pearl_rose", "pearl_shade", 0.030, 0.010, 0.10, (2, 0.022, "x"), sink=0.13, soft=0.40)
    for w in (3, 187):
        core.vein(g, [(0.36, w), (0.62, w), (0.88, w)], 0.024, steps=2, sides=4, lv=0, lie=1.7)


def fore_arm(g, s):
    a, c = mir(ELBOW, s), mir(WRIST, s)
    m, k, length = frame(a, c - a, s), 1.0 if s < 0 else 0.86, (c - a).length
    lens(g, a, Y, 0.300, 0.245, 22, 0.50)                         # the elbow bends about y: lens above and below
    core = Limb([(0.20, 0, 0, 0.20, .18 * k, .18 * k, .18 * k, 2.0), (length, 0, 0, length, .17 * k, .17 * k, .17 * k, 2.0)], m)
    core.core(g, 3, 14, "shell_deep")
    # one floating ring of pearl between elbow and wrist
    turn(g, a, c - a, [(0.150 * k, 0.262, "glow_pink"), (0.225 * k, 0.262, "glow_pink"), (0.290 * k, 0.285, "pearl"), (0.308 * k, 0.340, "pearl"), (0.300 * k, 0.400, "pearl"), (0.235 * k, 0.425, "glow_pink"),
                       (0.150 * k, 0.425, "glow_pink")], 24, 2, (1, 5), ring=True)


def hand_frame(s):
    m = frame(mir(WRIST, s), claw_dir(s), s)
    return m, m.inverted() @ finger_hinge(s), (mir(CLAW_TIP[s], s) - mir(WRIST, s)).length


def bow(d, o, u, w, hu, hd, n=2.1):
    return (d, o, u, d, w, hu, hd, n)


def teeth(g, form, a, rows, sides=6):
    """Crystals along the inner edge of a finger: rows (t, radius, height, level)."""
    for q, (t, r, h, lv) in enumerate(rows):
        gem(g, form.at(t, a), form.normal(t, a), r, h, q, lv, sides, sink=r * 0.6)


def saw(g, form, t0, t1, a, count, h, wide):
    """Crystal edge: a row of raked blades that share one root ridge."""
    lod = g.tool.lod
    count = (count, count // 2 + 1, 1)[lod]
    ridge = [form.at(t0 + (t1 - t0) * i / 5, a, 0.0) for i in range(6)]
    line(g, ridge, wide * 0.8, "rose_quartz", 1, 5, 1)
    for i in range(count):
        q = (i + 0.5) / count
        t, dt = t0 + (t1 - t0) * q, (t1 - t0) / count * (0.52, 0.46, 0.5)[lod]
        up = form.normal(t, a)
        b0, b1 = form.at(t - dt, a, -0.02), form.at(t + dt, a, -0.02)
        ahead = (b1 - b0).normalized()
        side = up.cross(ahead)
        e = h * (0.70 + 0.30 * math.sin(math.pi * q)) * (1 if i % 2 == 0 or lod else 0.76)
        mid, w = (b0 + b1) / 2, wide * (1.15 - 0.45 * q) * (1.0, 1.4, 1.6)[lod]
        verts = [b0, mid + side * w + up * h * 0.10, b1, mid - side * w + up * h * 0.10, mid + ahead * (dt * 0.9) + up * e]
        add_faces(g, [tuple(v) for v in verts], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (0, 3, 2, 1)], ["glow_pink", "glow_rose", "rose_quartz", "glow_pink", "glow_pink"])


def crusher(g, s):
    """Left hand: a heart of pearl with a blunt fixed finger and four crystal teeth."""
    m, h, length = hand_frame(s)
    orb(g, m.translation, 0.205, "shell_deep", 20)
    w0, m = m.copy(), swollen(m, h, (1.13, 1.12, 1.10))
    keys = [bow(0.10, 0, 0, .205, .205, .205, 2.0), bow(0.22, 0, 0, .22, .22, .22, 2.0), bow(0.44, .04, .03, .50, .50, .50), bow(0.70, .07, .00, .575, .52, .60), bow(0.92, .09, -.07, .535, .345, .575),
            bow(1.12, .13, -.175, .420, .200, .445), bow(1.40, .19, -.240, .300, .185, .305), bow(1.68, .165, -.200, .235, .165, .225), bow(1.85, .11, -.125, .165, .130, .160), bow(1.95, .065, -.055, .095, .085, .095),
            bow(length + 0.012, .045, -.030, .004, .004, .004)]
    f = Limb(keys, m)
    f.core(g, 18, 24, lambda t, w: "shell_deep" if t < 1.12 else "pearl", dense=1.4)
    # floating shells round the palm: back, outer cheek, inner cheek, chin; the light of the core stands in the seams
    puff(g, f.patch(0.30, 0.70, 22, 158, 0.0, 0.030), 8, 10, "pearl", "pearl_shade", 0.062, 0.025, 0.07, (4, 0.040, "x"), sink=0.03, soft=0.35)
    puff(g, f.patch(0.36, 1.32, -52, 14, 0.0, 0.010, 0.16), 10, 6, "pearl", "pearl_shade", 0.060, 0.030, 0.08, (6, 0.034, "x"), sink=0.03, soft=0.45)
    puff(g, f.patch(0.36, 1.28, 166, 232, 0.0, 0.010, 0.16), 10, 6, "pearl", "pearl_shade", 0.056, 0.026, 0.08, (6, 0.032, "x"), sink=0.03, soft=0.45)
    puff(g, f.patch(0.40, 1.42, 240, 300, 0.0, 0.0, 0.10), 8, 5, "pearl_rose", "pearl_shade", 0.046, 0.016, 0.09, (4, 0.024, "x"), sink=0.03, soft=0.45, lv=1)
    turn(g, w0.translation, claw_dir(s), [(0.15, 0.120, "glow_pink"), (0.330, 0.120, "glow_pink"), (0.362, 0.165, "pearl"), (0.392, 0.220, "pearl"), (0.378, 0.265, "pearl_shade"), (0.15, 0.265, "pearl_shade")], 26, 1, (2,), ring=True)
    for w in (18, 162):
        f.vein(g, [(0.36, w), (0.58, w), (0.80, w), (1.02, w + (4 if w < 90 else -4))], 0.021, steps=2, sides=4, lv=0, lie=0.6)
    for w in (-55, 235):
        f.vein(g, [(0.40, w), (0.80, w), (1.20, w), (1.36, w)], 0.018, steps=2, sides=4, lv=0, lie=0.6)
    for e in (-1, 1):                                       # the finger hangs between two lenses
        c = m @ (h + Vector((e * 0.268, 0.0, -0.01)))
        ax = m.to_3x3() @ Vector((e, 0, 0))
        turn(g, c, ax, [(0, -0.12, "pearl"), (0.185, -0.12, "pearl"), (0.200, -0.02, "pearl"), (0.182, 0.055, "pearl"), (0.140, 0.078, "shell_night"), (0.122, 0.052, "glow_pink"), (0.070, 0.082, "glow_pink"), (0, 0.092, "glow_pink")],
             22, 2, (2, 5, 6))
    teeth(g, f, 100, ((1.12, .125, .235, 2), (1.36, .110, .235, 1), (1.575, .088, .200, 1), (1.745, .064, .145, 0)))
    for t, w, q in ((0.40, 60, 0), (0.33, 92, 1), (0.40, 122, 2)):      # crystals grown on the wrist end of the back
        axis = f.normal(t, w) + m.to_3x3() @ Vector((0, 0, -0.75))
        gem(g, f.at(t, w, 0.045), axis, (0.074, 0.088, 0.060)[q], (0.30, 0.44, 0.24)[q], q + 1, (0, 1, 0)[q])


def crusher_finger(g, s):
    m, h, length = hand_frame(s)
    m = swollen(opened(m, h, REST_OPEN), h, (1.13, 1.12, 1.10))
    ax = m.to_3x3() @ Vector((1, 0, 0))
    turn(g, m @ h, ax, [(0, -0.145, "shell_deep"), (0.215, -0.145, "shell_deep"), (0.232, 0.0, "shell_deep"), (0.215, 0.145, "shell_deep"), (0, 0.145, "shell_deep")], 22, 2)
    f = Limb([bow(0.74, 0, h.y, .140, .140, .140, 2.0), bow(0.90, 0, .390, .225, .220, .175), bow(1.08, -.040, .445, .285, .260, .190), bow(1.32, -.100, .440, .275, .245, .165), bow(1.56, -.120, .360, .230, .205, .140),
              bow(1.76, -.095, .245, .175, .160, .115), bow(1.89, -.065, .160, .115, .110, .085), bow(1.965, -.045, .105, .066, .060, .052), bow(length + 0.005, -.040, .085, .004, .004, .004)], m)
    f.core(g, 16, 20, lambda t, w: "shell_deep" if t < 1.0 else "pearl_rose" if -150 < w < -30 else "pearl", dense=1.4)
    puff(g, f.patch(0.93, 1.60, -4, 184, 0.0, 0.0, 0.05), 8, 10, "pearl", "pearl_shade", 0.040, 0.020, 0.07, (4, 0.038, "x"), sink=0.03, soft=0.35)
    teeth(g, f, -84, ((1.24, .108, .215, 1), (1.47, .094, .205, 1), (1.665, .072, .165, 0)))
    for t, hh, lv in ((1.14, 0.18, 0), (1.33, 0.23, 1), (1.50, 0.16, 0)):
        gem(g, f.at(t, 90, 0.045), f.normal(t, 90) + m.to_3x3() @ Vector((0, 0, -0.45)), hh * 0.24, hh, int(t * 10), lv)


def cutter(g, s):
    """Right hand: slim, the fixed finger a long blade with a crystal saw."""
    m, h, length = hand_frame(s)
    orb(g, m.translation, 0.180, "shell_deep", 18)
    w0, m = m.copy(), swollen(m, h, (1.14, 1.12, 1.08))
    f = Limb([bow(0.10, 0, 0, .185, .185, .185, 2.0), bow(0.21, 0, 0, .185, .185, .185, 2.0), bow(0.42, .015, .01, .325, .365, .345), bow(0.64, .025, 0, .345, .365, .390), bow(0.86, .04, -.045, .305, .235, .375),
              bow(1.04, .055, -.105, .240, .150, .295), bow(1.26, .095, -.160, .175, .125, .205), bow(1.60, .125, -.180, .125, .105, .150), bow(1.90, .090, -.130, .085, .078, .100), bow(2.07, .045, -.055, .045, .045, .055),
              bow(length + 0.01, .015, .015, .003, .003, .003)], m)
    f.core(g, 18, 20, lambda t, w: "shell_deep" if t < 1.10 else "pearl")
    puff(g, f.patch(0.28, 0.67, 22, 158, 0.0, 0.024), 7, 9, "pearl", "pearl_shade", 0.048, 0.020, 0.07, (4, 0.030, "x"), sink=0.03, soft=0.35)
    puff(g, f.patch(0.34, 1.46, -52, 14, 0.0, 0.0, 0.16), 10, 5, "pearl", "pearl_shade", 0.046, 0.022, 0.07, (7, 0.026, "x"), sink=0.03, soft=0.45)
    puff(g, f.patch(0.34, 1.42, 166, 232, 0.0, 0.0, 0.16), 10, 5, "pearl", "pearl_shade", 0.044, 0.020, 0.07, (7, 0.024, "x"), sink=0.03, soft=0.45)
    puff(g, f.patch(0.38, 1.50, 240, 300, 0.0, 0.0, 0.10), 7, 4, "pearl_rose", "pearl_shade", 0.036, 0.012, 0.09, (5, 0.018, "x"), sink=0.03, soft=0.45, lv=1)
    turn(g, w0.translation, claw_dir(s), [(0.12, 0.115, "glow_pink"), (0.272, 0.115, "glow_pink"), (0.300, 0.155, "pearl"), (0.326, 0.205, "pearl"), (0.314, 0.245, "pearl_shade"), (0.12, 0.245, "pearl_shade")], 24, 1, (2,), ring=True)
    for w in (18, 162):
        f.vein(g, [(0.33, w), (0.55, w), (0.78, w), (1.00, w + (4 if w < 90 else -4))], 0.018, steps=2, sides=4, lv=0, lie=0.6)
    for e in (-1, 1):
        c = m @ (h + Vector((e * 0.165, -0.005, -0.01)))
        turn(g, c, m.to_3x3() @ Vector((e, 0, 0)), [(0, -0.07, "pearl"), (0.118, -0.07, "pearl"), (0.134, -0.01, "pearl"), (0.120, 0.042, "pearl"), (0.092, 0.056, "shell_night"), (0.080, 0.038, "glow_pink"), (0.045, 0.058, "glow_pink"),
                                                     (0, 0.064, "glow_pink")], 20, 2, (2, 5, 6))
    saw(g, f, 1.10, 2.06, 104, 9, 0.150, 0.030)
    for t, w, q in ((0.37, 62, 0), (0.31, 94, 1)):
        gem(g, f.at(t, w, 0.035), f.normal(t, w) + m.to_3x3() @ Vector((0, 0, -0.75)), (0.050, 0.064)[q], (0.22, 0.34)[q], q + 3, (0, 1)[q])


def cutter_finger(g, s):
    m, h, length = hand_frame(s)
    m = swollen(opened(m, h, REST_OPEN), h, (1.14, 1.12, 1.08))
    turn(g, m @ h, m.to_3x3() @ Vector((1, 0, 0)), [(0, -0.095, "shell_deep"), (0.145, -0.095, "shell_deep"), (0.158, 0.0, "shell_deep"), (0.145, 0.095, "shell_deep"), (0, 0.095, "shell_deep")], 20, 2)
    f = Limb([bow(h.z - 0.03, 0, h.y, .100, .100, .100, 2.0), bow(0.92, 0, .265, .145, .145, .115), bow(1.10, -.02, .310, .180, .175, .125), bow(1.34, -.070, .310, .165, .165, .110), bow(1.64, -.095, .245, .125, .130, .088),
              bow(1.90, -.080, .155, .082, .085, .064), bow(2.07, -.050, .082, .045, .048, .042), bow(length + 0.01, -.02, .040, .003, .003, .003)], m)
    f.core(g, 16, 18, lambda t, w: "shell_deep" if t < 1.0 else "pearl_rose" if -150 < w < -30 else "pearl")
    puff(g, f.patch(0.93, 1.72, -2, 182, 0.0, 0.0, 0.05), 9, 9, "pearl", "pearl_shade", 0.030, 0.015, 0.06, (5, 0.026, "x"), sink=0.03, soft=0.35)
    saw(g, f, 1.12, 2.06, -78, 9, 0.150, 0.030)
    for t, hh, lv in ((1.16, 0.19, 0), (1.36, 0.25, 1)):
        gem(g, f.at(t, 90, 0.035), f.normal(t, 90) + m.to_3x3() @ Vector((0, 0, -0.45)), hh * 0.19, hh, int(t * 10), lv)


# ------------------------------------------------------------------ the dissolving field
def rings(r, b):
    """Ring: pearl beads on a dark hoop with crystal teeth inwards; Ring2: light between pearl segments. Both show that they turn."""
    lod = b.tool.lod
    g = r.part("Ring", FIELD, b)
    turn(g, FIELD, Z, [(0.530, 0.076, "shell_deep"), (0.606, 0.070, "shell_deep"), (0.628, 0.108, "shell_deep"), (0.600, 0.150, "glow_pink"), (0.548, 0.150, "shell_deep"), (0.522, 0.112, "shell_deep")] if lod < 2 else [(0.535, 0.080, "pearl"), (0.628, 0.108, "pearl"), (0.570, 0.170, "pearl")], 32, 2, (0, 5) if lod < 2 else (), ring=True, base=True)
    for k in range(5):                                      # five long beads, a crystal tooth in every gap
        a, wide = 2 * math.pi * k / 5, 0.520

        def at(x, y, o, a=a, wide=wide):
            q, p = a + x * wide, math.radians(90 + 105 * y)
            rad, z = 0.577 + math.cos(p) * (0.052 + o), 0.112 + math.sin(p) * (0.044 + o)
            return FIELD + Vector((math.cos(q) * rad, math.sin(q) * rad, z))
        puff(g, at, 9, 4, "pearl", "pearl_rose", 0.020, 0.0, 0.09, sink=0.020, soft=0.40, lv=1)
        out = Vector((math.cos(a + math.pi / 5), math.sin(a + math.pi / 5), 0))
        gem(g, FIELD + out * 0.548 + Vector((0, 0, 0.118)), -out, 0.038, 0.066, k, 0, 5, 0.02)
    g = r.part("Ring2", FIELD, b)
    turn(g, FIELD, Z, [(0.372, 0.084, "glow_pink"), (0.438, 0.084, "glow_pink"), (0.442, 0.118, "glow_pink"), (0.374, 0.118, "glow_pink")], 30, 2, ring=True, base=True)
    count = (6, 6, 4)[lod]
    for k in range(count):
        a = 2 * math.pi * k / count

        def at(x, y, o, a=a):
            q, p = a + x * (0.40 if count == 6 else 0.55), math.radians(90 + 100 * y)
            rad, z = 0.407 + math.cos(p) * (0.040 + o), 0.104 + math.sin(p) * (0.030 + o)
            return FIELD + Vector((math.cos(q) * rad, math.sin(q) * rad, z))
        puff(g, at, 5, 3, "pearl", "pearl_shade", 0.016, 0.0, 0.14, sink=0.014, soft=0.5, lv=1)


def iris(r, b, k):
    """Sickle of pearl, hinged on the rim: its front edge ends just past the centre, the next blade covers the seam. Depth: a layer each."""
    h, lod = iris_hinge(k), b.tool.lod
    g = r.part(f"Iris{k}", h, b)
    back = -0.036 + 0.0165 * k
    turn_ = 2 * math.pi * k / IRIS_COUNT
    edge = [(0.366, 0.018), (0.285, -0.026), (0.200, -0.032), (0.110, -0.018), (0.035, -0.003), (-0.036, 0.004)]
    far = [(0.142, -0.334), (0.112, -0.282), (0.071, -0.212), (0.031, -0.142), (-0.005, -0.081), (-0.045, -0.026)]
    if lod:
        keep = (0, 2, 5) if lod == 1 else (0, 5)
        edge, far = [edge[i] for i in keep], [far[i] for i in keep]
    shares = ((0.0, 0.05, 0.14, 0.20, 0.55, 1.0), (0.0, 0.14, 0.55, 1.0), (0.0, 1.0))[lod]
    tones = (("glow_pink", "glow_pink", "pearl_shade", "pearl", "pearl_shade"), ("glow_pink", "pearl", "pearl_shade"), ("pearl",))[lod]
    raise_ = ((0.004, 0.0090, 0.0100, 0.0105, 0.0105, 0.004), (0.006, 0.010, 0.010, 0.006), (0.009, 0.009))[lod]
    w = len(shares)
    front, rear = [], []
    for i, (e, f) in enumerate(zip(edge, far)):
        for q, up in zip(shares, raise_):
            x, y = e[0] + (f[0] - e[0]) * q, e[1] + (f[1] - e[1]) * q
            if i == 0:                                      # rounded outer end
                rad = 0.366 / math.hypot(x, y)
                x, y = x * rad, y * rad
            p = FIELD + Vector((x * math.cos(turn_) - y * math.sin(turn_), x * math.sin(turn_) + y * math.cos(turn_), back))
            rear.append(tuple(p))
            front.append(tuple(p + Vector((0, 0, up))))
    n = len(front)
    faces, colors = [], []
    for i in range(len(edge) - 1):
        for j in range(w - 1):
            q = (i * w + j, i * w + j + 1, (i + 1) * w + j + 1, (i + 1) * w + j)
            faces += [q, tuple(n + v for v in reversed(q))]
            colors += [tones[j], "shell_deep"]
    loop = list(range(w)) + [i * w + w - 1 for i in range(1, len(edge))] + [(len(edge) - 1) * w + j for j in reversed(range(w - 1))] + [i * w for i in reversed(range(1, len(edge) - 1))]
    faces += [(loop[i], loop[(i + 1) % len(loop)], n + loop[(i + 1) % len(loop)], n + loop[i]) for i in range(len(loop))]
    add_faces(g, front + rear, faces, colors + ["pearl_shade"] * len(loop))


def field(r, b):
    rings(r, b)
    c = FIELD + Vector((0, 0, -0.18))
    g = r.part("Feldkern", c, b)
    turn(g, c, Z, [(0, -0.085, "glow_pink"), (0.13, -0.075, "glow_pink"), (0.205, -0.03, "rose_quartz"), (0.222, 0.0, "rose_quartz"), (0.205, 0.030, "glow_pink"), (0.150, 0.066, "glow_pink"),
                   (0.085, 0.084, "glow_rose"), (0, 0.092, "glow_rose")], 22, 2, (1, 4))
    for k in range(IRIS_COUNT):
        iris(r, b, k)


# ------------------------------------------------------------------ mouth
def mouth(r, b, s, t):
    j = mir(JAW, s)
    g = r.part("Kiefer_" + t, j, b)
    orb(g, j, 0.108, "shell_deep", 14, lv=0)
    rows = [((s * 0.405, 1.060, 2.00), 0.075), ((s * 0.490, 0.985, 2.17), 0.115), ((s * 0.470, 0.950, 2.34), 0.100), ((s * 0.345, 0.930, 2.47), 0.066), ((s * 0.150, 0.915, 2.53), 0.012)]
    tapered(g, [(*p, w) for p, w in rows], "pearl", 10, 2, squash=0.80)
    for p, h in (((0.375, 0.945, 2.31), 0.115), ((0.300, 0.935, 2.42), 0.095)):
        gem(g, (s * p[0], p[1], p[2]), (-s, -0.05, 0.10), 0.030, h, 1, 0, 5, 0.03)
    f = mir(FLAP, s)
    g = r.part("Mundklappe_" + t, f, b)
    leaf(g, [((f.x, f.y + 0.045, f.z - 0.02), 0.070, (0, 0.2, 1)), ((s * 0.172, 0.945, 2.115), 0.105, (0, 0.1, 1)), ((s * 0.160, 0.850, 2.160), 0.085, (0, 0.1, 1)), ((s * 0.140, 0.765, 2.150), 0.0, (0, 0, 1))],
         "pearl_rose", "shell_plum", None, 0.045, -0.25, 4, 8, 2)
    p, q = mir(PALP[0], s), mir(PALP[1], s)
    g = r.part(f"Taster_{t}0", p, b)
    orb(g, p, 0.088, "shell_deep", 14, lv=0)
    tapered(g, [(*p, 0.055), (*p.lerp(q, 0.40), 0.092), (*p.lerp(q, 0.72), 0.076), (*q, 0.034)], "pearl", 10, 2)
    g = r.part(f"Taster_{t}1", q, g)
    e = Vector((s * 0.80, 0.74, 2.70))
    orb(g, q, 0.062, "glow_pink", 12, lv=1)
    tapered(g, [(*q.lerp(e, 0.08), 0.034), (*(q.lerp(e, 0.38) + Vector((s * 0.02, 0.015, 0))), 0.066), (*q.lerp(e, 0.72), 0.044), (*e, 0.008)], "pearl", 9, 2)


# ------------------------------------------------------------------ eyes and antennae
EYE_R = 0.215
GAZE = Vector((0.09, -0.03, 1.0))                         # right eye: ahead and a little outwards


def eye(r, b, s, t):
    a, c = mir(EYE, s), mir(EYEBALL, s)
    look = mir(GAZE, s).normalized()
    lod = b.tool.lod
    g = r.part("Auge_" + t, a, b)
    up = (c - a).normalized()
    orb(g, a, 0.112, "shell_deep", 14, up, lv=1)
    tapered(g, [(*a, 0.075), (*a.lerp(c, 0.50), 0.060), (*(c - up * 0.12), 0.080)], "shell_deep", 9, 2)
    for q, rad in ((0.27, 0.108), (0.47, 0.094)):           # pearl beads on the stalk
        turn(g, a.lerp(c, q), up, [(0, -0.056, "pearl"), (rad * 0.80, -0.044, "pearl"), (rad, 0.0, "pearl"), (rad * 0.80, 0.044, "pearl"), (0, 0.056, "pearl")], 14, 1, (1, 3))
    zone = (((0, "shell_night"), (17, "glow_pink"), (30, "glow_pink"), (41, "shell_night"), (47, "pearl"), (62, "pearl"), (84, "shell_deep"), (112, "shell_deep"), (146, "shell_deep"), (180, "shell_deep")),
            ((0, "shell_night"), (17, "glow_pink"), (41, "shell_night"), (48, "pearl"), (84, "shell_deep"), (130, "shell_deep"), (180, "shell_deep")),
            ((0, "glow_pink"), (42, "pearl"), (86, "shell_deep"), (180, "shell_deep")))[lod]
    keep, g.tool.lod = lod, 0
    turn(g, c, look, [(EYE_R * math.sin(math.radians(w)) if 0 < w < 180 else 0, EYE_R * math.cos(math.radians(w)), color) for w, color in zone], (24, 14, 8)[lod])
    g.tool.lod = keep
    if lod == 0:                                            # spark in the pupil: the eye looks awake
        d = (look + Vector((-s * 0.06, 0.22, 0))).normalized()
        turn(g, c + d * (EYE_R - 0.004), d, [(0, -0.01, "glow_rose"), (0.024, -0.01, "glow_rose"), (0.018, 0.006, "glow_rose"), (0, 0.009, "glow_rose")], 10, 0)
    g = r.part("Lid_" + t, c, g)
    lid(g, c, s)


def lid(g, c, s):
    """Half shell behind the ball, its front edge is the brow, a little lower on the inside; +105 degrees about x lay it over the front."""
    lod = g.tool.lod
    axis = Vector((-s * 0.17, 1.0, -0.80))
    r0, r1 = EYE_R + (0.013, 0.018, 0.034)[lod], EYE_R + (0.042, 0.046, 0.058)[lod]
    outer = ((0, 0, "pearl"), (24, 0, "pearl"), (46, 0, "pearl"), (66, 0, "pearl"), (74, 0.008, "pearl_rose"), (83, 0.008, "pearl_rose"), (87, 0.0, "pearl_rose"))
    outer = (outer, (outer[0], outer[1], outer[3], outer[4], outer[6]), (outer[0], outer[2], outer[6]))[lod]
    inner = ((87, "shell_deep"), (66, "shell_deep"), (44, "shell_deep"), (22, "shell_deep"), (0, "shell_deep"))
    inner = (inner, inner, (inner[0], inner[2], inner[4]))[lod]
    rows = [(w, r1 + more, color) for w, more, color in outer] + [(w, r0, color) for w, color in inner]
    keep, g.tool.lod = lod, 0
    turn(g, c, axis, [(rad * math.sin(math.radians(w)) if w else 0, rad * math.cos(math.radians(w)), color) for w, rad, color in rows], (24, 14, 6)[lod])
    g.tool.lod = keep
    axis.normalize()
    front = Vector((0, 0.8, 1.0)).normalized()
    for a, h in ((52, 0.10), (22, 0.15), (-8, 0.11)):       # crest over the back of the lid
        d = (axis * math.cos(math.radians(a)) + front * math.sin(math.radians(a))).normalized()
        gem(g, c + d * r1, d - front * 0.35, 0.034, h, a, 0, 5, 0.012)


def antenna(r, b, s, t):
    """Feeler of floating pearl beads on a thread of light."""
    a, c, e = mir(ANTENNA[0], s), mir(ANTENNA[1], s), Vector((s * 0.95, 3.45, 3.60))
    g = r.part(f"Fuehler_{t}0", a, b)
    orb(g, a, 0.078, "shell_deep", 12, lv=0)
    bow_ = [a, a.lerp(c, 0.35) + Vector((0, 0.05, -0.02)), a.lerp(c, 0.70) + Vector((0, 0.05, -0.02)), c]
    tapered(g, [(*p, w) for p, w in zip(bow_, (0.040, 0.026, 0.022, 0.018))], "shell_deep", 6, 2)
    beads(g, bow_, (0.36, 0.54, 0.71, 0.88), (0.062, 0.061, 0.055, 0.048), 0.15)
    g = r.part(f"Fuehler_{t}1", c, g)
    orb(g, c, 0.040, "glow_pink", 10, lv=0)
    mid = c.lerp(e, 0.5) + Vector((0, 0.06, 0))
    tapered(g, [(*c, 0.017), (*mid, 0.015), (*e, 0.010)], "glow_pink", 5, 3)
    beads(g, [c, c.lerp(e, 0.33) + Vector((0, 0.055, 0)), c.lerp(e, 0.67) + Vector((0, 0.055, 0)), e], (0.16, 0.36, 0.56, 0.76), (0.044, 0.041, 0.036, 0.031), 0.12)
    gem(g, e - (e - mid).normalized() * 0.03, e - mid, 0.040, 0.20, 1, 2, 6)


def beads(g, pts, places, radii, long):
    n = len(pts) - 1
    for q, rad in zip(places, radii):
        i = min(int(q * n), n - 1)
        p, d = Vector(pts[i]).lerp(Vector(pts[i + 1]), q * n - i), (Vector(pts[i + 1]) - Vector(pts[i])).normalized()
        turn(g, p, d, [(0, -long / 2, "pearl_shade"), (rad * 0.78, -long * 0.28, "pearl"), (rad, long * 0.02, "pearl"), (rad * 0.62, long * 0.34, "pearl_rose"), (0, long / 2, "pearl_rose")], 8, 0)


# ------------------------------------------------------------------ everything
def build(r, b):
    face(r, b)
    field(r, b)
    for s, t in SIDES:
        g = r.part("Scherenschulter_" + t, mir(SHOULDER, s), b)
        upper_arm(g, s)
        g = r.part("Scherenarm_" + t, mir(ELBOW, s), g)
        fore_arm(g, s)
        g = r.part("Schere_" + t, mir(WRIST, s), g)
        (crusher if s < 0 else cutter)(g, s)
        g = r.part("Scherenfinger_" + t, finger_hinge(s), g)
        (crusher_finger if s < 0 else cutter_finger)(g, s)
        mouth(r, b, s, t)
        eye(r, b, s, t)
        antenna(r, b, s, t)
