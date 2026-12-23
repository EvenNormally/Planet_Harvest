"""f07 leviathan (AlienVehicle_Leviathan): a floating planet eater of alien make, grown rather than built.

Mother-of-pearl shells instead of a hull (Docs/Art/ART_BIBLE.md, "Alien-Tech"): every segment of the body is a dark drum
wrapped in six growing shells that lift off towards the rear and shade the segment behind them. The segments do not touch:
between two of them hangs an orange lens, seen through the gap under the flared shells. The head is the maw: a rolled
pearl lip, six claw blades ("Kiefer0".."Kiefer5") that float in front of it, a throat with twisted ribs, three
counter-rotating rings ("Ring", "Ring2", "Ring3") and the glowing core ("Schlundkern"). Two long horns sweep back from the
brows, two scythe wings of two floating halves each ("Flosse_*", "Flosse_*1"), sickle fins on the back, rows of swept
blades along the flanks, feelers below and a crescent tail with streamers. One accent colour: orange, only on glow slots.
Stage parts: Schlundkrone (1, six tusks), Grossschlund with the floating halo Ring4 (2, a mane of blades), Schubflossen with
Strudel_L / Strudel_R (3, two ring thrusters).

Unity space, metres, z = swimming direction (forward). The body axis runs at y 9. All pivots, axes and rest poses of the
moving parts are those of the game's movement table (Vehicles/VehicleMotions.cs). The game fits heavy vehicles into their spec
box (VehicleBay.BuildHeavy: SpawnFitted to 26 x 18 x 60 m, uniform scale over ALL renderers, stage parts included), so the
height of the model (about 26.1 m) sets its size in the game: about 0.70 of this one.
"""
import math

from mathutils import Matrix, Vector

import fahrzeug_kit as V
from fahrzeug_kit import K, X, Y, Z, Hull, Pen, add_faces, axis_frame, shell, smooth

NAME = "AlienVehicle_Leviathan"
CATEGORY = "AlienTech"
DESCRIPTION = ("Leviathan: schwebender Planetenfresser aus Perlmuttschalen, sechs freie Segmente mit Leuchtlinsen dazwischen, Schlund "
               "mit sechs Klauen (Kiefer0-5), drei Ringen (Ring/Ring2/Ring3) und Schlundkern, Augen mit Lidern, Kiemen, Sichelflossen, "
               "Hoerner, Barteln, Ranken, Schwanzsichel. Pivot wie das alte Modell (Koerperachse y 9).")
SIZE = 65.0
OLD_SIZE = (31.57, 26.8, 63.0)                           # of the first model, the contract allows 10 % either way
AO_REACH = 2.2
PARTS = ("Ring", "Ring2", "Ring3", "Schlundkern", "Segment0", "Segment1", "Segment2", "Segment3", "Segment4", "Segment5",
         "Schwanzflosse", "Kiefer0", "Kiefer3", "Flosse_L", "Flosse_R", "Steuerkugel", "Schlundkrone", "Grossschlund", "Ring4",
         "Schubflossen", "Strudel_L", "Strudel_R")
ANCHORS = ("Sitzpunkt", "Augpunkt", "Hand_L", "Hand_R", "Schlundpunkt", "Kamerapunkt")

SHELL = 10                                               # Field Finish "alien shell" (uv1.x = 11)
NIGHT, DEEP, VIOLET, LILAC, ROSE, PEARL, BONE = "lev_night", "lev_deep", "lev_violet", "lev_lilac", "lev_rose", "lev_pearl", "lev_bone"
GLOW, HOT = "glow_orange", "glow_orange_hot"             # one accent: the second one is only the hot heart of a lens
K.PALETTE.update({
    NIGHT: (V.hexc("#1E1A36"), K.JOINT),
    DEEP: (V.hexc("#342E68"), SHELL),
    VIOLET: (V.hexc("#6A5CB0"), SHELL),
    LILAC: (V.hexc("#A2B0E6"), SHELL),
    ROSE: (V.hexc("#F0C2D2"), SHELL),
    PEARL: (V.hexc("#E3E2F0"), SHELL),
    BONE: (V.hexc("#EDE0C7"), K.PAINTED),
    GLOW: (V.hexc("#FF7F1E"), K.CRYSTAL),
    HOT: (V.hexc("#FFB65C"), K.CRYSTAL),
})

# growth lines of the shells: a ramp of close tones from the deep front edge to the rose rim
STOPS = ((0.0, DEEP), (0.26, VIOLET), (0.52, LILAC), (0.80, PEARL), (1.0, ROSE))
RAMP = 18


def _ramp():
    for i in range(RAMP + 1):
        t = i / RAMP
        k = next(k for k in range(len(STOPS) - 1) if t <= STOPS[k + 1][0] + 1e-9)
        (t0, a), (t1, b) = STOPS[k], STOPS[k + 1]
        w = (t - t0) / (t1 - t0)
        K.PALETTE[f"lev_r{i:02d}"] = (tuple(p + (q - p) * w for p, q in zip(K.PALETTE[a][0], K.PALETTE[b][0])), SHELL)


_ramp()


def ramp(t):
    return f"lev_r{int(round(clamp(t) * RAMP)):02d}"


def grown(start, end, vein=None):
    """Colour of a shell (u across, v from the front to the rear edge): the ramp between two shares of its length, with a glowing vein along the keel between two others."""
    def tone(u, v):
        return GLOW if vein and abs(u - 0.5) < 0.02 and vein[0] < v < vein[1] else ramp((v - start) / (end - start))
    return tone


# ------------------------------------------------------------------ the kit, for this module only
def _install():
    """* fahrzeug_kit.check() expects every "Ring*" to turn about y (hover vehicles, VehicleBay.Show). Heavy vehicles turn
         them about their movement table's axis, and the maw's rings face forward: exactly this finding is dropped here.
       * Preview only: shells get a thin film like the game's shader class, the floor lies below the floating body."""
    check, studio, material = V.check, V.studio, V.Vehicle.material

    def own_check(r, mod):
        bad = check(r, mod)
        if getattr(mod, "NAME", None) != NAME:
            return bad
        return [b for b in bad if not (b.startswith("Ring") and b.endswith("turns this name about y"))]

    def own_studio(scene, ground=True):
        studio(scene, ground)
        floor = V.bpy.data.objects.get("Boden")
        if floor and "Schlundkern" in V.bpy.data.objects:
            floor.location.z = -16.0

    def own_material(self, color):
        fresh = color not in self._materials
        mat = material(self, color)
        if fresh and self.name == NAME and K.PALETTE[color][1] == SHELL:
            bsdf = mat.node_tree.nodes.get("Principled BSDF")
            for key, value in (("Roughness", 0.30), ("Thin Film Thickness", 420.0), ("Thin Film IOR", 1.9), ("Specular IOR Level", 0.7)):
                if key in bsdf.inputs:
                    bsdf.inputs[key].default_value = value
        return mat
    V.check, V.studio, V.Vehicle.material = own_check, own_studio, own_material


_install()


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


def clamp(t, a=0.0, b=1.0):
    return min(max(t, a), b)


def ease(t):
    t = clamp(t)
    return t * t * (3 - 2 * t)


# ------------------------------------------------------------------ dimensions
AXIS_Y = 9.0
JOINTS = (4.0, -4.5, -12.0, -18.5, -24.0, -28.5)         # front ends of Segment0..5 (their pivots on the axis)
TAIL_END = -31.8
FLUKE_Z = -31.0
THROAT_IN, THROAT_Z, THROAT_END = 5.5, 24.6, 16.5
HINGE_R, HINGE_Z = 6.30, 26.15                           # pivots of the claw blades in front of the lip
RINGS = (("Ring", 23.6), ("Ring2", 21.2), ("Ring3", 19.0))
KERN_Z = 17.4
SEAT_POINT = Vector((0, 20.95, 11.30))
ORB = Vector((0, 21.10, 12.45))
GRIP = Vector((0.32, 21.32, 12.20))
MOUND = Vector((0, 18.50, 11.50))
BARBEL = [Vector((6.6, 6.2, 25.0)), Vector((8.6, 5.0, 23.9)), Vector((10.6, 3.9, 22.0))]
TENDRIL = [Vector((2.6, 1.2, 20.5)), Vector((3.0, -0.4, 19.6)), Vector((3.3, -1.9, 18.2)), Vector((3.4, -2.9, 16.6))]
DORSAL = ((0, (0, 18.1327, 0.05)), (1, (0, 16.872, -7.95)), (2, (0, 15.6055, -14.95)))
FIN_ROOT, FIN_BEND = Vector((9.2, 6.1, 13.0)), Vector((12.475, 4.57, 14.1879))
JET = Vector((7.6, 6.6, -22.65))
VORTEX = Vector((7.6, 6.6, -25.27))

BODY = Hull([                                            # z, top, waist, bottom, half width, exponents
    (26.0, 16.0, 9.0, 2.0, 7.0, 2.1, 2.1), (24.0, 17.2, 9.0, 1.0, 7.7, 2.1, 2.1), (20.0, 18.3, 8.9, 0.3, 9.0, 2.1, 2.1),
    (14.0, 18.8, 8.8, 0.0, 9.8, 2.1, 2.1), (8.0, 18.6, 8.8, 0.2, 9.9, 2.1, 2.1), (2.0, 18.0, 8.9, 0.6, 9.4, 2.1, 2.1),
    (-4.5, 17.0, 9.0, 1.2, 8.8, 2.1, 2.1), (-12.0, 15.8, 9.0, 2.2, 7.9, 2.1, 2.1), (-18.5, 14.4, 9.0, 3.4, 6.8, 2.1, 2.1),
    (-24.0, 13.0, 9.0, 4.7, 5.5, 2.1, 2.1), (-28.5, 11.8, 9.0, 6.0, 4.0, 2.1, 2.1), (TAIL_END, 10.9, 9.0, 7.1, 2.6, 2.1, 2.1),
    (-35.0, 10.3, 9.0, 7.7, 1.9, 2.1, 2.1)])


def rad(z, a, off=0.0):
    """Point `off` metres above the body surface, straight out from the axis (no shift along z)."""
    return BODY.raw(z, a) + Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0)) * off


