"""f03 giant drill (DrillTank, VehicleKind.GiantDrill): tracked tunnel borer with a telescoping drill head.

Light armour on a graphite frame, petrol deck, orange joints, cyan light, like the hover bike. Two robot-style crawler tracks
(sprocket behind, idler in front, five dual road wheels, two return rollers per side); a raised cab with a commander's
cupola on top, where the game puts the rider (VehicleBay: rider over the centre of the bounds, feet 0.2 m below the top);
the drill rides on a two-stage telescope in a ring housing: cutter crown ("Bohrer"), four counter-rotating cone segments
and the tip. Four outriggers swing down from the hull sides while it digs. Two cooling fans under grilles, two exhaust
stacks with flaps, louvres in the rear grille, two rotating beacons.
Stage parts: Rampenschild (1, ramp profile), Bunkermodul (2, 3000 m3), Grosskrone (3, tube r 5.5 m, turns with the crown),
Plasmamodul (4, hardness H5, 8000 m3).

Unity space, metres, z = driving direction, ground = y 0, origin under the middle of the tracks. The model is built at the
size the game shows (VehicleBay fits DrillTank into 5.5 x 4.5 x 10 m; the old model came out at 4.36 x 4.05 x 9.96 m there).
Conventions: fahrzeug_kit.py. This module also holds the helpers of the heavy vehicles (f04 imports them).
"""
import math

from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import fahrzeug_kit as V
from fahrzeug_kit import (K, X, Y, Z, Hull, Pen, axis_frame, add_faces, bone_frame, circle, fan, limb, outline, patch,  # noqa: F401
                          rounded_rect, sector, shell, trs, turned)
from robot_kit import hexc

NAME = "DrillTank"
CATEGORY = "Vehicles"
DESCRIPTION = ("Riesenbohrer: Kettenfahrzeug mit Teleskop-Bohrkopf (Schneidkrone, vier gegenlaeufige Kegelsegmente, Spitze), "
               "vier Stuetzen, Kuppel fuer den Fahrer, Luefter, Auspuffklappen, Rundumleuchten. Pivot = Boden.")
SIZE = 10.0
OLD_SIZE = (4.36, 4.05, 9.96)          # old model (3.66 x 3.40 x 8.37 m) as the game fits it (x 1.19)
AO_REACH = 0.40
PARTS = ("Bohrer", "Teleskop0", "Teleskop1", "Bohrspitze", "Kettenrad_L", "Kettenrad_R", "Statusleuchte",
         "Rampenschild", "Bunkermodul", "Grosskrone", "Plasmamodul")
ANCHORS = ("Sitzpunkt", "Augpunkt", "Bohrpunkt")

K.PALETTE.update({
    "glow_magenta": (hexc("#F76BDB"), K.CRYSTAL),
    "glow_red": (hexc("#FF5A3C"), K.CRYSTAL),
    "petrol": (hexc("#1F9C9C"), K.PAINTED),
    "petrol_dark": (hexc("#16716F"), K.PAINTED),
    "visor": (hexc("#1C4654"), K.GLASS),
    "plate": (hexc("#F3EFE2"), K.PAINTED),
})


# ====================================================================== helpers shared by the heavy vehicles
class HPen(Pen):
    """Pen whose level-of-detail limits grow with the vehicle (r.detail = 1 for a bike-sized model)."""

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        s = getattr(self.p.tool, "detail", 1.0)
        pts = [m @ Vector(v) for v in geo[0]]
        size = max(max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3))
        if self.lod:
            if self.lod > (lv if lv is not None else 2 if size >= 0.26 * s else 1 if size >= 0.075 * s else 0):
                return
            if self.lod == 2 or size < 0.34 * s:
                bevel = 0.0
        elif bevel and size < 0.045 * s:
            bevel = 0.0
        self.p.add(geo, m, color, bevel, angle, seg, keep=True)

    def ring(self, c, axis, r_in, r_out, z0, z1, color, n=20, chamfer=0.002, lv=None):
        e = 0.0 if self.lod else chamfer
        prof = [(r_out, z0), (r_out, z1 - e), (r_out - e, z1), (r_in, z1), (r_in, z0)] if e else [(r_out, z0), (r_out, z1), (r_in, z1), (r_in, z0)]
        self.put(K.geo_lathe_z(prof, self.p._n(n), closed=True), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def screws(self, c, axis, circle_r, count, r=0.006, color="iron", phase=0.0, skip=()):
        """Ring of screw heads (Pen.screw of the kit, foot seated in the surface); `skip` = numbers left out."""
        m = axis_frame(Vector(c), Vector(axis))
        for i in range(count if self.lod == 0 else 0):
            if i not in skip:
                a = phase + 2 * math.pi * i / count
                self.screw(m @ Vector((math.cos(a) * circle_r, math.sin(a) * circle_r, 0)), axis, r, color)

    def hazard(self, pos, size, count, rot=(0, 0, 0)):
        w, h, t = size
        f = HPen(self.p, self.m @ trs(pos, rot))
        f.box((0, 0, 0), (w, h, t), "graphite_dark", bevel=min(0.01, t * 0.3), lv=1)
        step = (w - h * 0.5) / count
        for i in range(count):
            x = -w / 2 + step * (i + 0.28)
            f.plate([(x, -h * 0.44), (x + step * 0.52, -h * 0.44), (x + step * 0.52 + h * 0.5, h * 0.44), (x + h * 0.5, h * 0.44)],
                    t * 0.3, t * 0.5 + 0.004, "hazard", 0, lv=1)


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


def side_tag(s):
    return "L" if s < 0 else "R"


def disc(pen, c, axis, rows, n=32, lv=2):
    """Closed turned body round `axis` through c; rows (radius, height, colour of the stretch to the next row), closed."""
    shell(pen.p, Vector(c), axis, rows, n, lv)


def hull_core(hull, part, stations, off, ends, color, na=24):
    """Hull.core with sections of its own choice, one list of z per level of detail: close where the hull rounds off, wide
    where it runs straight. Evenly spaced sections cut the round ends off, the skins would hang in the air there. `ends` = (z, z,
    offset) of the round ends: deeper, because the panels bridge the curve in longer steps than this body."""
    lod = part.tool.lod
    zs, na = stations[lod], na if lod == 0 else 16                # 16 keeps a point on the 45 degree corners
    if lod:                                                          # coarse panels sag more
        off, ends = off - 0.010 * lod, (ends[0], ends[1], ends[2] - 0.012 * lod)
    verts = [(p.x, p.y, z) for z in zs for p in (hull.at(z, 360.0 * k / na, off if ends[0] <= z <= ends[1] else ends[2]) for k in range(na))]
    faces = [(i * na + k, i * na + (k + 1) % na, (i + 1) * na + (k + 1) % na, (i + 1) * na + k) for i in range(len(zs) - 1) for k in range(na)]
    faces += [tuple(range(na))[::-1], tuple(range((len(zs) - 1) * na, len(zs) * na))]
    part.add((verts, faces), None, color, keep=True)
    # like Hull.core: the skins seat their hidden rims in the body as it is really drawn
    part.tool.__dict__.setdefault("hull_cores", {}).setdefault((id(hull), lod), []).append(
        BVHTree.FromPolygons([Vector(v) for v in verts], faces, all_triangles=False, epsilon=0.0))


def turned_strip(part, centre, axis, rows, n):
    """Like shell(), but the last row does not close back to the first one: no wall where nobody can look."""
    n = max(10, part._n(n))
    m = axis_frame(centre, axis)
    verts = [tuple(m @ Vector((r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n), h))) for r, h, _ in rows for k in range(n)]
    faces = [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(rows) - 1) for k in range(n)]
    add_faces(part, verts, faces, [rows[i][2] for i in range(len(rows) - 1) for _ in range(n)])


def bolt_ring(pen, c, axis, radius, count, r, color="iron", phase=0.0):
    pen.screws(c, axis, radius, count, r, color, phase)


# ------------------------------------------------------------------ crawler tracks (robot contract, Tools/Blender/roboter)
class Track:
    """Stadium loop of links: sprocket and idler of the same size, `m` links on each straight run, `k` on each half round
    (pi * rc = k * pitch, straight length = m * pitch), so a code scroll of less than a pitch repeats seamlessly."""

    def __init__(self, x, z0, m, k, pitch, t, width):
        self.x, self.z0, self.m, self.k, self.p, self.t, self.w = x, z0, m, k, pitch, t, width
        self.rc = k * pitch / math.pi
        self.z1 = z0 + m * pitch
        self.yc = self.rc + t / 2

    def run(self, upper):
        """(centre, outward, tangent) of the links of a straight run (lower runs forward, upper runs back)."""
        out = []
        for i in range(self.m):
            z = self.z0 + (i + 0.5) * self.p
            if upper:
                out.append((Vector((self.x, self.yc + self.rc, z)), Vector((0, 1, 0)), Vector((0, 0, -1))))
            else:
                out.append((Vector((self.x, self.yc - self.rc, z)), Vector((0, -1, 0)), Vector((0, 0, 1))))
        return out

    def round(self, front):
        out = []
        zc = self.z1 if front else self.z0
        for j in range(self.k):
            a = math.radians(-90 + (j + 0.5) * 180 / self.k)
            o = Vector((0, math.sin(a), math.cos(a) * (1 if front else -1)))
            t = Vector((0, math.cos(a), -math.sin(a) * (1 if front else -1)))
            out.append((Vector((self.x, self.yc, zc)) + o * self.rc, o, t))
        return out


def links(pen, tr, items, cols=("graphite", "iron", "graphite_dark")):
    """Track shoes along `items` (centre, outward, tangent)."""
    lod = pen.lod
    p, t, w = tr.p, tr.t, tr.w
    shoe, pad, horn = cols
    for c, o, tg in items:
        f = HPen(pen.p, bone_frame(c, (1, 0, 0), o, tg))
        f.box((0, 0, 0), (w, t * 0.40, p * 0.90), shoe, bevel=t * 0.10, lv=1)
        f.box((0, t * 0.30, -p * 0.10), (w * 0.94, t * 0.26, p * 0.22), shoe, bevel=t * 0.06, lv=1)
        if lod == 0:
            for e in (-1, 1):
                f.box((e * w * 0.27, -t * 0.27, 0), (w * 0.24, t * 0.16, p * 0.80), pad, bevel=0)
            f.box((0, -t * 0.50, 0), (w * 0.10, t * 0.46, p * 0.42), horn, bevel=0)


def chain(r, owner, tr, T, cols=("graphite", "iron", "graphite_dark")):
    """The four chain parts of one track (robot contract names), children of `owner`."""
    lo = r.part("KetteUnten_" + T, (tr.x, tr.yc - tr.rc, tr.z0), owner)
    up = r.part("KetteOben_" + T, (tr.x, tr.yc + tr.rc, tr.z0), owner)
    fr = r.part("KetteVorn_" + T, (tr.x, tr.yc, tr.z1), owner)
    bk = r.part("KetteHinten_" + T, (tr.x, tr.yc, tr.z0), owner)
    if r.lod < 2:
        links(HPen(lo), tr, tr.run(False), cols)
        links(HPen(up), tr, tr.run(True), cols)
        links(HPen(fr), tr, tr.round(True), cols)
        links(HPen(bk), tr, tr.round(False), cols)
        return
    for part, y in ((lo, tr.yc - tr.rc), (up, tr.yc + tr.rc)):
        HPen(part).box((tr.x, y, (tr.z0 + tr.z1) / 2), (tr.w, tr.t, tr.z1 - tr.z0), cols[0], bevel=0, lv=2)
    prof = [(tr.rc - tr.t / 2, -tr.w / 2), (tr.rc + tr.t / 2, -tr.w / 2), (tr.rc + tr.t / 2, tr.w / 2), (tr.rc - tr.t / 2, tr.w / 2)]
    sector(fr, (tr.x, tr.yc, tr.z1), X, prof, 90, 270, cols[0], 15, lv=2)        # half round in front: 90 = up, 180 = forward
    sector(bk, (tr.x, tr.yc, tr.z0), X, prof, -90, 90, cols[0], 15, lv=2)


