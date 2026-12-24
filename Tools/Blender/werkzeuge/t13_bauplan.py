"""Blueprint · the prop of the build mode (key 7) and the model behind its icon.

A blue print on a dark field board: the left end of the sheet rolls up, a pale grid and the plan of a building with two
dimension lines are drawn on it, a thick ochre pencil lies across the lower right corner and sticks out over two edges.
The outline alone (roll on the left, pencil tip below, pencil end on the right) reads as "sheet with pencil".

Nothing moves: PROP = True (werkzeug_kit.check), no RIG, no take. The drawing is geometry in vertex colours, few and thick
lines, so it survives at 38 pixels. Every layer on the paper lies clearly above the one below it.

Space: Unity, metres. The origin is the middle of the board, the drawing faces the holder (-z) and up, like a clipboard.
u = right, v = up the sheet, w = out of the paper; at(u, v, w) is the only place that knows the tilt.
"""
import math

import werkzeug_kit as K
from mathutils import Vector

NAME = "Blueprint"
CATEGORY = "Tools"
GAME_MODEL = "Blueprint"
PROP = True
OLD_SIZE = (0.340, 0.215, 0.240)        # planned size of a new prop
SLOTS_MAX = 1
BUDGET = (4000, 2000, 700)
PARTS = ("Blatt", "Stift")
VIEWS = (("1_icon", -12.0, 24.0), ("2_seite", 90.0, 2.0), ("3_rueckseite", 155.0, 10.0))

K.PALETTE.update({
    "print_blue": ((0.07, 0.27, 0.66), K.MATTE),        # face of the sheet
    "print_back": ((0.55, 0.74, 0.93), K.MATTE),        # its back, seen on the roll
    "print_grid": ((0.24, 0.50, 0.86), K.MATTE),
    "print_line": ((0.88, 0.98, 1.00), K.MATTE),
    "pencil": ((0.98, 0.55, 0.06), K.PAINTED),
    "pencil_wood": ((0.93, 0.78, 0.55), K.MATTE),
    "pencil_lead": ((0.10, 0.10, 0.14), K.JOINT),
})

TILT = math.radians(48)                 # elevation of the paper's normal
RIGHT, UP = Vector((1, 0, 0)), Vector((0, math.cos(TILT), math.sin(TILT)))
OUT = Vector((0, math.sin(TILT), -math.cos(TILT)))


def at(u, v, w=0.0):
    return RIGHT * u + UP * v + OUT * w


def placed(geo):
    """Geometry drawn in (u, v, w) goes to its place in space."""
    verts, faces = geo
    return [tuple(at(*p)) for p in verts], faces


def slab(poly, w0, w1):
    """Closed plate with outline poly [(u, v), ...] between two heights."""
    n = len(poly)
    return placed(([(u, v, w) for w in (w0, w1) for u, v in poly],
                   [tuple(range(n))[::-1], tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]))


def lines(rects, w0, w1):
    """Union of upright rectangles (u0, u1, v0, v1) as one closed body: crossing lines never lie inside each other."""
    us = sorted({round(c, 5) for r in rects for c in r[:2]})
    vs = sorted({round(c, 5) for r in rects for c in r[2:]})
    full = {(i, j) for i in range(len(us) - 1) for j in range(len(vs) - 1)
            if any(r[0] < (us[i] + us[i + 1]) / 2 < r[1] and r[2] < (vs[j] + vs[j + 1]) / 2 < r[3] for r in rects)}
    index, verts, faces = {}, [], []

    def p(i, j, k):
        if (i, j, k) not in index:
            index[i, j, k] = len(verts)
            verts.append((us[i], vs[j], (w0, w1)[k]))
        return index[i, j, k]
    for i, j in sorted(full):
        faces.append((p(i, j, 1), p(i + 1, j, 1), p(i + 1, j + 1, 1), p(i, j + 1, 1)))
        faces.append((p(i, j, 0), p(i, j + 1, 0), p(i + 1, j + 1, 0), p(i + 1, j, 0)))
        for di, dj, a, b in ((-1, 0, (i, j), (i, j + 1)), (1, 0, (i + 1, j + 1), (i + 1, j)), (0, -1, (i + 1, j), (i, j)), (0, 1, (i, j + 1), (i + 1, j + 1))):
            if (i + di, j + dj) not in full:
                faces.append((p(*a, 0), p(*a, 1), p(*b, 1), p(*b, 0)))
    return placed((verts, faces))