def girth(z):
    """Size of the body there, 1 at the head."""
    return BODY.raw(z, 0).x / 9.0


def polar(r, a, z):
    return Vector((r * math.cos(math.radians(a)), AXIS_Y + r * math.sin(math.radians(a)), z))


# ------------------------------------------------------------------ shapes
def samples(n, lod, w, marks=(), rise=0.0):
    """Parameters from 0 to 1 with extra rows at the rounded rims; `marks` (centre, half width) become a strip of their own."""
    m = max(2, int(round(n * (1.0, 0.5, 0.3)[lod])))
    if lod == 2:
        out = [i / m for i in range(m + 1)]
        return out if not rise else [0.0, rise] + out[2:]                 # the shoulder of a shell stays where it is
    out = [0.0] + ([w * 0.28] if lod == 0 else []) + [w + (1 - 2 * w) * i / m for i in range(m + 1)] + ([1 - w * 0.28] if lod == 0 else []) + [1.0]
    for c, h in marks:
        out = [x for x in out if x in (0.0, 1.0) or abs(x - c) > h * 2.2] + [c - h, c + h]
    return sorted(out)


def sheet(part, fn, nu, nv, thick, color, back=NIGHT, centre=None, out=None, w=(0.12, 0.10), mu=(), mv=(), share=0.5, rise=0.0, lv=2):
    """Pebble-edged shell over the surface fn(u, v): both skins meet in one rounded rim (no side faces). `thick` and the two
    colours may be functions of (u, v); the front skin looks away from `centre` (or along `out`)."""
    lod = part.tool.lod
    if lod > lv:
        return
    us, vs = samples(nu, lod, w[0], mu if lod < 2 else ()), samples(nv, lod, w[1], mv if lod < 2 else (), rise)
    e = 1e-3

    def q(x, width):
        x = min(x, 1 - x)
        return 1.0 if x >= width else math.sqrt(max(0.0, 1 - (1 - x / width) ** 2))
    rows, sign = [], 0.0
    for v in vs:
        row = []
        for u in us:
            a, b = clamp(u, 0.02, 0.98), clamp(v, 0.02, 0.98)
            n = (Vector(fn(a + e, b)) - Vector(fn(a - e, b))).cross(Vector(fn(a, b + e)) - Vector(fn(a, b - e))).normalized()
            p = Vector(fn(u, v))
            sign += n.dot(Vector(out) if out is not None else p - Vector(centre))
            t = (thick(u, v) if callable(thick) else thick) * q(u, w[0]) * q(v, w[1])
            row.append((p, n, t))
        rows.append(row)
    sign = 1.0 if sign >= 0 else -1.0
    nu, nv = len(us), len(vs)
    verts, front, behind = [], {}, {}
    for j in range(nv):
        for i in range(nu):
            p, n, t = rows[j][i]
            front[i, j] = len(verts)
            verts.append(p + n * (sign * t * share))
            if 0 < i < nu - 1 and 0 < j < nv - 1:
                behind[i, j] = len(verts)
                verts.append(p - n * (sign * t * (1 - share)))
            else:
                behind[i, j] = front[i, j]
    faces, colors = [], []
    for j in range(nv - 1):
        for i in range(nu - 1):
            uc, vc = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
            for grid, c in ((front, color), (behind, back)):
                faces.append((grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]))
                colors.append(c(uc, vc) if callable(c) else c)
    add_faces(part, verts, faces, colors)


def bands(*steps):
    """Growth bands of a shell: (share of the length, colour) from the front to the rear edge."""
    return lambda u, v: next((c for t, c in steps if v <= t), steps[-1][1])


