"""f06 crystal crawler (AlienVehicle_CrystalCrawler): a six-legged crystal crab of alien make in the colours of the new vehicles.

Aubergine carapace with pearl rims, pearl legs with aubergine armour, orange joints, bone struts, pink bioluminescent veins and
pink glowing crystals (the crawler's accent colour, Docs/Art/ART_BIBLE.md). Six three-segment legs (hip "Bein0".."Bein5",
knee "Knie", foot "Fuss") carry an oval body. Eight carapace plates in two rows breathe on a bone spine; six crystal clusters
grow on the plates and swell while it digs. The head carries the dissolving field: a turning tooth ring round a glowing lens
in the face, two mandibles, two palps, two whip antennae and compound eyes. Three gill flaps per flank, a three-segment
crystal tail, the rider's saddle with a steering yoke on the spine. Stage parts: Kristallspeicher (1), Grossspeicher (2),
Feldschwingen with Feldrad_L / Feldrad_R (3).

Unity space, metres, z = walking direction, ground = y 0 (the claw tips stand on it in the rest pose). The game fits heavy
vehicles into their spec box (VehicleBay.BuildHeavy: SpawnFitted to 9 x 4.5 x 10 m, uniform scale, foot of the bounds on the
vehicle origin); the model keeps the size and proportions of the old crawler (8.99 x 5.03 x 8.86 m) and its leg pivots
(Bein0..5 at x +-2.2, y 2.6, z -2.6 / 0 / 2.6; even = left, odd = right, 0/1 rear). The rider sits on top of the bounds
(HeavyVehicleDriver.PlaceRider), so the saddle and the yoke are the highest parts.
"""
import math

from mathutils import Matrix, Vector

import fahrzeug_kit as V
from fahrzeug_kit import (K, X, Y, Z, Hull, Pen, add_faces, axis_frame, ball, bone_frame, circle, limb,  # noqa: F401
                          patch, sector, shell, smooth, trs, turned)

NAME = "AlienVehicle_CrystalCrawler"
CATEGORY = "AlienTech"
DESCRIPTION = ("Kristall-Krabbler: sechsbeiniger Laeufer (Bein0..5 mit Knie und Fuss), atmende Panzerplatten, leuchtende "
               "Kristallbuendel, Zersetzungsfeld im Gesicht (Ring, Feldkern), Mandibeln, Taster, Fuehler, Schwanz. Pivot = Boden.")
SIZE = 9.4
# The old model (Tools/Blender/alien/models_alien_tech.py) measured 8.986 x 5.029 x 8.862 m.
OLD_SIZE = (8.99, 5.03, 8.86)
AO_REACH = 0.45
PARTS = ("Bein0", "Bein1", "Bein2", "Bein3", "Bein4", "Bein5", "Ring", "Feldkern", "Lenker", "Mandibel_L", "Mandibel_R",
         "Kristallspeicher", "Grossspeicher", "Feldschwingen", "Feldrad_L", "Feldrad_R")
ANCHORS = ("Sitzpunkt", "Augpunkt", "Hand_L", "Hand_R", "Fuss_L", "Fuss_R", "Feldpunkt", "Kamerapunkt")

K.PALETTE.update({
    "pearl": (V.hexc("#E7E3F0"), K.PAINTED),
    "pearl_shade": (V.hexc("#C6BFD8"), K.PAINTED),
    "bone": (V.hexc("#EBDDC2"), K.PAINTED),
    "membrane": (V.hexc("#7B62B3"), K.PAINTED),
    "glow_ice": (V.hexc("#A6F7FF"), K.CRYSTAL),
    "glow_pink": (V.hexc("#FF4FC8"), K.CRYSTAL),
    "glow_rose": (V.hexc("#FFB8EE"), K.CRYSTAL),
    "rose_quartz": (V.hexc("#E58BD0"), K.CRYSTAL),
})


# ------------------------------------------------------------------ the kit's contract check for a walker
# fahrzeug_kit.check() is written for hover vehicles: it reserves "Bein" for walking legs and expects "Ring" to turn about y
# (VehicleBay.Show). This is the walking vehicle the "Bein" names are reserved for, and heavy vehicles turn "Ring" about
# their local z (VehicleBay.AnimateHeavy), so exactly these two findings are dropped for this module (chained, so other
# modules keep the kit's check unchanged).
def _install_check():
    base = V.check

    def check(r, mod):
        bad = base(r, mod)
        if getattr(mod, "NAME", None) != NAME:
            return bad
        return [b for b in bad if not (b.startswith("Bein") and b.endswith("name reserved for walking legs"))
                and not (b.startswith("Ring:") and b.endswith("turns this name about y"))]
    V.check = check


_install_check()


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


# ------------------------------------------------------------------ dimensions
HIP_Y = 2.6
HIP_X = 2.2
ROWS = (-2.6, 0.0, 2.6)                                   # rear, middle, front (Bein0/1, 2/3, 4/5)
ANGLE = (-30.0, 4.0, 36.0)                               # leg plane from the side axis towards +z (degrees)
REACH = (2.30, 2.26, 2.30)                               # horizontal hip-to-claw distance
KNEE = (1.18, 3.86)                                      # (distance, height) in the leg plane
ANKLE = (2.02, 0.66)
TARSUS = 0.20                                            # height of the claw root
CLAW_OUT = 0.05                                          # claw tip beyond REACH

FACE_Z = 4.58                                            # flat front of the head
RING_C = Vector((0, 2.02, 4.70))                         # dissolving ring in the face
SEAT_POINT = Vector((0, 4.17, 0.52))
YOKE = Vector((0, 4.02, 1.30))
GRIP = Vector((0.30, 4.34, 1.20))
TAIL = [Vector((0, 2.56, -3.30)), Vector((0, 2.86, -3.72)), Vector((0, 3.30, -3.95)), Vector((0, 3.78, -3.92))]

BODY = Hull([                                            # z, top, waist, bottom, half width, exponents
    (3.15, 3.00, 2.45, 1.78, 1.25, 2.2, 2.2), (2.60, 3.36, 2.50, 1.56, 1.64, 2.4, 2.4), (1.50, 3.58, 2.55, 1.45, 1.92, 2.6, 2.4),
    (0.00, 3.64, 2.55, 1.40, 2.00, 2.7, 2.4), (-1.50, 3.56, 2.55, 1.45, 1.95, 2.6, 2.4), (-2.60, 3.34, 2.50, 1.56, 1.72, 2.5, 2.3),
    (-3.20, 3.02, 2.45, 1.82, 1.28, 2.3, 2.2), (-3.46, 2.74, 2.45, 2.12, 0.62, 2.0, 2.0)])
HEAD = Hull([
    (2.70, 3.08, 2.30, 1.46, 1.36, 2.3, 2.2), (3.30, 3.04, 2.26, 1.36, 1.40, 2.4, 2.2), (3.90, 2.88, 2.18, 1.32, 1.28, 2.4, 2.2),
    (4.35, 2.64, 2.10, 1.42, 1.05, 2.3, 2.2), (FACE_Z, 2.50, 2.04, 1.56, 0.90, 2.1, 2.1)])
SEAT = Hull([
    (1.000, 4.090, 4.040, 3.940, 0.090, 2.2, 2.5), (0.930, 4.140, 4.060, 3.930, 0.170, 2.3, 2.5), (0.800, 4.150, 4.060, 3.920, 0.215, 2.6, 3),
    (0.600, 4.150, 4.055, 3.915, 0.240, 2.8, 3), (0.400, 4.170, 4.060, 3.910, 0.250, 2.9, 3), (0.260, 4.250, 4.090, 3.905, 0.235, 2.8, 3),
    (0.150, 4.330, 4.120, 3.905, 0.200, 2.6, 3), (0.080, 4.350, 4.150, 3.910, 0.150, 2.4, 3)])

# carapace plates: pairs from front to rear (z front, z rear), shingled (each rear edge lies over the next front edge)
PLATES = [(2.30, 1.02), (1.17, -0.13), (0.02, -1.28), (-1.13, -2.40)]
A_OUT, A_IN = 16.0, 83.0                                  # right side: outer and inner edge angle on BODY
GILLS = (0.85, 1.25, 1.65)


def leg_frame(i):
    """Hip, horizontal direction d, knee axis t (+ swings the distal part outwards / up) of leg i."""
    s = -1 if i % 2 == 0 else 1
    row = i // 2
    a = math.radians(ANGLE[row])
    d = Vector((s * math.cos(a), 0, math.sin(a)))
    hip = Vector((s * HIP_X, HIP_Y, ROWS[row]))
    t = d.cross(Vector((0, 1, 0)))                    # right mid leg: (1,0,0) x (0,1,0) = +z
    t = Vector((t.x, t.y, t.z)).normalized()
    if s < 0:
        t = -t                                         # left side: + also swings outwards (mirror image)
    return s, row, hip, d, t


