"""f07 leviathan · head: skull, gullet mouth, petals, milling rings, valve, eyes, sails, feeding arms, seat, stage parts of the maw."""
import math

from mathutils import Matrix, Vector

import fahrzeug_kit as V
from f07_form import (AXIS_Y, BONE, FIT, GLOW, HOT, NIGHT, SIDES, axis_frame, bump, clamp, ease, fang, loops, mir, out, oval, pick, polar, sheet, tone,
                      tube, turned)
from fahrzeug_kit import X, Y, Z

# ------------------------------------------------------------------ measures
HINGE_R, HINGE_Z = 7.62, 21.95                           # petals: joint circle in front of the lip
NOSE_R, NOSE_Z = 0.62, 34.35
PETALS = 8
SPLIT = 0.56                                             # share of the petal's length at its second joint
RINGS = (("Mahlkranz0", 18.7, 6.25), ("Mahlkranz1", 15.7, 5.55), ("Mahlkranz2", 13.1, 4.85))
VALVE_Z, VALVE_R, VALVES = 10.7, 4.62, 6
CORE_Z = 4.7
EYE_A, EYE_Z, EYE_R = 24.0, 15.0, 1.75
SAIL_Z, SAIL_A = 9.6, 4.0
ARM_A, ARM_Z, ARM_LINKS = -66.0, 16.6, 6
SEAT_Z = 13.3

_HEAD = V.monotone([                                     # z: top, side, bottom radius of the skull
    (20.6, 8.25, 8.25, 8.25), (18.5, 8.75, 8.9, 8.45), (15.5, 9.20, 9.7, 8.55), (12.0, 9.45, 10.3, 8.5), (8.0, 9.35, 10.2, 8.1),
    (4.8, 8.95, 9.2, 7.4), (2.0, 8.40, 8.2, 6.8), (-3.0, 7.9, 7.6, 6.3)])
_THROAT = V.monotone([(20.2, 6.95), (18.0, 6.65), (15.0, 5.98), (12.5, 5.30), (10.0, 5.02), (6.5, 5.55), (3.2, 6.55)])


def head_r(z, a):
    r = oval(a, *_HEAD(z))
    r += 1.30 * bump(a, 90, 13) * ease((11.0 - z) / 6.0)                                     # crest behind the seat
    r += 1.25 * (bump(a, 47, 10) + bump(a, 133, 10)) * ease((20.3 - z) / 6.0)                # brows, they end in the points of the nape
    r += 0.60 * (bump(a, 4, 10) + bump(a, 176, 10)) * ease((17 - z) / 6.0)                   # cheek keels that carry the sails
    r += 0.55 * (bump(a, -90, 13)) * ease((20.0 - z) / 5.0)                                  # chin keel
    return r


# five growth rings of the skull: z of their front seams, slant (crown further back than the chin), points over crest and brows
SEAMS = ((20.55, 0.0, 0.0), (17.4, 0.9, 0.5), (13.0, 1.7, 1.0), (8.2, 1.9, 1.8), (3.2, 0.5, 3.2))
LIFT = (0.42, 0.60, 0.75, 0.85)
GROOVE = 0.42


def seam(i, a):
    z, slant, points = SEAMS[i]
    return z - slant * math.sin(math.radians(a)) - points * (0.9 * bump(a, 90, 13) + bump(a, 47, 11) + bump(a, 133, 11) + 0.45 * bump(a, 0, 14) + 0.45 * bump(a, 180, 14))


def on_head(z, a):
    """Radius of the drawn skin (growth rings included)."""
    for i in range(4):
        z0, z1 = seam(i, a) - (GROOVE if i else 0.0), seam(i + 1, a)
        if z >= z1 or i == 3:
            return head_r(z, a) + LIFT[i] * clamp((z0 - z) / (z0 - z1)) ** 1.5
    return head_r(z, a)


