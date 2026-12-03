"""10 Nanit-Schwarm (AlienTool_NaniteHive) after Werkzeuge/bilder_neu/10_Nanit-Schwarm_*.png.

Alien tool: an orb of dark hexagonal cells with glowing cyan seams (the swarm core) closed towards the back by five
overlapping, deep violet shell segments like a calyx (rolled front lip, engraved ridges, thin gold rims, a big gold
crescent horn on the top one, small horns on the two lower ones), a round gold crown with six blunt fingers around
the cyan front crystal, a gold collar and fork behind the orb. Neck and grip are ONE inverted J (pistol arc): a
swollen violet body with gold edge rails, three almond cyan charge windows per side, a dorsal gold plate (coil window,
fin) that runs on as the back strap, a gold hub with three medallions in the bend, a strongly curved grip with thick
violet bulges on its front, cyan lozenges on the strap and a forward-tilted gold butt ring with a glowing base.
A thin cyan orbit with four faceted nanites circles the core; two tighter orbits carry two small nanites each.

Unity space, metres, +Z = working direction, pivot = centre of the grip. Dimensions are read off the side view
(1 px = 0.0006 m, origin at px (722, 505)) and the two oblique views.

Moving parts:
  Segment_Oben, _LinksOben, _LinksUnten,         shell segments, pivot on their rear hinge, swing outwards about the
  _RechtsUnten, _RechtsOben                      azimuth tangent (release), breathe slightly while held
  Bahn_Gross                                     big orbit ring + 4 nanites, spins about its tilted normal
  Bahn_Klein_1 / Bahn_Klein_2                    tight orbits (2 small nanites each), spin; leave with the swarm and
                                                 come back from the core while the tool recharges
  Schwarm                                        the released swarm cloud (hidden inside the core at rest)
  Kern_Glow, Kristall_Front, Lade_1..3           glow-only parts (core seams, front crystal, charge windows)
Everything else is the static Gehaeuse.

NOTE on rotation signs: the kit's key_angle(axis, +deg) shows in Blender (and therefore in the imported FBX take) the
mirror of Unity's Quaternion.AngleAxis(+deg, axis) that Player/ToolRig.cs uses (checked numerically: +90 about up
turns +Z to -X in Blender, to +X in Unity). animate() therefore keys -deg, so preview take and game rig match.
"""
import math
import random

import bmesh
from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "AlienTool_NaniteHive"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienNaniteHive"

K.PALETTE["nanit_violett"] = ((0.33, 0.12, 0.58), K.PAINTED)        # shell segments
K.PALETTE["nanit_violett_hell"] = ((0.50, 0.29, 0.78), K.PAINTED)   # engraved ridges on the segments
K.PALETTE["nanit_zelle"] = ((0.17, 0.13, 0.33), K.PAINTED)          # hexagonal core cells
K.PALETTE["nanit_griff"] = ((0.25, 0.20, 0.42), K.JOINT)            # grip and barrel body
K.PALETTE["nanit_gold"] = ((0.85, 0.75, 0.58), K.METAL)             # champagne gold frame
K.PALETTE["nanit_gold_dunkel"] = ((0.62, 0.53, 0.40), K.METAL)
K.PALETTE["nanit_dunkel"] = ((0.09, 0.10, 0.15), K.JOINT)           # medallion inlays
K.PALETTE["glow_tuerkis"] = ((0.32, 0.96, 0.90), K.CRYSTAL)         # nanites and crystals

# The reference views look more from the side (1) and more from straight behind (3) than the 05 set.
VIEWS = (("1_vorne-schraeg", 120.0, 25.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 12.0, 44.0))

def px(x, y):
    """Pixel of the side view (10_Nanit-Schwarm_2_seite.png, front to the left) -> Unity point (0, y, z):
    0.0006 m per pixel, shifted so that the middle of the grip sits at the origin."""
    return Vector((0.0, (505 - y) * 0.0006 + 0.012, (722 - x) * 0.0006 + 0.016))


C = px(382, 300)                  # centre of the swarm core
S = 1.2                           # scale of the cradle lathes (drawn at a 0.06 m core)
S_CAGE = 0.95                     # scale of the front cage and crystal (drawn at a 0.06 m core)
EZ = 1.08                         # the orb is slightly longer than wide
R_CELL = 0.0726                   # top of the hexagonal cells
R_SEAM = 0.0702                   # glowing sphere under the cells (seams)
R_IN = 0.0775                     # inside of the shell segments
TH_SIDE, TH_BACK = 14.0, 165.0    # front edge recedes at the sides; hinge line near the rear pole (polar, deg)
# name, azimuth (deg, from +X towards +Y), half width (deg), front edge (polar deg), horn size, radial lift: five
# plates that close the orb towards the back like a calyx and overlap a little (the lift decides which plate lies on
# top); the top one reaches forward to the cage, the upper flank plates stay short so the cell band shows on both
# flanks, the lower ones form the big cheeks of the side view
SEGMENTS = (("Segment_Oben", 90.0, 39.0, 32.0, 1.0, 0.004), ("Segment_LinksOben", 162.0, 39.0, 76.0, 0.0, 0.0),
            ("Segment_LinksUnten", 234.0, 39.0, 50.0, 0.6, 0.002), ("Segment_RechtsUnten", 306.0, 39.0, 50.0, 0.6, 0.0),
            ("Segment_RechtsOben", 18.0, 39.0, 76.0, 0.0, 0.002))