def leg_point(i, h, y):
    s, row, hip, d, t = leg_frame(i)
    return Vector((hip.x + d.x * h, y, hip.z + d.z * h))


def joints(i):
    s, row, hip, d, t = leg_frame(i)
    return hip, leg_point(i, *KNEE), leg_point(i, *ANKLE), leg_point(i, REACH[row] - 0.03, TARSUS), leg_point(i, REACH[row] + CLAW_OUT, 0.0)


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
        top = 1 + 3 * sides
        faces.append((1 + 2 * sides + k, 1 + 2 * sides + j, top))
        colors.append(tip or color)
    add_faces(part, [tuple(m @ Vector(v)) for v in verts], faces, colors)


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


def vein(part, pts, r, color="glow_pink", lv=1, steps=3):
    """Glowing line along points (smoothed)."""
    if part.tool.lod > lv:
        return
    line = smooth([tuple(p) for p in pts], steps if part.tool.lod == 0 else 1)
    part.add(K.geo_sweep(line, circle(r, 5 if part.tool.lod == 0 else 3)), None, color, keep=True)


def cluster(r, g, base, up, size, seed, count=8):
    """Crystal cluster: a bone socket and a bunch of pink crystals leaning out of it."""
    up = Vector(up).normalized()
    side = up.cross(Vector((0, 0, 1)))
    if side.length < 0.1:
        side = up.cross(Vector((1, 0, 0)))
    side.normalize()
    fwd = side.cross(up).normalized()
    p = Pen(g)
    p.lathe(base - up * 0.04, up, [(0, -0.02), (size * 0.55, -0.02), (size * 0.62, 0.03), (size * 0.50, 0.09), (size * 0.34, 0.11), (0, 0.10)], "bone", 18, lv=2)
    p.band(base - up * 0.04, up, size * 0.56, size * 0.63, 0.0, 0.035, "aubergine_dark", 18, lv=1)
    crystal(g, base + up * 0.04, up, size * 0.20, size * 1.55, "glow_pink", 6, 2, "glow_rose", twist=seed)
    for k in range(count - 1):
        a = seed * 1.7 + 2 * math.pi * k / (count - 1)
        lean = 0.42 + 0.16 * ((k + seed) % 2)
        d = (up + (side * math.cos(a) + fwd * math.sin(a)) * lean).normalized()
        off = (side * math.cos(a) + fwd * math.sin(a)) * size * 0.22
        crystal(g, base + up * 0.03 + off, d, size * (0.11 + 0.03 * (k % 2)), size * (0.75 + 0.22 * ((k * 7 + int(seed * 3)) % 3) / 2),
                "glow_pink" if k % 3 else "rose_quartz", 6, 1, "glow_rose", twist=a)


# ------------------------------------------------------------------ body
def body(r, b):
    BODY.core(b, -3.46, 3.15, -0.004, "aubergine_dark", 24, 34)
    HEAD.core(b, 2.70, FACE_Z, -0.004, "aubergine_dark", 12, 30)
    S = BODY.skin
    # flanks: pearl skirts along the waist between the hips, aubergine shells above, pink seam
    for z0, z1 in ((-2.25, -0.32), (0.32, 2.25)):
        S(b, z0, z1, -14, 14, "pearl", 0.022, corner=0.10, res=0.14)
        zm = (z0 + z1) / 2
        S(b, z0 + 0.10, zm - 0.06, -1.6, 1.6, "glow_pink", 0.034, corner=0.02, bevel=0.0, res=0.14, lv=1)
        S(b, zm + 0.06, z1 - 0.10, -1.6, 1.6, "glow_pink", 0.034, corner=0.02, bevel=0.0, res=0.14, lv=1)
        S(b, z0 + 0.06, z1 - 0.06, 5.5, 8.5, "aubergine", 0.030, corner=0.03, res=0.14, lv=1)
    for z in (-2.70, -3.05):
        for s in (-1, 1):
            f = Pen(b, BODY.frame(z, 0 if s > 0 else 180, 0.030))
            f.tube((0, 0, -0.03), (0, 0, 0.03), 0.075, "safety", 18, open=1, lv=1)
            f.lathe((0, 0, 0.03), Z, [(0.058, 0.0), (0.040, 0.025), (0, 0.032)], "glow_pink", 16, lv=1)
    S(b, 2.85, 3.10, -14, 14, "pearl", 0.020, corner=0.06, res=0.14)
    # belly: pearl armour bands with glowing seams between them
    zs = [-3.10, -2.30, -1.45, -0.55, 0.35, 1.25, 2.15, 2.95]
    for z0, z1 in zip(zs, zs[1:]):
        S(b, z0 + 0.04, z1 - 0.04, -158, -22, "pearl_shade" if z0 < -2 or z1 > 2.2 else "pearl", 0.024, corner=0.12, mirror=False, res=0.16)
    for z in zs[1:-1]:
        S(b, z - 0.022, z + 0.022, -140, -40, "glow_pink", 0.016, corner=0.015, bevel=0.0, mirror=False, res=0.16, lv=1)
    # spine ridge: bone vertebrae between the two plate rows, pink groove
    S(b, -2.95, 2.55, 82.5, 97.5, "aubergine", 0.030, corner=0.06, mirror=False, res=0.12)
    S(b, -2.90, 2.50, 89.0, 91.0, "glow_pink", 0.046, corner=0.02, bevel=0.0, mirror=False, res=0.12, lv=1)
    for k in range(13 if r.lod == 0 else 7):
        z = -2.80 + k * (5.15 / (12 if r.lod == 0 else 6))
        if 0.05 < z < 1.15:
            continue                                   # the saddle sits there
        f = Pen(b, BODY.frame(z, 90, 0.040))
        f.loft([[(-0.10, -0.13, 0), (0.10, -0.13, 0), (0.08, 0.13, 0), (-0.08, 0.13, 0)],
                [(-0.07, -0.08, 0.10), (0.07, -0.08, 0.10), (0.03, 0.06, 0.16), (-0.03, 0.06, 0.16)]], "bone", 0.02, lv=1)
    # abdomen rear (behind the plates): three fixed ring segments
    for z0, z1, c in ((-2.55, -2.86, "aubergine"), (-2.92, -3.18, "membrane"), (-3.24, -3.42, "aubergine")):
        S(b, z1, z0, 18, 162, c, 0.032, corner=0.07, mirror=False, res=0.12)
        S(b, z1 + 0.03, z0 - 0.03, 16, 18.5, "pearl", 0.040, corner=0.02, res=0.12, lv=1)
    # hip sockets: bone bosses out of the flanks with an orange collar
    for i in range(6):
        s, row, hip, d, t = leg_frame(i)
        p = Pen(b)
        a = hip - d * 0.92
        p.lathe(a, d, [(0, 0.0), (0.44, 0.0), (0.46, 0.25), (0.42, 0.45), (0.36, 0.55), (0.30, 0.60)], "pearl", 28, lv=2)
        p.band(a, d, 0.44, 0.47, 0.26, 0.34, "aubergine_dark", 28, lv=1)
        p.ring(hip - d * 0.30, d, 0.15, 0.33, -0.03, 0.03, "safety", 26, lv=1)
    # gill grilles behind the flaps
    for s in (-1, 1):
        for z in GILLS:
            f = Pen(b, BODY.frame(z - 0.13, 0 if s > 0 else 180, 0.010))
            f.box((0, 0.10, 0.012), (0.30, 0.08, 0.030), "graphite_dark", bevel=0.01, lv=1)
            f.box((0, 0.10, 0.020), (0.24, 0.040, 0.028), "glow_pink", bevel=0.005, lv=1)