def skull(r, b):
    lod = r.lod
    rows, colors = [], []
    steps = ((0.0, 0.12, 0.30, 0.50, 0.70, 0.85, 0.95, 1.0), (0.0, 0.40, 0.80, 1.0), (0.0, 0.88, 1.0))[lod]
    for i in range(4):
        for j, f in enumerate(steps):
            def row(a, i=i, f=f):
                z0, z1 = seam(i, a) - (GROOVE if i else 0.0), seam(i + 1, a)
                z = z0 + (z1 - z0) * f
                return polar(head_r(z, a) + LIFT[i] * f ** 1.5, a, z)
            rows.append(row)
            g = f if j == len(steps) - 1 else (f + steps[j + 1]) / 2

            def color(a, i=i, g=g):
                belly, ridge = bump(a, -90, 60), bump(a, 90, 13) + bump(a, 47, 9) + bump(a, 133, 9)
                return tone(0.06 + 0.42 * g ** 2.2 + (0.42 if g > 0.92 else 0.14 if g > 0.82 else 0.0) + 0.20 * belly + 0.16 * ridge * g)
            colors.append(color if j < len(steps) - 1 else tone(0.95))
        if lod < 2:                                                  # the ring lifts off: rounded edge, glowing seam below it
            rows.append(lambda a, i=i: polar(head_r(seam(i + 1, a), a) + LIFT[i] - 0.30, a, seam(i + 1, a) + 0.10))
            colors.append(lambda a, i=i: NIGHT)
    if lod == 2:
        colors[-1] = NIGHT
    # rear face, gullet wall from the back to the lip
    ribs = 8
    half = 180 / 80                                                  # veins are one face wide, their middle is the middle of a face

    def twist(z):                                                    # the grid itself winds, so the veins run as smooth spirals
        return 26 * math.sin(math.pi * clamp((19.8 - z) / 16.2)) if lod < 2 else 0.0

    def wall(z, extra=0.0):
        return lambda a: polar(_THROAT(z)[0] + extra + (0.16 * math.cos(math.radians(ribs * (a - half))) if lod == 0 else 0.0), a + twist(z), z)

    def vein(z):
        return lambda a: GLOW if lod == 0 and math.cos(math.radians(ribs * (a - half))) > 0.86 else NIGHT
    rows.append(lambda a: polar(max(head_r(4.4, a) * 0.84, 6.95), a, 3.9 + 0.45 * (seam(4, a) - 3.2)))
    colors.append(GLOW if lod < 2 else NIGHT)
    rows.append(lambda a: polar(max(head_r(4.4, a) * 0.81, 6.70), a, 3.8 + 0.30 * (seam(4, a) - 3.2)))
    colors.append(NIGHT)
    for z in ((3.6, 5.2, 7.0, 8.8, 10.4, 12.0, 13.6, 15.2, 16.8, 18.4, 19.8), (3.6, 8.0, 12.0, 16.0, 19.8), (3.6, 11.0, 19.8))[lod]:
        rows.append(wall(z))
        colors.append(vein(z + 0.8))
    if lod < 2:
        rows += [lambda a: polar(7.02, a, 20.5), lambda a: polar(7.30, a, 20.92), lambda a: polar(7.75, a, 20.98), lambda a: polar(8.10, a, 20.82)]
        colors[-1] = tone(0.55)
        colors += [tone(0.4), tone(0.92), tone(0.98), tone(0.80)]
    else:
        rows.append(lambda a: polar(7.4, a, 20.95))
        colors.append(tone(0.9))
    loops(b, rows, (80, 40, 20), colors)
    organs(r, b, [(z, a, q) for a in (-27, 207) for z, q in ((16.6, 0.50), (12.7, 0.62), (9.7, 0.66), (6.6, 0.50))])
    for a in (47, 133):                                              # the lateral lines run along the brows to the nape
        for i in (1, 2, 3):
            z0, z1 = seam(i, a) - GROOVE, seam(i + 1, a)
            pts = [(f, w) for f, w in ((0.10, 0.03), (0.22, 0.15), (0.45, 0.21), (0.68, 0.15), (0.84, 0.03))]
            tube(b, [(*polar(on_head(z0 + (z1 - z0) * f, a) + 0.02, a, z0 + (z1 - z0) * f), w) for f, w in pts], GLOW, (8, 5, 3), (2, 1, 1), 0.8, up=out(a), lv=1)


def organs(r, b, places):
    """Light organs: small domes in a dark lid."""
    for z, a, q in places:
        e = 0.05
        p = polar(on_head(z, a), a, z)
        n = (polar(on_head(z, a + 0.5), a + 0.5, z) - polar(on_head(z, a - 0.5), a - 0.5, z)).cross(polar(on_head(z + e, a), a, z + e) - polar(on_head(z - e, a), a, z - e)).normalized()
        n = n if n.dot(out(a)) > 0 else -n
        turned(b, p, n, [(0, -0.4, NIGHT), (q * 1.35, -0.4, NIGHT), (q * 1.22, 0.10, tone(0.9)), (q * 0.92, 0.14, GLOW), (q * 0.72, 0.30, HOT), (0, 0.42, HOT)], (14, 8, 5), lv=1, squash=(2.1, 0.75))


