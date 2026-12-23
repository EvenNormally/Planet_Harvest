"""10 Nanit-Schwarm (AlienTool_NaniteHive) v4: a living beehive that floats in front of the hand.

Alien-Tech after the Art Bible (organic, crystalline, nothing bolted, one accent: lime = AlienToolFx.Accent). Five thick
mother-of-pearl shells, coiled like an old straw skep, hover around a dark honeycomb whose cells glow with resting
nanites; some cells are capped with a pearl lid. The mouth of the hive points along +Z, a faceted queen crystal floats
in front of it inside a lens ring. Behind the hive three glowing charge lenses hang between floating pearl vertebrae
(nothing connects them), then comes a carapace over the bend and a dark, soft grip with a hovering back shell. Nanites
with comet tails circle the hive.

Unity space, metres, +Z = working direction, pivot = centre of the grip. Moving parts, pivots, axes and channels are
those of v3 (the game reads them from ToolRigs.cs):
  Segment_Oben, _LinksOben, _LinksUnten,         hive shells, pivot on their rear hinge, swing outwards about the
  _RechtsUnten, _RechtsOben                      azimuth tangent (release), breathe slightly while held
  Bahn_Gross                                     big orbit: 4 nanites with tails, spins about its tilted normal
  Bahn_Klein_1 / Bahn_Klein_2                    tight orbits (2 small nanites each); leave with the swarm and
                                                 come back from the core while the tool recharges
  Schwarm                                        the released swarm cloud (hidden inside the core at rest)
  Kern_Glow, Kristall_Front, Lade_1..3           glow-only parts (cell floors, queen crystal, charge lenses)
"""
import math
import random

import bmesh
from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "AlienTool_NaniteHive"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienNaniteHive"

ALIEN = getattr(K, "ALIEN", 10)
K.PALETTE["nanit_schale"] = ((0.92, 0.88, 0.86), ALIEN)          # hive shells, vertebrae
K.PALETTE["nanit_innen"] = ((0.40, 0.32, 0.60), ALIEN)           # inside of the shells
K.PALETTE["nanit_wabe"] = ((0.20, 0.16, 0.33), ALIEN)            # honeycomb web
K.PALETTE["nanit_griff"] = ((0.13, 0.11, 0.21), K.JOINT)         # grip
K.PALETTE["glow_lime"] = ((0.80, 1.00, 0.30), K.CRYSTAL)
K.PALETTE["glow_lime_tief"] = ((0.56, 0.82, 0.12), K.CRYSTAL)    # floors of the cells: large areas glow calmer

VIEWS = (("1_vorne-schraeg", 130.0, 20.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 20.0, 30.0))

# ---- contract (v3)
OLD_SIZE = (0.231, 0.343, 0.404)
SLOTS_MAX = 4
BUDGET = (25000, 8000, 2000)
C = Vector((0.0, 0.135, 0.220))          # centre of the hive
EZ = 1.08                                # the hive is slightly longer than wide
TH_BACK = 165.0                          # polar angle of the hinge line near the rear pole
# name, azimuth (deg, from +X towards +Y), front edge (polar deg)
SEGMENTS = (("Segment_Oben", 90.0, 34.0), ("Segment_LinksOben", 162.0, 47.0), ("Segment_LinksUnten", 234.0, 55.0),
            ("Segment_RechtsUnten", 306.0, 55.0), ("Segment_RechtsOben", 18.0, 47.0))
ORBIT_N = Vector((-0.45, 0.73, 0.51)).normalized()
ORBIT_R = 0.128
SMALL_ORBITS = (("Bahn_Klein_1", Vector((0.60, 0.55, 0.58)).normalized(), 0.108),
                ("Bahn_Klein_2", Vector((-0.60, 0.55, 0.58)).normalized(), 0.114))
LADE = ((0.0, 0.11097, 0.09299), (0.0, 0.11456, 0.05758), (0.0, 0.11264, 0.03096))
CRYSTAL = C + Vector((0.0, 0.0, 0.0912))
SHOTS = (("bewegung_auf", dict(yaw=125, pitch=18, frame=195)), ("bewegung_schwarm", dict(yaw=120, pitch=15, frame=200)))
PIVOTS = {"Kern_Glow": tuple(C), "Kristall_Front": tuple(CRYSTAL), "Bahn_Gross": tuple(C), "Bahn_Klein_1": tuple(C),
          "Bahn_Klein_2": tuple(C), "Schwarm": tuple(C), "Lade_1": LADE[0], "Lade_2": LADE[1], "Lade_3": LADE[2],
          "Segment_Oben": (0.0, 0.15739, 0.12976), "Segment_LinksOben": (-0.02031, 0.1416, 0.13394),
          "Segment_LinksUnten": (-0.01285, 0.11731, 0.13185), "Segment_RechtsUnten": (0.01255, 0.11773, 0.13394),
          "Segment_RechtsOben": (0.0208, 0.14176, 0.13185)}