def head(r, b):
    S = HEAD.skin
    S(b, 2.76, 3.70, 18, 162, "aubergine", 0.030, corner=0.10, mirror=False, res=0.12)
    S(b, 3.76, 4.52, 22, 158, "aubergine", 0.028, corner=0.10, mirror=False, res=0.12)
    S(b, 2.80, 4.45, -12, 14, "pearl", 0.026, corner=0.09, res=0.12)
    S(b, 2.82, 4.45, -160, -20, "pearl_shade", 0.024, corner=0.10, mirror=False, res=0.14)
    S(b, 3.72, 3.75, 20, 160, "glow_pink", 0.034, corner=0.01, bevel=0.0, mirror=False, res=0.12, lv=1)
    # brow crest
    S(b, 2.84, 3.66, 58, 66, "bone", 0.042, corner=0.03, res=0.12)
    S(b, 3.82, 4.40, 56, 64, "bone", 0.040, corner=0.03, res=0.12)
    for z in (3.05, 3.40, 4.05):
        for s in (-1, 1):
            f = Pen(b, HEAD.frame(z, 90 - s * 28, 0.034))
            f.loft([[(-0.06, -0.05, 0), (0.06, -0.05, 0), (0.05, 0.05, 0), (-0.05, 0.05, 0)],
                    [(-0.03, -0.03, 0.07), (0.03, -0.03, 0.07), (0.01, 0.02, 0.10), (-0.01, 0.02, 0.10)]], "bone", 0.01, lv=1)
    # compound eyes: three glowing domes per side in orange-rimmed sockets
    for s in (-1, 1):
        for k, (z, a, rr) in enumerate(((4.10, 46, 0.17), (3.78, 34, 0.13), (4.30, 24, 0.11))):
            f = Pen(b, HEAD.frame(z, a if s > 0 else 180 - a, 0.020))
            f.tube((0, 0, -0.05), (0, 0, 0.04), rr * 1.22, "graphite_dark", 24, open=1, lv=1)
            f.ring((0, 0, 0.0), Z, rr * 1.05, rr * 1.30, 0.02, 0.07, "safety", 24, 0.006, lv=1)
            f.lathe((0, 0, 0.04), Z, [(rr * 1.06, 0.0), (rr * 0.98, rr * 0.35), (rr * 0.66, rr * 0.72), (0, rr * 0.86)], "glow_pink", 22, lv=2)
            f.lathe((rr * 0.22, rr * 0.18, 0.04 + rr * 0.80), Z, [(rr * 0.20, 0.0), (0, rr * 0.06)], "glow_rose", 10, lv=0)
    # face plate: oval housing round the ring
    p = Pen(b)
    p.lathe(Vector((0, RING_C.y, FACE_Z - 0.06)), Z, [(0, 0.0), (0.86, 0.0), (0.92, 0.06), (0.88, 0.13), (0.78, 0.16), (0.70, 0.12), (0.60, 0.10), (0, 0.10)],
            "pearl", 40, lv=2)
    p.ring(Vector((0, RING_C.y, FACE_Z + 0.08)), Z, 0.58, 0.70, 0.0, 0.05, "aubergine_dark", 40, lv=1)
    p.lathe(Vector((0, RING_C.y, FACE_Z + 0.03)), Z, [(0.58, 0.0), (0.50, 0.02), (0.30, 0.03), (0, 0.035)], "graphite_dark", 36, lv=2)
    # mandible bases and palp sockets under the face
    for s in (-1, 1):
        q = Vector((s * 0.70, 1.72, 4.36))
        p.lathe(q + Vector((0, 0.26, -0.06)), (0, -1, 0), [(0.22, 0.0), (0.20, 0.10), (0.16, 0.18)], "aubergine", 22, lv=2)
        p.drum(q, Y, 0.17, 0.20, "safety", 22, 1, lv=2)
        q2 = Vector((s * 0.42, 1.45, 4.22))
        p.lathe(q2 + Vector((0, 0.20, -0.04)), (0, -1, 0), [(0.13, 0.0), (0.12, 0.10), (0.09, 0.16)], "pearl_shade", 18, lv=1)
        # antenna sockets on the brow
        a = Vector((s * 0.30, 2.80, 4.22))
        p.lathe(a - Vector((0, 0.12, 0.05)), (s * 0.3, 1, 0.4), [(0.11, 0.0), (0.10, 0.09), (0.07, 0.13)], "bone", 16, lv=1)
    # field plate under the chin: glowing emitter pad
    blob(b, Vector((0, 1.40, 3.80)), (0, -1, 0.25), [(0, 0.0), (0.62, 0.0), (0.66, 0.05), (0.58, 0.10), (0, 0.11)], "pearl_shade", 32, (1.4, 1.0), lv=2)
    blob(b, Vector((0, 1.36, 3.80)), (0, -1, 0.25), [(0, 0.0), (0.50, 0.0), (0.46, 0.05), (0.28, 0.10), (0, 0.11)], "glow_pink", 30, (1.45, 1.0), lv=2)
    # neck collar between head and body
    S2 = BODY.skin
    S2(b, 2.62, 2.82, 10, 170, "pearl", 0.050, corner=0.05, mirror=False, res=0.12)


def saddle(r, b):
    SEAT.core(b, 0.085, 0.995, -0.006, "aubergine_dark", 10, 16)
    bands = [(0.090, 0.240), (0.250, 0.400), (0.410, 0.560), (0.570, 0.720), (0.730, 0.870), (0.880, 0.990)]
    for z0, z1 in bands:
        SEAT.skin(b, z0, z1, 22, 158, "aubergine", 0.012, 0.004, 0.022, 0.008, mirror=False, res=0.08, lv=2)
    if r.lod == 0:
        for s in (-1, 1):
            a = 19.5 if s > 0 else 160.5
            line = [tuple(SEAT.at(0.095 + 0.890 * i / 17, a, 0.008)) for i in range(18)]
            b.add(K.geo_sweep(line, circle(0.006, 4)), None, "safety", keep=True)
    # bone cradle under the saddle, standing on the spine
    p = Pen(b)
    for z in (0.18, 0.55, 0.92):
        top = BODY.at(z, 90, 0.03)
        p.bar([(-0.30, top.y - 0.02, z), (-0.22, 3.93, z), (0.0, 3.90, z), (0.22, 3.93, z), (0.30, top.y - 0.02, z)], 0.040, "bone", 0.06, 8, lv=1)
    # backrest horns
    for s in (-1, 1):
        p.bar([(s * 0.16, 4.28, 0.10), (s * 0.24, 4.40, 0.03), (s * 0.27, 4.45, -0.05)], 0.035, "bone", 0.05, 8, lv=1)
        crystal(b, (s * 0.27, 4.45, -0.05), (s * 0.5, 0.6, -0.6), 0.030, 0.10, "glow_pink", 5, 1, "glow_rose")
    # foot rests: pads on the first plates' hinge line
    for s in (-1, 1):
        c = Vector((s * 0.56, 3.66, 0.84))
        p.box(c, (0.22, 0.06, 0.30), "graphite", rot=(0, 0, -s * 30), bevel=0.02, lv=1)
        p.box(c + Vector((0, 0.035, 0)), (0.18, 0.02, 0.26), "safety", rot=(0, 0, -s * 30), bevel=0.006, lv=0)


def yoke(r, g):
    """Steering yoke: bone column, two curled horns with grips, the control crystal in a cage."""
    p = Pen(g)
    p.tube(YOKE + Vector((0, -0.10, 0)), YOKE + Vector((0, 0.20, 0)), 0.050, "aubergine_dark", 20, lv=2)
    p.band(YOKE, Y, 0.050, 0.060, 0.12, 0.15, "safety", 20, lv=1)
    ball(g, YOKE + Vector((0, 0.24, 0)), 0.075, "pearl", 20, (1.3, 0.8, 1.0), lv=2)
    for s in (-1, 1):
        g0 = mir(GRIP, s)
        limb(g, [(s * 0.04, YOKE.y + 0.26, YOKE.z, 0.05, 0.045), (s * 0.15, YOKE.y + 0.30, YOKE.z - 0.02, 0.045, 0.04), (s * 0.24, g0.y + 0.005, g0.z + 0.06, 0.04, 0.04),
                 (s * 0.26, g0.y, g0.z + 0.01, 0.04, 0.04)], "bone", 2, 2, 0.45, lv=2)
        p.lathe((s * 0.26, g0.y, g0.z + 0.02), (0, 0, -1), [(0.022, 0.0), (0.026, 0.01), (0.026, 0.11), (0.018, 0.12)], "rubber", 14, lv=1)
        p.bar([(s * 0.26, g0.y, g0.z - 0.10), (s * 0.27, g0.y + 0.03, g0.z - 0.15), (s * 0.30, g0.y + 0.08, g0.z - 0.14)], 0.016, "bone", 0.02, 6, lv=1)
    c = YOKE + Vector((0, 0.32, 0.06))
    crystal(g, c, (0, 1, 0.15), 0.050, 0.17, "glow_pink", 6, 2, "glow_rose")
    for k in range(4):
        a = math.radians(45 + 90 * k)
        p.bar([c + Vector((math.cos(a) * 0.07, -0.02, math.sin(a) * 0.07)), c + Vector((math.cos(a) * 0.09, 0.08, math.sin(a) * 0.09)),
               c + Vector((math.cos(a) * 0.03, 0.19, math.sin(a) * 0.03))], 0.010, "bone", 0.03, 5, lv=0)


# ------------------------------------------------------------------ legs
def segment_shell(g, a, b, ra, rb, color, bulge=1.10, n=22, lv=2):
    """Turned armour from a to b: thick near a, bulging, tapering to b."""
    a, b = Vector(a), Vector(b)
    L = (b - a).length
    prof = [(0, -0.02), (ra * 0.80, -0.02), (ra, L * 0.08), (ra * bulge, L * 0.32), ((ra + rb) * 0.5 * 1.02, L * 0.62), (rb, L * 0.92), (rb * 0.80, L + 0.02), (0, L + 0.02)]
    Pen(g).lathe(a, b - a, prof, color, n, lv=lv)