# ------------------------------------------------------------------ seat
def ground_y(z, half=1.75):
    return AXIS_Y + max(on_head(z + dz, 90 + da) * math.sin(math.radians(90 + da)) for dz in (-half, 0, half) for da in (-9, 0, 9))


FLOOR_Y = ground_y(SEAT_Z) + 0.12                        # the rider kneels on it
SEAT = Vector((0, FLOOR_Y + 0.2 / FIT + 0.02, SEAT_Z))   # Sitzpunkt: the game puts the soles 0.2 m below it


def of_rider(x, y, z):
    """Point given in game metres from the seat point."""
    return SEAT + Vector((x, y, z)) / FIT


REIN = of_rider(0, 0.60, 0.74)
GRIP = of_rider(0.34, 0.66, 0.46)


def nest(r, b):
    """Shell nest on the forehead: a floor to kneel on, a rolled rim that is open to the front, a high shell behind the back."""
    f = FLOOR_Y
    turned(b, (0, f, SEAT_Z), Y, [(0, -1.7, NIGHT), (3.15, -1.7, tone(0.25)), (2.75, -0.55, tone(0.45)), (2.35, 0.02, tone(0.7)), (2.05, 0.22, tone(0.95)), (1.80, 0.20, tone(0.6)),
                                  (1.66, 0.0, NIGHT), (0, 0.0, NIGHT)], (36, 20, 9))

    def back(u, v):
        a = math.radians(-112 + 224 * u)
        q = 1.98 - 0.35 * v * v
        h = 0.05 + (0.95 + 1.15 * math.cos(a / 1.35) ** 2) * v
        return Vector((math.sin(a) * q, f + h, SEAT_Z - math.cos(a) * q - 0.50 * v * v))
    sheet(b, back, (12, 7, 3), (6, 3, 2), lambda u, v: 0.34 - 0.14 * v, lambda u, v: GLOW if r.lod == 0 and abs(u - 0.5) < 0.05 and 0.25 < v < 0.85 else tone(0.25 + 0.75 * v),
          lambda u, v: tone(0.18 + 0.2 * v), centre=(0, f + 1, SEAT_Z), mu=((0.5, 0.045),), w=(0.07, 0.12))
    # cushion between the shins
    turned(b, (0, f - 0.05, SEAT_Z - 0.28 / FIT), Y, [(0, -0.05, tone(0.35)), (0.20, -0.05, tone(0.35)), (0.17, 0.14, tone(0.5)), (0.10, 0.19, tone(0.6)), (0, 0.21, tone(0.6))], (12, 8, 4), lv=1)


def reins(r, g):
    """Steering lens on a stalk with two horns to hold."""
    foot = Vector((0, FLOOR_Y - 0.1, SEAT_Z + 1.46))
    tube(g, [(*foot, 0.17), (*(foot + Vector((0, 0.40, 0.12))), 0.10), (*(REIN - Vector((0, 0.16, -0.02))), 0.10)], tone(0.75), (10, 6, 4), (3, 2, 1), up=X)
    turned(g, REIN, (0, 0.55, -0.85), [(0, -0.20, GLOW), (0.17, -0.15, GLOW), (0.24, 0.0, HOT), (0.17, 0.11, HOT), (0, 0.15, HOT)], (18, 10, 5))
    turned(g, REIN, (0, 0.55, -0.85), [(0.21, -0.06, tone(0.9)), (0.31, -0.05, tone(0.95)), (0.34, 0.01, tone(0.95)), (0.30, 0.06, tone(0.8)), (0.21, 0.05, tone(0.6))], (20, 12, 6), lv=1, ring=True)
    for s in (-1, 1):
        q = mir(GRIP, s)
        tube(g, [(*(REIN + Vector((s * 0.27, -0.02, 0.0))), 0.06), (*(REIN + Vector((s * 0.42, 0.02, -0.12))), 0.055), (*q, 0.05), (*(q + Vector((s * 0.05, 0.17, -0.03))), 0.03)],
             lambda t: GLOW if t > 0.9 else tone(0.85), (8, 5, 4), (3, 2, 1), lv=1)


