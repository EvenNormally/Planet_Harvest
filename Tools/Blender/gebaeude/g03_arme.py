"""g03 teleporter · the two pylons with their charge chambers, the claws with cooling scales and arc emitters, and the crown with the
three carriages that come down over the traveller."""
import math

from mathutils import Matrix, Vector

from gebaeude_kit import X, Y, Z, bone_frame, cut_rect
from g02_formen import Form, across, fan, front, leftward, moving, plan, rear

ARM_Z = -0.45                               # both arms stand behind the middle of the pad
IN, OUT = 1.455, 1.875                      # inner and outer face of a pylon
Z0, Z1 = -0.78, -0.12
LOW, HIGH = 0.95, 1.62                      # charge chamber
CORE = 1.655
JOINT = (1.655, 2.10)                       # axle of claw and arc emitters
ELLIPSE = (0.90, 2.10, 0.755, 1.12)         # centre and half axes of the claw's middle line
CLAW_END = 83.0
SCALES = ((10.0, 27.0), (29.5, 47.0), (49.5, 65.5))
STROKE = 0.20                               # every carriage comes down this far below the one above
RINGS = ((0.80, 0.94), (0.59, 0.718), (0.38, 0.515))    # the halo rings
FRAMES = ((0.950, 0.975), (0.732, 0.758), (0.532, 0.558))   # carriage hoops outside the rings
RODS = (0.9625, 0.745, 0.545)


def bolts(pen, points, axis, r=0.013, color="iron"):
    for q in points:
        pen.lathe(q, axis, [(r, -0.004), (r, 0.007), (r * 0.6, 0.011)], color, 6)