def ridge(g, a, b, up, w0, w1, h, color, lv=2):
    """Armour ridge on the upper side of a segment (girder offset along `up`)."""
    a, b, up = Vector(a), Vector(b), Vector(up)
    pts = []
    for k in range(5):
        t = k / 4
        p = a.lerp(b, t) + up * (h * (0.6 + 0.4 * math.sin(math.pi * t)))
        w = w0 + (w1 - w0) * t
        pts.append((p.x, p.y, p.z, w, w * 0.55))
    limb(g, pts, color, 2, 2, 0.45, up=tuple(up), lv=lv)


def femur(r, g, i):
    s, row, hip, d, t = leg_frame(i)
    h, k, a, c, toe = joints(i)
    p = Pen(g)
    # hip ball in the socket's orange collar
    ball(g, hip, 0.19, "safety", 22, lv=2)
    p.band(hip, d, 0.18, 0.205, -0.05, 0.05, "aubergine_dark", 24, lv=0)
    # coxa ring and the femur
    ax = (k - h).normalized()
    up = ax.cross(t).normalized()
    if up.y < 0:
        up = -up
    p.lathe(hip + ax * 0.22, ax, [(0.22, 0.0), (0.28, 0.05), (0.29, 0.14), (0.25, 0.20)], "pearl", 24, lv=2)
    p.band(hip + ax * 0.22, ax, 0.29, 0.31, 0.08, 0.12, "bone", 24, lv=0)
    segment_shell(g, hip + ax * 0.30, k - ax * 0.10, 0.24, 0.19, "aubergine", 1.12, 22)
    ridge(g, hip + ax * 0.36, k - ax * 0.20, up, 0.20, 0.13, 0.20, "pearl")
    # armour bands, the pink vein, spines on the ridge
    L = (k - hip).length
    for z in (0.55, 0.95):
        rr = 0.24 + (0.19 - 0.24) * (z - 0.3) / (L - 0.4)
        p.band(hip, ax, rr * 1.08, rr * 1.16, z, z + 0.05, "bone", 22, lv=1)
    vein(g, [hip + ax * 0.45 + up * 0.25 + t * 0.10, hip + ax * (L * 0.55) + up * 0.29 + t * 0.10, k - ax * 0.25 + up * 0.20 + t * 0.09], 0.022, lv=1)
    vein(g, [hip + ax * 0.45 + up * 0.25 - t * 0.10, hip + ax * (L * 0.55) + up * 0.29 - t * 0.10, k - ax * 0.25 + up * 0.20 - t * 0.09], 0.022, lv=0)
    for z in (0.50, 0.85, 1.20):
        base = hip + ax * z + up * (0.20 + 0.11 * math.sin(math.pi * z / L))
        crystal(g, base, (up * 1.0 - ax * 0.45).normalized(), 0.035, 0.16, "bone", 5, 0)
    # knee drum (its axis is the knee axis), bone caps
    p.drum(k, t, 0.21, 0.34, "safety", 26, 2, lv=2)
    for e in (-1, 1):
        p.lathe(k + t * e * 0.17, t * e, [(0.18, 0.0), (0.16, 0.03), (0.08, 0.05), (0, 0.055)], "bone", 20, lv=1)
    # tendon hose from the hip to the knee
    p.hose([hip + ax * 0.30 + up * 0.10 + t * 0.25, hip + ax * (L * 0.5) + up * 0.05 + t * 0.26, k - ax * 0.15 + t * 0.20], 0.030, "aubergine_dark", 0.2, 8, lv=0)


def tibia(r, g, i):
    s, row, hip, d, t = leg_frame(i)
    h, k, a, c, toe = joints(i)
    p = Pen(g)
    ax = (a - k).normalized()
    out = t.cross(ax).normalized()                        # side of the tibia facing away from the body
    if out.dot(d) < 0:
        out = -out
    ball(g, k, 0.17, "aubergine_dark", 18, lv=1)
    L = (a - k).length
    segment_shell(g, k + ax * 0.10, a - ax * 0.10, 0.20, 0.12, "pearl", 1.16, 22)
    ridge(g, k + ax * 0.22, a - ax * 0.35, out, 0.17, 0.09, 0.15, "aubergine")
    for z in (0.40, 1.10, 1.95):
        rr = 0.20 + (0.12 - 0.20) * z / L
        p.band(k, ax, rr * 1.10, rr * 1.18, z, z + 0.06, "aubergine_dark", 22, lv=1)
    L2 = ((a - ax * 0.35) - (k + ax * 0.22)).length

    def crest(z):
        t_ = min(max((z - 0.22) / L2, 0.0), 1.0)
        w = 0.17 + (0.09 - 0.17) * t_
        return k + ax * z + out * (0.15 * (0.6 + 0.4 * math.sin(math.pi * t_)) + w * 0.275 + 0.008)
    vein(g, [crest(z) for z in (0.32, 0.70, 1.10, 1.50, L - 0.45)], 0.022, lv=1)
    # crystal spurs on the outer edge
    for z, hh in ((0.75, 0.22), (1.45, 0.17), (2.35, 0.13)):
        if z > L - 0.3:
            continue
        crystal(g, crest(z) - out * 0.02, (out - ax * 0.55).normalized(), 0.040, hh, "glow_pink", 5, 1, "glow_rose")
    # ankle drum
    p.drum(a, t, 0.14, 0.24, "safety", 22, 1, lv=2)
    for e in (-1, 1):
        p.lathe(a + t * e * 0.12, t * e, [(0.12, 0.0), (0.10, 0.025), (0, 0.035)], "bone", 16, lv=1)
    p.hose([k + t * 0.20 + ax * 0.10, k + ax * (L * 0.5) + t * 0.18 - out * 0.06, a + t * 0.14 - ax * 0.12], 0.024, "aubergine_dark", 0.2, 8, lv=0)


def foot(r, g, i):
    s, row, hip, d, t = leg_frame(i)
    h, k, a, c, toe = joints(i)
    p = Pen(g)
    ball(g, a, 0.11, "aubergine_dark", 16, lv=1)
    ax = (c - a).normalized()
    segment_shell(g, a + ax * 0.06, c, 0.12, 0.10, "aubergine", 1.12, 18)
    p.band(a, ax, 0.115, 0.135, 0.18, 0.23, "bone", 18, lv=1)
    # claw: a big pink crystal from the tarsus to the ground, two bone side claws
    p.lathe(c, (toe - c), [(0.11, -0.04), (0.12, 0.02), (0.09, 0.06), (0.06, 0.07)], "pearl", 18, lv=2)
    crystal(g, c + (toe - c).normalized() * 0.02, toe - c, 0.075, (toe - c).length - 0.02, "glow_pink", 6, 2, "glow_rose")
    for e in (-1, 1):
        q = c + t * e * 0.06
        tip = toe + t * e * 0.20 - d * 0.10 + Vector((0, 0.07, 0))
        p.bar([q, q.lerp(tip, 0.5) + t * e * 0.03 + Vector((0, 0.03, 0)), tip], 0.028, "bone", 0.05, 6, lv=1)
        crystal(g, tip, (tip - q).normalized(), 0.022, 0.06, "bone", 5, 0)


# ------------------------------------------------------------------ plates and crystals
def plate_geo(k, s):
    """(fn(u, v) -> point, z front, z rear) of plate pair k; u from the outer edge to the spine, v from front to rear."""
    zf, zr = PLATES[k]

    def fn(u, v):
        a = A_OUT + (A_IN - A_OUT) * u
        sc = 0.10 * math.sin(math.pi * u) ** 0.7 * (1 if k < 3 else 0.6)
        z = zf + (zr - zf) * v - sc * v ** 3
        off = 0.050 + 0.110 * v ** 1.3 + 0.020 * math.sin(math.pi * u)
        q = BODY.at(z, a if s > 0 else 180 - a, off)
        return q
    return fn, zf, zr


def plate_pivot(k, s):
    fn, zf, zr = plate_geo(k, s)
    return fn(1.0, 0.45)


