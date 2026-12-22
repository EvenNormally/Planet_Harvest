"""f06 crystal crab: the eight legs (Bein = coxa and merus, Knie = carpus and propodus, Fuss = dactyl with the crystal claw).

Every segment is a Bar: a flattened limb along its bone, whose surface carries the armour plates, keels, grooves, spines and
veins. Local frame of a segment: u along the bone, v = outer / upper side in the leg plane, w across the leg towards the
"leading" side (away from the middle of the crab: rows 0 and 1 to the rear, rows 2 and 3 to the front), so left and right
mirror each other. Angles on a section: 0 = w, 90 = v (outside), 180 = -w, 270 = inner side.
"""
import math

from mathutils import Vector

from fahrzeug_kit import K, Pen, add_faces, axis_frame, circle, monotone, outline, shell
from f06_mass import LEGS, crystal, leg, leg_frame, leg_joints

UP = Vector((0, 1, 0))
# per row: k stoutness, gems crystals on the shin, bow of the shin outwards, lean of the thigh spines towards the knee, comb = angle they
# stand at, spines = their places (share of the keel), horn = size of the knee spike
STYLE = (dict(k=1.00, gems=3, bow=0.075, lean=1.30, comb=90, spines=(0.44, 0.76), horn=0.22),            # rear: slim, swept
         dict(k=1.00, gems=2, bow=0.050, lean=0.90, comb=90, spines=(0.44, 0.76), horn=0.19),
         dict(k=1.00, gems=2, bow=0.050, lean=0.90, comb=90, spines=(0.44, 0.76), horn=0.19),
         dict(k=1.08, gems=3, bow=0.055, lean=1.25, comb=48, spines=(0.10, 0.44, 0.78), horn=0.27))         # front: stout, more spines
LEAF = monotone(((0, 0.34), (0.16, 1.0), (0.45, 0.80), (1, 0.34)))                      # width of an inlay channel along its length


class Bar:
    """Limb surface along u. Keys: (s, offset of the centre along v, half width along w, outer depth, inner depth, exponent)."""

    def __init__(self, a, b, outward, w, keys, k=1.0):
        self.o, self.u = Vector(a), (Vector(b) - Vector(a)).normalized()
        self.length = (Vector(b) - Vector(a)).length
        self.w = Vector(w)
        self.v = self.w.cross(self.u).normalized()
        if self.v.dot(Vector(outward)) < 0:
            self.v = -self.v
        wide = 1 + (k - 1) * 0.4                              # stouter legs grow outwards: neighbours and the folded knee need the room
        self.f = monotone([(s, c, hw * wide, top * k, bot * (1 + (k - 1) * 0.2), e) for s, c, hw, top, bot, e in keys])

    def local(self, s, v=0.0, w=0.0):
        return self.o + self.u * s + self.v * v + self.w * w

    def raw(self, s, a):
        c, hw, top, bot, e = self.f(s)
        x, y = math.cos(math.radians(a)), math.sin(math.radians(a))
        r = (abs(x) ** e + abs(y) ** e) ** (-1.0 / e)
        return self.local(s, c + (top if y >= 0 else bot) * r * y, hw * r * x)

    def normal(self, s, a):
        n = (self.raw(s, a + 0.5) - self.raw(s, a - 0.5)).cross(self.raw(s + 0.002, a) - self.raw(s - 0.002, a)).normalized()
        return n if n.dot(self.raw(s, a) - self.local(s, self.f(s)[0])) >= 0 else -n

    def at(self, s, a, off=0.0):
        return self.raw(s, a) + (self.normal(s, a) * off if off else Vector())

    def turn(self, s, a, d):
        """Angle that lies d metres round the section."""
        return math.degrees(d / max(1e-6, (self.raw(s, a + 0.5) - self.raw(s, a - 0.5)).length * 180 / math.pi)) if d else 0.0


