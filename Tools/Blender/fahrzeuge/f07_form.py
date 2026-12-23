"""f07 leviathan · measures, colours and the shape library shared by f07_kopf.py, f07_leib.py and f07_leviathan.py.

Unity space, metres of the model (the game scales it by FIT, see f07_leviathan.py). The gullet runs along z at y = AXIS_Y; angles are
seen from the front of the game's axes: 0 = right (+x), 90 = top, 180 = left, -90 = belly.

Shape helpers keep a local called `self` that is a pen: fahrzeug_kit._source() then skips them and the audit names the line of
f07_kopf / f07_leib that asked for the shape instead of a line in here.
"""
import math

from mathutils import Matrix, Vector

import fahrzeug_kit as V
from fahrzeug_kit import K, Pen, add_faces, axis_frame, smooth

NAME = "AlienVehicle_Leviathan"
AXIS_Y = 9.0
FIT = 0.7356                                              # scale the game gives the model (18 m / its height)
SIDES = ((-1, "L"), (1, "R"))

# ------------------------------------------------------------------ colours
SHELL = 10                                               # Field Finish class "alien shell" (uv1.x = 11)
NIGHT, BONE, GLOW, HOT = "lev_night", "lev_bone", "glow_orange", "glow_orange_hot"
STOPS = ((0.0, "#15182F"), (0.22, "#1B2F5C"), (0.48, "#2A6E8C"), (0.72, "#7FBFBD"), (0.90, "#E9E4CF"), (1.0, "#F8EBD2"))
RAMP = 22
K.PALETTE.update({
    NIGHT: (V.hexc("#12142A"), K.JOINT),
    BONE: (V.hexc("#F1E2C4"), SHELL),
    GLOW: (V.hexc("#FF7A1A"), K.CRYSTAL),
    HOT: (V.hexc("#FFC067"), K.CRYSTAL),
})
for _i in range(RAMP + 1):
    _t = _i / RAMP
    _k = next(k for k in range(len(STOPS) - 1) if _t <= STOPS[k + 1][0] + 1e-9)
    (_a, _ca), (_b, _cb) = STOPS[_k], STOPS[_k + 1]
    K.PALETTE[f"lev_t{_i:02d}"] = (tuple(p + (q - p) * (_t - _a) / (_b - _a) for p, q in zip(V.hexc(_ca), V.hexc(_cb))), SHELL)


def tone(t):
    """Skin colour: 0 = abyss, 0.25 deep blue, 0.5 teal, 0.75 sea foam, 1 = ivory."""
    return f"lev_t{int(round(clamp(t) * RAMP)):02d}"


# ------------------------------------------------------------------ small maths
def clamp(t, a=0.0, b=1.0):
    return min(max(t, a), b)


def ease(t):
    t = clamp(t)
    return t * t * (3 - 2 * t)


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


def out(a):
    return Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0.0))


def polar(r, a, z):
    return Vector((r * math.cos(math.radians(a)), AXIS_Y + r * math.sin(math.radians(a)), z))


def bump(a, c, w):
    """Soft hill of height 1 at angle c (degrees), w = its half width."""
    d = (a - c + 180) % 360 - 180
    return math.exp(-(d / w) ** 2)


def oval(a, top, side, bottom):
    s, c = math.sin(math.radians(a)), math.cos(math.radians(a))
    return 1 / math.sqrt((c / side) ** 2 + (s / (top if s >= 0 else bottom)) ** 2)


def pick(lod, *values):
    return values[min(lod, len(values) - 1)]


# ------------------------------------------------------------------ shapes
def loops(part, rows, n, colors, ends="ring"):
    """Skin round the gullet: rows[i](angle) -> point, n = points per row for the three levels, colors[i] = colour of the stretch
    to the next row or a function of the angle. ends: "ring" = the last row joins the first (a closed hoop), "poles" = the
    first and last row are single points."""
    self = Pen(part)  # noqa: F841
    n = n[part.tool.lod] if isinstance(n, tuple) else n
    verts, index, faces, tones = [], [], [], []
    for i, row in enumerate(rows):
        if ends == "poles" and i in (0, len(rows) - 1):
            index.append([len(verts)] * n)
            verts.append(row(0.0))
            continue
        index.append(list(range(len(verts), len(verts) + n)))
        verts += [row(360.0 * k / n) for k in range(n)]
    last = len(rows) if ends == "ring" else len(rows) - 1
    for i in range(last):
        a, b = index[i], index[(i + 1) % len(rows)]
        for k in range(n):
            f = [a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]]
            faces.append(tuple(q for x, q in enumerate(f) if q not in f[:x]))
            c = colors[i]
            tones.append(c(360.0 * (k + 0.5) / n) if callable(c) else c)
    add_faces(part, verts, faces, tones)