def road_wheel(pen, c, r, w, rim="graphite", face="hull", hub="safety", n=32, dual=True, gap=None, out=1, plain=False):
    """Dual road wheel turning about x: two rubber-tyred discs either side of the guide horns, hub with bolts. Only the outer
    face (x sign `out`) gets dish, bolts and hub cap; `plain` drops them (small rollers)."""
    c = Vector(c)
    gap = gap if gap is not None else w * 0.16
    half = (w - gap) / 2
    for e in ((-1, 1) if dual else (0,)):
        o = c + Vector((e * (gap / 2 + half / 2), 0, 0))
        h = half / 2 if dual else w / 2
        # bore below the surface of the hub tube, no wall in it; without the hub (level 2) the faces close on the axis
        bore = r * 0.27 if pen.lod < 2 else 0.0
        rows = [(bore, -h, face), (r * 0.80, -h * 0.70, rim), (r * 0.90, -h, "rubber"), (r, -h * 0.86, "rubber"),
                (r, h * 0.86, "rubber"), (r * 0.90, h, rim), (r * 0.80, h * 0.70, face), (bore, h, face)]
        if plain and pen.lod == 2:                                   # small rollers behind the skirt
            rows = [(bore, -h, face), (r, -h * 0.86, "rubber"), (r, h * 0.86, face), (bore, h, face)]
        turned_strip(pen.p, o, X, rows, n)
        if plain or (dual and e != out):
            continue
        s = out
        # the face is a flat cone (0.80 r, 0.70 h) .. (0.30 r, h): the bolts stand square on it
        lean = Vector((0.5 * r, 0.3 * h)).normalized()
        for k in range(6 if pen.lod == 0 else 0):
            a = math.radians(30 + 60 * k)
            p = o + Vector((s * h * 0.85, math.sin(a) * r * 0.55, math.cos(a) * r * 0.55))
            up = Vector((s * lean.x, math.sin(a) * lean.y, math.cos(a) * lean.y))
            pen.tube(p - up * r * 0.05, p + up * r * 0.025, r * 0.09, "graphite_dark", 8, chamfer=0, open=1, lv=0)
    pen.tube(c - Vector((w * 0.5 + r * 0.04, 0, 0)), c + Vector((w * 0.5 + r * 0.04, 0, 0)), r * 0.30, hub, 20, chamfer=r * 0.03, lv=1)
    if not plain:
        s = out
        pen.tube(c + Vector((s * (w * 0.5 + r * 0.03), 0, 0)), c + Vector((s * (w * 0.5 + r * 0.10), 0, 0)), r * 0.16, "iron", 6, chamfer=0, open=1, lv=0)
        pen.screws(c + Vector((s * (w * 0.5 + r * 0.04), 0, 0)), (s, 0, 0), r * 0.22, 5, r * 0.035)


def sprocket(pen, c, r, w, teeth=11, n=44, color="safety"):
    """Drive sprocket / idler: two toothed rings either side of the horns, a closed drum between them, big hub."""
    c = Vector(c)
    half = w * 0.36
    for e in (-1, 1):
        o = c + Vector((e * (w * 0.08 + half / 2), 0, 0))
        disc(pen, o, X, [(r * 0.25, -half / 2, "graphite"), (r * 0.86, -half / 2, color), (r * 0.92, -half * 0.36, color), (r * 0.92, half * 0.36, color),
                         (r * 0.86, half / 2, "graphite"), (r * 0.25, half / 2, "graphite")], n)
        for k in range(teeth if pen.lod < 2 else 0):
            a = 2 * math.pi * (k + 0.5) / teeth
            d = Vector((0, math.sin(a), math.cos(a)))
            f = HPen(pen.p, bone_frame(o + d * r * 0.93, (1, 0, 0), d, Vector((0, math.cos(a), -math.sin(a)))))
            f.loft([[(-half * 0.42, -r * 0.05, -r * 0.13), (half * 0.42, -r * 0.05, -r * 0.13), (half * 0.42, -r * 0.05, r * 0.13), (-half * 0.42, -r * 0.05, r * 0.13)],
                    [(-half * 0.36, r * 0.07, -r * 0.05), (half * 0.36, r * 0.07, -r * 0.05), (half * 0.36, r * 0.07, r * 0.05), (-half * 0.36, r * 0.07, r * 0.05)]],
                   "iron", 0, lv=1)
        for k in range(5 if pen.lod < 2 else 0):
            a = 2 * math.pi * k / 5
            d = Vector((0, math.sin(a), math.cos(a)))
            pen.tube(o + d * r * 0.55 - Vector((e * half * 0.52, 0, 0)), o + d * r * 0.55 + Vector((-e * half * 0.40, 0, 0)), r * 0.11, "graphite_dark", 12, chamfer=0, open=2, lv=1)
    pen.tube(c - Vector((w * 0.2, 0, 0)), c + Vector((w * 0.2, 0, 0)), r * 0.62, "graphite_dark", 28, chamfer=0, open=3, lv=2)
    for s in (-1, 1):
        o = c + Vector((s * (w * 0.08 + half), 0, 0))
        pen.lathe(o, (s, 0, 0), [(r * 0.40, -0.002), (r * 0.40, r * 0.06), (r * 0.30, r * 0.10), (r * 0.12, r * 0.13), (0, r * 0.13)], "hull", 24, lv=1)
        pen.screws(o + Vector((s * r * 0.08, 0, 0)), (s, 0, 0), r * 0.26, 6, r * 0.03)
        pen.tube(o + Vector((s * r * 0.11, 0, 0)), o + Vector((s * r * 0.16, 0, 0)), r * 0.07, "safety", 6, chamfer=0, open=1, lv=0)


def track_parts(r, owner, tr, T, n_road, road_z, road_r, rollers, roller_r, sprocket_rear=True, cols=("graphite", "iron", "graphite_dark"),
                wheel_cols=("graphite", "hull", "safety")):
    """Wheels and chain of one track; returns the names of the wheel parts (sprocket, idler, road wheels, rollers)."""
    names = []
    yr = tr.yc - tr.rc + tr.t / 2 + road_r
    yt = tr.yc + tr.rc - tr.t / 2 - roller_r
    big = tr.rc - tr.t / 2 - 0.004
    for name, z, drive in (("Kettenrad_" + T, tr.z0 if sprocket_rear else tr.z1, True), ("Leitrad_" + T, tr.z1 if sprocket_rear else tr.z0, False)):
        p = r.part(name, (tr.x, tr.yc, z), owner)
        if drive:
            sprocket(HPen(p), (tr.x, tr.yc, z), big, tr.w, 11, color="safety")
        else:
            road_wheel(HPen(p), (tr.x, tr.yc, z), big, tr.w, *wheel_cols, n=44, out=1 if tr.x > 0 else -1)
        names.append(name)
    for i, z in enumerate(road_z):
        p = r.part(f"Laufrad_{T}{i}", (tr.x, yr, z), owner)
        road_wheel(HPen(p), (tr.x, yr, z), road_r, tr.w, *wheel_cols, out=1 if tr.x > 0 else -1)
        names.append(p.name)
    for i, z in enumerate(rollers):
        p = r.part(f"Stuetzrolle_{T}{i}", (tr.x, yt, z), owner)
        road_wheel(HPen(p), (tr.x, yt, z), roller_r, tr.w * 0.8, *wheel_cols, n=20, plain=True)
        names.append(p.name)
    chain(r, owner, tr, T, cols)
    return names, yr, yt


def beacon(r, owner, name, base, scale=1.0, color="glow_amber"):
    """Rotating warning beacon: the fixed foot goes into `owner`, the turning lens is a part of its own."""
    b = HPen(owner)
    base = Vector(base)
    s = scale
    b.tube(base, base + Vector((0, 0.07 * s, 0)), 0.15 * s, "graphite", 24, chamfer=0.012 * s, lv=1)
    b.ring(base + Vector((0, 0.05 * s, 0)), Y, 0.15 * s, 0.17 * s, 0, 0.03 * s, "safety", 24, lv=1)
    p = r.part(name, base + Vector((0, 0.07 * s, 0)), owner)
    q = HPen(p)
    c = base + Vector((0, 0.07 * s, 0))
    q.lathe(c, Y, [(0, 0), (0.125 * s, 0), (0.125 * s, 0.17 * s), (0.105 * s, 0.24 * s), (0.06 * s, 0.28 * s), (0, 0.29 * s)], "graphite_dark", 24, lv=2)
    # two lit lenses on opposite sides: the turning reads from far away
    for a0 in (0, 180):
        sector(p, c, Y, [(0.120 * s, 0.045 * s), (0.134 * s, 0.05 * s), (0.134 * s, 0.17 * s), (0.120 * s, 0.175 * s)], a0 - 55, a0 + 55, color, 8, lv=2)
        sector(p, c, Y, [(0.098 * s, 0.17 * s), (0.110 * s, 0.18 * s), (0.065 * s, 0.25 * s), (0.055 * s, 0.24 * s)], a0 - 40, a0 + 40, color, 6, lv=1)
    q.tube(c + Vector((0, 0.28 * s, 0)), c + Vector((0, 0.32 * s, 0)), 0.03 * s, "safety", 10, lv=0)
    return p


def fan_unit(r, owner, name, c, radius, blades=7, axis=Y, shroud=True, depth=None, floor=True):
    """Cooling fan in a round shroud with a guard grille; the rotor is a part of its own (turns about `axis`). `floor`: dark
    disc under the shroud, not needed where the shroud stands on a closed deck."""
    b = HPen(owner)
    c = Vector(c)
    ax = Vector(axis)
    d = depth or radius * 0.42
    if shroud:
        b.ring(c - ax * d, ax, radius * 1.02, radius * 1.14, 0, d + radius * 0.06, "graphite", 48, chamfer=radius * 0.02, lv=2)
        b.ring(c + ax * radius * 0.03, ax, radius * 1.08, radius * 1.22, 0, radius * 0.05, "safety", 48, chamfer=radius * 0.015, lv=1)
        b.screws(c + ax * radius * 0.08, ax, radius * 1.15, 12, radius * 0.025)
        if floor:
            b.tube(c - ax * d, c - ax * (d - radius * 0.02), radius * 1.03, "vent", 32, chamfer=0, lv=2)
    # guard: concentric rings and four spokes above the rotor
    g = c + ax * radius * 0.10
    for k, rr in enumerate((0.30, 0.55, 0.80, 1.04)):
        m = axis_frame(g, ax)
        ring = [tuple(m @ Vector((math.cos(2 * math.pi * i / 36) * radius * rr, math.sin(2 * math.pi * i / 36) * radius * rr, 0))) for i in range(36)]
        if b.lod < 2:
            owner.add(K.geo_sweep(ring, circle(radius * 0.018, 6 if b.lod == 0 else 4), caps=False, closed=True), None, "graphite_dark", keep=True)
    for k in range(4 if b.lod < 2 else 0):
        a = math.pi / 4 + k * math.pi / 2
        m = axis_frame(g, ax)
        b.tube(m @ Vector((math.cos(a) * radius * 0.30, math.sin(a) * radius * 0.30, 0)), m @ Vector((math.cos(a) * radius * 1.06, math.sin(a) * radius * 1.06, 0)),
               radius * 0.02, "graphite_dark", 6, chamfer=0, lv=1)
    b.lathe(g, ax, [(0, 0.004), (radius * 0.30, 0.004), (radius * 0.30, -radius * 0.009), (0, -radius * 0.009)], "graphite", 24, lv=1)
    b.lathe(g, ax, [(0, radius * 0.012), (radius * 0.12, radius * 0.012), (radius * 0.10, radius * 0.03), (0, radius * 0.035)], "glow_cyan", 16, lv=1)
    # motor below the rotor, struts into the shroud
    b.lathe(c - ax * d * 0.55, ax, [(0, -d * 0.40), (radius * 0.20, -d * 0.40), (radius * 0.24, -d * 0.20), (radius * 0.17, d * 0.25), (0, d * 0.25)], "hull_dark", 24, lv=2)
    for k in range(3):
        a = 2 * math.pi * k / 3
        m = axis_frame(c - ax * d * 0.55, ax)
        b.tube(m @ Vector((math.cos(a) * radius * 0.2, math.sin(a) * radius * 0.2, 0)), m @ Vector((math.cos(a) * radius * 1.04, math.sin(a) * radius * 1.04, 0)),
               radius * 0.035, "graphite", 8, chamfer=0, lv=1)
    p = r.part(name, c, owner)
    fan(p, c - ax * d * 0.15, ax, radius * 0.24, radius * 0.97, blades, (radius * 0.30, radius * 0.40), (38, 22), "hull", "safety", sweep=-18, thick=0.10)
    HPen(p).lathe(c - ax * d * 0.15, ax, [(0, -radius * 0.08), (radius * 0.26, -radius * 0.08), (radius * 0.27, radius * 0.06), (radius * 0.18, radius * 0.13), (0, radius * 0.15)], "petrol", 28, lv=2)
    HPen(p).screws(c - ax * d * 0.15 + ax * radius * 0.13, ax, radius * 0.1, 3, radius * 0.025, "safety")
    return p