# ------------------------------------------------------------------ petals of the maw
def spine(v):
    """(radius, z) of a petal's middle line, v = 0 at the joint, 1 at the nose."""
    p0, p1, p2 = (HINGE_R, HINGE_Z), (HINGE_R + 0.35, 28.4), (NOSE_R, NOSE_Z)
    a, b, c = (1 - v) ** 2, 2 * v * (1 - v), v * v
    return a * p0[0] + b * p1[0] + c * p2[0], a * p0[1] + b * p1[1] + c * p2[1]


def petal_angle(k):
    return 90.0 - 45.0 * k                               # 0 = top, clockwise seen from behind (to the right)


def petal_axis(k):
    """+ opens the petal outwards."""
    return tuple(Vector(Z).cross(out(petal_angle(k))).normalized())


def petal_joint(k, tip=False):
    q, z = spine(SPLIT) if tip else (HINGE_R, HINGE_Z)
    return polar(q, petal_angle(k), z)


def petal(r, g, k, tip):
    a0 = petal_angle(k)
    v0, v1 = (SPLIT + 0.018, 1.0) if tip else (0.0, SPLIT - 0.018)

    def fn(u, v):
        s = 2 * u - 1
        arch = 0.055 * (1 - s * s)                       # the joint is an arch: a scale over the next one
        t = (v0 + arch) + (v1 - v0 - arch) * v if tip else v0 + (v1 + arch - v0) * v
        q, z = spine(t)
        half = 22.5 - math.degrees(0.20 / q)
        round_off = 1.0 if tip else 0.88 + 0.12 * ease(t / 0.10)                            # narrow root at the joint
        keel = 0.42 * max(0.0, 1 - abs(s) * 1.9) ** 1.3 * math.sin(math.pi * clamp(0.12 + t * 0.86)) ** 0.6
        return polar(q + 0.20 * (1 - s * s) + keel, a0 + s * half * round_off, z)

    def skin(u, v):
        t, s = v0 + (v1 - v0) * v, abs(2 * u - 1)
        if s < 0.05 and (0.20 < t < 0.94 or r.lod == 2):
            return GLOW
        edge = max(ease((s - 0.72) / 0.28), ease((v - 0.82) / 0.18) if not tip else 0.0)
        return tone(0.05 + 0.50 * t ** 1.5 + 0.55 * edge)

    def inner(u, v):
        s = abs(2 * u - 1)
        return GLOW if r.lod == 0 and 0.36 < s < 0.62 and 0.1 < v < 0.9 else tone(0.30) if s > 0.8 else NIGHT
    thick = (lambda u, v: 0.52 - 0.22 * v) if tip else (lambda u, v: 0.66 - 0.14 * v)
    sheet(g, fn, (8, 4, 2), (6, 3, 2), thick, skin, inner, centre=(0, AXIS_Y, 25), mu=((0.5, 0.018),), w=(0.08, 0.06), far=(0.0, 0.5, 1.0) if tip else (0.0, 0.12, 0.475, 0.525, 0.88, 1.0))
    n = out(a0)
    if not tip:                                          # joint roll in front of the lip
        c, along = petal_joint(k), Vector(petal_axis(k))
        turned(g, c - n * 0.05, along, [(0, -1.75, tone(0.7)), (0.26, -1.62, tone(0.9)), (0.36, -0.9, tone(0.55)), (0.40, 0, tone(0.55)), (0.36, 0.9, tone(0.9)), (0.26, 1.62, tone(0.7)), (0, 1.75, tone(0.7))], (12, 7, 4), lv=1)
    # combs of teeth on the inside: they rake the ground towards the rings
    for v, h in ((0.15, 1.0), (0.42, 1.35), (0.68, 1.25), (0.90, 0.95)) if not tip else ((0.14, 0.95), (0.42, 0.72), (0.68, 0.42)):
        for e in (-1, 1):
            u = 0.5 + e * 0.32
            p = fn(u, v)
            d = -out(a0 + e * 8) + Vector((0, 0, -0.55))
            fang(g, p - out(a0 + e * 8) * 0.24, d, Vector((0, 0, -0.35)), h, 0.24 if not tip else 0.17, BONE, n=(6, 4, 3), lv=1 if (e > 0) == (v < 0.5) or not tip else 0, up=n.cross(Vector(Z)), sink=0.18)