# ------------------------------------------------------------------ pylon
def pylon(r, i):
    s = (-1, 1)[i]
    p = r.part(f"Arm{i}", pivot=(s * 1.65, 0, ARM_Z))
    b, f = Form(p), plan(p)
    side = (lambda w=0.0: across(p, w)) if s > 0 else (lambda w=0.0: leftward(p, -w))       # w outwards from |x| = w
    inner = (lambda w=0.0: leftward(p, w)) if s > 0 else (lambda w=0.0: across(p, -w))      # w towards the pad

    def block(x0, x1, z0, z1, y0, y1, color, cut=0.04, bevel=0.0, lv=1):
        f.plate(cut_rect(*sorted((s * x0, s * x1)), z0, z1, cut), y0, y1, color, bevel, lv=lv)
    # shoe over the edge of the pad down to the ground
    block(1.522, 1.905, Z0 - 0.045, Z1 + 0.045, 0.0, 0.40, "graphite", 0.06, 0.012, 2)
    block(1.517, 1.912, Z0 - 0.052, Z1 + 0.052, 0.335, 0.372, "safety", 0.06, 0.0, 2)
    front(p, Z1 + 0.045).hazard((s * 1.66, 0.20, 0.002), (0.30, 0.09, 0.014), 4, base="graphite_dark")
    # lower block: rectifier with fan, hatch and gauge channel
    block(IN, OUT, Z0, Z1, 0.39, LOW, "hull_dark", 0.05, 0.012, 2)
    fan(r, p, f"Luefter{i}", (s * (OUT + 0.012), 0.665, ARM_Z), (s, 0, 0), 0.175, 280, "cools the rectifier", 0.09, blades=7)
    o = side(OUT)
    bolts(o, [(ARM_Z + a, 0.665 + c, 0.0) for a in (-0.255, 0.255) for c in (-0.21, 0.21)], Z, 0.014)
    g = rear(p, Z0)
    g.plate(cut_rect(*sorted((s * 1.52, s * 1.81)), 0.46, 0.88, 0.04), -0.01, 0.018, "hull", 0.005, lv=1)
    g.vent(sorted((s * 1.56, s * 1.77)), (0.50, 0.66), (0.008, 0.04), 4)
    bolts(g, [(s * x, y, 0.018) for x in (1.55, 1.78) for y in (0.72, 0.85)], Z, 0.012)
    g.span(sorted((s * 1.60, s * 1.73)), (0.76, 0.80), (0.01, 0.026), "safety")
    # chamber: four posts, closed back, grille outside, shutters towards the pad
    for x in (IN + 0.03, OUT - 0.03):
        for z in (Z0 + 0.035, Z1 - 0.035):
            block(x - 0.028, x + 0.028, z - 0.032, z + 0.032, LOW - 0.02, HIGH + 0.02, "graphite", 0.012)
    b.span(sorted((s * (IN + 0.05), s * (OUT - 0.05))), (LOW - 0.02, HIGH + 0.02), (Z0 + 0.018, Z0 + 0.05), "hull_dark", lv=2)
    for k in range(4):
        g.span(sorted((s * (1.53 + k * 0.07), s * (1.558 + k * 0.07))), (LOW + 0.05, HIGH - 0.05), (-0.03, 0.008), "graphite")
    b.span(sorted((s * (IN + 0.05), s * (OUT - 0.05))), (LOW - 0.02, HIGH + 0.02), (Z1 - 0.05, Z1 - 0.015), "hull_dark", lv=2)
    for k in range(5):
        y = LOW + 0.115 + k * 0.11
        o.span((Z0 + 0.05, Z1 - 0.05), (y - 0.009, y + 0.009), (-0.048, -0.028), "iron")
    o.span((ARM_Z - 0.012, ARM_Z + 0.012), (LOW - 0.02, HIGH + 0.02), (-0.040, -0.012), "graphite")
    for y0, y1 in ((LOW - 0.03, LOW + 0.045), (HIGH - 0.045, HIGH + 0.03)):
        b.lathe((s * CORE, y0, ARM_Z), Y, [(0.115, 0), (0.115, y1 - y0)], "graphite", 16, lv=0)
        b.ring((s * CORE, y0 + 0.02, ARM_Z), Y, 0.108, 0.126, 0.0, 0.025, "safety", 16)
    # upper block and the bearing of the axle
    block(IN, OUT, Z0, Z1, HIGH, 1.96, "hull_dark", 0.05, 0.012, 2)
    o.plate(cut_rect(ARM_Z - 0.23, ARM_Z + 0.23, 1.68, 1.90, 0.045), -0.01, 0.018, "hull", 0.005, lv=1)
    for k in range(3):                      # number of the pylon as arrows towards the pad
        o.plate([(ARM_Z - 0.13 + k * 0.09, 1.735), (ARM_Z - 0.07 + k * 0.09, 1.79), (ARM_Z - 0.13 + k * 0.09, 1.845), (ARM_Z - 0.165 + k * 0.09, 1.845), (ARM_Z - 0.105 + k * 0.09, 1.79), (ARM_Z - 0.165 + k * 0.09, 1.735)],
                0.01, 0.026, "safety")
    bolts(o, [(ARM_Z + a, y, 0.018) for a in (-0.19, 0.19) for y in (1.72, 1.86)], Z, 0.012)
    h = rear(p, Z0)
    h.glow(sorted((s * 1.57, s * 1.76)), (1.77, 1.80), (-0.01, 0.014))
    for z in (Z0 + 0.10, Z1 - 0.10):
        q = Form(p, bone_frame((0, 0, z), (s, 0, 0), Y, Z))
        q.plate([(1.52, 1.945), (1.80, 1.945), (1.785, 2.10), (1.74, 2.185), (1.655, 2.215), (1.57, 2.185), (1.525, 2.10)], -0.035, 0.035, "graphite", 0.008, lv=1)
    b.tube((s * JOINT[0], JOINT[1], ARM_Z - 0.39), (s * JOINT[0], JOINT[1], ARM_Z + 0.39), 0.042, "chrome", 12, lv=0)
    # light and clamp rails on the side towards the pad
    n = inner(IN)
    for z in (ARM_Z - 0.262, ARM_Z + 0.262):
        n.span((z - 0.022, z + 0.022), (0.60, 1.945), (-0.01, 0.046), "graphite", lv=1)
    n.span((ARM_Z - 0.225, ARM_Z + 0.225), (LOW - 0.028, LOW - 0.006), (-0.01, 0.007), "glow_cyan")
    n.span((ARM_Z - 0.225, ARM_Z + 0.225), (HIGH + 0.006, HIGH + 0.028), (-0.01, 0.007), "glow_cyan")
    half = (HIGH - LOW) / 2
    for k, up in ((0, 1), (1, -1)):
        y0, y1 = (LOW + half + 0.004, HIGH + 0.004) if up > 0 else (LOW - 0.004, LOW + half - 0.004)
        c = (y0 + y1) / 2
        m = moving(r, f"Blende{2 * i + k}", (s * (IN - 0.025), c, ARM_Z), p, "Slide", Y, up * 0.325, "door", "shutters of the charge chamber open when somebody steps up", ease=2.5)
        q = leftward(m, IN) if s > 0 else across(m, -IN)
        q.span((ARM_Z - 0.232, ARM_Z + 0.232), (y0, y1), (0.012, 0.030), "hull", 0.004, lv=1)
        q.span((ARM_Z - 0.2355, ARM_Z + 0.2355), (y0 + 0.004, y0 + 0.052) if up > 0 else (y1 - 0.052, y1 - 0.004), (0.016, 0.036), "safety")
        for j in range(3):
            w = c + up * (0.02 + j * 0.036)
            q.span((ARM_Z - 0.15, ARM_Z + 0.15), (w, w + 0.014), (0.02, 0.0345), "graphite_dark")
    # charge core and its coil cage
    m = moving(r, f"Ladekern{i}", (s * CORE, (LOW + HIGH) / 2, ARM_Z), p, "Swell", Y, 0.15, "work", "charge core flares up as it discharges into the jump", ease=6)
    Form(m).lathe((s * CORE, LOW + 0.085, ARM_Z), Y, [(0.03, 0), (0.07, 0.04), (0.085, 0.13), (0.07, 0.24), (0.07, 0.26), (0.085, 0.37), (0.07, 0.46), (0.03, 0.50)], "glow_cyan", 14, lv=2)
    m = moving(r, f"Spule{i}", (s * CORE, (LOW + HIGH) / 2, ARM_Z), p, "Spin", Y, s * 90, "work", "coil cage spins round the core while it discharges", ease=1.5)
    q = Form(m)
    for y in (LOW + 0.11, LOW + 0.31, LOW + 0.51):
        q.hoop((s * CORE, y, ARM_Z), Y, [(0.118, 0), (0.142, 0), (0.142, 0.045), (0.118, 0.045)], "brass", 16, lv=1 if y > LOW + 0.3 else 0)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        q.tube((s * CORE + 0.131 * math.cos(a), LOW + 0.105, ARM_Z + 0.131 * math.sin(a)), (s * CORE + 0.131 * math.cos(a), LOW + 0.565, ARM_Z + 0.131 * math.sin(a)), 0.0085, "iron", 5, lv=1)
    # charge gauge on the front: a light column rises out of its channel
    e, u = front(p, Z1), s * CORE
    ch = plan(p)
    ch.strip([(u - 0.066, Z1 - 0.01), (u - 0.066, Z1 + 0.046), (u + 0.066, Z1 + 0.046), (u + 0.066, Z1 - 0.01),
              (u + 0.044, Z1 - 0.01), (u + 0.044, Z1 + 0.030), (u - 0.044, Z1 + 0.030), (u - 0.044, Z1 - 0.01)], 0.42, 0.955, "graphite", lv=1)
    for x in (u - 0.0575, u + 0.0575):
        e.span((x - 0.0115, x + 0.0115), (0.94, 1.60), (-0.02, 0.028), "graphite", lv=1)
    e.span((u - 0.07, u + 0.07), (1.585, 1.645), (-0.02, 0.032), "safety", lv=1)
    e.span((u - 0.073, u + 0.073), (0.905, 0.945), (0.034, 0.050), "safety")
    for k in range(5):
        e.span((u + 0.060, u + 0.088), (1.03 + k * 0.125, 1.042 + k * 0.125), (-0.015, 0.012 if k % 2 else 0.020), "hull")
    m = moving(r, "Ladestand" + "LR"[i], (u, 0.68, Z1 + 0.012), p, "Slide", Y, 0.60, "power", "charge gauge: the light column climbs while the pylon charges and drops at the jump", ease=0.45,
               also=(("Slide", Y, -0.50, "work", {"ease": 0.8}),))
    front(m, Z1).span((u - 0.036, u + 0.036), (0.43, 0.93), (0.002, 0.020), "glow_cyan", lv=1)
    # name plate over the gauge
    e.plate(cut_rect(u - 0.115, u + 0.115, 1.70, 1.90, 0.03), -0.01, 0.016, "hull", 0.004, lv=1)
    bolts(e, [(u + a, y, 0.016) for a in (-0.092, 0.092) for y in (1.725, 1.875)], Z, 0.010)
    e.span((u - 0.066, u + 0.066), (1.745, 1.855), (0.005, 0.023), "graphite_dark")
    for k in range(i + 1):
        e.span((u - 0.012 + (k - i / 2) * 0.05, u + 0.012 + (k - i / 2) * 0.05), (1.765, 1.835), (0.015, 0.029), "glow_cyan")
    # hoses down the back into the pad
    for k, col in enumerate(("safety", "hose")):
        x = s * (1.545 + 0.055 * k)
        b.line([(x, 1.72 - 0.05 * k, Z0 + 0.01), (x, 1.72 - 0.05 * k, Z0 - 0.075), (x - s * 0.05, 1.10, Z0 - 0.075), (x - s * 0.05, 0.42, Z0 - 0.075), (x - s * 0.10, 0.20, Z0 - 0.19), (x - s * 0.10, 0.20, Z0 - 0.34)], 0.021, col, 0.09, 7)
        b.lathe((x, 1.72 - 0.05 * k, Z0 - 0.004), (0, 0, -1), [(0.036, 0), (0.036, 0.022)], "iron", 8)
    return p