def wedge_tooth(pen, base, out, along, size, color="tooth", tip="chrome"):
    """Carbide pick: a tapered block from `base` along `out`, chisel tip."""
    out, along = Vector(out).normalized(), Vector(along).normalized()
    side = along.cross(out).normalized()
    f = HPen(pen.p, bone_frame(base, side, out, along))
    w, h = size * 0.5, size
    if pen.lod > 1:
        return
    # one body with two colours: two bodies would meet in the same section
    verts = [f.at(p) for y, x, z0, z1 in ((0, 0.5, -0.6, 0.6), (h * 0.6, 0.42, -0.45, 0.35), (h, 0.10, -0.05, 0.05))
             for p in ((-w * x, y, w * z0), (w * x, y, w * z0), (w * x, y, w * z1), (-w * x, y, w * z1))]
    faces = [(3, 2, 1, 0), (8, 9, 10, 11)] + [(k * 4 + i, k * 4 + (i + 1) % 4, k * 4 + 4 + (i + 1) % 4, k * 4 + 4 + i) for k in (0, 1) for i in range(4)]
    add_faces(pen.p, verts, faces, [color, tip] + [color] * 4 + [tip] * 4)


def ladder(pen, top, bottom, width, rungs, color="graphite", rung="iron", across=Z):
    top, bottom = Vector(top), Vector(bottom)
    side = Vector(across).normalized() * width / 2
    for e in (-1, 1):
        pen.tube(bottom + side * e, top + side * e, 0.025, color, 8, lv=1)
    for i in range(rungs):
        p = bottom + (top - bottom) * (i + 0.5) / rungs
        pen.tube(p - side, p + side, 0.016, rung, 6, chamfer=0, lv=0)


def rail(pen, points, r=0.025, color="safety", posts=True):
    pen.hose(points, r, color, 0.08, 8, lv=1)
    if posts:
        for p in points[1:-1]:
            pen.tube((p[0], p[1] - 0.45, p[2]), p, r * 0.8, "graphite", 8, lv=1)


# ====================================================================== the giant drill
TRACK_X = 1.715
TRACK = [Track(s * TRACK_X, -2.36, 25, 9, 0.2094, 0.14, 0.86) for s in (-1, 1)]
ROAD_Z = (-1.46, -0.62, 0.22, 1.06, 1.90)
ROAD_R = 0.27
ROLLERS = (-0.55, 1.45)
ROLLER_R = 0.115

AXIS = Vector((0, 2.02, 0))                 # drill axis (y, x = 0)
HOUSING = (2.80, 4.04)                      # ring housing of the telescope, z
STROKE = 0.48                               # travel of each telescope stage
CROWN_Z = 4.36                              # back face of the cutter crown (retracted)
CUPOLA = Vector((0, 3.80, 1.78))            # cupola on the cab roof (floor of the hatch)
CUPOLA_R = 0.58
HINGE_SCREWS = (7, 8)                        # screws of the cupola ring that would sit inside the hinge block
LEGS = {"VL": (-1, 1.95), "VR": (1, 1.95), "HL": (-1, -2.15), "HR": (1, -2.15)}   # outrigger: side, z
LEG_PIVOT = (2.13, 1.86)                    # |x|, y of the outrigger hinge
LEG_LEN = 1.36                              # arm; the foot hinge sits at LEG_FOOT while stowed
LEG_FOOT = 1.40
LEG_TURN = 150.0                            # arm swing while digging (degrees)
LEG_SLIDE = 0.56                            # telescope travel: the pad reaches the ground
FANS = (Vector((-0.72, 3.24, -1.62)), Vector((0.72, 3.24, -1.62)))
FAN_R = 0.56
STACK = Vector((1.70, 3.78, -2.62))         # top of the right exhaust stack
DOOR = Vector((1.300, 3.06, 1.30))          # hinge foot of the cab door (front edge, outer face)

BODY = Hull([                               # upper hull over the tracks: z, top, waist, bottom, half width, exponents
    (-3.12, 2.78, 2.10, 1.52, 1.80, 4.0, 4.0), (-3.00, 2.96, 2.12, 1.46, 1.94, 5.0, 4.5), (-2.70, 3.02, 2.14, 1.44, 2.00, 5.5, 5.0),
    (0.00, 3.04, 2.16, 1.44, 2.02, 6.0, 5.0), (2.40, 3.04, 2.16, 1.44, 2.02, 6.0, 5.0), (2.78, 2.98, 2.14, 1.46, 1.94, 5.0, 4.5),
    (2.92, 2.82, 2.12, 1.52, 1.78, 4.0, 4.0)])
CAB = Hull([
    (0.30, 3.70, 3.30, 2.90, 1.10, 4.0, 4.0), (0.42, 3.78, 3.30, 2.90, 1.22, 5.0, 4.0), (1.80, 3.80, 3.30, 2.90, 1.24, 5.5, 4.0),
    (2.30, 3.79, 3.30, 2.90, 1.24, 5.5, 4.0)])
BODY_Z = ((-3.10, -3.06, -3.00, -2.93, -2.84, -2.70, -1.20, 0.60, 2.40, 2.53, 2.65, 2.75, 2.81, 2.86, 2.90),       # sections of the
          (-3.10, -3.00, -2.88, -2.70, 0.00, 2.40, 2.64, 2.79, 2.90), (-3.10, -2.96, -2.70, 2.40, 2.77, 2.90))     # cores, per level
CAB_Z = ((0.30, 0.34, 0.38, 0.42, 0.60, 1.10, 1.80, 2.05, 2.30), (0.30, 0.35, 0.42, 1.30, 2.30), (0.30, 0.36, 0.46, 2.255))
SKIN_GRID = (1.0, 0.8, 0.45)                # finer panels on the coarse levels: one long step would cut through the round body below
SKIN_SINK = (0.012, 0.04, 0.06)             # depth of their hidden rims
NOSE = [(2.92, 2.26), (2.92, 2.74), (3.10, 2.78), (3.79, 2.42), (3.79, 2.26)]     # side profile (y, z) of the cab front
SCREEN = (Vector((0, 3.12, 2.77)), Vector((0, 3.77, 2.43)))                       # bottom and top edge of the windscreen


def leg_dir(s, deg):
    """Direction of an outrigger tube: 0 = stowed upright, the angle swings it outwards and down (about z)."""
    a = math.radians(deg)
    return Vector((s * math.sin(a), math.cos(a), 0))


# ------------------------------------------------------------------ hull
def hull(r, body):
    b = HPen(body)
    hull_core(BODY, body, BODY_Z, -0.012, (-2.70, 2.40, -0.030), "graphite_dark")
    # belly between the tracks with the track frames and the axles
    b.box((0, 1.00, 0.20), (2.30, 0.92, 5.80), "graphite", bevel=0.08, lv=2)
    b.box((0, 0.56, 0.20), (1.80, 0.10, 5.20), "graphite_dark", bevel=0.03, lv=1)
    for i in range(7 if r.lod == 0 else 0):
        b.box((0, 0.52, -2.2 + i * 0.73), (1.6, 0.05, 0.08), "iron", bevel=0.01)
    S = BODY.skin
    g, deep = SKIN_GRID[r.lod], SKIN_SINK[r.lod]
    # side armour: three light panels per side, petrol shoulder, orange band at the waist
    for z0, z1 in ((-3.02, -1.18), (-1.12, 0.62), (0.68, 2.84)):
        S(body, z0, z1, -44, 24, "hull", 0.022, deep, corner=0.10, bevel=0.012, res=0.12 * g)
        S(body, z0, z1, 30, 62, "petrol", 0.020, deep, corner=0.08, bevel=0.010, res=0.12 * g)
    fine = 0.16 if r.lod == 0 else 0.08                     # the long bands have to follow the round ends on level 1 as well
    S(body, -3.05, 2.88, 25, 29, "safety", 0.026, deep, corner=0.02, bevel=0.006, res=fine, lv=1)
    S(body, -3.05, 2.88, -50, -46, "safety", 0.026, deep, corner=0.02, bevel=0.006, res=fine, lv=1)
    # deck: petrol plates around the cab and over the engine
    S(body, -3.00, -0.12, 66, 114, "petrol", 0.020, deep, corner=0.10, bevel=0.010, mirror=False, res=0.14 * g)
    S(body, -0.06, 2.82, 66, 80, "petrol", 0.020, deep, corner=0.08, bevel=0.010, res=0.14 * g)
    # light strips in dark recesses along the flanks
    for z0, z1, a in ((-2.70, -1.50, 8), (-0.90, 0.40, 8), (0.90, 2.50, 8)):
        S(body, z0 - 0.03, z1 + 0.03, a - 3.2, a + 3.2, "graphite_dark", 0.034, deep, corner=0.02, bevel=0.0, res=0.13 * g, lv=0)
        S(body, z0, z1, a - 1.8, a + 1.8, "glow_cyan", 0.041, deep, corner=0.012, bevel=0.0, res=0.13 * g, lv=2)
    # skirts over the upper run of the tracks, hanging from the hull
    for s in (-1, 1):
        x = s * 2.165
        side = HPen(body, bone_frame((x, 0, 0), Z, Y, (s, 0, 0)))
        poly = [(-3.00, 1.18), (-2.86, 1.06), (2.98, 1.06), (3.16, 1.22), (3.16, 1.50), (-3.00, 1.50)]
        side.plate(poly, -0.013, 0.03, "hull_shade", 0.014, 2, lv=2)      # 7 mm clear of the track shoes
        side.plate([(-2.95, 1.12), (3.10, 1.12), (3.10, 1.17), (-2.95, 1.17)], 0.029, 0.045, "safety", 0.006, lv=1)
        for i in range(6):
            z = -2.55 + i * 1.08
            side.plate([(z - 0.010, 1.10), (z + 0.010, 1.10), (z + 0.010, 1.48), (z - 0.010, 1.48)], 0.028, 0.040, "graphite_dark", 0, lv=0)
            for y in (1.21, 1.43) if i in (0, 5) else (1.24, 1.40):     # clear of the hazard plates
                side.screw((z + 0.07, y, 0.03), (0, 0, 1), 0.022)
                side.screw((z - 0.07, y, 0.03), (0, 0, 1), 0.022)
        side.hazard((2.80, 1.32, 0.038), (0.42, 0.14, 0.012), 5)
        side.hazard((-2.62, 1.32, 0.038), (0.42, 0.14, 0.012), 5)
        # track frames between the wheels
        tr = TRACK[0 if s < 0 else 1]
        fx = s * (TRACK_X - tr.w / 2 - 0.10)
        b.box((fx - s * 0.02, 0.80, 0.27), (0.14, 0.62, 5.20), "graphite", bevel=0.04, lv=2)
        b.box((s * (TRACK_X - tr.w / 2 - 0.20), 1.18, 0.27), (0.10, 0.16, 5.50), "graphite_dark", bevel=0.02, lv=1)
        for z in ROAD_Z:
            yr = tr.yc - tr.rc + tr.t / 2 + ROAD_R
            b.box((fx - s * 0.0115, yr + 0.18, z), (0.177, 0.36, 0.20), "safety", bevel=0.03, lv=1)
            b.tube((fx, yr, z), (s * (TRACK_X - tr.w * 0.10), yr, z), 0.055, "iron", 12, lv=1)
            b.box((fx - s * 0.02, yr + 0.43, z + 0.18), (0.10, 0.12, 0.42), "graphite_dark", (30, 0, 0), 0.02, lv=0)
        for z in ROLLERS:
            yt = tr.yc + tr.rc - tr.t / 2 - ROLLER_R
            b.tube((fx, yt, z), (s * (TRACK_X - tr.w * 0.10), yt, z), 0.04, "iron", 10, lv=1)
        for z in (tr.z0, tr.z1):
            b.box((fx - s * 0.02, tr.yc, z), (0.16, 0.42, 0.42), "graphite", bevel=0.05, lv=1)
            b.tube((fx, tr.yc, z), (s * (TRACK_X - tr.w * 0.14), tr.yc, z), 0.10, "iron", 14, lv=1)
        # idler tensioner: a strut with a spring
        sx = fx - s * 0.05                                  # inside the track frame
        b.tube((sx, tr.yc + 0.05, tr.z1 - 0.25), (sx, tr.yc + 0.05, tr.z1 - 1.0), 0.05, "chrome", 12, lv=1)
        V.helix(body, (sx, tr.yc + 0.05, tr.z1 - 0.32), (sx, tr.yc + 0.05, tr.z1 - 0.86), 0.075, 0.016, 6, "hazard", 10)
    # nose plate under the drill housing, rear bumper with towing eyes
    b.box((0, 0.80, 3.02), (2.20, 0.46, 0.30), "graphite", bevel=0.06, lv=2)
    b.hazard((0, 0.82, 3.18), (1.8, 0.30, 0.02), 9)
    b.box((0, 0.98, -2.905), (2.28, 0.50, 0.49), "graphite", bevel=0.06, lv=2)            # reaches into the belly
    b.hazard((0, 0.98, -3.155), (1.9, 0.30, 0.02), 9, rot=(0, 180, 0))
    for s in (-1, 1):
        b.bar([(s * 0.72, 0.86, -3.12), (s * 0.72, 0.86, -3.20), (s * 0.72, 1.10, -3.20), (s * 0.72, 1.10, -3.12)], 0.04, "safety", 0.04, 8, lv=1)
    # ladder at the right flank up to the cab door, handrail
    ladder(b, (2.16, 2.60, 1.00), (2.20, 1.10, 1.00), 0.42, 5)
    rail(b, [(1.92, 2.84, 0.52), (1.92, 3.52, 0.52), (1.27, 3.52, 0.52)], 0.025, "safety", posts=False)
    # headlights on the front of the hull, two per side
    for s in (-1, 1):
        for y in (2.62, 2.84):
            c = Vector((s * 1.55, y, 2.94))
            b.tube(c - Vector((0, 0, 0.06)), c + Vector((0, 0, 0.06)), 0.095, "graphite", 20, lv=1)
            b.ring(c + Vector((0, 0, 0.05)), Z, 0.07, 0.10, 0, 0.03, "safety", 20, lv=1)
            b.lathe(c + Vector((0, 0, 0.06)), Z, [(0.072, 0), (0.06, 0.02), (0.03, 0.03), (0, 0.032)], "glow_amber", 20, lv=1)


