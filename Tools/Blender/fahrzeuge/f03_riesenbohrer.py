"""f03 giant drill (DrillTank, VehicleKind.GiantDrill): tracked tunnel borer, "the mole".

Bare, dark steel in few thick plates with big rivets; orange only on joints, rims and rails, cyan strips. From front to back:
  * a massive drill bit: toothed collar ("Bohrer"), a bullet-shaped cone in four segments that carry ONE continuous spiral
    flight (cut at the seams, so the segments may also turn on their own), pilot bit ("Bohrspitze");
  * the octagonal drill mount with four orange clamps; the bit runs out of it on a two-stage telescope;
  * the angular cab with the commander's cupola, where the game puts the rider (VehicleBay: rider over the centre of the
    bounds, feet 0.2 m below the top); the hull is notched beside the cab: right a ladder and a door of a man's height,
    left a strapped hydraulic tank;
  * the ribbed bunker with flared walls, two fans, the loading hatch, rails and two exhaust stacks.
Two robot-style crawler tracks (sprocket behind, idler in front, five road wheels, two return rollers per side) under
stepped skirts, four outriggers that swing down from the hull sides while it digs.
Stage parts: Rampenschild (1, plough blade), Bunkermodul (2, open hopper with ore, 3000 m3), Grosskrone (3, tube r 5.5 m,
turns with the collar), Plasmamodul (4, hardness H5, 8000 m3).

Unity space, metres, z = driving direction, ground = y 0, origin under the middle of the tracks. The model is built at the
size the game shows (VehicleBay fits DrillTank into 5.5 x 4.5 x 10 m, measured over all parts: keep the outer size).
Conventions: fahrzeug_kit.py. This module also holds the helpers of the heavy vehicles (f04 imports them).
"""
import math

import bmesh
from mathutils import Matrix, Vector

import fahrzeug_kit as V
from fahrzeug_kit import (K, X, Y, Z, Pen, axis_frame, add_faces, bone_frame, circle, fan, limb, outline, patch,  # noqa: F401
                          rounded_rect, sector, shell, trs, turned)
from robot_kit import hexc

NAME = "DrillTank"
CATEGORY = "Vehicles"
DESCRIPTION = ("Riesenbohrer: Kettenfahrzeug mit wuchtigem Bohrkegel (Zahnkranz, vier Segmente mit durchlaufender Spirale, Spitze) auf "
               "Teleskop, achteckiger Bohrlafette, Kabine mit Kuppel, Leiter und Tuer, geripptem Bunker, vier Stuetzen. Pivot = Boden.")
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
    # bare metal of the giant drill, light to dark (Art/IndustrialPalette maps greys to steel and cast iron by brightness)
    "rb_light": (hexc("#C2C4C5"), K.PAINTED),
    "rb_steel": (hexc("#8E9296"), K.PAINTED),
    "rb_dark": (hexc("#5A5F66"), K.PAINTED),
    "rb_iron": (hexc("#3C4046"), K.PAINTED),
    "rb_flight": (hexc("#CDCFD1"), K.METAL),
    "rb_cone": (hexc("#6A6E74"), K.METAL),
    "rb_ore": (hexc("#6F5E6B"), K.PAINTED),
    "rb_ore_light": (hexc("#9A8492"), K.PAINTED),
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


def turned_strip(part, centre, axis, rows, n):
    """Like shell(), but the last row does not close back to the first one: no wall where nobody can look."""
    n = max(10, part._n(n))
    m = axis_frame(centre, axis)
    verts = [tuple(m @ Vector((r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n), h))) for r, h, _ in rows for k in range(n)]
    faces = [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(rows) - 1) for k in range(n)]
    add_faces(part, verts, faces, [rows[i][2] for i in range(len(rows) - 1) for _ in range(n)])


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
HOUSING = (2.80, 4.04)                      # drill mount: root of the telescope and front face, z
STROKE = 0.48                               # travel of each telescope stage
CROWN_Z = 4.36                              # back face of the toothed collar (retracted)
CUPOLA = Vector((0, 3.80, 1.78))            # cupola on the cab roof (floor of the hatch)
CUPOLA_R = 0.58
LEGS = {"VL": (-1, 1.95), "VR": (1, 1.95), "HL": (-1, -2.15), "HR": (1, -2.15)}   # outrigger: side, z
LEG_PIVOT = (2.13, 1.86)                    # |x|, y of the outrigger hinge
LEG_LEN = 1.36                              # arm; the foot hinge sits at LEG_FOOT while stowed
LEG_FOOT = 1.40
LEG_TURN = 150.0                            # arm swing while digging (degrees)
LEG_SLIDE = 0.56                            # telescope travel: the pad reaches the ground
FANS = (Vector((-0.72, 3.24, -1.62)), Vector((0.72, 3.24, -1.62)))
FAN_R = 0.56
STACK = Vector((1.70, 3.78, -2.62))         # top of the right exhaust stack
DOOR = Vector((1.300, 3.06, 1.30))          # hinge of the cab door (front edge, outer face)
SCREEN = (Vector((0, 3.12, 2.77)), Vector((0, 3.77, 2.43)))     # bottom and top edge of the windscreen

TUB_W, TUB_Y = 1.96, (1.42, 2.34)           # lower hull: half width, bottom and top
DECK = 2.98                                 # deck of the bunker and of the front hull
NOTCH = (0.42, 1.42)                        # step beside the cab between bunker and front hull, z
CAB_W = 1.22
OCT = 1.27                                  # drill mount: half width over the flats

# drill cone: seams at the old places, so every segment keeps its pivot
SEGMENTS = [(CROWN_Z + 0.34, CROWN_Z + 0.87), (CROWN_Z + 0.88, CROWN_Z + 1.37), (CROWN_Z + 1.38, CROWN_Z + 1.81), (CROWN_Z + 1.82, CROWN_Z + 2.11)]
TIP = (CROWN_Z + 2.12, CROWN_Z + 2.54)
CONE = (1.34, 0.31)                         # radius at the collar and at the pilot bit


# ------------------------------------------------------------------ small tools of this module
def drill_axis(z):
    return Vector((0, AXIS.y, z))


def spoke(deg):
    """Unit vectors outwards and round the drill axis at an angle (0 = +x, 90 = up)."""
    a = math.radians(deg)
    return Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))


def cut(u0, u1, v0, v1, c):
    """Rectangle with chamfered corners."""
    return [(u0 + c, v0), (u1 - c, v0), (u1, v0 + c), (u1, v1 - c), (u1 - c, v1), (u0 + c, v1), (u0, v1 - c), (u0, v0 + c)]


def flank(part, s, a, b):
    """Pen on a wall of the hull that runs from a to b (x, y of the right side) and along z: u = z, v = from a to b, w = outwards."""
    v = Vector((b[0] - a[0], b[1] - a[1], 0)).normalized()
    return HPen(part, bone_frame((s * a[0], a[1], 0), Z, (s * v.x, v.y, 0), (s * v.y, -v.x, 0)))


def rivets(pen, points, r=0.036, color="iron"):
    for u, v, w in points:
        pen.screw((u, v, w), (0, 0, 1), r, color)


def armour(pen, u0, u1, v0, v1, color, lift=0.04, c=0.09, rows=2, inset=0.075, bevel=0.018, lv=2):
    """Thick plate with chamfered corners on a wall; rivets along its long edges (rows = 2: both, 1: only the upper one)."""
    pen.plate(cut(u0, u1, v0, v1, c), -0.03, lift, color, bevel, 2, lv=lv)
    n = max(1, int(round((u1 - u0 - 2 * inset - 0.1) / 0.42)))
    for i in range(n + 1):
        u = u0 + inset + 0.05 + (u1 - u0 - 2 * inset - 0.1) * i / n
        for v in (v1 - inset, v0 + inset)[:rows]:
            rivets(pen, [(u, v, lift)])


def strip(pen, u0, u1, v, h, lift, color="glow_cyan", lv=2):
    """Light strip in a dark frame on a plate whose face lies at `lift`."""
    pen.plate(cut(u0 - 0.05, u1 + 0.05, v - h / 2 - 0.04, v + h / 2 + 0.04, 0.03), lift - 0.02, lift + 0.018, "rb_iron", 0, lv=1)
    pen.plate(cut(u0, u1, v - h / 2, v + h / 2, 0.015), lift - 0.01, lift + 0.028, color, 0, lv=lv)


def prism_x(part, poly, x0, x1, color, bevel, seg=1, lv=2):
    """Side profile (z, y) extruded across the vehicle."""
    HPen(part, bone_frame((0, 0, 0), Z, Y, X)).plate(poly, x0, x1, color, bevel, seg, lv=lv)


def slab(part, sections, color, bevel=0.05, seg=2, lv=2, angle=20.0):
    """Body through cross sections (z, right half of the outline from the bottom up); mirrored to the left."""
    HPen(part).loft([[(x, y, z) for x, y in half] + [(-x, y, z) for x, y in reversed(half)] for z, half in sections], color, bevel, seg, angle, lv=lv)


def hexbolt(pen, c, axis, r, color="iron", lv=0):
    c, ax = Vector(c), Vector(axis).normalized()
    pen.tube(c - ax * r * 0.3, c + ax * r * 0.7, r, color, 6, chamfer=0, open=1, lv=lv)


