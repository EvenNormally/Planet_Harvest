"""f07 leviathan (AlienVehicle_Leviathan): an armoured rock-swimming giant of alien make in the colours of the new vehicles.

Deep blue dorsal armour with bone ridges, petrol flanks, pearl belly, aubergine membranes between the segments, orange
bioluminescent stripes and photophores (the leviathan's accent colour, Docs/Art/ART_BIBLE.md). The head carries a round maw:
a bone lip with six jaw petals ("Kiefer0".."Kiefer5"), three counter-rotating tooth rings in the throat ("Ring", "Ring2",
"Ring3", the names the old model and VehicleBay's spinners use) and a glowing core ("Schlundkern"). Behind it two eyes with
lids, four gill plates per flank, two two-part pectoral fins, two barbels and two chin tendrils, the rider's saddle on a mound.
Six body segments ("Segment0".."Segment5", each the child of the one before) swim in a travelling wave, three of them carry
dorsal fins, the last one the horizontal tail fluke. Stage parts: Schlundkrone (1), Grossschlund with the halo Ring4 (2),
Schubflossen with Strudel_L / Strudel_R (3).

Unity space, metres, z = swimming direction. The old model's origin is kept: the body axis runs at y 9, the lowest points
(tendril tips) are about 4 m below the origin, as before. The game fits heavy vehicles into their spec box (VehicleBay.BuildHeavy:
SpawnFitted to 26 x 18 x 60 m, uniform scale, foot of the bounds on the vehicle origin); the model keeps the size and the
proportions of the old leviathan (31.57 x 26.8 x 63.0 m), so it is shown at about 0.69 of this size. The rider sits on top of
the bounds (HeavyVehicleDriver.PlaceRider): the saddle on the head mound is the highest part.
"""
import math

from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import fahrzeug_kit as V
from fahrzeug_kit import (K, X, Y, Z, Hull, Pen, add_faces, axis_frame, ball, bone_frame, circle, limb,  # noqa: F401
                          patch, sector, shell, smooth, trs, turned)

NAME = "AlienVehicle_Leviathan"
CATEGORY = "AlienTech"
DESCRIPTION = ("Leviathan: gepanzerter Felsschwimmer mit rundem Schlund (sechs Kieferblaetter, drei Zahnringe Ring/Ring2/Ring3, "
               "Schlundkern), Augen mit Lidern, Kiemenplatten, Brust- und Rueckenflossen, Barteln, Ranken, sechs schwimmenden "
               "Segmenten und Schwanzflosse. Pivot wie das alte Modell (Koerperachse y 9).")
SIZE = 65.0
# The old model (Tools/Blender/alien/models_alien_tech.py) measured 31.568 x 26.8 x 63.0 m.
OLD_SIZE = (31.57, 26.8, 63.0)
AO_REACH = 2.2
PARTS = ("Ring", "Ring2", "Ring3", "Schlundkern", "Segment0", "Segment1", "Segment2", "Segment3", "Segment4", "Segment5",
         "Schwanzflosse", "Kiefer0", "Kiefer3", "Flosse_L", "Flosse_R", "Steuerkugel", "Schlundkrone", "Grossschlund", "Ring4",
         "Schubflossen", "Strudel_L", "Strudel_R")
ANCHORS = ("Sitzpunkt", "Augpunkt", "Hand_L", "Hand_R", "Schlundpunkt", "Kamerapunkt")

K.PALETTE.update({
    "pearl": (V.hexc("#E7E3F0"), K.PAINTED),
    "pearl_shade": (V.hexc("#C6BFD8"), K.PAINTED),
    "bone": (V.hexc("#EBDDC2"), K.PAINTED),
    "membrane": (V.hexc("#7B62B3"), K.PAINTED),
    "abyss": (V.hexc("#22385A"), K.PAINTED),
    "abyss_light": (V.hexc("#30557A"), K.PAINTED),
    "glow_orange": (V.hexc("#FF8A2A"), K.CRYSTAL),
    "glow_gold": (V.hexc("#FFD27A"), K.CRYSTAL),
    "ember": (V.hexc("#E8823A"), K.CRYSTAL),
})


# ------------------------------------------------------------------ the kit's contract check for a heavy vehicle
# fahrzeug_kit.check() expects every "Ring*" to turn about y (hover vehicles, VehicleBay.Show). Heavy vehicles turn them about
# their local z (VehicleBay.AnimateHeavy), and the maw's rings face forward, so exactly this finding is dropped for this module.
def _install_check():
    base = V.check

    def check(r, mod):
        bad = base(r, mod)
        if getattr(mod, "NAME", None) != NAME:
            return bad
        return [b for b in bad if not (b.startswith("Ring") and b.endswith("turns this name about y"))]
    V.check = check


_install_check()


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


# ------------------------------------------------------------------ dimensions
AXIS_Y = 9.0
LIP_Z = 25.4                                             # where the outer hull meets the lip
THROAT_IN = 5.5                                          # throat radius at the lip
THROAT_END = 16.5                                        # bottom of the throat
HINGE_R, HINGE_Z = 6.30, 26.15                           # jaw petal hinges on the lip
RINGS = (("Ring", 23.6, 4.45, 0.38), ("Ring2", 21.2, 3.65, 0.32), ("Ring3", 19.0, 2.85, 0.27))
KERN_Z = 17.4
JOINTS = (4.0, -4.5, -12.0, -18.5, -24.0, -28.5)         # front ends of Segment0..5 (their pivots on the axis)
TAIL_END = -31.8
FLUKE_Z = -31.0
SEAT_POINT = Vector((0, 20.95, 11.30))
ORB = Vector((0, 21.10, 12.45))
GRIP = Vector((0.32, 21.32, 12.20))
MOUND = Vector((0, 18.50, 11.50))

BODY = Hull([                                            # z, top, waist, bottom, half width, exponents
    (26.0, 16.0, 9.0, 2.0, 7.0, 2.1, 2.1), (24.0, 17.2, 9.0, 1.0, 7.7, 2.1, 2.1), (20.0, 18.3, 8.9, 0.3, 9.0, 2.1, 2.1),
    (14.0, 18.8, 8.8, 0.0, 9.8, 2.1, 2.1), (8.0, 18.6, 8.8, 0.2, 9.9, 2.1, 2.1), (2.0, 18.0, 8.9, 0.6, 9.4, 2.1, 2.1),
    (-4.5, 17.0, 9.0, 1.2, 8.8, 2.1, 2.1), (-12.0, 15.8, 9.0, 2.2, 7.9, 2.1, 2.1), (-18.5, 14.4, 9.0, 3.4, 6.8, 2.1, 2.1),
    (-24.0, 13.0, 9.0, 4.7, 5.5, 2.1, 2.1), (-28.5, 11.8, 9.0, 6.0, 4.0, 2.1, 2.1), (TAIL_END, 10.9, 9.0, 7.1, 2.6, 2.1, 2.1)])


def seat_skins(part, verts, faces):
    """The skins of BODY seat their hidden rims in this drawn surface (Hull._seated), as they do in a Hull.core."""
    part.tool.__dict__.setdefault("hull_cores", {}).setdefault((id(BODY), part.tool.lod), []).append(
        BVHTree.FromPolygons([Vector(v) for v in verts], faces, all_triangles=False, epsilon=0.0))


def body_tube(part, stations, color, na=44, cap_rear=False):
    """Body tube through stations (z, offset) from rear to front. The rear end stays open where the next segment's collar
    slides in, so no cap face cuts through the collar when the body bends: a rear wall of LIP and an inner skin close the
    shell itself. With `cap_rear` the rear is a plain disc and the front rim ends inside the collar."""
    lod = part.tool.lod
    na = max(8, int(na * (1.0, 0.5, 0.3)[lod]))
    verts, faces = [], []

    def ring(z, off):
        for k in range(na):
            p = BODY.at(z, 360.0 * k / na, off)
            verts.append((p.x, p.y, z))

    def join(a, b):
        faces.extend((a * na + k, a * na + (k + 1) % na, b * na + (k + 1) % na, b * na + k) for k in range(na))
    for z, off in stations:
        ring(z, off if lod < 2 or off < COLLAR else off - 0.20)      # the coarsest skins sag that much
    for i in range(len(stations) - 1):
        join(i, i + 1)
    seat_skins(part, verts, list(faces))
    if cap_rear:
        faces.append(tuple(range(na))[::-1])
    else:
        n, (z, off) = len(stations), stations[0]
        if stations[-1][1] < COLLAR:                    # stay clear of the next collar before going down to the own one
            ring(z + 2.0, off - LIP)
        ring(z, off - LIP)
        count = len(verts) // na
        for i in range(n, count):
            join(i - 1, i)
        join(count - 1, 0)
    V.add_open(part, verts, faces, color, 0, BODY.normal((stations[0][0] + stations[1][0]) / 2, 360.0 * 0.5 / na))


def stations(z0, z1, n, off=-0.03, shoulder=False):
    """Even stations from z0 to z1; with `shoulder` the front end rounds in and ends below the collar's surface."""
    if shoulder:
        z1 -= SHOULDER
    out = [(z0 + (z1 - z0) * i / n, off) for i in range(n + 1)]
    if shoulder:
        out += [(z1 + 0.12, off - 0.05), (z1 + 0.22, off - 0.20), (z1 + 0.28, COLLAR - 0.15)]
    return out