def deck(r, body):
    """Engine deck: fan grilles, exhaust stacks, louvre grille at the back, tool boxes, antenna socket."""
    b = HPen(body)
    for i, c in enumerate(FANS):                            # the two rings cross in the middle: 5 mm apart in height
        b.ring((c.x, 2.98 + 0.005 * i, c.z), Y, FAN_R * 1.10, FAN_R * 1.34, 0, 0.08, "graphite", 48, chamfer=0.02, lv=2)
        for k in range(4):
            a = math.radians(45 + 90 * k)
            b.box((c.x + math.cos(a) * FAN_R * 1.18, 3.085, c.z + math.sin(a) * FAN_R * 1.18), (0.16, 0.23, 0.16), "safety", (0, -math.degrees(a), 0), 0.02, lv=1)
    # rear face: louvre frame (the slats are parts), tail lights, hazard plate
    b.box((0, 2.30, -3.06), (2.20, 1.10, 0.12), "graphite", bevel=0.04, lv=2)
    b.box((0, 2.30, -3.096), (2.04, 0.94, 0.06), "vent", bevel=0, lv=2)
    for s in (-1, 1):
        b.box((s * 1.55, 2.50, -3.10), (0.46, 0.16, 0.06), "graphite_dark", bevel=0.02, lv=1)
        b.box((s * 1.55, 2.50, -3.135), (0.40, 0.10, 0.03), "glow_red", bevel=0.01, lv=1)
        b.box((s * 1.55, 2.25, -3.12), (0.30, 0.10, 0.04), "glow_amber", bevel=0.01, lv=1)
    # exhaust stacks at the rear corners
    for s in (-1, 1):
        top = mir(STACK, s)
        foot = Vector((top.x, 2.96, top.z))
        b.box((top.x, 3.08, top.z), (0.40, 0.20, 0.40), "graphite", bevel=0.04, lv=1)
        b.tube(foot, top - Vector((0, 0.03 if r.lod < 2 else -0.005, 0)), 0.14, "graphite", 24, lv=2)     # level 2: no collar, the flap sits on the pipe
        b.ring(top - Vector((0, 0.12, 0)), Y, 0.12, 0.17, 0, 0.10, "safety", 24, lv=1)
        b.ring(Vector((top.x, 3.30, top.z)), Y, 0.14, 0.18, 0, 0.12, "chrome", 24, lv=1)
        b.tube(top - Vector((0, 0.04, 0)), top, 0.10, "vent", 20, chamfer=0, lv=1)
        b.tube(top + Vector((0, -0.01, -0.15)), top + Vector((s * 0.09, -0.01, -0.15)), 0.025, "graphite", 8, lv=0)
        # heat shield with slots
        for i in range(4 if r.lod == 0 else 0):
            b.box((top.x + s * 0.143, 3.35 + i * 0.09, top.z), (0.02, 0.05, 0.20), "hull_dark", bevel=0.005)
    # tool boxes on the rear deck corners
    for s in (-1, 1):
        b.box((s * 1.66, 3.12, -1.55), (0.50, 0.26, 1.10), "hull", bevel=0.05, lv=1)
        b.box((s * 1.66, 3.26, -1.55), (0.52, 0.04, 1.12), "safety", bevel=0.015, lv=1)
        for z in (-1.85, -1.25):
            b.box((s * 1.92, 3.14, z), (0.03, 0.08, 0.10), "graphite_dark", bevel=0.01, lv=0)
        b.box((s * 1.66, 3.28, -1.55), (0.36, 0.02, 0.14), "graphite_dark", bevel=0.003, lv=1)
    # cargo hatch between the fans: the material hold (tractor beam outlet on top)
    b.box((0, 3.08, -0.65), (1.30, 0.10, 0.70), "graphite", bevel=0.03, lv=1)
    b.ring((0, 3.12, -0.65), Y, 0.18, 0.26, 0, 0.06, "safety", 24, lv=1)
    b.tube((0, 3.10, -0.65), (0, 3.15, -0.65), 0.18, "glow_cyan", 24, chamfer=0, lv=1)
    b.screws((0, 3.18, -0.65), Y, 0.22, 8, 0.018)
    b.box((0, 3.04, -2.75), (1.6, 0.06, 0.40), "hull_dark", bevel=0.02, lv=1)
    b.tube((-1.18, 2.98, -2.80), (-1.18, 3.12, -2.80), 0.05, "graphite", 12, lv=1)


def cab(r, body):
    """Raised cab: dark core, light panels, slanted windscreen looking over the drill, cupola for the rider."""
    b = HPen(body)
    hull_core(CAB, body, CAB_Z, -0.010, (0.60, 2.30, -0.028), "graphite_dark")
    S = CAB.skin
    g, deep = SKIN_GRID[r.lod], SKIN_SINK[r.lod]
    front = 2.26 if r.lod < 2 else 2.246                     # level 2: clear of the nose plate, coarse panels would cut through its top
    S(body, 0.34, 2.28 if r.lod < 2 else front, 28, 152, "hull", 0.020, deep, corner=0.10, bevel=0.010, mirror=False, res=0.12 * (g if r.lod != 1 else 0.4))
    S(body, 0.34, 2.28, 22, 26, "safety", 0.024, deep, corner=0.02, bevel=0.005, res=0.16 if r.lod == 0 else 0.08, lv=1)
    # left flank: panel and two windows; right flank: door recess, then a window
    S(body, 0.34, 1.10, 158, 238, "hull", 0.020, deep, corner=0.08, bevel=0.010, mirror=False, res=0.10 * g)
    S(body, 1.18, front, 160, 194, "visor", 0.016, deep, corner=0.06, bevel=0.0, mirror=False, res=0.12 * g)
    S(body, 1.18, front, 200, 238, "petrol", 0.020, deep, corner=0.06, bevel=0.010, mirror=False, res=0.12 * g)
    S(body, 0.55, 1.36, -42, 22, "graphite_dark", 0.010, 0.008, corner=0.02, bevel=0.0, mirror=False, res=0.12 * g, lv=2)
    S(body, 1.44, front, -14, 20, "visor", 0.016, deep, corner=0.06, bevel=0.0, mirror=False, res=0.12 * g)
    S(body, 1.44, front, -42, -18, "petrol", 0.020, deep, corner=0.06, bevel=0.010, mirror=False, res=0.12 * g)
    S(body, 0.34, 0.50, -42, 22, "hull", 0.020, deep, corner=0.04, bevel=0.010, mirror=False, res=0.10 * g)
    # nose of the cab with the slanted windscreen
    side = HPen(body, bone_frame((0, 0, 0), Z, Y, X))
    side.plate([(z, y) for y, z in NOSE], -1.21, 1.21, "hull", 0.05, 2, lv=2)
    side.plate([(2.744, 2.90), (NOSE[1][1] + 0.006, 2.92), (NOSE[2][1] + 0.006, 3.10), (2.70, 3.10), (2.62, 2.90)], -1.23, 1.23, "graphite", 0.02, lv=1)
    a, c = SCREEN
    up = (c - a).normalized()
    n = Vector((0, -up.z, up.y))
    if n.z < 0:
        n = -n

    def glass(u, v, lift=0.0):
        return Vector(((u - 0.5) * 2.08, 0, 0)) + a.lerp(c, 0.06 + v * 0.88) + n * lift
    patch(body, lambda u, v: (glass(u, v, 0.012), n), 10, 2, 0.02, "visor")
    if r.lod < 2:
        edge = [tuple(glass(u / 10, 0, 0.03)) for u in range(11)] + [tuple(glass(1, v / 2, 0.03)) for v in range(1, 3)] + \
               [tuple(glass(1 - u / 10, 1, 0.03)) for u in range(1, 11)] + [tuple(glass(0, 1 - v / 2, 0.03)) for v in range(1, 2)]
        body.add(K.geo_sweep(edge, circle(0.032, 6 if r.lod == 0 else 4), caps=False, closed=True), None, "safety", keep=True)
        b.tube(glass(0.5, -0.02, 0.03), glass(0.5, 1.02, 0.03), 0.028, "graphite", 8, lv=1)
    # sun visor and a lamp bar on the front edge of the roof
    b.box((0, 3.82, 2.38), (2.20, 0.05, 0.30), "graphite", (-6, 0, 0), 0.02, lv=1)
    for x in (-0.75, -0.25, 0.25, 0.75):
        b.tube((x, 3.74, 2.42), (x, 3.74, 2.52), 0.055, "graphite", 14, lv=1)
        b.tube((x, 3.74, 2.52), (x, 3.74, 2.53), 0.042, "glow_amber", 14, chamfer=0, lv=1)
    # cupola: ring on the roof, the rider stands in it (the hatch lid is a part)
    c = CUPOLA
    b.ring(c - Vector((0, 0.08, 0)), Y, CUPOLA_R, CUPOLA_R + 0.10, 0, 0.21 if r.lod < 2 else 0.255, "petrol", 48, chamfer=0.02, lv=2)
    b.ring(c + Vector((0, 0.13, 0)), Y, CUPOLA_R - 0.02, CUPOLA_R + 0.12, 0, 0.05, "safety", 48, chamfer=0.015, lv=1)
    b.tube(c - Vector((0, 0.16, 0)), c - Vector((0, 0.14, 0)), CUPOLA_R + 0.01, "graphite_dark", 36, chamfer=0, lv=2)
    for k in range(6):
        ang = math.radians(30 + 60 * k)
        d = Vector((math.sin(ang), 0, math.cos(ang)))
        b.box(c + d * (CUPOLA_R + 0.11) + Vector((0, 0.06, 0)), (0.12, 0.10, 0.10), "graphite", (0, math.degrees(ang), 0), 0.015, lv=0)
        b.box(c + d * (CUPOLA_R + 0.172) + Vector((0, 0.06, 0)), (0.07, 0.05, 0.012), "glow_cyan", (0, math.degrees(ang), 0), 0.0, lv=0)
    b.screws(c + Vector((0, 0.18, 0)), Y, CUPOLA_R + 0.082, 16, 0.016, phase=math.pi / 16, skip=HINGE_SCREWS)
    b.box(c + Vector((0, 0.15, -CUPOLA_R - 0.0825)), (0.46, 0.08, 0.075), "graphite", bevel=0.02, lv=1)
    # back wall of the cab: recessed panel with a vent grille, a hazard plate and a first-aid box
    b.box((0, 3.285, 0.285), (2.00, 0.77, 0.05), "hull", bevel=0.02, lv=2)
    b.box((0, 3.52, 0.255), (1.40, 0.16, 0.02), "graphite_dark", bevel=0.0, lv=1)
    for i in range(7 if r.lod == 0 else 0):
        b.box((-0.54 + i * 0.18, 3.52, 0.245), (0.10, 0.12, 0.012), "vent", bevel=0.0)
    b.hazard((0, 3.12, 0.255), (1.6, 0.12, 0.012), 8, rot=(0, 180, 0))
    b.box((0.70, 3.30, 0.24), (0.30, 0.22, 0.08), "safety", bevel=0.015, lv=1)
    b.box((0.70, 3.30, 0.198), (0.10, 0.03, 0.01), "plate", bevel=0.0, lv=0)
    b.box((0.70, 3.30, 0.195), (0.03, 0.10, 0.01), "plate", bevel=0.0, lv=0)
    # status lamp socket at the rear of the cab roof
    b.tube((0.0, 3.62, 0.48), (0.0, 3.70, 0.48), 0.09, "graphite", 16, lv=1)