# ------------------------------------------------------------------ shapes on a Bar
def rings(verts, loops, colors, caps):
    """Faces between equal point loops: colors(i, k) of the face between loop i and i + 1 at point k."""
    n = len(loops[0])
    faces, tint = [], []
    for i in range(len(loops) - 1):
        for k in range(n):
            j = (k + 1) % n
            faces.append((loops[i][k], loops[i][j], loops[i + 1][j], loops[i + 1][k]))
            tint.append(colors(i, k))
    faces += [tuple(loops[0])[::-1], tuple(loops[-1])]
    return faces, tint + list(caps)


def body(part, bar, stations, n, paint, groove=None):
    """Closed limb. stations = one list per level; paint(s, a, lod) -> colour; groove = (angle, s0, s1, half width, depth, colour)
    is a leaf shaped inlay channel, sunk on level 0, only a painted stripe on level 1."""
    lod = part.tool.lod
    ss, n = list(stations[lod]), n[lod]
    angles = [(360.0 * (k + 0.5) / n, 0) for k in range(n)]
    if groove and lod < 2:
        ga, g0, g1, half, depth, tone = groove
        ss = sorted([s for s in ss if min(abs(s - g0), abs(s - g1)) > 0.05] + ([g0, g0 + 0.04, g1 - 0.04, g1] if lod == 0 else [g0, g1]))

        def wide(s):
            return half * LEAF((s - g0) / (g1 - g0))[0]
        spread = max(bar.turn(s, ga, wide(s)) for s in ss if g0 <= s <= g1)
        angles = [x for x in angles if abs((x[0] - ga + 180) % 360 - 180) > spread * 1.35]
        angles += [(ga % 360, m) for m in ((-2, -1, 1, 2) if lod == 0 else (-2, 2))]
        angles.sort(key=lambda x: ((x[0] - ga + 180) % 360 - 180) + x[1] * 0.01)
    verts, loops = [], []
    for s in ss:
        loop = []
        for a, m in angles:
            off = 0.0
            if m:
                a = a + bar.turn(s, a, wide(s)) * {1: 0.68, 2: 1.0}[abs(m)] * (1 if m > 0 else -1)
                off = -depth if abs(m) == 1 and g0 + 0.01 < s < g1 - 0.01 else 0.0
            loop.append(len(verts))
            verts.append(tuple(bar.at(s, a, off)))
        loops.append(loop)

    def tint(i, k):
        s, (a, m), (b, q) = (ss[i] + ss[i + 1]) / 2, angles[k], angles[(k + 1) % len(angles)]
        if m and q and m < q and g0 < s < g1:
            return tone
        return paint(s, (a + ((b - a) % 360) / 2) % 360, lod)
    faces, colors = rings(verts, loops, tint, (paint(ss[0], 90, lod), paint(ss[-1], 90, lod)))
    add_faces(part, verts, faces, colors)