LIP = 0.14                # wall thickness of the body tube at its open rear end
SHOULDER = 1.7            # the segment's shell starts this far behind its joint
COLLAR = -0.55            # the collar (offset to the hull) that slides inside the part before
SKIRT = 0.64              # offset of the flared rim over each joint


def throat(z):
    t = min(max((z - THROAT_END) / (LIP_Z - THROAT_END), 0.0), 1.0)
    return 1.9 + (THROAT_IN - 1.9) * t ** 0.65


def top(z):
    return BODY.at(z, 90).y


# ------------------------------------------------------------------ helpers
def crystal(part, base, axis, r, h, color, sides=6, lv=1, tip=None, twist=0.0):
    """Hexagonal crystal standing on `base` along `axis`."""
    if part.tool.lod > lv:
        return
    m = axis_frame(base, axis)
    sides = sides if part.tool.lod == 0 else min(sides, 5)
    rows = [(r * 0.62, -h * 0.05), (r, h * 0.16), (r * 0.9, h * 0.70)]
    verts = [(0, 0, -h * 0.12)]
    for rr, z in rows:
        verts += [(rr * math.cos(2 * math.pi * (k + 0.5) / sides + twist), rr * math.sin(2 * math.pi * (k + 0.5) / sides + twist), z) for k in range(sides)]
    verts.append((0, 0, h))
    faces, colors = [], []
    for k in range(sides):
        j = (k + 1) % sides
        faces.append((0, 1 + j, 1 + k))
        colors.append(color)
        for row in range(2):
            a, b = 1 + row * sides, 1 + (row + 1) * sides
            faces.append((a + k, a + j, b + j, b + k))
            colors.append(color)
        top_ = 1 + 3 * sides
        faces.append((1 + 2 * sides + k, 1 + 2 * sides + j, top_))
        colors.append(tip or color)
    add_faces(part, [tuple(m @ Vector(v)) for v in verts], faces, colors)


def horn(part, base, axis, r, h, color, n=10, lv=1, bend=None, foot=0.0):
    """Round tapering spike (bone tooth, dorsal spike); `bend` curves the tip towards that direction, `foot` runs the same
    cone on below its base, down to what it stands on."""
    if part.tool.lod > lv:
        return
    base, axis = Vector(base), Vector(axis).normalized()
    pts = []
    for k in range(6):
        t = k / 5
        p = base + axis * h * t
        if bend is not None:
            p = p + Vector(bend) * h * 0.25 * t * t
        pts.append(p)
    pts[0] = base - axis * foot
    n = n if part.tool.lod == 0 else 6
    verts, faces = [], []
    for k, p in enumerate(pts):
        rr = r * (1 - k / 5) ** 0.9 if k else r * (1 + (1 - 0.8 ** 0.9) * foot / (h / 5))
        nxt = pts[min(5, k + 1)] - pts[max(0, k - 1)]
        m = axis_frame(p, nxt)
        if k == 5:
            verts.append(tuple(p))
        else:
            verts += [tuple(m @ Vector((rr * math.cos(2 * math.pi * j / n), rr * math.sin(2 * math.pi * j / n), 0))) for j in range(n)]
    for k in range(4):
        faces += [(k * n + j, k * n + (j + 1) % n, (k + 1) * n + (j + 1) % n, (k + 1) * n + j) for j in range(n)]
    faces += [(4 * n + j, 4 * n + (j + 1) % n, 5 * n) for j in range(n)]
    faces.append(tuple(range(n))[::-1])
    add_faces(part, verts, faces, [color] * len(faces))


def blob(part, centre, axis, profile, color, n=24, scale=(1, 1), lv=2):
    """Turned body (radius, height) along `axis`, squashed across by `scale`."""
    if part.tool.lod > lv:
        return
    m = axis_frame(centre, axis) @ Matrix.Diagonal((scale[0], scale[1], 1, 1))
    part.add(turned(profile, part._n(n)), m, color, keep=True)


def numeric(fn):
    """Patch function from a point function: adds the normal by finite differences."""
    def f(u, v):
        e = 1e-3
        p = Vector(fn(u, v))
        du = Vector(fn(min(1, u + e), v)) - Vector(fn(max(0, u - e), v))
        dv = Vector(fn(u, min(1, v + e))) - Vector(fn(u, max(0, v - e)))
        n = du.cross(dv)
        return p, n if n.length > 1e-9 else Vector((0, 1, 0))
    return f


def line(part, pts, r, color="glow_orange", lv=1, steps=3, sides=6):
    """Round line along points (smoothed): veins, rims, rays."""
    if part.tool.lod > lv:
        return
    path = smooth([tuple(p) for p in pts], steps if part.tool.lod == 0 else 1)
    part.add(K.geo_sweep(path, circle(r, sides if part.tool.lod == 0 else 4)), None, color, keep=True)


def rim(part, fn, nu, r, color, v=1.0, lift=0.0, u0=0.0, u1=1.0, sides=6, lv=1):
    """Round bead along the line v of a patch fn(u, v). It has the patch's own pieces (`nu`, the same steps per level) and
    normals, with a corner of its section on the normal: so it never weaves in and out of the plate it edges."""
    lod = part.tool.lod
    if lod > lv:
        return
    n, sides = max(1, int(round(nu * (1, 0.5, 0.25)[lod]))), sides if lod == 0 else 4
    f = numeric(fn)
    rows = [f(u0 + (u1 - u0) * i / n, v) for i in range(n + 1)]
    rows = [(Vector(p) + q.normalized() * lift, q.normalized()) for p, q in rows]
    ends = [(rows[k][0] - rows[j][0]).normalized() * max(0.03, r * 0.4) for k, j in ((0, 1), (n, n - 1))]
    rows = [(rows[0][0] + ends[0], rows[0][1])] + rows[1:-1] + [(rows[n][0] + ends[1], rows[n][1])]      # caps stand proud
    verts, faces = [], []
    for i, (p, q) in enumerate(rows):
        t = sum(((rows[k + 1][0] - rows[k][0]).normalized() for k in (i - 1, i) if 0 <= k < n), Vector()).normalized()
        q = (q - t * q.dot(t)).normalized()
        b = t.cross(q)
        verts += [tuple(p + (q * math.cos(2 * math.pi * k / sides) + b * math.sin(2 * math.pi * k / sides)) * r) for k in range(sides)]
    for i in range(n):
        faces += [(i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides, (i + 1) * sides + k) for k in range(sides)]
    faces += [tuple(range(sides))[::-1], tuple(range(n * sides, (n + 1) * sides))]
    part.add((verts, faces), None, color, keep=True)


def chain_segment(part, a, b, ra, rb, color, band="bone", glow=None, n=16, lv=2):
    """One segment of a barbel or tendril: knuckle ball, tapered skin, a band, optional glowing band."""
    a, b = Vector(a), Vector(b)
    L = (b - a).length
    p = Pen(part)
    ball(part, a, ra * 1.08, "aubergine_dark", n, lv=1)
    if part.tool.lod == 2:                              # no knuckles there: a closed spindle, its points inside the neighbours
        p.lathe(a, b - a, [(0, -ra * 0.5), (ra, L * 0.06), (rb, L * 0.95), (0, L + rb * 0.4)], color, n, lv=lv)
        return
    p.lathe(a, b - a, [(ra * 0.9, 0.0), (ra, L * 0.2), ((ra + rb) / 2 * 1.02, L * 0.6), (rb * 0.92, L - rb * 0.5), (rb * 0.5, L)], color, n, lv=lv)
    mid = (ra + rb) / 2
    p.band(a, b - a, min(ra, mid * 1.02) * 0.93, ra * 1.12, L * 0.25, L * 0.25 + L * 0.06, band, n, lv=1)
    if glow:                                            # its foot reaches the skin at the thinner end of the band
        p.band(a, b - a, (mid * 1.02 + (rb - mid * 1.02) * 0.2) * 0.93, mid * 1.10, L * 0.62, L * 0.62 + L * 0.05, glow, n, lv=0)