def housing(r, body):
    """Ring housing of the telescope on the hull front: petrol drum with orange flanges, bolts, the hydraulics on top."""
    b = HPen(body)
    c0, c1 = HOUSING
    q = lambda z: Vector((0, AXIS.y, z))
    shell(body, q(c0), Z, [(0.80, 0.0, "graphite_dark"), (1.16, 0.0, "graphite"), (1.20, 0.06, "safety"), (1.20, 0.20, "safety"), (1.13, 0.24, "petrol"),
                           (1.13, 1.10, "petrol"), (1.20, 1.14, "safety"), (1.20, 1.30, "safety"), (1.22, 1.34, "hull"), (1.22, 1.46, "hull"),
                           (1.12, c1 - c0, "graphite"), (0.80, c1 - c0, "graphite_dark")], 64)
    for z in (c0 + 0.13, c0 + 1.22):
        for k in range(20 if r.lod == 0 else 0):
            a = 2 * math.pi * (k + 0.5) / 20
            d = Vector((math.cos(a), math.sin(a), 0))
            b.screw(q(z) + d * 1.20, d, 0.026)
    # front face: dark ring with glowing seam
    b.ring(q(c1 - 0.02), Z, 0.74, 1.10, 0, 0.04, "graphite_dark", 56, lv=2)
    b.ring(q(c1 + 0.01), Z, 0.86, 0.92, 0, 0.02, "glow_cyan", 56, lv=1)
    # hazard band, hydraulic cylinders above (feed of the telescope)
    for s in (-1, 1):
        d = Vector((s * math.sin(math.radians(38)), math.cos(math.radians(38)), 0))
        p0 = q(c0 + 0.30) + d * 1.20
        p1 = q(c1 - 0.25) + d * 1.20
        b.tube(p0 + d * 0.12, p1 + d * 0.12, 0.11, "hull_dark", 20, lv=1)
        b.tube(p1 + d * 0.12, p1 + d * 0.12 + Vector((0, 0, 0.06)), 0.085, "safety", 20, lv=1)
        b.box(p0 + d * 0.06, (0.22, 0.22, 0.22), "graphite", bevel=0.03, lv=1)
        b.hose([tuple(p0 + d * 0.22 + Vector((0, 0, 0.05))), (s * 0.98, 3.16, c0 + 0.07), (s * 1.31, 3.09, c0 + 0.05), (s * 1.45, 3.00, c0 - 0.20)], 0.03, "hose", 0.12, 8, lv=1)
    # struts from the housing into the hull front, under the housing a hazard skid
    for s in (-1, 1):
        b.box((s * 0.95, 1.06, c0 + 0.30), (0.24, 0.36, 0.70), "graphite", bevel=0.04, lv=1)
    f = HPen(body, bone_frame(q(c0 + 0.70) + Vector((0, 1.13, 0)), X, (0, 0, 1), (0, 1, 0)))
    f.hazard((0, 0, 0.012), (0.60, 0.40, 0.012), 5)


def telescope(r, t0, t1):
    """Two sliding stages inside the housing; chrome barrels that show when they run out."""
    b0, b1 = HPen(t0), HPen(t1)
    c0, c1 = HOUSING
    q = lambda z: Vector((0, AXIS.y, z))
    b0.tube(q(c0 + 0.05), q(c1 + 0.10), 0.72, "chrome", 48, chamfer=0, open=1, lv=2)
    b0.ring(q(c1 + 0.04), Z, 0.66, 0.79, 0, 0.12, "graphite", 48, chamfer=0.02, lv=2)
    b0.ring(q(c1 + 0.10), Z, 0.68, 0.76, 0, 0.03, "safety", 48, lv=1)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        d = Vector((math.cos(a), math.sin(a), 0))
        b0.box(q(c1 + 0.10) + d * 0.73, (0.10, 0.10, 0.14), "graphite_dark", (0, 0, math.degrees(a)), 0.015, lv=0)
    b1.tube(q(c0 + 0.12), q(c1 + 0.16), 0.62, "chrome", 44, chamfer=0, open=1, lv=2)
    for k in range(3 if r.lod == 0 else 0):
        b1.band(q(0), Z, 0.62, 0.635, c0 + 0.5 + k * 0.35, c0 + 0.52 + k * 0.35, "iron", 44)
    # drive head: gearbox ring behind the crown
    shell(t1, q(c1 + 0.18), Z, [(0.30, 0.0, "graphite_dark"), (0.64, 0.0, "graphite"), (0.70, 0.04, "graphite"), (0.70, CROWN_Z - c1 - 0.18, "hull_dark"),
                                (0.30, CROWN_Z - c1 - 0.18, "graphite_dark")], 48)
    b1.screws(q(CROWN_Z - 0.05), Z, 0.66, 12, 0.02)


CONE = [(CROWN_Z + 0.34, 1.20), (CROWN_Z + 0.86, 1.02), (CROWN_Z + 0.88, 0.98), (CROWN_Z + 1.36, 0.76), (CROWN_Z + 1.38, 0.72),
        (CROWN_Z + 1.80, 0.48), (CROWN_Z + 1.82, 0.44), (CROWN_Z + 2.10, 0.26)]
SEGMENTS = [(CROWN_Z + 0.34, CROWN_Z + 0.86, 1.20, 1.02), (CROWN_Z + 0.88, CROWN_Z + 1.36, 0.98, 0.76), (CROWN_Z + 1.38, CROWN_Z + 1.80, 0.72, 0.48),
            (CROWN_Z + 1.82, CROWN_Z + 2.10, 0.44, 0.26)]
TIP = (CROWN_Z + 2.12, CROWN_Z + 2.54)


def core_cone(r, t1):
    """Dark shaft behind the segments: shows in the gaps between them."""
    q = lambda z: Vector((0, AXIS.y, z))
    HPen(t1).lathe(q(0), Z, [(0, CROWN_Z + 0.31), (1.05, CROWN_Z + 0.31)] + [(rr * 0.93, z) for z, rr in CONE] + [(0.20, TIP[0] + 0.02), (0, TIP[0] + 0.02)],
                   "graphite_dark", 40, lv=2)
    for (z0, z1, ra, rb), after in zip(SEGMENTS, SEGMENTS[1:]):         # rims below the shaft, which steps down here
        HPen(t1).band(q(0), Z, after[2] * 0.93 - 0.012, rb * 0.97, z1 + 0.002, z1 + 0.018, "glow_cyan", 40, lv=1)


def crown(r, part, radius=1.55, z=CROWN_Z, teeth=18):
    """Cutter crown: ring with a face annulus in front of the cone, disc cutters on the face, picks round the rim."""
    b = HPen(part)
    q = lambda zz: Vector((0, AXIS.y, zz))
    shell(part, q(z), Z, [(0.66, 0.0, "graphite"), (radius - 0.08, 0.0, "safety"), (radius, 0.06, "safety"), (radius, 0.22, "safety"), (radius - 0.05, 0.27, "hull"),
                          (radius - 0.10, 0.30, "graphite"), (1.20, 0.30, "graphite"), (0.66, 0.30, "graphite_dark")], 72)
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        d = Vector((math.cos(a), math.sin(a), 0))
        t = Vector((-d.y, d.x, 0))
        cc = q(z + 0.36) + d * 1.37
        b.box(q(z + 0.32) + d * 1.37, (0.22, 0.12, 0.06), "graphite_dark", (0, 0, math.degrees(a) + 90), 0.01, lv=1)
        b.tube(cc - t * 0.035, cc + t * 0.035, 0.075, "iron", 16, chamfer=0.008, lv=1)
        b.tube(cc - t * 0.05, cc + t * 0.05, 0.03, "graphite", 8, chamfer=0, lv=0)
        sector(part, q(z + 0.30), Z, [(1.25, 0.0), (radius - 0.12, 0.0), (radius - 0.12, 0.008), (1.25, 0.008)], math.degrees(a) + 14, math.degrees(a) + 26, "vent", 2, lv=1)
    for k in range(teeth):
        a = 2 * math.pi * (k + 0.25) / teeth
        d = Vector((math.cos(a), math.sin(a), 0))
        t = Vector((-d.y, d.x, 0))
        base = q(z + 0.16) + d * (radius - 0.01)
        b.box(base, (0.10, 0.14, 0.20), "graphite", (0, 0, math.degrees(a)), 0.02, lv=1)
        wedge_tooth(b, base + d * 0.04, (d + Vector((0, 0, 0.55))).normalized(), t, 0.22)
    b.screws(q(z + 0.30), Z, 1.18, 12, 0.02)