# ------------------------------------------------------------------ claw
def station(s, deg):
    """Point of the claw's middle line, tangent (upwards) and outward normal."""
    cx, cy, a, b = ELLIPSE
    t = math.radians(deg)
    n = Vector((b * math.cos(t), a * math.sin(t))).normalized()
    return Vector((s * (cx + a * math.cos(t)), cy + b * math.sin(t), ARM_Z)), Vector((-s * n.y, n.x, 0)), Vector((s * n.x, n.y, 0))


def band(pen, s, d0, d1, n0, n1, half, color, step=8.0, cut=0.0, lv=0):
    """Bent bar along the claw between the angles d0 and d1, n0..n1 off the middle line (functions of 0..1 or numbers)."""
    count = max(1, round((d1 - d0) / (step * (1, 1.8, 3)[pen.lod])))
    c = cut if pen.lod < 2 else 0.0

    def val(v, t):
        return v(t) if callable(v) else v
    out = []
    for k in range(count + 1):
        t = k / count
        o, _, n = station(s, d0 + (d1 - d0) * t)
        lo, hi, h = val(n0, t), val(n1, t), val(half, t)
        ring = [(lo, -h + c), (lo + c, -h), (hi - c, -h), (hi, -h + c), (hi, h - c), (hi - c, h), (lo + c, h), (lo, h - c)] if c else [(lo, -h), (hi, -h), (hi, h), (lo, h)]
        if s > 0:
            ring.reverse()
        out.append([tuple(o + n * w + Vector((0, 0, z))) for w, z in ring])
    pen.loft(out, color, 0.0, lv=lv)