# ------------------------------------------------------------------ head: maw cup, lip, throat
def maw_cup(r, b):
    """Closed head front: outer hull from z 8 to the lip, a round bone lip, the throat back to its glowing bottom."""
    lod = r.lod
    na = (72, 44, 28)[lod]
    rows = []                                                       # (points, colour of the band to the next row)
    zs = [8.0 + (LIP_Z - 8.0) * i / (14, 8, 5)[lod] for i in range((14, 8, 5)[lod] + 1)]
    for z in zs:
        rows.append(([BODY.at(z, 360 * k / na, -0.02) for k in range(na)], "aubergine_dark"))
    rows[-1] = (rows[-1][0], "bone")
    outer = rows[-1][0]
    inner = [Vector((THROAT_IN * math.cos(2 * math.pi * k / na), AXIS_Y + THROAT_IN * math.sin(2 * math.pi * k / na), LIP_Z)) for k in range(na)]
    steps = (6, 4, 2)[lod]
    for i in range(1, steps):
        t = i / steps
        bulge = 1.05 * math.sin(math.pi * t) ** 0.8
        rows.append(([o.lerp(q, t) + Vector((0, 0, bulge)) for o, q in zip(outer, inner)], "bone" if t < 0.75 else "pearl"))
    zt = [LIP_Z - (LIP_Z - THROAT_END) * i / (12, 7, 4)[lod] for i in range((12, 7, 4)[lod] + 1)]
    for i, z in enumerate(zt):
        rr = throat(z)
        glow = i % 3 == 2 and lod < 2
        rows.append(([Vector((rr * math.cos(2 * math.pi * k / na), AXIS_Y + rr * math.sin(2 * math.pi * k / na), z)) for k in range(na)],
                     "glow_orange" if glow else "membrane" if i < 2 else "aubergine_dark"))
    verts, faces, colors = [], [], []
    for pts, _ in rows:
        verts += [tuple(p) for p in pts]
    for i in range(len(rows) - 1):
        for k in range(na):
            j = (k + 1) % na
            faces.append((i * na + k, i * na + j, (i + 1) * na + j, (i + 1) * na + k))
            colors.append(rows[i][1])
    seat_skins(b, verts, faces[:(len(zs) - 1) * na])
    last = (len(rows) - 1) * na
    verts.append((0, AXIS_Y, THROAT_END - 0.4))
    for k in range(na):
        faces.append((last + k, last + (k + 1) % na, len(verts) - 1))
        colors.append("glow_orange")
    faces.append(tuple(range(na))[::-1])
    colors.append("aubergine_dark")
    add_faces(b, verts, faces, colors)
    # radial ribs in the throat between the rings
    if lod < 2:
        for k in range(16 if lod == 0 else 8):
            a = 2 * math.pi * (k + 0.5) / (16 if lod == 0 else 8)
            pts = []
            for z in (LIP_Z - 0.3, 22.4, 20.1, THROAT_END + 0.8):
                rr = throat(z) - 0.12
                pts.append(Vector((rr * math.cos(a), AXIS_Y + rr * math.sin(a), z)))
            line(b, pts, 0.16, "bone", lv=1, sides=6)
    # petal hinge knuckles on the lip
    for k in range(6):
        p0 = math.radians(90 - 60 * k)
        n = Vector((math.cos(p0), math.sin(p0), 0))
        t = Vector((0, 0, 1)).cross(n)
        h = Vector((0, AXIS_Y, HINGE_Z + 0.12)) + n * HINGE_R        # stands clear out of the round lip
        Pen(b).tube(h - t * 1.0, h + t * 1.0, 0.34, "aubergine_dark", 18, lv=1)
        for e in (-1, 1):
            Pen(b).tube(h + t * e * 1.0 - n * 0.08, h + t * e * 1.45 - n * 0.17, 0.42, "bone", 18, lv=1)      # along the round lip


def head_armour(r, b):
    S = BODY.skin
    # crown shield and cheek plates
    S(b, 13.0, 24.0, 34, 146, "abyss", 0.40, 0.10, corner=1.0, bevel=0.10, mirror=False, res=0.9)
    S(b, 4.6, 12.6, 40, 140, "abyss", 0.40, 0.10, corner=1.0, bevel=0.10, mirror=False, res=0.9)
    S(b, 4.45, 23.86, 86, 94, "bone", 0.62, 0.10, corner=0.3, bevel=0.06, mirror=False, res=0.9)
    S(b, 13.0, 24.0, 13, 17, "bone", 0.46, 0.10, corner=0.6, bevel=0.06, res=0.9)
    for z0, z1 in ((13.0, 16.5), (16.9, 20.4), (20.8, 24.0)):
        S(b, z0, z1, -26, 11, "petrol_dark", 0.38, 0.10, corner=1.0, bevel=0.10, slant=(0.9, 0.9), res=0.9)
    for z0, z1 in ((4.6, 8.4), (8.8, 12.6)):
        S(b, z0, z1, 28, 36, "petrol_dark", 0.38, 0.10, corner=0.8, bevel=0.08, res=0.9)
    S(b, 4.6, 24.0, -150, -30, "pearl", 0.36, 0.10, corner=1.2, bevel=0.10, mirror=False, res=1.0)
    S(b, 4.6, 24.0, -30, -26, "pearl_shade", 0.34, 0.10, corner=0.4, bevel=0.06, res=1.0)
    # gill slits under the plates (glowing), the lateral line, chevron stripes on the crown
    for j in range(4):
        z = 11.0 - 1.65 * j
        S(b, z - 1.15, z - 0.75, 0, 22, "glow_orange", 0.18, 0.10, corner=0.18, bevel=0.0, res=0.8, lv=1)
    S(b, 4.8, 12.5, 37, 39, "glow_orange", 0.43, 0.10, corner=0.2, bevel=0.0, res=0.9, lv=1)
    for z in (15.0, 17.4, 19.8, 22.2):
        S(b, z, z + 0.42, 46, 80, "glow_orange", 0.44 if r.lod == 0 else 0.50, 0.10, corner=0.18, bevel=0.0, slant=(1.4, 1.4), res=0.9, lv=1)
    # photophores along the lower flank
    for k in range(9 if r.lod == 0 else 5 if r.lod == 1 else 0):
        z = 23.0 - k * (17.5 / (8 if r.lod == 0 else 4))
        a = 24.0 if 16.0 < z < 17.0 or 9.5 < z < 10.5 else 22.0                       # clear of the ends of the fin root
        for s in (-1, 1):
            f = Pen(b, BODY.frame(z, -a if s > 0 else 180 + a, 0.30))
            f.lathe((0, 0, 0), Z, [(0.34, -0.55), (0.34, 0.08), (0.24, 0.16), (0, 0.18)], "glow_orange", 14, lv=1)
            f.ring((0, 0, 0), Z, 0.32, 0.46, -0.05, 0.10, "bone", 16, lv=0)
    # brow ridges over the eyes, bone spikes on the crown ridge
    for s in (-1, 1):
        pts = [BODY.at(z, (a if s > 0 else 180 - a), 0.55) for z, a in ((17.2, 37), (18.4, 44), (19.7, 46.5), (21.0, 44), (22.2, 37))]
        line(b, pts, 0.32, "bone", lv=2, sides=8)
    for z in (6.0, 8.0, 15.0, 17.5, 20.0, 22.3):
        if 8.5 < z < 14.5:
            continue
        horn(b, BODY.at(z, 90, 0.58), (0, 1, -0.45), 0.42, 1.5 - 0.15 * abs(z - 18) / 4, "bone", 10, lv=1)


def eyes(r, b):
    for s in (-1, 1):
        f = Pen(b, eye_frame(s))
        f.tube((0, 0, -0.80), (0, 0, 0.30), 1.55, "aubergine_dark", 32, open=1, lv=2)
        f.ring((0, 0, 0.0), Z, 1.30, 1.75, 0.20, 0.55, "bone", 36, 0.06, lv=1)
        f.lathe((0, 0, 0.20), Z, [(1.32, 0.0), (1.26, 0.45), (0.95, 0.88), (0.5, 1.08), (0, 1.14)], "glow_gold", 32, lv=2)
        f.ring((0, 0, 0.62), Z, 1.05, 1.18, 0.0, 0.10, "glow_orange", 32, lv=1)
        f.box((0, 0, 1.10), (0.22, 1.50, 0.12), "graphite_dark", bevel=0.04, lv=1)
        f.lathe((0.42, 0.38, 1.0), Z, [(0.20, 0.0), (0, 0.32)], "glow_gold", 12, lv=0)


MIRROR_X = Matrix.Diagonal((-1, 1, 1, 1))


def eye_frame(s):
    """Frame of the right eye (u forward, v up round the section, w out); the left one is its mirror image."""
    m = BODY.frame(19.6, 30, 0.10)
    return m if s > 0 else MIRROR_X @ m


def lid(r, g, s):
    """Eyelid: a shell over the upper half of the eye, rests open (folded up)."""
    m = eye_frame(s)
    rr = 1.95

    def fn(u, v):
        # shell of a sphere round the lid pivot: u across, v from the upper edge (under the brow) down to the lid edge
        a = math.radians(-62 + 124 * u)
        e = math.radians(98 - 50 * v if r.lod < 2 else 108 - 60 * v)       # the coarse shell still reaches the brow plate
        p = Vector((rr * math.cos(e) * math.sin(a) * 1.05, 0.25 + rr * math.sin(e), 0.30 + rr * math.cos(e) * math.cos(a)))
        return m @ p
    patch(g, numeric(fn), 12, 6, 0.16, "abyss_light")
    if r.lod < 2:
        rim(g, fn, 12, 0.10, "bone")


def lid_axis(s):
    """+ turns the lid from up (v) towards out (w): closes it over the eye on both sides."""
    m = eye_frame(s).to_3x3()
    return tuple((m @ Vector((0, 1, 0))).cross(m @ Vector((0, 0, 1))).normalized())


def lid_pivot(s):
    return eye_frame(s) @ Vector((0, 0.25, 0.30))