# ------------------------------------------------------------------ rings, valve, core
def mill(r, g, i):
    """Milling rings: teeth that lean in turning direction, outer ring coarse, inner ring fine with a spiral of blades."""
    name, z, q = RINGS[i]
    c, turn = Vector((0, AXIS_Y, z)), (1, -1, 1)[i]
    wide = (0.95, 0.80, 0.70)[i]
    turned(g, c, Z, [(q - 0.62, -wide * 0.55, NIGHT), (q - 0.30, -wide * 0.80, tone(0.45)), (q, -wide * 0.35, tone(0.7)), (q + 0.02, wide * 0.30, tone(0.95)), (q - 0.28, wide * 0.80, tone(0.6)),
                     (q - 0.66, wide * 0.52, GLOW)], (48, 26, 12), ring=True)
    count = (12, 16, 9)[i]
    if r.lod == 2:
        count = (6, 0, 4)[i]
    for k in range(count):
        a = 360.0 * k / count
        n, t = out(a), out(a + 90 * turn)
        root = c + n * (q - 0.52) + Vector((0, 0, wide * 0.25))
        if i < 2:
            fang(g, root, -n + t * 0.35 + Vector((0, 0, (0.75, 0.35)[i])), t * 0.45, (2.1, 1.35)[i], (0.36, 0.25)[i], tone(0.97), GLOW if i == 0 else None, (7, 4, 3), 2 if i == 0 else 1, up=Z)
        else:
            def blade(u, v, a=a):
                return polar(q - 0.45 - 2.35 * v, a + turn * 58 * v ** 1.2 + (u - 0.5) * (30 - 6 * v), z + 0.1 + 0.55 * v + 0.35 * (u - 0.5))
            sheet(g, blade, (3, 2, 1), (5, 3, 1), lambda u, v: 0.20 - 0.08 * v, lambda u, v: GLOW if v > 0.86 else tone(0.35 + 0.6 * v), NIGHT, look=Z, w=(0.2, 0.08))


def valve_angle(k):
    return 90.0 + 360.0 / VALVES * k


def valve_axis(k):
    """+ swings the flap back into the gullet (open)."""
    return tuple(out(valve_angle(k)).cross(Vector(Z)).normalized())


def valve(r, g, k):
    a0 = valve_angle(k)

    def fn(u, v):
        s = 2 * u - 1
        q = VALVE_R - 0.12 - (VALVE_R - 0.42) * v
        half = 180.0 / VALVES - math.degrees(0.10 / q)
        return polar(q / math.cos(math.radians(half * s * 0.6)), a0 + s * half * (0.86 + 0.14 * ease(v / 0.2)), VALVE_Z - 1.25 * v - 0.35 * math.sin(math.pi * v) * (1 - s * s))
    sheet(g, fn, (4, 2, 1), (5, 3, 1), lambda u, v: 0.24 - 0.10 * v, lambda u, v: GLOW if abs(2 * u - 1) < 0.14 and 0.2 < v < 0.9 else tone(0.22 + 0.4 * v), NIGHT, look=Z, mu=((0.5, 0.06),), w=(0.12, 0.10), lv=1)


def core(r, g):
    """The sun of the gullet: light in a cage of six bone hoops."""
    c = Vector((0, AXIS_Y, CORE_Z))
    turned(g, c, Z, [(0, -1.9, GLOW), (0.95, -1.62, GLOW), (1.65, -0.9, GLOW), (1.92, 0.0, HOT), (1.65, 0.9, HOT), (0.95, 1.62, HOT), (0, 1.9, HOT)], (22, 12, 7))
    for k in range(pick(r.lod, 5, 4, 0)):
        a = 360 / pick(r.lod, 5, 4) * k
        n = out(a)
        tube(g, [(*(c + n * math.sin(math.radians(t)) * 2.12 + Vector((0, 0, -math.cos(math.radians(t)) * 2.12))), 0.17) for t in (12, 50, 90, 130, 168)], tone(0.9), (6, 4, 3), (2, 1, 1), 0.6, up=n.cross(Vector(Z)), lv=1)


# ------------------------------------------------------------------ eyes
def eye_centre(s):
    return mir(polar(head_r(EYE_Z, EYE_A) + 0.30, EYE_A, EYE_Z), s)