# ------------------------------------------------------------------ crawler
def shoes(part, tr, items):
    """Track shoes: a thick pad with one tall grouser, the guide horn inside."""
    pen, p, t, w = HPen(part), tr.p, tr.t, tr.w
    for c, o, tg in items:
        f = HPen(part, bone_frame(c, (1, 0, 0), o, tg))
        f.box((0, -0.02 * t, 0), (w, t * 0.46, p * 0.90), "rb_dark", bevel=t * 0.12, lv=1)
        h = w * 0.47
        f.loft([[(-h, t * 0.16, -p * 0.24), (h, t * 0.16, -p * 0.24), (h, t * 0.16, p * 0.24), (-h, t * 0.16, p * 0.24)],
                [(-h, t * 0.43, -p * 0.10), (h, t * 0.43, -p * 0.10), (h, t * 0.43, p * 0.10), (-h, t * 0.43, p * 0.10)]], "iron", 0, lv=1)
        if pen.lod == 0:
            f.box((0, -t * 0.50, 0), (w * 0.10, t * 0.60, p * 0.46), "rb_iron", bevel=0)


def band_track(r, owner, tr, T):
    """The four chain parts of one track (robot contract names)."""
    lo = r.part("KetteUnten_" + T, (tr.x, tr.yc - tr.rc, tr.z0), owner)
    up = r.part("KetteOben_" + T, (tr.x, tr.yc + tr.rc, tr.z0), owner)
    fr = r.part("KetteVorn_" + T, (tr.x, tr.yc, tr.z1), owner)
    bk = r.part("KetteHinten_" + T, (tr.x, tr.yc, tr.z0), owner)
    if r.lod < 2:
        shoes(lo, tr, tr.run(False)), shoes(up, tr, tr.run(True)), shoes(fr, tr, tr.round(True)), shoes(bk, tr, tr.round(False))
        return
    for part, y in ((lo, tr.yc - tr.rc), (up, tr.yc + tr.rc)):
        HPen(part).box((tr.x, y, (tr.z0 + tr.z1) / 2), (tr.w, tr.t * 0.86, tr.z1 - tr.z0), "rb_dark", bevel=0, lv=2)
    h = tr.t * 0.43
    prof = [(tr.rc - h, -tr.w / 2), (tr.rc + h, -tr.w / 2), (tr.rc + h, tr.w / 2), (tr.rc - h, tr.w / 2)]
    sector(fr, (tr.x, tr.yc, tr.z1), X, prof, 90, 270, "rb_dark", 15, lv=2)
    sector(bk, (tr.x, tr.yc, tr.z0), X, prof, -90, 90, "rb_dark", 15, lv=2)


def wheel(part, c, r, w, out, n=32, bolts=5, big=False):
    """Fat steel wheel with a rubber tread, a groove for the guide horns, a deep dish and an orange hub on the outer side."""
    c, ax = Vector(c), Vector((out, 0, 0))
    h, g = w * 0.47, w * 0.09
    if part.tool.lod == 2:
        shell(part, c, ax, [(r * 0.10, -h * 0.9, "rb_iron"), (r, -h, "rubber"), (r, h, "rb_steel"), (r * 0.36, h, "safety"),
                            (r * 0.10, h, "rb_iron")], 36 if big else 28)
        return
    rim = 0.80 if big else 0.74
    if part.tool.lod == 1:
        shell(part, c, ax, [(r * 0.10, -h, "rb_iron"), (r, -h, "rubber"), (r, h, "rb_steel"), (r * rim, h, "rb_steel"), (r * (rim - 0.08), h * 0.76, "rb_dark"),
                            (r * 0.10, h * 0.70, "rb_iron")], n)
        HPen(part).tube(c + ax * h * 0.68, c + ax * h * 0.98, r * 0.36, "safety", 20, r1=r * 0.30, chamfer=0, open=1, lv=1)
        return
    shell(part, c, ax, [(r * 0.10, -h * 0.9, "rb_iron"), (r * 0.94, -h, "rubber"), (r, -h * 0.9, "rubber"), (r, -g, "rb_iron"), (r * 0.72, -g * 0.9, "rb_iron"),
                        (r * 0.72, g * 0.9, "rb_iron"), (r, g, "rubber"), (r, h * 0.90, "rubber"), (r * 0.94, h, "rb_steel"), (r * rim, h, "rb_steel"),
                        (r * (rim - 0.08), h * 0.76, "rb_dark"), (r * 0.10, h * 0.70, "rb_iron")], n)
    pen = HPen(part)
    pen.tube(c + ax * h * 0.68, c + ax * h * 0.98, r * 0.36, "safety", 20, r1=r * 0.30, chamfer=r * 0.03, open=1, lv=1)
    pen.tube(c + ax * h * 0.96, c + ax * (h + r * 0.05), r * 0.15, "iron", 6, chamfer=0, open=1, lv=0)
    for k in range(bolts):
        a = 2 * math.pi * k / bolts
        hexbolt(pen, c + ax * h * 0.735 + Vector((0, math.sin(a), math.cos(a))) * r * 0.53, ax, r * 0.075)


def cog(part, c, r, w, out, teeth=11):
    """Drive sprocket: two toothed discs with five dark holes, a drum between them, big orange hub."""
    c, ax = Vector(c), Vector((out, 0, 0))
    h, g = w * 0.44, w * 0.09
    if part.tool.lod == 2:
        shell(part, c, ax, [(r * 0.10, -h, "rb_iron"), (r * 0.94, -h, "rb_steel"), (r * 0.94, h, "rb_steel"), (r * 0.10, h, "rb_iron")], 40)
        return
    shell(part, c, ax, [(r * 0.10, -h, "rb_iron"), (r * 0.86, -h, "rb_steel"), (r * 0.90, -h * 0.85, "rb_steel"), (r * 0.90, -g, "rb_iron"), (r * 0.70, -g * 0.9, "rb_iron"),
                        (r * 0.70, g * 0.9, "rb_iron"), (r * 0.90, g, "rb_steel"), (r * 0.90, h * 0.85, "rb_steel"), (r * 0.86, h, "rb_steel"), (r * 0.10, h, "rb_iron")], 40)
    pen = HPen(part)
    for k in range(teeth):
        a = 2 * math.pi * (k + 0.5) / teeth
        d, t = Vector((0, math.sin(a), math.cos(a))), Vector((0, math.cos(a), -math.sin(a)))
        for e in (-1, 1):
            f = HPen(part, bone_frame(c + ax * e * (g + h) * 0.5 + d * r * 0.88, (1, 0, 0), d, t))
            q = (h - g) * 0.36
            f.loft([[(-q, -r * 0.04, -r * 0.12), (q, -r * 0.04, -r * 0.12), (q, -r * 0.04, r * 0.12), (-q, -r * 0.04, r * 0.12)],
                    [(-q, r * 0.11, -r * 0.05), (q, r * 0.11, -r * 0.05), (q, r * 0.11, r * 0.05), (-q, r * 0.11, r * 0.05)]], "iron", 0, lv=1)
    for k in range(5):
        a = 2 * math.pi * k / 5
        d = Vector((0, math.sin(a), math.cos(a)))
        pen.tube(c + ax * (h - 0.02) + d * r * 0.60, c + ax * (h + 0.004) + d * r * 0.60, r * 0.13, "vent", 14, chamfer=0, open=1, lv=1)
    pen.tube(c + ax * (h - 0.03), c + ax * (h + 0.05), r * 0.36, "safety", 24, r1=r * 0.28, chamfer=r * 0.03, open=1, lv=1)
    pen.screws(c + ax * (h + 0.05), ax, r * 0.20, 5, r * 0.035)


def crawler(r, body, tr, s):
    """Wheels, chain, axles and track frame of one side."""
    T = side_tag(s)
    yr, yt = tr.yc - tr.rc + tr.t / 2 + ROAD_R, tr.yc + tr.rc - tr.t / 2 - ROLLER_R
    big = tr.rc - tr.t / 2 - 0.004
    cog(r.part("Kettenrad_" + T, (tr.x, tr.yc, tr.z0), body), (tr.x, tr.yc, tr.z0), big, tr.w, s)
    wheel(r.part("Leitrad_" + T, (tr.x, tr.yc, tr.z1), body), (tr.x, tr.yc, tr.z1), big, tr.w * 0.94, s, 44, 8, True)
    for i, z in enumerate(ROAD_Z):
        wheel(r.part(f"Laufrad_{T}{i}", (tr.x, yr, z), body), (tr.x, yr, z), ROAD_R, tr.w * 0.94, s)
    for i, z in enumerate(ROLLERS):
        p = r.part(f"Stuetzrolle_{T}{i}", (tr.x, yt, z), body)
        if r.lod < 2:                                        # hidden behind the skirts
            disc(HPen(p), (tr.x, yt, z), X, [(0.02, -0.34, "rb_iron"), (ROLLER_R, -0.34, "rb_steel"), (ROLLER_R, 0.34, "rb_iron"), (0.02, 0.34, "rb_iron")], 18)
    band_track(r, body, tr, T)
    b = HPen(body)
    inner = tr.x - s * tr.w / 2                              # inner face of the track, the frame stands beside it
    for c, rad, root in [((tr.x, tr.yc, z), 0.12, 0.11) for z in (tr.z0, tr.z1)] + [((tr.x, yr, z), 0.07, 0.12) for z in ROAD_Z] + \
                        [((tr.x, yt, z), 0.045, 0.20) for z in ROLLERS]:
        c = Vector(c)
        b.tube((inner - s * root, c.y, c.z), (c.x - s * 0.2, c.y, c.z), rad, "iron", 14, chamfer=0, open=3, lv=1)
    b.box((inner - s * 0.105, 0.74, 0.26), (0.12, 0.40, 5.64), "rb_iron", bevel=0.04, lv=2)
    for z in ROAD_Z:
        b.box((inner - s * 0.085, yr, z), (0.15, 0.24, 0.24), "safety", bevel=0.03, lv=1)