def saddle(r, b):
    """Mound on the head with a bone railing, the saddle on top."""
    blob(b, MOUND, Y, [(0, -0.6), (3.40, -0.6), (3.30, 0.3), (2.90, 1.10), (2.10, 1.70), (1.20, 1.95), (0, 2.00)], "pearl", 40, lv=2)
    p = Pen(b)
    p.lathe(MOUND, Y, [(3.10, 0.12), (3.36, 0.21), (3.36, 0.46), (3.05, 0.62)], "glow_orange", 40, lv=1)
    # raised ring with an inner wall down into the mound, which falls away below it
    p.lathe(MOUND, Y, [(2.20, 1.50), (2.55, 1.553), (2.55, 1.747), (2.28, 1.75), (2.28, 1.38)], "abyss", 36, lv=1)
    for k in range(8):
        a = math.radians(22.5 + 45 * k)
        c, sn = math.sin(a), math.cos(a)
        q = MOUND + Vector((c * 2.85, 1.15, sn * 2.85))
        horn(b, q, Vector((c * 0.5, 1, sn * 0.5)), 0.16, 0.65, "bone", 8, lv=1)
    # seat pedestal and the seat (human size)
    c = SEAT_POINT
    p.lathe(Vector((0, MOUND.y + 1.85, c.z)), Y, [(0.62, 0.0), (0.56, 0.20), (0.40, 0.30), (0.30, 0.40), (0, 0.40)], "abyss", 24, lv=2)
    p.box(c + Vector((0, -0.12, 0)), (0.52, 0.18, 0.66), "aubergine_dark", bevel=0.06, lv=2)
    for i in range(4):
        p.box(c + Vector((0, -0.01, -0.24 + i * 0.16)), (0.46, 0.06, 0.14), "aubergine", bevel=0.025, lv=1)
    p.bar([c + Vector((-0.22, 0.02, -0.34)), c + Vector((-0.22, 0.45, -0.46)), c + Vector((0, 0.80, -0.52)), c + Vector((0.22, 0.45, -0.46)),
           c + Vector((0.22, 0.02, -0.34))], 0.05, "bone", 0.10, 8, lv=1)
    crystal(b, c + Vector((0, 0.80, -0.54)), (0, 1, -0.3), 0.06, 0.16, "glow_orange", 5, 1, "glow_gold")
    for e in (-1, 1):
        p.box(c + Vector((e * 0.40, -0.40, 0.40)), (0.18, 0.06, 0.32), "graphite", bevel=0.02, lv=1)


def orb(r, g):
    """Steering orb on a bone stalk in front of the saddle, with two horn grips."""
    p = Pen(g)
    base = Vector((0, MOUND.y + 1.82, ORB.z))
    p.tube(base, ORB - Vector((0, 0.12, 0)), 0.07, "bone", 14, lv=2)
    p.lathe(ORB, Y, [(0, -0.20), (0.16, -0.16), (0.20, 0.0), (0.16, 0.14), (0, 0.18)], "glow_orange", 20, lv=2)
    p.ring(ORB, Y, 0.20, 0.25, -0.03, 0.03, "bone", 22, lv=1)
    for s in (-1, 1):
        g0 = mir(GRIP, s)
        p.bar([ORB + Vector((s * 0.18, -0.06, 0)), ORB + Vector((s * 0.30, 0.02, -0.10)), g0], 0.035, "bone", 0.05, 6, lv=1)
        p.lathe(g0, (s, 0, 0), [(0, -0.05), (0.028, -0.05), (0.034, -0.03), (0.034, 0.08), (0.02, 0.10), (0, 0.10)], "rubber", 12, lv=1)


# ------------------------------------------------------------------ maw parts
def tooth_ring(r, g, z, rc, tube, k):
    c = Vector((0, AXIS_Y, z))
    col = ("abyss", "bone", "abyss")[k]
    shell(g, c, Z, [(rc - tube * 0.85, -tube * 0.55, "aubergine_dark"), (rc - tube * 0.25, -tube, col), (rc + tube * 0.7, -tube * 0.75, col),
                    (rc + tube, 0.0, col), (rc + tube * 0.7, tube * 0.75, "pearl_shade"), (rc - tube * 0.25, tube, "pearl_shade"),
                    (rc - tube * 0.85, tube * 0.55, "aubergine_dark")], 64)
    count = (14, 12, 10)[k]
    for j in range(count):
        a = 2 * math.pi * (j + 0.5 * (k % 2)) / count
        d = Vector((math.cos(a), math.sin(a), 0))
        crystal(g, c + d * (rc - tube * 0.6), -d + Vector((0, 0, 0.35 if k != 1 else -0.35)), 0.20 - 0.03 * k, 1.05 - 0.2 * k,
                "glow_orange" if j % 2 else "ember", 6, 1, "glow_gold", twist=a)
        if j % 2 == 0:
            sector(g, c, Z, [(rc + tube * 0.98, -tube * 0.35), (rc + tube * 1.06, -tube * 0.3), (rc + tube * 1.06, tube * 0.3), (rc + tube * 0.98, tube * 0.35)],
                   math.degrees(a) - 6, math.degrees(a) + 6, "glow_orange", 2, lv=1)


def kern(r, g):
    c = Vector((0, AXIS_Y, KERN_Z))
    Pen(g).lathe(c, Z, [(0, -0.80), (0.9, -0.66), (1.35, -0.2), (1.30, 0.35), (0.9, 0.85), (0, 1.05)], "glow_orange", 28, lv=2)
    Pen(g).lathe(c + Vector((0, 0, 0.8)), Z, [(0.45, 0.0), (0.25, 0.25), (0, 0.32)], "glow_gold", 18, lv=1)
    for k in range(7):
        a = 2 * math.pi * k / 7
        d = Vector((math.cos(a), math.sin(a), 0.9)).normalized()
        crystal(g, c + d * 0.9, d, 0.16, 0.85, "ember", 5, 1, "glow_gold", twist=a)


def petal_frame(k):
    p0 = math.radians(90 - 60 * k)
    n = Vector((math.cos(p0), math.sin(p0), 0))
    t = Vector((0, 0, 1)).cross(n)
    return n, t, Vector((0, AXIS_Y, HINGE_Z)) + n * HINGE_R


def petal(r, g, k):
    """Jaw petal hinged on the lip, half closed at rest: armoured outside, teeth along its edge, glowing vein."""
    p0 = 90 - 60 * k

    def fn(u, v):
        span = 23.0 - 9.0 * v
        a = math.radians(p0 + (u - 0.5) * 2 * span)
        rad = HINGE_R + 0.10 - 2.3 * v ** 1.1
        cup = 0.55 * (1 - (2 * u - 1) ** 2) * math.sin(math.pi * min(1.0, v * 1.1))
        z = HINGE_Z + 0.25 + 3.9 * v
        return Vector((rad * math.cos(a), AXIS_Y + rad * math.sin(a), z)) + Vector((math.cos(a), math.sin(a), 0)) * cup
    patch(g, numeric(fn), 12, 8, 0.36, "abyss")
    n, t, h = petal_frame(k)
    # armour scutes on the outside, bone rim with teeth along the tip edge
    for i, (u0, u1) in enumerate(((0.12, 0.46), (0.54, 0.88))):
        if r.lod > 1:
            break

        def sc(u, v, u0=u0, u1=u1):
            uu = u0 + (u1 - u0) * u
            vv = 0.08 + 0.62 * v
            return fn(uu, vv) + Vector((math.cos(math.radians(p0 + (uu - 0.5) * 2 * (23.0 - 9.0 * vv))), math.sin(math.radians(p0 + (uu - 0.5) * 2 * (23.0 - 9.0 * vv))), 0)) * 0.22
        patch(g, numeric(sc), 5, 5, 0.16, "abyss_light", lv=1)
    rim(g, fn, 12, 0.22, "bone", sides=8, lv=2)
    for j in range(5):
        q = Vector(fn(0.1 + 0.2 * j, 0.98))
        inward = Vector((0, AXIS_Y, q.z)) - Vector((q.x, q.y, q.z))
        inward.z = 0
        axis = inward.normalized() * 0.7 + Vector((0, 0, 0.7))
        flat = axis_frame(q, axis).to_3x3().inverted() @ numeric(fn)(0.1 + 0.2 * j, 0.98)[1]       # an edge of the tooth, not a face, looks along the plate's normal
        crystal(g, q, axis, 0.17, 0.80 if j % 2 == 0 else 0.6, "bone", 6, 1, twist=math.atan2(flat.y, flat.x) - math.pi / 6)
    line(g, [Vector(fn(0.5, v)) + (Vector(fn(0.5, v)) - Vector((0, AXIS_Y, Vector(fn(0.5, v)).z))).normalized() * (0.20 if r.lod == 0 else 0.24) for v in (0.08, 0.35, 0.65, 0.92)],
         0.14, "glow_orange", lv=1)


def petal_axis(k):
    n, t, h = petal_frame(k)
    return tuple(t.normalized())


# ------------------------------------------------------------------ gills, fins, barbels, tendrils
GILL_A = (-3.0, 25.0)


def gill_geo(s, j):
    zf = 11.4 - 1.65 * j

    def fn(u, v):
        a = GILL_A[0] + (GILL_A[1] - GILL_A[0]) * u
        z = zf - 2.5 * v
        off = 0.30 + 0.45 * v + 0.06 * math.sin(math.pi * u)
        if j == 3:                                      # the last plate rides over the skirt of the first joint
            w = min(max((v - 0.36) / 0.30, 0.0), 1.0)
            off += 0.34 * w * w * (3 - 2 * w)
        return BODY.at(z, a if s > 0 else 180 - a, off)
    return fn


