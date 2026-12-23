"""f04 bucket wheel excavator · boom (lattice girder that ends in a fork), belt, luffing gear, bucket wheel."""
import random

from f04_werk import *  # noqa: F401,F403
from f04_werk import SIDE, V, X, Y, Z, Stift, Vector, add_faces, aim, axis_frame, beacon, bone_frame, joint, lattice, math, mir, railing, span, tooth, tube_line, turn_x, vec
from f04_oberbau import HINGE, HUB, LIFT, drum_marks, lift_barrel, rock

BOOM_D = (HUB - HINGE).normalized()
BOOM_U = Vector((0, BOOM_D.z, -BOOM_D.y))
L = (HUB - HINGE).length                    # hinge to hub
M = bone_frame(HINGE, X, BOOM_U, BOOM_D)    # boom space: x across, y up, z from the hinge to the hub
SIDE_B = M @ SIDE

PX = 1.62                                   # planes of the two side frames
UP = ((1.20, 1.02), (7.90, 0.86))           # upper chord (z, y)
LOW = ((1.20, -0.72), (7.90, -0.60))
KING = (3.00, 3.60)                         # pins of the luffing cylinders on the king frame (y, z)
ROD = 5.47                                  # length of the piston rod: overlaps the barrel by 0.4 m at the longest stroke
BELT_Y = 0.395                              # top of the belt
DRUMS = (0.42, 6.95)
CLEAT = 0.62                                # pitch of the cleats on the belt

RIM_R = 3.30
BUCKETS = 12
TIP_R = 4.83                                # circle of the teeth, base machine
BIG_R = 5.30                                # the same with stage 3


def bp(x, y, z):
    """Boom space to Unity space."""
    return M @ Vector((x, y, z))


def chord_y(line, z):
    (z0, y0), (z1, y1) = line
    return y0 + (y1 - y0) * (z - z0) / (z1 - z0)


def rod_pin(s):
    return bp(s * LIFT.x, KING[0], KING[1])