# ------------------------------------------------------------------ hull
def tub(r, body):
    """Lower hull over the tracks, belly between them, skirts and fenders."""
    b = HPen(body)
    y0, y1 = TUB_Y
    half = [(1.70, y0), (TUB_W, y0 + 0.16), (TUB_W, y1)]
    slab(body, [(-2.96, [(1.60, y0 + 0.10), (1.80, y0 + 0.24), (1.80, y1)]), (-2.80, half), (2.66, half),
                (2.92, [(1.40, y0 + 0.10), (1.62, y0 + 0.26), (1.62, y1 - 0.02)])], "rb_dark", 0.05)
    slab(body, [(-2.90, [(1.02, 0.84), (1.13, 0.96), (1.13, 1.50)]), (-2.55, [(0.95, 0.56), (1.13, 0.74), (1.13, 1.50)]),
                (2.55, [(0.95, 0.56), (1.13, 0.74), (1.13, 1.50)]), (3.10, [(0.95, 0.80), (1.13, 0.92), (1.13, 1.50)])], "rb_iron", 0.04)
    b.box((0, 0.545, 0), (1.5, 0.10, 4.6), "rb_dark", bevel=0.03, lv=0)
    for s in (-1, 1):
        # side armour between the outriggers, light strips
        side = flank(body, s, (TUB_W, y0 + 0.16), (TUB_W, y1))
        h = y1 - y0 - 0.16
        armour(side, -2.76, -2.46, 0.04, h - 0.05, "rb_steel", c=0.07)
        armour(side, -1.83, -0.40, 0.04, h - 0.05, "rb_light")
        armour(side, -0.33, 1.63, 0.04, h - 0.05, "rb_steel")
        armour(side, 2.28, 2.62, 0.04, h - 0.05, "rb_steel", c=0.07)
        strip(side, -1.55, -0.68, h * 0.5, 0.075, 0.04)
        if s < 0:
            strip(side, 0.15, 1.15, h * 0.5, 0.075, 0.04)
        # shelf over the track, stepped skirts: thick plates with cut corners, the front one runs down over the idler
        b.box((s * 2.030, 1.446, 0.05), (0.28, 0.09, 5.70), "rb_iron", bevel=0.02, lv=2)
        skirt = HPen(body, bone_frame((s * 2.155, 0, 0), Z, Y, (s, 0, 0)))
        for poly, col in (([(-3.02, 1.50), (-3.02, 1.12), (-2.86, 0.96), (-1.74, 0.96), (-1.60, 1.10), (-1.60, 1.50)], "rb_light"),
                          ([(-1.55, 1.50), (-1.55, 1.10), (-1.41, 0.96), (0.28, 0.96), (0.42, 1.10), (0.42, 1.50)], "rb_steel"),
                          ([(1.44, 1.50), (1.44, 1.10), (1.58, 0.96), (2.50, 0.96), (2.64, 1.10), (2.64, 1.50)], "rb_light"),
                          ([(2.69, 1.50), (2.69, 1.10), (3.02, 0.78), (3.46, 0.78), (3.56, 0.90), (3.56, 1.16), (3.02, 1.50)], "safety")):
            skirt.plate(poly, 0.0, 0.05, col, 0.016, 2, lv=2)
            lo, hi = min(p[0] for p in poly), max(p[0] for p in poly)
            if col == "safety":
                rivets(skirt, [(2.80, 1.42, 0.05), (2.80, 1.14, 0.05), (3.10, 0.88, 0.05), (3.44, 0.88, 0.05), (3.44, 1.12, 0.05), (3.12, 1.33, 0.05)])
            else:
                n = int(round((hi - lo - 0.2) / 0.42))
                rivets(skirt, [(lo + 0.1 + (hi - lo - 0.2) * i / n, 1.42, 0.05) for i in range(n + 1)] + [(lo + 0.22, 1.045, 0.05), (hi - 0.22, 1.045, 0.05)])
        # the step under the ladder hangs lower than the skirts beside it
        skirt.plate([(0.47, 1.50), (0.47, 1.10), (0.55, 1.02), (1.31, 1.02), (1.39, 1.10), (1.39, 1.50)], 0.0, 0.03, "rb_dark", 0.012, lv=2)
        prism_x(body, [(2.95, 1.385), (3.50, 1.09), (3.54, 1.15), (2.99, 1.485), (2.84, 1.485), (2.84, 1.385)], *sorted((s * 1.30, s * 2.163)), "safety", 0.015)
        prism_x(body, [(-2.70, 1.385), (-2.70, 1.485), (-2.92, 1.485), (-3.17, 1.30), (-3.12, 1.24), (-2.90, 1.385)], *sorted((s * 1.30, s * 2.163)), "rb_dark", 0.012)
    # rear: frame plate, bumper with towing eyes
    b.box((0, 1.10, -2.95), (2.20, 0.46, 0.30), "rb_iron", bevel=0.05, lv=2)
    b.hazard((0, 1.10, -3.105), (1.70, 0.24, 0.02), 7, rot=(0, 180, 0))
    for s in (-1, 1):
        b.bar([(s * 0.98, 0.98, -3.06), (s * 0.98, 0.98, -3.195), (s * 0.98, 1.22, -3.195), (s * 0.98, 1.22, -3.06)], 0.045, "safety", 0.05, 8, lv=1)


def front(r, body):
    """Front hull in front of the notch: sloping shoulders, big headlights."""
    y1 = TUB_Y[1]
    half = [(TUB_W - 0.02, y1 - 0.06), (TUB_W - 0.02, y1 + 0.12), (1.46, DECK)]
    slab(body, [(NOTCH[1], half), (2.62, half), (2.90, [(1.60, y1 - 0.06), (1.60, y1 + 0.06), (1.28, DECK - 0.20)])], "rb_dark", 0.05)
    for s in (-1, 1):
        slope = flank(body, s, half[1], half[2])
        w = math.hypot(half[1][0] - half[2][0], half[1][1] - half[2][1])
        armour(slope, NOTCH[1] + 0.05, 2.56, 0.05, w - 0.03, "rb_light", c=0.10)
        b = HPen(body, trs((s * 1.60, 2.40, 2.80), (0, s * 14, 0)))
        b.box((0, 0, 0), (0.44, 0.40, 0.34), "rb_iron", bevel=0.05, lv=2)
        b.box((0, 0.21, 0.06), (0.50, 0.06, 0.36), "safety", bevel=0.02, lv=1)
        b.tube((0, -0.02, 0.09), (0, -0.02, 0.21), 0.165, "rb_steel", 24, chamfer=0.02, open=1, lv=1)
        b.lathe((0, -0.02, 0.20 if r.lod < 2 else 0.16), Z, [(0.13, 0), (0.12, 0.03), (0.06, 0.05), (0, 0.055)], "glow_amber", 20, lv=2)