def gill(r, g, s, j):
    fn = gill_geo(s, j)
    patch(g, numeric(fn), 8, 8, 0.20, "petrol_dark")
    if r.lod < 2:
        rim(g, fn, 8, 0.12, "bone")
        rim(g, fn, 8, 0.08, "glow_orange", v=0.62, lift=-0.11 * s, u0=0.1, u1=0.92)
        rim(g, fn, 8, 0.14, "bone", v=0.0)


def gill_axis(s, j):
    fn = gill_geo(s, j)
    d = (Vector(fn(1.0, 0.0)) - Vector(fn(0.0, 0.0))).normalized()   # along the hinge, upwards
    return tuple(-d if s > 0 else d)                                # + opens the rear edge outwards on both sides


def gill_pivot(s, j):
    fn = gill_geo(s, j)
    return Vector(fn(0.5, 0.0))


FIN_SPLIT = 0.55


def fin_point(s, u, v, side=0):
    """Pectoral fin surface: u span (0 root, 1 tip), v chord (0 leading, 1 trailing edge), side +-1 = upper / lower skin."""
    le = Vector((8.9 + 6.5 * u, 6.0 - 2.6 * u, 17.4 - 6.2 * u ** 1.1))
    te = Vector((8.9 + 6.5 * u, 6.0 - 2.6 * u, 8.6 - 0.8 * u - 1.0 * math.sin(math.pi * u)))
    if u > 0.85:                                     # round the tip
        w = (u - 0.85) / 0.15
        mid = (le + te) / 2
        le = le.lerp(mid, 0.55 * w * w)
        te = te.lerp(mid, 0.55 * w * w)
    p = le.lerp(te, v)
    th = (0.42 - 0.30 * u) * (math.sin(math.pi * min(1.0, v * 1.05)) ** 0.6 if v > 0 else 0.0)
    p.y += 0.35 * math.sin(math.pi * v) * (1 - u) + side * th / 2
    return Vector((p.x * s, p.y, p.z))


def fin(r, g, s, outer):
    u0, u1 = (FIN_SPLIT, 1.0) if outer else (0.0, FIN_SPLIT + 0.01)

    def fn(u, v):
        if outer:                                       # the root end lies inside the inner half, clear of its edges
            v = 0.5 + (v - 0.5) * (1 - 0.03 * max(0.0, 1 - 8 * u))
        return fin_point(s, u0 + (u1 - u0) * u, v)
    patch(g, numeric(fn), 8 if outer else 9, 12, 0.34 if not outer else 0.24, "petrol_dark" if not outer else "membrane")
    # bone rays fanning from the root, glowing trailing edge, pearl leading edge
    for v in (0.12, 0.38, 0.64, 0.88):
        line(g, [fin_point(s, u0 + (u1 - u0) * t, v, 1) + Vector((0, 0.06, 0)) for t in (0.0, 0.35, 0.7, 1.0)], 0.15 if not outer else 0.11, "bone", lv=1)
    line(g, [fin_point(s, u0 + (u1 - u0) * t, 0.0) for t in (0.0, 0.25, 0.5, 0.75, 1.0)], 0.22 if not outer else 0.16, "pearl", lv=2, sides=8)
    rim(g, fn, 8 if outer else 9, 0.095 if outer else 0.13, "glow_orange")
    if outer:
        line(g, [fin_point(s, 1.0 - 0.03, v) for v in (0.1, 0.5, 0.9)], 0.13, "glow_orange", lv=1)
    else:
        p = Pen(g)
        root = Vector((s * 9.2, 6.1, 13.0))
        p.lathe(root - Vector((s * 0.9, 0, 0)), (s, 0, 0), [(1.45, 0.0), (1.50, 0.40), (1.30, 0.85), (0.95, 1.15), (0, 1.15)], "aubergine", 24, lv=2)
        p.band(root - Vector((s * 0.9, 0, 0)), (s, 0, 0), 1.40, 1.54, 0.50, 0.65, "bone", 24, lv=1)


def fin_pivot(s, outer):
    return fin_point(s, FIN_SPLIT, 0.0) if outer else Vector((s * 9.2, 6.1, 13.0))


def fin_axis(s, outer):
    if outer:
        d = (fin_point(s, FIN_SPLIT, 1.0) - fin_point(s, FIN_SPLIT, 0.0)).normalized()     # leading -> trailing edge
    else:
        d = Vector((0, 0, -1))
    return tuple(-d if s > 0 else d)                       # + lifts the outer edge on both sides


BARBEL = [Vector((6.6, 6.2, 25.0)), Vector((8.6, 5.0, 23.9)), Vector((10.6, 3.9, 22.0)), Vector((12.0, 3.2, 19.4))]
TENDRIL = [Vector((2.6, 1.2, 20.5)), Vector((3.0, -0.4, 19.6)), Vector((3.3, -1.9, 18.2)), Vector((3.4, -2.9, 16.6)), Vector((3.2, -3.4, 14.9))]


def barbel(r, g, s, i):
    pts = [mir(p, s) for p in BARBEL]
    a = pts[i]
    b = pts[i + 1] if i + 1 < len(pts) else pts[i] + (pts[i] - pts[i - 1]).normalized() * 2.2 + Vector((s * 0.4, -0.3, -0.6))
    ra, rb = (0.48, 0.38, 0.29)[i], (0.38, 0.29, 0.14)[i]
    chain_segment(g, a, b, ra, rb, "abyss_light" if i < 2 else "membrane", glow="glow_orange")
    if i == 2:
        ball(g, b, 0.30, "glow_orange", 16, lv=2)
        crystal(g, b, b - a, 0.14, 0.55, "glow_gold", 5, 0)


def tendril(r, g, s, i):
    pts = [mir(p, s) for p in TENDRIL]
    a, b = pts[i], pts[i + 1]
    ra, rb = (0.44, 0.36, 0.28, 0.21)[i], (0.36, 0.28, 0.21, 0.10)[i]
    chain_segment(g, a, b, ra, rb, "membrane" if i % 2 == 0 else "aubergine", glow="glow_orange")
    if i == 3:
        ball(g, b, 0.26, "glow_orange", 16, lv=2)
    for e in (-1, 1):                       # suckers on the inner side
        q = a.lerp(b, 0.5) + Vector((-s * (ra + rb) / 2 * 0.9, 0, e * 0.12))
        Pen(g).lathe(q, (-s, 0, 0), [(0.11, -(ra + rb) * 0.3), (0.12, 0.05), (0.07, 0.08), (0, 0.08)], "pearl", 10, lv=0)


# ------------------------------------------------------------------ segments, dorsal fins, fluke
def body_segment(r, g, k):
    zf = JOINTS[k]
    zr = JOINTS[k + 1] if k + 1 < len(JOINTS) else TAIL_END
    last = k + 1 == len(JOINTS)
    nz = max(3, int((zf - zr) * (1.2, 0.6, 0.3)[r.lod]))
    body_tube(g, stations(zr, zf, nz, shoulder=True), "aubergine_dark", cap_rear=last)
    BODY.core(g, zf - SHOULDER - 0.4, zf + (1.6 if k < 4 else 0.9), COLLAR, "membrane", 4, 44)       # collar inside the part before (shorter in the thin tail)
    for z in (zf - 0.55, zf - 1.05):                                             # ribs on the collar
        BODY.core(g, z - 0.12, z + 0.12, COLLAR + 0.07, "aubergine", 1, 44) if r.lod < 2 else None
    S = BODY.skin
    a0 = zr + (0.25 if last else 0.9)
    a1 = zf - SHOULDER - 0.2
    S(g, a0, a1, 32, 148, "abyss", 0.40, 0.10, corner=0.9, bevel=0.10, mirror=False, res=0.9)
    S(g, a0 + (0.14 if last else -0.30), a1 - 0.14, 86, 94, "bone", 0.60, 0.10, corner=0.3, bevel=0.06, mirror=False, res=0.9)
    n = max(1, int(round((a1 - a0) / 3.4)))
    w = (a1 - a0 + 0.4) / n
    for i in range(n):
        z0, z1 = a0 + i * w, a0 + (i + 1) * w - 0.4
        S(g, z0, z1, 4, 28, "petrol_dark", 0.36, 0.10, corner=0.9, bevel=0.08, slant=(0.9, 0.9 if i < n - 1 else 0.45 if r.lod < 2 else 0.15), res=0.9)      # the front one ends on its own shoulder
    S(g, a0, a1, -32, -3, "pearl_shade", 0.34, 0.10, corner=0.8, bevel=0.08, res=1.0)
    S(g, a0, a1, -148, -32, "pearl", 0.34, 0.10, corner=1.0, bevel=0.08, mirror=False, res=1.1)
    S(g, a0 + 0.2, a1 - 0.2, 29.2, 30.8, "glow_orange", 0.42, 0.10, corner=0.2, bevel=0.0, res=0.9, lv=1)
    S(g, -30.5 if last else a0 + 0.2, a1 - 0.2, -1.8, -0.6, "glow_orange", 0.37, 0.10, corner=0.2, bevel=0.0, res=0.9, lv=1)
    # chevron stripes on the back
    L = a1 - a0
    for i in range(max(1, int(L / 2.6))):
        z = a1 - 1.2 - i * 2.6
        if z - 0.4 < a0 + 0.4:
            break
        S(g, z - 0.35, z, 44, 80, "glow_orange", 0.44 if r.lod == 0 else 0.50, 0.10, corner=0.15, bevel=0.0, slant=(1.1, 1.1), res=0.9, lv=1)
    # photophores
    for i in range(int(L / 1.8) if r.lod == 0 else int(L / 3.6) if r.lod == 1 else 0):
        z = a1 - 0.8 - i * (1.8 if r.lod == 0 else 3.6)
        for s in (-1, 1):
            f = Pen(g, BODY.frame(z, -16 if s > 0 else 196, 0.34))
            f.lathe((0, 0, 0), Z, [(0.26, -0.12), (0.26, 0.06), (0.18, 0.12), (0, 0.14)], "glow_orange", 12, lv=1)
            f.ring((0, 0, 0), Z, 0.25, 0.36, -0.04, 0.08, "bone", 14, lv=0)
    # skirt: flared rim over the joint behind this segment
    if not last:
        def fn(u, v):
            a = -130 + 260 * u
            z = zr + 0.75 - 1.5 * v
            off = SKIRT + 0.18 * v ** 1.5
            return BODY.at(z, a + 90, off)
        patch(g, numeric(fn), 36 if r.lod < 2 else 48, 3, 0.18, "abyss")
        rim(g, fn, 36, 0.13, "glow_orange")
        rim(g, fn, 36, 0.12, "bone", v=0.0)
    # dorsal spikes where no dorsal fin stands
    if k >= 3:
        mid = (zf + zr) / 2                 # the front spikes of 3 and 4 stand on the shoulder and the end of the bone ridge
        for z, foot in (({3: -20.60, 4: -25.90}.get(k, mid + 1.3), 0.7 if k < 5 else 0.0), (mid - 1.2, 0.0)):
            horn(g, BODY.at(z, 90, 0.58), (0, 1, -0.5), 0.36, 1.25 - 0.12 * (k - 3), "bone", 10, lv=1, foot=foot)