# ====================================================================== boom
def girder(r, a):
    b, side = Stift(a, M), Stift(a, SIDE_B)
    for s in (-1, 1):
        x = s * PX
        # hinge casting with the pin
        side.plate(side.out((0, 0, 0.62), (1.45, 1.24), (1.45, -1.03), (0.75, 1.02), (0.75, -0.88)), *span(s, 1.43, 1.81), "hull_dark", 0.06, lv=2)
        side.plate(side.out((0.10, 0, 0.52), (1.25, 0.84), (1.25, -0.66)), *span(s, 1.78, 1.86), "safety", 0.0, lv=1)
        b.tube((s * 1.30, 0, 0), (s * 1.985, 0, 0), 0.30, "chrome", 20, chamfer=0.02, lv=1)
        b.bolt_ring((s * 1.81, 0, 0), (s, 0, 0), 0.47, 10, 0.04, "iron")
        # side frame
        lattice(b, ((x, LOW[0][1], LOW[0][0]), (x, LOW[1][1], LOW[1][0])), ((x, UP[0][1], UP[0][0]), (x, UP[1][1], UP[1][0])), 6, (0.30, 0.28), 0.19, lv=(2, 1), start=0)
        for i in range(1, 6):                      # gusset plates at the nodes
            z = UP[0][0] + (UP[1][0] - UP[0][0]) * i / 6
            for line, k in ((UP, -1), (LOW, 1)):
                y = chord_y(line, z)
                side.plate([(z - 0.34, y), (z + 0.34, y), (z + 0.20, y + k * 0.32), (z - 0.20, y + k * 0.32)], *span(s, PX - 0.12, PX + 0.12), "hull_dark", 0.0, lv=0)
                for dz in (-0.13, 0.13):
                    b.rivet((s * (PX + 0.12), y + k * 0.235, z + dz), (s, 0, 0), 0.035)
        # fork arm down to the hub
        side.plate(side.out((7.45, 1.10), (7.45, -0.95), (8.70, 1.02), (8.70, -0.90), (L, 0, 0.80)), *span(s, 1.42, 1.82), "hull_dark", 0.07, lv=2)
        side.plate([(8.10, 0.62), (11.70, 0.36), (11.70, -0.32), (8.10, -0.52)], *span(s, 1.79, 1.87), "graphite", 0.0, lv=1)
        for z in (8.95, 9.95, 10.95):
            h = 0.60 - (z - 8.95) * 0.075
            b.box((s * 1.86, 0.045, z), (0.09, h * 1.55, 0.10), "hull_dark", bevel=0, lv=1)
        joint(b, (s * 1.82, 0, L), (s, 0, 0), 0.66, 0.16, "safety", bolts=12)
        b.lamp((s * 1.87, 0.12, 8.50), (0.50, 0.12), "glow_cyan", axis="x" if s > 0 else "-x", lv=1)
        b.rivets((s * 1.82, 0.88, 7.75), (s * 1.82, 0.84, 9.0), 4, (s, 0, 0), 0.05)
        b.rivets((s * 1.82, -0.74, 7.75), (s * 1.82, -0.72, 9.0), 4, (s, 0, 0), 0.05)
        side.plate([(7.38, 1.14), (7.38, -0.99), (7.66, -0.99), (7.66, 1.14)], *span(s, 1.39, 1.85), "safety", 0.0, lv=1)
    # cross beams, bracing in the lower plane
    for z in (1.34, 3.40, 5.40, 7.40):
        for line, w in ((UP, 0.16), (LOW, 0.16)):
            if line is UP and z == 5.40:
                continue
            b.box((0, chord_y(line, z), z), (2 * PX, w, w), "iron" if z < 7 else "hull_dark", bevel=0, lv=1 if 1.4 < z < 7 else 2)
    zs = (1.34, 3.40, 5.40, 7.40)
    for i in range(3):
        e = 1 if i % 2 else -1
        z0, z1 = zs[i], zs[i + 1]
        b.bar((-e * (PX - 0.05), chord_y(LOW, z0), z0), (e * (PX - 0.05), chord_y(LOW, z1), z1), 0.12, 0.10 + 0.02 * (i % 2), "iron", lv=1)


def king_frame(r, a):
    b, side = Stift(a, M), Stift(a, SIDE_B)
    y, z = KING
    for s in (-1, 1):
        x = s * PX
        b.bar((x, chord_y(UP, 4.45), 4.45), (x, y - 0.08, z + 0.02), 0.32, 0.26, "safety", up=X, bevel=0.04, lv=2)
        b.bar((x, chord_y(UP, 2.05), 2.05), (x, y - 0.12, z - 0.02), 0.24, 0.20, "hull_dark", up=X, bevel=0.03, lv=2)
        b.bar((x, 1.95, 2.85), (x, 1.95, 4.02), 0.14, 0.14, "iron", up=X, lv=1)
        joint(b, (s * (PX + 0.15), y, z), (s, 0, 0), 0.30, 0.09, "graphite", bolts=6, lv=1)
        # tension rods to the fork, pinned in lugs
        for k, (ze, ye) in enumerate(((8.30, 1.14), (6.05, 1.14))):
            w = x + s * (0.06 if k == 0 else -0.06)
            p, q = vec(w, y - 0.02, z + 0.04), vec(w, ye, ze)
            b.tube(p, q, 0.055 if k == 0 else 0.045, "chrome", 6, chamfer=0, lv=2 if k == 0 else 1)
            m, d = p.lerp(q, 0.72), (q - p).normalized()
            b.tube(m - d * 0.26, m + d * 0.26, 0.095, "graphite", 8, chamfer=0.02, lv=0)
            side.plate([(ze - 0.24, ye - 0.32), (ze + 0.20, ye - 0.32), (ze + 0.10, ye + 0.12), (ze - 0.12, ye + 0.12)], *span(s, PX - 0.16, PX + 0.17), "graphite", 0.0, lv=1)
        # lugs of the cylinder rod
        for e in (-1, 1):
            w = span(1, s * LIFT.x + e * 0.17, s * LIFT.x + e * 0.26)
            side.plate(side.out((z, y, 0.17), (z + 0.22, y - 0.34), (z - 0.22, y - 0.34)), *w, "graphite", 0.0, lv=1)
        b.tube((s * LIFT.x - 0.30, y, z), (s * LIFT.x + 0.30, y, z), 0.075, "chrome", 10, chamfer=0, lv=0)
    b.box((0, y - 0.34, z), (2 * PX + 0.05, 0.30, 0.30), "hull_dark", bevel=0.03, lv=2)
    b.lamp((0, y - 0.34, z + 0.15), (1.0, 0.12), "glow_cyan", axis="z", lv=1)
    b.lamp((0, y - 0.34, z - 0.15), (1.0, 0.12), "glow_amber", axis="-z", lv=1)