def bunker(r, body):
    """Rear hull: hopper with flared, ribbed walls, an orange rim and the machine deck."""
    b = HPen(body)
    y1 = TUB_Y[1]
    z0, z1 = -2.92, NOTCH[0]
    foot, head = (1.76, y1 - 0.06), (1.96, 2.80)
    slab(body, [(z0, [foot, head]), (z1, [foot, head])], "rb_dark", 0.03)
    # rim: a thick frame round the deck
    slab(body, [(z0 - 0.06, [(1.90, 2.78), (2.03, 2.84), (2.03, 2.97), (1.98, 3.03)]), (z1 + 0.02, [(1.90, 2.78), (2.03, 2.84), (2.03, 2.97), (1.98, 3.03)])], "safety", 0.025)
    slab(body, [(z0 + 0.10, [(1.80, 2.95), (1.80, 3.055)]), (z1 - 0.10, [(1.80, 2.95), (1.80, 3.055)])], "rb_steel", 0.02)
    for s in (-1, 1):
        wall = flank(body, s, foot, head)
        w = math.hypot(head[0] - foot[0], head[1] - foot[1])
        for u0, u1 in ((-2.80, -2.45), (-1.84, -1.42), (-1.24, -0.72), (-0.54, -0.02)):
            wall.plate(cut(u0, u1, 0.09, w - 0.06, 0.06), -0.02, 0.025, "rb_steel", 0.012, lv=1)
        for z in (-1.92, -1.33, -0.63, 0.07, 0.34):          # ribs: vertical on the outside, they carry the rim
            rib = HPen(body, bone_frame((0, 0, z), (s, 0, 0), Y, Z))
            rib.plate([(1.74, y1 + 0.005), (1.90, y1 + 0.005), (2.025, y1 + 0.16), (2.025, 2.81), (1.90, 2.81)], -0.055, 0.055, "rb_light", 0.015, lv=2)
        # rail along the deck
        rail_pts = [(s * 1.90, 3.00, 0.18), (s * 1.90, 3.46, 0.18)] if s < 0 else [(1.90, TUB_Y[1], z1 + 0.10), (1.90, 3.46, z1 + 0.10)]
        rail_pts += [ (s * 1.90, 3.46, -1.72), (s * 1.90, 3.00, -1.72)]
        b.hose(rail_pts, 0.034, "safety", 0.10, 8, lv=1)
        for z in (-0.45, -1.09) if s < 0 else (0.18, -0.45, -1.09):
            b.tube((s * 1.90, 3.00, z), (s * 1.90, 3.45, z), 0.028, "rb_iron", 8, chamfer=0, open=3, lv=1)
    # loading hatch between fans and cab: grid with the beam outlet
    f = HPen(body, bone_frame((0, 3.055, -0.60), X, Z, Y))
    f.plate(cut(-0.86, 0.86, -0.38, 0.38, 0.10), -0.02, 0.07, "rb_iron", 0.02, lv=2)
    for s in (-1, 1):
        f.plate(cut(s * 0.55 - 0.23, s * 0.55 + 0.23, -0.30, 0.30, 0.05), 0.06, 0.10, "rb_steel", 0.012, lv=1)
        for k in range(3):
            f.box((s * 0.55, -0.17 + k * 0.17, 0.105), (0.32, 0.055, 0.02), "vent", bevel=0, lv=0)
    b.ring((0, 3.11, -0.60), Y, 0.20, 0.29, 0, 0.09, "safety", 28, chamfer=0.015, lv=1)
    b.tube((0, 3.11, -0.60), (0, 3.165, -0.60), 0.21, "glow_cyan", 24, chamfer=0, open=1, lv=2)
    # rear face: frame of the louvres (the slats are parts), tail lights
    back = HPen(body, bone_frame((0, 0, 0), X, Y, (0, 0, -1)))
    back.plate(cut(-1.16, 1.16, 1.66, 2.84, 0.12), 2.86, 3.075, "rb_iron", 0.03, lv=2)
    back.plate([(-1.02, 1.76), (1.02, 1.76), (1.02, 2.80), (-1.02, 2.80)], 3.06, 3.085, "vent", 0, lv=1)
    back.box((0, 2.815, 3.10), (2.16, 0.09, 0.10), "rb_steel", bevel=0.02, lv=1)
    back.box((0, 1.72, 3.10), (2.16, 0.09, 0.10), "rb_steel", bevel=0.02, lv=1)
    for s in (-1, 1):
        back.box((s * 1.50, 2.52, 2.97), (0.34, 0.34, 0.12), "rb_iron", bevel=0.03, lv=1)
        back.box((s * 1.50, 2.60, 3.03), (0.24, 0.10, 0.04), "glow_red", bevel=0, lv=1)
        back.box((s * 1.50, 2.44, 3.03), (0.24, 0.10, 0.04), "glow_amber", bevel=0, lv=1)
        # exhaust stacks: fat pipes in a slotted sleeve
        top = mir(STACK, s)
        lo = Vector((top.x, 2.98, top.z))
        b.box((top.x, 3.08, top.z), (0.44, 0.16, 0.44), "rb_iron", bevel=0.04, lv=1)
        b.tube(lo, top - Vector((0, 0.03 if r.lod < 2 else -0.005, 0)), 0.135, "rb_iron", 20, chamfer=0, open=1, lv=2)
        b.tube((top.x, 3.20, top.z), (top.x, 3.56, top.z), 0.18, "rb_steel", 20, chamfer=0.02, lv=1)
        b.ring((top.x, 3.64, top.z), Y, 0.12, 0.17, 0, 0.085, "safety", 20, chamfer=0.01, lv=1)
        for k in range(6 if r.lod == 0 else 0):
            a = math.radians(30 + 60 * k)
            b.box((top.x + math.sin(a) * 0.171, 3.38, top.z + math.cos(a) * 0.171), (0.055, 0.22, 0.03), "vent", (0, 30 + 60 * k, 0), 0)
        b.box((top.x, 3.70, top.z - 0.165), (0.12, 0.10, 0.05), "rb_iron", bevel=0.01, lv=0)
    b.tube((-1.18, 2.98, -2.80), (-1.18, 3.13, -2.80), 0.06, "rb_iron", 12, open=1, lv=1)


def cooler(r, body, i):
    """Cooling fan in a fat ring with a three-bar guard; the rotor is a part of its own."""
    c = FANS[i]
    b = HPen(body)
    b.ring((c.x, 3.04, c.z), Y, FAN_R * 1.03, FAN_R * 1.20, 0, 0.22, "rb_steel", 36, chamfer=0.03, lv=2)
    b.tube((c.x, 3.04, c.z), (c.x, 3.065, c.z), FAN_R * 1.05, "vent", 28, chamfer=0, open=1, lv=2)
    for k in range(3):                                      # guard bars, the middle one a little higher
        b.box((c.x, 3.268 + (0.008 if k == 1 else 0), c.z), (0.055, 0.032 if k != 1 else 0.034, FAN_R * 2.24), "rb_iron", (0, 60 * k + 0.001, 0), 0.0, lv=1)
    b.tube((c.x, 3.25, c.z), (c.x, 3.315, c.z), 0.15, "rb_iron", 20, chamfer=0.02, lv=1)
    b.tube((c.x, 3.31, c.z), (c.x, 3.325, c.z), 0.085, "glow_cyan", 16, chamfer=0, open=1, lv=1)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        b.box((c.x + math.sin(a) * FAN_R * 1.16, 3.15, c.z + math.cos(a) * FAN_R * 1.16), (0.18, 0.26, 0.14), "safety", (0, 45 + 90 * k, 0), 0.025, lv=1)
    p = r.part(f"Luefter{i}", c, body)
    hub = Vector((c.x, 3.15, c.z))
    fan(p, hub, Y, 0.13, FAN_R * 0.95, 5, (0.20, 0.36), (36, 24), "rb_light", sweep=-14, thick=0.12, fine=False)
    HPen(p).lathe(hub, Y, [(0, -0.055), (0.15, -0.055), (0.15, 0.05), (0.10, 0.075), (0, 0.075)], "safety", 20, lv=2)


def steps(r, body):
    """Notch beside the cab: tread plates, ladder and grab rails on the right, the strapped hydraulic tank on the left."""
    b = HPen(body)
    y1 = TUB_Y[1]
    z0, z1 = NOTCH
    for s in (-1, 1):
        f = HPen(body, bone_frame((s * 1.60, y1, (z0 + z1) / 2), X, Z, Y))
        f.plate(cut(-0.33, 0.33, -0.46, 0.46, 0.05), -0.02, 0.03, "rb_steel", 0.012, lv=1)
    for i in range(4):
        b.box((1.60, y1 + 0.032, z0 + 0.17 + i * 0.22), (0.50, 0.024, 0.07), "rb_iron", bevel=0, lv=0)
    lz = (z0 + z1) / 2
    for e in (-1, 1):                                        # the ladder hooks over the step
        z = lz + e * 0.23
        b.hose([(2.245, 0.62, z), (2.245, y1 + 0.06, z), (1.90, y1 + 0.06, z), (1.90, y1 - 0.02, z)], 0.036, "safety", 0.06, 8, lv=1)
        b.tube((2.16, 1.20, z), (2.24, 1.20, z), 0.026, "rb_iron", 8, chamfer=0, open=3, lv=0)
        b.tube((1.98, 1.98, z), (2.24, 1.98, z), 0.026, "rb_iron", 8, chamfer=0, open=3, lv=0)
    for i in range(6):
        b.box((2.245, 0.74 + i * 0.30, lz), (0.055, 0.045, 0.46), "rb_light", bevel=0.012, lv=1)
    b.hose([(1.88, y1, z1 - 0.10), (1.88, 3.10, z1 - 0.10), (1.40, 3.10, z1 + 0.10), (1.40, DECK - 0.03, z1 + 0.10)], 0.034, "safety", 0.10, 8, lv=1)   # grab bar by the door
    c = Vector((-1.61, y1 + 0.33, lz))
    shell(body, c, Z, [(0.05, -0.44, "rb_steel"), (0.20, -0.42, "rb_steel"), (0.27, -0.34, "rb_light"), (0.27, 0.34, "rb_steel"), (0.20, 0.42, "rb_steel"), (0.05, 0.44, "rb_steel")], 28)
    for e in (-0.22, 0.22):
        b.band(c, Z, 0.27, 0.297, e - 0.045, e + 0.045, "safety", 28, lv=1)
        b.box((c.x, y1 + 0.06, lz + e), (0.44, 0.12, 0.14), "rb_iron", bevel=0.02, lv=2)
    b.tube((c.x + 0.05, c.y + 0.24, lz), (c.x + 0.05, c.y + 0.34, lz), 0.05, "iron", 10, lv=0)
    b.hose([(c.x + 0.05, c.y + 0.32, lz), (c.x + 0.05, c.y + 0.42, lz), (-1.18, c.y + 0.42, lz)], 0.032, "hose", 0.09, 8, lv=1)


def screen_frame():
    a, c = SCREEN
    up = (c - a).normalized()
    n = Vector((0, -up.z, up.y))
    return a, up, n if n.z > 0 else -n