ORBIT_N = Vector((-0.45, 0.73, 0.51)).normalized()   # the big orbit, read off the three reference views
ORBIT_R = 0.128
SMALL_ORBITS = (("Bahn_Klein_1", Vector((0.60, 0.55, 0.58)).normalized(), 0.108),
                ("Bahn_Klein_2", Vector((-0.60, 0.55, 0.58)).normalized(), 0.114))

# Neck and grip are one continuous inverted J (pistol arc): from the back of the orb up and back, round the bend
# with the medallions and down into the curved grip with the butt slightly forward. Centre line from the side view;
# (half width, half height) per control point. +sy of the sweep frame is the inside of the J (under the neck, front
# of the grip), -sy the outside (top of the neck, back of the grip).
NECK = [px(505, 372), px(585, 342), px(660, 334), px(712, 342), px(743, 370), px(758, 415), px(770, 480),
        px(782, 548), px(779, 602), px(762, 640)]
NECK_SIZE = [(0.027, 0.037), (0.025, 0.034), (0.024, 0.033), (0.026, 0.034), (0.030, 0.036), (0.028, 0.039),
             (0.028, 0.037), (0.029, 0.035), (0.027, 0.031), (0.025, 0.028)]
N_NECK = 81
U_BEND = 4 / 9                    # curve parameter of the bend (control point 4)
WINDOWS = (0.12, 0.21, 0.30)      # curve parameters of the three almond charge windows