def plate(r, g, k, s):
    fn, zf, zr = plate_geo(k, s)
    patch(g, numeric(fn), 14, 9, 0.060, "aubergine")
    if r.lod < 2:
        # rims: pearl along the outer and the rear edge, a pink vein across the plate
        rim = [fn(0.0, v / 10) for v in range(11)]
        g.add(K.geo_sweep(rim if r.lod == 0 else rim[::2], circle(0.040, 7 if r.lod == 0 else 4)), None, "pearl", keep=True)
        rear = [fn(u / 12, 1.0) for u in range(13)]
        g.add(K.geo_sweep(rear if r.lod == 0 else rear[::3], circle(0.034, 7 if r.lod == 0 else 4)), None, "pearl", keep=True)
    n = lambda u, v: (Vector(fn(u, v)) - BODY.at(zf + (zr - zf) * v, (A_OUT + (A_IN - A_OUT) * u) if s > 0 else 180 - (A_OUT + (A_IN - A_OUT) * u), 0.0)).normalized()
    path = [(0.08, 0.30), (0.28, 0.42), (0.50, 0.40), (0.70, 0.52), (0.88, 0.50)]
    vein(g, [Vector(fn(u, v)) + n(u, v) * 0.034 for u, v in path], 0.020, lv=1)
    for u0, v0, u1, v1 in ((0.28, 0.42, 0.36, 0.80), (0.70, 0.52, 0.62, 0.86)):
        vein(g, [Vector(fn(u, v)) + n(u, v) * 0.034 for u, v in ((u0, v0), ((u0 + u1) / 2 + 0.03, (v0 + v1) / 2), (u1, v1))], 0.014, lv=0)
    # little scutes along the outer rim
    for j in range(4 if r.lod == 0 else 0):
        v = 0.15 + 0.22 * j
        q = Vector(fn(0.06, v)) + n(0.06, v) * 0.04
        crystal(g, q, n(0.06, v) - Vector((0, 0, 0.6)), 0.030, 0.10, "bone", 5, 0)
    # hinge knuckles on the spine edge
    p = Pen(g)
    for v in (0.15, 0.75):
        q = Vector(fn(1.0, v))
        p.tube(q - Vector((0, 0, 0.11)), q + Vector((0, 0, 0.11)), 0.045, "bone", 12, lv=1)


CLUSTER_AT = [(1, -1, 0.42, 0.55), (1, 1, 0.42, 0.55), (2, -1, 0.40, 0.50), (2, 1, 0.40, 0.50), (3, -1, 0.42, 0.45), (3, 1, 0.42, 0.45)]
CLUSTER_SIZE = (0.52, 0.52, 0.60, 0.60, 0.50, 0.50)


def cluster_base(j):
    k, s, u, v = CLUSTER_AT[j]
    fn, zf, zr = plate_geo(k, s)
    q = Vector(fn(u, v))
    a = A_OUT + (A_IN - A_OUT) * u
    nrm = BODY.normal(zf + (zr - zf) * v, a if s > 0 else 180 - a)
    return q + nrm * 0.03, nrm


# ------------------------------------------------------------------ head parts
def ring(r, g):
    """Dissolving ring in the face: pearl rim with pink teeth pointing inwards, turns about z."""
    c = RING_C
    shell(g, c, Z, [(0.50, -0.06, "aubergine"), (0.62, -0.07, "pearl"), (0.68, -0.03, "pearl"), (0.68, 0.04, "pearl_shade"),
                    (0.60, 0.08, "aubergine_dark"), (0.50, 0.07, "aubergine_dark"), (0.47, 0.00, "aubergine_dark")], 48)
    for k in range(10):
        a = 360 * k / 10
        sector(g, c, Z, [(0.672, -0.02), (0.69, -0.015), (0.69, 0.025), (0.672, 0.03)], a - 9, a + 9, "glow_pink", 2, lv=1)
        ca, sa = math.cos(math.radians(a + 18)), math.sin(math.radians(a + 18))
        crystal(g, c + Vector((ca * 0.48, sa * 0.48, 0.02)), Vector((-ca, -sa, 0.35)), 0.040, 0.18, "glow_pink" if k % 2 else "rose_quartz", 5, 1, "glow_rose")


def field_core(r, g):
    c = RING_C + Vector((0, 0, -0.02))
    p = Pen(g)
    p.lathe(c, Z, [(0, 0.0), (0.36, 0.0), (0.33, 0.06), (0.22, 0.12), (0, 0.15)], "glow_pink", 32, lv=2)
    p.lathe(c + Vector((0, 0, 0.10)), Z, [(0.14, 0.0), (0.08, 0.05), (0, 0.06)], "glow_rose", 20, lv=1)
    for k in range(6):
        a = math.radians(60 * k)
        crystal(g, c + Vector((math.cos(a) * 0.24, math.sin(a) * 0.24, 0.02)), Vector((math.cos(a) * 0.3, math.sin(a) * 0.3, 1)), 0.030, 0.12,
                "glow_rose", 5, 0)


def mandible(r, g, s):
    q = Vector((s * 0.70, 1.72, 4.36))
    pts = [q, Vector((s * 0.98, 1.58, 4.80)), Vector((s * 0.86, 1.44, 5.14)), Vector((s * 0.50, 1.36, 5.32)), Vector((s * 0.20, 1.38, 5.30))]
    limb(g, [(p.x, p.y, p.z, w, h) for p, w, h in zip(pts, (0.30, 0.30, 0.24, 0.15, 0.05), (0.30, 0.28, 0.22, 0.13, 0.05))], "pearl", 4, 2, 0.45, lv=2)
    limb(g, [(p.x, p.y + 0.10, p.z, w, 0.07) for p, w in zip(pts[:4], (0.20, 0.24, 0.18, 0.09))], "aubergine", 4, 2, 0.45, lv=1)
    # inner teeth: pink crystals pointing inwards
    for t in (0.30, 0.45, 0.60, 0.75):
        i = int(t * (len(pts) - 1))
        f = t * (len(pts) - 1) - i
        c = pts[i].lerp(pts[i + 1], f)
        inward = Vector((-s, 0, 0.2)).normalized()
        crystal(g, c + inward * 0.06, inward + Vector((0, -0.2, 0)), 0.035, 0.13, "glow_pink", 5, 1, "glow_rose")
    Pen(g).drum(q, Y, 0.20, 0.10, "safety", 22, lv=1)
    vein(g, [p + Vector((0, 0.15, 0)) for p in pts[:4]], 0.020, lv=1)


def palp(r, g, s, i):
    pts = [Vector((s * 0.42, 1.45, 4.22)), Vector((s * 0.52, 1.05, 4.62)), Vector((s * 0.44, 0.78, 5.02)), Vector((s * 0.36, 0.72, 5.18))]
    a, b = pts[i], pts[i + 1]
    p = Pen(g)
    ball(g, a, 0.075 - 0.02 * i, "safety" if i == 0 else "bone", 14, lv=1)
    p.lathe(a, b - a, [(0.06 - 0.015 * i, 0.0), (0.075 - 0.02 * i, (b - a).length * 0.3), (0.05 - 0.012 * i, (b - a).length)], "pearl" if i == 0 else "aubergine", 14, lv=2)
    p.band(a, b - a, 0.065 - 0.015 * i, 0.078 - 0.018 * i, (b - a).length * 0.62, (b - a).length * 0.62 + 0.03, "bone", 14, lv=0)
    if i == 1:
        crystal(g, b, (b - a) + Vector((0, -0.3, 0)), 0.035, 0.12, "glow_pink", 5, 1, "glow_rose")


ANTENNA = [Vector((0.30, 2.80, 4.22)), Vector((0.40, 3.25, 4.62)), Vector((0.66, 3.58, 4.95)), Vector((1.04, 3.70, 5.18)), Vector((1.42, 3.58, 5.28))]


def antenna(r, g, s, i):
    pts = [mir(p, s) for p in ANTENNA]
    p = Pen(g)
    if i == 0:
        ball(g, pts[0], 0.065, "safety", 14, lv=1)
        line = pts[0:3]
        ra = 0.042
    else:
        ball(g, pts[2], 0.040, "bone", 12, lv=1)
        line = pts[2:5]
        ra = 0.030
    path = smooth([tuple(q) for q in line], 4 if r.lod == 0 else 2)
    g.add(K.geo_sweep(path, circle(ra, 8 if r.lod == 0 else 5)), None, "aubergine" if i == 0 else "pearl", keep=True)
    for t in (0.3, 0.6, 0.9):
        q = Vector(path[int(t * (len(path) - 1))])
        nxt = Vector(path[min(len(path) - 1, int(t * (len(path) - 1)) + 1)])
        p.band(q, nxt - q, ra * 0.95, ra * 1.35, -0.015, 0.015, "bone", 10, lv=0)
    if i == 1:
        ball(g, pts[4], 0.060, "glow_pink", 14, lv=2)
        crystal(g, pts[4], pts[4] - pts[3], 0.030, 0.12, "glow_rose", 5, 0)


def gill(r, g, s, j):
    z = GILLS[j]
    f = Pen(g, BODY.frame(z, 0 if s > 0 else 180, 0.030))
    # flap hinged at its front edge (u = forward, v = up, w = out)
    f.plate([(0.02, -0.02), (0.02, 0.22), (-0.20, 0.20), (-0.30, 0.10), (-0.26, -0.01)], 0.0, 0.035, "pearl", 0.012, lv=2)
    f.plate([(0.0, 0.03), (0.0, 0.17), (-0.17, 0.15), (-0.24, 0.08), (-0.20, 0.02)], 0.035, 0.050, "aubergine", 0.006, lv=1)
    f.tube((0.02, -0.02, 0.02), (0.02, 0.22, 0.02), 0.025, "bone", 10, lv=1)