def segment_mid(k):
    zf = JOINTS[k]
    zr = JOINTS[k + 1] if k + 1 < len(JOINTS) else TAIL_END
    return (zf + zr) / 2


DORSAL = ((0, 3.7), (1, 3.9), (2, 3.4))


def dorsal_fin(r, g, k, height):
    zm = segment_mid(k) + 0.3
    y0 = top(zm) + 0.40
    half = (JOINTS[k] - (JOINTS[k + 1])) * 0.33
    poly = []
    for i in range(13):
        t = i / 12
        z = zm + half - 2 * half * t
        hgt = height * math.sin(math.pi * min(1.0, t * 1.15)) ** 0.7 * (1 - 0.25 * t)
        y = y0 + hgt
        poly.append((z - 0.9 * hgt / height, y))
    poly[12] = tuple(b + (b - a) * 0.45 for a, b in zip(poly[10], poly[11]))      # the rear edge runs on down into the foot
    del poly[11]
    poly = [(zm + half - 0.05, y0 - 1.15)] + poly + [(poly[-1][0] - 0.05, y0 - 1.15)]
    side = Pen(g, bone_frame((0, 0, 0), Z, Y, X))
    side.plate(poly, -0.16, 0.16, "membrane", 0.05, 1, lv=2)
    # bone rays and the glowing edge
    for t in (0.18, 0.40, 0.62, 0.82):
        z = zm + half - 2 * half * t
        hgt = height * math.sin(math.pi * min(1.0, t * 1.15)) ** 0.7 * (1 - 0.25 * t)
        line(g, [(0, y0 - 0.5, z), (0, y0 + hgt * 0.5, z - 0.45 * hgt / height), (0, y0 + hgt * 0.96, z - 0.86 * hgt / height)], 0.15, "bone", lv=1)
    edge = [(0, y, z) for z, y in poly[1:-1]]
    line(g, edge, 0.11 if r.lod == 0 else 0.135, "glow_orange", lv=1, steps=2)
    # the foot follows the slope of the back, its top stands clear above the bone ridge
    slope = (top(zm + half) - top(zm - half)) / (2 * half)
    foot = Pen(g, bone_frame((0, y0 + 0.08 - 0.11 * slope, zm - 0.11), (0, slope, 1), (0, 1, -slope), X))
    foot.box((0, -0.20, 0), (2 * half + 0.18, 0.80, 0.55), "abyss_light", bevel=0.10, lv=2)


def dorsal_pivot(k):
    zm = segment_mid(k) + 0.3
    return Vector((0, top(zm) + 0.40, zm))


def fluke(r, g):
    """Horizontal tail fluke: two swept lobes, bone rays, glowing trailing edge."""
    def edge_z(x):
        ax = abs(x)
        lead = FLUKE_Z + 0.6 - 3.0 * (ax / 11.6) ** 1.3
        trail = -35.4 - 1.6 * (ax / 11.6) ** 2 + 1.8 * math.exp(-((ax - 0.0) / 1.8) ** 2)
        return lead, trail

    def fn(u, v):
        x = -11.6 + 23.2 * u
        lead, trail = edge_z(x)
        if abs(x) > 10.4:
            w = (abs(x) - 10.4) / 1.2
            m = (lead + trail) / 2
            lead, trail = lead + (m - lead) * 0.6 * w * w, trail + (m - trail) * 0.6 * w * w
        z = lead + (trail - lead) * v
        y = AXIS_Y + 0.25 * math.sin(math.pi * v) + 0.9 * (abs(x) / 11.6) ** 1.6
        return Vector((x, y, z))
    patch(g, numeric(fn), 28, 8, 0.45, "abyss")
    line(g, [fn(u / 24, 1.0) for u in range(25)], 0.18, "glow_orange", lv=1, steps=1)
    line(g, [fn(u / 24, 0.0) for u in range(25)], 0.20, "pearl", lv=2, steps=1)
    for u in (0.08, 0.22, 0.36, 0.64, 0.78, 0.92):
        line(g, [Vector(fn(0.5 + (u - 0.5) * t, t * 0.85)) + Vector((0, 0.2, 0)) for t in (0.05, 0.5, 1.0)], 0.13, "bone", lv=1)
    Pen(g).lathe(Vector((0, AXIS_Y, FLUKE_Z + 0.9)), (0, 0, -1), [(1.84, 0.62), (1.8, 1.0), (1.2, 2.2), (0.5, 3.0), (0, 3.2)], "aubergine", 24, lv=2)


# ------------------------------------------------------------------ stage parts
def maw_crown(r, g):
    """Stage 1 (maw r 20): twelve bone spikes with ember crystals round the lip, behind the petal hinges."""
    for k in range(12):
        a = 2 * math.pi * (k + 0.5) / 12
        n = Vector((math.cos(a), math.sin(a), 0))
        base = BODY.at(24.6, math.degrees(a), 0.30)
        horn(g, base, n * 0.55 + Vector((0, 0, 1)), 0.42, 2.4, "bone", 10, lv=2, bend=n, foot=0.6)
        crystal(g, base + n * 0.35 + Vector((0, 0, 0.8)), n * 0.4 + Vector((0, 0, 1)), 0.16, 0.9, "glow_orange", 5, 1, "glow_gold")


HALO_Z = 25.22           # the ring stands this far forward: behind it the barbels sway (8 degrees) without touching


def halo_frame(r, g):
    """Stage 2 (maw r 24): four bone struts holding the halo ring round the lip."""
    for k in range(4):
        a = math.radians(45 + 90 * k)
        n = Vector((math.cos(a), math.sin(a), 0))
        root = BODY.at(21.5, math.degrees(a), 0.30)
        tip = Vector((0, AXIS_Y, HALO_Z)) + n * 9.15
        line(g, [root, root.lerp(tip, 0.5) + n * 0.9, tip - n * 0.15], 0.38, "bone", lv=2, sides=8)
        Pen(g).lathe(tip - n * 0.30, n, [(0, 0.0), (0.55, 0.0), (0.50, 0.30), (0.30, 0.45)], "abyss", 16, lv=1)
        crystal(g, root.lerp(tip, 0.5) + n * 1.2, n, 0.2, 0.8, "glow_orange", 5, 1, "glow_gold")


def halo(r, g):
    c = Vector((0, AXIS_Y, HALO_Z))
    shell(g, c, Z, [(9.15, -0.45, "abyss"), (9.6, -0.42, "abyss"), (9.75, 0.0, "pearl_shade"), (9.6, 0.42, "pearl"), (9.15, 0.45, "bone"),
                    (8.95, 0.0, "aubergine_dark")], 72)
    for j in range(16):
        a = 2 * math.pi * j / 16
        d = Vector((math.cos(a), math.sin(a), 0))
        crystal(g, c + d * 9.65, d + Vector((0, 0, 0.6)), 0.22, 1.0, "glow_orange" if j % 2 else "ember", 6, 1, "glow_gold", twist=a)