def cab(r, body):
    """Angular cab: thick side profile, one wide windscreen, lamps on the roof edge, the cupola for the rider."""
    b = HPen(body)
    a, up, n = screen_frame()
    back = [(0.32, 2.30), (1.05, 2.30), (1.05, 3.70), (0.42, 3.70), (0.32, 3.58)]
    main = [(0.88, 2.30), (2.70, 2.30), (2.92, 2.72), (2.92, 2.88)] + [(p.z, p.y) for p in (a - up * 0.02, a + up * 0.74)] + [(2.36, 3.80), (0.98, 3.80), (0.88, 3.70)]
    prism_x(body, back, -CAB_W + 0.05, CAB_W - 0.05, "rb_dark", 0.05)
    prism_x(body, main, -CAB_W, CAB_W, "rb_light", 0.06, 2)
    # windscreen in a dark frame (the wiper needs its middle clear)
    f = HPen(body, bone_frame(a, X, up, n))
    f.plate(cut(-1.12, 1.12, 0.015, 0.715, 0.09), -0.03, 0.012, "rb_iron", 0.0, lv=2)
    f.plate(cut(-1.03, 1.03, 0.085, 0.650, 0.08), -0.02, 0.022 if r.lod < 2 else 0.03, "visor", 0.0, lv=2)
    f.box((0, 0.755, 0.05), (2.36, 0.09, 0.20), "safety", bevel=0.025, lv=2)
    for s in (-1, 1):
        f.box((s * 1.14, 0.36, 0.02), (0.10, 0.74, 0.09), "rb_steel", bevel=0.02, lv=1)
        # side windows, belt of rivets below them
        side = HPen(body, bone_frame((s * CAB_W, 0, 0), Z, Y, (s, 0, 0)))
        poly = [(1.52, 3.18), (2.58, 3.18), (2.32, 3.62), (1.52, 3.62)]
        side.plate([(1.46, 3.12), (2.68, 3.12), (2.36, 3.68), (1.46, 3.68)], -0.03, 0.022, "rb_iron", 0.0, lv=2)
        side.plate(poly, -0.02, 0.034, "visor", 0.0, lv=2)
        # lamps on the roof edge beside the cupola
        b.box((s * 0.88, 3.86, 2.30), (0.52, 0.17, 0.20), "rb_iron", bevel=0.03, lv=1)
        for e in (-1, 1):
            b.box((s * 0.88 + e * 0.12, 3.865, 2.405), (0.17, 0.11, 0.03), "glow_amber", bevel=0, lv=1)
    left = HPen(body, bone_frame((-CAB_W, 0, 0), Z, Y, (-1, 0, 0)))
    left.plate(cut(0.94, 1.36, 3.12, 3.68, 0.05), -0.03, 0.022, "rb_iron", 0.0, lv=1)
    left.plate(cut(1.00, 1.30, 3.18, 3.62, 0.04), -0.02, 0.034, "visor", 0.0, lv=1)
    # door frame on the right wall, dark recess behind the door
    right = HPen(body, bone_frame((0, 0, 0), Z, Y, X))
    right.plate(cut(0.50, 1.405, 2.36, 3.67, 0.08), 1.10, 1.250, "rb_iron", 0.015, lv=2)
    right.plate(cut(0.60, 1.29, 2.44, 3.60, 0.04), 1.20, 1.258, "vent", 0.0, lv=0)
    # back wall: grille and hazard plate
    b.box((0, 3.44, 0.32), (1.30, 0.26, 0.06), "rb_iron", bevel=0.02, lv=1)
    for i in range(5):
        b.box((-0.46 + i * 0.23, 3.44, 0.287), (0.13, 0.17, 0.02), "vent", bevel=0, lv=0)
    b.hazard((0, 3.17, 0.315), (1.70, 0.13, 0.03), 8, rot=(0, 180, 0))
    # cupola: fat collar with four lit periscopes
    c = CUPOLA
    b.ring(c - Vector((0, 0.05, 0)), Y, CUPOLA_R, CUPOLA_R + 0.13, 0, 0.17 if r.lod < 2 else 0.215, "rb_steel", 40, chamfer=0.03, lv=2)
    b.ring(c + Vector((0, 0.115, 0)), Y, CUPOLA_R - 0.02, CUPOLA_R + 0.10, 0, 0.055, "safety", 40, chamfer=0.015, lv=1)
    for ang in (-60, 60, -120, 120, 0):
        q = HPen(body, trs(c + Vector((0, 0.045, 0)), (0, ang, 0)))
        q.box((0, 0, CUPOLA_R + 0.12), (0.26, 0.13, 0.12), "rb_iron", bevel=0.02, lv=1)
        q.box((0, 0.01, CUPOLA_R + 0.18), (0.18, 0.06, 0.02), "glow_cyan", bevel=0, lv=1)
    b.box(c + Vector((0, 0.13, -CUPOLA_R - 0.105)), (0.46, 0.09, 0.11), "rb_iron", bevel=0.02, lv=1)
    b.tube((0, 3.58, 0.50), (0, 3.775, 0.48), 0.10, "rb_iron", 16, open=1, lv=1)


def mount(r, body):
    """Octagonal drill mount: plated block, four orange clamps, feed cylinders on top, round nose for the telescope."""
    b = HPen(body)
    c0, c1 = HOUSING

    def ring8(rad, z):
        """Octagon over the flats `rad`, points right half from the bottom up."""
        k = rad * math.tan(math.radians(22.5))
        return z, [(k, AXIS.y - rad), (rad, AXIS.y - k), (rad, AXIS.y + k), (k, AXIS.y + rad)]
    slab(body, [ring8(OCT, 2.50), ring8(OCT, c0 + 0.76), ring8(OCT - 0.10, c0 + 0.90)], "rb_dark", 0.045)
    k = OCT * math.tan(math.radians(22.5))
    for i in range(8):
        d, t = spoke(45 * i)
        f = HPen(body, bone_frame(drill_axis(0) + d * OCT, Z, t, d))
        if i % 2 == 0 and i != 6:
            f.plate(cut(2.98, c0 + 0.70, -k + 0.07, k - 0.07, 0.08), -0.03, 0.04, "rb_steel", 0.018, lv=1)
            rivets(f, [(u, v, 0.04) for u in (3.08, c0 + 0.60) for v in (-k + 0.17, 0, k - 0.17)])
        elif i % 2:
            up = i in (1, 3)
            f.box((c0 + 0.44, 0, 0.05), (0.66, 0.62, 0.24), "safety", bevel=0.05, lv=2 if up else 1)       # clamp
            for u in (c0 + 0.25, c0 + 0.63):
                for v in (-0.17, 0.17):
                    hexbolt(f, (u, v, 0.17), (0, 0, 1), 0.065)
    # nose collar with a lit groove, front face round the barrel
    shell(body, drill_axis(c0 + 0.84), Z, [(1.035, 0.0, "rb_iron"), (1.15, 0.0, "rb_steel"), (1.15, 0.345, "rb_steel"), (1.10, 0.40, "rb_iron"), (1.035, 0.40, "rb_iron")], 56)
    b.band(drill_axis(c0 + 0.84), Z, 1.15, 1.162, 0.11, 0.19, "glow_cyan", 56, lv=1)
    # feed cylinders on the upper flat, their hoses run to the hull
    top = AXIS.y + OCT
    for s in (-1, 1):
        x = s * 0.30
        b.tube((x, top + 0.115, 3.02), (x, top + 0.115, 3.56), 0.10, "rb_light", 18, chamfer=0.02, lv=1)
        b.tube((x, top + 0.115, 3.55), (x, top + 0.115, 3.74), 0.055, "chrome", 12, lv=1)
        b.box((x, top + 0.09, 3.12), (0.24, 0.20, 0.13), "rb_iron", bevel=0.025, lv=1)
    b.box((0, top + 0.02, 3.66), (0.92, 0.30, 0.12), "safety", bevel=0.03, lv=1)


def telescope(r, t0, t1):
    """Two sliding stages in the mount and the drive head behind the collar."""
    b0, b1 = HPen(t0), HPen(t1)
    c0, c1 = HOUSING
    b0.tube(drill_axis(c0 + 0.22), drill_axis(c1 + 0.10), 1.00, "chrome", 48 if r.lod < 2 else 60, chamfer=0, open=3 if r.lod < 2 else 0, lv=2)
    b0.ring(drill_axis(c1 + 0.03), Z, 0.90, 1.10, 0, 0.11, "rb_iron", 48, chamfer=0.02, lv=1)
    b1.tube(drill_axis(c0 + 0.28), drill_axis(c1 + 0.19), 0.88, "chrome", 44, chamfer=0, open=3, lv=2)
    shell(t1, drill_axis(c1 + 0.17), Z, [(0.40, 0.0, "rb_iron"), (0.98, 0.0, "rb_iron"), (1.06, 0.03, "rb_dark"), (1.06, CROWN_Z - c1 - 0.17, "rb_iron"),
                                         (0.40, CROWN_Z - c1 - 0.17, "rb_iron")], 44)


# ------------------------------------------------------------------ the bit
def cone_r(z):
    """Radius of the bare cone: a bullet, full at the collar."""
    u = min(1.0, max(0.0, (z - SEGMENTS[0][0]) / (TIP[0] - SEGMENTS[0][0])))
    return CONE[1] + (CONE[0] - CONE[1]) * (1 - u ** 1.3)


STARTS = 2                                  # flights side by side: a steep spiral that still reads from afar


def pitch(z):
    """Distance between neighbouring flights along the axis: they close up towards the tip."""
    return 0.44 * cone_r(z) + 0.11


def spiral():
    """[(turns, z)] along the flight, from behind the first seam to beyond the last one."""
    z, turn, out = SEGMENTS[0][0] - 0.40, 0.0, []
    while z < TIP[0] + 0.30:
        out.append((turn, z))
        z += 0.004
        turn += 0.004 / (STARTS * pitch(z))
    return out


SPIRAL = spiral()


def flight_z(turn):
    """Place of a flight after so many turns."""
    lo, hi = 0, len(SPIRAL) - 1
    while hi - lo > 1:
        mid = (lo + hi) // 2
        lo, hi = (mid, hi) if SPIRAL[mid][0] <= turn else (lo, mid)
    (a, za), (b, zb) = SPIRAL[lo], SPIRAL[hi]
    return za + (zb - za) * (turn - a) / (b - a)


FLIGHT = ((-0.34, -0.10, "rb_cone"), (-0.25, 0.15, "rb_flight"), (0.10, 0.31, "safety"), (0.24, 0.27, "rb_cone"), (0.29, -0.10, "rb_cone"))