def frame(u0, u1, v0, v1, t):
    """Four lines of thickness t inside a rectangle."""
    return [(u0, u1, v0, v0 + t), (u0, u1, v1 - t, v1), (u0, u0 + t, v0, v1), (u1 - t, u1, v0, v1)]


# ---------------------------------------------------------------- board, sheet, drawing
BOARD = (-0.104, 0.152, -0.122, 0.122)
SHEET_V = 0.114                         # half height of the sheet
SHEET_R = 0.138                         # its right edge
FLAT = -0.104                           # here the sheet leaves the board and rolls up
ROLL = (0.026, 0.015, 560)              # radius outside, radius inside, degrees
FACE = 0.0016                           # upper side of the paper


def board(p, t):
    u0, u1, v0, v1 = BOARD
    r = 0.014
    corner = t.pick(4, 2, 1)
    pts = [((u0 + u1) / 2 + x, (v0 + v1) / 2 + y) for x, y in K.rounded_rect(u1 - u0, v1 - v0, r, corner)]
    p.add(slab(pts, -0.0090, -0.0012), None, "gunmetal", 0.0016)
    # spring clamp over the upper edge
    p.add(slab([(-0.036, 0.102), (0.050, 0.102), (0.050, 0.132), (0.032, 0.141), (-0.018, 0.141), (-0.036, 0.132)], -0.0060, 0.0085), None, "steel", 0.0018)
    p.add(slab([(-0.029, 0.1065), (0.043, 0.1065), (0.043, 0.114), (-0.029, 0.114)], 0.0075, 0.0105), None, "gunmetal_dark")


def paper_path(t):
    """Middle line of the sheet in (u, w): flat from the right, then a spiral that rolls up over the paper."""
    r0, r1, total = ROLL
    steps = t.pick(44, 20, 12)
    out = [(SHEET_R, 0.0), (0.0, 0.0)]
    for i in range(steps + 1):
        f = i / steps
        a = math.radians(total) * f
        r = r0 + (r1 - r0) * (f * f * (3 - 2 * f) * 0.35 + f * 0.65) if i else r0
        out.append((FLAT - math.sin(a) * r, r0 - math.cos(a) * r))
    return out


def layer(path, w0, w1, half):
    """Strip along the path between two offsets, half = half height of the sheet."""
    n = len(path)
    rims = [[], []]
    for i, (u, w) in enumerate(path):
        a, b = path[max(0, i - 1)], path[min(n - 1, i + 1)]
        d = Vector((b[0] - a[0], b[1] - a[1])).normalized()
        nu, nw = d.y, -d.x                              # towards the reader on the flat part, inwards on the roll
        for rim, h in zip(rims, (w0, w1)):
            rim.append((u + nu * h, w + nw * h))
    ring = rims[1] + rims[0][::-1]
    m = len(ring)
    verts = [(u, v, w) for v in (-half, half) for u, w in ring]
    faces = [(i, (i + 1) % m, m + (i + 1) % m, m + i) for i in range(m)]
    for s in (0, m):                                    # the narrow sides as quads across the sheet
        faces += [(s + i, s + i + 1, s + m - 2 - i, s + m - 1 - i) for i in range(n - 1)]
    return placed((verts, faces))


def sheet(p, t):
    path = paper_path(t)
    p.add(layer(path, 0.0, FACE, SHEET_V), None, "print_blue", keep=True)
    (u0, w0), (u1, w1) = path[-2:]                      # the back ends a little before the face on all four sides
    back = [(path[0][0] - 0.0008, 0.0)] + path[1:-1] + [(u1 + (u0 - u1) * 0.3, w1 + (w0 - w1) * 0.3)]
    p.add(layer(back, -0.0016, 0.0006, SHEET_V - 0.0008), None, "print_back", keep=True)