def belt(r, a):
    """Belt between the side frames: trough, idlers, side covers, feeder hood behind the wheel."""
    b, side = Stift(a, M), Stift(a, SIDE_B)
    z0, z1 = 0.24, 7.20
    for s in (-1, 1):
        side.plate([(z0, 0.06), (z1, 0.06), (z1, 0.50), (z0, 0.50)], *span(s, 0.68, 0.76), "hull_dark", 0.0, lv=2)
        for z in (1.38, 3.40, 5.40, 7.10):
            b.box((s * 0.74, -0.28, z), (0.10, 0.80, 0.14), "iron", bevel=0, lv=2 if z < 2 else 1)
        for k in range(9):
            b.box((s * 0.775, 0.26, 0.95 + k * 0.72), (0.05, 0.14, 0.16), "safety", bevel=0, lv=0)
        for k in range(8 if r.lod == 0 else 0):               # carrier idlers, their hubs look out of the side covers
            b.tube((s * 0.74, 0.255, 1.31 + k * 0.72), (s * 0.82, 0.255, 1.31 + k * 0.72), 0.055, "chrome", 8, chamfer=0, open=1, lv=0)
    k = (8, 4, 2)[r.lod]                                      # the belt itself: one closed loop round both drums
    verts = [bp(x, 0.145 + math.cos(t + e) * q, z + math.sin(t + e) * q) for z, e in ((DRUMS[1], 0), (DRUMS[0], math.pi)) for t in [math.pi * i / k for i in range(k + 1)]
             for q, x in ((0.20, -0.66), (0.25, -0.66), (0.25, 0.66), (0.20, 0.66))]
    n = len(verts) // 4
    add_faces(a, verts, [(4 * i + j, 4 * i + (j + 1) % 4, 4 * ((i + 1) % n) + (j + 1) % 4, 4 * ((i + 1) % n) + j) for i in range(n) for j in range(4)], ["hose"] * (4 * n))
    for k in range(8):
        b.tube((-0.70, 0.250, 1.0 + k * 0.72), (0.70, 0.250, 1.0 + k * 0.72), 0.075, "iron", 8, chamfer=0, open=3, lv=0)
    # moving belt surface: cleats and lumps, the same picture every CLEAT metres
    p = r.part("Foerdergurt", bp(0, BELT_Y, DRUMS[0]), a)
    f, rnd = Stift(p, M), random.Random(21)
    if r.lod < 2:
        shapes = [(rnd.uniform(-0.36, 0.36), rnd.uniform(0.12, 0.5), rnd.uniform(0.16, 0.25)) for _ in range(2)]
        for k in range(9):
            z = 0.98 + k * CLEAT
            f.box((0, BELT_Y + 0.018, z), (1.12, 0.06, 0.06), "graphite", bevel=0, lv=1)
            for i, (x, dz, w) in enumerate(shapes if r.lod == 0 else ()):
                rock(f, (x, BELT_Y + w * 0.28, z + dz * CLEAT * 0.9 + 0.05), w, random.Random(i + 3), "tooth" if i else "cream_dark", BELT_Y + 0.008)
    r.motion("Foerdergurt", "slide", BOOM_D, -CLEAT, 0, f"cleats and ore on the boom belt (pitch {CLEAT} m), no table row; a code scroll modulo one pitch towards the hinge closes seamlessly")
    # cover hoods over both ends of the moving picture
    for z, w in ((0.80, 0.62), (6.62, 0.92)):
        side.strap([(z - w / 2, 0.98), (z + w / 2, 0.98)], -0.06, -0.80, 0.80, "hull_dark", 0.0, lv=1)
        for s in (-1, 1):
            side.plate([(z - w / 2 + 0.02, 0.40), (z + w / 2 - 0.02, 0.40), (z + w / 2 - 0.02, 0.96), (z - w / 2 + 0.02, 0.96)], *span(s, 0.70, 0.79), "hull_dark", 0.0, lv=1)
    b.lamp((0, 0.98, 6.62), (0.9, 0.12), "glow_amber", axis="y", lv=0)
    # feeder hood round the rear of the wheel: catches what the buckets throw and drops it on the belt
    c = vec(0, 0, L)

    def ring(a0, a1, r0, r1, x0, x1, n):
        """Slice of a ring about the hub; angles from the rear horizon upwards."""
        n = max(1, int(n * (1, 0.6, 0.4)[r.lod]))
        secs = []
        for i in range(n + 1):
            t = math.radians(a0 + (a1 - a0) * i / n)
            d = vec(0, math.sin(t), -math.cos(t))
            secs.append([tuple(c + d * q + vec(x, 0, 0)) for q, x in ((r0, x0), (r1, x0), (r1, x1), (r0, x1))])
        return secs
    b.loft(ring(13.0, 54.0, 5.42, 5.52, -1.345, 1.345, 8), "hull_dark", 0.0, lv=2)
    for s in (-1, 1):
        w = span(s, 1.30, 1.375)
        b.loft(ring(11.5, 55.0, 4.94, 5.56, *w, 8), "hull_dark", 0.0, lv=2)
        b.loft(ring(14.0, 53.5, 5.49, 5.60, *span(s, 0.62, 0.76), 8), "safety", 0.0, lv=1)
        # struts that carry the hood
        q = c + vec(0, math.sin(math.radians(33)), -math.cos(math.radians(33))) * 5.47
        b.bar((s * 1.24, KING[0] - 0.34, KING[1] + 0.05), (s * 1.24, q.y, q.z), 0.14, 0.14, "iron", up=X, lv=1)
        b.box((s * 1.335, 0.97, 7.60), (0.15, 0.50, 0.28), "graphite", bevel=0, lv=2)
        u = vec(0, math.sin(math.radians(50)), -math.cos(math.radians(50)))
        o = c + vec(s * 0.36, 0, 0)
        b.tube(o + u * 5.47, o + u * 5.74, 0.06, "graphite", 8, chamfer=0, lv=1)
        b.flood(o + u * 5.82, (0, -0.35, 1), 0.17, "glow_cyan", lv=1)
    b.loft(ring(-10.5, 1.0, 5.42, 5.56, -1.25, 1.25, 3), "iron", 0.0, lv=1)
    side.strap([(7.66, 0.96), (6.92, 0.50)], -0.05, -0.62, 0.62, "iron", 0.0, lv=1)