def claw(r, p, i):
    s = (-1, 1)[i]
    b = Form(p)
    band(b, s, -1.0, CLAW_END, lambda t: -0.085 + 0.025 * t, lambda t: 0.085 - 0.025 * t, lambda t: 0.112 - 0.03 * t, "graphite", 9.0, 0.022, 2)
    # joint: drum on the axle
    x, y = s * JOINT[0], JOINT[1]
    b.lathe((x, y, ARM_Z - 0.185), Z, [(0.10, 0), (0.135, 0.02), (0.135, 0.35), (0.10, 0.37)], "safety", 18, lv=2)
    b.ring((x, y, ARM_Z), Z, 0.12, 0.143, -0.02, 0.02, "graphite", 18)
    # light band towards the traveller, in a dark holder
    band(b, s, 14, 72, lambda t: -0.095 + 0.02 * t, -0.04, 0.052, "graphite_dark", 9.0)
    band(b, s, 16, 70, lambda t: -0.103 + 0.02 * t, -0.062, 0.030, "glow_cyan", 9.0, lv=1)
    for k, (d0, d1) in enumerate(SCALES):
        # radiator under the scale
        band(b, s, d0 + 3.0, d1 - 1.5, 0.045, 0.088, 0.070, "glow_amber", 6.0)
        for j in range(5):
            d = d0 + 4.2 + j * (d1 - d0 - 6.5) / 4
            band(b, s, d - 0.45, d + 0.45, 0.03, 0.098, 0.084, "iron")
        o, t, n = station(s, d0)
        pin = o + n * 0.108
        for z in (-0.066, 0.066):
            q = Form(p, bone_frame(tuple(o + Vector((0, 0, z))), tuple(t), tuple(n), Z if s < 0 else (0, 0, -1)))
            q.plate([(-0.028, 0.045), (0.028, 0.045), (0.016, 0.124), (-0.016, 0.124)], -0.012, 0.012, "graphite_dark")
        m = moving(r, f"Kuehlklappe{3 * i + k}", tuple(pin), p, "Turn", (0, 0, -s), 28, "work", "cooling scales of the claw open after a jump and let the heat out", ease=1.1)
        q = Form(m)
        q.tube(tuple(pin - Vector((0, 0, 0.125))), tuple(pin + Vector((0, 0, 0.125))), 0.013, "chrome", 8)
        band(q, s, d0 + 0.35, d1, 0.108, 0.136, 0.146 - 0.008 * k, "safety", 5.0, 0.008, 2)
        band(q, s, d0 + 3.0, d1 - 2.5, 0.128, 0.142, 0.085, "hull" if k == 1 else "graphite", 7.0)
        for sz in (-1, 1):                  # skirts close the gap at the sides
            band(Form(m, Matrix.Translation((0, 0, sz * (0.134 - 0.008 * k)))), s, d0 + 2.2, d1 - 1.0, 0.070, 0.112, 0.006, "safety", 6.0)
    # cheeks: cable in clips, cover plates with bolts
    for sz in (-1, 1):
        cheek = Form(p, Matrix.Translation((0, 0, sz * 0.092)))
        for d0, d1 in ((17, 33), (36.8, 52), (55, 68)):
            band(cheek, s, d0, d1, -0.038, 0.030, lambda t: 0.024, "hull_dark", 8.0)
            for d in (d0 + 2, d1 - 2):
                o, _, _ = station(s, d)
                bolts(b, [(o.x, o.y, ARM_Z + sz * 0.116)], (0, 0, sz), 0.012)
        run = [station(s, d) for d in (12, 24, 36, 48, 60, 72)]
        b.line([tuple(o - n * 0.055 + Vector((0, 0, sz * (0.122 - 0.0035 * k)))) for k, (o, _, n) in enumerate(run)], 0.011, "safety" if sz > 0 else "hose", 0, 6)
        for d in (15, 34.5, 53.5, 70):
            o, t, n = station(s, d)
            Form(p, bone_frame(tuple(o - n * 0.055), tuple(t), tuple(n), Z if s < 0 else (0, 0, -1))).box((0, 0, (sz if s < 0 else -sz) * 0.112), (0.022, 0.034, 0.052), "iron")
    # arc emitters on the ends of the axle
    for k, dz in enumerate((-0.31, 0.31)):
        z = ARM_Z + dz
        m = moving(r, f"Bogenemitter{2 * i + k}", (x, y, z), p, "Turn", (0, 0, s), 48, "work", "arc emitters lean in and aim at the traveller", ease=5)
        q = Form(m, bone_frame((x, y, z), (-s, 0, 0), Y, (0, 0, -s)))       # u towards the pad, v up, w along the axle
        q.lathe((0, 0, -0.045), Z, [(0.05, 0), (0.066, 0.012), (0.066, 0.078), (0.05, 0.09)], "graphite", 14, lv=1)
        q.plate([(-0.035, 0.03), (0.035, 0.03), (0.028, 0.40), (-0.028, 0.40)], -0.022, 0.022, "hull_dark", 0.005, lv=2)
        q.strut((0.0, 0.10, 0.026), (0.0, 0.36, 0.026), 0.014, 0.012, "safety", Z)
        q.plate([(-0.055, 0.36), (0.045, 0.36), (0.075, 0.40), (0.075, 0.58), (0.045, 0.62), (-0.03, 0.62), (-0.055, 0.585)], -0.062, 0.062, "hull", 0.010, lv=2)
        q.span((-0.063, -0.040), (0.41, 0.57), (-0.045, 0.045), "graphite")
        for j in range(3):
            q.span((-0.071, -0.050), (0.43 + j * 0.045, 0.448 + j * 0.045), (-0.040, 0.040), "hull_dark")
        q.span((-0.034, 0.030), (0.44, 0.54), (-0.0675, 0.0675), "safety")
        q.lathe((0.065, 0.49, 0), X, [(0.055, 0), (0.055, 0.03), (0.046, 0.042)], "graphite_dark", 14, lv=1)
        q.lathe((0.085, 0.49, 0), X, [(0.036, 0), (0.036, 0.024), (0.018, 0.05)], "glow_cyan", 10, lv=1)