def drawing(p, t):
    grid, plan, size = [(FACE - down, FACE + up) for down, up in ((0.0004, 0.0006), (0.0008, 0.0026), (0.0008, 0.0016))]
    if t.lod < 2:
        us, vs = [-0.066 + 0.036 * k for k in range(6)], [-0.076 + 0.038 * k for k in range(5)]
        p.add(lines([(u - 0.0011, u + 0.0011, -0.104, 0.104) for u in us] + [(-0.076, 0.130, v - 0.0011, v + 0.0011) for v in vs], *grid), None, "print_grid", keep=True)
    # plan: outer walls with a gate, one inner wall with a passage, a round silo
    a, b, c, d = -0.066, 0.086, -0.042, 0.080
    wall = 0.0100
    p.add(lines([(a, b, d - wall, d), (a, a + wall, c, d), (b - wall, b, c, d), (a, -0.030, c, c + wall), (0.012, b, c, c + wall),
                 (0.012, 0.012 + wall, c, 0.004), (0.012, 0.012 + wall, 0.040, d)], *plan), None, "print_line", keep=True)
    n = t.pick(28, 14, 8)
    ring = [[(-0.026 + r * math.cos(2 * math.pi * k / n), 0.030 + r * math.sin(2 * math.pi * k / n)) for k in range(n)] for r in (0.0125, 0.0200)]
    verts = [(u, v, w) for w in plan for r in ring for u, v in r]
    faces = []
    for k in range(n):
        j = (k + 1) % n
        faces += [(2 * n + k, 2 * n + j, 3 * n + j, 3 * n + k), (k, n + k, n + j, j), (n + k, 3 * n + k, 3 * n + j, n + j), (k, j, 2 * n + j, 2 * n + k)]
    p.add(placed((verts, faces)), None, "print_line", keep=True)
    if t.lod < 2:                                       # dimension lines below and beside the plan
        q = 0.0038
        p.add(lines([(a, 0.040, -0.071, -0.071 + q), (a, a + q, -0.082, -0.056), (0.040 - q, 0.040, -0.082, -0.056)], *size), None, "print_line", keep=True)
        p.add(lines([(0.110, 0.110 + q, c, d), (0.099, 0.125, c, c + q), (0.099, 0.125, d - q, d)], *size), None, "print_line", keep=True)


# ---------------------------------------------------------------- pencil
TIP, END = (0.008, -0.174), (0.202, 0.040)              # both ends stick out over the board
PENCIL_R = 0.0105


def pencil(t):
    d = Vector((END[0] - TIP[0], END[1] - TIP[1]))
    length = d.length
    middle = at((TIP[0] + END[0]) / 2, (TIP[1] + END[1]) / 2, FACE + 0.0030 + PENCIL_R)
    p = t.part("Stift", tuple(middle))
    axis = (at(*END) - at(*TIP)).normalized()
    side = axis.cross(OUT).normalized()
    start = middle - axis * length / 2

    def turned(profile, n, turn=0.0):
        verts, faces = [], []
        for s, r in profile:
            for k in range(n):
                a = 2 * math.pi * k / n + turn
                verts.append(tuple(start + axis * s + side * math.cos(a) * r + OUT * math.sin(a) * r))
        for i in range(len(profile) - 1):
            faces += [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for k in range(n)]
        return verts, faces + [tuple(range(n)), tuple(range((len(profile) - 1) * n, len(profile) * n))]
    r = PENCIL_R / math.cos(math.pi / 6)
    n = t.pick(18, 12, 6)
    p.add(turned([(0.040, r), (length - 0.040, r)], 6), None, "pencil", 0.0008, keep=True)
    p.add(turned([(0.0125, 0.0040), (0.0405, PENCIL_R * 0.985)], n), None, "pencil_wood", keep=True)
    p.add(turned([(0.0, 0.0006), (0.0130, 0.0047)], n), None, "pencil_lead", keep=True)
    p.add(turned([(length - 0.041, r * 1.05), (length - 0.022, r * 1.05)], n), None, "steel", 0.0008, keep=True)
    p.add(turned([(length - 0.023, r * 0.94), (length - 0.004, r * 0.94), (length, r * 0.62)], n), None, "gunmetal_dark", keep=True)


def shape(t):
    body = t.part("Gehaeuse")
    board(body, t)
    paper = t.part("Blatt")
    sheet(paper, t)
    drawing(paper, t)
    pencil(t)


def build():
    t = K.Tool(NAME, CATEGORY, "Bauplan: Blaupause mit Raster, Grundriss und Maßlinien auf einer Klemmplatte, linkes Ende aufgerollt, Zeichenstift quer darüber. "
                               "Unbewegtes Requisit des Baumodus; Ursprung = Mitte der Platte, die Zeichnung schaut nach -Z und oben.")
    t.size = 0.36
    return t.build_levels(shape, BUDGET)