def gill_pivot(s, j):
    return BODY.frame(GILLS[j], 0 if s > 0 else 180, 0.030) @ Vector((0.02, 0.10, 0.02))


def tail_segment(r, g, i):
    a = TAIL[i]
    b = TAIL[i + 1]
    ra = (0.30, 0.23, 0.17)[i]
    p = Pen(g)
    ball(g, a, ra * 0.95, "safety" if i == 0 else "aubergine_dark", 18, lv=1)
    L = (b - a).length
    prof = [(ra * 0.85, -0.02), (ra, L * 0.25), (ra * 0.92, L * 0.70), (ra * 0.80, L + 0.04)]
    p.lathe(a, b - a, prof, "aubergine", 20, lv=2)
    p.band(a, b - a, ra * 0.86, ra * 1.04, L * 0.70, L * 0.70 + 0.06, "pearl", 20, lv=1)
    p.band(a, b - a, ra * 0.88, ra * 1.02, L * 0.40, L * 0.40 + 0.03, "glow_pink", 20, lv=0)
    for e in (-1, 1):
        crystal(g, a + (b - a) * 0.45 + Vector((e * ra * 0.80, ra * 0.4, 0)), Vector((e, 0.8, -0.5)), 0.030, 0.12, "bone", 5, 0)
    if i == 2:
        crystal(g, b - (b - a).normalized() * 0.02, Vector((0, 1, -0.25)), 0.11, 0.42, "glow_pink", 6, 2, "glow_rose")
        for e in (-1, 1):
            crystal(g, b + Vector((e * 0.05, -0.02, 0.02)), Vector((e * 0.6, 0.8, -0.3)), 0.05, 0.22, "rose_quartz", 5, 1, "glow_rose")


# ------------------------------------------------------------------ stage parts
def crystal_pods(r, g):
    """Stage 1 (12000 m3): two pearl storage pods on the flanks between the middle and rear legs."""
    for s in (-1, 1):
        c = Vector((s * 2.24, 2.22, -1.30))
        prof = [(0, -0.56), (0.12, -0.54), (0.22, -0.46), (0.30, -0.30), (0.33, -0.08), (0.33, 0.12), (0.29, 0.32), (0.20, 0.46), (0.10, 0.53), (0, 0.55)]
        blob(g, c, Z, prof, "pearl", 26)
        for z in (-0.32, -0.02, 0.28):
            blob(g, c + Vector((0, 0, z)), Z, [(0.30, -0.025), (0.345, -0.012), (0.345, 0.012), (0.30, 0.025)], "aubergine", 26, lv=1)
        for a in (20, 70) if s > 0 else (110, 160):
            sector(g, c, Z, [(0.318, -0.27), (0.338, -0.26), (0.338, -0.06), (0.318, -0.05)], a - 16, a + 16, "glow_pink", 3, lv=1)
            sector(g, c, Z, [(0.318, 0.03), (0.338, 0.04), (0.338, 0.24), (0.318, 0.25)], a - 16, a + 16, "glow_pink", 3, lv=1)
        crystal(g, c + Vector((0, 0, 0.52)), Z, 0.06, 0.16, "glow_pink", 5, 1, "glow_rose")
        p = Pen(g)
        for z in (-0.22, 0.22):
            top = BODY.at(c.z + z, 0 if s > 0 else 180, 0.0)
            p.bar([(top.x - s * 0.05, 2.62, c.z + z), (c.x - s * 0.06, 2.62, c.z + z), (c.x + s * 0.10, 2.56, c.z + z)], 0.032, "bone", 0.06, 6, lv=1)
            p.bar([(top.x - s * 0.04, 1.88, c.z + z), (c.x - s * 0.08, 1.86, c.z + z), (c.x + s * 0.10, 1.90, c.z + z)], 0.030, "bone", 0.06, 6, lv=1)


def big_store(r, g):
    """Stage 2 (24000 m3): big crystal sac on the abdomen behind the plates."""
    c = Vector((0, 3.40, -2.86))
    prof = [(0, -0.50), (0.20, -0.47), (0.36, -0.37), (0.46, -0.21), (0.50, 0.0), (0.47, 0.22), (0.38, 0.38), (0.22, 0.49), (0, 0.52)]
    blob(g, c, Z, prof, "pearl", 30, (1.55, 1.0))
    for z in (-0.30, -0.10, 0.10, 0.30):
        rr = 0.47 if abs(z) < 0.2 else 0.40
        blob(g, c + Vector((0, 0, z)), Z, [(rr * 0.98, -0.03), (rr * 1.05, -0.015), (rr * 1.05, 0.015), (rr * 0.98, 0.03)], "aubergine", 28, (1.55, 1.0), lv=1)
    blob(g, c + Vector((0, 0.44, -0.02)), Y, [(0, 0.0), (0.30, 0.0), (0.28, 0.03), (0.16, 0.06), (0, 0.07)], "glow_pink", 28, (1.5, 1.2), lv=2)
    for k in range(5):
        a = math.radians(-60 + 30 * k)
        crystal(g, c + Vector((math.sin(a) * 0.48, 0.32 + 0.06 * math.cos(a), -0.10 + 0.08 * (k % 2))), Vector((math.sin(a) * 0.8, 1, 0.1)),
                0.06, 0.30 - 0.05 * abs(k - 2), "glow_pink", 6, 1, "glow_rose")
    p = Pen(g)
    for z in (-0.30, 0.26):
        p.bar([(-0.72, 3.02, c.z + z), (-0.70, 3.40, c.z + z), (0, 3.96, c.z + z), (0.70, 3.40, c.z + z), (0.72, 3.02, c.z + z)], 0.040, "bone", 0.10, 8, lv=1)
    for e in (-1, 1):
        f = Pen(g, trs(c + Vector((e * 0.735, 0.02, 0)), (0, 0, 0)))
        f.lathe((0, 0, 0), (e, 0.1, 0), [(0.20, 0.0), (0.18, 0.05), (0.10, 0.08), (0, 0.085)], "glow_pink", 22, lv=1)
        f.ring((0, 0, 0), (e, 0.1, 0), 0.19, 0.24, -0.02, 0.04, "safety", 22, lv=1)


def wings(r, g):
    """Stage 3 (swath 22 m, r 3.5, H4): two emitter wings flanking the face."""
    p = Pen(g)
    for s in (-1, 1):
        root = Vector((s * 0.92, 1.78, 4.05))
        c = Vector((s * 1.62, 1.55, 4.42))
        limb(g, [(root.x, root.y, root.z, 0.24, 0.20), (s * 1.25, 1.66, 4.22, 0.22, 0.18), (c.x - s * 0.18, c.y, c.z - 0.06, 0.20, 0.17)], "pearl", 3, 2, 0.45, lv=2)
        limb(g, [(root.x, root.y + 0.11, root.z, 0.12, 0.06), (s * 1.25, 1.77, 4.22, 0.12, 0.05)], "glow_pink", 2, 1, lv=1)
        shell(g, c, Z, [(0.30, -0.14, "aubergine_dark"), (0.40, -0.15, "aubergine"), (0.46, -0.10, "pearl"), (0.46, 0.04, "pearl"), (0.40, 0.08, "aubergine"),
                        (0.32, 0.06, "aubergine_dark"), (0.30, -0.04, "aubergine_dark")], 40)
        p.lathe(c + Vector((0, 0, -0.10)), Z, [(0, 0.0), (0.30, 0.0), (0.28, 0.04), (0, 0.05)], "graphite_dark", 30, lv=2)
        p.lathe(root, (s, 0.2, 0.3), [(0.22, 0.0), (0.20, 0.10), (0.15, 0.16)], "safety", 20, lv=1)


def wing_wheel(r, g, s):
    c = Vector((s * 1.62, 1.55, 4.42 + 0.05))
    p = Pen(g)
    p.lathe(c, Z, [(0, 0.0), (0.26, 0.0), (0.24, 0.04), (0.12, 0.07), (0, 0.08)], "glow_pink", 28, lv=2)
    for k in range(6):
        a = math.radians(60 * k)
        crystal(g, c + Vector((math.cos(a) * 0.30, math.sin(a) * 0.30, 0.0)), Vector((math.cos(a) * 0.4, math.sin(a) * 0.4, 1)), 0.035, 0.14,
                "glow_rose" if k % 2 else "glow_pink", 5, 1)
    p.ring(c + Vector((0, 0, -0.02)), Z, 0.28, 0.33, 0.0, 0.05, "bone", 30, lv=1)