def walkway(r, a):
    """Walk along the left side of the boom to a platform at the fork."""
    b = Stift(a, M)
    y = -0.50
    b.box((-2.22, y - 0.035, 5.60), (0.72, 0.07, 7.2), "iron", bevel=0, lv=2)
    b.bar((-2.58, y - 0.02, 2.0), (-2.58, y - 0.02, 9.26), 0.07, 0.16, "hull_dark", lv=1)
    for z in (2.3, 3.7, 5.1, 6.5, 7.9, 9.0):
        b.bar((-1.60, y - 0.13, z), (-2.60, y - 0.13, z), 0.12, 0.12, "graphite", lv=1)
        if z > 7.5:
            b.box((-1.78, y - 0.02, z), (0.24, 0.30, 0.14), "graphite", bevel=0, lv=1)
    railing(b, [(-2.53, y, z) for z in (2.05, 3.45, 4.85, 6.25, 7.65, 9.12)] + [(-1.95, y, 9.12)], h=0.95)
    for z in (3.0, 5.8, 8.4):
        b.lamp((-2.615, y - 0.02, z), (0.5, 0.07), "glow_amber", axis="-x", lv=0)
    # right side: cable tray and pipes
    b.box((1.86, -0.60, 4.55), (0.10, 0.16, 6.0), "graphite", bevel=0, lv=1)
    for k, (dy, rr, c) in enumerate(((0.62, 0.060, "chrome"), (0.45, 0.045, "hose"), (0.32, 0.045, "hose"))):
        x = 1.86
        tube_line(b, [(x, 0.42 + dy - 0.62 + 0.36, 0.9), (x, 0.36 + dy - 0.62, 1.7), (x, 0.30 + dy - 0.62, 7.2), (x + 0.08, 0.30 + dy - 0.62, 8.3), (x + 0.10, 0.26 + dy - 0.62, 9.3)], rr, c, 1 if k == 0 else 0, 7)
    for z in (2.2, 4.2, 6.2):
        b.box((1.83, 0.15, z), (0.26, 0.64, 0.10), "iron", bevel=0, lv=0)