def tube(part, points, color, n=12, steps=4, flat=1.0, up=Y, lv=2):
    """Body along smooth points (x, y, z, radius) closed by a pole at both ends; `color` may be a function of the share of its
    length, `flat` squashes the section along `up`."""
    lod = part.tool.lod
    if lod > lv:
        return
    n = max(4, int(round(n * (1.0, 0.6, 0.42)[lod])))
    path = smooth([tuple(p) for p in points], (steps, max(1, steps // 2), 1)[lod])
    verts, faces, colors, m = [], [], [], len(path)
    for i, p in enumerate(path):
        t = (Vector(path[min(m - 1, i + 1)][:3]) - Vector(path[max(0, i - 1)][:3])).normalized()
        side = t.cross(Vector(up)).normalized()
        top = side.cross(t)
        for k in range(n):
            a = 2 * math.pi * k / n
            verts.append(Vector(p[:3]) + (side * math.cos(a) + top * math.sin(a) * flat) * max(p[3], 0.01))
    for end, (i, j) in ((0, (0, 1)), (m - 1, (m - 1, m - 2))):
        a, b = Vector(path[i][:3]), Vector(path[j][:3])
        verts.append(a + (a - b).normalized() * path[i][3] * 0.6)
    for i in range(m - 1):
        c = color((i + 0.5) / (m - 1)) if callable(color) else color
        for k in range(n):
            faces.append((i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k))
            colors.append(c)
    for row, pole, c in ((0, m * n, colors[0]), ((m - 1) * n, m * n + 1, colors[-1])):
        faces += [(row + k, row + (k + 1) % n, pole) for k in range(n)]
        colors += [c] * n
    add_faces(part, verts, faces, colors)


def spun(part, rows, n, lod_n=(1.0, 0.6, 0.4), section=None):
    """Closed body of the shape of the trunk: rows (z, offset to the surface, share of the radius, colour to the next row),
    poles at both ends (share 0)."""
    n = max(8, int(round(n * lod_n[part.tool.lod])))
    verts, faces, colors, index = [], [], [], []
    for z, off, f, _ in rows:
        if f <= 0:
            index.append([len(verts)] * n)
            verts.append(Vector((0, AXIS_Y, z)))
            continue
        index.append(list(range(len(verts), len(verts) + n)))
        for k in range(n):
            p = (section or rad)(z, 360.0 * k / n, off)
            verts.append(Vector((p.x * f, AXIS_Y + (p.y - AXIS_Y) * f, z)))
    for i in range(len(rows) - 1):
        a, b = index[i], index[i + 1]
        for k in range(n):
            j = (k + 1) % n
            f = [a[k], a[j], b[j], b[k]]
            f = [q for x, q in enumerate(f) if q not in f[:x]]
            faces.append(tuple(f))
            colors.append(rows[i][3])
    add_faces(part, verts, faces, colors)


def turned_rows(part, centre, axis, rows, n, lv=2):
    """Turned body, rows (radius, height, colour to the next row), closed by a pole at both ends."""
    if part.tool.lod > lv:
        return
    n = max(6, int(round(n * (1.0, 0.6, 0.4)[part.tool.lod])))
    m, verts, faces, colors, index = axis_frame(centre, axis), [], [], [], []
    for q, z, _ in rows:
        index.append([len(verts)] * n if q <= 0 else list(range(len(verts), len(verts) + n)))
        verts += [m @ Vector((0, 0, z))] if q <= 0 else [m @ Vector((q * math.cos(2 * math.pi * k / n), q * math.sin(2 * math.pi * k / n), z)) for k in range(n)]
    for i in range(len(rows) - 1):
        for k in range(n):
            f = [index[i][k], index[i][(k + 1) % n], index[i + 1][(k + 1) % n], index[i + 1][k]]
            faces.append(tuple(q for x, q in enumerate(f) if q not in f[:x]))
            colors.append(rows[i][2])
    add_faces(part, verts, faces, colors)


def crystal(part, base, axis, r, h, color=GLOW, tip=HOT, sides=6, lv=1, foot=0.12):
    """Six-sided crystal standing on `base` along `axis`."""
    lod = part.tool.lod
    if lod > lv:
        return
    m, sides = axis_frame(base, axis), sides if lod == 0 else 4
    verts = [(0, 0, -h * foot)]
    for rr, z in ((r * 0.62, -h * 0.04), (r, h * 0.22), (r * 0.72, h * 0.66)):
        verts += [(rr * math.cos(2 * math.pi * k / sides), rr * math.sin(2 * math.pi * k / sides), z) for k in range(sides)]
    verts.append((0, 0, h))
    faces, colors = [], []
    for k in range(sides):
        j = (k + 1) % sides
        faces += [(0, 1 + j, 1 + k), (1 + k, 1 + j, 1 + sides + j, 1 + sides + k),
                  (1 + sides + k, 1 + sides + j, 1 + 2 * sides + j, 1 + 2 * sides + k), (1 + 2 * sides + k, 1 + 2 * sides + j, 1 + 3 * sides)]
        colors += [color, color, color, tip]
    add_faces(part, [m @ Vector(v) for v in verts], faces, colors)


def lens(part, centre, axis, r, n=20, ring=PEARL, lv=1, deep=0.5):
    """Glowing lens in a rolled ring."""
    if part.tool.lod > lv:
        return
    shell(part, centre, axis, [(r * 0.80, -r * deep, NIGHT), (r * 1.18, -r * deep, ring), (r * 1.32, r * 0.10, ring), (r * 1.16, r * 0.30, ring),
                               (r * 0.92, r * 0.22, NIGHT)], n, lv=lv)
    Pen(part).lathe(centre, axis, [(0, -r * deep * 0.8), (r * 0.88, -r * deep * 0.8), (r * 0.90, r * 0.02), (r * 0.62, r * 0.26), (0, r * 0.38)], GLOW, n, lv=lv)


def plate(part, z0, z1, a0, a1, lift, tone, nu=9, nv=10, taper=0.18, tongue=0.9, keel=0.0, crown=0.25, thick=0.42, back=NIGHT, mirror=True,
          skew=0.0, rise=0.2, peak=0.0, mu=(), mv=(), lv=2):
    """One shell of the trunk from its front edge z0 (sunk into the drum) to its flared rear edge z1. lift = offsets to the
    surface (front edge, shoulder, rear edge); the rear edge is a tongue, narrower than the front by `taper`."""
    fn = plate_fn(z0, z1, a0, a1, lift, taper, tongue, keel, crown, skew, rise, peak)
    zm = (z0 + z1) / 2
    for s in ((1, -1) if mirror else (1,)):
        sheet(part, (lambda u, v: mir(fn(u, v), s)), nu, nv, thick, tone, back, centre=(0, AXIS_Y, zm), mu=mu, mv=mv, rise=rise, lv=lv)
    return fn


def plate_fn(z0, z1, a0, a1, lift, taper=0.18, tongue=0.9, keel=0.0, crown=0.25, skew=0.0, rise=0.2, peak=0.0):
    am, half = (a0 + a1) / 2, (a1 - a0) / 2

    def fn(u, v):
        s = 2 * u - 1
        a = am + s * half * (1 - taper * v * v) + skew * v * v
        z = z0 + (z1 - z0) * v - tongue * (1 - abs(s) ** 1.5) * v ** 1.6
        off = lift[0] + (lift[1] - lift[0]) * ease(v / rise) + (lift[2] - lift[1]) * max(0.0, (v - rise) / (1 - rise)) ** 1.5
        up = ease(v / rise)
        off += peak * max(0.0, 1 - abs(s) * 1.35) ** 1.3 * v ** 3
        return rad(z, a, off + up * (crown * (1 - s * s) + keel * max(0.0, 1 - abs(s) * 1.6) ** 1.4))
    return fn


# ------------------------------------------------------------------ head
BACK_TONE, FLANK_TONE, BELLY_TONE = grown(0.16, 0.98), grown(0.12, 0.98), grown(-0.30, 1.0)


def throat(z):
    t = clamp((z - THROAT_END) / (THROAT_Z - THROAT_END))
    return 1.9 + (THROAT_IN - 1.9) * t ** 0.65


def lip_section(z, a, off):
    """The front of the head runs from the trunk's section into a circle round the axis."""
    p, c = rad(z, a, off), polar(6.6, a, z)
    return p.lerp(c, ease((z - 24.0) / 1.9))


def maw(r, b):
    """Closed head: dark drum with its rear lens, rolled pearl lip, throat down to the glowing bottom."""
    lod, g = r.lod, girth(4.0)
    rows = [(4.30, 0, 0, HOT), (4.40, -1.3, 0.28, GLOW), (4.70, -1.3, 0.60, NIGHT), (5.0, -1.3, 0.86, NIGHT), (5.5, -1.2, 1.0, NIGHT)]
    rows += [(z, -1.05, 1.0, NIGHT) for z in ((8.5, 12.5, 16.5, 20.5), (10.5, 16.5), (14.0,))[lod]]
    rows += [(23.4, -1.0, 1.0, NIGHT), (23.9, -0.45, 1.0, VIOLET)]
    # the rolled lip: offsets to the trunk behind, shares of a circle of 6.6 m in front
    rows += [(24.5, -0.10, 1.0, LILAC), (25.1, 0.0, 1.03, PEARL), (25.62, 0.0, 1.015, PEARL)][0 if lod < 2 else 1:]
    rows += [(25.85, 0.0, 0.96, PEARL)] if lod < 2 else []
    rows += [(25.65, None, 5.98, ROSE), (25.20, None, 5.68, GLOW), (24.75, None, THROAT_IN, NIGHT)]
    for z in ((23.9, 23.3, 22.6, 22.0, 21.5, 20.6, 20.1, 19.6, 18.7, 18.2, 17.3), (23.4, 22.0, 20.4, 19.6, 17.8), (21.5, 18.5))[lod]:
        glow = any(0 < z - c < 0.55 for c in (22.0 - 0.45, 19.6 - 0.05, 18.2 - 0.45)) and lod == 0
        rows.append((z, None, throat(z), GLOW if glow else NIGHT if z > 18.4 else DEEP))
    rows += [(THROAT_END, None, 1.9, GLOW), (THROAT_END - 0.3, None, 0, GLOW)]

    def section(z, a, off):
        return polar(1.0, a, z) if off is None else lip_section(z, a, off)
    spun(b, rows, 44, (1.0, 0.6, 0.45), section)
    if lod > 1:
        return
    # ribs that wind down the throat
    count = 12 if lod == 0 else 8
    for k in range(count):
        pts = []
        for i in range(6):
            z = 24.95 + (17.6 - 24.95) * i / 5
            p = polar(throat(z) - 0.03, 360 * k / count + 80 * (i / 5) ** 1.2, z)
            pts.append((*p, 0.30 - 0.10 * i / 5))
        tube(b, pts, lambda t: ramp(0.75 - 0.7 * t), 6, 3, lv=1)


HEAD = (                                                 # front edge, rear edge, angles, lifts, keyword arguments
    # rear row first: it lies below the front one
    (17.0, 2.0, 59, 90, (-1.4, 0.05, 1.15), dict(half=True, keel=0.0, taper=0.12, tongue=2.2, peak=1.0, nu=11, nv=11, tone=BACK_TONE)),
    (17.4, 2.0, 27, 57, (-1.4, 0.00, 1.40), dict(taper=0.16, tongue=1.7, keel=0.35, nv=11)),
    (9.3, 1.7, -58, -5, (-1.4, -0.10, 1.35), dict(taper=0.20, tongue=1.5, keel=0.3)),
    (11.5, 1.8, -122, -60, (-1.4, -0.35, 0.80), dict(mirror=False, taper=0.14, tongue=1.6, tone=BELLY_TONE)),
    (16.9, 12.2, -1, 26, (-1.3, 0.05, 0.75), dict(taper=0.04, tongue=0.35, nu=6, nv=6)),
    (24.9, 21.8, 15, 46, (-1.1, -0.15, 0.25), dict(taper=0.0, tongue=-0.7, nu=6, nv=5, thick=0.32, tone=grown(0.1, 1.5))),
    # front row: the helmet round the maw
    (24.7, 17.0, 63, 90, (-1.2, 0.30, 0.95), dict(half=True, keel=0.60, taper=0.25, tongue=2.2, nu=10, peak=0.35, tone=grown(0.16, 0.98, (0.35, 0.9)), mu=((0.5, 0.017),))),
    (24.7, 14.8, 47.5, 61, (-1.2, 0.30, 1.15), dict(taper=0.10, tongue=1.6, nu=5, keel=0.45, tone=BACK_TONE)),
    (24.5, 16.4, -20, 14, (-1.2, 0.25, 1.25), dict(taper=0.25, tongue=1.7, keel=0.35)),
    (24.5, 10.2, -65, -22, (-1.2, 0.15, 1.10), dict(taper=0.30, tongue=2.4, keel=0.35, nv=11)),
    (24.5, 9.6, -115, -67, (-1.2, -0.15, 0.40), dict(mirror=False, taper=0.15, tongue=2.0, tone=BELLY_TONE)),
)


def helmet(r, b):
    for z0, z1, a0, a1, lift, more in HEAD:
        more = dict(more)
        if r.lod == 2 and "mu" in more:                  # the fine vein would fill the whole plate there
            more["tone"] = grown(0.16, 0.98)
        if more.pop("half", False):                      # one shell over the back, given by its right half
            a0, a1, more["mirror"] = a0, 180 - a0, False
        plate(b, z0, z1, a0, a1, lift, more.pop("tone", FLANK_TONE), **more)


def eye_frame(s):
    """Frame of the right eye (u forward, v up round the section, w out); the left one is its mirror image."""
    m = BODY.frame(19.6, 30, 0.10)
    return m if s > 0 else Matrix.Diagonal((-1, 1, 1, 1)) @ m


def lid_axis(s):
    """+ turns the lid from up (v) towards out (w): closes it over the eye on both sides."""
    m = eye_frame(s).to_3x3()
    return tuple((m @ Vector((0, 1, 0))).cross(m @ Vector((0, 0, 1))).normalized())


def lid_pivot(s):
    return eye_frame(s) @ Vector((0, 0.25, 0.30))


def eyes(r, b):
    for s in (-1, 1):
        m = eye_frame(s)
        c, w = m @ Vector((0, 0.1, 0)), m.to_3x3() @ Vector((0, 0, 1))
        shell(b, c, w, [(1.55, -1.5, NIGHT), (2.05, -1.5, DEEP), (2.28, 0.05, LILAC), (2.16, 0.42, PEARL), (1.84, 0.50, ROSE), (1.60, 0.20, NIGHT)], 30)
        Pen(b).lathe(c, w, [(0, -0.6), (1.62, -0.6), (1.62, 0.10), (1.40, 0.62), (0.90, 0.98), (0, 1.12)], GLOW, 26)
        if r.lod < 2:                                    # slit pupil
            tube(b, [(*(m @ Vector((x, 0.1 + y, z))), q) for x, y, z, q in ((0, -1.25, 0.74, 0.05), (0, -0.6, 1.06, 0.24), (0, 0, 1.14, 0.32), (0, 0.6, 1.06, 0.24), (0, 1.25, 0.74, 0.05))],
                 NIGHT, 8, 2, flat=0.6, up=w, lv=1)


def lid(r, g, s):
    """Eyelid: a pointed shell over the upper half of the eye, rests open (folded up)."""
    m, rr = eye_frame(s), 2.55

    def fn(u, v):
        a = math.radians(-78 + 156 * u)
        e = math.radians(84 - (63 + 16 * math.sin(a)) * v)          # lower in front: a scowl
        return m @ Vector((rr * math.cos(e) * math.sin(a), 0.25 + rr * math.sin(e), 0.30 + rr * math.cos(e) * math.cos(a)))
    sheet(g, fn, 8, 5, 0.26, grown(-0.2, 1.1), centre=m @ Vector((0, 0.25, 0.3)))


def horns(r, b):
    """Two long horns from the brows back over the first segment."""
    for s in (-1, 1):
        pts = [(5.5, 14.6, 19.6, 0.70), (6.3, 17.7, 18.2, 1.05), (7.8, 19.7, 13.2, 0.96), (9.0, 20.6, 7.4, 0.76), (9.4, 21.2, 1.2, 0.50), (8.9, 21.4, -4.4, 0.24), (8.0, 21.6, -7.6, 0.05)]
        tone = lambda t: GLOW if t > 0.93 else ramp(0.12 + 0.88 * t)  # noqa: E731
        tube(b, [(x * s, y + (0.75 if r.lod == 2 and 15 > z > 10 else 0), z, q) for x, y, z, q in pts], tone, 14, 5, flat=1.25)


def saddle(r, b):
    """A shell seat on the crown, at human size on a pearl mound."""
    p = Pen(b)
    rows = [(0, -0.4, NIGHT), (2.9, -0.4, NIGHT), (3.22, 0.56, GLOW), (3.27, 1.06, ramp(0.5)), (3.12, 1.24, ramp(0.7)), (2.62, 1.30, ramp(0.9)), (2.56, 1.44, ramp(0.55)),
            (2.50, 1.50, ramp(0.8)), (2.36, 1.53, ramp(0.95)), (2.30, 1.68, ramp(0.6)), (2.22, 1.76, ramp(0.85)), (1.10, 1.86, ramp(0.8)), (0, 1.90, PEARL)]
    turned_rows(b, MOUND, Y, rows if r.lod < 2 else [rows[k] for k in (0, 1, 2, 3, 5, 12)], 44)
    c = SEAT_POINT

    def pan(u, v):
        x = 0.34 * (2 * u - 1)
        t = v * 1.0
        y, z = (c.y + 0.03 + 0.05 * (2 * u - 1) ** 2, c.z + 0.34 - 0.70 * t / 0.5) if t < 0.5 else (c.y + 0.03 + 0.86 * (t - 0.5) / 0.5 + 0.05 * (2 * u - 1) ** 2, c.z - 0.36 - 0.24 * (t - 0.5) / 0.5)
        return Vector((x * (1.0 if t < 0.5 else 1 - 0.35 * (t - 0.5) / 0.5), y, z + 0.10 * (2 * u - 1) ** 2 * (1 if t > 0.5 else 0)))
    sheet(b, pan, 6, 10, 0.12, VIOLET, VIOLET, out=(0, 1, 0.8), lv=1)
    p.lathe(Vector((0, MOUND.y + 1.80, c.z)), Y, [(0, 0.0), (0.60, 0.0), (0.44, 0.26), (0.30, 0.44), (0.24, 0.68), (0, 0.68)], DEEP, 20)

    def canopy(u, v):
        """Shell behind the rider, open to the front."""
        a = math.radians(-105 + 210 * u)
        h = 2.05 * v
        q = 1.55 * (1 - 0.62 * v ** 2.2)
        return Vector((math.sin(a) * q, MOUND.y + 1.45 + h, c.z - 0.35 - math.cos(a) * q * 0.95 + 0.55 * v * v))
    sheet(b, canopy, 9, 6, 0.16, grown(-0.1, 1.0), DEEP, centre=c + Vector((0, 0.3, 0.2)))
    for e in (-1, 1):
        p.lathe(c + Vector((e * 0.40, -0.56, 0.42)), Y, [(0, 0), (0.17, 0), (0.15, 0.08), (0, 0.10)], DEEP, 12, lv=0)


def orb(r, g):
    """Steering lens on a bone stalk in front of the seat, with two grips."""
    p, base = Pen(g), Vector((0, MOUND.y + 1.82, ORB.z - 0.05))
    tube(g, [(*base, 0.11), (*(base + Vector((0, 0.35, 0.10))), 0.06), (*(ORB - Vector((0, 0.10, 0))), 0.08)], BONE, 10, 3, up=X)
    p.lathe(ORB, Y, [(0, -0.20), (0.16, -0.15), (0.21, 0.0), (0.16, 0.13), (0, 0.18)], GLOW, 18)
    p.ring(ORB, Y, 0.20, 0.27, -0.035, 0.035, PEARL, 22, lv=1)
    for s in (-1, 1):
        g0 = mir(GRIP, s)
        tube(g, [(*(ORB + Vector((s * 0.19, -0.02, 0))), 0.035), (*(ORB + Vector((s * 0.29, 0.06, -0.06))), 0.035), (*g0, 0.035), (*(g0 + Vector((s * 0.02, 0.10, -0.02))), 0.03)], PEARL, 8, 3, lv=1)


# ------------------------------------------------------------------ maw
def fang(part, base, axis, bend, h, r, color=PEARL, lv=1, n=7):
    """Curved tooth: `bend` pulls its tip aside."""
    a, q = Vector(axis).normalized(), Vector(bend)
    pts = [Vector(base) + a * h * t + q * h * t * t for t in (-0.12, 0.25, 0.6, 1.0)]
    tube(part, [(*p, w) for p, w in zip(pts, (r * 0.8, r, r * 0.62, 0.02))], lambda t: GLOW if t > 0.72 else color, n, 2, flat=0.65, up=Z, lv=lv)


def ring_blades(r, g):
    c = Vector((0, AXIS_Y, 23.6))
    shell(g, c, Z, [(4.02, -0.10, VIOLET), (4.20, -0.42, LILAC), (4.46, -0.20, PEARL), (4.50, 0.12, PEARL), (4.24, 0.40, ROSE), (4.04, 0.22, VIOLET)], 48)
    count = (12, 12, 6)[r.lod]
    for k in range(count):
        a = 360 * k / count
        n, t = polar(1, a, 0) - Vector((0, AXIS_Y, 0)), polar(1, a + 90, 0) - Vector((0, AXIS_Y, 0))
        fang(g, c + n * 4.12, -n + Vector((0, 0, 0.45)), t * 0.35, 1.45, 0.26, lv=2)


def ring_lenses(r, g):
    c = Vector((0, AXIS_Y, 21.2))
    shell(g, c, Z, [(3.16, 0.0, NIGHT), (3.34, -0.38, DEEP), (3.70, -0.34, VIOLET), (3.86, 0.0, LILAC), (3.70, 0.36, LILAC), (3.34, 0.40, VIOLET)], 44)
    for k in range(9):
        a = 40 * k
        n = polar(1, a, 0) - Vector((0, AXIS_Y, 0))
        Pen(g).lathe(c + n * 3.52 + Vector((0, 0, 0.30)), Z, [(0, -0.1), (0.27, -0.1), (0.24, 0.16), (0, 0.28)], GLOW, 12, lv=1)
        crystal(g, c + n * 3.22, -n + Vector((0, 0, 0.2)), 0.17, 0.8, PEARL, GLOW, 6, 1)


def ring_iris(r, g):
    c = Vector((0, AXIS_Y, 19.0))
    shell(g, c, Z, [(2.62, -0.16, VIOLET), (2.78, -0.30, LILAC), (3.06, 0.0, PEARL), (2.78, 0.30, ROSE), (2.62, 0.16, VIOLET)], 40)
    for k in range(8 if r.lod < 2 else 4):
        a = (45 if r.lod < 2 else 90) * k

        def blade(u, v, a=a):
            q = 2.72 - 1.35 * v
            return polar(q, a + 62 * v ** 1.2 + (u - 0.5) * (40 - 26 * v), 19.0 + 0.45 * v + 0.10 * (2 * u - 1))
        sheet(g, blade, 3, 4, 0.16, bands((0.55, LILAC), (0.8, PEARL), (1.0, GLOW)), VIOLET, out=(0, 0, 1))


def kern(r, g):
    c = Vector((0, AXIS_Y, KERN_Z))
    Pen(g).lathe(c, Z, [(0, -0.80), (0.9, -0.66), (1.32, -0.15), (1.26, 0.35), (0.86, 0.80)] + [(0, 1.02)], GLOW, 26)
    Pen(g).lathe(c + Vector((0, 0, 0.62)), Z, [(0, 0.0), (0.70, 0.0), (0.58, 0.32), (0.30, 0.52), (0, 0.58)], HOT, 20, lv=1)
    for k in range(5):
        d = Vector((math.cos(2 * math.pi * k / 5), math.sin(2 * math.pi * k / 5), 0.75)).normalized()
        crystal(g, c + d * 1.08, d, 0.16, 0.62, GLOW, HOT, 5, 1)


def claw_frame(k):
    a = math.radians(90 - 60 * k)
    n = Vector((math.cos(a), math.sin(a), 0))
    return n, Vector((0, 0, 1)).cross(n), Vector((0, AXIS_Y, HINGE_Z)) + n * HINGE_R


def claw(r, g, k):
    """Claw blade floating in front of the lip, half closed at rest: keeled shell, orange vein, fangs along its edges."""
    a0 = 90 - 60 * k

    def fn(u, v):
        s = 2 * u - 1
        half = 25.0 * (1 - v ** 1.7) ** 0.75 + 0.6
        q = HINGE_R + 0.45 + 0.55 * math.sin(math.pi * min(1, v * 0.9)) - 3.1 * v ** 1.9 + 0.34 * max(0.0, 1 - abs(s) * 1.5)
        return polar(q, a0 + s * half, HINGE_Z + 0.35 + 4.45 * v ** 0.92 - 0.35 * s * s * (1 - v))
    sheet(g, fn, 6, 8, lambda u, v: 0.46 - 0.2 * v, lambda u, v: GLOW if abs(u - 0.5) < 0.035 and 0.16 < v < 0.93 else ramp(0.25 + 1.1 * v),
          lambda u, v: DEEP if v < 0.75 else VIOLET, centre=(0, AXIS_Y, 27), mu=((0.5, 0.030),), w=(0.10, 0.07))
    for e in (0, 1):
        for v in (0.20, 0.38, 0.55, 0.70):
            u = 0.10 + 0.80 * e
            p, across = fn(u, v), (fn(u + 1e-3, v) - fn(u - 1e-3, v)).normalized()
            n = across.cross(fn(u, v + 1e-3) - fn(u, v - 1e-3)).normalized()
            n = n if n.dot(Vector((0, AXIS_Y, p.z)) - p) > 0 else -n                     # into the maw
            fang(g, p + n * 0.05, n + across * 0.45 * (2 * e - 1), across * 0.2 * (2 * e - 1), 1.05 - 0.55 * v, 0.17, BONE, 0, 6)


# ------------------------------------------------------------------ gills, wings, barbels, tendrils
GILL_A = (-3.0, 25.0)


def gill_geo(s, j, shape=True):
    """Gill shell: hinge = its front edge (u along it, upwards), v towards the rear edge."""
    zf = 11.4 - 1.65 * j

    def fn(u, v):
        k = 1 - 0.30 * v * v if shape else 1.0
        a = 11.0 + (GILL_A[1] - GILL_A[0]) * (u - 0.5) * k
        off = 0.30 + 0.45 * v + 0.06 * math.sin(math.pi * u)
        if shape:
            off += 0.45 * v * v
        return BODY.at(zf - 2.35 * v - (0.55 * (1 - (2 * u - 1) ** 2) * v if shape else 0), a if s > 0 else 180 - a, off)
    return fn


def gill(r, g, s, j):
    sheet(g, gill_geo(s, j), 8, 6, 0.26, grown(0.0, 1.0), lambda u, v: GLOW if v > 0.35 and r.lod < 2 else NIGHT, centre=(0, AXIS_Y, 9), w=(0.10, 0.14))


def gill_axis(s, j):
    fn = gill_geo(s, j, False)
    d = (Vector(fn(1.0, 0.0)) - Vector(fn(0.0, 0.0))).normalized()   # along the hinge, upwards
    return tuple(-d if s > 0 else d)                                # + opens the rear edge outwards on both sides


def gill_pivot(s, j):
    return Vector(gill_geo(s, j, False)(0.5, 0.0))


WING = V.monotone([                                      # span x: height, leading edge, trailing edge, thickness
    (10.5, 5.72, 15.4, 10.9, 1.30), (12.475, 4.57, 16.9, 6.0, 0.86), (14.4, 4.85, 14.4, 1.4, 0.60), (16.0, 6.1, 9.2, -2.6, 0.40), (17.1, 8.0, 0.6, -6.2, 0.18)])


def wing(r, g, s, outer):
    """Scythe wing in two floating halves; the outer one bends about the gap between them."""
    x0, x1 = (12.62, 17.1) if outer else (10.5, 12.33)

    def fn(u, v):
        x = x0 + (x1 - x0) * u
        y, le, te, _ = WING(x)
        bow = 0.25 * math.sin(math.pi * v) * (1 - (x - 10.5) / 8)
        return Vector((x * s, y + bow, le + (te - le) * v + (0.5 * (2 * v - 1) * (1 - (2 * u - 1) ** 2) * -1 if outer else 0)))

    def tone(u, v):
        if any(abs(v - c) < 0.013 for c in (0.34, 0.58, 0.80)) and (u > 0.12 if outer else 0.12 < u < 0.95):
            return GLOW
        return ramp(0.95 - 0.95 * v)
    sheet(g, fn, 9 if outer else 5, 9, lambda u, v: WING(x0 + (x1 - x0) * u)[3] * (0.55 + 0.45 * math.sin(math.pi * v ** 0.6)), tone, lambda u, v: ROSE if v < 0.34 else LILAC if v < 0.8 else VIOLET,
          out=(0, 1, 0), mv=((0.34, 0.012), (0.58, 0.012), (0.80, 0.012)), w=(0.06 if outer else 0.14, 0.06))
    if not outer:                                        # shoulder: a ball that floats in the socket of the trunk
        c = mir(FIN_ROOT, s)
        Pen(g).lathe(c, (s, -0.25, 0), [(0, -1.1), (0.9, -0.95), (1.42, -0.3), (1.42, 0.35), (1.0, 1.05), (0, 1.4)], VIOLET, 24)


def socket(r, b, s):
    c = mir(FIN_ROOT, s)
    shell(b, c, (s, -0.25, 0), [(1.75, -1.6, NIGHT), (2.45, -1.6, DEEP), (2.55, -0.15, LILAC), (2.32, 0.25, PEARL), (1.98, 0.20, ROSE), (1.78, -0.25, GLOW)], 30)


def link(part, a, b, ra, rb, tone, n=11):
    """One floating link of a chain: a drop of shell with a glowing seam at its end."""
    a, b = Vector(a), Vector(b)
    L = b - a
    u = X if abs(L.normalized().dot(Vector(Y))) > 0.8 else Y
    pts = [(*(a + L * t), q) for t, q in ((0.03, ra * 0.62), (0.16, ra), (0.45, (ra + rb) * 0.52), (0.72, rb * 0.98), (0.84, rb * 0.80), (0.94, rb * 0.5))]
    tube(part, pts, lambda t: tone if t < 0.68 else GLOW if t < 0.80 else NIGHT, n, 2, up=u)


def streamer(part, pts, n=8, lv=2, steps=3):
    """Long feeler that thins out and ends in a glowing bud."""
    m = len(pts) - 1
    tube(part, pts, lambda t: GLOW if t > 0.9 else ramp(0.25 + 0.7 * t), n, steps, lv=lv)
    if part.tool.lod < 2:
        x, y, z, q = pts[m]
        d = (Vector(pts[m][:3]) - Vector(pts[m - 1][:3])).normalized()
        Pen(part).lathe(Vector((x, y, z)) - d * 0.15, d, [(0, -0.1), (q * 2.6, 0.18), (q * 2.2, 0.42), (0, 0.72)], GLOW, 10, lv=1)


def barbel(r, g, s, i):
    pts = [mir(p, s) for p in BARBEL]
    if i < 2:
        link(g, pts[i], pts[i + 1], (0.62, 0.50)[i], (0.50, 0.40)[i], (LILAC, PEARL)[i])
        return
    p = pts[2]
    streamer(g, [(p.x, p.y, p.z, 0.36), (p.x + s * 1.7, p.y - 0.6, p.z - 1.4, 0.36), (p.x + s * 3.3, p.y - 0.9, p.z - 2.8, 0.22), (p.x + s * 4.3, p.y - 0.8, p.z - 4.3, 0.10)])


def tendril(r, g, s, i):
    pts = [mir(p, s) for p in TENDRIL]
    if i < 3:
        link(g, pts[i], pts[i + 1], (0.50, 0.44, 0.38)[i], (0.44, 0.38, 0.32)[i], (LILAC, PEARL, LILAC)[i], 10)
        return
    p = pts[3]
    streamer(g, [(p.x, p.y, p.z, 0.30), (p.x + s * 0.3, p.y - 0.34, p.z - 1.5, 0.27), (p.x + s * 0.6, p.y - 0.60, p.z - 3.6, 0.18), (p.x + s * 0.8, p.y - 0.62, p.z - 5.6, 0.08)])


# ------------------------------------------------------------------ trunk
def ends(k):
    return JOINTS[k], JOINTS[k + 1] if k + 1 < len(JOINTS) else TAIL_END


def back_fn(k):
    """Shell over the back of segment k: arguments of plate_fn."""
    zf, zr = ends(k)
    f, q = girth(zf), girth(zr)
    return dict(z0=zf - 1.5 * f, z1=zr + 0.4 if k == 5 else zr - 1.0 * q, a0=51, a1=129, lift=(-1.5 * f, 0.0, 1.30 * q), taper=0.30, tongue=2.5 * f, keel=0.75 * f, crown=0.25 * f, peak=0.9 * q)


def back_top(k, z):
    """Height of that shell above the axis plane at z."""
    fn = plate_fn(**back_fn(k))
    lo, hi = 0.0, 1.0
    for _ in range(30):
        m = (lo + hi) / 2
        lo, hi = (m, hi) if fn(0.5, m).z > z else (lo, m)
    return fn(0.5, lo).y


UPPER, LOWER = (4, 49), (-49, -3)                        # angles of the flank shells


def trunk(r, g, k):
    """One segment: dark drum with a lens at its rear end and six shells round it. It hangs free behind the part before."""
    zf, zr = ends(k)
    f, q, lod = girth(zf), girth(zr), r.lod
    L = zf - zr
    end = zr + (1.5 if k == 5 else 0.0)
    rows = [(zf - 0.55 * f, 0, 0, NIGHT), (zf - 0.75 * f, -1.3 * f, 0.5, NIGHT), (zf - 1.0 * f, -1.3 * f, 0.84, NIGHT), (zf - 1.30 * f, -1.25 * f, 0.97, GLOW),
            (zf - 1.62 * f, -1.15 * f, 1.0, NIGHT), (zf - L * 0.55, -1.1 * (f + q) / 2, 1.0, NIGHT), (end + 0.95 * q, -1.15 * q, 1.0, GLOW), (end + 0.80 * q, -1.17 * q, 0.93, NIGHT), (end + 0.70 * q, -1.2 * q, 0.85, NIGHT),
            (end + 0.50 * q, -1.2 * q, 0.62, GLOW), (end + 0.34 * q, -1.2 * q, 0.3, HOT), (end + 0.30 * q, 0, 0, HOT)]
    if lod == 2:
        rows = [rows[i] for i in (0, 2, 4, 6, 9, 11)]
        rows[1] = (*rows[1][:2], 0.72 if k == 5 else 0.84, NIGHT)
    spun(g, rows, 34, (1.0, 0.65, 0.42))
    s = (f + q) / 2
    tail = -1.0 if k == 5 else 0.0
    thick = 0.20 + 0.24 * s
    args = back_fn(k)
    size = (11, 9) if k < 4 else (9, 7)
    plate(g, args.pop("z0"), args.pop("z1"), args.pop("a0"), args.pop("a1"), args.pop("lift"), BACK_TONE, *size, thick=thick, mirror=False, **args)
    size = (7, 8) if k < 4 else (6, 6)
    z0 = zf - 1.5 * f
    plate(g, z0, zr - 0.8 * q - tail, *UPPER, (-1.5 * f, -0.10, 1.20 * q), FLANK_TONE, *size, taper=0.24, tongue=1.9 * f, crown=0.25 * f, keel=0.40 * f, thick=thick)
    plate(g, z0, zr - 0.8 * q - tail, *LOWER, (-1.5 * f, -0.15, 1.05 * q), FLANK_TONE, *size, taper=0.24, tongue=1.7 * f, crown=0.25 * f, keel=0.35 * f, thick=thick)
    plate(g, z0, zr - 0.9 * q - tail, -129, -51, (-1.5 * f, -0.35, 0.65 * q), BELLY_TONE, *size, taper=0.20, tongue=1.1 * f, crown=0.2 * f, thick=thick, mirror=False)
    # an eye spot on every flank shell
    fn = plate_fn(z0, zr - 0.8 * q, *UPPER, (-1.5 * f, -0.10, 1.20 * q), 0.24, 1.9 * f, 0.40 * f, 0.25 * f)
    if k < 5:
        p, e = fn(0.5, 0.52), 1e-3
        n = (fn(0.5 + e, 0.52) - fn(0.5 - e, 0.52)).cross(fn(0.5, 0.52 + e) - fn(0.5, 0.52 - e)).normalized()
        n = n if n.x > 0 else -n
        for side in (1, -1):
            lens(g, mir(p + n * thick * 0.35, side), mir(n, side), 0.62 * s, 18)
    if k:
        for side in (1, -1):
            oar(r, g, k, side)
    if k in (1, 2, 3):                                      # feelers under the belly
        for side in (1, -1):
            p, away = rad(zr + 1.6, (-52, -66, -80)[k - 1], 0.0), (1.9, 1.2, 0.7)[k - 1]
            pts = [(p.x, p.y + 1.1, p.z + 0.7, 0.42 * s), (p.x + 0.3 * away, p.y - 0.9, p.z - 1.4, 0.42 * s), (p.x + 0.8 * away, p.y - 2.2, p.z - 5.0, 0.30 * s), (p.x + away, p.y - 2.5, p.z - 8.6, 0.18 * s), (p.x + away, p.y - 2.1, p.z - 11.5, 0.07)]
            streamer(g, [(a * side, b, c, d) for a, b, c, d in pts], lv=1)
    if k >= 3:                                           # thorns stand on the rear half of their own shell and lean back over it
        sickle(g, k, zf - L * (0.98, 0.98, 0.82)[k - 3], (4.0, 3.1, 1.9)[k - 3], (3.5, 2.7, 1.7)[k - 3], sunk=0.35, lean=1.05)


OAR = {1: (4.1, 3.3), 2: (4.0, 3.0), 3: (3.4, 2.5), 4: (2.8, 2.0), 5: (1.9, 1.4)}


def oar(r, g, k, s):
    """Swept blade on the flank."""
    zf, zr = ends(k)
    span, chord = OAR[k]
    zc = zf - (zf - zr) * 0.62
    x0 = BODY.raw(zc, 1).x - 1.45 * girth(zc)
    x1 = x0 + 1.45 * girth(zc) + span

    def fn(u, v):
        c = chord * (1 - u ** 2.2) ** 0.7 + 0.10
        z = zc + chord * 0.5 - (x1 - x0) * 0.72 * u ** 1.7 - c * v
        return Vector(((x0 + (x1 - x0) * u) * s, AXIS_Y + 0.25 + 0.9 * u * u + 0.10 * math.sin(math.pi * v), z))

    def tone(u, v):
        return GLOW if abs(v - 0.5) < 0.05 and 0.35 < u < 0.9 else NIGHT if u < 0.2 else ramp(1.35 * u - 0.2)
    sheet(g, fn, 8, 4, lambda u, v: (0.62 - 0.42 * u) * (0.5 + 0.5 * girth(zc)), tone, lambda u, v: NIGHT if u < 0.3 else LILAC, out=(0, 1, 0), mv=((0.5, 0.045),), w=(0.06, 0.16))


def sickle(g, k, z, height, chord, sunk=0.0, lift=0.0, lean=0.95, lv=2, vein=False):
    """Sickle fin on the back of segment k with its base centred at z."""
    y0 = [back_top(k, z + chord * (0.5 - t / 4)) + lift for t in range(5)]
    base = V.monotone([(t / 4, y) for t, y in enumerate(y0)])

    def fn(u, v):
        c = chord * (1 - v ** 1.5) ** 0.8 + 0.12
        zz = z + chord * 0.5 - height * lean * v ** 1.45 - c * u
        y = base(u)[0] * (1 - v) + (y0[2] + height) * v - sunk * (1 - v) ** 2
        return Vector((0, y, zz))

    def tone(u, v):
        if vein and abs(u - 0.30) < 0.04 and 0.12 < v < 0.9:
            return GLOW
        return ramp(1.05 * v) if v < 0.94 else GLOW
    sheet(g, fn, 6 if vein else 4, 9 if vein else 5, lambda u, v: (0.62 if vein else 0.34) * (1 - 0.7 * v), tone, tone, out=X, mu=((0.30, 0.035),) if vein else (), w=(0.12, 0.05), lv=lv)


def back_fin(r, g, k):
    height, chord = ((3.1, 6.6), (4.2, 6.2), (4.7, 5.4))[k]
    sickle(g, k, DORSAL[k][1][2], height, chord, lift=0.42, lean=1.15, vein=True)


def fluke(r, g):
    """Crescent tail: two scythes, small keels above and below, streamers from the hub."""
    c = Vector((0, AXIS_Y, FLUKE_Z))
    Pen(g).lathe(c + Vector((0, 0, -0.35)), (0, 0, -1), [(0, -0.75), (0.75, -0.55), (1.12, 0.1), (1.10, 1.0), (0.85, 2.4), (0.45, 3.7), (0, 4.2)], VIOLET, 22)
    edge = V.monotone([(0.5, -31.9, -35.3), (3.5, -32.4, -35.5), (7.0, -33.6, -36.0), (10.5, -35.5, -36.9), (12.7, -37.6, -37.75)])
    for s in (-1, 1):
        def fn(u, v, s=s):
            x = 0.5 + 12.2 * u
            le, te = edge(x)
            return Vector((x * s, AXIS_Y + 1.5 * (x / 12.7) ** 1.8 + 0.15 * math.sin(math.pi * v), le + (te - le) * v))

        def tone(u, v):
            return GLOW if abs(v - 0.62) < 0.03 and 0.10 < u < 0.9 else ramp(0.2 + 0.8 * u + 0.1 * (0.5 - v))
        sheet(g, fn, 11, 6, lambda u, v: (0.95 - 0.7 * u) * (0.5 + 0.5 * math.sin(math.pi * v ** 0.65)), tone, lambda u, v: LILAC, out=(0, 1, 0), mv=((0.62, 0.026),), w=(0.05, 0.10))
        streamer(g, [(0.5 * s, 9.0, -34.0, 0.22), (1.1 * s, 8.7, -35.4, 0.20), (1.5 * s, 8.3, -36.8, 0.13), (1.7 * s, 8.4, -37.6, 0.06)], lv=1)
    for e, h in ((1, 3.6), (-1, 3.0)):
        def keel(u, v, e=e, h=h):
            ch = 2.6 * (1 - v ** 1.5) ** 0.8 + 0.06
            return Vector((0, AXIS_Y + e * (0.6 + h * v), -33.2 - 3.0 * v ** 1.4 - ch * u))
        sheet(g, keel, 4, 6, lambda u, v: 0.5 - 0.35 * v, bands((0.3, VIOLET), (0.6, LILAC), (0.93, PEARL), (1, GLOW)), bands((0.3, VIOLET), (0.6, LILAC), (0.93, PEARL), (1, GLOW)), out=X, w=(0.14, 0.06))


# ------------------------------------------------------------------ stage parts
def tusks(r, g):
    """Stage 1 (maw r 20): six great tusks round the lip, between the claws, and crystals behind the claws."""
    for k in range(6):
        a = 60 * k
        pts = [(*polar(6.5, a, 24.9), 0.55), (*polar(8.0, a, 25.2), 0.80), (*polar(9.2, a, 27.0), 0.62), (*polar(9.3, a, 29.2), 0.34), (*polar(8.5, a, 30.8), 0.05)]
        n = polar(1, a + 90, 0) - Vector((0, AXIS_Y, 0))
        tube(g, pts, lambda t: GLOW if t > 0.88 else ramp(0.1 + t), 11, 4, up=n)
        if r.lod < 2:
            for e in (-1, 1):
                p = polar(7.0, a + 30 + e * 9, 25.0)
                q = polar(1, a + 30 + e * 9, 0) - Vector((0, AXIS_Y, 0))
                crystal(g, p, q + Vector((0, 0, 0.35)), 0.24, 1.25, GLOW, HOT, 6, 1)


MANE = (90, 54, 126, 11, 169, -52, -128)


def mane(r, g):
    """Stage 2 (maw r 24): a mane of blades that spreads the maw."""
    for a in MANE:
        def fn(u, v, a=a):
            w = 8.5 * (1 - v ** 1.8) ** 0.8 + 0.3
            p = rad(21.4, a, -0.5)
            q = math.hypot(p.x, p.y - AXIS_Y)
            s = 2 * u - 1
            return polar(q + (12.0 - q) * v ** 0.9 + 0.3 * (1 - s * s) * v, a + s * w, 21.6 - 1.1 * v + 3.4 * v ** 2.6 + 0.35 * (1 - s * s))
        sheet(g, fn, 6, 7, lambda u, v: 0.46 - 0.25 * v, lambda u, v: GLOW if abs(u - 0.5) < 0.05 and 0.25 < v < 0.9 else ramp(0.05 + v), VIOLET,
              out=(0, 0, 1), mu=((0.5, 0.045),), w=(0.12, 0.06))


def halo(r, g):
    """Ring of eight crescents on a thread of light; it touches nothing."""
    c = Vector((0, AXIS_Y, 25.9))
    shell(g, c, Z, [(10.86, 0.0, GLOW), (11.0, -0.14, GLOW), (11.14, 0.0, GLOW), (11.0, 0.14, GLOW)], 72)
    for k in range(8):
        def fn(u, v, k=k):
            t = 2 * u - 1
            w = 1.35 * (1 - abs(t) ** 2.4) + 0.50
            return polar(11.0 + w * (v - 0.5) + 0.12 * (1 - t * t), 45 * k + 18.5 * t, 25.9)
        sheet(g, fn, 6, 3, 0.75, lambda u, v: ramp(0.1 + 0.85 * u), VIOLET, out=(0, 0, 1), w=(0.05, 0.25))
        n = polar(1, 45 * k + 22.5, 0) - Vector((0, AXIS_Y, 0))
        crystal(g, c + n * 10.95, n + Vector((0, 0, 0.30)), 0.34, 1.75, GLOW, HOT, 6, 1)


def thrusters(r, g):
    """Stage 3 (15 / 10 m/s): two ring thrusters on bone arms beside the third segment."""
    for s in (-1, 1):
        c, v = mir(JET, s), mir(VORTEX, s)
        shell(g, v, Z, [(1.10, -0.55, GLOW), (1.18, 0.55, NIGHT), (1.45, 0.75, LILAC), (1.72, 0.20, PEARL), (1.62, -0.65, PEARL), (1.30, -0.90, ROSE)], 30)
        Pen(g).lathe(c, (s * 0.10, -0.06, 1), [(0, -1.1), (0.55, -0.9), (0.86, 0.1), (0.90, 1.0), (0.62, 1.9), (0.28, 2.5), (0, 2.8)], VIOLET, 20)
        for a in (60, 180, 300):
            n = Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
            tube(g, [(*(c + n * 0.6 + Vector((0, 0, 0.9))), 0.26), (*(c + n * 1.35 + Vector((0, 0, -0.5))), 0.30), (*(v + n * 1.42 + Vector((0, 0, 0.1))), 0.24)], PEARL, 8, 3, up=n)
        root = rad(-21.7, -20 if s > 0 else 200, -0.9)
        tube(g, [(*root, 0.42), (*(root.lerp(c, 0.5) + Vector((s * 0.2, 0.75, 0.2))), 0.40), (*(c + Vector((-s * 0.3, 0.3, 1.4))), 0.34)], BONE, 9, 4, up=Z)


def vortex(r, g, s):
    c = mir(VORTEX, s)
    Pen(g).lathe(c, Z, [(0, -0.30), (0.26, -0.18), (0.28, 0.10), (0, 0.28)], HOT, 12, lv=2)
    for j in range(5 if r.lod < 2 else 3):
        a0 = (72 if r.lod < 2 else 120) * j

        def fn(u, v):
            a = math.radians(a0 + s * 50 * v)
            q = 0.18 + 0.80 * v
            return c + Vector((math.cos(a), math.sin(a), 0)) * q + Vector((-math.sin(a), math.cos(a), 0)) * (u - 0.5) * 0.42 * s + Vector((0, 0, (u - 0.5) * 0.45))
        sheet(g, fn, 2, 3, 0.09, GLOW, GLOW, out=(0, 0, 1))


# ------------------------------------------------------------------ assembly
def build(r):
    b = r.part("Rumpf", pivot=(0, AXIS_Y, 0))
    maw(r, b), helmet(r, b), eyes(r, b), horns(r, b), saddle(r, b)
    orb(r, r.part("Steuerkugel", ORB, b))
    for (name, z), draw in zip(RINGS, (ring_blades, ring_lenses, ring_iris)):
        draw(r, r.part(name, (0, AXIS_Y, z), b))
    kern(r, r.part("Schlundkern", (0, AXIS_Y, KERN_Z), b))
    for k in range(6):
        claw(r, r.part(f"Kiefer{k}", claw_frame(k)[2], b), k)
    for s, t in ((-1, "L"), (1, "R")):
        socket(r, b, s)
        lid(r, r.part("Lid_" + t, lid_pivot(s), b), s)
        for j in range(4):
            gill(r, r.part(f"Kieme_{t}{j}", gill_pivot(s, j), b), s, j)
        inner = r.part("Flosse_" + t, mir(FIN_ROOT, s), b)
        wing(r, inner, s, False)
        wing(r, r.part(f"Flosse_{t}1", mir(FIN_BEND, s), inner), s, True)
        for name, points, draw in (("Bartel", BARBEL, barbel), ("Ranke", TENDRIL, tendril)):
            parent = b
            for i, p in enumerate(points):
                parent = r.part(f"{name}_{t}{i}", mir(p, s), parent)
                draw(r, parent, s, i)
    parent, segments = b, []
    for k in range(6):
        parent = r.part(f"Segment{k}", (0, AXIS_Y, JOINTS[k]), parent)
        segments.append(parent)
        trunk(r, parent, k)
    for k, pivot in DORSAL:
        back_fin(r, r.part(f"Rueckenflosse{k}", pivot, segments[k]), k)
    fluke(r, r.part("Schwanzflosse", (0, AXIS_Y, FLUKE_Z), segments[5]))

    tusks(r, r.part("Schlundkrone", (0, AXIS_Y, 24.6), b, stage=1))
    collar = r.part("Grossschlund", (0, AXIS_Y, 25.0), b, stage=2)
    mane(r, collar)
    halo(r, r.part("Ring4", (0, AXIS_Y, 25.0), collar))
    jet = r.part("Schubflossen", (0, JET.y, JET.z), segments[3], stage=3)
    thrusters(r, jet)
    for s, t in ((-1, "L"), (1, "R")):
        vortex(r, r.part("Strudel_" + t, mir(VORTEX, s), jet), s)

    motions(r)
    r.anchor("Sitzpunkt", SEAT_POINT, b)
    r.anchor("Augpunkt", SEAT_POINT + Vector((0, 0.78, 0.10)), b)
    for s, t in ((-1, "L"), (1, "R")):
        r.anchor("Hand_" + t, mir(GRIP, s), "Steuerkugel")
    r.anchor("Schlundpunkt", (0, AXIS_Y, 27.0), b)
    r.anchor("Kamerapunkt", (0, 30.0, -12.0), b)
    r.anchor("Kernpunkt", (0, AXIS_Y, KERN_Z + 1.2), "Schlundkern")


# Signals of the game's vehicle rig (Vehicles/VehicleRig.cs)
ALWAYS, RIDDEN, PARKED, SPEED, STEER, THROTTLE, BRAKE, BOOST, DIG = "Always", "Ridden", "Parked", "Speed", "Steer", "Throttle", "Brake", "Boost", "Dig"
WAVE, WAVE_RATE, WAVE_DELAY = 3.0, 0.32, 0.14       # body wave: degrees per joint, cycles per second, phase step per segment
STREAM, REACH = 4.0, -6.0                           # tendril links: degrees at full speed (+ = back and up, behind the vehicle) and while digging


def motions(r):
    """Axis, range and hint per moving part, plus the rows (move, amount, signal[, ease, rate, delay, mirror, axis]) of
    Vehicles/VehicleMotions.cs. Turns are Unity's: + about x lifts what trails behind (-z) and swings what hangs backwards."""
    def m(name, kind, axis, lo, hi, hint, drive=()):
        r.motion(name, kind, axis, lo, hi, hint, [d[:3] for d in drive])
        for row, d in zip(r.motions[name]["drive"], drive):
            for key, value in zip(("ease", "rate", "delay", "mirror", "axis"), d[3:]):
                if value is not None:
                    row[key] = [round(c, 4) + 0.0 for c in value] if key == "axis" else value

    for k in range(6):
        m(f"Segment{k}", "turn", Y, -8, 8, f"body segment {k} (pivot = its front joint on the body axis, child of the part before): set "
          "'Segment*' swims in a travelling wave (delay 0.14) that grows with the speed, the body bends into a curve; a small "
          "pitch wave (second row, own axis x) lets it rise and dive",
          [("Sway", WAVE, ALWAYS, None, 0.18, WAVE_DELAY), ("Sway", WAVE, SPEED, 4, WAVE_RATE, WAVE_DELAY), ("Turn", -2.5, STEER, 3),
           ("Sway", 1.2, SPEED, 4, WAVE_RATE, WAVE_DELAY + 0.05, None, X)])
    m("Schwanzflosse", "turn", X, -18, 18, "crescent tail (pivot = its hub in Segment5), beats up and down",
      [("Sway", 5, ALWAYS, None, 0.18), ("Sway", 14, SPEED, 4, WAVE_RATE), ("Sway", 8, BOOST, None, 0.7)])
    for i, (name, z) in enumerate(RINGS):
        sgn = -1 if i == 1 else 1
        m(name, "spin", Z, -240, 240, f"ring {i + 1} in the throat, floats and turns about z, neighbours against each other, fast while the maw digs",
          [("Spin", 6 * sgn, ALWAYS), ("Spin", (150, 190, 230)[i] * sgn, DIG, 2)])
    m("Schlundkern", "scale", Z, 1, 1.4, "glowing core at the bottom of the throat: spins, swells while digging, pulses with the swim",
      [("Spin", 12, ALWAYS), ("Spin", 90, DIG, 2), ("Swell", 0.30, DIG, 2), ("Swell", 0.06, RIDDEN, 2)])
    for k in range(6):
        m(f"Kiefer{k}", "turn", tuple(claw_frame(k)[1].normalized()), -10, 45, f"claw blade {k} (0 = top, clockwise seen from the front) in front of the "
          "lip, + opens it outwards about the lip tangent: wide open while digging, closed for speed, a breathing ripple always",
          [("Turn", 38, DIG, 2), ("Turn", -8, SPEED, 3), ("Sway", 4, ALWAYS, None, 0.25, 0.17), ("Sway", 6, DIG, None, 1.1, 0.17)])
    for s, t in ((-1, "L"), (1, "R")):
        m("Lid_" + t, "turn", lid_axis(s), 0, 60, "eyelid, + closes it over the eye: closed while parked, half closed while digging",
          [("Turn", 55, PARKED, 2), ("Turn", 25, DIG, 3)])
        for j in range(4):
            m(f"Kieme_{t}{j}", "turn", gill_axis(s, j), 0, 35, f"gill shell {j} on the {'left' if s < 0 else 'right'} flank (hinge = its "
              f"front edge), + opens the rear edge outwards; set 'Kieme_{t}*' breathes in a row, wide open while digging",
              [("Sway", 4, ALWAYS, None, 0.3, 0.25), ("Turn", 4, ALWAYS, 2), ("Turn", 24, DIG, 3), ("Turn", 8, SPEED, 3)])
        m("Flosse_" + t, "turn", (0, 0, s), -25, 25, "inner half of the wing on its floating shoulder, + lifts the outer edge; rows while "
          "swimming, lifts the inner wing of a curve", [("Sway", 6, ALWAYS, None, 0.2), ("Sway", 16, SPEED, 4, WAVE_RATE), ("Turn", 10 * s, STEER, 3),
                                                        ("Turn", -12, PARKED, 2)])
        m(f"Flosse_{t}1", "turn", (0, 0, s), -25, 25, "outer half of the wing, bends about the gap between the halves (+ lifts it); "
          "follows the stroke a little later", [("Sway", 4, ALWAYS, None, 0.2, 0.15), ("Sway", 12, SPEED, 4, WAVE_RATE, 0.15)])
        for i in range(3):
            m(f"Bartel_{t}{i}", "turn", Y, -20, 20, f"barbel link {i} beside the maw (chain Bartel_{t}0 > 1 > 2); set 'Bartel_{t}*' "
              "waves with a delay, trails back at speed", [("Sway", 8 * s, ALWAYS, None, 0.35, 0.22), ("Turn", 10 * s, SPEED, 3)])
        for i in range(4):
            m(f"Ranke_{t}{i}", "turn", X, -15, 15, f"chin tendril link {i} (chain Ranke_{t}0 > 1 > 2 > 3), + swings it back and up; set "
              f"'Ranke_{t}*' writhes in a delayed wave, streams out behind (+) at speed, hangs down and reaches forward (-) while digging",
              [("Sway", 7, ALWAYS, None, 0.4, 0.2), ("Turn", STREAM, SPEED, 3), ("Turn", REACH, DIG, 2)])
    for k, _ in DORSAL:
        m(f"Rueckenflosse{k}", "turn", Z, -10, 10, "sickle fin floating over its segment, sways sideways with the swim; set 'Rueckenflosse*' delay 0.14",
          [("Sway", 3, ALWAYS, None, 0.25, 0.14), ("Sway", 5, SPEED, None, WAVE_RATE, 0.14), ("Turn", 6, STEER, 3)])
    m("Steuerkugel", "turn", Y, -25, 25, "steering lens with grips, + steers to the right", [("Turn", 25, STEER, 8)])
    m("Ring4", "spin", Z, -120, 120, "crystal halo round the maw (stage 2), touches nothing, turns against the throat rings",
      [("Spin", -8, ALWAYS), ("Spin", -110, DIG, 2)])
    for s, t in ((-1, "L"), (1, "R")):
        m("Strudel_" + t, "spin", Z, 0, 900, "vortex of light in the ring thruster (stage 3)",
          [("Spin", 40 * s, RIDDEN, 2), ("Spin", 700 * s, SPEED, 3), ("Spin", 300 * s, BOOST, 2)])


# ------------------------------------------------------------------ preview and checks
def swim(phase, amp=1.0):
    out = {}
    for k in range(6):
        out[f"Segment{k}"] = 2 * WAVE * amp * math.sin(2 * math.pi * (phase + WAVE_DELAY * k))
    out["Schwanzflosse"] = 14 * amp * math.sin(2 * math.pi * (phase + 0.9))
    for k, _ in DORSAL:
        out[f"Rueckenflosse{k}"] = 5 * amp * math.sin(2 * math.pi * (phase + 0.14 * k))
    for s, t in ((-1, "L"), (1, "R")):
        out["Flosse_" + t] = 16 * amp * math.sin(2 * math.pi * phase)
        out[f"Flosse_{t}1"] = 12 * amp * math.sin(2 * math.pi * (phase - 0.15))
        for i in range(4):
            out[f"Ranke_{t}{i}"] = STREAM + 7 * math.sin(2 * math.pi * (phase + 0.2 * i))
        for i in range(3):
            out[f"Bartel_{t}{i}"] = 10 + 8 * math.sin(2 * math.pi * (phase + 0.22 * i))
            if s < 0:
                out[f"Bartel_{t}{i}"] *= -1
    return out


OPEN = {**{f"Kiefer{k}": 40 for k in range(6)}, **{f"Kieme_{t}{j}": 28 for t in "LR" for j in range(4)}, "Lid_L": 25, "Lid_R": 25,
        **{f"Ranke_{t}{i}": REACH for t in "LR" for i in range(4)}}
POSES = {
    "schwimmen": dict(turns=swim(0.25)),
    "schwimmen2": dict(turns=swim(0.75)),
    "kurve": dict(turns={**{f"Segment{k}": -5 for k in range(6)}, "Flosse_R": 14, "Flosse_L": -14, "Steuerkugel": -25}),
    "fressen": dict(turns={**swim(0.1, 0.6), **OPEN}, scales={"Schlundkern": (1.3, 1.3, 1.3)}),
    "zu": dict(turns={**{f"Kiefer{k}": -10 for k in range(6)}, "Lid_L": 55, "Lid_R": 55, **{f"Flosse_{t}": -12 for t in "LR"}}),
}
CLEAR = [(pose, part, others) for pose in ("schwimmen", "schwimmen2", "kurve") for part, others in (
    ("Segment0", ("Rumpf", "Flosse_R", "Flosse_R1", "Flosse_L1")), ("Segment1", ("Segment0", "Flosse_R1", "Flosse_L1")), ("Segment2", ("Segment1",)), ("Segment3", ("Segment2",)),
    ("Segment4", ("Segment3", "Schubflossen")), ("Segment5", ("Segment4",)), ("Schwanzflosse", ("Segment4", "Segment5")), ("Flosse_R", ("Rumpf", "Kieme_R2", "Kieme_R3")),
    ("Flosse_R1", ("Rumpf", "Segment0", "Flosse_R")), ("Rueckenflosse0", ("Rumpf", "Segment0", "Segment1", "Rueckenflosse1")), ("Rueckenflosse1", ("Segment0", "Segment1", "Segment2")),
    ("Rueckenflosse2", ("Segment1", "Segment2", "Segment3")), ("Schubflossen", ("Segment2", "Segment4")), ("Ranke_R3", ("Rumpf", "Flosse_R")), ("Ranke_L3", ("Rumpf", "Flosse_L")),
    ("Bartel_R2", ("Rumpf", "Flosse_R", "Ring4")), ("Bartel_L2", ("Rumpf", "Flosse_L", "Ring4")))] + \
    [("fressen", p, o) for p, o in (("Kiefer0", ("Rumpf", "Kiefer1", "Kiefer5", "Schlundkrone", "Ring4")), ("Kiefer3", ("Rumpf", "Kiefer2", "Kiefer4", "Schlundkrone", "Ring4")),
                                    ("Kiefer1", ("Rumpf", "Bartel_R0", "Grossschlund", "Schlundkrone")), ("Kieme_R0", ("Rumpf", "Flosse_R", "Kieme_R1")), ("Kieme_L3", ("Rumpf", "Segment0")),
                                    ("Ranke_R0", ("Rumpf", "Ranke_L0")), ("Lid_R", ("Rumpf", "Grossschlund")), ("Schlundkern", ("Rumpf", "Ring3")))] + \
    [("zu", p, o) for p, o in (("Kiefer0", ("Kiefer1", "Kiefer3", "Kiefer5", "Ring")), ("Kiefer2", ("Kiefer1", "Kiefer3", "Ring")), ("Lid_L", ("Rumpf",)),
                               ("Flosse_L", ("Rumpf", "Kieme_L2")))]

# Contacts and gaps that are right by design (fahrzeug_audit.py takes one part at a time to the ends of its range)
AUDIT_ALLOW = (
    ("motion", "Kieme_*", "Kieme_*", None, 0, "gill shells overlap like shingles and the game opens them as one set; opened alone a shell meets its neighbour"),
)

# seated figure of 1.8 m (right side, mirrored for the left)
RIDER = {"hip": (0, 21.08, 11.25), "chest": (0, 21.40, 11.38), "head": (0, 21.70, 11.48), "thigh": (0.11, 21.06, 11.32), "knee": (0.33, 20.90, 11.70),
         "ankle": (0.40, 20.50, 11.62), "toe": (0.42, 20.44, 11.76), "shoulder": (0.19, 21.48, 11.42), "elbow": (0.30, 21.27, 11.68), "hand": (0.32, 21.32, 12.14)}
MID = (0, 9.0, -4.0)
SHOTS = (
    ("vorne", dict(target=MID, yaw=218, pitch=16, distance=105.0, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=4, distance=112.0, stage=0)),
    ("hinten", dict(target=MID, yaw=38, pitch=22, distance=105.0, stage=0)),
    ("oben", dict(target=(0, 9.0, -3.0), yaw=-90, pitch=84, distance=128.0, stage=0)),
    ("schlund", dict(target=(0, 9.0, 24.0), yaw=200, pitch=6, distance=44.0, stage=0)),
    ("ich", dict(eye=(0, 21.9, 11.45), target=(0, 17.5, 30.0), fov=70, stage=0)),
    ("ausbau", dict(target=MID, yaw=142, pitch=16, distance=105.0, stage=3)),
    ("ausbau_hinten", dict(target=MID, yaw=-36, pitch=20, distance=105.0, stage=3)),
    ("schwimmen", dict(target=(0, 9.0, -3.0), yaw=-65, pitch=40, distance=118.0, stage=0, pose="schwimmen")),
    ("fressen", dict(target=(0, 9.0, 10.0), yaw=212, pitch=10, distance=80.0, stage=3, pose="fressen")),
    ("zu", dict(target=(0, 9.0, 16.0), yaw=214, pitch=10, distance=64.0, stage=0, pose="zu")),
    ("fahrer", dict(target=(0, 20.5, 11.5), yaw=-120, pitch=14, distance=12.0, stage=0, dummy=True)),
    ("kopf", dict(target=(0, 11.0, 12.0), yaw=240, pitch=14, distance=60.0, stage=0)),
    ("flanke", dict(target=(6, 9.0, 4.0), yaw=-80, pitch=6, distance=42.0, stage=0)),
    ("fern", dict(target=MID, yaw=222, pitch=5, distance=300.0, stage=3)),
    ("lod0", dict(target=MID, yaw=218, pitch=16, distance=105.0, stage=3, level=0)),
    ("lod1", dict(target=MID, yaw=218, pitch=16, distance=105.0, stage=3, level=1)),
    ("lod2", dict(target=MID, yaw=218, pitch=16, distance=105.0, stage=3, level=2)),
)
RIG = {"seat": list(SEAT_POINT), "fit": "SpawnFitted into 26 x 18 x 60 m (uniform scale, height-limited: about 0.70)", "segments": 6,
       "wave": f"Segment* Sway {WAVE} deg, rate {WAVE_RATE} Hz, delay {WAVE_DELAY}", "bodyAxisY": AXIS_Y,
       "stages": {"1": "Schlundkrone (Schlund r 20 m)", "2": "Grossschlund + Ring4 (Schlund r 24 m)", "3": "Schubflossen + Strudel_L/R (15/10 m/s)"},
       "signals": "Always, Ridden, Parked, Speed, Steer, Throttle, Brake, Boost, Dig (VehicleRig); heavy tables use Leans=false"}