R_WEB = 0.0680                           # top of the honeycomb web
R_FLOOR = 0.0600                         # glowing floors of the cells
R_SHELL = 0.0835                         # middle of the hive shells

# ---- timing (s) and motion; the game uses the same values through RIG below
SHOT_RISE, SHOT_FALL = 0.25, 1.2
OPEN_ANGLE = 38.0                 # segments swing out by this much when the swarm leaves
SWARM_REACH = 0.32                # how far the cloud flies (m, model space) at the peak of the release

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
# One successful swarm start = one Strike (shot). The cooldown (60 s) drives charge; a held button during the
# cooldown starts nothing and sends no event, so nothing moves beyond the idle motion and the recharge.
PROFILE = {"spin_up": 0.2, "spin_down": 0.5, "hold": 0.3, "shot_rise": SHOT_RISE, "shot_fall": SHOT_FALL}
HAND = {"scale": 0.96}
# charge: 0 right after a release, 1 when ready again (idle = empty value, work = full value)
# Shells open over the release and close slowly; while held they breathe out of step (2 to 6 full periods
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
    # game), so it only shows beyond the hive (w > 0.48) and dissolves out there instead of flying back
    {"part": "Schwarm", "kind": "spin", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": 300.0},
    {"part": "Schwarm", "kind": "slide", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": SWARM_REACH},
    {"part": "Schwarm", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": -1.5, "work": 1.6},
    # glow: cells and charge lenses fill up again over the cooldown, the queen crystal flashes on release
    {"part": "Kern_Glow", "kind": "glow", "by": "charge", "idle": 0.5, "work": 2.4, "pulse_idle": 0.0,
     "pulse_work": 0.35, "hz_idle": 0.5, "hz_work": 0.5},
    {"part": "Kristall_Front", "kind": "glow", "by": "shot", "idle": 2.2, "work": 4.5},
    {"part": "Lade_1", "kind": "glow", "by": "charge", "idle": 1.1, "work": 2.6},
    {"part": "Lade_2", "kind": "glow", "by": "charge", "idle": 0.5, "work": 2.6},
    {"part": "Lade_3", "kind": "glow", "by": "charge", "idle": 0.0, "work": 2.6},
]


def hinge_axis(phi):
    """Tangent of the azimuth circle: a positive (Unity) rotation about it turns the segment's front outwards."""
    p = math.radians(phi)
    return Vector((-math.sin(p), math.cos(p), 0.0))


for _ch in RIG:
    if _ch.get("axis", 0) is None:
        _phi = next(seg[1] for seg in SEGMENTS if seg[0] == _ch["part"])
        _ch["axis"] = [round(v, 5) for v in hinge_axis(_phi)]


# ------------------------------------------------------------------ geometry helpers (also used by t11)
def spline(ctrl, n):
    """Catmull-Rom curve through control points of any dimension, n segments."""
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


def frame_from(origin, x, y, z):
    m = Matrix((Vector(x).normalized(), Vector(y).normalized(), Vector(z).normalized())).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def rim_samples(n, rim, steps):
    """(position 0..1, share of the full thickness) with extra samples where the edge rounds off over `rim`."""
    out = [(rim * (1 - math.cos(a)), math.sin(a)) for a in (math.pi / 2 * i / steps for i in range(steps))]
    inner = [(rim + (1 - 2 * rim) * i / n, 1.0) for i in range(n + 1)]
    return out + inner + [(1 - s, f) for s, f in reversed(out)]


def pillow(part, surf, thick, nu, nv, color, rim=(0.1, 0.1), steps=3, relief=None, inside=None, keep=False):
    """Thick floating shell with a fully rounded rim. surf(u, v) -> (point, outward normal), u, v in 0..1; thick = whole
    thickness (number or function of u, v), relief(u, v) = extra height of the outside, inside = colour of the inner face."""
    us, vs = rim_samples(nu, rim[0], steps), rim_samples(nv, rim[1], steps)
    nI, nJ = len(us), len(vs)
    verts, outer, inner = [], {}, {}
    for i, (u, fu) in enumerate(us):
        for j, (v, fv) in enumerate(vs):
            p, n = surf(u, v)
            p, n = Vector(p), Vector(n).normalized()
            f = fu * fv
            t = (thick(u, v) if callable(thick) else thick) * 0.5 * f
            up = t + (relief(u, v) * f if relief else 0.0)
            outer[i, j] = len(verts)
            verts.append(tuple(p + n * up))
            if f <= 1e-6:
                inner[i, j] = outer[i, j]
            else:
                inner[i, j] = len(verts)
                verts.append(tuple(p - n * t))
    front = [(outer[i, j], outer[i + 1, j], outer[i + 1, j + 1], outer[i, j + 1]) for i in range(nI - 1) for j in range(nJ - 1)]
    back = [(inner[i, j], inner[i, j + 1], inner[i + 1, j + 1], inner[i + 1, j]) for i in range(nI - 1) for j in range(nJ - 1)]
    before = len(part.bm.faces)
    add(part, (verts, front + back), None, color, keep)
    if inside and len(part.bm.faces) == before + len(front) + len(back):
        slot = part._slot(inside)
        part.bm.faces.ensure_lookup_table()
        for k in range(before + len(front), before + len(front) + len(back)):
            part.bm.faces[k].material_index = slot


def add(part, geo, matrix, color, keep=False, bevel=0.0):
    """Part.add; `keep` holds the shape on every level of detail. Blender guesses the outside of thin, coarse shells wrong
    now and then, so the signed volume of the new faces decides."""
    before = len(part.bm.faces)
    part.add(geo, matrix, color, bevel, keep=keep)
    part.bm.faces.ensure_lookup_table()
    new = part.bm.faces[before:]
    if not new:
        return
    mid = sum((f.calc_center_median() for f in new), Vector()) / len(new)
    if sum((f.calc_center_median() - mid).dot(f.normal) * f.calc_area() for f in new) < 0:
        bmesh.ops.reverse_faces(part.bm, faces=new)


def geo_tube(points, radii, sides, normal=None, flat=1.0):
    """Tube with a radius per point; radius 0 at an end closes it in a tip, otherwise a flat cap. flat = squash of the
    section across `normal` (constant reference direction)."""
    pts = [Vector(p) for p in points]
    ref = Vector(normal) if normal is not None else None
    verts, faces, rings = [], [], []
    last = None
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        if ref is not None:
            a = (ref - t * ref.dot(t)).normalized()
        elif last is None:
            a = t.orthogonal().normalized()
        else:
            a = (last - t * last.dot(t)).normalized()
        last = a
        b = t.cross(a)
        r = radii[i]
        if r <= 1e-6:
            rings.append([len(verts)])
            verts.append(tuple(p))
            continue
        ring = []
        for k in range(sides):
            w = 2 * math.pi * k / sides
            ring.append(len(verts))
            verts.append(tuple(p + a * (r * flat * math.cos(w)) + b * (r * math.sin(w))))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        if len(a) == 1:
            faces += [(a[0], b[(k + 1) % sides], b[k]) for k in range(sides)]
        elif len(b) == 1:
            faces += [(a[k], a[(k + 1) % sides], b[0]) for k in range(sides)]
        else:
            faces += [(a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]) for k in range(sides)]
    if len(rings[0]) > 1:
        faces.append(tuple(reversed(rings[0])))
    if len(rings[-1]) > 1:
        faces.append(tuple(rings[-1]))
    return verts, faces


def round_profile(points, r, steps):
    """Closed (radius, z) outline with every corner rounded by r (lathe with closed=True)."""
    P = [Vector((p[0], p[1])) for p in points]
    out = []
    for i, p in enumerate(P):
        a, b = P[i - 1], P[(i + 1) % len(P)]
        da, db = (a - p), (b - p)
        q = min(r, da.length * 0.48, db.length * 0.48)
        s, e = p + da.normalized() * q, p + db.normalized() * q
        for k in range(steps + 1):
            t = k / steps
            v = (1 - t) ** 2 * s + 2 * (1 - t) * t * p + t * t * e
            out.append((v.x, v.y))
    return out


def geo_crystal(radius, front, back, n=6):
    """Faceted crystal along local Z (flat facets: every face has its own corners)."""
    ring = [(radius * math.cos(2 * math.pi * k / n), radius * math.sin(2 * math.pi * k / n), 0.0) for k in range(n)]
    tris = []
    for k in range(n):
        a, b = ring[k], ring[(k + 1) % n]
        tris += [(a, b, (0, 0, front)), (b, a, (0, 0, -back))]
    verts, faces = [], []
    for t in tris:
        faces.append(tuple(range(len(verts), len(verts) + 3)))
        verts += t
    return verts, faces


def add_facets(part, geo, matrix, bright, deep, keep=True):
    """Crystal whose facets alternate between two tones of the accent: emissive faces would melt into one blot."""
    verts, faces = geo
    mid = K.B(matrix @ Vector())
    for pick, color in (((0, 3), bright), ((1, 2), deep)):
        before = len(part.bm.faces)
        part.add((verts, [f for i, f in enumerate(faces) if i % 4 in pick]), matrix, color, keep=keep)
        part.bm.faces.ensure_lookup_table()
        inward = [f for f in part.bm.faces[before:] if (f.calc_center_median() - mid).dot(f.normal) < 0]
        bmesh.ops.reverse_faces(part.bm, faces=inward)
        loose = [v for v in part.bm.verts if not v.link_faces]
        bmesh.ops.delete(part.bm, geom=loose, context='VERTS')


def geo_nanite(r):
    """A nanite: a stretched octahedron, tip along local Z."""
    v = [(r * 0.62, 0, 0), (0, r * 0.62, 0), (-r * 0.62, 0, 0), (0, -r * 0.62, 0), (0, 0, r * 1.25), (0, 0, -r * 0.8)]
    f = [(k, (k + 1) % 4, 4) for k in range(4)] + [((k + 1) % 4, k, 5) for k in range(4)]
    return v, f


def shimmer(tool, tints):
    """Mother-of-pearl in the vertex colours: the shell colours in `tints` {palette name: ((colour, share), ...)} drift
    into two neighbouring hues along the shape, so the shells shimmer even where the shader adds nothing."""
    objs = [o for o in tool.root.children_recursive if o.type == 'MESH']
    base = {name: K.PALETTE[name][0] for name in tints}
    for o in objs:
        me = o.data
        names = [m.name[3:] for m in me.materials]
        if not any(n in tints for n in names):
            continue
        col = me.color_attributes["Col"]
        data = [0.0] * (len(me.loops) * 4)
        col.data.foreach_get("color_srgb", data)
        mw = o.matrix_world
        rot = mw.to_3x3().normalized()
        wave = []
        for v in me.vertices:
            p = mw @ v.co
            n = rot @ v.normal
            wave.append((0.5 + 0.5 * math.sin(3.1 * n.x + 2.3 * n.z - 1.7 * n.y + 17 * p.y + 0.4),
                         0.5 + 0.5 * math.sin(2.7 * n.y - 2.9 * n.x + 1.9 * n.z - 21 * p.z + 2.1)))
        for poly in me.polygons:
            name = names[poly.material_index]
            if name not in tints:
                continue
            (c1, s1), (c2, s2) = tints[name]
            b = base[name]
            for li in poly.loop_indices:
                w1, w2 = wave[me.loops[li].vertex_index]
                w1, w2 = w1 * s1, w2 * s2
                for k in range(3):
                    x = b[k] + (c1[k] - b[k]) * w1
                    data[li * 4 + k] = x + (c2[k] - x) * w2
        col.data.foreach_set("color_srgb", data)


# ------------------------------------------------------------------ the hive
def orb(rho, theta, phi):
    """Point on the (slightly elongated) hive around C: polar angle theta from +Z, azimuth phi from +X to +Y (deg)."""
    t, p = math.radians(theta), math.radians(phi)
    return C + Vector((rho * math.sin(t) * math.cos(p), rho * math.sin(t) * math.sin(p), rho * math.cos(t) * EZ))


def orb_normal(theta, phi):
    t, p = math.radians(theta), math.radians(phi)
    return Vector((math.sin(t) * math.cos(p), math.sin(t) * math.sin(p), math.cos(t) / EZ)).normalized()


def orb_dir(d, rho):
    return C + Vector((d.x * rho, d.y * rho, d.z * rho * EZ))


def shell(t, part, phi, front):
    """One hive shell: five coils like a straw skep, an ogive front lip, dark violet inside."""
    coils = 4
    half = 31.0

    def surf(u, v):
        s = 2 * v - 1
        th0 = front + 15.0 * abs(s) ** 1.7                      # the lip reaches forward in the middle
        th = th0 + (TH_BACK - 4.0 - th0) * u
        wide = half * (1.0 - 0.10 * (1 - u) ** 2 - 0.10 * u ** 6)
        return orb(R_SHELL + 0.002 * math.sin(math.pi * u), th, phi + wide * s), orb_normal(th, phi + wide * s)

    def relief(u, v):
        # the valleys between the coils fall on rows of the grid (rim_samples), so the creases stay clean
        w = abs(math.sin(math.pi * coils * min(1.0, max(0.0, (u - 0.045) / 0.91))))
        return 0.0108 * (1 - (1 - w) ** 1.5) * (1.0 - 0.45 * u)

    pillow(part, surf, 0.0095, t.pick(coils * 6, coils * 3, 4), t.pick(7, 4, 2), "nanit_schale", rim=(0.045, 0.11),
           steps=t.pick(3, 1, 1), relief=relief if t.lod < 2 else (lambda u, v: 0.004), inside="nanit_innen", keep=True)


def honeycomb(t, body, glow):
    """Big hexagonal cells (dual of an icosphere: 12 pentagons, 30 hexagons) as one thick rounded web over a glowing ball.
    Some cells are capped with a pearl lid, in others a nanite sleeps."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
    # one hexagon looks exactly forward
    six = next(v for v in bm.verts if len(v.link_faces) == 6)
    rot = six.co.normalized().rotation_difference(Vector((0, 0, 1))).to_matrix()
    centres = {f.index: (rot @ f.calc_center_median()).normalized() for f in bm.faces}
    steps = t.pick(((1.0, 0.0012), (0.90, 0.0), (0.80, 0.0022), (0.76, 0.0100)),
                   ((1.0, 0.0), (0.84, 0.0008), (0.76, 0.0100)), ())
    k_cell = 0
    for v in bm.verts:
        n = (rot @ v.co).normalized()
        theta = math.degrees(n.angle(Vector((0, 0, 1))))
        if theta > t.pick(150, 140, 105):
            continue
        ring = [centres[f.index] for f in v.link_faces]
        a = n.orthogonal().normalized()
        b = n.cross(a)
        ring.sort(key=lambda p: math.atan2((p - n).dot(b), (p - n).dot(a)))
        m = len(ring)
        if t.lod == 2:                                           # far away: lit plates on a dark ball
            verts = [tuple(orb_dir((n + (p - n) * 0.74).normalized(), R_WEB - 0.0012)) for p in ring]
            verts.append(tuple(orb_dir(n, R_FLOOR - 0.004)))
            add(glow, (verts, [tuple(range(m))] + [((i + 1) % m, i, m) for i in range(m)]), None, "glow_lime_tief", keep=True)
            continue
        verts, faces = [], []
        for inset, down in steps:
            for p in ring:
                verts.append(tuple(orb_dir((n + (p - n) * inset).normalized(), R_WEB - down)))
        for r in range(len(steps) - 1):
            faces += [(r * m + i, r * m + (i + 1) % m, (r + 1) * m + (i + 1) % m, (r + 1) * m + i) for i in range(m)]
        # an open strip has no inside: close it below the floor so the kit can orient it
        low = len(verts)
        for p in ring:
            verts.append(tuple(orb_dir(p, R_FLOOR - 0.004)))
        last = (len(steps) - 1) * m
        faces += [(last + i, last + (i + 1) % m, low + (i + 1) % m, low + i) for i in range(m)]
        faces += [(low + i, low + (i + 1) % m, (i + 1) % m, i) for i in range(m)]
        add(body, (verts, faces), None, "nanit_wabe", keep=True)
        k_cell += 1
        kind = (k_cell * 7) % 5 if theta > 20 else -1
        if kind == 1 and t.lod < 2:                              # pearl lid
            size = 0.70 * (ring[0] - n).length * R_WEB
            m4 = K.axis_frame(orb_dir(n, R_WEB - t.pick(0.0052, 0.0036, 0)), Vector((n.x, n.y, n.z / EZ)))
            body.lathe(m4, [(0, -0.003), (size, -0.003), (size, 0.0005), (size * 0.86, 0.0030), (size * 0.5, 0.0048),
                            (0, 0.0056)], "nanit_schale", n=18)
        elif kind == 3 and t.lod < 2:                            # sleeping nanite
            m4 = K.axis_frame(orb_dir(n, R_FLOOR + 0.0030), Vector((n.x, n.y, n.z / EZ)))
            add(glow, geo_nanite(0.0075), m4, "glow_lime", keep=True)
    bm.free()
    if t.lod == 2:
        prof = [(0.0, R_FLOOR * EZ)] + [(R_FLOOR * math.sin(math.pi * i / 7), R_FLOOR * math.cos(math.pi * i / 7) * EZ)
                                        for i in range(1, 7)] + [(0.0, -R_FLOOR * EZ)]
        add(body, K.geo_lathe_z(prof, 12), Matrix.Translation(C), "nanit_wabe", keep=True)
        return
    rings = t.pick(18, 10, 6)
    prof = [(R_FLOOR * math.sin(math.pi * i / rings) if 0 < i < rings else 0.0, R_FLOOR * math.cos(math.pi * i / rings) * EZ)
            for i in range(rings + 1)]
    add(glow, K.geo_lathe_z(prof, t.pick(32, 18, 10)), Matrix.Translation(C), "glow_lime_tief", keep=True)


def mouth(t, body, crystal):
    """Queen crystal floating in the hive mouth, held by nothing but a hovering lens ring in three pieces."""
    add_facets(crystal, geo_crystal(0.0190, 0.0320, 0.0200, 6), K.trs(tuple(CRYSTAL), (0, 0, 30)), "glow_lime",
               "glow_lime_tief")
    for i in range(3):
        mid = 90 + 120 * i

        def surf(u, v, mid=mid):
            a = math.radians(mid - 52 + 104 * u)
            w = (v - 0.5) * 0.0230 * (0.50 + 0.50 * math.sin(math.pi * u))
            d = Vector((math.cos(a), math.sin(a), 0))
            return C + d * (0.0390 - 0.55 * w) + Vector((0, 0, 0.0850 + w)), d + Vector((0, 0, 0.55))
        pillow(body, surf, 0.0095, t.pick(10, 6, 3), t.pick(2, 1, 1), "nanit_schale", rim=(0.10, 0.36),
               steps=t.pick(3, 1, 1), keep=True)


# ------------------------------------------------------------------ neck, carapace and grip
# centre line from the hive to the butt: the bend sits behind and above the fist, the grip runs through the origin
GRIP_LINE = [(0.0, 0.096, 0.0230), (0.0, 0.082, 0.0190), (0.0, 0.050, 0.0085), (0.0, 0.020, 0.0020), (0.0, 0.0, -0.0010),
             (0.0, -0.030, -0.0045), (0.0, -0.056, -0.0050), (0.0, -0.072, -0.0020)]
GRIP_SIZE = [(0.012, 0.014), (0.0225, 0.0270), (0.0245, 0.0300), (0.0235, 0.0280), (0.0245, 0.0295), (0.0235, 0.0285),
             (0.0240, 0.0300), (0.0200, 0.0250)]


def neck(t, body, lade):
    """Charge lenses between floating vertebrae: every vertebra is a thick pearl ring that rises into a dorsal scale."""
    path = [Vector((0, 0.1140, 0.1130)), Vector(LADE[0]), Vector((0, 0.1140, 0.0750)), Vector(LADE[1]),
            Vector((0, 0.1150, 0.0440)), Vector(LADE[2])]
    for i, (at, r) in enumerate(((path[0], 0.0300), (path[2], 0.0275), (path[4], 0.0255))):
        for s in (-1, 1):                                        # two half shells with a slit above and below
            def surf(u, v, at=at, r=r, s=s, i=i):
                a = math.radians(-84 + 168 * u)
                d = Vector((s * math.cos(a), math.sin(a) * 1.04, 0))
                w = (v - 0.5) * (0.0150 + 0.0070 * (0.5 + 0.5 * math.sin(a)))
                back = -0.0060 * math.sin(a)                     # leans back at the top like a gill
                return at + d * (r + 0.0035 * (0.5 - v)) + Vector((0, 0, w + back)), d + Vector((0, 0, -0.12))
            pillow(body, surf, 0.0095, t.pick(10, 6, 3), t.pick(2, 1, 1), "nanit_schale", rim=(0.07, 0.34),
                   steps=t.pick(3, 1, 1), keep=True)
        # dorsal scale over the slit, larger towards the hive
        top = at + Vector((0, r + 0.0035, -0.004))
        size = (1.15, 1.0, 0.85)[i]

        def fin(u, v, top=top, size=size):
            x = (v - 0.5) * 0.0300 * size * math.sin(math.pi * (0.20 + 0.72 * u)) ** 0.7
            z = 0.016 - 0.044 * u
            y = 0.0025 + 0.020 * u ** 1.5
            return top + Vector((x, y * size - 14.0 * x * x, z * size)), Vector((x * 28, 1.0, 0.8 * u))
        pillow(body, fin, 0.0095, t.pick(6, 3, 1), t.pick(4, 2, 1), "nanit_schale", rim=(0.12, 0.24), steps=t.pick(3, 1, 1),
               keep=t.lod < 2)
    for part, at, r in zip(lade, LADE, (0.0245, 0.0228, 0.0212)):
        m = Matrix.Translation(Vector(at))
        prof = t.pick([(0, -0.0062), (r * 0.45, -0.0054), (r * 0.82, -0.0028), (r, 0.0), (r * 0.82, 0.0028),
                       (r * 0.45, 0.0054), (0, 0.0062)], [(0, -0.006), (r * 0.8, -0.003), (r, 0.0), (r * 0.8, 0.003), (0, 0.006)],
                      [(0, -0.006), (r, 0.0), (0, 0.006)])
        add(part, K.geo_lathe_z(prof, t.pick(28, 16, 8)), m, "glow_lime", keep=True)


def grip(t, body):
    n = t.pick(30, 16, 7)
    line, size = spline(GRIP_LINE, n), spline(GRIP_SIZE, n)
    sides = t.pick(20, 12, 8)
    rings = []
    for i in range(n + 1):
        u = i / n
        tan = (line[min(i + 1, n)] - line[max(i - 1, 0)]).normalized()
        fwd = Vector((1, 0, 0)).cross(tan).normalized()
        if fwd.z < 0:
            fwd.negate()
        hw, hd = size[i]
        # three soft finger swells on the front
        swell = 0.0032 * (0.5 - 0.5 * math.cos(2 * math.pi * (u - 0.26) / 0.19)) if 0.26 <= u <= 0.83 and t.lod < 2 else 0.0
        ring = []
        for k in range(sides):
            a = 2 * math.pi * k / sides
            c, s = math.cos(a), math.sin(a)
            e = 2 / 2.3
            ring.append(line[i] + Vector((hw * math.copysign(abs(c) ** e, c), 0, 0))
                        + fwd * (hd * math.copysign(abs(s) ** e, s) + swell * max(0.0, s) ** 1.2))
        rings.append(ring)
    verts = [tuple(p) for r in rings for p in r]
    faces = [(i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides, (i + 1) * sides + k)
             for i in range(n) for k in range(sides)]
    faces += [tuple(reversed(range(sides))), tuple(range(n * sides, (n + 1) * sides))]
    add(body, (verts, faces), None, "nanit_griff", keep=True)

    # hovering back shell along the grip, runs from the carapace to the butt
    def back(u, v):
        x = u * n * 0.70 + 0.27 * n
        i = min(int(x), n - 1)
        f = x - i
        p = line[i].lerp(line[i + 1], f)
        hw, hd = size[i].lerp(size[i + 1], f)
        tan = (line[i + 1] - line[i]).normalized()
        fwd = Vector((1, 0, 0)).cross(tan).normalized()
        if fwd.z < 0:
            fwd.negate()
        a = math.radians(66) * (2 * v - 1) * (0.62 + 0.38 * math.sin(math.pi * (0.10 + 0.72 * (1 - u))))
        d = Vector((math.sin(a), 0, 0)) * (hw + 0.0066) - fwd * (math.cos(a) * (hd + 0.0060))
        return p + d, Vector((math.sin(a) / hw, 0, 0)) - fwd * (math.cos(a) / hd)
    pillow(body, back, 0.0070, t.pick(14, 6, 3), t.pick(8, 5, 2), "nanit_schale", rim=(0.06, 0.14), steps=t.pick(3, 1, 1),
           keep=True)

    # carapace over the bend: a beetle back that closes the row of vertebrae
    def cap(u, v):
        s = 2 * v - 1
        th = math.radians(2 + 150 * u)                            # from the front over the top down the back
        half = math.radians(84) * (0.78 + 0.22 * math.sin(math.pi * min(1.0, u * 1.25))) * (1 - 0.62 * u ** 2.6)
        ph = s * half
        c = Vector((0, 0.0840, 0.0130))
        d = Vector((math.sin(ph), math.cos(ph) * math.sin(th), math.cos(ph) * math.cos(th)))
        lean = 0.012 * u * u
        return c + Vector((d.x * 0.0350, d.y * 0.0420, d.z * 0.0380 - lean)), Vector((d.x / 0.035, d.y / 0.042, d.z / 0.038))
    pillow(body, cap, 0.0095, t.pick(12, 7, 3), t.pick(10, 6, 3), "nanit_schale", rim=(0.08, 0.09), steps=t.pick(3, 2, 1),
           relief=lambda u, v: 0.0045 * math.exp(-((v - 0.5) / 0.06) ** 2) * math.sin(math.pi * u), keep=True)
    # touch lens under the index finger
    add(body, K.geo_lathe_z([(0, -0.003), (0.0085, -0.001), (0.0070, 0.0022), (0, 0.0036)], t.pick(18, 10, 6)),
        frame_from((0, 0.0560, 0.0405), (1, 0, 0), (0, 1.0, 0.30), (0, -0.30, 1.0)) @ Matrix.Diagonal((0.8, 1.35, 1, 1)),
        "glow_lime", keep=t.lod < 2)
    # butt drop, floating below the grip
    m = Matrix.Translation(line[-1] + Vector((0, -0.0035, -0.0010))) @ K.trs((0, 0, 0), (90, 0, 0), (0.82, 1.05, 1.0))
    body.lathe(m, [(0, 0.0005), (0.0190, 0.0010), (0.0245, 0.0045), (0.0245, 0.0085), (0.0190, 0.0140), (0.0090, 0.0175),
                   (0, 0.0182)], "nanit_schale", n=24)


# ------------------------------------------------------------------ orbits and swarm
def orbit_basis(n):
    e1 = n.cross(Vector((1, 0, 0))).normalized()
    return e1, n.cross(e1)


def comet(t, part, n, r, deg, size, tail, sense, tube):
    """A nanite on its orbit, flying in the direction of the spin, with a thin tail behind it."""
    e1, e2 = orbit_basis(n)

    def on(a):
        return C + (e1 * math.cos(a) + e2 * math.sin(a)) * r
    a0 = math.radians(deg)
    fly = (e2 * math.cos(a0) - e1 * math.sin(a0)) * sense
    side = (on(a0) - C).normalized()
    add(part, geo_nanite(size), frame_from(on(a0), side, fly.cross(side), fly), "glow_lime", keep=True)
    k = t.pick(max(6, int(tail / 5)), max(4, int(tail / 9)), max(3, int(tail / 20)))
    pts = [on(a0 - sense * math.radians(4 + (tail - 4) * i / k)) for i in range(k + 1)]
    add(part, geo_tube(pts, [tube * (1 - i / k) ** 0.7 for i in range(k)] + [0.0], t.pick(6, 5, 3), normal=n), None,
        "glow_lime_tief", keep=True)


def swarm(t, part):
    """The released cloud, modelled hidden inside the core (scaled and pushed out by the rig)."""
    rnd = random.Random(10)
    for i in range(26):
        while True:
            d = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1)))
            if d.length <= 1:
                break
        size, turn = rnd.uniform(0.0036, 0.0062), (rnd.uniform(-30, 30), rnd.uniform(-30, 30), rnd.uniform(0, 90))
        if t.lod == 2 and i % 2:
            continue
        add(part, geo_nanite(size), K.trs(tuple(C + Vector((d.x * 0.031, d.y * 0.031, d.z * 0.040))), turn), "glow_lime",
            keep=True)


# ------------------------------------------------------------------ assembly
def shape(t):
    body = t.part("Gehaeuse")
    lade = [t.part(f"Lade_{i + 1}", at) for i, at in enumerate(LADE)]
    core = t.part("Kern_Glow", tuple(C))
    honeycomb(t, body, core)
    mouth(t, body, t.part("Kristall_Front", tuple(CRYSTAL)))
    neck(t, body, lade)
    grip(t, body)
    for name, phi, front in SEGMENTS:
        shell(t, t.part(name, PIVOTS[name]), phi, front)
    big = t.part("Bahn_Gross", tuple(C))
    for deg in (18, 108, 198, 288):
        comet(t, big, ORBIT_N, ORBIT_R, deg, 0.0125, 74, 1, 0.0024)
    for (name, n, r), sense in zip(SMALL_ORBITS, (-1, 1)):
        part = t.part(name, tuple(C))
        for deg in (40, 220):
            comet(t, part, n, r, deg, 0.0066, 48, sense, 0.0014)
    swarm(t, t.part("Schwarm", tuple(C)))


PEARL = ((0.93, 0.68, 0.88), 0.72), ((0.62, 0.86, 0.84), 0.55)


def build():
    t = K.Tool(NAME, CATEGORY, "Nanit-Schwarm v4: schwebender Bienenkorb aus fuenf Perlmuttschalen um eine leuchtende Wabe, "
                               "Ladelinsen zwischen Wirbeln, Naniten mit Schweif, Pivot = Griffmitte, +Z.")
    t.size = 0.4
    t.build_levels(shape)
    shimmer(t, {"nanit_schale": PEARL, "nanit_innen": (((0.62, 0.36, 0.66), 0.5), ((0.26, 0.40, 0.66), 0.5)),
                "nanit_wabe": (((0.30, 0.16, 0.42), 0.6), ((0.12, 0.20, 0.38), 0.6))})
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