# ------------------------------------------------------------------ crown
def polar(rad, deg, y):
    a = math.radians(deg)
    return rad * math.cos(a), y, rad * math.sin(a)


def bridge(pen, y, deg, r0, r1, color="graphite", lv=0):
    """Radial bar over a halo ring."""
    pen.sub(Matrix.Rotation(math.radians(-deg), 4, 'Y')).span((r0, r1), (y - 0.016, y + 0.016), (-0.017, 0.017), color, lv=lv)


def sleeve(pen, rad, deg, y0=3.264, y1=3.336):
    c = polar(rad, deg, 0)
    pen.ring(c, Y, 0.0145, 0.034, y0, y1, "iron", 10)


def crown(r, parent):
    p = r.part("Halo", pivot=(0, 3.23, 0), parent=parent)
    b, f = Form(p), plan(p)
    b.hoop((0, 0, 0), Y, [(1.035, 3.165), (1.06, 3.135), (1.165, 3.135), (1.198, 3.17), (1.198, 3.29), (1.165, 3.322), (1.05, 3.322), (1.035, 3.305)], "graphite", 48, lv=2)
    b.hoop((0, 0, 0), Y, [(1.085, 3.121), (1.145, 3.121), (1.145, 3.15), (1.085, 3.15)], "glow_cyan", 48, lv=1)
    b.hoop((0, 0, 0), Y, [(1.18, 3.212), (1.207, 3.212), (1.207, 3.246), (1.18, 3.246)], "glow_cyan", 48, lv=2)
    for k in range(4):
        d = 45 + 90 * k
        f.sector((0, 0), 1.022, 1.218, d - 8, d + 8, 3.112, 3.338, "safety", 8, lv=1)
        f.sector((0, 0), 1.06, 1.224, d - 4.5, d + 4.5, 3.18, 3.346, "graphite", 9)
        q = b.sub(Matrix.Rotation(math.radians(-d), 4, 'Y'))
        q.span((0.985, 1.10), (3.276, 3.327), (-0.026, 0.026), "graphite")
        sleeve(b, RODS[0], d)
        for a in (-6.2, 6.2):
            bolts(b, [polar(1.19, d + a, 3.338), polar(1.05, d + a, 3.338)], Y, 0.012)
    for d in (90, 270):                     # feeders on top
        f.sector((0, 0), 1.05, 1.18, d - 13, d + 13, 3.31, 3.40, "hull_dark", 8, lv=1)
        f.sector((0, 0), 1.075, 1.155, d - 9, d + 9, 3.39, 3.418, "graphite", 9)
        for a in (-6, 0, 6):
            b.lathe(polar(1.115, d + a, 3.41), Y, [(0.017, 0), (0.017, 0.03), (0.010, 0.045)], "glow_amber", 8)
    for q in range(4):                      # cover plates on top between the clamps
        for a0, a1, col in ((8, 21, "hull_dark"), (22, 34, "hull"), (56.5, 74, "hull")):
            f.sector((0, 0), 1.068, 1.152, 90 * q + a0, 90 * q + a1, 3.306, 3.333, col, 7)
            for a in (a0 + 1.8, a1 - 1.8):
                bolts(b, [polar(1.11, 90 * q + a, 3.333)], Y, 0.011)
        for a in range(10, 36, 5):          # cooling teeth on the outside
            f.sector((0, 0), 1.185, 1.211, 90 * q + a - 0.9, 90 * q + a + 0.9, 3.256, 3.284, "hull_dark", 9)
            f.sector((0, 0), 1.185, 1.211, 90 * q + 90 - a - 0.9, 90 * q + 90 - a + 0.9, 3.256, 3.284, "hull_dark", 9)
    for d in (0, 180):
        f.sector((0, 0), 1.026, 1.217, d - 5, d + 5, 3.125, 3.332, "hull_dark", 10)
    for s in (-1, 1):
        # collar where the claw takes the crown, stays to the front and the back
        e, t, n = station(s, CLAW_END - 5)
        w = b.sub(bone_frame(tuple(e), tuple(t), tuple(n), (0, 0, -s)))
        w.span((-0.05, 0.05), (-0.085, 0.085), (-0.105, 0.105), "safety", 0.008, lv=1)
        o = station(s, 57)[0]
        for zz, d, col in ((0.07, -5, "hull"), (-0.07, -43, "hull")):
            d = d if s > 0 else 180 - d
            q = polar(1.115, d, 3.20)
            b.strut((o.x, o.y, o.z + zz), q, 0.05, 0.036, col, Y, 0.0, 1)
        b.line([(s * 1.30, 3.09, ARM_Z - 0.10), (s * 1.19, 3.36, ARM_Z - 0.20), polar(1.13, 248 if s < 0 else 292, 3.42), polar(1.115, 259 if s < 0 else 281, 3.37)], 0.015, "safety", 0.10, 6)
    # three carriages, each hanging on four rods in the one above
    below = p
    for k in range(3):
        q0, q1 = FRAMES[k]
        m = moving(r, f"Halokranz{k}", (0, 3.21, 0), below, "Slide", Y, -STROKE, "work", "carriages of the halo come down over the traveller, one out of the other", ease=3)
        g = Form(m)
        top = 3.272 if k == 2 and r.lod == 1 else 3.25      # level 1 has no posts under its spokes
        g.hoop((0, 0, 0), Y, [(q0, 3.17), (q1, 3.17), (q1, top), (q0, top)], "hull_dark", 48 if k < 1 else 40, lv=1)
        rods, bars = (45, 0) if k % 2 == 0 else (0, 45)
        for j in range(4):
            c = polar(RODS[k], rods + 90 * j, 0)
            g.tube((c[0], 3.20, c[2]), (c[0], 3.545, c[2]), 0.0110, "chrome", 8)
            g.lathe((c[0], 3.548, c[2]), Y, [(0.019, -0.008), (0.019, 0.006), (0.012, 0.012)], "safety", 8)
            d = bars + 90 * j
            g.sub(Matrix.Rotation(math.radians(-d), 4, 'Y')).span((q0 - 0.008, q1 + 0.006), (3.2465, 3.306), (-0.022, 0.022), "graphite")
            if k < 2:
                bridge(g, 3.298, d, RODS[k + 1] + 0.024, RODS[k] + 0.004)
                sleeve(g, RODS[k + 1], d)
            else:
                g.sub(Matrix.Rotation(math.radians(-d), 4, 'Y')).span((0.05, 0.541), (3.262, 3.3145), (-0.017, 0.017), "graphite", lv=1)
        i0, i1 = RINGS[k]
        speed = ((25, 60, 170), (-30, -80, -230), (40, 110, 320))[k]
        n = moving(r, f"Haloring{k}", (0, 3.21, 0), m, "Spin", Y, speed[0], "power", "halo rings idle, run up when somebody steps up and race during the jump", ease=1.2,
                   also=(("Spin", Y, speed[1], "door", {"ease": 0.9}), ("Spin", Y, speed[2], "work", {"ease": 2.0})))
        ring(n, i0, i1, k)
        below = m
    g = Form(below)
    g.lathe((0, 3.275, 0), Y, [(0.055, 0), (0.075, 0.012), (0.075, 0.055), (0.05, 0.075)], "graphite", 14, lv=1)
    g.lathe((0, 3.235, 0), Y, [(0.034, 0), (0.034, 0.05)], "safety", 10)
    m = moving(r, "Fokus", (0, 3.24, 0), below, "Swell", Y, 0.25, "work", "focus crystal flares over the traveller", ease=6)
    Form(m).lathe((0, 3.055, 0), Y, [(0.0, 0), (0.05, 0.08), (0.062, 0.125), (0.03, 0.185)], "glow_cyan", 8, lv=1)