# ---- timing (s) and motion; the game uses the same values through RIG below
SHOT_RISE, SHOT_FALL = 0.25, 1.2
OPEN_ANGLE = 38.0                 # segments swing out by this much when the swarm leaves
SWARM_REACH = 0.32                # how far the cloud flies (m, model space) at the peak of the release

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
# One successful swarm start = one Strike (shot). The cooldown (60 s) drives charge; a held button during the
# cooldown starts nothing and sends no event, so nothing moves beyond the idle motion and the recharge.
PROFILE = {"spin_up": 0.2, "spin_down": 0.5, "hold": 0.3, "shot_rise": SHOT_RISE, "shot_fall": SHOT_FALL}
# longest dimension 0.404 m x 0.96 = 0.39 m, as large in the hand as the old hive
HAND = {"scale": 0.96}
# charge: 0 right after a release, 1 when ready again (idle = empty value, work = full value)
# Shell segments open over the release and close slowly; while held they breathe out of step (2 to 6 full periods
# in the 8 s idle loop). Their hinge axes are filled in below from SEGMENTS.
RIG = [
    {"part": seg[0], "kind": "swing", "by": "shot", "axis": None, "idle": 0.0, "work": OPEN_ANGLE,
     "pulse_idle": 1.2, "pulse_work": 0.0, "hz_idle": 0.25 + 0.125 * i, "hz_work": 0.25 + 0.125 * i}
    for i, seg in enumerate(SEGMENTS)
] + [
    # nanites circle the core; they whirl during the release
    {"part": "Bahn_Gross", "kind": "spin", "by": "shot", "axis": list(ORBIT_N), "idle": 45.0, "work": 300.0},
    {"part": "Bahn_Gross", "kind": "glow", "by": "charge", "idle": 0.9, "work": 2.4},
    {"part": "Bahn_Klein_1", "kind": "spin", "by": "shot", "axis": list(SMALL_ORBITS[0][1]), "idle": -90.0,
     "work": -540.0},
    {"part": "Bahn_Klein_1", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": 0.0, "work": 1.0},
    {"part": "Bahn_Klein_2", "kind": "spin", "by": "shot", "axis": list(SMALL_ORBITS[1][1]), "idle": 135.0,
     "work": 600.0},
    {"part": "Bahn_Klein_2", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": 0.0, "work": 1.0},
    # the swarm cloud: shoots forward out of the core, swirls; scale = lerp(-1.5, 1.6, w) (clamped at 0 in the
    # game), so it only shows beyond the cage (w > 0.48) and dissolves out there instead of flying back
    {"part": "Schwarm", "kind": "spin", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": 300.0},
    {"part": "Schwarm", "kind": "slide", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": SWARM_REACH},
    {"part": "Schwarm", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": -1.5, "work": 1.6},
    # glow: core seams and charge windows fill up again over the cooldown, the front crystal flashes on release
    {"part": "Kern_Glow", "kind": "glow", "by": "charge", "idle": 0.5, "work": 2.4, "pulse_idle": 0.0,
     "pulse_work": 0.35, "hz_idle": 0.5, "hz_work": 0.5},
    {"part": "Kristall_Front", "kind": "glow", "by": "shot", "idle": 2.2, "work": 4.5},
    {"part": "Lade_1", "kind": "glow", "by": "charge", "idle": 1.1, "work": 2.6},
    {"part": "Lade_2", "kind": "glow", "by": "charge", "idle": 0.5, "work": 2.6},
    {"part": "Lade_3", "kind": "glow", "by": "charge", "idle": 0.0, "work": 2.6},
]

SWAP_UVW = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))  # (u, v, w) -> (x=w, y=v, z=u)


def hinge_axis(phi):
    """Tangent of the azimuth circle: a positive (Unity) rotation about it turns the segment's front outwards."""
    p = math.radians(phi)
    return Vector((-math.sin(p), math.cos(p), 0.0))


for _ch in RIG:
    if _ch.get("axis", 0) is None:
        _phi = next(seg[1] for seg in SEGMENTS if seg[0] == _ch["part"])
        _ch["axis"] = [round(v, 5) for v in hinge_axis(_phi)]


# ------------------------------------------------------------------ small geometry helpers (Unity space)
def orb(rho, theta, phi):
    """Point on the (slightly elongated) orb around C: polar angle theta from +Z, azimuth phi from +X to +Y (deg)."""
    t, p = math.radians(theta), math.radians(phi)
    return C + Vector((rho * math.sin(t) * math.cos(p), rho * math.sin(t) * math.sin(p), rho * math.cos(t) * EZ))


def orb_dir(d, rho):
    return C + Vector((d.x * rho, d.y * rho, d.z * rho * EZ))


def spline(ctrl, n):
    """Catmull-Rom curve through the control points, n segments."""
    P = [Vector(c) for c in ctrl]
    P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    segs = len(ctrl) - 1
    out = []
    for i in range(n + 1):
        u = i / n * segs
        k = min(int(u), segs - 1)
        s = u - k
        p0, p1, p2, p3 = P[k], P[k + 1], P[k + 2], P[k + 3]
        out.append(0.5 * ((2 * p1) + (-p0 + p2) * s + (2 * p0 - 5 * p1 + 4 * p2 - p3) * s * s
                          + (-p0 + 3 * p1 - 3 * p2 + p3) * s ** 3))
    return out


def frames_along(points):
    """Parallel transport frames (point, tangent, normal, binormal), same convention as K.geo_sweep."""
    pts = [Vector(p) for p in points]
    t0 = (pts[1] - pts[0]).normalized()
    ref = Vector((0, 1, 0)) if abs(t0.y) < 0.9 else Vector((1, 0, 0))
    normal = t0.cross(ref).normalized()
    out = []
    for i, p in enumerate(pts):
        if i == 0:
            t = t0
        elif i == len(pts) - 1:
            t = (pts[i] - pts[i - 1]).normalized()
        else:
            t = ((p - pts[i - 1]).normalized() + (pts[i + 1] - p).normalized()).normalized()
        normal = (normal - t * normal.dot(t)).normalized()
        out.append((p, t, normal, t.cross(normal)))
    return out


def geo_sweep_var(points, sections, caps=True):
    """Sweep with one 2D section per path point (all sections with the same vertex count)."""
    verts, faces, rings = [], [], []
    for (p, t, nm, bn), sec in zip(frames_along(points), sections):
        ring = []
        for sx, sy in sec:
            verts.append(tuple(p + nm * sx + bn * sy))
            ring.append(len(verts) - 1)
        rings.append(ring)
    n = len(sections[0])
    for a, b in zip(rings, rings[1:]):
        faces += [(a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]) for k in range(n)]
    if caps:
        faces.append(tuple(reversed(rings[0])))
        faces.append(tuple(rings[-1]))
    return verts, faces


def tube(part, points, radii, color, sides=8, bevel=0.0):
    """Round sweep with a radius per point (tapered rails, prongs, horns)."""
    part.add(geo_sweep_var(points, [K.circle(r, sides) for r in radii]), None, color, bevel)


def ellipse(a, b, n=16):
    return [(a * math.cos(2 * math.pi * k / n), b * math.sin(2 * math.pi * k / n)) for k in range(n)]


def geo_ico():
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0)
    v = [tuple(x.co) for x in bm.verts]
    f = [tuple(x.index for x in face.verts) for face in bm.faces]
    bm.free()
    return v, f


ICO = None


def gem(part, center, radius, color="glow_tuerkis", rot=(0, 0, 0), stretch=(1.0, 1.0, 1.0)):
    """Faceted nanite (icosahedron, flat facets)."""
    global ICO
    if ICO is None:
        ICO = geo_ico()
    part.add(ICO, K.trs(center, rot, tuple(radius * s for s in stretch)), color)


def geo_bipyramid(n, r, front, back, band=0.0):
    """Crystal: n-sided ring (optional straight band) with a tip at +z (front) and -z (back)."""
    verts = []
    zs = (-band / 2, band / 2) if band > 0 else (0.0,)
    for z in zs:
        verts += [(r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n), z) for k in range(n)]
    tip_f, tip_b = len(verts), len(verts) + 1
    verts += [(0, 0, front), (0, 0, -back)]
    top = (len(zs) - 1) * n
    faces = [(top + k, top + (k + 1) % n, tip_f) for k in range(n)]
    faces += [((k + 1) % n, k, tip_b) for k in range(n)]
    if band > 0:
        faces += [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)]
    return verts, faces