def flight(part, z0, z1, phase):
    """The piece of a spiral flight between two seams, cut off flat at both: a fat thread with a steep front edge.
    FLIGHT = section in shares of the pitch (along the axis, above the cone, colour of the stretch to the next point)."""
    lod = part.tool.lod
    per = (56, 24, 10)[lod]
    sec = FLIGHT if lod < 2 else (FLIGHT[0], FLIGHT[1], FLIGHT[3][:2] + ("safety",), FLIGHT[4])
    first = next(t for t, z in SPIRAL if z + 0.45 * pitch(z) >= z0)
    last = next(t for t, z in SPIRAL if z - 0.45 * pitch(z) >= z1)
    i0, i1 = math.floor(first * per) - 1, math.ceil(last * per) + 1
    n = len(sec)
    with V.Scratch(part) as bm:
        rings = []
        for i in range(max(0, i0), i1 + 1):
            z = flight_z(i / per)
            d, _ = spoke(360.0 * (i / per + phase))
            p = pitch(z)
            rings.append([bm.verts.new(K.B(drill_axis(z + u * p) + d * (cone_r(z + u * p) + h * p))) for u, h, _ in sec])
        made = []

        def face(vs, color):
            f = bm.faces.new(vs)
            f.material_index, f.smooth = part._slot(color), True
            made.append(f)
        for a, b in zip(rings, rings[1:]):
            for k in range(n):
                face((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]), sec[k][2])
        face(tuple(reversed(rings[0])), "rb_cone")
        face(tuple(rings[-1]), "rb_cone")
        bmesh.ops.recalc_face_normals(bm, faces=made)
        for z, over in ((z0 + 0.004, False), (z1 - 0.004, True)):        # inside the end faces of the cone
            geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
            bmesh.ops.bisect_plane(bm, geom=geom, dist=0.0015, plane_co=K.B((0, 0, z)), plane_no=K.B(Z), clear_inner=not over, clear_outer=over)
            rim = [e for e in bm.edges if len(e.link_faces) == 1]
            for f in bmesh.ops.holes_fill(bm, edges=rim, sides=0)["faces"]:
                f.material_index, f.smooth = part._slot("rb_cone"), True


def segment(r, part, i):
    """Cone segment: bare cone, its piece of the flight and the picks on the crest."""
    z0, z1 = SEGMENTS[i]
    zs = [z0 + (z1 - z0) * k / 3 for k in range(4)] if r.lod == 0 else [z0, z1]
    shell(part, drill_axis(0), Z, [(cone_r(z0) * 0.80, z0, "rb_iron")] + [(cone_r(z), z, "rb_iron") for z in zs] + [(cone_r(z1) * 0.80, z1, "rb_iron")], 52 - i * 6)
    for k in range(STARTS):
        flight(part, z0, z1, k / STARTS)
    if r.lod == 2:
        return
    b = HPen(part)
    for k in range(80):                                      # picks on the crest, on both flights in turn
        turn = 0.04 + k / 13.0
        if turn > SPIRAL[-1][0] - 0.2:
            break
        z = flight_z(turn)
        p = pitch(z)
        at = z + 0.13 * p
        size = 0.14 + 0.24 * p
        if at - size * 0.34 < z0 or at + size * 0.45 > z1:
            continue
        d, t = spoke(360.0 * (turn + (k % STARTS) / STARTS))
        wedge_tooth(b, drill_axis(at) + d * (cone_r(at) + 0.24 * p), (d * 0.85 + t * 0.45 + Vector((0, 0, 0.25))).normalized(), Z, size)


def shaft(r, t1):
    """Dark shaft inside the segments: closes the seams between them."""
    rows = [(0, CROWN_Z + 0.28), (1.05, CROWN_Z + 0.28)]
    for z0, z1 in SEGMENTS:
        rows += [(cone_r(z0) * 0.92, z0 - 0.004), (cone_r(z1) * 0.92, z1 + 0.004)]
    HPen(t1).lathe(drill_axis(0), Z, rows + [(0.22, TIP[0] + 0.02), (0, TIP[0] + 0.02)], "vent", 36, lv=2)


def collar(r, part):
    """Toothed collar behind the cone: a heavy ring with ten bucket teeth."""
    b = HPen(part)
    z = CROWN_Z
    shell(part, drill_axis(z), Z, [(0.90, 0.0, "rb_iron"), (1.42, 0.0, "rb_dark"), (1.55, 0.05, "rb_steel"), (1.55, 0.21, "rb_steel"), (1.46, 0.30, "rb_dark"),
                                   (0.90, 0.30, "rb_iron")], 56)
    for k in range(10):
        d, t = spoke(36 * k + 9)
        base = drill_axis(z + 0.13) + d * 1.53
        f = HPen(part, bone_frame(base, t, d, Z))
        f.box((0, 0, 0), (0.30, 0.17, 0.24), "rb_iron", bevel=0.035, lv=1)
        wedge_tooth(b, base + d * 0.03, (d + Vector((0, 0, 0.35)) + t * -0.35).normalized(), t, 0.32)
        d, t = spoke(36 * k + 27)
        hexbolt(b, drill_axis(z + 0.13) + d * 1.55, d, 0.055)


def pilot(r, part):
    """Pilot bit: fat steel point with three cutting fins."""
    z0, z1 = TIP
    HPen(part).lathe(drill_axis(0), Z, [(0, z0), (0.30, z0), (0.30, z0 + 0.05), (0.235, z0 + 0.11), (0.17, z0 + 0.25), (0.05, z1 - 0.015), (0, z1)], "chrome", 24, lv=2)
    for k in range(3):                                       # they cross inside the point: 6 mm apart along it
        d, t = spoke(120 * k + 20)
        f = HPen(part, bone_frame(drill_axis(z0 + 0.006 * k), d, t, Z))
        f.loft([[(0.0, -0.045, 0.06), (0.37, -0.045, 0.06), (0.37, 0.03, 0.06), (0.0, 0.03, 0.06)],
                [(0.0, -0.04, 0.17), (0.33, -0.04, 0.17), (0.33, 0.005, 0.17), (0.0, 0.03, 0.17)],
                [(0.0, -0.02, 0.33), (0.08, -0.02, 0.33), (0.08, 0.005, 0.33), (0.0, 0.02, 0.33)]], "tooth", 0, lv=1)


# ------------------------------------------------------------------ moving extras
def outrigger(r, body, key):
    """Arm (turns about z out and down), telescopic tube (slides along the arm) and the foot (turns on so it lies flat)."""
    s, z = LEGS[key]
    px, py = LEG_PIVOT
    piv = Vector((s * px, py, z))
    b = HPen(body)
    b.box(piv + Vector((-s * 0.155, 0.0, 0.0)), (0.13, 0.58, 0.50), "rb_iron", bevel=0.04, lv=2)
    for e in (-1, 1):
        b.box(piv + Vector((-s * 0.05, 0.0, e * 0.225)), (0.22, 0.30, 0.055), "rb_iron", bevel=0.015, lv=1)
    arm = r.part("Stuetze_" + key, piv, body)
    a = HPen(arm)
    a.tube(piv - Vector((0, 0, 0.185)), piv + Vector((0, 0, 0.185)), 0.135, "safety", 20, chamfer=0.02, lv=2)
    for e in (-1, 1):
        a.tube(piv + Vector((0, 0, e * 0.15)), piv + Vector((0, 0, e * 0.27)), 0.045, "iron", 10, chamfer=0, open=1, lv=0)
        a.tube(piv + Vector((0, 0, e * 0.256)), piv + Vector((0, 0, e * 0.30)), 0.075, "iron", 6, chamfer=0, lv=0)
    top = piv + Vector((0, LEG_LEN, 0))
    a.box((piv + top) / 2 + Vector((s * 0.008, 0.05, 0)), (0.145, LEG_LEN - 0.10, 0.30), "rb_steel", bevel=0.035, lv=2)
    a.box(top - Vector((-s * 0.005, 0.06, 0)), (0.18, 0.14, 0.34), "safety", bevel=0.03, lv=1)
    a.box((piv + top) / 2 + Vector((s * 0.082, 0.06, 0)), (0.02, LEG_LEN * 0.52, 0.12), "rb_iron", bevel=0, lv=1)
    a.box((piv + top) / 2 + Vector((s * 0.090, 0.06, 0)), (0.02, LEG_LEN * 0.46, 0.06), "glow_cyan", bevel=0, lv=2)
    tb = r.part("Stuetzrohr_" + key, piv + Vector((0, 0.30, 0)), arm)
    HPen(tb).tube(piv + Vector((0, 0.30, 0)), piv + Vector((0, LEG_FOOT + 0.02, 0)), 0.058, "chrome", 14, chamfer=0, lv=1)
    ft = r.part("Stuetzfuss_" + key, piv + Vector((0, LEG_FOOT, 0)), tb)
    f = HPen(ft)
    fc = piv + Vector((0, LEG_FOOT, 0))
    f.tube(fc - Vector((0, 0, 0.11)), fc + Vector((0, 0, 0.11)), 0.072, "rb_iron", 12, chamfer=0.01, lv=1)
    f.loft([[(fc.x + x * 0.09, fc.y + 0.03, z + zz * 0.13) for x, zz in ((-1, -1), (1, -1), (1, 1), (-1, 1))],
            [(fc.x + x * 0.167, fc.y + 0.10, z + zz * 0.25) for x, zz in ((-1, -1), (1, -1), (1, 1), (-1, 1))],
            [(fc.x + x * 0.167, fc.y + 0.16, z + zz * 0.25) for x, zz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]], "rb_dark", 0.018, lv=2)