def wheel_drive(r, a):
    """Motor on the right fork arm, shaft housing and gearbox round the hub, coupling as a part of its own."""
    b = Stift(a, M)
    b.revolve((2.16, 0.02, 9.35), Z, [(0, 0.0, "graphite"), (0.30, 0.0, "graphite"), (0.36, 0.06, "graphite"), (0.36, 0.28, "safety"), (0.40, 0.30, "safety"), (0.40, 0.42, "hull_dark"), (0.36, 0.44, "hull_dark"),
                                       (0.36, 1.30, "graphite"), (0.24, 1.42, "graphite"), (0.17, 1.50, "graphite"), (0.17, 2.80, "graphite"), (0, 2.80, "graphite")], 20, 2,
              [(0, 0.0, "graphite"), (0.36, 0.0, "graphite"), (0.38, 0.35, "hull_dark"), (0.36, 1.3, "graphite"), (0.17, 1.5, "graphite"), (0.17, 2.8, "graphite"), (0, 2.8, "graphite")])
    for k in range(8 if r.lod == 0 else 0):
        t = math.pi * (k + 0.5) / 8 - math.pi / 2
        d = vec(math.cos(t), math.sin(t), 0)
        b.on(bone_frame(vec(2.16, 0.02, 10.22), (-d.y, d.x, 0), d, Z)).box((0, 0.37, 0), (0.035, 0.08, 0.74), "graphite_dark", bevel=0, lv=0)
    b.box((1.96, 0.02, 9.90), (0.30, 0.42, 0.80), "graphite", bevel=0, lv=1)
    b.ring((1.80, 0, L), X, 0.62, 0.86, 0, 0.34, "graphite", 32, 0.03, lv=1)
    b.bolt_ring((2.14, 0, L), X, 0.755, 12, 0.045, "iron")
    c = bp(2.25, 0, L)
    p = r.part("Radantrieb", c, a)
    f = Stift(p, M)
    f.revolve((2.25, 0, L), X, [(0, -0.28, "graphite"), (0.40, -0.28, "graphite"), (0.44, -0.06, "safety"), (0.52, -0.02, "safety"), (0.52, 0.10, "safety"), (0.44, 0.15, "graphite"), (0.26, 0.15, "glow_cyan"),
                                (0.21, 0.21, "glow_cyan"), (0, 0.23, "glow_cyan")], 24, 2)
    for k in range(5):
        t = 2 * math.pi * k / 5
        f.box((2.41, math.sin(t) * 0.35, L + math.cos(t) * 0.35), (0.08, 0.13, 0.13), "hull_dark", (math.degrees(-t), 0, 0), 0, lv=1)
    r.motion("Radantrieb", "spin", X, 0, 400, "coupling of the wheel gearbox: fast while the wheel turns", [("Spin", 280, "Dig")])
    beacon(r, a, "Warnleuchte3", bp(-1.62, 1.03, 9.05), 1.0)


