"""f06 crystal crab: the eight legs (Bein = thigh, Knie = shin, Fuss = crystal claw).

Thigh and shin are armour that floats round a slender dark core: ribbed pearl shells outside, a pale shell inside, light in
the seam between them. Hip, knee and ankle are lenses in a pearl ring, turned about the axis of the leg plane, so they look the
same at every angle of the joint. The foot is one big crystal in a calyx of pearl; its tip is the point on the ground.

Frame of a segment (f06_mass.Limb): t along the bone, angle 0 = the "leading" side w (away from the middle of the crab: rows 0
and 1 to the rear, rows 2 and 3 to the front), 90 = outside / top; left and right mirror each other.
"""
import math

from mathutils import Vector

from f06_mass import (LEGS, UP, Limb, add_faces, gem, horn, leaf, leg, leg_frame, leg_joints, lens, orb, plane_frame, puff, turn)

# per row: k stoutness, gems = crystals on the shin
STYLE = (dict(k=1.02, gems=3), dict(k=0.96, gems=1), dict(k=0.96, gems=1), dict(k=1.06, gems=3))


def frames(i):
    """Joints, outward direction, leading side w and style of leg i."""
    _, row = leg(i)
    _, d, t = leg_frame(i)
    ahead = t if t.z > 0 else -t
    return leg_joints(i), d, ahead if row > 1 else -ahead, STYLE[row]


def grown(keys, k):
    return [(t, o, u * k, d, w * (1 + (k - 1) * 0.5), hu * k, hd * (1 + (k - 1) * 0.3), e) for t, o, u, d, w, hu, hd, e in keys]


def thigh(g, i):
    (hip, knee, _, _), d, w, st = frames(i)
    m = plane_frame(hip, knee - hip, w, UP)
    lod, n = g.tool.lod, (knee - hip).length
    if lod < 2:
        orb(g, hip, 0.285, "shell_deep", 16, w)
    core = Limb([(t, 0, u, t, a, b, c, 2.0) for t, u, a, b, c in ((0.10, 0, .17, .17, .17), (0.40, -.01, .125, .125, .13), (0.75, -.02, .150, .150, .17), (1.10, 0, .145, .15, .15), (1.30, 0, .13, .13, .12))], m)
    core.core(g, 4, 9, "shell_deep", lv=1)
    # collar round the hip: the ring the thigh grows out of
    turn(g, m @ Vector((0, 0, 0)), knee - hip, [(0.20, 0.170, "pearl_shade"), (0.262, 0.165, "pearl"), (0.300, 0.205, "pearl"), (0.288, 0.262, "pearl"), (0.225, 0.290, "glow_pink"), (0.150, 0.300, "glow_pink")], 18, 1, (1, 3), ring=True)
    form = Limb(grown([(0.28, 0, -.01, 0.28, .165, .165, .17, 2.1), (0.55, 0, .00, 0.55, .195, .215, .23, 2.2), (0.85, 0, .015, 0.85, .215, .255, .26, 2.2), (1.10, 0, .02, 1.10, .200, .245, .20, 2.2),
                       (1.30, 0, .02, 1.30, .175, .215, .13, 2.2)], st["k"]), m)
    if lod == 2:                                            # far away the armour is one closed body
        form.core(g, 3, 6, "pearl")
        kneecap(g, knee, m, w, st["k"])
        return
    puff(g, form.patch(0.33, 1.24, -2, 182, 0.0, 0.010, 0.06), 9, 7, "pearl", "pearl_shade", 0.030, 0.012, 0.09, (4, 0.030, "x"), sink=0.085, soft=0.35)
    puff(g, form.patch(0.42, 1.06, 205, 335, -0.010, -0.010), 4, 4, "shell_plum", "shell_plum", 0.025, 0.010, 0.10, sink=0.085, soft=0.55, lv=0)
    for a in (-13, 193):
        core.vein(g, [(0.44, a), (0.74, a), (1.04, a)], 0.021, steps=2, sides=4, lv=0, lie=0.9)
    kneecap(g, knee, m, w, st["k"])


def kneecap(g, knee, m, w, k):
    """Pearl crest that runs over the knee lens and ends in a spur: grows out of the thigh, clear of the shin at every angle."""
    t3 = m.to_3x3()
    along, out = t3 @ Vector((0, 0, 1)), t3 @ Vector((0, 1, 0))
    rows = []
    for deg, r, half in ((158, 0.235, 0.085), (128, 0.292, 0.150), (92, 0.305, 0.165), (56, 0.312, 0.135), (26, 0.350, 0.070), (6, 0.415, 0.0)):
        n = along * math.cos(math.radians(deg)) + out * math.sin(math.radians(deg))
        rows.append((knee + n * r, half, n))
    leaf(g, rows, "pearl", "pearl_shade", None, 0.065, -0.10, 4, 10)