def louvres(r, body):
    for i in range(6):
        y = 2.72 - i * 0.165
        p = r.part(f"Lamelle{i}", (0, y, -3.14), body)
        HPen(p).box((0, y - 0.074, -3.14), (1.98, 0.148, 0.030), "rb_steel" if i % 2 else "rb_light", bevel=0.010, lv=1 if r.lod < 2 else 2)


def door(r, body):
    """Cab door, 1.2 m high above the step: hinged at its front edge."""
    p = r.part("Kabinentuer", DOOR, body)
    b = HPen(p)
    x, y, z = DOOR
    side = HPen(p, bone_frame((x, 0, 0), Z, Y, X))
    side.plate([(z - 0.70, 2.48), (z - 0.05, 2.48), (z - 0.05, 3.60), (z - 0.62, 3.60), (z - 0.70, 3.52)], -0.034, 0.022, "safety", 0.014, lv=2)
    side.plate(cut(z - 0.62, z - 0.13, 3.06, 3.50, 0.06), 0.01, 0.032, "rb_iron", 0, lv=1)
    side.plate(cut(z - 0.57, z - 0.18, 3.11, 3.45, 0.05), 0.02, 0.042, "visor", 0, lv=1)
    side.plate(cut(z - 0.60, z - 0.15, 2.54, 2.94, 0.06), 0.01, 0.036, "rb_steel", 0.01, lv=1)
    b.bar([(x + 0.01, 2.90, z - 0.655), (x + 0.075, 2.90, z - 0.655), (x + 0.075, 3.14, z - 0.655), (x + 0.01, 3.14, z - 0.655)], 0.017, "chrome", 0.03, 6, lv=0)
    for yy in (2.60, 3.34):
        b.tube((x, yy, z), (x, yy + 0.13, z), 0.032, "rb_iron", 10, chamfer=0, lv=0)
        b.box((x + 0.01, yy + 0.065, z - 0.06), (0.05, 0.09, 0.14), "rb_iron", bevel=0.008, lv=0)


def hatch(r, body):
    c = CUPOLA
    pivot = c + Vector((0, 0.21, -CUPOLA_R - 0.04))
    p = r.part("Lukendeckel", pivot, body)
    b = HPen(p)
    cc = c + Vector((0, 0.18, 0))
    R = CUPOLA_R + 0.03
    b.lathe(cc, Y, [(0, 0.06), (R * 0.62, 0.06), (R * 0.70, 0.045), (R * 0.93, 0.040), (R, 0.012), (R, -0.006), (0, -0.006)], "rb_light", 36, lv=2)
    b.screws(cc + Vector((0, 0.042, 0)), Y, R * 0.82, 10, 0.026, phase=math.pi / 10 + math.pi / 2)
    b.box(cc + Vector((0, 0.05, -CUPOLA_R * 0.84)), (0.30, 0.05, 0.30), "rb_iron", bevel=0.012, lv=1)
    b.tube(pivot - Vector((0.20, 0, 0)), pivot + Vector((0.20, 0, 0)), 0.045, "safety", 12, lv=1)
    b.bar([(-0.15, cc.y + 0.05, cc.z + 0.12), (-0.15, cc.y + 0.084, cc.z + 0.12), (0.15, cc.y + 0.084, cc.z + 0.12), (0.15, cc.y + 0.05, cc.z + 0.12)], 0.017, "safety", 0.02, 6, lv=0)
    # underside, seen while the hatch stands open: padded disc and a lamp
    b.lathe(cc, (0, -1, 0), [(CUPOLA_R - 0.05, 0), (CUPOLA_R - 0.08, 0.035), (0, 0.035)], "rb_iron", 28, lv=1)
    b.tube(cc - Vector((0, 0.03, 0)), cc - Vector((0, 0.055, 0)), 0.11, "glow_cyan", 16, chamfer=0, open=1, lv=1)


def stack_flap(r, body, s):
    top = mir(STACK, s)
    pivot = top + Vector((0, 0.03, -0.16))
    p = r.part("Auspuffklappe_" + side_tag(s), pivot, body)
    b = HPen(p)
    b.lathe(top + Vector((0, 0.03, 0)), Y, [(0, 0.03), (0.13, 0.03), (0.165, 0.005), (0.165, -0.015), (0, -0.015)], "rb_iron", 20, lv=2)
    b.tube(pivot - Vector((0.07, 0, 0)), pivot + Vector((0.07, 0, 0)), 0.026, "safety", 10, lv=0)


def wiper(r, body):
    a, up, n = screen_frame()
    base = a + up * 0.02 + n * 0.03
    p = r.part("Wischer", base, body)
    b = HPen(p)
    b.tube(base - n * 0.025, base + n * 0.05, 0.045, "rb_iron", 10, lv=1)
    b.tube(base + n * 0.045, base + n * 0.045 + up * 0.52, 0.015, "rb_iron", 6, chamfer=0, lv=1)
    HPen(p, bone_frame(base + n * 0.060 + up * 0.36, X, up, n)).box((0, 0, 0), (0.035, 0.40, 0.022), "rubber", bevel=0.0, lv=1)
    return n


def aerial(r, body):
    a = r.part("Antenne0", (-1.18, 3.12, -2.80), body)
    q = HPen(a)
    q.tube((-1.18, 3.10, -2.80), (-1.18, 3.24, -2.80), 0.036, "safety", 10, lv=1)
    q.tube((-1.18, 3.22, -2.80), (-1.18, 3.98, -2.80), 0.013, "rb_iron", 6, 0.009, open=3, lv=1)
    q.tube((-1.18, 3.96, -2.80), (-1.18, 4.03, -2.80), 0.028, "safety", 8, lv=1)


def status_lamp(r, body):
    p = r.part("Statusleuchte", (0.0, 3.78, 0.48), body)
    HPen(p).lathe((0.0, 3.78, 0.48), Y, [(0, 0), (0.08, 0), (0.085, 0.07), (0.06, 0.13), (0, 0.15)], "lamp", 18, lv=2)


# ------------------------------------------------------------------ stage parts
def plough(r, p):
    """Stage 1: ramp profile. A curved plough blade in front of the tracks, low in the middle, on two push arms."""
    b = HPen(p)

    def profile(x, y1):
        """Cross section (z, y) of the blade: hollow front, thick back."""
        y0 = 0.20
        h = y1 - y0
        if r.lod == 2:
            return [(x, y0, 3.80), (x, y0, 4.05), (x, y1, 3.95), (x, y1, 3.70)]
        return [(x, y0, 3.86), (x, y0 + 0.02, 4.07), (x, y0 + h * 0.35, 3.90), (x, y0 + h * 0.70, 3.86), (x, y1, 3.97), (x, y1, 3.82), (x, y0 + h * 0.5, 3.66)]
    b.loft([profile(x, y) for x, y in ((-2.20, 1.06), (-1.36, 1.22), (-0.62, 0.66), (0.62, 0.66), (1.36, 1.22), (2.20, 1.06))], "rb_steel", 0.02, angle=28.0, lv=2)
    for x0, x1 in ((-2.18, -0.76), (-0.72, 0.72), (0.76, 2.18)):       # cutting edge in three pieces
        b.box(((x0 + x1) / 2, 0.215, 4.02), (x1 - x0, 0.17, 0.10), "tooth", bevel=0.02, lv=1)
    for s in (-1, 1):
        b.box((s * 0.99, 0.70, 3.36), (0.22, 0.24, 0.72), "safety", bevel=0.04, lv=2)
        b.box((s * 0.99, 0.80, 3.02), (0.27, 0.36, 0.26), "rb_iron", bevel=0.04, lv=1)
        b.box((s * 2.17, 0.69, 3.86), (0.13, 0.90, 0.27), "safety", bevel=0.03, lv=1)


def ore(r, p, c, size, seed, color):
    """Lump of ore: a ball with few faces, pushed out of shape."""
    n, rows = (6, 4) if r.lod == 0 else (5, 3) if r.lod == 1 else (4, 2)
    v, f = turned([(0, -1)] + [(math.sin(math.pi * i / rows), -math.cos(math.pi * i / rows)) for i in range(1, rows)] + [(0, 1)], n)
    v = [tuple(Vector(q) * (0.86 + 0.24 * abs(math.sin(seed * 12.9 + i * 78.2)))) for i, q in enumerate(v)]
    p.add((v, f), trs(c, (seed * 50, seed * 83, seed * 31), (size, size * 0.86, size)), color, keep=True)