def segment(r, part, i):
    """Cone segment: turned ring, three steep spiral blades with picks along their edge (the turning reads from afar)."""
    z0, z1, ra, rb = SEGMENTS[i]
    q = lambda zz: Vector((0, AXIS.y, zz))
    col = ("hull", "petrol", "hull", "petrol")[i]
    shell(part, q(0), Z, [(ra * 0.90, z0, "graphite"), (ra, z0 + 0.01, col), (rb, z1 - 0.01, col), (rb * 0.88, z1, "graphite")], 56 - i * 6)
    b = HPen(part)
    turns = 0.30
    hand = 1 if i % 2 == 0 else -1
    steps = (16, 8, 4)[r.lod]
    h = 0.12 - i * 0.018
    th = 0.05 - i * 0.006
    for start in (0.0, 120.0, 240.0):
        verts, faces = [], []
        for j in range(steps + 1):
            u = j / steps
            z = z0 + 0.03 + (z1 - z0 - 0.06) * u
            rad = ra + (rb - ra) * (z - z0) / (z1 - z0)
            a = math.radians(start + i * 37 + hand * 360 * turns * u)
            d = Vector((math.cos(a), math.sin(a), 0))
            t = Vector((-d.y, d.x, 0))
            hh = h * (0.55 + 0.45 * math.sin(math.pi * min(1.0, u * 1.15)))
            for rr, dt in ((rad - 0.01, -th / 2), (rad + hh, -th / 2), (rad + hh, th / 2), (rad - 0.01, th / 2)):
                verts.append(tuple(q(z) + d * rr + t * dt))
        for j in range(steps):
            for k in range(4):
                faces.append((j * 4 + k, j * 4 + (k + 1) % 4, (j + 1) * 4 + (k + 1) % 4, (j + 1) * 4 + k))
        faces += [(3, 2, 1, 0), (steps * 4, steps * 4 + 1, steps * 4 + 2, steps * 4 + 3)]
        part.add((verts, faces), None, "safety", keep=True)
        for j in (1, 3) if r.lod < 2 else ():
            u = j / 4
            z = z0 + 0.03 + (z1 - z0 - 0.06) * u
            rad = ra + (rb - ra) * (z - z0) / (z1 - z0)
            a = math.radians(start + i * 37 + hand * 360 * turns * u)
            d = Vector((math.cos(a), math.sin(a), 0))
            t = Vector((-d.y, d.x, 0)) * hand
            hh = h * (0.55 + 0.45 * math.sin(math.pi * min(1.0, u * 1.15)))
            wedge_tooth(b, q(z) + d * (rad + hh - 0.01), (d * 0.7 + t * 0.7).normalized(), Z, 0.17 - i * 0.025)
    # glowing groove and a bolt ring at the back edge
    b.band(q(0), Z, ra + (rb - ra) * 0.48, ra + (rb - ra) * 0.48 + 0.012, z0 + (z1 - z0) * 0.46, z0 + (z1 - z0) * 0.54, "glow_cyan", 48 - i * 6, lv=1)
    b.screws(q(z0 + 0.02), Z, ra * 0.94, 10 if i < 2 else 0, 0.016)


def tip(r, part):
    z0, z1 = TIP
    q = lambda zz: Vector((0, AXIS.y, zz))
    HPen(part).lathe(q(0), Z, [(0, z0), (0.26, z0), (0.26, z0 + 0.06), (0.20, z0 + 0.20), (0.11, z0 + 0.34), (0.03, z1 - 0.01), (0, z1)], "chrome", 28, lv=2)
    HPen(part).band(q(0), Z, 0.255, 0.28, z0 + 0.01, z0 + 0.07, "safety", 28, lv=1)
    for k in range(3):                                       # flat blades that cross in the shaft: 5 mm apart along it
        a = 2 * math.pi * k / 3
        d = Vector((math.cos(a), math.sin(a), 0))
        f = HPen(part, bone_frame(q(z0 + 0.195 + 0.005 * k), d, Vector((-d.y, d.x, 0)), Z))
        f.plate([(0.0, -0.20), (0.24, -0.16), (0.10, 0.20), (0.0, 0.26)], -0.012, 0.012, "tooth", 0.0, lv=1)


# ------------------------------------------------------------------ moving extras
def outrigger(r, body, key):
    """Arm (turns about z out and down), telescopic tube (slides along the arm) and the foot (turns on so it lies flat)."""
    s, z = LEGS[key]
    px, py = LEG_PIVOT
    piv = Vector((s * px, py, z))
    b = HPen(body)
    b.box(piv + Vector((-s * 0.14, 0.0, 0.0)), (0.14, 0.44, 0.52), "graphite", bevel=0.03, lv=1)
    for e in (-1, 1):
        b.box(piv + Vector((-s * 0.04, 0.0, e * 0.205)), (0.12, 0.30, 0.05), "safety", bevel=0.01, lv=1)
    b.box(Vector((s * (px - 0.11), py + 0.95, z)), (0.06, 0.10, 0.28), "graphite_dark", bevel=0.01, lv=1)
    arm = r.part("Stuetze_" + key, piv, body)
    a = HPen(arm)
    a.tube(piv - Vector((0, 0, 0.18)), piv + Vector((0, 0, 0.18)), 0.12, "safety", 24, chamfer=0.015, lv=2)
    a.screws(piv + Vector((0, 0, 0.18)), Z, 0.075, 5, 0.014)
    a.screws(piv - Vector((0, 0, 0.18)), (0, 0, -1), 0.075, 5, 0.014)
    top = piv + Vector((0, LEG_LEN, 0))
    a.box((piv + top) / 2 + Vector((s * 0.013, 0.06, 0)), (0.154, LEG_LEN - 0.06, 0.22), "hull", bevel=0.03, lv=2)     # clear of the hull
    a.box((piv + top) / 2 + Vector((s * 0.092, 0.10, 0)), (0.01, LEG_LEN * 0.6, 0.10), "glow_amber", bevel=0, lv=1)
    a.box(top - Vector((0, 0.04, 0)), (0.20, 0.10, 0.24), "graphite", bevel=0.014, lv=1)
    for e in (-1, 1):
        a.box((piv + top) / 2 + Vector((s * 0.007, 0.06, e * 0.113)), (0.126, LEG_LEN * 0.8, 0.012), "graphite_dark", bevel=0, lv=0)
    tb = r.part("Stuetzrohr_" + key, piv + Vector((0, 0.30, 0)), arm)
    t = HPen(tb)
    t.tube(piv + Vector((0, 0.30, 0)), piv + Vector((0, LEG_FOOT + 0.02, 0)), 0.06, "chrome", 16, lv=1)
    t.ring(piv + Vector((0, LEG_FOOT - 0.12, 0)), Y, 0.055, 0.08, 0, 0.06, "graphite", 16, lv=0)
    ft = r.part("Stuetzfuss_" + key, piv + Vector((0, LEG_FOOT, 0)), tb)
    f = HPen(ft)
    fc = piv + Vector((0, LEG_FOOT, 0))
    f.tube(fc - Vector((0, 0.01, 0)), fc + Vector((0, 0.06, 0)), 0.075, "graphite", 14, lv=2)
    f.tube(fc + Vector((0, 0.05, 0)), fc + Vector((0, 0.12, 0)), 0.165, "safety", 24, chamfer=0.02, lv=2)
    f.tube(fc + Vector((0, 0.12, 0)), fc + Vector((0, 0.16, 0)), 0.17, "rubber", 24, chamfer=0.01, lv=1)
    for k in range(4 if r.lod == 0 else 0):
        ang = math.radians(45 + 90 * k)
        f.screw(fc + Vector((math.cos(ang) * 0.11, 0.12, math.sin(ang) * 0.11)), Y, 0.014)
    return arm, tb, ft


def louvres(r, body):
    for i in range(6):
        y = 2.72 - i * 0.165
        p = r.part(f"Lamelle{i}", (0, y, -3.14), body)
        HPen(p).box((0, y - 0.075, -3.14), (1.96, 0.156, 0.020), "hull_shade", bevel=0.007, lv=1)
        HPen(p).box((0, y - 0.143, -3.15), (1.90, 0.012, 0.012), "safety", bevel=0.0, lv=0)


def door(r, body):
    p = r.part("Kabinentuer", DOOR, body)
    b = HPen(p)
    x, y, z = DOOR
    side = HPen(p, bone_frame((x - 0.015, 0, 0), Z, Y, X))
    side.plate([(z - 0.70, y + 0.02), (z - 0.04, y + 0.02), (z - 0.02, y + 0.62), (z - 0.06, y + 0.66), (z - 0.70, y + 0.66)], -0.02 if r.lod < 2 else -0.03, 0.02, "petrol", 0.012, 2, lv=2)
    side.plate([(z - 0.62, y + 0.36), (z - 0.10, y + 0.36), (z - 0.10, y + 0.60), (z - 0.62, y + 0.60)], 0.018, 0.026, "visor", 0.0, lv=1)
    side.plate([(z - 0.66, y + 0.06), (z - 0.06, y + 0.06), (z - 0.06, y + 0.10), (z - 0.66, y + 0.10)], 0.018, 0.026, "safety", 0.0, lv=1)
    b.bar([(x, y + 0.28, z - 0.58), (x + 0.05, y + 0.28, z - 0.56), (x + 0.05, y + 0.28, z - 0.40), (x, y + 0.28, z - 0.38)], 0.014, "chrome", 0.03, 6, lv=0)
    for yy in (y + 0.12, y + 0.54):
        b.tube((x, yy, z), (x, yy + 0.10, z), 0.025, "graphite", 10, lv=0)


def hatch(r, body):
    c = CUPOLA
    pivot = c + Vector((0, 0.21, -CUPOLA_R - 0.04))
    p = r.part("Lukendeckel", pivot, body)
    b = HPen(p)
    cc = c + Vector((0, 0.19, 0))
    b.lathe(cc, Y, [(0, 0.06), (CUPOLA_R * 0.55, 0.055), (CUPOLA_R + 0.02, 0.02), (CUPOLA_R + 0.04, -0.002), (CUPOLA_R + 0.02, -0.008), (0, -0.008)], "hull", 40, lv=2)
    b.ring(cc, Y, CUPOLA_R * 0.5, CUPOLA_R * 0.56, 0.05, 0.065, "safety", 32, lv=0)
    b.tube(pivot - Vector((0.20, 0, 0)), pivot + Vector((0.20, 0, 0)), 0.04, "graphite", 12, lv=1)
    b.box(cc + Vector((0, 0.034, -CUPOLA_R * 0.78)), (0.36, 0.03, 0.14), "graphite", (-7, 0, 0), 0.01, lv=1)
    b.bar([(-0.15, cc.y + 0.04, cc.z + 0.22), (-0.15, cc.y + 0.08, cc.z + 0.22), (0.15, cc.y + 0.08, cc.z + 0.22), (0.15, cc.y + 0.04, cc.z + 0.22)], 0.013, "safety", 0.03, 6, lv=0)
    # underside (shows when the hatch stands open): dark plate with a stiffening cross and a lamp
    b.lathe(cc - Vector((0, 0.004, 0)), (0, -1, 0), [(CUPOLA_R - 0.04, 0), (CUPOLA_R - 0.06, 0.030), (0, 0.030)], "graphite", 32, lv=1)
    for e in (0, 90):
        f = HPen(p, trs(cc - Vector((0, 0.05 - e / 90 * 0.0015, 0)), (0, e, 0)))
        f.box((0, 0, 0), (CUPOLA_R * 1.6, 0.040 - e / 90 * 0.007, 0.06), "hull_dark", bevel=0.01, lv=1)
    b.tube(cc - Vector((0, 0.025, 0)), cc - Vector((0, 0.076, 0)), 0.07, "glow_amber", 16, lv=1)


def stack_flap(r, body, s):
    top = mir(STACK, s)
    pivot = top + Vector((0, 0.03, -0.16))
    p = r.part("Auspuffklappe_" + side_tag(s), pivot, body)
    b = HPen(p)
    b.lathe(top + Vector((0, 0.03, 0)), Y, [(0, 0.03), (0.13, 0.025), (0.165, 0.0), (0.165, -0.015), (0, -0.015)], "graphite", 24, lv=2)
    b.tube(pivot - Vector((0.06, 0, 0)), pivot + Vector((0.06, 0, 0)), 0.022, "safety", 10, lv=0)
    b.box(top + Vector((0, 0.065, 0.05)), (0.04, 0.025, 0.16), "safety", bevel=0.006, lv=0)


def wiper(r, body):
    a, c = SCREEN
    up = (c - a).normalized()
    n = Vector((0, -up.z, up.y))
    if n.z < 0:
        n = -n
    base = a + up * 0.02 + n * 0.03
    p = r.part("Wischer", base, body)
    b = HPen(p)
    b.tube(base - n * 0.02, base + n * 0.05, 0.035, "graphite", 10, lv=1)
    b.tube(base + n * 0.045, base + n * 0.045 + up * 0.53, 0.013, "graphite_dark", 6, chamfer=0, lv=1)
    f = HPen(p, bone_frame(base + n * 0.065 + up * 0.36, X, up, n))
    f.box((0, 0, 0), (0.03, 0.40, 0.02), "rubber", bevel=0.0, lv=1)
    return n