def shin(g, i):
    (_, knee, ankle, _), d, w, st = frames(i)
    m = plane_frame(knee, ankle - knee, w, d + UP * 0.2)
    lod, n = g.tool.lod, (ankle - knee).length
    lens(g, knee, w, 0.232, 0.180, 18, 0.56)
    core = Limb([(0.16, 0, 0, 0.16, .105, .13, .10, 2.0), (0.40, 0, .01, 0.40, .110, .12, .10, 2.0), (0.90, 0, .045, 0.90, .150, .13, .14, 2.0), (1.45, 0, .03, 1.45, .115, .11, .11, 2.0),
                 (n - 0.12, 0, 0, n - 0.12, .075, .075, .075, 2.0)], m)
    core.core(g, 5, 9, "shell_deep", lv=1)
    form = Limb(grown([(0.22, 0, .010, 0.22, .125, .150, .10, 2.1), (0.42, 0, .030, 0.42, .172, .215, .14, 2.2), (0.72, 0, .055, 0.72, .218, .262, .185, 2.3), (1.05, 0, .055, 1.05, .205, .235, .180, 2.3),
                       (1.45, 0, .035, 1.45, .155, .170, .140, 2.2), (1.80, 0, .010, 1.80, .108, .118, .102, 2.1), (n - 0.14, 0, 0, n - 0.14, .090, .098, .088, 2.0)], st["k"]), m)
    if lod == 2:
        form.core(g, 3, 6, lambda t, a: "pearl" if t < 1.0 else "pearl_rose")
        gem(g, form.at(0.62, 90, -0.02), form.normal(0.62, 90) - m.to_3x3() @ Vector((0, 0, 0.55)), 0.072, 0.42, i, 2)
        return
    # armour in two overlapping shells outside, one inside; the seam at the sides glows
    puff(g, form.patch(0.27, 1.02, 6, 174, 0.0, 0.030), 8, 7, "pearl", "pearl_shade", 0.034, 0.012, 0.09, (3, 0.030, "x"), sink=0.075, soft=0.45)
    puff(g, form.patch(0.98, n - 0.20, 4, 176, -0.004, 0.006, 0.0), 9, 6, "pearl_rose", "pearl_shade", 0.024, 0.006, 0.07, (4, 0.018, "x"), sink=0.06, soft=0.30)
    puff(g, form.patch(0.50, n - 0.30, 205, 335, 0.0, 0.0), 5, 4, "shell_plum", "shell_plum", 0.014, 0.010, 0.09, sink=0.06, soft=0.45, lv=0)
    for a in (-13, 193):
        core.vein(g, [(0.60, a), (0.90, a), (1.25, a), (1.60, a)], 0.024, steps=2, sides=4, lv=0, lie=0.9)
    # crystals grow out of the upper shell, leaning back over the knee
    for q, (t, a, lean, tilt, r, h, lv) in enumerate(((0.62, 90, -0.55, 0.0, 0.072, 0.42, 1), (0.80, 58, -0.25, 0.25, 0.052, 0.28, 0), (0.80, 122, -0.15, -0.25, 0.046, 0.23, 0))[:st["gems"]]):
        k = 1.0 if st["gems"] > 1 else 0.72
        axis = form.normal(t, a) + m.to_3x3() @ Vector((tilt, 0, lean))
        gem(g, form.at(t, a, 0.035), axis, r * k, h * k, q + i, lv)


def foot(g, i):
    (_, _, ankle, tip), d, w, st = frames(i)
    m = plane_frame(ankle, tip - ankle, w, d)
    lod, n = g.tool.lod, (tip - ankle).length
    lens(g, ankle, w, 0.160, 0.128, 14, 0.56)
    claw(g, m, n, st["k"])
    t3 = m.to_3x3()
    for a in (90, 210, 330) if lod < 2 else ():             # calyx
        s = t3 @ Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
        f = t3 @ Vector((0, 0, 1))
        leaf(g, [(ankle + f * 0.075 + s * 0.085, 0.070, s), (ankle + f * 0.21 + s * 0.158, 0.110, s), (ankle + f * 0.34 + s * 0.150, 0.075, s), (ankle + f * 0.475 + s * 0.155, 0.0, s)],
             "pearl", "pearl_shade", None, 0.045, -0.35, 4, 5, 1)


def claw(g, m, n, k):
    """Faceted crystal, bent inwards a little."""
    lod = g.tool.lod
    sides = (6, 5, 4)[lod]
    rows = ((0.09, 0.0, 0.080), (0.27, 0.010, 0.138), (0.46, 0.016, 0.118), (0.68, 0.012, 0.070)) if lod == 0 else ((0.09, 0.0, 0.085), (0.34, 0.012, 0.122))
    verts, faces, colors = [], [tuple(range(sides))[::-1]], ["glow_pink"]
    for t, u, r in rows:
        verts += [tuple(m @ Vector((math.cos(2 * math.pi * q / sides + math.pi / 2) * r * k, u + math.sin(2 * math.pi * q / sides + math.pi / 2) * r * k * 1.12, t))) for q in range(sides)]
    verts.append(tuple(m @ Vector((0, 0, n))))
    for a in range(len(rows) - 1):
        for q in range(sides):
            j = (q + 1) % sides
            faces.append((a * sides + q, a * sides + j, (a + 1) * sides + j, (a + 1) * sides + q))
            colors.append("rose_quartz" if (q + a) % 3 == 0 else "glow_pink")
    a = (len(rows) - 1) * sides
    faces += [(a + q, a + (q + 1) % sides, len(verts) - 1) for q in range(sides)]
    add_faces(g, verts, faces, colors + ["glow_rose" if q % 2 else "glow_pink" for q in range(sides)])


def build(r, b):
    for i in range(LEGS):
        hip, knee, ankle, tip = leg_joints(i)
        g = r.part(f"Bein{i}", hip, b)
        thigh(g, i)
        g = r.part(f"Knie{i}", knee, g)
        shin(g, i)
        g = r.part(f"Fuss{i}", ankle, g)
        foot(g, i)
        r.anchor(f"Krallenpunkt{i}", tip, g)