def hopper(r, p):
    """Stage 2: open hopper on the rear deck between the stacks, heaped with ore, with a light gauge at the back."""
    b = HPen(p)
    z0, z1 = -2.93, -2.36
    b.loft([[(-1.06, 3.03, z0 + 0.03), (1.06, 3.03, z0 + 0.03), (1.06, 3.03, z1), (-1.06, 3.03, z1)],
            [(-1.10, 3.70, z0), (1.10, 3.70, z0), (1.10, 3.70, z1), (-1.10, 3.70, z1)]], "rb_steel", 0.03, lv=2)
    for zz in (z0 - 0.005, z1 + 0.005):
        b.box((0, 3.71, zz), (2.32, 0.14, 0.09), "safety", bevel=0.025, lv=1 if zz > -2.5 else 2)
    for s in (-1, 1):
        b.box((s * 1.105, 3.71, (z0 + z1) / 2), (0.09, 0.125, z1 - z0), "safety", bevel=0.02, lv=1)
        for x in (0.36, 1.0):
            b.box((s * x, 3.36, z0 + 0.005), (0.10, 0.58, 0.08), "rb_iron", bevel=0.02, lv=1)
    for i in range(3):
        b.box((-0.68 + i * 0.68, 3.36, z0 + 0.012), (0.34 if i == 1 else 0.36, 0.20, 0.05), "rb_iron", bevel=0, lv=1)
        b.box((-0.68 + i * 0.68, 3.36, z0 + 0.002), (0.27, 0.12, 0.06), "glow_cyan" if i < 2 else "rb_dark", bevel=0, lv=1)
    zc = (z0 + z1) / 2
    for i, (x, y, dz, size, col) in enumerate(((-0.82, 3.72, 0.02, 0.22, 0), (-0.45, 3.77, -0.05, 0.25, 1), (-0.05, 3.80, 0.04, 0.25, 0), (0.36, 3.76, -0.04, 0.26, 0),
                                               (0.78, 3.72, 0.03, 0.23, 1), (-0.62, 3.70, 0.14, 0.17, 0), (0.17, 3.74, -0.15, 0.17, 1), (0.60, 3.74, 0.15, 0.16, 0),
                                               (-0.24, 3.74, -0.15, 0.16, 0), (0.16, 3.73, 0.17, 0.15, 1))):
        ore(r, p, (x, y, zc + dz), size, i + 1.3, ("rb_ore", "rb_ore_light")[col])


def big_crown(r, p):
    """Stage 3: wider bit (tube r 5.5 m): a second, wider ring of heavy bucket teeth behind the collar."""
    b = HPen(p)
    z = CROWN_Z
    shell(p, drill_axis(z - 0.23), Z, [(1.22, 0.0, "rb_iron"), (1.60, 0.0, "safety"), (1.70, 0.05, "safety"), (1.70, 0.16, "rb_dark"), (1.60, 0.235, "rb_iron"),
                                       (1.22, 0.235, "rb_iron")], 56)
    for k in range(10):
        d, t = spoke(36 * k + 27)
        base = drill_axis(z - 0.10) + d * 1.67
        HPen(p, bone_frame(base, t, d, Z)).box((0, 0, 0), (0.34, 0.20, 0.23), "rb_iron", bevel=0.035, lv=1)
        wedge_tooth(b, base + d * 0.04, (d + Vector((0, 0, 0.50)) - t * 0.35).normalized(), t, 0.30)


def plasma_module(r, p):
    """Stage 4: four plasma lances round the mount (hardness H5), the coil round its nose, two cells on the deck (8000 m3)."""
    b = HPen(p)
    c0, c1 = HOUSING
    for deg in (0, 45, 135, 180):                            # beside the mount and on its upper clamps
        d, t = spoke(deg)
        base = drill_axis(c0 + 0.44) + d * (OCT + 0.27)
        side = deg % 90 == 0
        HPen(p, bone_frame(base - d * (0.12 if side else 0.04), t, d, Z)).box((0, 0, 0), (0.30, 0.30 if side else 0.16, 0.40), "rb_iron", bevel=0.03, lv=2)
        c = base + d * 0.12
        b.tube(c - Vector((0, 0, 0.26)), c + Vector((0, 0, 0.62)), 0.115, "rb_light", 18, chamfer=0.02, lv=2)
        b.band(c, Z, 0.115, 0.145, 0.34, 0.46, "safety", 18, lv=1)
        b.lathe(c + Vector((0, 0, 0.615)), Z, [(0.09, 0), (0.07, 0.035), (0.03, 0.05), (0, 0.052)], "glow_magenta", 14, lv=1)
    for s in (-1, 1):
        c = Vector((s * 1.28, 3.40, -0.42))
        for e in (-1, 1) if r.lod < 2 else ():               # steel caps, the lit cell between them
            shell(p, c, Z, [(0.05, e * 0.50, "rb_steel"), (0.22, e * 0.50, "rb_steel"), (0.30, e * 0.42, "rb_steel"), (0.30, e * 0.20, "rb_iron"), (0.05, e * 0.20, "rb_iron")], 24)
            b.box(c + Vector((0, -0.27, e * 0.32)), (0.40, 0.16, 0.16), "rb_iron", bevel=0.02, lv=2)
        if r.lod == 2:
            shell(p, c, Z, [(0.05, -0.50, "rb_steel"), (0.28, -0.46, "rb_steel"), (0.28, 0.46, "rb_steel"), (0.05, 0.50, "rb_steel")], 32)
            b.box(c - Vector((0, 0.27, 0)), (0.40, 0.16, 0.80), "rb_iron", bevel=0, lv=2)
            continue
        shell(p, c, Z, [(0.05, -0.21, "glow_magenta"), (0.215, -0.21, "glow_magenta"), (0.215, 0.21, "glow_magenta"), (0.05, 0.21, "glow_magenta")], 24)
        for ang in (90, 210, 330):
            d, t = spoke(ang)
            HPen(p, bone_frame(c + d * 0.265, t, d, Z)).box((0, 0, 0), (0.09, 0.05, 0.46), "safety", bevel=0.01, lv=0)
    coil = r.part("Plasmaspule", drill_axis(c1 - 0.10), p)
    shell(coil, drill_axis(c1 - 0.10), Z, [(1.19, -0.12, "rb_iron"), (1.34, -0.12, "rb_dark"), (1.38, -0.08, "rb_dark"), (1.38, 0.04, "rb_iron"), (1.34, 0.08, "rb_iron"),
                                           (1.19, 0.08, "rb_iron")], 48)
    for k in range(6):
        d, t = spoke(60 * k)
        HPen(coil, bone_frame(drill_axis(c1 - 0.12) + d * 1.37, t, d, Z)).box((0, 0, 0), (0.34, 0.06, 0.09), "glow_magenta", bevel=0, lv=2)
        d, t = spoke(60 * k + 30)
        HPen(coil, bone_frame(drill_axis(c1 - 0.12) + d * 1.36, t, d, Z)).box((0, 0, 0), (0.20, 0.10, 0.24), "rb_steel", bevel=0.02, lv=1)


# ------------------------------------------------------------------ assembly
def build(r):
    r.detail = 2.0
    body = r.part("Rumpf", (0, 1.50, 0))
    tub(r, body), front(r, body), bunker(r, body), steps(r, body), cab(r, body), mount(r, body)
    for tr, s in zip(TRACK, (-1, 1)):
        crawler(r, body, tr, s)
    t0 = r.part("Teleskop0", drill_axis(HOUSING[1]), body)
    t1 = r.part("Teleskop1", drill_axis(HOUSING[1] + 0.10), t0)
    telescope(r, t0, t1)
    shaft(r, t1)
    crn = r.part("Bohrer", drill_axis(CROWN_Z), t1)
    collar(r, crn)
    for i in range(4):
        segment(r, r.part(f"Bohrsegment{i}", drill_axis(SEGMENTS[i][0]), t1), i)
    pilot(r, r.part("Bohrspitze", drill_axis(TIP[0]), t1))
    for key in LEGS:
        outrigger(r, body, key)
    for i in range(2):
        cooler(r, body, i)
    for s in (-1, 1):
        stack_flap(r, body, s)
        beacon(r, body, "Warnleuchte_" + side_tag(s), (s * 0.98, 3.70, 0.62), 0.82)
    louvres(r, body)
    door(r, body)
    hatch(r, body)
    r.screen_normal = wiper(r, body)
    aerial(r, body)
    status_lamp(r, body)

    plough(r, r.part("Rampenschild", (0, 1.0, 3.6), body, stage=1))
    hopper(r, r.part("Bunkermodul", (0, 3.08, -2.60), body, stage=2))
    big_crown(r, r.part("Grosskrone", drill_axis(CROWN_Z), crn, stage=3))
    plasma_module(r, r.part("Plasmamodul", drill_axis(HOUSING[1] - 0.3), body, stage=4))

    motions(r)
    r.anchor("Sitzpunkt", CUPOLA + Vector((0, 0.05, 0)), body)
    r.anchor("Augpunkt", EYE, body)
    r.anchor("Bohrpunkt", drill_axis(TIP[1]), "Bohrspitze")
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
    for i in range(4):                      # one spiral over all four: same rows, so the flight stays in one piece
        m(f"Bohrsegment{i}", "spin", Z, 0, 420, f"cone segment {i}; all four turn together, + winds the flight backwards (rock travels to the bunker)",
          [("Spin", 170, DIG), ("Spin", 12, RIDDEN)])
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
        turns.update({**{f"Bohrsegment{i}": 40 for i in range(4)}, "Bohrer": -10,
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
    ("bohrkopf", dict(target=(0, 2.0, 5.4), yaw=212, pitch=8, distance=7.5, stage=0)),
    ("kette", dict(target=(1.7, 0.8, 0.3), yaw=-70, pitch=6, distance=8.0, stage=0)),
    ("lod0", dict(target=MID, yaw=218, pitch=16, distance=17.5, stage=4)),
    ("lod1", dict(target=MID, yaw=218, pitch=16, distance=17.5, stage=4, level=1)),
    ("lod2", dict(target=MID, yaw=218, pitch=16, distance=17.5, stage=4, level=2)),
)
RIG = {"leans": False, "driveSpeed": DRIVE, "drillAxis": [0, AXIS.y, 0], "stroke": STROKE, "riderFeet": _F, "seat": [round(c, 3) for c in CUPOLA],
       "eye": [round(c, 3) for c in EYE], "outrigger": {"turn": LEG_TURN, "slide": LEG_SLIDE}}