def plate(part, bar, s0, s1, a0, a1, color, rim, lift=0.035, sink=0.035, chamfer=0.022, ns=6, na=7, shape=None, lv=1):
    """Armour plate lying on the bar, with a coloured chamfered rim. shape: rows (t along, share of the angle at a0 side, at a1
    side), smooth between them. Closed: the faces below it and its own underside are buried and get dropped."""
    lod = part.tool.lod
    if lod > lv:
        return
    ns, na = (ns, na) if lod == 0 else (max(2, ns // 2), max(4, na // 2 + 1))
    lift += 0.012 * lod
    prof = monotone(shape or ((0, 0.62, 0.62), (0.22, 0.95, 0.95), (0.5, 1, 1), (0.8, 0.86, 0.86), (1, 0.42, 0.42)))
    am = (a0 + a1) / 2

    def grid(inset, off):
        out = []
        for i in range(ns + 1):
            t = i / ns
            t += 0.6 * ((1 - math.cos(math.pi * t)) / 2 - t)            # rows closer together at the rounded ends
            s = s0 + inset + (s1 - s0 - 2 * inset) * t
            lo, hi = prof(t)
            lo, hi = am - (am - a0) * lo, am + (a1 - am) * hi
            lo, hi = lo + bar.turn(s, lo, inset), hi - bar.turn(s, hi, inset)
            out += [tuple(bar.at(s, lo + (hi - lo) * k / na, off)) for k in range(na + 1)]
        return out

    w = na + 1
    loop = list(range(w)) + [r * w + na for r in range(1, ns + 1)] + [ns * w + k for k in reversed(range(na))] + [r * w for r in reversed(range(1, ns))]
    m = len(loop)
    top, edge, seat = grid(chamfer, lift), grid(0.0, lift - chamfer * 0.75), grid(0.0, -sink)
    verts = top + [edge[i] for i in loop] + seat
    quads = [(r * w + k, r * w + k + 1, (r + 1) * w + k + 1, (r + 1) * w + k) for r in range(ns) for k in range(na)]
    o1, o2 = len(top), len(top) + m
    faces = list(quads) + [tuple(o2 + i for i in reversed(q)) for q in quads]
    colors = [color] * len(faces)
    for i in range(m):
        j = (i + 1) % m
        faces += [(loop[j], loop[i], o1 + i, o1 + j), (o1 + j, o1 + i, o2 + loop[i], o2 + loop[j])]
        colors += [rim, rim]
    add_faces(part, verts, faces, colors)


def keel(part, bar, s0, s1, width, height, color, base=0.0, sink=0.03, a=90, n=7, lv=1):
    """Ridge along the bar at angle a: blunt ends, highest behind the middle. base = height of what it stands on."""
    lod = part.tool.lod
    if lod > lv:
        return
    n = (n, 3)[lod]
    prof = monotone(((0, 0.55, 0.45), (0.3, 0.9, 0.85), (0.65, 1, 1), (1, 0.6, 0.5)))
    sec = ((-1, -1), (-0.72, 0.45), (-0.26, 1), (0.26, 1), (0.72, 0.45), (1, -1)) if lod == 0 else ((-1, -1), (0, 1), (1, -1))
    verts, loops = [], []
    for i in range(n + 1):
        t = i / n
        s = s0 + (s1 - s0) * t
        kw, kh = prof(t)
        nn = bar.normal(s, a)
        side = bar.u.cross(nn).normalized()
        p = bar.at(s, a)
        loops.append(list(range(len(verts), len(verts) + len(sec))))
        verts += [tuple(p + side * (x * width * kw) + nn * (base - sink if y < 0 else base + height * kh * y)) for x, y in sec]
    faces, colors = rings(verts, loops, lambda i, k: color, (color, color))
    add_faces(part, verts, faces, colors)


def thorn(part, foot, axis, bend, r, h, color="bone", n=8, lv=1):
    """Curved spine: foot sunk into what it stands on, tip bent towards `bend`."""
    lod = part.tool.lod
    if lod > lv:
        return
    n = (n, 4)[min(lod, 1)]
    axis, bend = Vector(axis).normalized(), Vector(bend)
    m = axis_frame(foot, axis).to_3x3()
    verts, loops = [], []
    for t, k in ((-0.18, 1.1), (0.12, 0.94), (0.55, 0.58)) if lod == 0 else ((-0.18, 1.1), (0.5, 0.62)):
        c = Vector(foot) + axis * (h * t) + bend * (h * max(0.0, t) ** 2)
        loops.append(list(range(len(verts), len(verts) + n)))
        verts += [tuple(c + m @ Vector((math.cos(2 * math.pi * q / n) * r * k, math.sin(2 * math.pi * q / n) * r * k, 0))) for q in range(n)]
    tip = len(verts)
    verts.append(tuple(Vector(foot) + axis * h + bend * h))
    faces = [tuple(loops[0])[::-1]]
    for a, b in zip(loops, loops[1:]):
        faces += [(a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]) for k in range(n)]
    faces += [(loops[-1][k], loops[-1][(k + 1) % n], tip) for k in range(n)]
    add_faces(part, verts, faces, [color] * len(faces))


def groove_vein(part, bar, groove, r, dive=0.05, count=9):
    """Glow line lying on the floor of a groove; both ends dive into the limb."""
    a, s0, s1, _, depth, _ = groove
    lod = part.tool.lod
    if lod > 1:
        return
    lie = -depth + r * 0.35 if lod == 0 else r * 0.1
    s0, s1 = s0 + 0.07, s0 + (s1 - s0) * 0.86
    n = count if lod == 0 else 3
    pts = [bar.at(s0 - 0.012, a, lie - dive)] + [bar.at(s0 + (s1 - s0) * i / n, a, lie) for i in range(n + 1)] + [bar.at(s1 + 0.012, a, lie - dive)]
    sec = circle(r, 5 if lod == 0 else 3)
    verts, loops = [], []
    for j, q in enumerate(pts):
        along = (pts[min(j + 1, len(pts) - 1)] - pts[max(j - 1, 0)]).normalized()
        side = along.cross(bar.normal((s0 + s1) / 2, a)).normalized()
        up, k = side.cross(along), 1 - 0.45 * max(0.0, j - 1) / n
        loops.append(list(range(len(verts), len(verts) + len(sec))))
        verts += [tuple(q + side * (x * k) + up * (y * k)) for x, y in sec]
    faces, colors = rings(verts, loops, lambda i, k: "glow_pink", ("glow_pink", "glow_pink"))
    add_faces(part, verts, faces, colors)


# ------------------------------------------------------------------ the three segments
def orb(part, c, axis, r, n):
    """Joint ball, poles on the bone."""
    steps = (7, 5, 4)[part.tool.lod]
    prof = [(r * math.sin(math.pi * j / steps), -r * math.cos(math.pi * j / steps)) for j in range(steps + 1)]
    prof[0], prof[-1] = (0, -r), (0, r)
    Pen(part).lathe(c, axis, prof, "safety", n, lv=2)


def frames(i):
    """Joints, leading side w and style of leg i."""
    s, row = leg(i)
    _, d, t = leg_frame(i)
    ahead = t if t.z > 0 else -t
    return leg_joints(i), d, ahead if row > 1 else -ahead, STYLE[row]


def upper(r, g, i):
    (hip, knee, _, _), d, w, st = frames(i)
    lod = g.tool.lod
    bar = Bar(hip, knee, UP, w, (
        (0.10, -0.010, 0.160, 0.150, 0.170, 2.2), (0.32, -0.025, 0.155, 0.135, 0.175, 2.2), (0.60, -0.030, 0.185, 0.175, 0.265, 2.3),
        (0.88, -0.005, 0.200, 0.235, 0.250, 2.3), (1.12, 0.010, 0.190, 0.240, 0.160, 2.3), (1.24, 0.015, 0.170, 0.180, 0.110, 2.4)), st["k"])
    orb(g, hip, bar.u, 0.305, 25)
    rim = [(0.20, 0.085, "pearl_shade"), (0.312, 0.120, "pearl"), (0.330, 0.160, "pearl"), (0.312, 0.210, "pearl"), (0.245, 0.250, "pearl_shade"), (0.12, 0.240, "pearl_shade")]
    shell(g, hip, bar.u, (rim, [rim[0], (0.328, 0.150, "pearl"), rim[4], rim[5]], [(0.10, 0.040, "pearl"), (0.345, 0.160, "pearl"), (0.10, 0.200, "pearl")])[lod], 25 if lod == 0 else 20, lv=2)
    groove = (-22, 0.42, 1.10, 0.062, 0.030, "aubergine_dark")

    def paint(s, a, lod):
        if lod == 2:
            return "aubergine"
        return "aubergine_dark" if 215 < a < 325 else "aubergine"
    body(g, bar, ((0.12, 0.28, 0.44, 0.60, 0.76, 0.92, 1.08, 1.24), (0.12, 0.34, 0.62, 0.92, 1.24), (0.12, 0.34, 0.88, 1.24)), (14, 9, 6), paint, groove)
    groove_vein(g, bar, groove, 0.022, count=5)
    plate(g, bar, 0.44, 1.18, 4, 176, "aubergine", "pearl", lift=0.040, ns=6, na=7,
          shape=((0, 0.30, 0.30), (0.10, 0.58, 0.58), (0.5, 1, 1), (0.88, 0.80, 0.80), (1, 0.52, 0.52)))
    keel(g, bar, 0.60, 1.14, 0.038, 0.045, "pearl", base=0.040, n=5)
    for q, t in enumerate(st["spines"]):                     # front legs: on the leading shoulder, clear of the opening back plates
        s, a, off = 0.60 + 0.54 * t, st["comb"], 0.062 if st["comb"] == 90 else 0.036
        h, rr = ((0.17, 0.050), (0.21, 0.050))[q] if len(st["spines"]) == 2 else ((0.15, 0.046), (0.19, 0.050), (0.17, 0.046))[q]
        thorn(g, bar.at(s, a, off), bar.normal(s, a) + bar.u * st["lean"], bar.u * 0.30, rr, h, lv=0 if q == 0 else 1)
    fork(g, bar, knee, st["k"])


def fork(g, bar, knee, k):
    """Two cheeks that hold the knee drum, outside an orange hub with a bone cap."""
    lod = g.tool.lod
    for s in (-1, 1):
        pen = Pen(g, axis_frame(knee, bar.w * s))
        inv = pen.m.inverted().to_3x3()
        root = inv @ (bar.u * -0.36 + bar.v * 0.045)
        poly = outline((0, 0, 0.200), (root.x, root.y, 0.110), step=(30, 45, 90)[lod])
        pen.plate(poly, 0.148, 0.212, "aubergine", bevel=0.020 if lod == 0 else 0.0, seg=1, lv=2)
        if lod == 0:
            pen.lathe((0, 0, 0), (0, 0, 1), [(0.142, 0.190), (0.142, 0.226), (0.122, 0.240), (0.080, 0.240)], "safety", 20, lv=0)
            pen.lathe((0, 0, 0), (0, 0, 1), [(0.092, 0.220), (0.090, 0.252), (0.058, 0.271), (0, 0.276)], "bone", 11, lv=0)
        else:
            pen.lathe((0, 0, 0), (0, 0, 1), [(0.142, 0.190), (0.126, 0.240), (0, 0.262)], "safety", 16, lv=1)


def shin(r, g, i):
    (_, knee, ankle, _), d, w, st = frames(i)
    lod, bow = g.tool.lod, st["bow"]
    bar = Bar(knee, ankle, d, w, (
        (0.05, 0.0, 0.110, 0.150, 0.110, 2.2), (0.20, 0.015, 0.122, 0.190, 0.115, 2.2), (0.36, 0.025, 0.150, 0.240, 0.120, 2.3),
        (0.45, 0.030, 0.158, 0.225, 0.122, 2.3), (0.50, 0.035, 0.155, 0.215, 0.124, 2.3), (0.58, bow * 0.8, 0.188, 0.245, 0.150, 2.4),
        (0.86, bow, 0.212, 0.275, 0.205, 2.5), (1.30, bow * 0.8, 0.178, 0.225, 0.190, 2.5), (1.72, bow * 0.3, 0.130, 0.152, 0.142, 2.4),
        (2.02, 0.0, 0.114, 0.122, 0.118, 2.2)), st["k"])
    barrel(g, knee, w)
    crest(g, bar, knee)
    groove = (90, 0.66, 1.78, 0.088, 0.034, "aubergine_dark")

    def paint(s, a, lod):
        if s < 0.45:
            return "aubergine"
        if s < 0.52 and lod < 2:
            return "membrane"
        return "pearl_shade" if lod < 2 and 232 < a < 308 else "pearl"
    body(g, bar, ((0.10, 0.22, 0.36, 0.45, 0.51, 0.58, 0.72, 0.92, 1.18, 1.46, 1.98), (0.10, 0.36, 0.45, 0.52, 0.86, 1.30, 1.98), (0.10, 0.44, 0.86, 1.98)),
         (12, 9, 6), paint, groove)
    groove_vein(g, bar, groove, 0.024, count=7)
    # carpus: armour cap with its horn
    plate(g, bar, 0.19, 0.60, 2, 178, "aubergine", "pearl", lift=0.042, ns=5, na=7,
          shape=((0, 0.40, 0.40), (0.35, 0.84, 0.84), (0.68, 1, 1), (0.88, 0.86, 0.86), (1, 0.48, 0.48)))
    thorn(g, bar.at(0.37, 90, 0.035), bar.normal(0.37, 90) - bar.u * 0.45, -bar.u * 0.30, 0.062 * st["k"], st["horn"] * 1.25, "pearl", 10)
    # crystals growing out below the cap on the leading side
    for q, (s, a, lean, rr, h, lv) in enumerate(((0.78, 46, -0.95, 0.050, 0.30, 1), (0.82, 20, -0.45, 0.038, 0.21, 0), (0.93, 38, -0.35, 0.030, 0.15, 0))[:st["gems"]]):
        crystal(g, bar.at(s, a, 0.0), bar.normal(s, a) + bar.u * lean, rr * st["k"], h * st["k"], lv=lv, twist=q)
    tendon(g, bar, st["k"])
    # socket of the ankle
    cup = [(0.06, 0.30, "pearl_shade"), (0.126, 0.30, "pearl_shade"), (0.178, 0.185, "pearl_shade"), (0.196, 0.095, "pearl"), (0.188, 0.050, "pearl"), (0.06, 0.044, "pearl")]
    shell(g, ankle, -bar.u, cup if lod == 0 else [cup[0], cup[1], (0.194, 0.090, "pearl"), cup[5]], 22 if lod == 0 else 16, lv=1)


def barrel(g, c, w):
    """Crowned knee drum between the cheeks."""
    lod = g.tool.lod
    h, r = 0.138, 0.226
    prof = [(0, -h), (r * 0.80, -h), (r * 0.94, -h * 0.72), (r, -h * 0.22), (r, h * 0.22), (r * 0.94, h * 0.72), (r * 0.80, h), (0, h)]
    Pen(g).lathe(c, w, prof if lod == 0 else [prof[0], prof[1], (r, 0), prof[6], prof[7]] if lod == 1 else [prof[0], (r, -h), (r, h), prof[7]], "safety", 25 if lod == 0 else 20, lv=2)


def crest(g, bar, c):
    """Pearl comb over the knee drum: grows out of the armour cap and ends above the thigh."""
    lod = g.tool.lod
    sec = ((-0.075, 0.190), (0.0, 0.310), (0.075, 0.190)) if lod == 2 else ((-0.062, 0.190), (-0.050, 0.262), (0.0, 0.288), (0.050, 0.262), (0.062, 0.190)) if lod == 0 else ((-0.062, 0.190), (-0.045, 0.275), (0.045, 0.275), (0.062, 0.190))
    n = (9, 4, 2)[lod]
    verts, loops = [], []
    for j in range(n + 1):
        t = j / n
        a = math.radians(38 + 142 * t)
        k = 1 - 0.40 * t ** 2.5
        out = bar.u * math.cos(a) + bar.v * math.sin(a)
        loops.append(list(range(len(verts), len(verts) + len(sec))))
        verts += [tuple(Vector(c) + bar.w * x * (0.55 + 0.45 * k) + out * (0.190 + (rr - 0.190) * k)) for x, rr in sec]
    faces, colors = rings(verts, loops, lambda i, k: "pearl", ("pearl", "pearl"))
    add_faces(g, verts, faces, colors)


def tendon(g, bar, k):
    lod = g.tool.lod
    if lod > 1:
        return
    n = (7, 3)[lod]
    s0, s1 = 0.98, 1.84
    line = [(s0 + (s1 - s0) * t, 0.085 * math.sin(math.pi * t ** 0.85)) for t in [j / n for j in range(n + 1)]]
    pts = [bar.at(s, 270, off) for s, off in line]
    pts = [bar.at(s0 - 0.05, 270, -0.05)] + pts[1:-1] + [bar.at(s1 + 0.05, 270, -0.05)]
    g.add(K.geo_sweep([tuple(p) for p in pts], circle(0.023 * k, (5, 4)[lod])), None, "bone", keep=True)
    verts, loops, half = [], [], 0.009
    for p, (s, _) in zip(pts[1:-1], line[1:-1]):                 # web between the tendon and the leg
        foot = bar.at(s, 270, -0.03)
        loops.append(list(range(len(verts), len(verts) + 4)))
        verts += [tuple(q + bar.w * x) for q, x in ((p, half), (foot, half), (foot, -half), (p, -half))]
    faces, colors = rings(verts, loops, lambda a, b: "membrane", ("membrane", "membrane"))
    add_faces(g, verts, faces, colors)


def foot(r, g, i):
    (_, _, ankle, tip), d, w, st = frames(i)
    lod = g.tool.lod
    n = (tip - ankle).length
    bar = Bar(ankle, tip, d, w, (
        (0.04, 0.0, 0.085, 0.085, 0.085, 2.0), (0.13, 0.005, 0.108, 0.118, 0.105, 2.2), (0.23, 0.008, 0.130, 0.134, 0.124, 2.3),
        (0.34, 0.008, 0.118, 0.122, 0.114, 2.2), (0.42, 0.008, 0.106, 0.110, 0.104, 2.1)), st["k"])
    orb(g, ankle, bar.u, 0.168, 22 if lod == 0 else 20)
    body(g, bar, ((0.10, 0.16, 0.24, 0.34, 0.42), (0.10, 0.24, 0.42), (0.10, 0.24, 0.42)), (12, 8, 5), lambda s, a, lod: "aubergine")
    keel(g, bar, 0.17, 0.365, 0.030, 0.034, "pearl", n=3)
    band = [(0.05, 0.350, "pearl"), (0.130, 0.360, "pearl"), (0.146, 0.390, "pearl"), (0.136, 0.425, "pearl"), (0.05, 0.437, "pearl")]
    shell(g, bar.local(0.0, 0.010), bar.u, band if lod == 0 else [band[0], band[2], band[4]], 19 if lod == 0 else 16, lv=1)
    for s in (-1, 1):
        thorn(g, bar.at(0.29, 0 if s > 0 else 180), bar.w * s + bar.u * 0.75, bar.u * 0.45, 0.030, 0.15, lv=1)
    claw(g, bar, n, st["k"])


def claw(g, bar, n, k):
    """Faceted crystal, bent inwards a little; its tip is the point on the ground."""
    lod = g.tool.lod
    sides = (6, 5, 4)[lod]
    rows = ((0.36, 0.008, 0.084), (0.50, 0.002, 0.108), (0.68, 0.008, 0.074)) if lod == 0 else ((0.36, 0.008, 0.092), (0.56, 0.004, 0.098))
    verts, loops = [], []
    for s, c, rr in rows:
        loops.append(list(range(len(verts), len(verts) + sides)))
        verts += [tuple(bar.local(s, c + math.sin(2 * math.pi * q / sides + math.pi / 2) * rr * k * 1.12, math.cos(2 * math.pi * q / sides + math.pi / 2) * rr * k)) for q in range(sides)]
    top = len(verts)
    verts.append(tuple(bar.local(n)))
    faces, colors = [tuple(loops[0])[::-1]], ["glow_pink"]
    for a, b in zip(loops, loops[1:]):
        faces += [(a[q], a[(q + 1) % sides], b[(q + 1) % sides], b[q]) for q in range(sides)]
        colors += ["glow_pink"] * sides
    faces += [(loops[-1][q], loops[-1][(q + 1) % sides], top) for q in range(sides)]
    add_faces(g, verts, faces, colors + ["glow_rose"] * sides)


def build(r, b):
    for i in range(LEGS):
        hip, knee, ankle, tip = leg_joints(i)
        g = r.part(f"Bein{i}", hip, b)
        upper(r, g, i)
        k = r.part(f"Knie{i}", knee, g)
        shin(r, k, i)
        f = r.part(f"Fuss{i}", ankle, k)
        foot(r, f, i)
        r.anchor(f"Krallenpunkt{i}", tip, f)