def drums(r, a):
    for i, z in enumerate(DRUMS):
        c = bp(0, 0.145, z)
        p = r.part(f"Bandtrommel{i}", c, a)
        Stift(p).revolve(c, X, [(0, -0.67, "safety"), (0.13, -0.67, "graphite"), (0.17, -0.60, "graphite"), (0.17, 0.60, "graphite"), (0.13, 0.67, "safety"), (0, 0.67, "safety")], 14, 1)
        drum_marks(p, c, 0.17, 0.56)
        r.motion(f"Bandtrommel{i}", "spin", X, -400, 0, "drum of the boom belt (runs towards the bunker)", [("Spin", -300, "Dig"), ("Spin", -20, "Ridden")])


def luff_angles(degrees):
    """Turns about x of (barrel, rod) that belong to a boom turned by `degrees` (+ lowers the wheel)."""
    p, q = Vector(LIFT), rod_pin(1)
    e = aim(p, q, p, turn_x(q, HINGE, degrees))
    return e, e - degrees


def lift(r, h, a):
    """Luffing cylinders: barrel on the tower head, rod on the king frame. The game turns both so that they point at each other."""
    for s, tag in ((-1, "L"), (1, "R")):
        p, q = vec(s * LIFT.x, LIFT.y, LIFT.z), rod_pin(s)
        lift_barrel(r, h, p, q, s, tag)
        rod = r.part("Hubstange_" + tag, q, a)
        b, d = Stift(rod), (p - q).normalized()
        b.tube(q - vec(0.14, 0, 0), q + vec(0.14, 0, 0), 0.165, "safety", 14, chamfer=0.02, lv=1)
        b.revolve(q, d, [(0, 0.08, "iron"), (0.13, 0.08, "iron"), (0.13, 0.42, "chrome"), (0.105, 0.48, "chrome"), (0.105, ROD, "chrome"), (0, ROD, "chrome")], 14, 2,
                  [(0, 0.08, "chrome"), (0.11, 0.08, "chrome"), (0.11, ROD, "chrome"), (0, ROD, "chrome")])
        ends = [luff_angles(e) for e in (-30, 30)]
        for i, (name, who) in enumerate((("Hubzylinder_", "barrel on the tower head"), ("Hubstange_", "piston rod on the king frame of the boom"))):
            r.motion(name + tag, "turn", X, round(min(e[i] for e in ends), 1), round(max(e[i] for e in ends), 1),
                     f"luffing cylinder, {who}: no table row; code turns barrel and rod about x so that they point at each other's pivot (RIG aim)")


# ====================================================================== wheel
def wheel_frame(t):
    """x = axle, y = outwards, z = the way the bucket runs (the game turns the wheel by +x: the top moves forward)."""
    return bone_frame(HUB, X, (0, math.cos(t), math.sin(t)), (0, -math.sin(t), math.cos(t)))


BACK = [(0.50, 4.60), (-0.06, 4.56), (-0.50, 4.31), (-0.72, 3.90), (-0.66, 3.50), (-0.38, 3.18)]       # back of a bucket (along, out)