def jets(r, g, k):
    """Stage 3 (15 / 10 m/s): two jet organs on the flanks of a body segment."""
    zm = segment_mid(k) - 1.4
    for s in (-1, 1):
        c = Vector((s * 7.6, 6.6, zm))
        blob(g, c, Z, [(0, -2.6), (0.6, -2.5), (1.05, -2.0), (1.25, -1.0), (1.25, 0.6), (1.0, 1.6), (0.55, 2.1), (0, 2.2)], "pearl", 28)
        for z in (-1.4, -0.2, 1.0):
            blob(g, c + Vector((0, 0, z)), Z, [(0.98, -0.14), (1.32, -0.06), (1.32, 0.06), (0.98, 0.14)], "abyss", 28, lv=1)
        Pen(g).ring(c + Vector((0, 0, -2.45)), Z, 0.70, 1.00, -0.15, 0.20, "bone", 28, lv=1)
        Pen(g).lathe(c + Vector((0, 0, -2.3)), Z, [(0, -0.4), (0.72, -0.4), (0.72, -0.1), (0, -0.1)], "glow_orange", 24, lv=2)
        root = BODY.at(zm, 0 if s > 0 else 180, 0.2)
        for dz in (-1.2, 1.0):
            line(g, [Vector((root.x, root.y + 0.6, zm + dz)), Vector((c.x - s * 0.3, c.y + 0.45, zm + dz))], 0.30, "bone", lv=2)          # the upper pair carries the organ on every level
            line(g, [Vector((root.x, root.y - 1.2, zm + dz)), Vector((c.x - s * 0.35, c.y - 0.4, zm + dz))], 0.28, "bone", lv=1)


def impeller(r, g, s, k):
    c = Vector((s * 7.6, 6.6, segment_mid(k) - 1.4 - 2.62))
    p = Pen(g)
    p.lathe(c, Z, [(0, -0.12), (0.20, -0.12), (0.24, 0.05), (0, 0.12)], "bone", 16, lv=1)
    for j in range(5):
        a = 2 * math.pi * j / 5
        d = Vector((math.cos(a), math.sin(a), 0))
        line(g, [c + d * 0.15, c + d * 0.40 + Vector((0, 0, -0.08)) + d.cross(Vector((0, 0, s))) * 0.15, c + d * 0.62 + d.cross(Vector((0, 0, s))) * 0.30],
             0.07, "glow_gold", lv=1, steps=2)


# ------------------------------------------------------------------ assembly
def build(r):
    b = r.part("Rumpf", pivot=(0, AXIS_Y, 0))
    body_tube(b, stations(JOINTS[0], 7.94, (4, 2, 1)[r.lod]) + [(8.05, -0.08)], "aubergine_dark")
    maw_cup(r, b), head_armour(r, b), eyes(r, b), saddle(r, b)
    # skirt over the first joint
    zr = JOINTS[0]

    def skirt(u, v):
        return BODY.at(zr + 0.75 - 1.5 * v, -130 + 260 * u + 90, SKIRT + 0.18 * v ** 1.5)
    patch(b, numeric(skirt), 36 if r.lod < 2 else 48, 3, 0.18, "abyss")
    rim(b, skirt, 36, 0.13, "glow_orange")
    rim(b, skirt, 36, 0.12, "bone", v=0.0)

    orb(r, r.part("Steuerkugel", ORB, b))
    for name, z, rc, tube in RINGS:
        tooth_ring(r, r.part(name, (0, AXIS_Y, z), b), z, rc, tube, RINGS.index((name, z, rc, tube)))
    kern(r, r.part("Schlundkern", (0, AXIS_Y, KERN_Z), b))
    for k in range(6):
        n, t, h = petal_frame(k)
        petal(r, r.part(f"Kiefer{k}", h, b), k)
    for s, t in ((-1, "L"), (1, "R")):
        lid(r, r.part("Lid_" + t, lid_pivot(s), b), s)
        for j in range(4):
            gill(r, r.part(f"Kieme_{t}{j}", gill_pivot(s, j), b), s, j)
        f0 = r.part("Flosse_" + t, fin_pivot(s, False), b)
        fin(r, f0, s, False)
        fin(r, r.part(f"Flosse_{t}1", fin_pivot(s, True), f0), s, True)
        parent = b
        for i in range(3):
            parent = r.part(f"Bartel_{t}{i}", mir(BARBEL[i], s), parent)
            barbel(r, parent, s, i)
        parent = b
        for i in range(4):
            parent = r.part(f"Ranke_{t}{i}", mir(TENDRIL[i], s), parent)
            tendril(r, parent, s, i)
    parent = b
    segs = []
    for k in range(6):
        parent = r.part(f"Segment{k}", (0, AXIS_Y, JOINTS[k]), parent)
        segs.append(parent)
        body_segment(r, parent, k)
    for k, height in DORSAL:
        dorsal_fin(r, r.part(f"Rueckenflosse{k}", dorsal_pivot(k), segs[k]), k, height)
    fluke(r, r.part("Schwanzflosse", (0, AXIS_Y, FLUKE_Z), segs[5]))

    maw_crown(r, r.part("Schlundkrone", (0, AXIS_Y, 24.6), b, stage=1))
    hf = r.part("Grossschlund", (0, AXIS_Y, 25.0), b, stage=2)
    halo_frame(r, hf)
    halo(r, r.part("Ring4", (0, AXIS_Y, 25.0), hf))
    jet = r.part("Schubflossen", (0, 6.6, segment_mid(3) - 1.4), segs[3], stage=3)
    jets(r, jet, 3)
    for s, t in ((-1, "L"), (1, "R")):
        impeller(r, r.part("Strudel_" + t, Vector((s * 7.6, 6.6, segment_mid(3) - 1.4 - 2.62)), jet), s, 3)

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


def motions(r):
    """Axis, range and hint per moving part, plus the suggested rows (move, amount, signal[, ease, rate, delay, mirror, axis])
    for Vehicles/VehicleMotions.cs (heavy table: Leans=false)."""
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
    m("Schwanzflosse", "turn", X, -18, 18, "tail fluke (pivot = its root in Segment5), beats up and down, + tips its trailing edge up",
      [("Sway", 5, ALWAYS, None, 0.18), ("Sway", 14, SPEED, 4, WAVE_RATE), ("Sway", 8, BOOST, None, 0.7)])
    for i, (name, z, rc, tube) in enumerate(RINGS):
        sgn = -1 if i == 1 else 1
        m(name, "spin", Z, -240, 240, f"tooth ring {i + 1} in the throat, turns about z ({'counter-' if sgn < 0 else ''}clockwise seen "
          "from the front), fast while the maw digs", [("Spin", 6 * sgn, ALWAYS), ("Spin", (150, 190, 230)[i] * sgn, DIG, 2)])
    m("Schlundkern", "scale", Z, 1, 1.4, "glowing core at the bottom of the throat: spins, swells while digging, pulses with the swim",
      [("Spin", 12, ALWAYS), ("Spin", 90, DIG, 2), ("Swell", 0.30, DIG, 2), ("Swell", 0.06, RIDDEN, 2)])
    for k in range(6):
        m(f"Kiefer{k}", "turn", petal_axis(k), -10, 45, f"jaw petal {k} (0 = top, clockwise seen from the front) on the lip, + opens it "
          "outwards about the lip tangent: wide open while digging, closed for speed, a breathing ripple always",
          [("Turn", 38, DIG, 2), ("Turn", -8, SPEED, 3), ("Sway", 4, ALWAYS, None, 0.25, 0.17), ("Sway", 6, DIG, None, 1.1, 0.17)])
    for s, t in ((-1, "L"), (1, "R")):
        m("Lid_" + t, "turn", lid_axis(s), -5, 60, "eyelid, + closes it over the eye: closed while parked, half closed while digging",
          [("Turn", 55, PARKED, 2), ("Turn", 25, DIG, 3)])
        for j in range(4):
            m(f"Kieme_{t}{j}", "turn", gill_axis(s, j), 0, 35, f"gill plate {j} on the {'left' if s < 0 else 'right'} flank (hinge = its "
              f"front edge), + opens the rear edge outwards; set 'Kieme_{t}*' breathes in a row, wide open while digging",
              [("Sway", 4, ALWAYS, None, 0.3, 0.25), ("Turn", 4, ALWAYS, 2), ("Turn", 24, DIG, 3), ("Turn", 8, SPEED, 3)])
        m("Flosse_" + t, "turn", fin_axis(s, False), -25, 25, "pectoral fin on its root, + lifts the outer edge; rows while swimming, "
          "lifts the inner fin of a curve", [("Sway", 6, ALWAYS, None, 0.2), ("Sway", 16, SPEED, 4, WAVE_RATE), ("Turn", 10 * s, STEER, 3),
                                             ("Turn", -12, PARKED, 2)])
        m(f"Flosse_{t}1", "turn", fin_axis(s, True), -25, 25, "outer half of the pectoral fin, bends about the chord line (+ lifts it); "
          "follows the stroke a little later", [("Sway", 4, ALWAYS, None, 0.2, 0.15), ("Sway", 12, SPEED, 4, WAVE_RATE, 0.15)])
        for i in range(3):
            m(f"Bartel_{t}{i}", "turn", Y, -20, 20, f"barbel segment {i} beside the maw (chain Bartel_{t}0 > 1 > 2); set 'Bartel_{t}*' "
              "waves with a delay, trails back at speed", [("Sway", 8 * s, ALWAYS, None, 0.35, 0.22), ("Turn", 10 * s, SPEED, 3)])
        for i in range(4):
            m(f"Ranke_{t}{i}", "turn", X, -25, 25, f"chin tendril segment {i} (chain Ranke_{t}0 > 1 > 2 > 3), + swings it forward; set "
              f"'Ranke_{t}*' writhes in a delayed wave, streams back (-) at speed, reaches forward while digging",
              [("Sway", 7, ALWAYS, None, 0.4, 0.2), ("Turn", -14, SPEED, 3), ("Turn", 8, DIG, 2)])
    for k, h in DORSAL:
        m(f"Rueckenflosse{k}", "turn", Z, -10, 10, "dorsal sail fin on its segment, sways sideways with the swim; set 'Rueckenflosse*' delay 0.14",
          [("Sway", 3, ALWAYS, None, 0.25, 0.14), ("Sway", 5, SPEED, None, WAVE_RATE, 0.14), ("Turn", 6, STEER, 3)])
    m("Steuerkugel", "turn", Y, -25, 25, "steering orb with grips, + steers to the right; swells with the dig",
      [("Turn", 25, STEER, 8)])
    m("Ring4", "spin", Z, -120, 120, "crystal halo round the lip (stage 2), turns against the throat rings",
      [("Spin", -8, ALWAYS), ("Spin", -110, DIG, 2)])
    for s, t in ((-1, "L"), (1, "R")):
        m("Strudel_" + t, "spin", Z, 0, 900, "vortex impeller in the jet organ (stage 3)",
          [("Spin", 40 * s, RIDDEN, 2), ("Spin", 700 * s, SPEED, 3), ("Spin", 300 * s, BOOST, 2)])