def eye_axes(s):
    """(out, up) of the eye."""
    w = Vector((math.cos(math.radians(EYE_A)), math.sin(math.radians(EYE_A)), 0.30)).normalized()
    v = Vector((0, 0, 1)).cross(w).normalized()
    v = (v if v.y > 0 else -v)
    v = Matrix.Rotation(math.radians(-13), 3, w) @ v                     # the lids fall towards the nose: a stern look
    return mir(w, s), mir(v, s)


def lid_axis(s, upper):
    """+ closes the lid."""
    w, v = eye_axes(s)
    return tuple((v.cross(w) if upper else -v.cross(w)).normalized())


def socket(r, b, s):
    c, (w, _) = eye_centre(s), eye_axes(s)
    e = EYE_R
    turned(b, c, w, [(e + 0.24, -1.3, NIGHT), (e + 1.25, -1.5, tone(0.12)), (e + 1.00, -0.42, tone(0.18)), (e + 0.72, 0.06, tone(0.42)), (e + 0.50, 0.20, tone(0.95)), (e + 0.36, 0.04, NIGHT), (e + 0.31, -0.4, NIGHT)],
           (36, 18, 8), ring=True, squash=(1.10, 1.0))


def eye(r, g, s):
    """Ball with a slit pupil in a burning iris; it turns in its lids."""
    c, (w, _), e = eye_centre(s), eye_axes(s), EYE_R
    rows = [(0, -e, NIGHT)] + [(e * math.sin(math.radians(t)), -e * math.cos(math.radians(t)), NIGHT if t < 126 else GLOW if t < 156 else HOT) for t in ((30, 60, 90, 112, 126, 136, 146, 156, 168) if r.lod == 0 else (45, 90, 126, 156))] + [(0, e, HOT)]
    turned(g, c, w, rows, (28, 16, 7))
    if r.lod < 2:
        up = eye_axes(s)[1]
        pts = [(*(c + (w * math.cos(math.radians(t)) + up * math.sin(math.radians(t))) * (e + h)), q) for t, q, h in ((-50, 0.03, -0.22), (-42, 0.09, 0.02), (-24, 0.15, 0.03), (0, 0.20, 0.03), (24, 0.15, 0.03), (42, 0.09, 0.02), (50, 0.03, -0.22))]
        tube(g, pts, NIGHT, (6, 4, 3), (1, 1, 1), 0.7, up=w, lv=1)


def lid(r, g, s, upper):
    """Quarter shell round the eyeball, open at rest; it turns about the ball's centre, so it can never cut it."""
    c, (w, v) = eye_centre(s), eye_axes(s)
    v = v if upper else -v
    f = w.cross(v).normalized()

    def fn(a, b):
        t = math.radians((33 if upper else 40) + (72 if upper else 53) * b)      # height over the eye's equator: lash line when open
        q = math.radians(-74 + 148 * a)
        return c + (f * math.sin(q) + (w * math.cos(t) + v * math.sin(t)) * math.cos(q)) * (EYE_R + 0.24)
    sheet(g, fn, (8, 5, 2), (5, 3, 1), 0.15, lambda a, b: tone(1.0 - 0.75 * b), NIGHT, centre=c, w=(0.08, 0.12), lv=1)


# ------------------------------------------------------------------ head sails
def sail_joint(s):
    return mir(polar(head_r(SAIL_Z, SAIL_A) + 0.95, SAIL_A, SAIL_Z), s)


SAIL_X0 = sail_joint(1).x
SAIL_X1, SAIL_BEND = 17.05, 14.0