def ring(part, i0, i1, k):
    b, f = Form(part), plan(part)
    w = i1 - i0
    b.hoop((0, 0, 0), Y, [(i0 + 0.012, 3.172), (i1 - 0.012, 3.165), (i1, 3.178), (i1, 3.232), (i1 - 0.012, 3.245), (i0 + 0.012, 3.245), (i0, 3.232), (i0, 3.19)], ("hull", "hull_dark", "hull")[k], 48 if k == 0 else 40, lv=2)
    b.hoop((0, 0, 0), Y, [(i0 + w * 0.36, 3.156), (i0 + w * 0.62, 3.156), (i0 + w * 0.62, 3.19), (i0 + w * 0.36, 3.19)], "glow_cyan", 40, lv=2 if k == 0 else 1)
    n = (12, 9, 6)[k]
    for j in range(n):
        d = 360 / n * j
        f.sector((0, 0), i0 + 0.026, i1 - 0.026, d - 80 / n, d + 80 / n, 3.161, 3.253 - 0.003 * (j % 2), "safety" if j % 3 == 0 else "graphite", 10, lv=1 if j % 3 == 0 and k < 2 else 0)
        c = polar(i0 + w * 0.5, d, 3.148)
        b.lathe((c[0], 3.147, c[2]), Y, [(0.015, 0), (0.022, 0.018)], "glow_cyan", 8)