def lozenge(part, matrix, length, height, thick, color="glow_cyan"):
    """Flat diamond inlay: long along local z, high along local y, thin along local x."""
    part.add(geo_bipyramid(4, 1.0, 1.0, 1.0), matrix @ Matrix.Diagonal((thick, height, length, 1.0)), color)


def frame_from(origin, x, y, z):
    m = Matrix((x.normalized(), y.normalized(), z.normalized())).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


# ------------------------------------------------------------------ swarm core
def core_cells(body):
    """Goldberg tiling (dual of an icosphere, 12 pentagons + 150 hexagons): raised dark cells with a chamfered top;
    the glowing sphere below (Kern_Glow) shows in the seams."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    rot = Matrix.Rotation(math.radians(20), 3, 'X') @ Matrix.Rotation(math.radians(12), 3, 'Y')
    centres = {f.index: (rot @ f.calc_center_median()).normalized() for f in bm.faces}
    for v in bm.verts:
        n = (rot @ v.co).normalized()
        ring = [centres[f.index] for f in v.link_faces]
        t = n.orthogonal().normalized()
        b = n.cross(t)
        ring.sort(key=lambda p: math.atan2((p - n).dot(b), (p - n).dot(t)))
        verts, faces = [], []
        rims = []
        for inset, rho in ((0.86, R_SEAM - 0.0030), (0.86, R_CELL - 0.0016), (0.72, R_CELL)):
            rim = []
            for p in ring:
                d = (n + (p - n) * inset).normalized()
                verts.append(tuple(orb_dir(d, rho)))
                rim.append(len(verts) - 1)
            rims.append(rim)
        verts.append(tuple(orb_dir(n, R_CELL + 0.0012)))
        top = len(verts) - 1
        k = len(ring)
        faces.append(tuple(reversed(rims[0])))
        for a, b2 in zip(rims, rims[1:]):
            faces += [(a[i], a[(i + 1) % k], b2[(i + 1) % k], b2[i]) for i in range(k)]
        faces += [(rims[2][i], rims[2][(i + 1) % k], top) for i in range(k)]
        body.add((verts, faces), None, "nanit_zelle")
    bm.free()


def core_glow(glow):
    prof = [(0.0, R_SEAM * EZ)]
    for i in range(1, 20):
        a = math.pi * i / 20
        prof.append((R_SEAM * math.sin(a), R_SEAM * math.cos(a) * EZ))
    prof.append((0.0, -R_SEAM * EZ))
    glow.lathe(Matrix.Translation(C), prof, "glow_cyan", n=36)


def core_m():
    return Matrix.Translation(C) @ Matrix.Diagonal((S, S, S, 1.0))


def front_cage(body):
    """Round gold crown in front of the orb: socket, back ring, six short struts, a rounded crown ring and six blunt
    fingers that close around the front crystal."""
    M = Matrix.Translation(C) @ Matrix.Diagonal((S_CAGE, S_CAGE, S_CAGE, 1.0))
    body.lathe(M, [(0.012, 0.050), (0.030, 0.056), (0.032, 0.064), (0.012, 0.064)], "nanit_gold_dunkel", n=32,
               closed=True)
    body.lathe(M, [(0.026, 0.062), (0.0350, 0.062), (0.0375, 0.0665), (0.0375, 0.0725), (0.0345, 0.0770),
                   (0.026, 0.0770)], "nanit_gold", n=40, closed=True)
    torus = [(0.0305 + 0.0068 * math.cos(2 * math.pi * k / 12), 0.0900 + 0.0068 * math.sin(2 * math.pi * k / 12))
             for k in range(12)]
    body.lathe(M, torus, "nanit_gold", n=40, closed=True)
    for k in range(6):
        a = math.radians(k * 60 + 30)
        d = Vector((math.cos(a), math.sin(a), 0))
        pts = [C + (d * r + Vector((0, 0, z))) * S_CAGE for r, z in ((0.0330, 0.0740), (0.0340, 0.0820),
                                                                      (0.0315, 0.0880))]
        tube(body, pts, [0.0052 * S_CAGE] * 3, "nanit_gold", sides=8)
        b = math.radians(k * 60)
        e = Vector((math.cos(b), math.sin(b), 0))
        ctrl = [e * 0.0310 + Vector((0, 0, 0.0920)), e * 0.0290 + Vector((0, 0, 0.1040)),
                e * 0.0225 + Vector((0, 0, 0.1140)), e * 0.0180 + Vector((0, 0, 0.1170))]
        pts = [C + q * S_CAGE for q in spline(ctrl, 8)]
        radii = [0.0060, 0.0060, 0.0058, 0.0056, 0.0054, 0.0052, 0.0050, 0.0040, 0.0008]
        tube(body, pts, [r * S_CAGE for r in radii], "nanit_gold", sides=10)


def front_crystal(part):
    m = Matrix.Translation(C + Vector((0, 0, 0.096 * S_CAGE))) @ Matrix.Diagonal((S_CAGE, S_CAGE, S_CAGE, 1.0))
    part.add(geo_bipyramid(8, 0.0185, 0.034, 0.022, band=0.010), m, "glow_tuerkis")


def rear_cradle(body):
    """Gold collar behind the orb; the dorsal plate forks into two short prongs that hug its back."""
    body.lathe(core_m(), [(0.014, -0.092), (0.026, -0.092), (0.0345, -0.082), (0.0385, -0.069), (0.0365, -0.058),
                          (0.014, -0.058)], "nanit_gold", n=36, closed=True)
    for s in (-1, 1):
        ctrl = [C + Vector((s * 0.004, -0.006, -0.090)), orb(R_IN + 0.0090, 166, 90 - s * 26),
                orb(R_IN + 0.0130, 158, 90 - s * 44)]
        pts = spline(ctrl, 10)
        tube(body, pts, [0.0060 * (1 - i / 10) ** 0.6 + 0.0008 for i in range(11)], "nanit_gold", sides=8)


# ------------------------------------------------------------------ shell segments
def petal_rho(u, v):
    """Outer radius of a segment: thick bulging middle, rolled thinner edges."""
    lip = 0.0045 * math.exp(-(u / 0.07) ** 2) * (max(0.0, 1 - v * v) ** 0.3)   # rolled lip on the front edge
    return R_IN + 0.0055 + lip + 0.0100 * (math.sin(math.pi * u) ** 0.6) * (max(0.0, 1 - v * v) ** 0.5)


def petal_theta(u, v, front):
    thf = front + TH_SIDE * v * v
    return thf + (TH_BACK - thf) * u


def petal(part, phi_c, half, front, horn, lift):
    NU, NV = 14, 16
    outer, inner = [], []
    for i in range(NU + 1):
        u = i / NU
        ro, ri = [], []
        for j in range(NV + 1):
            v = -1 + 2 * j / NV
            th, ph = petal_theta(u, v, front), phi_c + half * v
            ro.append(orb(petal_rho(u, v) + lift, th, ph))
            ri.append(orb(R_IN + lift, th, ph))
        outer.append(ro)
        inner.append(ri)
    W = NV + 1
    verts = [tuple(p) for row in outer for p in row] + [tuple(p) for row in inner for p in row]
    base = (NU + 1) * W

    def o(i, j):
        return i * W + j

    def n(i, j):
        return base + i * W + j

    faces = []
    for i in range(NU):
        for j in range(NV):
            faces.append((o(i, j), o(i + 1, j), o(i + 1, j + 1), o(i, j + 1)))
            faces.append((n(i, j), n(i, j + 1), n(i + 1, j + 1), n(i + 1, j)))
    for j in range(NV):
        faces.append((o(0, j), o(0, j + 1), n(0, j + 1), n(0, j)))
        faces.append((o(NU, j), n(NU, j), n(NU, j + 1), o(NU, j + 1)))
    for i in range(NU):
        faces.append((o(i, 0), n(i, 0), n(i + 1, 0), o(i + 1, 0)))
        faces.append((o(i, NV), o(i + 1, NV), n(i + 1, NV), n(i, NV)))
    part.add((verts, faces), None, "nanit_violett", bevel=0.0014, angle=50)
    # engraved ridges parallel to the front edge
    for u in (0.20, 0.27, 0.34, 0.41):
        vs = [-0.80 + 1.60 * k / 18 for k in range(19)]
        pts = [orb(petal_rho(u, v) + lift + 0.0002, petal_theta(u, v, front), phi_c + half * v) for v in vs]
        tube(part, pts, [0.0011 + 0.0005 * math.sin(math.pi * k / 18) for k in range(19)], "nanit_violett_hell",
             sides=6)
    # gold rim on the front edge and a crescent horn on the middle line
    vs = [-0.97 + 1.94 * k / 28 for k in range(29)]
    pts = [orb(petal_rho(0, v) + lift - 0.0016, petal_theta(0, v, front) - 0.8, phi_c + half * v) for v in vs]
    tube(part, pts, [0.0034 * (1 - abs(v) ** 3) ** 0.5 + 0.0007 for v in vs], "nanit_gold", sides=8)
    if horn > 0:
        crescent(part, phi_c, horn, front - 2.0)


def crescent(part, phi_c, size, th0):
    """Gold crescent horn standing on the middle line of a segment: from its front edge up and back to a sharp tip."""
    p = math.radians(phi_c)
    radial = Vector((math.cos(p), math.sin(p), 0.0))
    poly_o, poly_i = [], []
    n = 22
    for i in range(n + 1):
        s = i / n
        th = math.radians(th0 + 72 * size * s)
        r_i = 0.0835 + 0.034 * size * s * s
        w = 0.0175 * size * math.sin(math.pi * (0.12 + 0.88 * s)) ** 0.9
        r_o = r_i + w
        poly_o.append((r_o * math.sin(th), r_o * math.cos(th) * EZ))
        poly_i.append((r_i * math.sin(th), r_i * math.cos(th) * EZ))
    poly = poly_o + list(reversed(poly_i[:-1]))
    m = frame_from(C, radial, Vector((0, 0, 1)), radial.cross(Vector((0, 0, 1))))
    half = 0.0042 * max(0.7, size)
    part.add(K.geo_prism(poly, -half, half), m, "nanit_gold", bevel=0.0018, angle=40)


# ------------------------------------------------------------------ neck and grip (one J-shaped sweep)
def neck_size(i):
    u = i / N_NECK * (len(NECK) - 1)
    k = min(int(u), len(NECK) - 2)
    f = u - k
    a, b = NECK_SIZE[k], NECK_SIZE[k + 1]
    f = f * f * (3 - 2 * f)
    return a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f


def neck_section(i, n=24):
    """Rounded section; thick violet bulges on the inside (front) of the grip."""
    hw, hh = neck_size(i)
    u = i / N_NECK
    ridge = 0.5 - 0.5 * math.cos(2 * math.pi * (u - 0.57) / 0.092) if 0.57 <= u <= 0.938 else 0.0
    sec = []
    for k in range(n):
        a = 2 * math.pi * k / n
        inner = max(0.0, math.sin(a))
        bump = ridge * 0.0095 * inner ** 1.3
        sec.append((hw * math.cos(a) * (1 + 0.25 * bump / hh), (hh + bump) * math.sin(a)))
    return sec


def neck_frames():
    return frames_along(spline(NECK, N_NECK))


def at(fr, u):
    return fr[min(N_NECK, max(0, round(u * N_NECK)))]


def rail(body, fr, u0, u1, fx, fy, r, color="nanit_gold"):
    pts = []
    for i in range(round(u0 * N_NECK), round(u1 * N_NECK) + 1):
        p, t, nm, bn = fr[i]
        hw, hh = neck_size(i)
        pts.append(p + nm * (fx * hw) + bn * (fy * hh))
    n = len(pts) - 1
    tube(body, pts, [r * min(1.0, 0.35 + 0.65 * min(k, n - k) / 2.5) for k in range(n + 1)], color, sides=8)


def almond(c, t, bn, length, height, n=20):
    return [c + t * (length * math.cos(2 * math.pi * k / n))
            + bn * (height * math.sin(2 * math.pi * k / n) * abs(math.sin(2 * math.pi * k / n)) ** 0.35)
            for k in range(n)]


def neck(body, lade):
    fr = neck_frames()
    body.add(geo_sweep_var([f[0] for f in fr], [neck_section(i) for i in range(N_NECK + 1)]), None, "nanit_griff")
    # gold frame: swollen edge rails along the neck (outer and inner), the dorsal plate that runs on as the back strap
    # down the grip to the butt
    for s in (-1, 1):
        rail(body, fr, 0.0, 0.50, s * 0.80, -0.60, 0.0072)
        rail(body, fr, 0.0, 0.42, s * 0.78, 0.68, 0.0074)
    pts, secs = [], []
    for i in range(round(0.02 * N_NECK), N_NECK + 1):
        p, t, nm, bn = fr[i]
        hw, hh = neck_size(i)
        pts.append(p - bn * (hh - 0.0008))
        secs.append(ellipse(0.70 * hw, 0.0062, 14))
    body.add(geo_sweep_var(pts, secs), None, "nanit_gold")
    # almond charge windows with gold frames on both flanks of the neck
    for part, u in zip(lade, WINDOWS):
        p, t, nm, bn = at(fr, u)
        hw, hh = neck_size(round(u * N_NECK))
        for s in (-1, 1):
            c = p + nm * (s * hw * 0.97) + bn * (0.04 * hh)
            lozenge(part, frame_from(c, nm * s, bn, t), 0.0150, 0.0080, 0.0032)
            body.add(K.geo_sweep(almond(c + nm * (s * 0.0006), t, bn, 0.0175, 0.0102), K.circle(0.0021, 6),
                                 caps=False, closed=True), None, "nanit_gold")
    # window in the dorsal plate with the cyan coil of the swarm feed
    p, t, nm, bn = at(fr, 0.22)
    hw, hh = neck_size(round(0.22 * N_NECK))
    m = frame_from(p - bn * (hh + 0.0030), nm, -bn, t)
    body.box((0, 0, 0), (0.0120, 0.0040, 0.0380), "nanit_griff", bevel=0.0015, matrix=m)
    for i in range(5):
        body.ring(m @ Matrix.Translation((0, 0.0, -0.014 + i * 0.0070)), 0.0016, 0.0036, -0.0016, 0.0016,
                  "glow_cyan", n=12, bevel=0.0)
    # dorsal fin and the claw under the neck (drawn in the side view)
    fin = [px(618, 300), px(596, 290), px(578, 274), px(566, 262), px(574, 280), px(566, 292), px(566, 306),
           px(620, 310)]
    body.add(K.geo_prism([(q.z, q.y) for q in fin], -0.0034, 0.0034), SWAP_UVW, "nanit_gold", bevel=0.0012)
    spur = [px(580, 378), px(604, 390), px(622, 406), px(636, 430), px(624, 424), px(608, 410), px(588, 398),
            px(570, 392)]
    body.add(K.geo_prism([(q.z, q.y) for q in spur], -0.0036, 0.0036), SWAP_UVW, "nanit_gold", bevel=0.0012)
    # the bend: gold hub through the neck with a medallion on each flank and one on the outside, tilted back-up
    p, t, nm, bn = at(fr, U_BEND)
    hw, hh = neck_size(round(U_BEND * N_NECK))
    body.cyl(K.axis_frame(p, (1, 0, 0)), 0.0290, -(hw + 0.0030), hw + 0.0030, "nanit_gold", n=40, bevel=0.0025)
    for s in (-1, 1):
        medallion(body, p + Vector((s * (hw + 0.0030), 0, 0)), (s, 0, 0), 0.0225)
    medallion(body, p - bn * (hh + 0.0050), tuple(-bn), 0.0270)
    # cyan lozenges on both flanks of the back strap
    i = round(0.66 * N_NECK)
    p, t, nm, bn = fr[i]
    hw, hh = neck_size(i)
    for s in (-1, 1):
        c = p - bn * (hh - 0.0020) + nm * (s * hw * 0.66)
        lozenge(body, frame_from(c, nm * s, bn, t), 0.0190, 0.0055, 0.0034, "glow_tuerkis")
    # butt: gold ring with the glowing base, tilted forward towards the viewer
    p, t, nm, bn = fr[-1]
    m = K.axis_frame(p - t * 0.004, t)
    body.lathe(m, [(0.018, -0.006), (0.0290, -0.006), (0.0335, 0.002), (0.0340, 0.010), (0.0310, 0.0145),
                   (0.018, 0.0145)], "nanit_gold", n=40, closed=True)
    body.cyl(m, 0.0205, -0.004, 0.0125, "nanit_dunkel", n=32, bevel=0.0008)
    body.ring(m, 0.0110, 0.0190, 0.0110, 0.0145, "glow_cyan", n=32, bevel=0.0)
    for k in range(4):
        body.box((0, 0, 0.0140), (0.0040, 0.0400, 0.0030), "nanit_gold", rot=(0, 0, 45 + 90 * k), bevel=0.0008,
                 matrix=m)


def medallion(body, origin, axis, r):
    """Concentric gold / dark / cyan rings with a crystal in the middle."""
    m = K.axis_frame(origin, axis)
    body.lathe(m, [(0, -0.004), (r, -0.004), (r * 1.02, 0.0015), (r * 0.94, 0.0030), (0, 0.0030)], "nanit_gold",
               n=36, bevel=0.0)
    body.cyl(m, r * 0.86, 0.0010, 0.0036, "nanit_dunkel", n=36, bevel=0.0006)
    body.ring(m, r * 0.66, r * 0.78, 0.0030, 0.0046, "glow_cyan", n=36, bevel=0.0)
    body.ring(m, r * 0.52, r * 0.60, 0.0030, 0.0050, "nanit_gold", n=32, bevel=0.0)
    body.ring(m, r * 0.30, r * 0.42, 0.0030, 0.0046, "glow_cyan", n=32, bevel=0.0)
    body.add(geo_bipyramid(6, r * 0.26, r * 0.32, 0.002), m @ Matrix.Translation((0, 0, 0.0040)), "glow_tuerkis")


# ------------------------------------------------------------------ orbits and swarm
def orbit_basis(n):
    e1 = n.cross(Vector((1, 0, 0)))
    if e1.length < 1e-3:
        e1 = n.cross(Vector((0, 1, 0)))
    e1.normalize()
    return e1, n.cross(e1)


def big_orbit(part):
    e1, e2 = orbit_basis(ORBIT_N)
    ring = [C + (e1 * math.cos(a) + e2 * math.sin(a)) * ORBIT_R for a in [2 * math.pi * k / 96 for k in range(96)]]
    part.add(K.geo_sweep(ring, K.circle(0.00135, 6), caps=False, closed=True), None, "glow_cyan")
    for i, deg in enumerate((18, 62, 196, 244)):
        a = math.radians(deg)
        gem(part, C + (e1 * math.cos(a) + e2 * math.sin(a)) * ORBIT_R, 0.0098, rot=(23 * i, 37 * i + 10, 11 * i))


def small_orbit(part, n, r):
    e1, e2 = orbit_basis(n)
    for i, deg in enumerate((40, 220)):
        a = math.radians(deg)
        gem(part, C + (e1 * math.cos(a) + e2 * math.sin(a)) * r, 0.0050, rot=(31 * i, 17, 50 * i))


def swarm(part):
    """The released cloud, modelled hidden inside the core (scaled and pushed out by the rig)."""
    rnd = random.Random(10)
    for i in range(24):
        while True:
            d = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1)))
            if d.length <= 1:
                break
        pos = C + Vector((d.x * 0.030, d.y * 0.030, d.z * 0.040))
        gem(part, pos, rnd.uniform(0.0032, 0.0055), rot=(rnd.uniform(0, 90), rnd.uniform(0, 90), 0))


# ------------------------------------------------------------------ assembly
def build():
    t = K.Tool(NAME, CATEGORY, "Nanit-Schwarm v3: Schwarmkern mit Sechseckzellen, fuenf Schalensegmente (oeffnen "
                               "beim Freisetzen), Nanitenbahnen, Pivot = Griffmitte, +Z.")
    body = t.part("Gehaeuse")
    core_cells(body)
    front_cage(body)
    rear_cradle(body)
    fr = neck_frames()
    lade = [t.part(f"Lade_{i + 1}", tuple(at(fr, u)[0])) for i, u in enumerate(WINDOWS)]
    neck(body, lade)
    core_glow(t.part("Kern_Glow", C))
    front_crystal(t.part("Kristall_Front", C + Vector((0, 0, 0.096 * S_CAGE))))
    for name, phi, half, front, horn, lift in SEGMENTS:
        seg = t.part(name, orb(R_IN + lift + 0.005, TH_BACK, phi))
        petal(seg, phi, half, front, horn, lift)
    big_orbit(t.part("Bahn_Gross", C))
    for name, n, r in SMALL_ORBITS:
        small_orbit(t.part(name, C), n, r)
    swarm(t.part("Schwarm", C))
    t.build()
    animate(t)
    return t


# ------------------------------------------------------------------ preview take (same formulas as Player/ToolRig.cs)
IDLE_END, USE_END, LOAD_END = 192, 228, 324   # Idle 8 s (loops), Einsatz 1.5 s, Laden 4 s (the real 60 s, condensed)


def ease(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def weights(f):
    if f < IDLE_END:
        return {"shot": 0.0, "charge": 1.0, "drive": 0.0, "mark": 0.0}
    t = (f - IDLE_END) / K.FPS
    shot = ease(t / SHOT_RISE) if t < SHOT_RISE else ease(1 - (t - SHOT_RISE) / SHOT_FALL)
    charge = 0.0 if f <= USE_END else ease((f - USE_END) / (LOAD_END - USE_END))
    return {"shot": shot, "charge": charge, "drive": 0.0, "mark": 0.0}


def rig_values():
    acc = [0.0] * len(RIG)
    rows = []
    dt = 1 / K.FPS
    for f in range(LOAD_END + 1):
        w = weights(f)
        if f > 0:
            wp = weights(f - 1)
            for c, ch in enumerate(RIG):
                src = ch.get("by", "drive")
                share = (wp[src] + w[src]) / 2 * dt
                if ch["kind"] == "spin":
                    acc[c] += ch["idle"] * (dt - share) + ch["work"] * share
                else:
                    acc[c] += ch.get("hz_idle", 0) * (dt - share) + ch.get("hz_work", 0) * share
        row = []
        for c, ch in enumerate(RIG):
            if ch["kind"] == "spin":
                row.append(acc[c])
                continue
            x = w[ch.get("by", "drive")]
            base = ch["idle"] + (ch["work"] - ch["idle"]) * x
            pulse = ch.get("pulse_idle", 0) + (ch.get("pulse_work", 0) - ch.get("pulse_idle", 0)) * x
            row.append(base + pulse * math.sin(2 * math.pi * (acc[c] + ch.get("phase", 0))))
        rows.append(row)
    return rows


def animate(t):
    rows = rig_values()
    parts = []
    for ch in RIG:
        if ch["kind"] != "glow" and ch["part"] not in parts:
            parts.append(ch["part"])
    for f, row in enumerate(rows):
        for name in parts:
            turns, offset, scale = [], Vector(), 1.0
            for c, ch in enumerate(RIG):
                if ch["part"] != name:
                    continue
                v = row[c]
                if ch["kind"] in ("spin", "swing"):
                    turns.append((tuple(ch["axis"]), -v))   # Blender shows the mirror of Unity's AngleAxis
                elif ch["kind"] == "slide":
                    offset += Vector(ch["axis"]).normalized() * v
                elif ch["kind"] == "scale":
                    scale *= max(1e-4, v)
            if turns:
                t.key_turns(name, f, turns)
            if any(ch["part"] == name and ch["kind"] == "slide" for ch in RIG):
                t.key_offset(name, f, tuple(offset))
            if any(ch["part"] == name and ch["kind"] == "scale" for ch in RIG):
                if scale <= 1e-4 and offset.length < 0.02:
                    # the game hides it by the rig value; in the take it stays at its rest scale 1 while it sits
                    # inside the core (frame 0 = rest pose, Unity multiplies the rest scale with the rig value)
                    scale = 1.0
                t.key_scale(name, f, scale)
    t.section("Idle", 0, True)
    t.section("Einsatz", IDLE_END, False)
    t.section("Laden", USE_END, False)
    t.end(LOAD_END)
    t.name_actions("NanitSchwarm")