def sail(r, g, s, outer):
    """Broad sail behind the eye; its outer third is a part of its own that trims finer."""
    y0 = sail_joint(1).y
    x0, x1 = (SAIL_BEND + 0.14, SAIL_X1) if outer else (SAIL_X0 + 0.15, SAIL_BEND - 0.14)

    def plan(x):
        t = clamp((x - SAIL_X0) / (SAIL_X1 - SAIL_X0))
        return SAIL_Z + 3.1 - 9.0 * t ** 1.9, SAIL_Z - 3.0 - 4.2 * t ** 1.5, y0 + 1.3 * t - 2.4 * t ** 3

    def fn(u, v):
        x = x0 + (x1 - x0) * u
        a, b, y = plan(x)
        return Vector((x * s, y + 0.35 * math.sin(math.pi * v) * (1 - u if outer else 1), a + (b - a) * v))

    def skin(u, v):
        t = (x0 + (x1 - x0) * u - SAIL_X0) / (SAIL_X1 - SAIL_X0)
        if r.lod < 2 and any(abs(v - c) < 0.022 for c in (0.30, 0.62)) and 0.05 < t < 0.93:
            return GLOW
        return tone(0.10 + 0.55 * v + 0.35 * t)
    thick = lambda u, v: (0.62 - 0.40 * clamp((x0 + (x1 - x0) * u - SAIL_X0) / (SAIL_X1 - SAIL_X0))) * (0.55 + 0.45 * math.sin(math.pi * v ** 0.6))  # noqa: E731
    sheet(g, fn, (6, 3, 2), (8, 5, 2), thick, skin, lambda u, v: tone(0.45 + 0.4 * v), look=Y, mv=((0.30, 0.02), (0.62, 0.02)), w=(0.08, 0.06))
    if not outer:
        c = sail_joint(s)
        tube(g, [(c.x - s * 0.05, c.y, c.z + 2.2, 0.16), (c.x, c.y, c.z + 1.3, 0.46), (c.x, c.y, c.z - 1.3, 0.50), (c.x - s * 0.05, c.y, c.z - 2.6, 0.16)], tone(0.6), (10, 6, 4), (3, 2, 1))


# ------------------------------------------------------------------ feeding arms
def arm_points(s):
    p = polar(head_r(ARM_Z, ARM_A) + 0.80, ARM_A, ARM_Z)
    rel = [(0, 0, 0), (0.60, -1.00, -2.35), (1.00, -1.35, -4.90), (1.20, -1.35, -7.25), (1.20, -1.05, -9.35), (1.05, -0.75, -11.2), (0.80, -0.30, -13.2)]
    return [mir(p + Vector(q), s) for q in rel]


ARM_W = (0.86, 0.80, 0.72, 0.63, 0.53, 0.42, 0.10)


def arm(r, g, s, i):
    """Link of the feeding arm: a horn of shell with a glowing joint and two rakes on its inside (they face the ground when it reaches out)."""
    p = arm_points(s)
    a, b = p[i], p[i + 1]
    d, L = (b - a).normalized(), (b - a).length
    w0, w1 = ARM_W[i], ARM_W[i + 1]
    last = i == ARM_LINKS - 1
    side = Vector(X)
    under = side.cross(d).normalized()
    under = under if under.y < 0 else -under
    pts = [(*(a + d * L * t), q) for t, q in (((0.0, w0 * 0.70), (0.16, w0 * 1.0), (0.42, w0 * 0.92), (0.74, w1 * 1.0), (0.90, w1 * 0.72)) if not last else ((0.0, w0 * 0.7), (0.18, w0), (0.55, w0 * 0.62), (1.0, 0.04)))]
    if i == 0:                                                       # ball that sits in the socket's field and turns about its own middle
        pts = [(*(a + d * h), q) for h, q in ((-1.10, 0.10), (-0.86, 0.72), (-0.35, 1.10), (0.20, 1.12), (0.72, 0.86))] + pts[2:]
    tube(g, pts, lambda t: (GLOW if (t < 0.07 if i else 0.36 < t < 0.44) or 0.88 < t and last else tone(0.18 + 0.7 * t)), (10, 6, 4), (3 if i else 2, 2 if i else 1, 1), 1.12 if i else 1.0, up=under)
    for t, h in ((0.34, 1.0), (0.70, 0.8)):
        base = a + d * L * t + under * (w0 * (0.85 - 0.25 * t))
        fang(g, base, under + d * 0.15, d * 0.55, (1.15 - 0.10 * i) * h, 0.20 - 0.015 * i, BONE, None, (6, 4, 3), 1, up=side, sink=0.2)


def arm_socket(r, b, s):
    c = arm_points(s)[0]
    n = mir(out(ARM_A), s)
    turned(b, c - n * 1.05, n, [(1.05, -0.7, NIGHT), (1.75, -0.7, tone(0.3)), (1.55, 0.15, tone(0.7)), (1.30, 0.36, tone(0.98)), (1.10, 0.25, GLOW), (1.02, -0.1, NIGHT)], (22, 12, 6), ring=True, lv=1)