def _rim(x, width):
    x = min(x, 1 - x)
    return 1.0 if x >= width else math.sqrt(max(0.0, 1 - (1 - x / width) ** 2))


def samples(m, lod, w, marks=()):
    """Parameters 0..1 with m inner pieces, extra rows on the rounded rims and a strip of its own for each mark (centre, half width)."""
    if m <= 1:
        return [0.0, 0.5, 1.0] if m else [0.0, 1.0]
    if lod == 2:
        return [i / m for i in range(m + 1)]
    v = [0.0] + ([w * 0.28] if lod == 0 else []) + [w + (1 - 2 * w) * i / m for i in range(m + 1)] + ([1 - w * 0.28] if lod == 0 else []) + [1.0]
    for c, h in marks:
        v = [x for x in v if x in (0.0, 1.0) or abs(x - c) > h * 2.0] + [c - h, c + h]
    return sorted(v)


def sheet(part, fn, nu, nv, thick, front, back=NIGHT, look=None, centre=None, w=(0.12, 0.10), mu=(), mv=(), share=0.5, lv=2, far=()):
    """Pebble-edged shell over the surface fn(u, v): front and back skin meet in one rounded rim. far = the values of u on level 2
    (to keep coloured strips there). nu, nv = pieces per level of
    detail; thick, front and back may be functions of (u, v). The front skin looks along `look` or away from `centre`."""
    self = Pen(part)  # noqa: F841
    lod = part.tool.lod
    if lod > lv:
        return
    us, vs = samples(pick(lod, *nu), lod, w[0], mu if lod < 2 else ()), samples(pick(lod, *nv), lod, w[1], mv if lod < 2 else ())
    us = list(far) if far and lod == 2 else us
    e, rows, sign = 1e-3, [], 0.0
    for v in vs:
        row = []
        for u in us:
            a, b = clamp(u, 0.02, 0.98), clamp(v, 0.02, 0.98)
            n = (Vector(fn(a + e, b)) - Vector(fn(a - e, b))).cross(Vector(fn(a, b + e)) - Vector(fn(a, b - e))).normalized()
            p = Vector(fn(u, v))
            sign += n.dot(Vector(look) if look is not None else p - Vector(centre))
            t = (thick(u, v) if callable(thick) else thick)
            row.append((p, n, t * _rim(u, w[0]) * _rim(v, w[1])))
        rows.append(row)
    sign = 1.0 if sign >= 0 else -1.0
    nu, nv = len(us), len(vs)
    verts, top, low = [], {}, {}
    for j in range(nv):
        for i in range(nu):
            p, n, t = rows[j][i]
            top[i, j] = low[i, j] = len(verts)
            verts.append(p + n * (sign * t * share))
            if 0 < i < nu - 1 and 0 < j < nv - 1:
                low[i, j] = len(verts)
                verts.append(p - n * (sign * t * (1 - share)))
    faces, colors = [], []
    for j in range(nv - 1):
        for i in range(nu - 1):
            uc, vc = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
            for grid, c in ((top, front), (low, back)):
                f = (grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1])
                faces.append(f if grid is top else f[::-1])
                colors.append(c(uc, vc) if callable(c) else c)
    seen, keep = set(), []                                # a piece one row wide has the same corners in front and behind
    for k, f in enumerate(faces):
        if frozenset(f) not in seen:
            seen.add(frozenset(f))
            keep.append(k)
    add_faces(part, verts, [faces[k] for k in keep], [colors[k] for k in keep])


def tube(part, points, color, n=(12, 7, 5), steps=(4, 2, 1), flat=1.0, up=(0, 1, 0), lv=2):
    """Body along smooth points (x, y, z, radius) with a pole at both ends; `color` may be a function of the share of its length,
    `flat` stretches the section along `up`."""
    self = Pen(part)  # noqa: F841
    lod = part.tool.lod
    if lod > lv:
        return
    n = pick(lod, *n)
    path = smooth([tuple(p) for p in points], pick(lod, *steps))
    verts, faces, colors, m = [], [], [], len(path)
    for i, p in enumerate(path):
        t = (Vector(path[min(m - 1, i + 1)][:3]) - Vector(path[max(0, i - 1)][:3])).normalized()
        side = t.cross(Vector(up)).normalized()
        top = side.cross(t)
        for k in range(n):
            a = 2 * math.pi * k / n
            verts.append(Vector(p[:3]) + (side * math.cos(a) + top * math.sin(a) * flat) * max(p[3], 0.012))
    for i, j in ((0, 1), (m - 1, m - 2)):
        a, b = Vector(path[i][:3]), Vector(path[j][:3])
        verts.append(a + (a - b).normalized() * max(path[i][3], 0.012) * 0.6)
    for i in range(m - 1):
        c = color((i + 0.5) / (m - 1)) if callable(color) else color
        for k in range(n):
            faces.append((i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k))
            colors.append(c)
    first, last = colors[0], colors[-1]
    for row, pole, c in ((0, m * n, first), ((m - 1) * n, m * n + 1, last)):
        faces += [(row + k, row + (k + 1) % n, pole) for k in range(n)]
        colors += [c] * n
    add_faces(part, verts, faces, colors)