# ------------------------------------------------------------------ assembly
def build(r):
    b = r.part("Rumpf", pivot=(0, 2.4, 0))
    body(r, b), head(r, b), saddle(r, b)

    yoke(r, r.part("Lenker", YOKE, b))
    ring(r, r.part("Ring", RING_C, b))
    field_core(r, r.part("Feldkern", RING_C + Vector((0, 0, -0.02)), b))
    for s, t in ((-1, "L"), (1, "R")):
        mandible(r, r.part("Mandibel_" + t, Vector((s * 0.70, 1.72, 4.36)), b), s)
        parent = b
        for i in range(2):
            pts = [Vector((s * 0.42, 1.45, 4.22)), Vector((s * 0.52, 1.05, 4.62))]
            parent = r.part(f"Taster_{t}{i}", pts[i], parent)
            palp(r, parent, s, i)
        a0 = r.part(f"Antenne_{t}0", mir(ANTENNA[0], s), b)
        antenna(r, a0, s, 0)
        antenna(r, r.part(f"Antenne_{t}1", mir(ANTENNA[2], s), a0), s, 1)
        for j in range(3):
            gill(r, r.part(f"Kieme_{t}{j}", gill_pivot(s, j), b), s, j)
    for i in range(6):
        hip, k, a, c, toe = joints(i)
        g = r.part(f"Bein{i}", hip, b)
        femur(r, g, i)
        g2 = r.part(f"Knie{i}", k, g)
        tibia(r, g2, i)
        foot(r, r.part(f"Fuss{i}", a, g2), i)
    for k in range(4):
        for s in (-1, 1):
            n = 2 * k + (0 if s < 0 else 1)
            plate(r, r.part(f"Panzer{n}", plate_pivot(k, s), b), k, s)
    for j in range(6):
        k, s, u, v = CLUSTER_AT[j]
        base, nrm = cluster_base(j)
        cluster(r, r.part(f"Kristall{j}", base, f"Panzer{2 * k + (0 if s < 0 else 1)}"), base, nrm + Vector((0, 0.6, 0)), CLUSTER_SIZE[j], 0.7 * j)
    parent = b
    for i in range(3):
        parent = r.part(f"Schwanz{i}", TAIL[i], parent)
        tail_segment(r, parent, i)

    crystal_pods(r, r.part("Kristallspeicher", (0, 2.22, -1.30), b, stage=1))
    big_store(r, r.part("Grossspeicher", (0, 3.40, -2.86), b, stage=2))
    w = r.part("Feldschwingen", (0, 1.78, 4.05), b, stage=3)
    wings(r, w)
    for s, t in ((-1, "L"), (1, "R")):
        wing_wheel(r, r.part("Feldrad_" + t, Vector((s * 1.62, 1.55, 4.47)), w), s)

    motions(r)
    r.anchor("Sitzpunkt", SEAT_POINT, b)
    r.anchor("Augpunkt", SEAT_POINT + Vector((0, 0.78, 0.10)), b)
    for s, t in ((-1, "L"), (1, "R")):
        r.anchor("Hand_" + t, mir(GRIP, s) + Vector((0, 0, 0.07)), "Lenker")
        r.anchor("Fuss_" + t, Vector((s * 0.56, 3.70, 0.84)), b)
    r.anchor("Feldpunkt", RING_C + Vector((0, 0, 0.20)), b)
    r.anchor("Kamerapunkt", (0, 5.6, -3.0), b)
    for i in range(6):
        r.anchor(f"Krallenpunkt{i}", joints(i)[4], f"Fuss{i}")


# Signals of the game's vehicle rig (Vehicles/VehicleRig.cs)
ALWAYS, RIDDEN, PARKED, SPEED, STEER, THROTTLE, BRAKE, BOOST, DIG = "Always", "Ridden", "Parked", "Speed", "Steer", "Throttle", "Brake", "Boost", "Dig"
GAIT = 1.0 / 6.0                       # phase step between legs (Bein0..5): a ripple gait, two legs swing together
SWING, LIFT, FLEX, ANKLE_TURN = 18, 6, 8, -6      # degrees at full speed


def motions(r):
    """Axis, range and hint per moving part, plus the suggested rows (move, amount, signal[, ease, rate, delay, mirror]) for
    Vehicles/VehicleMotions.cs. Leg rows use rate 0.8 and delay 1/6: the phase of leg i is i/6 (single rows keep the
    phase of their number), so Bein0 and Bein3, Bein1 and Bein4, Bein2 and Bein5 swing together."""
    def m(name, kind, axis, lo, hi, hint, drive=()):
        r.motion(name, kind, axis, lo, hi, hint, [d[:3] for d in drive])
        for row, d in zip(r.motions[name]["drive"], drive):
            for key, value in zip(("ease", "rate", "delay", "mirror", "axis"), d[3:]):
                if value is not None:
                    row[key] = [round(c, 4) + 0.0 for c in value] if key == "axis" else value

    for i in range(6):
        s, row, hip, d, t = leg_frame(i)
        side = "left" if s < 0 else "right"
        m(f"Bein{i}", "turn", Y, -14, 14, f"hip of the {('rear', 'middle', 'front')[row]} {side} leg (pivot = hip, rest = standing). Set 'Bein*' "
          "with mirror=true: + swings the claw forward on both sides. Swings with the walking speed in a ripple (phase i/6); the "
          "second row (own axis = the knee axis of this leg, + lifts the leg) raises the claw on the forward swing. The older code "
          "(VehicleBay.AnimateHeavy without a table) swings every Bein* about its local x by up to 18 degrees instead",
          [("Sway", SWING, SPEED, 6, 0.8, GAIT, True), ("Sway", LIFT, SPEED, 6, 0.8, GAIT, None, tuple(t)), ("Turn", 6, STEER, 4, None, None, True)])
        m(f"Knie{i}", "turn", t, -20, 15, "knee (axis = the knee drum), + swings the shin outwards and up, - folds it in. Sways with the hip "
          "(same phase): the claw clears the ground on the forward swing",
          [("Sway", FLEX, SPEED, 6, 0.8, GAIT), ("Turn", -6, DIG, 2)])
        m(f"Fuss{i}", "turn", t, -15, 15, "ankle (axis = the ankle drum), + turns the claw outwards; keeps the claw pointing down",
          [("Sway", ANKLE_TURN, SPEED, 6, 0.8, GAIT), ("Turn", 6, DIG, 2)])
    for k in range(8):
        s = -1 if k % 2 == 0 else 1
        m(f"Panzer{k}", "turn", Z, 0 if s > 0 else -10, 10 if s > 0 else 0, "carapace plate (even = left, odd = right) on its hinge beside the "
          "spine; + (R) / - (L) lifts the outer edge. Set 'Panzer*' with mirror=true: breathes in a wave from front to rear, vents while digging",
          [("Sway", 2.5, ALWAYS, None, 0.35, 0.12, True), ("Turn", 7, DIG, 2, None, None, True), ("Turn", 2, RIDDEN, 2, None, None, True)])
    for j in range(6):
        m(f"Kristall{j}", "scale", Y, 0.9, 1.3, "crystal cluster on a plate (pivot = its socket), glows and swells while digging, shrinks a little "
          "while parked", [("Swell", 0.22, DIG, 1.5), ("Swell", 0.05, RIDDEN, 2), ("Swell", -0.06, PARKED, 1)])
    m("Ring", "spin", Z, 0, 300, "dissolving ring in the face, turns slowly always and fast while digging",
      [("Spin", 20, ALWAYS), ("Spin", 260, DIG, 2)])
    m("Feldkern", "scale", Z, 1, 1.35, "glowing lens inside the ring: swells and spins while digging",
      [("Spin", -40, ALWAYS), ("Spin", -160, DIG, 2), ("Swell", 0.30, DIG, 2)])
    m("Lenker", "turn", Y, -20, 20, "steering yoke on the spine, + steers to the right", [("Turn", 20, STEER, 8)])
    for s, t in ((-1, "L"), (1, "R")):
        m("Mandibel_" + t, "turn", Y, -25 if s < 0 else -8, 8 if s < 0 else 25, "mandible beside the face, + (R) / - (L) opens it outwards; "
          "chews while digging, half open while ridden", [("Turn", 8 * s, RIDDEN, 3), ("Sway", 14 * s, DIG, None, 1.2), ("Turn", -6 * s, PARKED, 2)])
        for i in range(2):
            m(f"Taster_{t}{i}", "turn", X, -20, 20, f"palp segment {i} under the face (chain Taster_{t}0 > 1), + lifts it forwards; set 'Taster_{t}*' "
              "feels about in a delayed wave", [("Sway", 10, ALWAYS, None, 0.6, 0.25), ("Sway", 12, DIG, None, 1.4, 0.25), ("Turn", -10, SPEED, 3)])
        m(f"Antenne_{t}0", "turn", X, -25, 15, "whip antenna root on the brow, + bends it forwards/down; laid back at speed",
          [("Sway", 4, ALWAYS, None, 0.45), ("Turn", -20, SPEED, 3), ("Turn", 6, PARKED, 2)])
        m(f"Antenne_{t}1", "turn", Y, -20, 20, "outer antenna whip, swings sideways; flutters while walking",
          [("Sway", 6 * s, ALWAYS, None, 0.55), ("Sway", 6, SPEED, None, 1.6), ("Turn", 10 * s, STEER, 3)])
        for j in range(3):
            m(f"Kieme_{t}{j}", "turn", Y, -40 if s > 0 else 0, 0 if s > 0 else 40, "gill flap on the flank (hinge = front edge), - (R) / + (L) "
              "opens it; breathes in a row, wide open while digging", [("Sway", -6 * s, ALWAYS, None, 0.35, 0.3), ("Turn", -30 * s, DIG, 3), ("Turn", -12 * s, SPEED, 3)])
    for i in range(3):
        m(f"Schwanz{i}", "turn", Y, -14, 14, "crystal tail segment (chain Schwanz0 > 1 > 2): set 'Schwanz*' wags with a delay while walking, "
          "swings out of the curve", [("Sway", 4, ALWAYS, None, 0.4, 0.2), ("Sway", 8, SPEED, None, 0.8, 0.2), ("Turn", -8, STEER, 3)])
    for s, t in ((-1, "L"), (1, "R")):
        m("Feldrad_" + t, "spin", Z, 0, 360, "emitter wheel of the field wings (stage 3), turns while digging",
          [("Spin", 30 * s, ALWAYS), ("Spin", 300 * s, DIG, 2)])