def aerial(r, body):
    a = r.part("Antenne0", (-1.18, 3.12, -2.80), body)
    q = HPen(a)
    q.tube((-1.18, 3.10, -2.80), (-1.18, 3.20, -2.80), 0.03, "safety", 10, lv=1)
    q.tube((-1.18, 3.18, -2.80), (-1.18, 3.98, -2.80), 0.010, "graphite_dark", 6, 0.006, open=3, lv=1)
    q.tube((-1.18, 3.97, -2.80), (-1.18, 4.03, -2.80), 0.022, "safety", 8, lv=1)


def status_lamp(r, body):
    p = r.part("Statusleuchte", (0.0, 3.78, 0.48), body)
    HPen(p).lathe((0.0, 3.78, 0.48), Y, [(0, 0), (0.075, 0), (0.08, 0.06), (0.06, 0.12), (0, 0.14)], "lamp", 20, lv=2)


# ------------------------------------------------------------------ stage parts
def ramp_blade(r, p):
    """Stage 1: ramp profile. Leveling blades either side of the housing and a skid shoe under the nose."""
    b = HPen(p)
    for s in (-1, 1):
        side = HPen(p, bone_frame((s * 1.42, 0, 0), Z, Y, (s, 0, 0)))
        # the back edge follows the round front of the track, the front edge ends before the turning big crown
        # (quads between the two edges: one n-gon with this notch gets folded triangles on level 2)
        back = [(2.95, 1.41), (3.24, 1.31), (3.46, 1.10), (3.59, 0.80), (3.59, 0.572)]
        front = [(2.95, 1.60), (3.80, 1.60), (4.09, 1.38), (4.09, 0.61), (3.95, 0.50)]
        verts = [(z, y, w) for w in (-0.06, 0.06) for row in (back, front) for z, y in row]
        faces = [q for i in range(4) for q in ((i, i + 1, i + 6, i + 5), (i + 15, i + 16, i + 11, i + 10), (i, i + 10, i + 11, i + 1), (i + 5, i + 6, i + 16, i + 15))]
        side.put((verts, faces + [(0, 5, 15, 10), (4, 14, 19, 9)]), side.m, "safety", 0.02, 33.0, 2, lv=2)
        side.plate([(3.625, 0.77), (4.05, 0.72), (4.05, 0.88), (3.625, 0.925)], 0.05, 0.075, "hazard", 0, lv=1)
        side.plate([(3.50, 1.10), (3.95, 1.10), (3.95, 1.40), (3.30, 1.40), (3.30, 1.31)], 0.05, 0.07, "graphite", 0.01, lv=1)
        for zz in (3.2, 3.7):
            b.screw((s * 1.48, 1.48, zz), (s, 0, 0), 0.025)
        b.box((s * 1.20, 1.50, 3.12), (0.40, 0.17, 0.30), "graphite", bevel=0.03, lv=2)
        b.tube((s * 1.40, 0.62, 4.02), (s * 1.40, 0.62, 4.24), 0.06, "iron", 10, lv=0)
    b.loft([[(-1.0, 0.56, 3.10), (1.0, 0.56, 3.10), (1.0, 0.70, 3.10), (-1.0, 0.70, 3.10)],
            [(-0.9, 0.30, 4.07), (0.9, 0.30, 4.07), (0.9, 0.46, 4.07), (-0.9, 0.46, 4.07)]], "graphite", 0.02, lv=2)
    b.hazard((0, 0.385, 4.076), (1.6, 0.12, 0.02), 8)


def hopper_module(r, p):
    """Stage 2: extra hold on the rear deck between the stacks, with a light gauge and a beam outlet."""
    b = HPen(p)
    b.loft([[(-1.15, 3.045, -2.95), (1.15, 3.045, -2.95), (1.15, 3.045, -2.315), (-1.15, 3.045, -2.315)],
            [(-1.10, 3.60, -2.92), (1.10, 3.60, -2.92), (1.10, 3.60, -2.325), (-1.10, 3.60, -2.325)],
            [(-1.00, 3.72, -2.86), (1.00, 3.72, -2.86), (1.00, 3.72, -2.385), (-1.00, 3.72, -2.385)]], "hull", 0.04, lv=2)
    b.box((0, 3.40, -2.955), (2.10, 0.08, 0.02), "safety", bevel=0.0, lv=1)
    for i in range(5):
        b.box((-0.6 + i * 0.3, 3.30, -2.96), (0.20, 0.30, 0.02), "glow_cyan" if i < 3 else "graphite_dark", bevel=0.0, lv=1)
    b.ring((0, 3.72, -2.60), Y, 0.14, 0.22, 0, 0.06, "safety", 24, lv=1)
    b.tube((0, 3.72, -2.60), (0, 3.76, -2.60), 0.14, "glow_cyan", 24, chamfer=0, lv=1)
    for s in (-1, 1):
        b.box((s * 1.097, 3.40, -2.625), (0.06, 0.50, 0.49), "graphite", (0, 0, s * 5.5), 0.015, lv=1)
        b.hazard((s * 0.6, 3.62, -2.365), (0.6, 0.12, 0.01), 4, rot=(-75, 0, 0))


def big_crown(r, p):
    """Stage 3: wider crown (tube r 5.5 m): a second ring of heavy picks behind the crown, reaching further out."""
    b = HPen(p)
    q = lambda zz: Vector((0, AXIS.y, zz))
    z = CROWN_Z
    shell(p, q(z - 0.24), Z, [(1.24, 0.0, "graphite"), (1.62, 0.0, "hazard"), (1.70, 0.05, "hazard"), (1.70, 0.18, "graphite"), (1.62, 0.25, "graphite"),
                              (1.24, 0.25, "graphite_dark")], 72)
    for k in range(12):
        a = 2 * math.pi * (k + 0.5) / 12
        d = Vector((math.cos(a), math.sin(a), 0))
        t = Vector((-d.y, d.x, 0))
        base = q(z - 0.12) + d * 1.64
        b.box(base, (0.14, 0.18, 0.22), "graphite", (0, 0, math.degrees(a)), 0.02, lv=1)
        wedge_tooth(b, base + d * 0.05, (d * 0.6 + Vector((0, 0, 0.8))).normalized(), t, 0.26)


def plasma_module(r, p):
    """Stage 4: plasma emitters round the housing (hardness H5) and two cargo pods on the deck (8000 m3)."""
    b = HPen(p)
    c0, c1 = HOUSING
    q = lambda zz: Vector((0, AXIS.y, zz))
    for k in range(4):
        a = math.radians((40, 140, 225, 315)[k])                 # the upper two beside the hydraulic cylinders (52 and 128 degrees)
        d = Vector((math.cos(a), math.sin(a), 0))
        base = q(c1 - 0.39) + d * 1.3275
        b.box(base, (0.475, 0.26, 0.38), "graphite", (0, 0, math.degrees(a)), 0.03, lv=1)     # from the drum out to r 1.565
        base = q(c1 - 0.40) + d * 1.415                          # emitter axis at r 1.495: the coil turns inside, lugs up to r 1.366
        b.tube(base + d * 0.08, base + d * 0.08 + Vector((0, 0, 0.42)), 0.10, "aubergine", 20, lv=1)
        b.ring(base + d * 0.08 + Vector((0, 0, 0.365)), Z, 0.09, 0.115, 0, 0.035, "safety", 20, lv=0)
        b.lathe(base + d * 0.08 + Vector((0, 0, 0.42)), Z, [(0.09, -0.01), (0.07, 0.028), (0.03, 0.042), (0, 0.045)], "glow_magenta", 16, lv=1)
    for s in (-1, 1):
        c = Vector((s * 1.28, 3.38, -0.36))                     # between the fan rings / tool boxes and the back wall of the cab
        shell(p, c, Z, [(0.0, -0.62, "hull"), (0.26, -0.60, "hull"), (0.32, -0.50, "hull"), (0.32, 0.50, "hull"), (0.26, 0.60, "hull"), (0.0, 0.62, "hull")], 28)
        b.band(c, Z, 0.32, 0.345, -0.30, -0.22, "safety", 28, lv=1)
        b.band(c, Z, 0.32, 0.345, 0.22, 0.30, "safety", 28, lv=1)
        b.box(c + Vector((s * 0.312, 0.0, 0)), (0.04, 0.12, 0.30), "glow_magenta", bevel=0.0, lv=1)
        b.box(c - Vector((0, 0.30, 0)), (0.30, 0.10, 0.90), "graphite", bevel=0.02, lv=2)
    coil = r.part("Plasmaspule", q(c1 - 0.10), p)
    shell(coil, q(c1 - 0.10), Z, [(1.175, -0.05, "aubergine"), (1.34, -0.05, "aubergine"), (1.34, 0.05, "glow_magenta"), (1.25, 0.05, "aubergine"),
                                      (1.175, 0.05, "aubergine")], 64, lv=2)     # runs on the front flange of the housing (r 1.20)
    for k in range(8):
        a = 2 * math.pi * k / 8
        d = Vector((math.cos(a), math.sin(a), 0))
        HPen(coil).box(q(c1 - 0.10) + d * 1.3375, (0.055, 0.10, 0.12), "graphite", (0, 0, math.degrees(a)), 0.015, lv=1)


# ------------------------------------------------------------------ assembly
def build(r):
    r.detail = 2.0
    body = r.part("Rumpf", (0, 1.50, 0))
    hull(r, body), deck(r, body), cab(r, body), housing(r, body)
    for tr, s in zip(TRACK, (-1, 1)):
        track_parts(r, body, tr, side_tag(s), len(ROAD_Z), ROAD_Z, ROAD_R, ROLLERS, ROLLER_R)
    q = lambda z: Vector((0, AXIS.y, z))
    t0 = r.part("Teleskop0", q(HOUSING[1]), body)
    t1 = r.part("Teleskop1", q(HOUSING[1] + 0.10), t0)
    telescope(r, t0, t1)
    core_cone(r, t1)
    crn = r.part("Bohrer", q(CROWN_Z), t1)
    crown(r, crn)
    for i in range(4):
        segment(r, r.part(f"Bohrsegment{i}", q(SEGMENTS[i][0]), t1), i)
    tip(r, r.part("Bohrspitze", q(TIP[0]), t1))
    for key in LEGS:
        outrigger(r, body, key)
    for i, c in enumerate(FANS):
        fan_unit(r, body, f"Luefter{i}", c, FAN_R, 7, depth=0.24, floor=False)
    for s in (-1, 1):
        stack_flap(r, body, s)
        beacon(r, body, "Warnleuchte_" + side_tag(s), (s * 0.98, 3.70, 0.62), 0.82)
    louvres(r, body)
    door(r, body)
    hatch(r, body)
    r.screen_normal = wiper(r, body)
    aerial(r, body)
    status_lamp(r, body)

    ramp_blade(r, r.part("Rampenschild", (0, 1.0, 3.6), body, stage=1))
    hopper_module(r, r.part("Bunkermodul", (0, 3.08, -2.60), body, stage=2))
    big_crown(r, r.part("Grosskrone", q(CROWN_Z), crn, stage=3))
    plasma_module(r, r.part("Plasmamodul", q(HOUSING[1] - 0.3), body, stage=4))

    motions(r)
    r.anchor("Sitzpunkt", CUPOLA + Vector((0, 0.05, 0)), body)
    r.anchor("Augpunkt", EYE, body)
    r.anchor("Bohrpunkt", q(TIP[1]), "Bohrspitze")
    r.anchor("Ladepunkt", (0, 3.20, -0.65), body)


# Signals of the game's vehicle rig (Vehicles/VehicleRig.cs: Always, Ridden, Parked, Speed, Steer, Throttle, Brake, Boost, Dig)
ALWAYS, RIDDEN, PARKED, SPEED, STEER, THROTTLE, BRAKE, BOOST, DIG = "Always", "Ridden", "Parked", "Speed", "Steer", "Throttle", "Brake", "Boost", "Dig"
DRIVE = 6.0                                 # m/s at Speed 1 (VehicleUpgrades: GiantDrill drive 6)
EYE = Vector((0, 5.57, 1.83))               # eyes of a 1.8 m rider standing in the cupola