def turned(part, centre, axis, rows, n=(20, 12, 7), lv=2, ring=False, wave=None, squash=(1.0, 1.0)):
    """Turned body, rows (radius, height, colour to the next row; the colour may be a function of the angle). Radius 0 = pole.
    ring: the last row joins the first. wave(angle, row) = factor on the radius."""
    self = Pen(part)  # noqa: F841
    if part.tool.lod > lv:
        return
    n = pick(part.tool.lod, *n)
    m, verts, faces, colors, index = axis_frame(centre, axis), [], [], [], []
    for j, (q, h, _) in enumerate(rows):
        if q <= 0:
            index.append([len(verts)] * n)
            verts.append(m @ Vector((0, 0, h)))
            continue
        index.append(list(range(len(verts), len(verts) + n)))
        for k in range(n):
            a = 2 * math.pi * k / n
            f = q * (wave(360.0 * k / n, j) if wave else 1.0)
            verts.append(m @ Vector((f * math.cos(a) * squash[0], f * math.sin(a) * squash[1], h)))
    for i in range(len(rows) if ring else len(rows) - 1):
        a, b, c = index[i], index[(i + 1) % len(rows)], rows[i][2]
        for k in range(n):
            f = [a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]]
            faces.append(tuple(q for x, q in enumerate(f) if q not in f[:x]))
            colors.append(c(360.0 * (k + 0.5) / n) if callable(c) else c)
    add_faces(part, verts, faces, colors)


def fang(part, base, axis, bend, h, r, color=BONE, tip=None, n=(6, 4, 3), lv=0, up=(0, 0, 1), sink=0.12, steps=(2, 1, 1)):
    """Curved tooth standing on `base`; `bend` pulls its tip aside."""
    self = Pen(part)  # noqa: F841
    a, q = Vector(axis).normalized(), Vector(bend)
    pts = [Vector(base) + a * h * t + q * h * t * t for t in (-sink, 0.25, 0.62, 1.0)]
    tube(part, [(*p, w) for p, w in zip(pts, (r * 0.85, r, r * 0.6, 0.02))], (lambda t: tip if t > 0.7 else color) if tip else color, n, steps, 0.7, up, lv)


# ------------------------------------------------------------------ the kit, for this module only
def install():
    """* fahrzeug_kit.check() wants every "Ring*" to turn about y (hover vehicles). VehicleBay.AnimateHeavy never spins them that way
         when a rig exists, and Ring4 faces forward: exactly this finding is dropped here.
       * The rider of this vehicle is a person of the game in a model that the game scales by FIT: the dummy is drawn 1 / FIT as big.
       * Preview only: thin film on the shells like the game's shader class, the floor far below the floating body."""
    check, studio, material, dummy = V.check, V.studio, V.Vehicle.material, V.dummy

    def own_check(r, mod):
        bad = check(r, mod)
        if getattr(mod, "NAME", None) != NAME:
            return bad
        bad = [b for b in bad if not (b.startswith("Ring") and b.endswith("turns this name about y"))]
        return bad + (mod.rider_check(r) if hasattr(mod, "rider_check") else [])

    def own_studio(scene, ground=True):
        studio(scene, ground)
        floor = V.bpy.data.objects.get("Boden")
        if floor and "Schlundkern" in V.bpy.data.objects:
            floor.location.z = -22.0
            floor.scale = (3, 3, 1)

    def own_material(self, color):
        fresh = color not in self._materials
        mat = material(self, color)
        if fresh and self.name == NAME and K.PALETTE[color][1] == SHELL:
            bsdf = mat.node_tree.nodes.get("Principled BSDF")
            for key, value in (("Roughness", 0.32), ("Thin Film Thickness", 380.0), ("Thin Film IOR", 1.6), ("Specular IOR Level", 0.6)):
                if key in bsdf.inputs:
                    bsdf.inputs[key].default_value = value
        return mat

    def own_dummy(r, joints, name="Puppe"):
        if r.name != NAME:
            return dummy(r, joints, name)
        seat = next(Vector(p) for n, p, _ in r.anchors if n == "Sitzpunkt")
        made = dummy(r, joints, name)
        grow = Matrix.Translation(K.B(seat)) @ Matrix.Scale(1 / FIT, 4)
        for o in made:
            o.data.transform(grow)
        return made
    V.check, V.studio, V.Vehicle.material, V.dummy = own_check, own_studio, own_material, own_dummy


if not getattr(V, "_f07_installed", False):
    V._f07_installed = True
    install()