def wheel(r, a):
    w = r.part("Schaufelrad", HUB, a)
    r.motion("Schaufelrad", "spin", X, 0, 40, "moved by code (BucketWheelRig: 40 deg/s about x while digging or slewing); buckets open towards the turn; no table row")
    b = Stift(w)
    # hub with two flanges and light rings
    half = [(0, 1.45, "chrome"), (0.44, 1.45, "chrome"), (0.44, 1.30, "graphite"), (0.86, 1.30, "graphite"), (0.92, 1.24, "glow_cyan"), (0.97, 1.16, "glow_cyan"), (1.02, 1.08, "safety"), (1.16, 1.02, "safety"),
            (1.16, 0.86, "graphite"), (0.84, 0.66, "graphite")]
    if r.lod == 1:
        half = [half[i] for i in (0, 1, 2, 3, 4, 5, 7, 8, 9)]
    if r.lod == 2:
        half = [(0, 1.45, "graphite"), (0.86, 1.30, "glow_cyan"), (1.06, 1.06, "safety"), (1.16, 0.86, "graphite"), (0.84, 0.66, "graphite")]
    cols = [c for _, _, c in half]
    rows = [(q, -x, c) for q, x, c in half] + [(half[-1 - i][0], half[-1 - i][1], cols[-2 - i] if i + 1 < len(half) else "graphite") for i in range(len(half))]
    b.revolve(HUB, X, rows, 36, 2)
    # rim drum
    prof = [(2.86, -0.90, "graphite"), (3.22, -0.98, "hull_dark"), (RIM_R + 0.10, -0.98, "hull_dark"), (RIM_R + 0.10, -0.86, "graphite"), (RIM_R, -0.84, "graphite"), (RIM_R, 0.84, "graphite"), (RIM_R + 0.10, 0.86, "hull_dark"),
            (RIM_R + 0.10, 0.98, "hull_dark"), (3.22, 0.98, "graphite"), (2.86, 0.90, "graphite"), (2.86, 0.60, "graphite_dark"), (3.08, 0.54, "graphite_dark"), (3.08, -0.54, "graphite_dark"), (2.86, -0.60, "graphite")]
    if r.lod:
        prof = [(2.86, -0.90, "graphite"), (RIM_R + 0.10, -0.98, "graphite"), (RIM_R + 0.10, 0.98, "graphite"), (2.86, 0.90, "graphite")]
    b.revolve(HUB, X, prof, 72 if r.lod < 2 else 60, 2)
    for e in (-1, 1):
        b.bolt_ring(HUB + vec(e * 0.975, 0, 0), (e, 0, 0), 3.31, 24, 0.055, "iron", math.pi / 24)
        b.bolt_ring(HUB + vec(e * 1.30, 0, 0), (e, 0, 0), 0.66, 10, 0.05, "iron")
        # eight tapered spokes a side, stiffening ring between them
        for k in range(8):
            f = Stift(w, wheel_frame(math.pi / 4 * k + (math.pi / 8 if e > 0 else 0)))
            f.loft([[(e * x, 0.95, z) for x, z in ((0.72, -0.30), (0.94, -0.30), (0.94, 0.30), (0.72, 0.30))], [(e * x, 2.98, z) for x, z in ((0.66, -0.16), (0.82, -0.16), (0.82, 0.16), (0.66, 0.16))]],
                   "hull_dark", 0.03, lv=2)
            f.loft([[(e * x, 1.30, z) for x, z in ((0.86, -0.13), (0.965, -0.13), (0.965, 0.13), (0.86, 0.13))], [(e * x, 2.30, z) for x, z in ((0.80, -0.07), (0.91, -0.07), (0.91, 0.07), (0.80, 0.07))]],
                   "safety", 0.0, lv=1)
        b.ring(HUB + vec(e * 0.72, 0, 0), (e, 0, 0), 2.40, 2.56, -0.09, 0.20, "graphite", 40, 0.02, lv=1)
    for k in range(BUCKETS):
        bucket(r, w, 2 * math.pi * k / BUCKETS)
        f = Stift(w, wheel_frame(2 * math.pi * (k + 0.5) / BUCKETS))
        for e in (-1, 1):                                       # side cutters on the rim between the buckets
            f.loft([[(e * x, 3.30, z) for x, z in ((0.74, -0.20), (0.94, -0.20), (0.94, 0.14), (0.74, 0.14))], [(e * x, 3.58, z) for x, z in ((0.77, -0.08), (0.91, -0.08), (0.91, 0.16), (0.77, 0.16))]],
                   "graphite", 0.0, lv=1)
            tooth(f, f.m @ Vector((e * 0.84, 3.55, 0.05)), f.turn @ Vector((0, 1, 0.75)), X, 0.34, lv=0)
    return w