# ------------------------------------------------------------------ preview and checks
def unity_turns(*rows):
    """One (axis, degrees) for several Unity AngleAxis rows applied in order (PartMotion: later rows multiply from the left)."""
    from mathutils import Quaternion
    q = Quaternion()
    for axis, deg in rows:
        q = Quaternion(Vector(axis).normalized(), math.radians(deg)) @ q        # Unity's AngleAxis is the standard rotation
    axis, angle = q.to_axis_angle()
    return (tuple(axis), math.degrees(angle))


def stride(phase):
    """Walking pose at time `phase` (cycles) of the table's rows at full speed."""
    out = {}
    for i in range(6):
        s, row, hip, d, t = leg_frame(i)
        w = math.sin(2 * math.pi * (phase + GAIT * i))
        out[f"Bein{i}"] = unity_turns(((0, 1, 0), SWING * w * (1 if i % 2 == 0 else -1)), (tuple(t), LIFT * w))
        out[f"Knie{i}"] = FLEX * w
        out[f"Fuss{i}"] = ANKLE_TURN * w
    return out


OPEN = {**{f"Panzer{k}": (-7 if k % 2 == 0 else 7) for k in range(8)}, "Mandibel_R": 22, "Mandibel_L": -22, "Lenker": 18,
        "Taster_R0": 12, "Taster_L0": 12, "Taster_R1": 14, "Taster_L1": 14, "Antenne_R0": -18, "Antenne_L0": -18, "Antenne_R1": 14, "Antenne_L1": -14,
        **{f"Kieme_R{j}": -30 for j in range(3)}, **{f"Kieme_L{j}": 30 for j in range(3)}, "Schwanz0": 8, "Schwanz1": 10, "Schwanz2": 12}
CLOSED = {"Mandibel_R": -8, "Mandibel_L": 8, "Lenker": -20, "Taster_R0": -20, "Taster_L0": -20, "Taster_R1": -20, "Taster_L1": -20,
          "Antenne_R0": 15, "Antenne_L0": 15, "Antenne_R1": -20, "Antenne_L1": 20, "Schwanz0": -14, "Schwanz1": -14, "Schwanz2": -14}
POSES = {
    "offen": dict(turns=OPEN, scales={f"Kristall{j}": (1.25, 1.25, 1.25) for j in range(6)}),
    "zu": dict(turns=CLOSED),
    "schritt": dict(turns={**stride(0.25), "Schwanz0": 6, "Schwanz1": 8, "Schwanz2": 8, "Antenne_R0": -14, "Antenne_L0": -14}),
    "schritt2": dict(turns=stride(0.75)),
    "schritt3": dict(turns=stride(0.0)),
    "arbeit": dict(turns={**stride(0.25), **OPEN}, scales={**{f"Kristall{j}": (1.22, 1.22, 1.22) for j in range(6)}, "Feldkern": (1.3, 1.3, 1.3)}),
}
CLEAR = [(pose, part, others) for pose in ("schritt", "schritt2", "schritt3") for part, others in (
    ("Bein0", ("Rumpf", "Kristallspeicher", "Bein2")), ("Bein1", ("Rumpf", "Kristallspeicher", "Bein3")), ("Bein2", ("Rumpf", "Kristallspeicher", "Bein4")),
    ("Bein5", ("Rumpf", "Feldschwingen", "Bein3")), ("Knie4", ("Rumpf", "Feldschwingen", "Knie2")), ("Knie1", ("Rumpf", "Knie3")),
    ("Fuss4", ("Fuss2", "Feldschwingen")), ("Fuss0", ("Fuss2", "Kristallspeicher")))] + \
    [("offen", p, o) for p, o in (("Panzer1", ("Rumpf", "Panzer3")), ("Panzer2", ("Rumpf", "Panzer0", "Panzer4")), ("Mandibel_R", ("Rumpf", "Ring", "Feldschwingen")),
                                  ("Kieme_R1", ("Rumpf", "Bein3")), ("Taster_R1", ("Rumpf", "Mandibel_R")), ("Antenne_R1", ("Rumpf", "Panzer1")))] + \
    [("zu", p, o) for p, o in (("Mandibel_R", ("Rumpf", "Ring", "Mandibel_L", "Taster_R0")), ("Taster_R1", ("Rumpf", "Taster_L1")), ("Schwanz1", ("Rumpf", "Grossspeicher")),
                               ("Schwanz2", ("Rumpf", "Grossspeicher")))]

# seated figure of 1.8 m (right side, mirrored for the left)
RIDER = {"hip": (0, 4.30, 0.48), "chest": (0, 4.62, 0.62), "head": (0, 4.92, 0.72), "thigh": (0.11, 4.28, 0.55), "knee": (0.36, 4.10, 0.92),
         "ankle": (0.52, 3.80, 0.78), "toe": (0.56, 3.74, 0.92), "shoulder": (0.19, 4.70, 0.66), "elbow": (0.30, 4.48, 0.90), "hand": (0.27, 4.36, 1.24)}
MID = (0, 2.2, 0.5)
SHOTS = (
    ("vorne", dict(target=MID, yaw=218, pitch=20, distance=17.0, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=4, distance=16.0, stage=0)),
    ("hinten", dict(target=MID, yaw=38, pitch=22, distance=17.0, stage=0)),
    ("oben", dict(target=MID, yaw=180, pitch=84, distance=17.0, stage=0)),
    ("gesicht", dict(target=(0, 2.0, 4.4), yaw=200, pitch=10, distance=5.6, stage=0)),
    ("ich", dict(eye=(0, 5.0, 0.45), target=(0, 3.4, 4.0), fov=70, stage=0)),
    ("ausbau", dict(target=MID, yaw=142, pitch=24, distance=17.0, stage=3)),
    ("ausbau_hinten", dict(target=MID, yaw=-36, pitch=26, distance=17.0, stage=3)),
    ("schritt", dict(target=MID, yaw=232, pitch=12, distance=16.0, stage=0, pose="schritt")),
    ("arbeit", dict(target=MID, yaw=210, pitch=14, distance=16.0, stage=3, pose="arbeit")),
    ("zu", dict(target=MID, yaw=40, pitch=16, distance=16.0, stage=0, pose="zu")),
    ("fahrer", dict(target=(0, 2.6, 0.3), yaw=-112, pitch=8, distance=15.0, stage=1, dummy=True)),
    ("unten", dict(target=(0, 1.2, 0.5), eye=(6.5, 0.25, 8.0), fov=40, stage=0)),
    ("bein", dict(target=(3.3, 1.8, 0.2), yaw=250, pitch=8, distance=6.5, stage=0)),
    ("lod1", dict(target=MID, yaw=218, pitch=20, distance=17.0, stage=3, level=1)),
    ("lod2", dict(target=MID, yaw=218, pitch=20, distance=17.0, stage=3, level=2)),
)
RIG = {"seat": list(SEAT_POINT), "fit": "SpawnFitted into 9 x 4.5 x 10 m (uniform scale = height / 4.5)", "legs": 6,
       "legSegments": ["Bein (hip)", "Knie", "Fuss"], "gait": "ripple, phase(i) = i/6, rate 0.8 Hz at full Speed", "clawY": 0.0,
       "stages": {"1": "Kristallspeicher (12000 m3)", "2": "Grossspeicher (24000 m3)", "3": "Feldschwingen + Feldrad_L/R (Schneise 22 m, r 3.5, H4)"},
       "signals": "Always, Ridden, Parked, Speed, Steer, Throttle, Brake, Boost, Dig (VehicleRig); heavy tables use Leans=false"}