# ------------------------------------------------------------------ preview and checks
def swim(phase, amp=1.0):
    out = {}
    for k in range(6):
        out[f"Segment{k}"] = 2 * WAVE * amp * math.sin(2 * math.pi * (phase + WAVE_DELAY * k))
    out["Schwanzflosse"] = 14 * amp * math.sin(2 * math.pi * (phase + 0.9))
    for k, h in DORSAL:
        out[f"Rueckenflosse{k}"] = 5 * amp * math.sin(2 * math.pi * (phase + 0.14 * k))
    for s, t in ((-1, "L"), (1, "R")):
        out["Flosse_" + t] = 16 * amp * math.sin(2 * math.pi * phase)
        out[f"Flosse_{t}1"] = 12 * amp * math.sin(2 * math.pi * (phase - 0.15))
        for i in range(4):
            out[f"Ranke_{t}{i}"] = -14 + 7 * math.sin(2 * math.pi * (phase + 0.2 * i))
        for i in range(3):
            out[f"Bartel_{t}{i}"] = 10 * s + 8 * s * math.sin(2 * math.pi * (phase + 0.22 * i))
    return out


OPEN = {**{f"Kiefer{k}": 40 for k in range(6)}, **{f"Kieme_{t}{j}": 28 for t in "LR" for j in range(4)}, "Lid_L": 25, "Lid_R": 25,
        **{f"Ranke_{t}{i}": 8 for t in "LR" for i in range(4)}}
POSES = {
    "schwimmen": dict(turns=swim(0.25)),
    "schwimmen2": dict(turns=swim(0.75)),
    "kurve": dict(turns={**{f"Segment{k}": -4 for k in range(6)}, "Flosse_R": 14, "Flosse_L": -14, "Steuerkugel": -25}),
    "fressen": dict(turns={**swim(0.1, 0.6), **OPEN}, scales={"Schlundkern": (1.3, 1.3, 1.3)}),
    "zu": dict(turns={**{f"Kiefer{k}": -10 for k in range(6)}, "Lid_L": 55, "Lid_R": 55, **{f"Flosse_{t}": -12 for t in "LR"}}),
}
CLEAR = [(pose, part, others) for pose in ("schwimmen", "schwimmen2", "kurve") for part, others in (
    ("Segment0", ("Rumpf",)), ("Segment1", ("Segment0",)), ("Segment2", ("Segment1",)), ("Segment3", ("Segment2",)), ("Segment4", ("Segment3",)),
    ("Segment5", ("Segment4",)), ("Schwanzflosse", ("Segment4", "Segment5")), ("Flosse_R", ("Rumpf", "Kieme_R2", "Kieme_R3")),
    ("Flosse_R1", ("Rumpf", "Segment0")), ("Rueckenflosse0", ("Rumpf", "Segment1")), ("Rueckenflosse1", ("Segment0", "Segment2")),
    ("Schubflossen", ("Segment2", "Segment4")))] + \
    [("fressen", p, o) for p, o in (("Kiefer0", ("Rumpf", "Kiefer1", "Kiefer5", "Schlundkrone", "Ring4")), ("Kiefer3", ("Rumpf", "Kiefer2", "Kiefer4", "Schlundkrone", "Ring4")),
                                    ("Kiefer1", ("Rumpf", "Bartel_R0", "Grossschlund")), ("Kieme_R0", ("Rumpf", "Flosse_R", "Kieme_R1")), ("Kieme_L3", ("Rumpf", "Segment0")),
                                    ("Ranke_R0", ("Rumpf", "Ranke_L0")), ("Lid_R", ("Rumpf",)))] + \
    [("zu", p, o) for p, o in (("Kiefer0", ("Kiefer1", "Kiefer5", "Ring")), ("Kiefer2", ("Kiefer1", "Kiefer3", "Ring")), ("Lid_L", ("Rumpf",)),
                               ("Flosse_L", ("Rumpf", "Kieme_L2")))]

# Contacts that are right by design (fahrzeug_audit.py takes one part at a time to the ends of its range)
AUDIT_ALLOW = (
    ("motion", "Kieme_*", "Kieme_*", None, 0, "gill plates overlap like shingles and the game opens them as one set; opened alone a plate meets its neighbour"),
    ("motion", "Bartel_?0", "Rumpf", None, 0, "root knuckle of the barbel sits in the cheek: trailing back it lies down against the cheek"),
    ("motion", "Bartel_?0", "Ring4", None, 0, "forward sway is driven to 8 degrees only and is clear there; the halo is met beyond that, at the unused end of the range"),
    ("motion", "Ranke_?0", "Rumpf", None, 0, "driven to 15 degrees at most, there the second knuckle just touches the belly plate; 25 is the unused end of the range"),
    ("motion", "Lid_?", "Rumpf", None, 0, "the folded lid keeps its upper edge in the pocket under the brow plate"),
    ("float", "Ring*", "*", (0, 9.0, 21.0), 4.0, "tooth rings turn freely in the throat; the ribs they run on are not drawn on level 2"),
    ("float", "Schlundkern", "*", (0, 9.0, 17.4), 1.0, "the glowing core hovers in the throat by design: it spins and swells"),
)

# seated figure of 1.8 m (right side, mirrored for the left)
RIDER = {"hip": (0, 21.08, 11.25), "chest": (0, 21.40, 11.38), "head": (0, 21.70, 11.48), "thigh": (0.11, 21.06, 11.32), "knee": (0.33, 20.90, 11.70),
         "ankle": (0.40, 20.50, 11.62), "toe": (0.42, 20.44, 11.76), "shoulder": (0.19, 21.48, 11.42), "elbow": (0.30, 21.27, 11.68), "hand": (0.32, 21.32, 12.14)}
MID = (0, 9.0, -4.0)
SHOTS = (
    ("vorne", dict(target=MID, yaw=218, pitch=20, distance=105.0, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=4, distance=100.0, stage=0)),
    ("hinten", dict(target=MID, yaw=38, pitch=22, distance=105.0, stage=0)),
    ("oben", dict(target=(0, 9.0, -3.0), yaw=-90, pitch=84, distance=140.0, stage=0)),
    ("schlund", dict(target=(0, 9.0, 24.0), yaw=196, pitch=8, distance=34.0, stage=0)),
    ("ich", dict(eye=(0, 21.9, 11.45), target=(0, 17.5, 30.0), fov=70, stage=0)),
    ("ausbau", dict(target=MID, yaw=142, pitch=22, distance=105.0, stage=3)),
    ("ausbau_hinten", dict(target=MID, yaw=-36, pitch=26, distance=105.0, stage=3)),
    ("schwimmen", dict(target=(0, 9.0, -3.0), yaw=-90, pitch=84, distance=140.0, stage=0, pose="schwimmen")),
    ("fressen", dict(target=(0, 9.0, 10.0), yaw=212, pitch=14, distance=80.0, stage=3, pose="fressen")),
    ("zu", dict(target=MID, yaw=40, pitch=16, distance=100.0, stage=0, pose="zu")),
    ("fahrer", dict(target=(0, 20.5, 11.5), yaw=-120, pitch=14, distance=9.0, stage=0, dummy=True)),
    ("kopf", dict(target=(0, 12.0, 14.0), yaw=235, pitch=18, distance=48.0, stage=0)),
    ("lod1", dict(target=MID, yaw=218, pitch=20, distance=105.0, stage=3, level=1)),
    ("lod2", dict(target=MID, yaw=218, pitch=20, distance=105.0, stage=3, level=2)),
)
RIG = {"seat": list(SEAT_POINT), "fit": "SpawnFitted into 26 x 18 x 60 m (uniform scale, height-limited: about 0.69)", "segments": 6,
       "wave": f"Segment* Sway {WAVE} deg, rate {WAVE_RATE} Hz, delay {WAVE_DELAY}", "bodyAxisY": AXIS_Y,
       "stages": {"1": "Schlundkrone (Schlund r 20 m)", "2": "Grossschlund + Ring4 (Schlund r 24 m)", "3": "Schubflossen + Strudel_L/R (15/10 m/s)"},
       "signals": "Always, Ridden, Parked, Speed, Steer, Throttle, Brake, Boost, Dig (VehicleRig); heavy tables use Leans=false"}