# ------------------------------------------------------------------ stage parts of the maw
def crown(r, g):
    """Stage 1: eight horns between the petals, a crown round the bud and rakes round the open flower."""
    for k in range(8):
        a = 22.5 + 45 * k
        low = a in (292.5, 247.5)                                    # there the feeding arms pass
        pts = [(*polar(8.1, a, 19.4), 0.42), (*polar(9.55, a, 20.4), 0.68), (*polar(10.75, a, 22.6), 0.50), (*polar(11.35 if not low else 10.6, a, 25.1), 0.28), (*polar(11.3 if not low else 10.2, a, 27.4 if not low else 26.2), 0.05)]
        n = out(a + 90)
        tube(g, pts, lambda t: GLOW if t > 0.90 else tone(0.10 + 0.92 * t), (10, 6, 4), (4, 2, 1), 1.25, up=out(a))
        if r.lod < 2:
            for e in (-1, 1):
                fang(g, polar(9.4, a + e * 3.4, 20.3), out(a) * 0.5 + n * e * 0.8 + Vector((0, 0, 0.75)), out(a) * 0.3, 1.5, 0.24, tone(0.9), GLOW, (6, 4, 3), 1, up=n, sink=0.25)


RUFF = (56, 124, -34, 214, -90)


def ruff(r, g):
    """Stage 2: the ruff, five great blades that stand off the skull and widen the field of the maw."""
    for a0 in RUFF:
        def fn(u, v, a0=a0):
            s = 2 * u - 1
            half = (14.5 if 0 < a0 < 180 else 10.0 if a0 == -90 else 12.0) * (1 - v ** 2.2) ** 0.75 * (1 - 0.25 * v) + 0.4
            z = (14.6 if a0 > 0 and a0 < 180 or a0 == -90 else 15.3) - 6.4 * v ** 1.25 - (0.8 if 0 < a0 < 180 or a0 == -90 else 0.1) * s * s * (1 - v)
            q0 = on_head(14.6 if a0 > 0 and a0 < 180 or a0 == -90 else 15.3, a0) - 0.75
            q1 = 11.9 / abs(math.sin(math.radians(a0))) if a0 > 0 and a0 < 180 else 11.6 if a0 == -90 else 15.8
            return polar(q0 + (q1 - q0) * math.sin(math.pi / 2 * v) + 0.25 * (1 - s * s) * v, a0 + s * half, z)
        sheet(g, fn, (8, 5, 2), (8, 4, 2), lambda u, v: 0.50 - 0.28 * v, lambda u, v: GLOW if r.lod < 2 and any(abs(u - c) < 0.03 for c in (0.5,)) and 0.2 < v < 0.9 else tone(0.12 + 0.88 * v),
              lambda u, v: tone(0.35 + 0.4 * v), look=out(a0) + Vector((0, 0, 0.6)), mu=((0.5, 0.028),), w=(0.08, 0.06))


HALO_Z, HALO_R, HALO_GAP = 17.75, 11.45, 54.0           # the gap (half angle, degrees) at the belly is the gate of the feeding arms


def halo(r, g):
    """Stage 2: the field torc, an open collar that touches nothing: eleven lenses, the two at its ends are the largest."""
    a0, a1, n = -90 + HALO_GAP, 270 - HALO_GAP, pick(r.lod, 40, 24, 14)
    pts = []
    for i in range(n + 1):
        t = i / n
        pts.append((*polar(HALO_R, a0 + (a1 - a0) * t, HALO_Z), 0.17 + 0.25 * math.sin(math.pi * t) ** 0.6))
    tube(g, pts, lambda t: tone(1.0 - 0.75 * math.sin(math.pi * t) ** 1.5), (10, 6, 4), (1, 1, 1), 1.15, up=Vector(Z))
    for k in range(pick(r.lod, 11, 11, 0)):
        t = k / 10
        w = 1.25 if k in (0, 10) else 0.95 + 0.15 * math.sin(math.pi * t)
        a = a0 + (a1 - a0) * t
        turned(g, polar(HALO_R, a, HALO_Z), Z, [(0, -0.86 * w, HOT), (0.34 * w, -0.72 * w, tone(0.95)), (0.60 * w, 0.0, tone(0.95)), (0.36 * w, 0.72 * w, HOT), (0, 0.94 * w, HOT)], (12, 6, 4), lv=1)