def track_motions(r, tr, names, radii, drive):
    """Spin rows for the wheels (Speed 1 = the stage's drive speed) and the chain parts (no rows: code scroll, see hint)."""
    for n in names:
        rad = radii(n)
        deg = round(math.degrees(drive / rad))
        r.motion(n, "spin", X, 0, deg, f"track wheel r {rad:.2f} m, + rolls forward; {deg} deg/s = {drive:g} m/s at Speed 1", [("Spin", deg, SPEED)])
    for T in "LR":
        for n in ("KetteUnten_", "KetteOben_"):
            r.motion(n + T, "slide", Z, -tr.p, tr.p, f"straight run of links (pitch {tr.p:.4f} m). The table has no scrolling move: a code scroll "
                     "modulo one pitch (forward below, back on top) makes the chain run seamlessly, like RobotRig does for the sweeper")
        for n in ("KetteVorn_", "KetteHinten_"):
            r.motion(n + T, "turn", X, 0, round(180 / tr.k, 3), f"half round of {tr.k} links round the wheel centre; scrolls by turning less than "
                     f"one link ({180 / tr.k:.1f} deg) and jumping back, in step with the straight runs")


def motions(r):
    m = r.motion
    big = TRACK[0].rc - TRACK[0].t / 2
    names = [n + T for T in "LR" for n in ("Kettenrad_", "Leitrad_")] + [f"Laufrad_{T}{i}" for T in "LR" for i in range(len(ROAD_Z))] + \
            [f"Stuetzrolle_{T}{i}" for T in "LR" for i in range(len(ROLLERS))]
    track_motions(r, TRACK[0], names, lambda n: big if n.startswith(("Kettenrad", "Leitrad")) else ROAD_R if n.startswith("Laufrad") else ROLLER_R, DRIVE)
    m("Bohrer", "spin", Z, -90, 0, "cutter crown, slow; - = clockwise seen from the front", [("Spin", -55, DIG), ("Spin", -6, RIDDEN)])
    for i in range(4):
        sgn = 1 if i % 2 == 0 else -1
        m(f"Bohrsegment{i}", "spin", Z, -420, 420, f"cone segment {i}, turns against its neighbours (the hand of its flight follows the spin)",
          [("Spin", sgn * (140 + 60 * i), DIG), ("Spin", sgn * 12, RIDDEN)])
    m("Bohrspitze", "spin", Z, 0, 720, "drill tip, fastest", [("Spin", 620, DIG), ("Spin", 30, RIDDEN)])
    m("Teleskop0", "slide", Z, 0, STROKE, "first telescope stage, + runs the drill head forward while digging", [("Slide", STROKE, DIG)])
    m("Teleskop1", "slide", Z, 0, STROKE, "second stage (child of Teleskop0), same travel: the head moves 2 x STROKE (ease it slower)", [("Slide", STROKE, DIG)])
    for i in range(2):
        m(f"Luefter{i}", "spin", Y, -900, 900, "cooling fan in its deck tower (Luefter1 the other way: mirror)", [("Spin", 120 * (1 - 2 * i), ALWAYS), ("Spin", 380 * (1 - 2 * i), RIDDEN),
                                                                                                            ("Spin", 400 * (1 - 2 * i), DIG)])
    for T in "LR":
        m("Auspuffklappe_" + T, "turn", X, -75, 0, "exhaust flap, - lifts it (hinge at its rear edge); flutters under throttle",
          [("Turn", -35, RIDDEN), ("Turn", -30, THROTTLE), ("Sway", 6, THROTTLE), ("Turn", -20, DIG)])
    for key, (s, z) in LEGS.items():
        m("Stuetze_" + key, "turn", Z, min(0, -LEG_TURN * s), max(0, -LEG_TURN * s), "outrigger arm: 0 = stowed upright at the hull side, swings out and down while digging",
          [("Turn", -LEG_TURN * s, DIG)])
        m("Stuetzrohr_" + key, "slide", Y, 0, LEG_SLIDE, "telescopic leg, slides out of the arm (the axis is the arm's own y) until the pad is on the ground",
          [("Slide", LEG_SLIDE, DIG)])
        m("Stuetzfuss_" + key, "turn", Z, min(0, -(180 - LEG_TURN) * s), max(0, -(180 - LEG_TURN) * s), "foot pad: turns on with the arm so the pad lies flat under the leg",
          [("Turn", -(180 - LEG_TURN) * s, DIG)])
    for T in "LR":
        m("Warnleuchte_" + T, "spin", Y, 0, 540, "rotating beacon: turns while digging, slowly while ridden", [("Spin", 420, DIG), ("Spin", 150, RIDDEN)])
    for i in range(6):
        m(f"Lamelle{i}", "turn", X, 0, 60, "rear louvre, + opens (lower edge out): with speed and while digging (table: 'Lamelle*', delay 0.12)",
          [("Turn", 40, SPEED), ("Turn", 50, DIG)])
    m("Kabinentuer", "turn", Y, -80, 0, "cab door (hinge at its front edge), - swings it open: open while parked", [("Turn", -75, PARKED)])
    m("Lukendeckel", "turn", X, -110, 0, "cupola hatch (hinge at the back), - opens: open while someone rides", [("Turn", -105, RIDDEN)])
    m("Wischer", "turn", tuple(r.screen_normal), -55, 55, "windscreen wiper, axis = normal of the glass: sweeps while digging (dust)", [("Sway", 50, DIG)])
    m("Antenne0", "turn", X, -20, 20, "whip aerial, bends back with speed, trembles while digging", [("Turn", -12, SPEED), ("Sway", 4, DIG), ("Sway", 1.5, ALWAYS)])
    m("Plasmaspule", "spin", Z, 0, 360, "plasma coil round the housing (stage 4)", [("Spin", 240, DIG), ("Spin", 20, ALWAYS)])


# ------------------------------------------------------------------ preview and checks
def dig_pose(spin=True):
    turns, slides = {}, {}
    for key, (s, z) in LEGS.items():
        turns["Stuetze_" + key] = -LEG_TURN * s
        turns["Stuetzfuss_" + key] = -(180 - LEG_TURN) * s
        slides["Stuetzrohr_" + key] = (0, LEG_SLIDE, 0)
    slides["Teleskop0"] = (0, 0, STROKE)
    slides["Teleskop1"] = (0, 0, STROKE)
    if spin:
        turns.update({"Bohrsegment0": 20, "Bohrsegment1": -25, "Bohrsegment2": 30, "Bohrsegment3": -35, "Bohrer": -10,
                      "Auspuffklappe_L": -55, "Auspuffklappe_R": -55, "Lukendeckel": -105, "Warnleuchte_L": 40, "Warnleuchte_R": 120,
                      "Wischer": 35, "Antenne0": -10, **{f"Lamelle{i}": 50 for i in range(6)}})
    return dict(turns=turns, slides=slides)


# Exceptions of the geometry audit (fahrzeug_audit.py): (kind, moving part, other part, where, radius, reason)
AUDIT_ALLOW = (
    ("float", "Kette*", "*", None, 0, "track shoes lie one by one with a gap of a tenth of the pitch, the pins between them are not modelled; the chain runs clear of the wheels"),
    ("motion", "Kette[UO]*", "Kette[VH]*", None, 0, "one chain: straight runs and half rounds scroll together by less than a link, never one alone"),
    ("motion", "Kette[VH]*", "Kette[UO]*", None, 0, "one chain: straight runs and half rounds scroll together by less than a link, never one alone"),
    ("motion", "Teleskop1", "Teleskop0", None, 0, "the barrel slides through the guide ring of the first stage, its iron rings pass the end face"),
    ("motion", "Stuetzfuss_*", "Stuetzrohr_*", None, 0, "swivel joint: the socket of the pad turns on the end of the tube"),
    ("motion", "Stuetzfuss_*", "Stuetze_*", None, 0, "the pad turns only while the tube is run out by up to 0.56 m; alone, stowed on the arm, it never moves"),
)

POSES = {
    "graben": dig_pose(),
    "geparkt": dict(turns={"Kabinentuer": -75}),
    "fahrt": dict(turns={"Lukendeckel": -105, "Auspuffklappe_L": -45, "Auspuffklappe_R": -45, **{f"Lamelle{i}": 40 for i in range(6)}, "Antenne0": -12}),
}
CLEAR = [("graben", "Stuetze_" + k, ("Rumpf", "KetteOben_" + k[1], "Leitrad_" + k[1], "Kettenrad_" + k[1])) for k in LEGS] + \
        [("graben", "Stuetzfuss_" + k, ("Rumpf",)) for k in LEGS] + [("graben", "Stuetzrohr_" + k, ("Rumpf",)) for k in LEGS] + \
        [("graben", "Teleskop1", ("Rumpf", "Plasmamodul", "Rampenschild")), ("graben", "Bohrer", ("Rumpf", "Rampenschild", "Plasmamodul")),
         ("geparkt", "Kabinentuer", ("Rumpf",)), ("graben", "Lukendeckel", ("Rumpf",)), ("graben", "Auspuffklappe_R", ("Rumpf", "Bunkermodul")),
         ("graben", "Lamelle0", ("Rumpf", "Lamelle1")), ("graben", "Grosskrone", ("Rumpf", "Rampenschild", "Plasmamodul", "Teleskop0"))]

# standing figure of 1.8 m in the cupola: the game puts the rider's feet 0.2 m below the top of the bounds
_F = 3.86
RIDER = {"hip": (0, _F + 0.95, 1.78), "chest": (0, _F + 1.30, 1.80), "head": (0, _F + 1.62, 1.82), "thigh": (0.10, _F + 0.92, 1.80), "knee": (0.11, _F + 0.50, 1.84),
         "ankle": (0.11, _F + 0.08, 1.80), "toe": (0.12, _F + 0.03, 1.95), "shoulder": (0.20, _F + 1.46, 1.80), "elbow": (0.32, _F + 1.18, 1.92),
         "hand": (0.36, _F + 0.98, 2.12)}
MID = (0, 1.9, 1.8)
SHOTS = (
    ("vorne", dict(target=MID, yaw=218, pitch=16, distance=17.5, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=3, distance=17.5, stage=0)),
    ("hinten", dict(target=MID, yaw=38, pitch=20, distance=17.5, stage=0)),
    ("oben", dict(target=MID, yaw=90, pitch=78, distance=18.0, stage=0)),
    ("cockpit", dict(eye=tuple(EYE), target=(0, 2.9, 10.0), fov=70, stage=0)),
    ("ausbau", dict(target=MID, yaw=142, pitch=18, distance=17.5, stage=4)),
    ("ausbau_hinten", dict(target=MID, yaw=-36, pitch=22, distance=17.5, stage=4)),
    ("graben", dict(target=MID, yaw=212, pitch=14, distance=19.0, stage=4, pose="graben")),
    ("graben_hinten", dict(target=MID, yaw=40, pitch=16, distance=19.0, stage=0, pose="graben")),
    ("geparkt", dict(target=MID, yaw=62, pitch=10, distance=17.5, stage=0, pose="geparkt")),
    ("fahrer", dict(target=(0, 2.8, 1.8), yaw=-112, pitch=8, distance=19.0, stage=1, dummy=True, pose="fahrt")),
    ("tuer", dict(target=(1.3, 3.3, 1.0), yaw=-60, pitch=30, distance=6.0, stage=0, pose="geparkt")),
    ("bohrkopf", dict(target=(0, 2.0, 5.4), yaw=200, pitch=8, distance=7.5, stage=0)),
    ("kette", dict(target=(1.7, 0.8, 0.3), yaw=-70, pitch=6, distance=8.0, stage=0)),
    ("lod1", dict(target=MID, yaw=218, pitch=16, distance=17.5, stage=4, level=1)),
    ("lod2", dict(target=MID, yaw=218, pitch=16, distance=17.5, stage=4, level=2)),
)
RIG = {"leans": False, "driveSpeed": DRIVE, "drillAxis": [0, AXIS.y, 0], "stroke": STROKE, "riderFeet": _F, "seat": [round(c, 3) for c in CUPOLA],
       "eye": [round(c, 3) for c in EYE], "outrigger": {"turn": LEG_TURN, "slide": LEG_SLIDE}}