def bucket(r, w, t):
    f = Stift(w, wheel_frame(t))
    if r.lod == 2:
        f.loft([[(x, y, z) for z, y in ((0.10, 3.20), (0.80, 4.66), (-0.40, 4.50), (-0.74, 3.90), (-0.60, 3.30))] for x in (-1.13, 1.13)], "hull_dark", 0, lv=2)
        f.box((0, 4.64, 0.52), (2.2, 0.16, 0.46), "safety", bevel=0, lv=2)
        return
    side = f.on(SIDE)
    back = BACK if r.lod == 0 else [BACK[i] for i in (0, 1, 3, 5)]
    side.strap(back, 0.10, -1.08, 1.08, "hull_shade", 0.0, lv=1)
    grown = [(0.53, 4.64), (-0.08, 4.60), (-0.53, 4.34), (-0.76, 3.91), (-0.70, 3.49), (-0.42, 3.16)] if r.lod == 0 else [(0.53, 4.64), (-0.08, 4.60), (-0.76, 3.91), (-0.42, 3.16)]
    for e in (-1, 1):
        side.plate(grown + [(0.08, 3.16), (0.22, 3.75)], *span(e, 1.05, 1.15), "hull_dark", 0.0, lv=1)
        side.plate([(0.02, 3.62), (0.30, 3.66), (0.62, 4.60), (0.34, 4.58)], *span(e, 1.02, 1.20), "safety", 0.0, lv=1)     # side blade
        for dz, y in ((-0.38, 3.62), (-0.40, 4.02)):
            f.rivet((e * 1.15, y, dz), (e, 0, 0), 0.05)
    for x in (-0.55, 0.0, 0.55):                                # ribs on the back
        side.plate([(-0.02, 4.53), (-0.50, 4.27), (-0.70, 3.90), (-0.64, 3.50), (-0.76, 3.46), (-0.83, 3.90), (-0.60, 4.39), (-0.10, 4.67)], x - 0.045, x + 0.045, "hull_dark", 0.0, lv=0)
    # cutting lip with the teeth
    f.loft([[(x, y, z) for z, y in ((0.16, 4.50), (0.70, 4.56), (0.74, 4.64), (0.64, 4.70), (0.16, 4.66))] for x in (-1.17, 1.17)], "safety", 0.0, lv=1)
    for x in (-0.94, -0.47, 0.0, 0.47, 0.94) if r.lod == 0 else (-0.8, 0.0, 0.8):
        tooth(f, f.m @ Vector((x, 4.62, 0.70)), f.turn @ Vector((0, 0.06, 1)), X, 0.36 if r.lod == 0 else 0.44, lv=1)


def big_wheel(r, w):
    """Stage 3: long steel lips with coarse teeth on every bucket, strengthening rings on both flanks."""
    g = r.part("Grossrad", HUB, w, stage=3)
    b = Stift(g)
    for e in (-1, 1):
        b.ring(HUB + vec(e * 1.13, 0, 0), (e, 0, 0), 3.72, 3.90, 0, 0.12, "hazard", 72, 0.0, lv=1)
    for k in range(BUCKETS):
        f = Stift(g, wheel_frame(2 * math.pi * k / BUCKETS))
        f.loft([[(x, y, z) for z, y in ((-0.30, 4.55), (0.30, 4.62), (0.66, 4.82), (0.86, 4.90), (0.80, 5.02), (0.50, 5.02), (-0.30, 4.74))] for x in (-1.22, 1.22)], "graphite", 0.0, lv=2)
        for x in (-0.66, 0.0, 0.66):
            f.box((x, 4.93, 0.10), (0.26, 0.16, 0.62), "hull_dark", (-22, 0, 0), bevel=0, lv=0)
        for x in (-0.92, -0.31, 0.31, 0.92):
            tooth(f, f.m @ Vector((x, 4.95, 0.76)), f.turn @ Vector((0, 0.10, 1)), X, 0.50, lv=1)
    return g


# ====================================================================== all of it
def build(r, ob, h):
    a = r.part("Ausleger", HINGE, ob)
    r.motion("Ausleger", "turn", X, -30, 30, "moved by code (BucketWheelRig: luff about the hinge, - raises the wheel); no table row")
    girder(r, a)
    king_frame(r, a)
    belt(r, a)
    walkway(r, a)
    drums(r, a)
    wheel_drive(r, a)
    lift(r, h, a)
    w = wheel(r, a)
    return a, w
