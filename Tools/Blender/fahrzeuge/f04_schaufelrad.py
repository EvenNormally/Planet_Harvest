"""f04 bucket wheel excavator (BucketWheelDrill, VehicleKind.BucketWheel): tracked strip miner with a slewing machine house.

Shape after the excavator in Docs/Art/Referenzen/Referenz_Bergbau.png: light grey plate on dark castings, orange joints and
girder windows, cyan and amber light, few thick parts with wide chamfers, big rivets.
Undercarriage ("Unterwagen"): two crawler tracks under thick fenders with side skirts and equipment boxes, car body with the
slewing ring, four outrigger jacks, a cable reel. Superstructure ("Oberbau", slews about its pivot in the game): deck with
light bars, two hinge towers, machine house ("Rumpf") with bent shell plates, roof fans and side louvres, operator cab at
the front right, three cast counterweights, mast with a look-out head, back stays and front ropes, a small discharge boom on
the left. Boom ("Ausleger", luffs about its hinge in the game): twin box girders that climb from the hinge to a massive head
over the wheel, the belt between them, a king frame with a top link, two thick arms down to the hub. Wheel ("Schaufelrad",
turns about x in the game): closed ribbed disc with ten hollow claw buckets.
Stage parts: Schwenkantrieb (1, slew drives), Zusatzbunker (2, 12000 m3), Grossrad (3, child of the wheel: lips and
cutters), Strahlwerfer (4, discharge beam).

Code-facing names (Vehicles/BucketWheelRig.cs, VehicleBay.cs, Tests BucketWheelModelTests): Unterwagen (pivot = vehicle
origin), Oberbau (pivot on the slew axis), Ausleger (pivot = boom hinge), Schaufelrad (pivot = hub, in +z of the hinge),
BW_Seat (rider's feet in the cab), BW_Cam (camera pivot behind the mast, camera 24 m further back). The rig poses those three
parts absolutely: they have no table rows. All pivots and axes are those of the earlier model (Vehicles/VehicleMotions.cs).

Unity space, metres, z = driving direction, ground = y 0. Built at the size the game shows (12 x 15 x 30 m spec). The module
holds its own helpers and does not lean on the other vehicle modules.
"""
import math

from mathutils import Vector

import fahrzeug_kit as V
from fahrzeug_kit import K, X, Y, Z, Pen, add_faces, axis_frame, bone_frame, circle, fan, sector, trs

NAME = "BucketWheelDrill"
CATEGORY = "Machines"
DESCRIPTION = ("Schaufelradbagger: Raupenunterwagen mit Kotfluegeln, Pratzen und Kabeltrommel, drehbarer Oberbau mit Maschinenhaus, "
               "Kabine, Gegengewicht, Mast mit Ausguck und Abspannung, Abwurfausleger, Kastenausleger mit Band und Spannbock, "
               "geschlossenes Schaufelrad mit zehn Schaufeln. Pivot = Boden unter der Drehachse.")
SIZE = 30.0
OLD_SIZE = (10.6, 15.05, 29.76)
AO_REACH = 0.9
PARTS = ("Unterwagen", "Oberbau", "Ausleger", "Schaufelrad", "Kettenrad_L", "Kettenrad_R", "Statusleuchte",
         "Schwenkantrieb", "Zusatzbunker", "Grossrad", "Strahlwerfer")
ANCHORS = ("BW_Seat", "BW_Cam")


# ====================================================================== helpers
class HPen(Pen):
    """Pen for a machine of this size: the level of detail is given per shape (`lv`), chamfers below 11 cm are dropped."""

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        s = 2.5
        pts = [m @ Vector(v) for v in geo[0]]
        size = max(max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3))
        if self.lod:
            if self.lod > (lv if lv is not None else 2 if size >= 0.26 * s else 1 if size >= 0.075 * s else 0):
                return
            if self.lod == 2 or size < 0.9 * s:
                bevel = 0.0
        elif bevel and size < 0.045 * s:
            bevel = 0.0
        self.p.add(geo, m, color, bevel, angle, seg, keep=True)

    def ring(self, c, axis, r_in, r_out, z0, z1, color, n=20, chamfer=0.002, lv=None):
        e = 0.0 if self.lod else chamfer
        prof = [(r_out, z0), (r_out, z1 - e), (r_out - e, z1), (r_in, z1), (r_in, z0)] if e else [(r_out, z0), (r_out, z1), (r_in, z1), (r_in, z0)]
        self.put(K.geo_lathe_z(prof, self.p._n(n), closed=True), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def rivet(self, pos, axis, r=0.06, color="iron", lv=0):
        """Fat domed rivet; its open foot reaches into the plate it sits on."""
        if self.lod <= lv:
            rows = [(r * 1.05, -r * 0.5), (r, r * 0.15), (r * 0.62, r * 0.52), (0, r * 0.60)] if self.lod == 0 else [(r * 1.05, -r * 0.5), (r * 0.6, r * 0.5), (0, r * 0.55)]
            self.p.add(V.turned(rows, 8 if self.lod == 0 else 4), axis_frame(self.at(pos), self.turn @ Vector(axis)), color, keep=True)

    def rivets(self, a, b, n, axis, r=0.06, color="iron", lv=0):
        """Row of n rivets from a to b."""
        a, b = Vector(a), Vector(b)
        for i in range(n):
            self.rivet(a.lerp(b, i / (n - 1) if n > 1 else 0.5), axis, r, color, lv)

    def rivet_ring(self, c, axis, circle_r, count, r=0.06, color="iron", phase=0.0, lv=0):
        m = axis_frame(Vector(c), Vector(axis))
        for i in range(count):
            a = phase + 2 * math.pi * i / count
            self.rivet(m @ Vector((math.cos(a) * circle_r, math.sin(a) * circle_r, 0)), axis, r, color, lv)

    def revolve(self, c, axis, rows, n=32, lv=2, coarse=None):
        """Closed turned body in several colours; rows (radius, height, colour of the stretch to the next row) from pole to
        pole (first and last radius 0) or, without poles, closed back to the first row. `coarse` = rows of level 2."""
        if self.lod > lv:
            return
        if self.lod == 2 and coarse:
            rows = coarse
        n = max(8, self.p._n(n))
        m = axis_frame(self.at(c), self.turn @ Vector(axis))
        verts, rings, faces, colors = [], [], [], []
        for r, h, _ in rows:
            if r <= 1e-6:
                rings.append([len(verts)])
                verts.append(m @ Vector((0, 0, h)))
            else:
                rings.append(list(range(len(verts), len(verts) + n)))
                verts += [m @ Vector((r * math.cos(2 * math.pi * (k + 0.5) / n), r * math.sin(2 * math.pi * (k + 0.5) / n), h)) for k in range(n)]
        loop = [(i, i + 1) for i in range(len(rows) - 1)] + ([(len(rows) - 1, 0)] if len(rings[0]) > 1 else [])
        for i, j in loop:
            a, b = rings[i], rings[j]
            for k in range(n):
                q = (k + 1) % n
                faces.append((a[0], b[q], b[k]) if len(a) == 1 else (a[k], a[q], b[0]) if len(b) == 1 else (a[k], a[q], b[q], b[k]))
                colors.append(rows[i][2])
        add_faces(self.p, verts, faces, colors)

    def strap(self, pts, t, w0, w1, color, bevel=0.03, lv=1, mx=1):
        """Bent sheet: polyline (u, v) in the pen's plane, thickness t to its left (negative: right), from w0 to w1 along w.
        mx = -1 mirrors the finished outline in u."""
        pts = [Vector(p) for p in pts]
        verts, n = [], len(pts)
        for i, p in enumerate(pts):
            d0 = (p - pts[i - 1]).normalized() if i else (pts[1] - p).normalized()
            d1 = (pts[i + 1] - p).normalized() if i < n - 1 else d0
            n0, n1 = Vector((-d0.y, d0.x)), Vector((-d1.y, d1.x))
            q = p + (n0 + n1) * (t / max(0.2, 1 + n0.dot(n1)))
            verts += [(p.x * mx, p.y, w0), (p.x * mx, p.y, w1), (q.x * mx, q.y, w1), (q.x * mx, q.y, w0)]
        faces = [(0, 1, 2, 3), tuple(4 * n - 4 + k for k in (3, 2, 1, 0))]
        faces += [(4 * i + k, 4 * i + (k + 1) % 4, 4 * i + 4 + (k + 1) % 4, 4 * i + 4 + k) for i in range(n - 1) for k in range(4)]
        self.put((verts, faces), self.m, color, min(bevel, abs(t) * 0.35), 50.0, 1, lv)

    def lamp_bar(self, pos, size, color="glow_amber", axis="z", rot=(0, 0, 0), lv=1, bezel="graphite_dark"):
        """Light bar in a dark bezel: `pos` = middle of the surface it sits on, `axis` = local axis it looks along
        ("x", "-x", ...), size = (width, height) of the light."""
        k, s = "xyz".index(axis[-1]), -1 if axis[0] == "-" else 1
        w, h = size
        f = HPen(self.p, self.m @ trs(pos, rot))
        dims = {0: lambda g, t: (t, h + g, w + g), 1: lambda g, t: (w + g, t, h + g), 2: lambda g, t: (w + g, h + g, t)}[k]
        off = lambda d: tuple(d * s if i == k else 0 for i in range(3))
        f.box(off(0.005), dims(0.12, 0.07), bezel, bevel=0.02, lv=min(lv, 1))
        f.box(off(0.030), dims(0.0, 0.06), color, bevel=0.0, lv=lv)


def pick(level, *values):
    return values[level]


def section8(xh, y0, y1, z, c=0.10):
    return [(-xh + c, y0, z), (xh - c, y0, z), (xh, y0 + c, z), (xh, y1 - c, z), (xh - c, y1, z), (-xh + c, y1, z), (-xh, y1 - c, z), (-xh, y0 + c, z)]


def beam(pen, a, b, wa, wb, color, up=Z, bevel=0.05, lv=2, trim=(0, 0)):
    """Straight box girder from a to b; wa and wb = (width, height) at the ends; `trim` shortens the ends."""
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    a, b = a + d * trim[0], b - d * trim[1]
    s = Vector(up).cross(d).normalized()
    t = d.cross(s)
    secs = [[tuple(p + s * (x * w[0] / 2) + t * (y * w[1] / 2)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for p, w in ((a, wa), (b, wb))]
    pen.loft(secs, color, bevel, angle=30.0, lv=lv)


def strut(pen, a, b, wa, wb, color, bevel=0.05, lv=2):
    """Box girder in a vertical plane along the vehicle: wa and wb = (thickness across the vehicle, height in that plane)."""
    beam(pen, a, b, wa[::-1], wb[::-1], color, X, bevel, lv)


def beam_frame(pen, a, b, up=Z):
    """Pen whose z runs from a to b, origin in the middle (x across, y = height as in beam())."""
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    s = Vector(up).cross(d).normalized()
    return HPen(pen.p, pen.m @ bone_frame((a + b) / 2, s, d.cross(s), d)), (b - a).length


def stripes(pen, pos, size, count, rot=(0, 0, 0)):
    """Slanted warning stripes on a dark plate; the stripes stand clear of the plate."""
    w, h, t = size
    f = HPen(pen.p, pen.m @ trs(pos, rot))
    f.box((0, 0, 0), (w, h, t), "graphite_dark", bevel=0.0, lv=1)
    step = (w - h * 0.6) / count
    for i in range(count):
        x = -w / 2 + step * (i + 0.24)
        f.plate([(x, -h * 0.42), (x + step * 0.52, -h * 0.42), (x + step * 0.52 + h * 0.5, h * 0.42), (x + h * 0.5, h * 0.42)],
                0.0, t * 0.5 + 0.012, "hazard", 0, lv=1)


def tooth(pen, base, out, along, size, tip="chrome"):
    """Digging tooth: tapered block with a chisel tip, one closed body in two colours."""
    if pen.lod > 1:
        return
    out, along = Vector(out).normalized(), Vector(along).normalized()
    m = bone_frame(base, along, out, along.cross(out).normalized())
    w, h = size * 0.5, size
    rows = ((0.62, -0.10 * h, 0.55), (0.52, h * 0.55, 0.42), (0.30, h, 0.10))
    verts = [m @ Vector(p) for a, y, b in rows for p in ((-w * a, y, -w * b), (w * a, y, -w * b), (w * a, y, w * b), (-w * a, y, w * b))]
    faces = [(3, 2, 1, 0), (8, 9, 10, 11)] + [(o + k, o + (k + 1) % 4, o + 4 + (k + 1) % 4, o + 4 + k) for o in (0, 4) for k in range(4)]
    add_faces(pen.p, verts, faces, ["tooth", tip] + ["tooth"] * 4 + [tip] * 4)


def rail(pen, points, r=0.045, color="safety", lv=1):
    """Hand rail along the points with rounded corners."""
    pen.hose(points, r, color, 0.16, 8, lv=lv)


def fence(pen, points, h=1.0, mid=0.52, color="safety"):
    """Railing of `h` metres along foot points: posts, hand rail, knee rail."""
    pts = [Vector(p) for p in points]
    up = Vector((0, 1, 0))
    for p in pts:
        pen.tube(p - up * 0.06, p + up * h, 0.040, "graphite", 8, chamfer=0, open=1, lv=1)
    for a, b in zip(pts, pts[1:]):
        pen.tube(a + up * h, b + up * h, 0.050, color, 8, chamfer=0.01, lv=1)
        pen.tube(a + up * mid, b + up * mid, 0.030, "graphite", 6, open=3, lv=0)


def ladder(pen, top, bottom, width, rungs, across=X, color="safety"):
    top, bottom = Vector(top), Vector(bottom)
    side = Vector(across).normalized() * width / 2
    for e in (-1, 1):
        pen.tube(bottom + side * e, top + side * e, 0.040, color, 8, lv=1)
    for i in range(rungs):
        p = bottom + (top - bottom) * (i + 0.5) / rungs
        pen.tube(p - side, p + side, 0.028, "iron", 6, chamfer=0, open=3, lv=0)


def joint_cap(pen, c, axis, r, h=0.10, color="safety", eye="graphite", glow=None, rivets=8, lv=2):
    """Big round joint of the reference: coloured drum end, dark dished face, centre nut or light."""
    rows = [(0, -0.10, color), (r, -0.10, color), (r, h * 0.55, color), (r * 0.90, h, color), (r * 0.68, h, eye), (r * 0.62, h * 0.45, eye),
            (r * 0.34, h * 0.45, "iron"), (r * 0.30, h * 1.05, glow or "iron"), (0, h * 1.10, "iron")]
    pen.revolve(c, axis, rows, 40, lv, coarse=[(0, -0.10, color), (r, -0.10, color), (r, h, color), (r * 0.66, h, eye), (0, h, eye)])
    ax = Vector(axis).normalized()
    pen.rivet_ring(Vector(c) + ax * h, ax, r * 0.79, rivets, max(0.04, r * 0.07), "graphite_dark")


# ------------------------------------------------------------------ crawler tracks
class Track:
    """Stadium loop of links: sprocket and idler of the same size, `m` links on each straight run, `k` on each half round
    (pi * rc = k * pitch, straight length = m * pitch)."""

    def __init__(self, x, z0, m, k, pitch, t, width):
        self.x, self.z0, self.m, self.k, self.p, self.t, self.w = x, z0, m, k, pitch, t, width
        self.rc = k * pitch / math.pi
        self.z1 = z0 + m * pitch
        self.yc = self.rc + t / 2

    def run(self, upper):
        """(centre, outward, tangent) of the links of a straight run."""
        o = Vector((0, 1 if upper else -1, 0))
        t = Vector((0, 0, -1 if upper else 1))
        return [(Vector((self.x, self.yc + self.rc * o.y, self.z0 + (i + 0.5) * self.p)), o, t) for i in range(self.m)]

    def round(self, front):
        s = 1 if front else -1
        out = []
        for j in range(self.k):
            a = math.radians(-90 + (j + 0.5) * 180 / self.k)
            o = Vector((0, math.sin(a), math.cos(a) * s))
            out.append((Vector((self.x, self.yc, self.z1 if front else self.z0)) + o * self.rc, o, Vector((0, math.cos(a), -math.sin(a) * s))))
        return out


def links(part, tr, items):
    """Track shoes: one thick plate with a grouser each, its ends chamfered, and a guide horn."""
    lod = part.tool.lod
    p, t, w = tr.p, tr.t, tr.w / 2
    prof = [(-p * 0.46, -t * 0.22), (p * 0.46, -t * 0.22), (p * 0.46, t * 0.16), (p * 0.16, t * 0.5), (-p * 0.16, t * 0.5), (-p * 0.46, t * 0.16)]
    for c, o, tg in items:
        f = HPen(part, bone_frame(c, X, o, tg))
        if lod == 0:
            secs = [[(x, v * k + (1 - k) * -t * 0.05, u) for u, v in prof] for x, k in ((-w, 0.62), (-w + 0.09, 1.0), (w - 0.09, 1.0), (w, 0.62))]
            f.loft(secs, "graphite", 0.0, lv=0)
            f.box((0, -t * 0.42, 0), (w * 0.16, t * 0.50, p * 0.50), "graphite_dark", bevel=0.0, lv=0)
        else:
            f.loft([[(x, v, u) for u, v in prof] for x in (-w, w)], "graphite", 0.0, lv=1)


def chain(r, owner, tr, T):
    """The four chain parts of one track, children of `owner`."""
    lo = r.part("KetteUnten_" + T, (tr.x, tr.yc - tr.rc, tr.z0), owner)
    up = r.part("KetteOben_" + T, (tr.x, tr.yc + tr.rc, tr.z0), owner)
    fr = r.part("KetteVorn_" + T, (tr.x, tr.yc, tr.z1), owner)
    bk = r.part("KetteHinten_" + T, (tr.x, tr.yc, tr.z0), owner)
    if r.lod < 2:
        links(lo, tr, tr.run(False))
        links(up, tr, tr.run(True))
        links(fr, tr, tr.round(True))
        links(bk, tr, tr.round(False))
        return
    for part, y in ((lo, tr.yc - tr.rc), (up, tr.yc + tr.rc)):
        HPen(part).box((tr.x, y, (tr.z0 + tr.z1) / 2), (tr.w, tr.t, tr.z1 - tr.z0), "graphite", bevel=0, lv=2)
    prof = [(tr.rc - tr.t / 2, -tr.w / 2), (tr.rc + tr.t / 2, -tr.w / 2), (tr.rc + tr.t / 2, tr.w / 2), (tr.rc - tr.t / 2, tr.w / 2)]
    sector(fr, (tr.x, tr.yc, tr.z1), X, prof, 90, 270, "graphite", 15, lv=2)
    sector(bk, (tr.x, tr.yc, tr.z0), X, prof, -90, 90, "graphite", 15, lv=2)


def drum_wheel(pen, c, r, w, out, face="hull_dark", hub="safety", n=32, bolts=6):
    """Twin road wheel as one body: two rubber tyres with the horn groove between them, dished outer face, fat hub."""
    h = w / 2
    tyre = "rubber"
    rows = [(0, -h * 0.94, "graphite"), (r * 0.82, -h * 0.94, "graphite"), (r * 0.86, -h, tyre), (r, -h * 0.90, tyre), (r, -h * 0.16, tyre),
            (r * 0.74, -h * 0.13, "graphite_dark"), (r * 0.74, h * 0.13, tyre), (r, h * 0.16, tyre), (r, h * 0.90, tyre), (r * 0.86, h, face),
            (r * 0.78, h, face), (r * 0.66, h * 0.86, face), (r * 0.40, h * 0.86, hub), (r * 0.36, h * 1.03, hub), (r * 0.28, h * 1.07, hub), (0, h * 1.07, hub)]
    coarse = [(0, -h, "graphite"), (r, -h * 0.95, tyre), (r, h * 0.95, face), (0, h, face)]
    mid = [rows[0], (r, -h * 0.94, tyre), (r, h * 0.92, tyre), (r * 0.80, h, face), (r * 0.62, h * 0.88, face), (r * 0.40, h * 0.88, hub), (r * 0.32, h * 1.06, hub), rows[-1]]
    pen.revolve(c, (out, 0, 0), mid if pen.lod == 1 else rows, n, 2, coarse)
    if bolts and pen.lod == 0:
        pen.rivet_ring(Vector(c) + Vector((out * h * 0.86, 0, 0)), (out, 0, 0), r * 0.53, bolts, r * 0.075, "graphite_dark")


def roller(pen, c, r, w):
    h = w / 2
    pen.revolve(c, X, [(0, -h, "graphite"), (r, -h * 0.94, "hull_dark"), (r, -h * 0.2, "graphite"), (r * 0.7, -h * 0.16, "graphite"), (r * 0.7, h * 0.16, "hull_dark"),
                       (r, h * 0.2, "hull_dark"), (r, h * 0.94, "graphite"), (0, h, "graphite")], 18, 2, [(0, -h, "graphite"), (r, -h, "hull_dark"), (r, h, "graphite"), (0, h, "graphite")])


def sprocket(pen, c, r, w, out, teeth=12):
    """Drive sprocket: orange drum with a horn groove, chunky teeth on both rims, dished face with five holes."""
    h = w / 2
    q = r * 0.90
    rows = [(0, -h * 0.90, "graphite"), (q, -h * 0.90, "safety"), (q, -h * 0.18, "safety"), (r * 0.70, -h * 0.14, "graphite_dark"), (r * 0.70, h * 0.14, "safety"),
            (q, h * 0.18, "safety"), (q, h * 0.92, "safety"), (r * 0.80, h * 0.98, "safety"), (r * 0.72, h * 0.80, "graphite"), (r * 0.36, h * 0.80, "hull_dark"),
            (r * 0.32, h * 1.02, "hull_dark"), (r * 0.24, h * 1.07, "hull_dark"), (0, h * 1.07, "hull_dark")]
    pen.revolve(c, (out, 0, 0), rows if pen.lod == 0 else rows[:2] + rows[6:], 44, 2, [(0, -h * 0.9, "graphite"), (q, -h * 0.9, "safety"), (q, h * 0.95, "safety"), (r * 0.7, h * 0.95, "graphite"), (0, h * 0.95, "graphite")])
    c = Vector(c)
    for k in range(teeth if pen.lod < 2 else 0):
        a = 2 * math.pi * (k + 0.5) / teeth
        d, t = Vector((0, math.sin(a), math.cos(a))), Vector((0, math.cos(a), -math.sin(a)))
        for e in (-1, 1) if pen.lod == 0 else (out,):
            f = HPen(pen.p, bone_frame(c + Vector((e * h * 0.55, 0, 0)), X, d, t))
            f.loft([[(-h * 0.20, q - 0.05, -0.12), (h * 0.20, q - 0.05, -0.12), (h * 0.20, q - 0.05, 0.12), (-h * 0.20, q - 0.05, 0.12)],
                    [(-h * 0.16, r * 0.985, -0.05), (h * 0.16, r * 0.985, -0.05), (h * 0.16, r * 0.985, 0.05), (-h * 0.16, r * 0.985, 0.05)]], "iron", 0, lv=1)
    for k in range(5 if pen.lod == 0 else 0):
        a = 2 * math.pi * k / 5
        d = Vector((out * h * 0.80, math.sin(a) * r * 0.54, math.cos(a) * r * 0.54))
        pen.revolve(c + d, (out, 0, 0), [(0, -0.05, "iron"), (0.14, -0.05, "iron"), (0.13, 0.04, "graphite_dark"), (0.08, 0.02, "graphite_dark"), (0, 0.02, "graphite_dark")], 12, 0)


def beacon(r, owner, name, base, scale=1.0, color="glow_amber"):
    """Rotating warning beacon: the fixed foot goes into `owner`, the turning lens is a part of its own (pivot 0.07 * scale
    above `base`)."""
    b = HPen(owner)
    base, s = Vector(base), scale
    b.tube(base - Vector((0, 0.20, 0)), base + Vector((0, 0.07 * s, 0)), 0.16 * s, "graphite", 20, chamfer=0.02, open=1, lv=1)
    c = base + Vector((0, 0.07 * s, 0))
    p = r.part(name, c, owner)
    HPen(p).lathe(c, Y, [(0, 0), (0.125 * s, 0), (0.125 * s, 0.17 * s), (0.10 * s, 0.25 * s), (0, 0.27 * s)], "graphite_dark", 16, lv=2)
    for a0 in (0, 180):         # two lit lenses on opposite sides: the turning reads from far away
        sector(p, c, Y, [(0.115 * s, 0.03 * s), (0.142 * s, 0.03 * s), (0.142 * s, 0.17 * s), (0.105 * s, 0.245 * s), (0.08 * s, 0.215 * s)], a0 - 52, a0 + 52, color, 6, lv=2)


# ====================================================================== layout
TRACK_X = 3.4
TRACK = [Track(s * TRACK_X, -5.13, 27, 9, 0.38, 0.24, 2.0) for s in (-1, 1)]
ROAD_Z = (-3.80, -2.28, -0.76, 0.76, 2.28, 3.80)     # clear of sprocket and idler
ROAD_R = 0.44
ROLLERS = (-2.0, 2.0)
ROLLER_R = 0.2
JACKS = {"VL": (-1, 6.80), "VR": (1, 6.80), "HL": (-1, -6.80), "HR": (1, -6.80)}
JACK_X = 1.55
JACK_DROP = 0.56
REEL = Vector((0, 1.62, -7.55))
REEL_R = 0.68

SLEW = Vector((0, 3.05, 0))                 # pivot of the superstructure (slew axis)
DECK = (3.38, 3.95)                         # deck plate, y
CAB_X = 4.56
APEX = Vector((0, 14.24, -2.25))            # top of the mast head
FANS = (Vector((-1.75, 8.62, -4.30)), Vector((1.75, 8.62, -4.30)), Vector((0.0, 8.62, -2.05)))
FAN_R = 0.78
DOOR = Vector((5.535, 6.42, 0.30))          # cab door hinge foot (rear edge, outer face)
SEAT = Vector((4.58, 6.40, 1.55))           # rider's feet in the cab
CAM = Vector((0, 12.5, -3.0))               # camera pivot of the game

HINGE = Vector((0, 6.2, 3.0))               # boom hinge
HUB = Vector((0, 5.4, 16.0))                # wheel hub, 16 m in front of the slew axis (VehicleUpgrades.ExcavatorBoom)
_d = (HUB - HINGE).normalized()
BOOM_D = _d                                 # from the hinge to the hub
BOOM_U = Vector((0, _d.z, -_d.y))
BOOM_LEN = (HUB - HINGE).length
WHEEL_R = 3.25                              # rim of the disc = floor of the buckets
BUCKETS = 10
DRIVE = 3.0                                 # m/s at Speed 1 (VehicleUpgrades: BucketWheel drive 3)

SIDE = bone_frame((0, 0, 0), Z, Y, X)       # (u, v, w) = (z, y, x)
FRONT = bone_frame((0, 0, 0), X, Y, Z)      # (u, v, w) = (x, y, z)


def boom_frame():
    """Boom space: x = vehicle x, y = boom up, z = along the line hinge - hub, origin in the hinge."""
    return bone_frame(HINGE, X, BOOM_U, BOOM_D)


GIRDER = ((0.15, 0.90), (1.73, 7.20))       # middle line of the girders in boom space, (y, z) at root and head
KNEE, NOSE = (5.00, 2.60), (4.95, 7.70)     # joints of the king frame's top link (y, z)
ARM = ((2.55, 8.05, 0.86), (0.0, BOOM_LEN, 1.02))   # wheel arms: head joint and hub (y, z, radius)
ARM_W = (1.47, 1.97)                        # their inner and outer face, |x|


def girder_frame():
    """Frame of the climbing girders: origin at the root end, z = towards the head, y = across (up)."""
    (y0, z0), (y1, z1) = GIRDER
    d = Vector((0, y1 - y0, z1 - z0))
    n = d.normalized()
    return boom_frame() @ bone_frame((0, y0, z0), X, (0, n.z, -n.y), n), d.length


# ====================================================================== undercarriage
def undercarriage(r, u):
    b = HPen(u)
    side = HPen(u, SIDE)
    # car body: a heavy casting with wide chamfers, sloped nose and tail
    b.loft([section8(1.60, 1.05, 2.30, -3.9, 0.40), section8(2.12, 0.85, 2.66, -3.1, 0.45), section8(2.12, 0.85, 2.66, 3.1, 0.45), section8(1.60, 1.05, 2.30, 3.9, 0.40)],
           "graphite", 0.05, lv=2)
    # lower race of the slewing ring
    b.ring((0, 2.55, 0), Y, 1.6, 2.78, 0, 0.45, "graphite_dark", 64, chamfer=0.05, lv=2)
    b.ring((0, 2.60, 0), Y, 2.70, 2.92, 0, 0.26, "safety", 64, chamfer=0.04, lv=1)
    b.rivet_ring((0, 2.86, 0), Y, 2.84, 28, 0.05, "graphite_dark")
    # cross beams into the track frames
    for z in (-2.45, 2.45):
        b.box((0, 1.70, z), (4.90, 1.05, 1.15), "hull_dark", bevel=0.10, lv=2)
    # front and rear beam, cross heads with the jack housings
    for e in (-1, 1):
        b.box((0, 1.66, e * 4.9), (1.60, 0.84, 3.3), "graphite", bevel=0.10, lv=2)
        zc = e * 6.62
        b.box((0, 1.70, zc), (2.60, 1.00, 0.62 if e > 0 else 0.42), "hull", bevel=0.10, lv=2)
        for s in (-1, 1):
            b.lamp_bar((s * 0.86, 1.94, zc + e * (0.31 if e > 0 else 0.21)), (0.42, 0.20), "glow_amber" if e > 0 else "glow_red", axis="z" if e > 0 else "-z")
        if e > 0:
            stripes(b, (0, 1.50, zc + 0.325), (2.2, 0.30, 0.04), 7)
        # sloped plate over the beam: from the body down to the cross head
        side.strap([(e * 3.30, 2.60), (e * 4.30, 2.34), (e * 6.70, 2.24)], -0.12 * e, -0.74, 0.74, "hull", 0.04, lv=1)
        for s in (-1, 1):
            b.rivets((s * 0.60, 2.328, e * 4.6), (s * 0.60, 2.253, e * 6.4), 4, Y, 0.055)
    track_frames(r, u)
    # jack housings (the moving foot is a part)
    for key, (s, z) in JACKS.items():
        c = Vector((s * JACK_X, 0, z))
        b.revolve(c, Y, [(0, 1.16, "graphite"), (0.44, 1.16, "graphite"), (0.44, 1.34, "safety"), (0.40, 1.38, "safety"), (0.40, 2.14, "graphite"),
                         (0.45, 2.18, "graphite"), (0.45, 2.36, "graphite"), (0.30, 2.50, "graphite"), (0, 2.50, "graphite")], 28, 2,
                  [(0, 1.16, "safety"), (0.42, 1.16, "safety"), (0.42, 2.40, "graphite"), (0, 2.50, "graphite")])
        b.rivet_ring(c + Vector((0, 2.50, 0)), Y, 0.20, 6, 0.04)
        e = 1 if z > 0 else -1
        b.hose([(c.x - s * 0.10, 2.44, z - e * 0.2), (c.x - s * 0.15, 2.72, z - e * 0.55), (c.x - s * 0.55, 2.62, z - e * 1.1), (s * 0.55, 2.30, z - e * 1.6)], 0.055, "hose", 0.25, 8, lv=1)
    # cable reel: two cheeks behind the rear cross head, the trailing cable
    for e in (-1, 1):
        w0, w1 = sorted((e * 0.86, e * 1.02))
        side.plate(side.out((-6.55, 1.30), (-6.55, 2.10), (REEL.z, REEL.y, 0.36)), w0, w1, "graphite", 0.04, lv=2)
        joint_cap(b, (e * 1.02, REEL.y, REEL.z), (e, 0, 0), 0.26, 0.07, "safety", rivets=0, lv=1)
    b.hose([(0.0, REEL.y - REEL_R + 0.03, REEL.z), (0.0, 0.42, REEL.z - 0.38), (0.10, 0.10, REEL.z - 1.0), (0.4, 0.085, REEL.z - 1.36)], 0.085, "hose", 0.35, 8, lv=1)


FENDER = [(-6.52, 1.98), (-5.40, 2.70), (5.40, 2.70), (6.52, 1.98)]        # inner line of the fender, (z, y)


def track_frames(r, u):
    """Side frames with the wheel axles, thick fenders over the tracks, skirts and equipment boxes."""
    b = HPen(u)
    for s, T in zip((-1, 1), "LR"):
        tr = TRACK[0 if s < 0 else 1]
        fx = s * (TRACK_X - tr.w / 2 - 0.13)
        side = HPen(u, SIDE)
        w = lambda a, c: sorted((s * a, s * c))
        # frame along the inner side, hexagonal
        side.plate([(-5.2, 0.46), (5.2, 0.46), (5.75, 1.2), (5.2, 1.95), (-5.2, 1.95), (-5.75, 1.2)], *w(2.08, 2.30), "graphite", 0.05, lv=2)
        yr = tr.yc - tr.rc + tr.t / 2 + ROAD_R
        for z in ROAD_Z:
            b.tube((fx, yr, z), (s * 2.7, yr, z), 0.15, "iron", 10, chamfer=0, open=3, lv=0)
        for z in (tr.z0, tr.z1):
            b.tube((fx, tr.yc, z), (s * 2.7, tr.yc, z), 0.26, "iron", 14, chamfer=0, open=3, lv=1)
        # fender: bent plate from the car body over the track, orange noses
        side.strap(FENDER, 0.13, *w(2.02, 4.44), "hull", 0.04, lv=2)
        for e in (-1, 1):
            side.strap([(e * 5.62, 2.60), (e * 6.60, 1.97)], 0.21 * e, *w(2.60, 4.52), "safety", 0.05, lv=2)
            side.plate([(e * 4.80, 2.35), (e * 6.58, 1.80), (e * 6.68, 1.98), (e * 6.62, 2.16), (e * 5.52, 2.88), (e * 4.80, 2.88)], *w(4.46, 4.56), "safety", 0.04, lv=1)
            for k in range(3):
                x = s * (2.85 + k * 0.70)
                m = Vector((0, 0.84, e * 0.54)).normalized()
                b.rivet(Vector((x, 2.285, e * 6.11)) + m * 0.21, m, 0.07)
        # brackets that carry the fender from the frame
        for z in (-4.0, -0.4, 0.4, 4.0):
            b.box((s * 2.18, 2.30, z), (0.16, 0.90, 0.34), "graphite", bevel=0.04, lv=1)
        # skirts: three thick plates that hang over the outer side, road wheels stay visible below them
        for z0, z1 in ((-4.62, -1.66), (-1.48, 1.48), (1.66, 4.62)):
            x0, x1 = w(4.46, 4.56)
            side.plate([(z0 + 0.35, 1.38), (z1 - 0.35, 1.38), (z1, 1.75), (z1, 2.80), (z0, 2.80), (z0, 1.75)], x0, x1, "hull", 0.04, lv=2)
            zm = (z0 + z1) / 2
            if z0 > -4:
                side.plate([(zm - 0.95, 1.62), (zm + 0.95, 1.62), (zm + 1.12, 1.80), (zm + 1.12, 2.14), (zm - 1.12, 2.14), (zm - 1.12, 1.80)], *w(4.52, 4.60), "safety", 0.02, lv=1)
            for k in (-1, 1):
                b.rivets((s * 4.56, 2.62, zm + k * 1.28), (s * 4.56, 2.62, zm + k * 0.45), 2, (s, 0, 0), 0.06)
                b.rivet((s * 4.56, 1.72, zm + k * 1.27), (s, 0, 0), 0.06)
        b.lamp_bar((s * 4.60, 1.88, 0.0), (1.30, 0.17), "glow_amber", axis="x" if s > 0 else "-x")
        # equipment boxes on the fender, below the sweep of the deck (y 3.38)
        for z, l, lit in ((4.18, 1.70, True), (-4.18, 1.70, False)):
            b.box((s * 3.35, 3.02, z), (1.72, 0.46, l), "hull_dark", bevel=0.09, lv=2)
            b.box((s * 3.35, 3.255, z), (1.20, 0.06, l - 0.6), "graphite", bevel=0.02, lv=1)
            e = 1 if z > 0 else -1
            b.lamp_bar((s * 3.35, 3.03, z + e * l / 2), (0.95, 0.15), "glow_amber" if lit else "glow_red", axis="z" if e > 0 else "-z")
        for z in (-1.9, -0.6, 0.7, 2.0):
            b.box((s * 3.35, 2.845, z), (1.50, 0.05, 0.90), "graphite", bevel=0.0, lv=0)
        # rungs from the ground to the fender
        z = -3.14
        ladder(b, (s * 4.70, 2.74, z), (s * 4.70, 0.66, z), 0.54, 6, across=Z)
        for y in (2.72, 1.52):
            b.box((s * 4.63, y, z), (0.16, 0.10, 0.70), "graphite", bevel=0.02, lv=1)


def jacks(r, u):
    """The foot hangs clear of the ground and presses down by JACK_DROP while digging."""
    for key, (s, z) in JACKS.items():
        c = Vector((s * JACK_X, 0.62, z))
        p = r.part("Pratze_" + key, c, u)
        b = HPen(p)
        b.tube((c.x, 0.80, z), (c.x, 1.95, z), 0.25, "chrome", 20, open=3, lv=1)
        b.revolve((c.x, 0, z), Y, [(0, 0.57, "graphite_dark"), (0.62, 0.57, "graphite_dark"), (0.68, 0.62, "graphite_dark"), (0.68, 0.72, "safety"), (0.60, 0.80, "safety"),
                                   (0.34, 0.96, "safety"), (0.34, 1.06, "safety"), (0, 1.06, "safety")], 28, 2, [(0, 0.57, "graphite_dark"), (0.68, 0.57, "safety"), (0.66, 0.76, "safety"), (0.3, 1.10, "safety"), (0, 1.10, "safety")])
        b.rivet_ring((c.x, 0.84, z), Y, 0.50, 8, 0.045)


def reel(r, u):
    p = r.part("Kabeltrommel", REEL, u)
    b = HPen(p)
    q = REEL_R
    rows = [(0, -0.80, "safety"), (q * 0.62, -0.80, "safety"), (q, -0.76, "safety"), (q, -0.66, "graphite"), (q * 0.86, -0.64, "hose")]
    for k in range(6 if r.lod == 0 else 0):
        x = -0.64 + k * 0.2133
        rows += [(q * 0.86, x, "hose"), (q * 0.93, x + 0.05, "hose"), (q * 0.93, x + 0.16, "hose")]
    rows += [(q * 0.86, 0.64, "graphite"), (q, 0.66, "safety"), (q, 0.76, "safety"), (q * 0.62, 0.80, "safety"), (0, 0.80, "safety")]
    b.revolve(REEL, X, rows, 36, 2, [(0, -0.8, "safety"), (q, -0.8, "safety"), (q, -0.6, "hose"), (q * 0.86, -0.6, "hose"), (q * 0.86, 0.6, "safety"), (q, 0.6, "safety"), (q, 0.8, "safety"), (0, 0.8, "safety")])


# ====================================================================== superstructure
DECK_PLAN = [(-3.55, -6.20), (3.55, -6.20), (4.28, -5.45), (4.28, 1.60), (2.45, 3.60), (-2.45, 3.60), (-4.28, 1.60), (-4.28, -5.45)]


def deck(r, ob):
    b = HPen(ob)
    plan = HPen(ob, bone_frame((0, 0, 0), X, Z, Y))
    # upper race and the turntable drum under the deck
    b.revolve((0, 0, 0), Y, [(0, 3.06, "graphite"), (2.66, 3.06, "graphite"), (2.74, 3.12, "graphite"), (2.74, 3.44, "graphite"), (0, 3.44, "graphite")], 64, 2)
    plan.plate(DECK_PLAN, DECK[0], DECK[1], "graphite", 0.12, lv=2)
    band = [(x * 1.012, (z + 1.3) * 1.010 - 1.3) for x, z in DECK_PLAN]
    plan.plate(band, 3.54, 3.76, "safety", 0.03, lv=2)
    inner = [(x * 0.945, (z + 1.3) * 0.955 - 1.3) for x, z in DECK_PLAN]
    plan.plate(inner, 3.90, 3.985, "hull_dark", 0.02, lv=1)
    # light bars in the band, warning stripes at the front
    for s in (-1, 1):
        for z in (-4.3, -0.6):
            b.lamp_bar((s * 4.335, 3.65, z), (1.7, 0.13), "glow_amber", axis="x" if s > 0 else "-x")
        d = Vector((4.28 - 2.45, 0, 1.60 - 3.60)).normalized()
        yaw = math.degrees(math.atan2(-d.z, d.x))
        b.lamp_bar((s * 3.40, 3.65, 2.655), (1.5, 0.13), "glow_amber", axis="z", rot=(0, s * yaw, 0))
    stripes(b, (0, 3.65, 3.645), (3.6, 0.24, 0.05), 10)
    # railings
    for s in (-1, 1):
        x = s * 4.10
        fence(b, [(x, 3.98, z) for z in (-5.30, -3.80, -2.35, -0.95)] + ([(x, 3.98, 0.30), (x, 3.98, 1.45), (-3.30, 3.98, 2.34)] if s < 0 else []))
    # hinge towers: two castings with the big round joint of the boom
    side = HPen(ob, SIDE)
    for s in (-1, 1):
        w0, w1 = sorted((s * 1.43, s * 1.99))
        side.plate(side.out((1.0, 3.90), (3.55, 3.90), (4.02, 5.3), (1.0, 7.75), (2.1, 7.75), (HINGE.z, HINGE.y, 1.02)), w0, w1, "hull", 0.10, lv=2)
        w0, w1 = sorted((s * 1.50, s * 2.07))
        side.plate([(2.45, 3.97), (3.45, 3.97), (3.62, 4.95), (2.45, 4.95)], w0, w1, "safety", 0.04, lv=1)
        joint_cap(b, (s * 1.99, HINGE.y, HINGE.z), (s, 0, 0), 0.92, 0.18, "graphite", "safety", None, 10)
        b.revolve((s * 2.20, HINGE.y, HINGE.z), (s, 0, 0), [(0, -0.08, "graphite"), (0.24, -0.08, "graphite"), (0.24, 0.05, "glow_cyan"), (0.18, 0.09, "glow_cyan"), (0, 0.09, "glow_cyan")], 20, 1)
        b.rivets((s * 2.07, 4.15, 2.65), (s * 2.07, 4.15, 3.28), 2, (s, 0, 0), 0.06)
    # cab platform on two brackets, ladder up to it
    b.box((4.66, 6.05, 1.00), (2.30, 0.44, 3.96), "graphite", bevel=0.09, lv=2)
    b.box((5.70, 6.05, 1.00), (0.25, 0.22, 3.40), "safety", bevel=0.03, lv=1)
    front = HPen(ob, FRONT)
    for z in (-0.55, 2.35):
        front.plate([(3.35, 4.70), (5.55, 5.86), (3.35, 5.86)], z - 0.13, z + 0.13, "hull_dark", 0.05, lv=2)
    ladder(b, (3.95, 6.28, -1.10), (3.95, 3.95, -1.10), 0.52, 7, across=X)
    b.box((3.95, 6.16, -1.05), (0.62, 0.10, 0.20), "graphite", bevel=0.02, lv=1)
    fence(b, [(4.42, 6.27, -0.88), (5.72, 6.27, -0.88), (5.72, 6.27, 0.10)])


def shell_strap(pen, s, pts, z0, z1, color, t=0.16, bevel=0.05, lv=2):
    """Bent plate over the house, drawn in the x-y plane for the right side, mirrored for the left."""
    pen.strap(pts, -t, z0, z1, color, bevel, lv, mx=s)


HOUSE_SHELL = [(3.42, 4.42), (3.42, 7.62), (2.66, 8.38)]


def house(r, h):
    b = HPen(h)
    front = HPen(h, FRONT)
    side = HPen(h, SIDE)
    # dark core
    core = [(-3.44, 3.92), (3.44, 3.92), (3.44, 7.63), (2.67, 8.40), (-2.67, 8.40), (-3.44, 7.63)]
    front.plate(core, -5.86, 2.24, "graphite_dark", 0.0, lv=2)
    # bent shell plates with gaps
    for s in (-1, 1):
        for z0, z1 in ((-5.92, -2.08), (-1.96, -0.24), (-0.12, 2.30)):
            shell_strap(front, s, HOUSE_SHELL, z0, z1, "hull")
            for z in (z0 + 0.22, z1 - 0.22):
                b.rivets((s * 3.58, 7.38, z), (s * 3.58, 4.70, z), 4, (s, 0, 0), 0.06)
                n = Vector((s, 1, 0)).normalized()
                b.rivet(Vector((s * 3.04, 8.00, z)) + n * 0.16, n, 0.06)
        # orange belt with light bars along the foot
        b.box((s * 3.50, 4.16, -1.80), (0.26, 0.36, 8.0), "safety", bevel=0.05, lv=2)
        b.lamp_bar((s * 3.63, 4.16, 1.0 if s > 0 else -1.4), (1.5, 0.14), "glow_amber", axis="x" if s > 0 else "-x")
        # cyan slots high on the flank
        b.lamp_bar((s * 3.58, 7.18, -5.35 if s < 0 else -5.1), (0.50 if s < 0 else 0.9, 0.16), "glow_cyan", axis="x" if s > 0 else "-x", lv=1)
        b.lamp_bar((s * 3.58, 7.18, 1.05 if s < 0 else -1.1), (1.5 if s < 0 else 0.95, 0.20), "glow_cyan", axis="x" if s > 0 else "-x", lv=2)
    # roof: dark walkway plate, collars of the fans
    b.box((0, 8.40, -1.80), (5.10, 0.20, 7.96), "graphite", bevel=0.04, lv=2)
    for i, c in enumerate(FANS):
        b.revolve((c.x, 0, c.z), Y, [(FAN_R * 1.04, 8.45, "graphite"), (FAN_R * 1.28, 8.45, "safety"), (FAN_R * 1.28, 8.56, "safety"), (FAN_R * 1.18, 8.68, "safety"), (FAN_R * 1.04, 8.68, "graphite_dark")], 40, 2,
                  [(FAN_R * 1.04, 8.45, "graphite"), (FAN_R * 1.28, 8.45, "safety"), (FAN_R * 1.22, 8.68, "safety"), (FAN_R * 1.04, 8.68, "graphite_dark")])
    # rope winch of the mast on the roof
    for s in (-1, 1):
        w0, w1 = sorted((s * 0.72, s * 0.92))
        side.plate(side.out((-0.55, 8.42), (0.85, 8.42), (0.15, 9.02, 0.48)), w0, w1, "safety", 0.04, lv=2)
        joint_cap(b, (s * 0.92, 9.02, 0.15), (s, 0, 0), 0.30, 0.09, "graphite", rivets=0, lv=1)
    b.revolve((0, 9.02, 0.15), X, [(0, -0.75, "graphite"), (0.34, -0.75, "graphite"), (0.34, 0.75, "graphite"), (0, 0.75, "graphite")], 24, 2)
    for k in range(6 if r.lod == 0 else 0):
        b.ring((-0.60 + k * 0.215, 9.02, 0.15), X, 0.30, 0.40, 0, 0.17, "graphite_dark", 24, 0.04, lv=0)
    # front wall: two grey plates beside a dark hood where the belt enters
    for s in (-1, 1):
        x0, x1 = sorted((s * 2.06, s * 3.34))
        front.plate([(x0, 4.30), (x1, 4.30), (x1, 7.55), (x0, 7.55)], 2.16, 2.36, "hull", 0.06, lv=2)
        b.rivets((s * 2.28, 4.65, 2.36), (s * 2.28, 7.25, 2.36), 4, Z, 0.06)
        b.rivets((s * 3.12, 4.65, 2.36), (s * 3.12, 7.25, 2.36), 4, Z, 0.06)
    b.lamp_bar((-2.70, 6.90, 2.36), (0.55, 0.55), "glow_amber", axis="z", lv=2)
    b.lamp_bar((2.70, 5.35, 2.36), (0.55, 0.30), "glow_amber", axis="z")
    side.plate([(1.95, 7.70), (2.42, 7.70), (2.62, 7.92), (2.62, 8.10), (2.10, 8.62), (1.30, 8.62), (1.30, 7.95)], -2.02, 2.02, "safety", 0.06, lv=2)
    b.lamp_bar((0, 7.99, 2.62), (2.7, 0.13), "glow_cyan", axis="z")
    # crew door on the left
    side.plate([(-0.06, 4.40), (0.98, 4.40), (0.98, 6.42), (0.80, 6.60), (0.12, 6.60), (-0.06, 6.42)], -3.66, -3.50, "safety", 0.04, lv=2)
    side.plate([(0.08, 4.50), (0.84, 4.50), (0.84, 6.34), (0.72, 6.46), (0.20, 6.46), (0.08, 6.34)], -3.70, -3.60, "hull_dark", 0.03, lv=1)
    side.plate([(0.24, 5.55), (0.68, 5.55), (0.68, 6.25), (0.24, 6.25)], -3.72, -3.65, "visor", 0.0, lv=1)
    b.box((-3.75, 5.30, 0.74), (0.08, 0.26, 0.07), "chrome", bevel=0.0, lv=0)
    # louvre frame on the left flank (the slats are parts)
    b.box((-3.56, 5.52, -3.55), (0.16, 2.24, 2.62), "safety", bevel=0.05, lv=2)
    b.box((-3.62, 5.52, -3.55), (0.07, 1.98, 2.30), "vent", bevel=0.0, lv=1)
    # air intake drum on the right flank
    c = Vector((3.58, 5.98, -3.85))
    b.revolve(c, X, [(0, -0.10, "hull_dark"), (1.24, -0.10, "hull_dark"), (1.24, 0.12, "safety"), (1.16, 0.22, "safety"), (0.98, 0.22, "graphite_dark"), (0.94, 0.05, "vent"),
                     (0.34, 0.05, "graphite"), (0.30, 0.22, "graphite"), (0, 0.24, "graphite")], 40, 2)
    for k in range(6 if r.lod < 2 else 0):
        a = math.pi * k / 3 + 0.26
        f = HPen(h, bone_frame(c + Vector((0.13, math.sin(a) * 0.64, math.cos(a) * 0.64)), X, (0, math.sin(a), math.cos(a)), (0, math.cos(a), -math.sin(a))))
        f.box((0, 0, 0), (0.12, 0.76, 0.15), "hull_dark", bevel=0.03, lv=1)
    b.rivet_ring(c + Vector((0.22, 0, 0)), X, 1.07, 12, 0.05, "graphite_dark")
    # exhaust stacks at the rear right corner of the roof
    for z in (-5.50,):
        c = Vector((3.02, 0, z))
        b.revolve(c, Y, [(0, 7.7, "graphite"), (0.30, 7.7, "graphite"), (0.30, 8.62, "hull_dark"), (0.36, 8.68, "hull_dark"), (0.36, 9.70, "graphite"), (0.26, 9.80, "graphite"),
                         (0.26, 10.10, "safety"), (0.31, 10.10, "safety"), (0.31, 10.26, "graphite_dark"), (0.21, 10.26, "graphite_dark"), (0.21, 10.0, "graphite_dark"), (0, 10.0, "graphite_dark")], 24, 2,
                  [(0, 7.7, "graphite"), (0.33, 7.7, "hull_dark"), (0.33, 9.75, "graphite"), (0.28, 10.26, "graphite"), (0, 10.26, "graphite")])
    # rear wall above the counterweight
    front.plate([(-2.9, 7.05), (2.9, 7.05), (2.9, 7.60), (2.45, 8.10), (-2.45, 8.10), (-2.9, 7.60)], -5.98, -5.80, "hull_dark", 0.05, lv=2)


def roof_fan(r, h, name, c):
    """Fan in its collar on the roof: the blades run between the roof plate and the guard."""
    b, R = HPen(h), FAN_R
    g = c + Vector((0, 0.045, 0))
    if r.lod < 2:
        for rr in (0.55, 1.08):
            ring = [tuple(axis_frame(g, Y) @ Vector((math.cos(2 * math.pi * i / 28) * R * rr, math.sin(2 * math.pi * i / 28) * R * rr, 0))) for i in range(28)]
            h.add(K.geo_sweep(ring, circle(0.026, 6 if r.lod == 0 else 4), caps=False, closed=True), None, "graphite_dark", keep=True)
        for k in range(4):                            # spokes lie on the rings
            d = Vector((math.cos(math.pi / 4 + k * math.pi / 2), 0, math.sin(math.pi / 4 + k * math.pi / 2)))
            q = g + Vector((0, 0.022, 0))
            b.tube(q + d * R * 0.20, q + d * R * 1.12, 0.030, "graphite_dark", 6, chamfer=0, lv=1)
    b.lathe(g, Y, [(0, 0.0), (R * 0.26, 0.0), (R * 0.26, 0.05), (R * 0.20, 0.075), (0, 0.075)], "safety", 20, lv=1)
    p = r.part(name, c, h)
    q = c - Vector((0, 0.06, 0))
    fan(p, q, Y, R * 0.24, R * 0.97, 6, (R * 0.36, R * 0.50), (24, 15), "hull", "safety", sweep=-18, thick=0.10, fine=r.lod == 0)
    HPen(p).lathe(q, Y, [(R * 0.27, -R * 0.09), (R * 0.27, R * 0.04), (R * 0.18, R * 0.07), (0, R * 0.075)], "graphite", 20, lv=2)     # its foot turns in the roof


def cab(r, h):
    b = HPen(h)
    side = HPen(h, SIDE)
    x0, x1 = 3.46, 5.50
    body = [(-0.20, 6.24), (2.52, 6.24), (2.93, 6.66), (2.74, 8.05), (2.42, 8.50), (0.05, 8.50), (-0.20, 8.25)]
    side.plate(body, x0, x1, "hull", 0.11, lv=2)
    # windscreen on a tilted frame, wiper foot in front of it (part)
    tilt = math.radians(8)
    n = Vector((0, math.sin(tilt), math.cos(tilt)))
    up = Vector((0, math.cos(tilt), -math.sin(tilt)))
    f = HPen(h, bone_frame(Vector((CAB_X, 6.9, 2.93)), X, up, n))
    f.plate([(-0.96, -0.10), (-0.84, -0.22), (0.80, -0.22), (0.86, -0.16), (0.86, 1.16), (0.80, 1.22), (-0.84, 1.22), (-0.96, 1.10)], -0.12, 0.015, "safety", 0.02, lv=1)
    f.plate([(-0.84, -0.06), (-0.76, -0.12), (0.70, -0.12), (0.76, -0.06), (0.76, 1.06), (0.70, 1.12), (-0.76, 1.12), (-0.84, 1.06)], -0.06, 0.040, "visor", 0.0, lv=2)
    f.box((0.0, 0.98, 0.036), (1.34, 0.07, 0.03), "glow_cyan", bevel=0.0, lv=1)
    # visor hood with work lights
    side.plate([(2.15, 8.40), (3.20, 8.24), (3.24, 8.36), (2.62, 8.62), (2.15, 8.62)], 3.70, 5.42, "safety", 0.04, lv=2)
    for x in (4.02, 5.10):
        b.lamp_bar((x, 8.305, 3.215), (0.46, 0.09), "glow_amber", axis="z", rot=(0, 0, 0), lv=1)
    # chin with a light bar
    b.lamp_bar((CAB_X, 6.455, 2.725), (1.15, 0.12), "glow_amber", axis="z", rot=(45, 0, 0), lv=1)
    # outer side: window in an orange frame, dark doorway behind the door (part)
    side.plate([(1.26, 6.80), (2.72, 6.80), (2.80, 6.90), (2.62, 8.16), (1.26, 8.16)], 5.44, 5.525, "safety", 0.02, lv=1)
    side.plate([(1.38, 6.92), (2.66, 6.92), (2.52, 8.04), (1.38, 8.04)], 5.46, 5.550, "visor", 0.0, lv=2)
    side.plate([(0.24, 6.38), (1.18, 6.38), (1.18, 8.30), (0.24, 8.30)], 5.44, 5.518, "graphite_dark", 0.0, lv=1)
    b.lamp_bar((5.50, 7.55, 0.02), (0.14, 1.10), "glow_cyan", axis="x", lv=1)
    # rear window
    b.box((4.70, 7.50, -0.20), (1.05, 0.90, 0.10), "visor", bevel=0.0, lv=1)
    # roof: air conditioner
    b.box((4.70, 8.62, 0.85), (1.15, 0.34, 1.15), "hull_dark", bevel=0.08, lv=1)
    for k in range(4 if r.lod == 0 else 0):
        b.box((4.34 + k * 0.24, 8.795, 0.85), (0.11, 0.03, 0.80), "vent", bevel=0.0)


def counterweight(r, h):
    """Three cast blocks in an orange cradle."""
    b = HPen(h)
    side = HPen(h, SIDE)
    prof = [(-5.70, 3.72), (-7.95, 3.72), (-8.60, 4.35), (-8.60, 6.42), (-8.12, 6.90), (-5.70, 6.90)]
    inner = [(-5.78, 3.84), (-7.90, 3.84), (-8.46, 4.40), (-8.46, 6.36), (-8.06, 6.76), (-5.78, 6.76)]
    side.plate(inner, -2.90, 2.90, "graphite_dark", 0.0, lv=2)
    for x0, x1 in ((-3.10, -1.12), (-0.98, 0.98), (1.12, 3.10)):
        side.plate(prof, x0, x1, "hull_dark", 0.12, lv=2)
    # cradle straps round the blocks
    for x in (-2.95, -1.05, 1.05, 2.95) if r.lod < 2 else ():
        side.strap([(-5.95, 6.88), (-8.13, 6.88), (-8.58, 6.41), (-8.58, 4.36), (-7.96, 3.74), (-6.0, 3.74)], -0.085, x - 0.17, x + 0.17, "safety", 0.02, lv=1)
        b.rivets((x, 6.35, -8.665), (x, 4.42, -8.665), 3, (0, 0, -1), 0.06, "graphite_dark")
    stripes(b, (0, 4.62, -8.61), (1.55, 0.40, 0.05), 5, rot=(0, 180, 0))
    for s in (-1, 1):
        stripes(b, (s * 2.0, 4.62, -8.61), (1.30, 0.40, 0.05), 4, rot=(0, 180, 0))
        b.lamp_bar((s * 2.0, 6.00, -8.60), (0.90, 0.20), "glow_red", axis="-z", lv=2)
        b.rivets((s * 3.10, 6.45, -6.4), (s * 3.10, 6.45, -7.9), 3, (s, 0, 0), 0.07)
        b.rivets((s * 3.10, 4.25, -6.4), (s * 3.10, 4.25, -7.7), 3, (s, 0, 0), 0.07)
    b.lamp_bar((0, 6.00, -8.60), (1.10, 0.20), "glow_amber", axis="-z", lv=1)


LEG = (Vector((2.86, 8.30, -0.95)), Vector((0.74, 13.50, -1.95)))          # front leg of the mast (right side)
STAY = (Vector((2.76, 6.80, -7.85)), Vector((0.64, 13.55, -2.75)))         # back stay to the counterweight


def mirrored(v, s):
    return Vector((v.x * s, v.y, v.z))


def mast(r, h):
    """Two box legs from the roof, two back stays to the counterweight, a look-out head with the sheaves, front ropes."""
    b = HPen(h)
    for s in (-1, 1):
        a, e = mirrored(LEG[0], s), mirrored(LEG[1], s)
        beam(b, a, e, (0.62, 0.74), (0.44, 0.52), "hull", up=Z, bevel=0.08)
        b.box((a.x, 8.44, a.z), (0.98, 0.52, 1.10), "graphite", bevel=0.10, lv=2)
        f, l = beam_frame(b, a, e)
        # collar where the stays and the cross bar meet
        p = a.lerp(e, 0.46)
        g = HPen(h, bone_frame(p, f.turn @ Vector(X), f.turn @ Vector(Y), f.turn @ Vector(Z)))
        g.box((0, 0, 0), (0.70, 0.80, 0.46), "safety", bevel=0.07, lv=2)
        g.box((0, 0, 1.55), (0.60, 0.70, 0.22), "graphite", bevel=0.05, lv=1)
        g.box((0, 0, -1.45), (0.70, 0.80, 0.22), "graphite", bevel=0.05, lv=1)
        # back stay
        c, d = mirrored(STAY[0], s), mirrored(STAY[1], s)
        beam(b, c, d, (0.36, 0.40), (0.32, 0.36), "safety", up=X, bevel=0.06)
        q = c.lerp(d, 0.56)
        beam(b, p, q, (0.20, 0.24), (0.20, 0.24), "graphite", up=X, bevel=0.03, lv=1)
        k, l = beam_frame(b, c, d, up=X)
        k.box((0, 0, 0.16 - l / 2), (0.70, 0.64, 0.50), "graphite", bevel=0.08, lv=2)
        k.box((0, 0, 0.55), (0.44, 0.48, 0.34), "graphite", bevel=0.05, lv=1)
        b.tube((s * 0.26, 9.30, 0.02), (s * 0.40, 13.50, -1.60), 0.045, "graphite_dark", 6, chamfer=0, open=3, lv=1)      # to the winch
        # ropes from the head to the hinge towers
        for dx in (0.0, 0.22):
            b.tube((s * (0.88 + dx), 13.62, -1.55), (s * (1.58 + dx), 7.60, 2.05), 0.045, "graphite_dark", 6, chamfer=0, open=3, lv=1)
    # cross bar with a light
    p = LEG[0].lerp(LEG[1], 0.46)
    b.box((0, p.y, p.z), (2 * p.x - 0.2, 0.42, 0.42), "hull_dark", bevel=0.06, lv=2)
    b.lamp_bar((0, p.y, p.z + 0.21), (1.7, 0.15), "glow_cyan", axis="z", lv=2)
    b.lamp_bar((0, p.y, p.z - 0.21), (1.7, 0.15), "glow_cyan", axis="-z", lv=1)
    # look-out head
    side = HPen(h, SIDE)
    side.plate([(-3.10, 13.36), (-1.62, 13.36), (-1.36, 13.62), (-1.36, 13.98), (-1.52, 14.16), (-2.98, 14.16), (-3.10, 14.04)], -0.98, 0.98, "hull", 0.07, lv=2)
    side.plate([(-3.14, 14.10), (-1.36, 14.10), (-1.20, 14.24), (-3.14, 14.24)], -1.06, 1.06, "safety", 0.03, lv=2)
    b.box((0, 13.81, -1.37), (1.46, 0.36, 0.08), "glow_cyan", bevel=0.0, lv=2)
    b.box((0, 13.81, -1.40), (1.62, 0.50, 0.12), "graphite_dark", bevel=0.02, lv=1)
    for s in (-1, 1):
        b.lamp_bar((s * 0.98, 13.80, -2.30), (0.80, 0.28), "glow_amber", axis="x" if s > 0 else "-x", lv=1)
        b.tube((s * 0.70, 13.55, -1.60), (s * 1.24, 13.55, -1.60), 0.30, "graphite", 24, chamfer=0.05, lv=2)
        b.tube((s * 0.72, 13.46, -2.68), (s * 1.14, 13.46, -2.68), 0.26, "graphite", 20, chamfer=0.05, lv=1)
    b.box((0, 13.80, -3.10), (1.10, 0.26, 0.08), "glow_red", bevel=0.0, lv=1)


def louvres(r, h):
    for i in range(6):
        y = 6.34 - i * 0.32
        p = r.part(f"Lamelle{i}", (-3.66, y, -3.55), h)
        HPen(p, SIDE).box((-3.55, y - 0.145, -3.695), (2.20, 0.27, 0.050), "hull_dark", bevel=0.015, lv=2)


def door(r, h):
    p = r.part("Kabinentuer", DOOR, h)
    b = HPen(p)
    x, y, z = DOOR
    side = HPen(p, SIDE)
    side.plate([(z + 0.02, y + 0.04), (z + 0.84, y + 0.04), (z + 0.84, y + 1.68), (z + 0.72, y + 1.80), (z + 0.02, y + 1.80)], x, x + 0.075, "hull", 0.02, lv=2)
    side.plate([(z + 0.14, y + 0.86), (z + 0.72, y + 0.86), (z + 0.72, y + 1.62), (z + 0.14, y + 1.62)], x + 0.03, x + 0.092, "visor", 0.0, lv=1)
    side.plate([(z + 0.10, y + 0.16), (z + 0.76, y + 0.16), (z + 0.76, y + 0.40), (z + 0.10, y + 0.40)], x + 0.03, x + 0.092, "safety", 0.0, lv=1)
    b.hose([(x + 0.06, y + 0.74, z + 0.74), (x + 0.15, y + 0.74, z + 0.72), (x + 0.15, y + 0.74, z + 0.46), (x + 0.06, y + 0.74, z + 0.44)], 0.024, "chrome", 0.04, 6, lv=0)


def wiper(r, h):
    base = Vector((3.88, 6.90, 2.99))
    a = math.radians(8)
    up, n = Vector((0, math.cos(a), -math.sin(a))), Vector((0, math.sin(a), math.cos(a)))
    p = r.part("Wischer", base, h)
    b = HPen(p)
    b.tube(base - n * 0.045, base + n * 0.05, 0.06, "graphite", 10, chamfer=0.0, lv=1)
    b.tube(base + n * 0.035, base + n * 0.035 + up * 0.95, 0.024, "graphite_dark", 6, chamfer=0, lv=1)
    f = HPen(p, bone_frame(base + n * 0.035 + up * 0.64, X, up, n))
    f.box((0, 0, 0), (0.055, 0.70, 0.06), "rubber", bevel=0.0, lv=1)
    return n


def discharge(r, ob):
    """Short discharge boom on the left of the house (sways while digging) with a chute at its end."""
    piv = Vector((-3.56, 6.70, -5.10))
    p = r.part("Abwurfausleger", piv, ob)
    a = HPen(p)
    a.revolve(piv, Y, [(0, -0.52, "graphite"), (0.36, -0.52, "graphite"), (0.42, -0.46, "graphite"), (0.42, -0.34, "safety"), (0.36, -0.32, "safety"), (0.36, 0.32, "graphite"),
                       (0.42, 0.34, "graphite"), (0.42, 0.46, "graphite"), (0.36, 0.52, "graphite"), (0, 0.52, "graphite")], 28, 2,
              [(0, -0.5, "graphite"), (0.4, -0.5, "graphite"), (0.4, 0.5, "graphite"), (0, 0.5, "graphite")])
    beam(a, (piv.x - 0.10, piv.y, piv.z), (-5.10, 6.60, piv.z), (0.62, 0.58), (0.52, 0.50), "hull", up=Y, bevel=0.07)
    for e in (-1, 1):
        f, l = beam_frame(a, (piv.x - 0.10, piv.y, piv.z), (-5.10, 6.60, piv.z), up=Y)
        f.lamp_bar((e * 0.285, 0, 0.10), (0.80, 0.12), "glow_cyan", axis="x" if e > 0 else "-x", lv=1)
    a.revolve((-5.32, 6.62, piv.z), Z, [(0, -0.38, "graphite"), (0.28, -0.38, "graphite"), (0.34, -0.33, "safety"), (0.34, 0.33, "graphite"), (0.28, 0.38, "graphite"), (0, 0.38, "graphite")], 24, 2)
    cp = Vector((-5.37, 6.25, -5.10))
    c = r.part("Abwurfrutsche", cp, p)
    q = HPen(c)
    secs = [[(cp.x + x, cp.y + y, cp.z + z) for x, z in V.rounded_rect(w, d, 0.10, 1)] for y, w, d in ((0.14, 0.50, 0.60), (-0.30, 0.60, 0.70), (-1.12, 0.40, 0.48))]
    q.loft(secs, "safety", 0.03, lv=2)
    q.box((cp.x, cp.y - 1.13, cp.z), (0.44, 0.14, 0.52), "graphite_dark", bevel=0.03, lv=1)
    q.box((cp.x, cp.y - 0.30, cp.z), (0.65, 0.12, 0.75), "graphite", bevel=0.02, lv=1)


def status_lamp(r, h):
    p = r.part("Statusleuchte", (0.55, APEX.y + 0.13, APEX.z + 0.30), h)
    b = HPen(p)
    c = Vector((0.55, APEX.y - 0.02, APEX.z + 0.30))
    b.tube(c, c + Vector((0, 0.12, 0)), 0.13, "graphite", 14, chamfer=0.02, open=1, lv=1)
    b.lathe(c + Vector((0, 0.10, 0)), Y, [(0.10, 0.0), (0.10, 0.13), (0.06, 0.19), (0, 0.20)], "lamp", 14, lv=1)


def radar(r, h):
    """The bar turns above both lamps and inside the aerial, also while that leans to its limit."""
    c = Vector((0, APEX.y + 0.13, APEX.z))
    p = r.part("Radar", c, h)
    b = HPen(p)
    b.revolve(c, Y, [(0, -0.17, "graphite"), (0.17, -0.17, "graphite"), (0.17, 0.02, "graphite"), (0.08, 0.08, "graphite"), (0.08, 0.40, "graphite"), (0, 0.40, "graphite")], 16, 1)
    f = HPen(p, bone_frame(c + Vector((0, 0.462, 0)), X, Y, Z))
    f.box((0, 0, 0), (1.02, 0.17, 0.16), "hull", bevel=0.04, lv=2)
    f.box((0, 0.0, 0.075), (0.86, 0.08, 0.04), "glow_cyan", bevel=0.0, lv=1)


def aerial(r, h):
    c = Vector((-0.55, 14.35, -2.55))
    p = r.part("Antenne0", c, h)
    b = HPen(p)
    b.tube(c - Vector((0, 0.14, 0)), c + Vector((0, 0.02, 0)), 0.07, "graphite", 10, chamfer=0.0, open=1, lv=1)
    b.tube(c, c + Vector((0, 0.56, 0)), 0.020, "graphite_dark", 6, 0.012, open=3, lv=1)      # top stays under 15 m (game fit)
    b.tube(c + Vector((0, 0.52, 0)), c + Vector((0, 0.60, 0)), 0.045, "safety", 8, lv=1)


# ====================================================================== boom
def boom(r, a):
    M = boom_frame()
    b = HPen(a, M)
    side = HPen(a, M @ SIDE)
    G, L = girder_frame()
    g = HPen(a, G)
    lod = r.lod
    # root: drum on the hinge between the towers, solid cheeks into the girders
    b.revolve((0, 0, 0), X, [(0, -1.40, "graphite"), (0.57, -1.40, "graphite"), (0.60, -1.37, "safety"), (0.60, -0.70, "graphite_dark"), (0.46, -0.66, "graphite_dark"),
                             (0.46, 0.66, "graphite_dark"), (0.60, 0.70, "safety"), (0.60, 1.37, "graphite"), (0.57, 1.40, "graphite"), (0, 1.40, "graphite")], 36, 2,
              [(0, -1.39, "graphite"), (0.6, -1.39, "safety"), (0.6, 1.39, "graphite"), (0, 1.39, "graphite")])
    HI = 1.12                                      # half height of the girders
    for s in (-1, 1):
        w = lambda p, q: sorted((s * p, s * q))
        side.plate(side.out((0, 0, 0.72), (1.40, 1.30), (1.88, 1.42), (2.50, -0.35), (1.45, -0.72)), *w(0.765, 1.345), "hull", 0.09, lv=2)
        # girder: dark web, thick grey chords, orange truss in two bays, a lit window between them
        g.box((s * 1.04, 0, (L + 0.95) / 2), (0.20, 2.00, L - 1.55), "graphite_dark", bevel=0.0, lv=2)
        for y in (-1, 1):
            g.box((s * 1.05, y * (HI - 0.17), L / 2 + 0.25), (0.50, 0.38, L - 0.5), "hull", bevel=0.07, lv=2)
        for z0, z1 in ((1.42, 2.92), (4.42, 5.92)):
            posts = (z0, z1) if lod < 2 else ()
            for z in posts:
                g.box((s * 1.07, 0, z), (0.42, 1.65, 0.22), "safety", bevel=0.04, lv=1)
            for i in range(2 if lod < 2 else 0):
                za, zb = z0 + (z1 - z0) * i / 2, z0 + (z1 - z0) * (i + 1) / 2
                up = 1 if i % 2 == 0 else -1
                strut(g, (s * (1.12 - 0.015 * i), -0.78 * up, za + 0.05), (s * (1.12 - 0.015 * i), 0.78 * up, zb - 0.05), (0.20, 0.34), (0.20, 0.34), "safety", bevel=0.03, lv=1)
            if lod == 2:
                g.box((s * 1.10, 0, (z0 + z1) / 2), (0.30, 0.45, z1 - z0), "safety", bevel=0.0, lv=2)
        g.box((s * 1.06, 0, 3.67), (0.50, 1.50, 1.30), "hull", bevel=0.09, lv=2)
        g.box((s * 1.10, 0, 3.67), (0.46, 0.98, 0.86), "graphite_dark", bevel=0.05, lv=1)
        g.box((s * 1.14, 0, 3.67), (0.42, 0.76, 0.64), "glow_cyan", bevel=0.0, lv=2)
        g.rivets((s * 1.30, HI - 0.17, 1.65), (s * 1.30, HI - 0.17, L - 0.6), 9, (s, 0, 0), 0.055)
        g.rivets((s * 1.30, -HI + 0.17, 1.65), (s * 1.30, -HI + 0.17, L - 0.6), 8, (s, 0, 0), 0.055)
    # floor pan, cross ties over the belt
    g.box((0, -HI + 0.27, 3.15), (1.80, 0.12, 2.4), "graphite", bevel=0.0, lv=2)
    for z in (0.9, 2.2, 5.0):
        g.box((0, HI - 0.10, z), (1.80, 0.18, 0.26), "safety", bevel=0.04, lv=1)
    g.box((0, -HI + 0.20, 3.15), (0.16, 0.14, 2.0), "glow_cyan", bevel=0.0, lv=1)
    # belt between the two drums (parts), troughing idlers
    b.box((0, 0.985, 3.85), (1.36 if lod < 2 else 1.80, 0.07, 6.30), "rubber", bevel=0.0, lv=2)
    b.box((0, 0.615, 3.85), (1.30, 0.05, 6.30), "rubber", bevel=0.0, lv=1)
    for i in range(5 if lod == 0 else 0):
        b.tube((-1.0, 0.80, 1.5 + i * 1.15), (1.0, 0.80, 1.5 + i * 1.15), 0.12, "iron", 10, chamfer=0, open=3, lv=0)
    # walkway on the right with a railing
    g.box((1.62, -0.95, 3.75), (0.66, 0.10, 4.40), "hull_dark", bevel=0.02, lv=1)
    for z in (1.8, 3.7, 5.6):
        g.box((1.52, -1.08, z), (0.60, 0.18, 0.16), "graphite", bevel=0.0, lv=1)
    fence_on(g, 1.90, -0.91, [1.62, 3.05, 4.45, 5.88])
    # cable duct on the left
    g.hose([(-1.34, 0.42, 0.9), (-1.40, 0.42, 1.6), (-1.40, 0.42, 5.4), (-1.34, 0.70, 6.2)], 0.075, "hose", 0.3, 8, lv=1)
    g.hose([(-1.34, 0.22, 0.9), (-1.42, 0.22, 1.6), (-1.42, 0.22, 5.4), (-1.34, 0.50, 6.2)], 0.055, "safety_dark", 0.3, 8, lv=0)
    king_frame(r, a, b, side, G, L)
    head(r, a, b, side)
    arms(r, a, b, side)


def fence_on(pen, x, y, zs):
    """Railing along z in the pen's frame."""
    for z in zs:
        pen.tube((x, y - 0.06, z), (x, y + 1.0, z), 0.040, "graphite", 8, chamfer=0, open=1, lv=1)
    pen.tube((x, y + 1.0, zs[0] - 0.05), (x, y + 1.0, zs[-1] + 0.05), 0.050, "safety", 8, chamfer=0.01, lv=1)
    pen.tube((x, y + 0.52, zs[0]), (x, y + 0.52, zs[-1]), 0.030, "graphite", 6, open=3, lv=0)


def king_frame(r, a, b, side, G, L):
    """Frame on the girders: two legs per side to the knee joint, a flat link forward to the head."""
    Mi = boom_frame().inverted()
    ky, kz = KNEE
    ny, nz = NOSE
    for s in (-1, 1):
        foot0 = Mi @ (G @ Vector((s * 1.05, 0.70, 1.15)))
        foot1 = Mi @ (G @ Vector((s * 1.05, 0.70, 4.18)))
        k = Vector((s * 1.05, ky, kz))
        strut(b, foot0, k, (0.40, 0.72), (0.40, 0.60), "hull", bevel=0.07)
        strut(b, foot1, k, (0.32, 0.56), (0.32, 0.46), "hull_dark", bevel=0.06)
        # orange inlay on the outer face of the rear leg
        dx = Vector((s * 0.03, 0, 0))
        strut(b, foot0.lerp(k, 0.24) + dx, foot0.lerp(k, 0.76) + dx, (0.40, 0.40), (0.40, 0.34), "safety", bevel=0.03, lv=1)
        joint_cap(b, (s * 1.26, ky, kz), (s, 0, 0), 0.50, 0.12, "safety", "graphite", None, 6)
        # short legs from the head to the front joint
        for z in (7.15, 8.45):
            strut(b, (s * 0.82, 3.95, z), (s * 0.82, ny, nz), (0.28, 0.44), (0.28, 0.36), "hull_dark", bevel=0.05, lv=1 if z < 8 else 2)
        joint_cap(b, (s * 0.98, ny, nz), (s, 0, 0), 0.42, 0.11, "safety", "graphite", None, 6)
        # link plates
        strut(b, (s * 0.58, ky, kz), (s * 0.58, ny, nz), (0.24, 0.66), (0.24, 0.56), "hull", bevel=0.06)
        f, l = beam_frame(b, (s * 0.58, ky, kz), (s * 0.58, ny, nz), up=X)
        f.lamp_bar((0, s * 0.12, 0.0), (0.22, 2.1), "glow_cyan", axis="y" if s > 0 else "-y", lv=2)
    b.tube((-1.30, ky, kz), (1.30, ky, kz), 0.40, "graphite", 28, chamfer=0.0, open=3, lv=2)
    b.tube((-1.02, ny, nz), (1.02, ny, nz), 0.33, "graphite", 24, chamfer=0.0, open=3, lv=2)
    b.box((0, ky + 0.02, (kz + nz) / 2), (0.92, 0.16, 3.6), "graphite", bevel=0.03, lv=1)
    # maintenance lamp gallows on the head
    b.hose([(0.95, 4.10, 8.75), (0.95, 5.35, 8.85), (-0.95, 5.35, 8.85), (-0.95, 4.10, 8.75)], 0.055, "graphite_dark", 0.20, 8, lv=1)
    b.box((0, 5.31, 8.90), (1.20, 0.17, 0.20), "hull_dark", bevel=0.03, lv=1)
    b.box((0, 5.23, 8.90), (1.00, 0.06, 0.13), "glow_amber", bevel=0.0, lv=1)


HEAD = [(6.05, 1.10), (7.55, 1.10), (8.58, 2.72), (9.12, 3.80), (8.95, 4.12), (7.20, 4.12), (6.35, 3.30)]


def head(r, a, b, side):
    """Massive block over the back of the wheel; its front follows the sweep of the buckets."""
    side.plate(HEAD, -1.40, 1.40, "hull", 0.13, lv=2)
    for s in (-1, 1):
        w = lambda p, q: sorted((s * p, s * q))
        # orange chin and a dark side plate with a light
        side.plate([(6.42, 1.02), (7.50, 1.02), (8.02, 1.86), (6.42, 1.72)], *w(1.34, 1.45), "safety", 0.03, lv=1)
        side.plate([(7.30, 3.45), (8.72, 3.45), (8.92, 3.86), (7.52, 3.86)], *w(1.34, 1.44), "graphite_dark", 0.02, lv=1)
        side.plate([(7.50, 3.55), (8.66, 3.55), (8.76, 3.76), (7.60, 3.76)], *w(1.38, 1.46), "glow_cyan", 0.0, lv=2)
        b.rivets((s * 1.40, 2.10, 6.52), (s * 1.40, 3.10, 6.66), 3, (s, 0, 0), 0.07)
    b.rivets((-1.05, 4.12, 7.45), (1.05, 4.12, 7.45), 4, Y, 0.06)
    # wear plates on the wheel side
    n = Vector((0, -0.41, 0.91)).normalized()
    f = HPen(a, b.m @ bone_frame(Vector((0, 2.02, 8.26)), X, (0, 0.91, 0.41), n))
    for x in (-0.72, 0.0, 0.72) if r.lod < 2 else ():
        f.box((x, 0, 0.0), (0.58, 1.10, 0.09), "graphite", bevel=0.02, lv=1)


def arms(r, a, b, side):
    """Two thick arms from the head joint to the hub, gearbox and motor on the right one."""
    (y0, z0, r0), (y1, z1, r1) = ARM
    L = BOOM_LEN
    for s in (-1, 1):
        w0, w1 = sorted((s * ARM_W[0], s * ARM_W[1]))
        side.plate(side.out((z0, y0, r0), (z1, y1, r1)), w0, w1, "safety", 0.09, lv=2)
        # sunk looking dark inlay along the arm
        p, q = Vector((0, y0, z0)), Vector((0, y1, z1))
        dx = Vector((s * 1.86, 0, 0))
        strut(b, p.lerp(q, 0.26) + dx, p.lerp(q, 0.68) + dx, (0.30, 0.90), (0.30, 1.00), "graphite", bevel=0.04, lv=1)
        strut(b, p.lerp(q, 0.31) + dx * 1.018, p.lerp(q, 0.63) + dx * 1.018, (0.30, 0.46), (0.30, 0.52), "hull", bevel=0.04, lv=1)
        b.tube((s * 1.30, y0, z0), (s * 1.60, y0, z0), 0.62, "graphite_dark", 28, chamfer=0, lv=2)
        joint_cap(b, (s * ARM_W[1], y0, z0), (s, 0, 0), 0.66, 0.13, "graphite", "hull_dark", None, 8)
        # hub bearing
        b.revolve((s * ARM_W[1], y1, z1), (s, 0, 0), [(0, -0.42, "graphite"), (1.14, -0.42, "graphite"), (1.14, 0.05, "graphite"), (1.04, 0.14, "graphite"), (0.80, 0.14, "hull_dark"),
                                                     (0.74, 0.23, "hull_dark"), (0.40, 0.23, "graphite_dark"), (0.40, 0.16, "graphite_dark"), (0, 0.16, "graphite_dark")], 40, 2,
                  [(0, -0.42, "graphite"), (1.14, -0.42, "graphite"), (1.14, 0.12, "hull_dark"), (0, 0.22, "hull_dark")])
        b.rivet_ring((s * (ARM_W[1] + 0.14), y1, z1), (s, 0, 0), 0.92, 12, 0.065, "iron")
    b.revolve((-2.13, 0, L), (-1, 0, 0), [(0, -0.05, "graphite"), (0.40, -0.05, "graphite"), (0.40, 0.10, "glow_cyan"), (0.32, 0.15, "glow_cyan"), (0, 0.17, "glow_cyan")], 24, 2)
    # motor on the right arm with the beacon's seat
    b.box((1.80, 1.00, L - 0.78), (0.56, 0.62, 1.30), "hull", bevel=0.08, lv=2)
    b.tube((1.80, 1.62, L - 2.25), (1.80, 1.00, L - 0.9), 0.25, "graphite", 20, chamfer=0.05, lv=1)
    b.hose([(1.80, 1.50, L - 2.1), (1.80, 2.1, L - 2.6), (1.72, 2.55, L - 3.6), (1.60, 3.0, L - 4.6)], 0.07, "hose", 0.4, 8, lv=1)


def boom_parts(r, a):
    M = boom_frame()
    L = BOOM_LEN
    for i, z in enumerate((0.70, 7.00)):
        c = M @ Vector((0, 0.80, z))
        p = r.part(f"Bandtrommel{i}", c, a)
        b = HPen(p, M)
        b.revolve((0, 0.80, z), X, [(0, -0.74, "safety"), (0.14, -0.74, "safety"), (0.19, -0.70, "graphite"), (0.19, 0.70, "safety"), (0.14, 0.74, "safety"), (0, 0.74, "safety")], 20, 1)
    # wheel drive: coupling disc on the hub bearing
    c = M @ Vector((2.25, 0, L))
    p = r.part("Radantrieb", c, a)
    b = HPen(p, M)
    b.revolve((2.25, 0, L), X, [(0, -0.12, "safety"), (0.62, -0.02, "safety"), (0.66, 0.04, "safety"), (0.66, 0.14, "safety"), (0.56, 0.22, "graphite"), (0.26, 0.22, "glow_cyan"),
                               (0.22, 0.30, "glow_cyan"), (0, 0.32, "glow_cyan")], 32, 2)
    for k in range(5 if r.lod < 2 else 0):
        ang = 2 * math.pi * k / 5
        b.box((2.47, math.sin(ang) * 0.41, L + math.cos(ang) * 0.41), (0.12, 0.18, 0.18), "hull_dark", (math.degrees(-ang), 0, 0), 0.03, lv=1)
    beacon(r, a, "Warnleuchte3", M @ Vector((1.80, 1.30, L - 0.55)), 1.5)


# ====================================================================== wheel
def wheel(r, w):
    """Closed disc like a cast flywheel: stepped hub, ribs, thick rim with rivets, ten hollow claw buckets; the buckets open
    towards +t (the game turns the wheel by +x)."""
    b = HPen(w)
    R = WHEEL_R
    half = [(0, 1.42, "graphite_dark"), (0.86, 1.42, "graphite_dark"), (0.94, 1.34, "glow_cyan"), (1.02, 1.30, "graphite"), (1.24, 1.30, "graphite"), (1.40, 1.06, "graphite"), (1.62, 1.00, "hull_dark"),
            (1.74, 0.80, "graphite"), (2.56, 0.74, "graphite"), (2.66, 1.06, "hull_dark"), (2.74, 1.14, "hull_dark"), (3.22, 1.14, "safety"), (3.38, 1.06, "safety"), (3.38, 0.94, "graphite"), (R, 0.90, "graphite")]
    if r.lod == 1:
        half = [half[i] for i in (0, 1, 3, 4, 6, 7, 8, 9, 11, 13, 14)]
    cols = [c for _, _, c in half]
    rows = [(rad, -h, c) for rad, h, c in half] + [(half[-1 - i][0], half[-1 - i][1], cols[-2 - i] if i + 1 < len(half) else "graphite") for i in range(len(half))]
    b.revolve(HUB, X, rows, 72, 2, [(0, -1.42, "graphite_dark"), (1.3, -1.3, "graphite"), (1.7, -0.8, "graphite"), (2.6, -0.78, "hull_dark"), (2.7, -1.14, "hull_dark"), (3.35, -1.14, "graphite"),
                                    (3.35, 1.14, "hull_dark"), (2.7, 1.14, "hull_dark"), (2.6, 0.78, "graphite"), (1.7, 0.8, "graphite"), (1.3, 1.3, "graphite_dark"), (0, 1.42, "graphite_dark")])
    for e in (-1, 1):
        for k in range(10 if r.lod < 2 else 0):
            a = 2 * math.pi * k / 10
            o, t = Vector((0, math.cos(a), math.sin(a))), Vector((0, -math.sin(a), math.cos(a)))
            f = HPen(w, bone_frame(HUB, X, o, t))
            f.loft([[(e * 0.55, 1.50, -0.20), (e * 0.55, 1.50, 0.20), (e * 1.00, 1.50, 0.13), (e * 1.00, 1.50, -0.13)],
                    [(e * 0.55, 2.72, -0.13), (e * 0.55, 2.72, 0.13), (e * 0.96, 2.72, 0.08), (e * 0.96, 2.72, -0.08)]], "hull_dark", 0.03, lv=1)
        b.rivet_ring(HUB + Vector((e * 1.14, 0, 0)), (e, 0, 0), 2.98, 20, 0.085, "iron", math.pi / 20)
        b.rivet_ring(HUB + Vector((e * 1.30, 0, 0)), (e, 0, 0), 1.13, 10, 0.06, "iron")
    for k in range(BUCKETS):
        bucket(r, w, 2 * math.pi * k / BUCKETS)


def bucket_frame(ang):
    return bone_frame(HUB, X, (0, math.cos(ang), math.sin(ang)), (0, -math.sin(ang), math.cos(ang)))


# outer shape of a bucket: (t, half width, bottom, top, corner)
BUCKET = ((-1.04, 0.62, 3.00, 3.62, 0.12), (-0.52, 0.96, 3.00, 4.26, 0.20), (0.46, 1.20, 3.00, 4.50, 0.22))


def bucket(r, w, ang):
    f = HPen(w, bucket_frame(ang))
    if r.lod == 2:
        f.loft([[(x * min(h, 1.10), y, t) for x, y in ((-1, 3.20), (1, 3.20), (1, hi), (-1, hi))] for t, h, lo, hi, _ in BUCKET], "hull", 0, lv=2)
        f.box((0, 3.88, 0.46), (1.9, 0.92, 0.05), "graphite_dark", bevel=0, lv=2)
        return
    # one closed body: outer skin back to front, over the lip, inner skin front to back
    wall = 0.13
    secs = [section8(h, lo, hi, t, c) for t, h, lo, hi, c in BUCKET]
    inner = [section8(h - wall, max(lo + wall, 3.32), hi - wall, t, c * 0.7) for t, h, lo, hi, c in BUCKET]
    rings = secs + [inner[2], section8(0.74, 3.34, 4.02, -0.55, 0.10)]
    n = 8
    verts = [f.m @ Vector(p) for s in rings for p in s]
    faces = [tuple(range(n))[::-1], tuple(range((len(rings) - 1) * n, len(rings) * n))]
    cols = ["hull", "graphite_dark"]
    for k in range(len(rings) - 1):
        faces += [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for i in range(n)]
        cols += [("hull", "hull", "hull_dark", "graphite_dark")[k]] * n
    add_faces(w, verts, faces, cols)
    # thick cutting lip along the outer edge, cast side cheeks, teeth
    t, h, lo, hi, c = BUCKET[2]
    f.loft([section8(1.06, hi - 0.20, hi + 0.06, t - 0.42, 0.05), section8(1.12, hi - 0.24, hi + 0.08, t + 0.02, 0.06), section8(1.10, hi - 0.14, hi + 0.04, t + 0.24, 0.05)],
           "safety", 0.03, lv=1)
    for e in (-1, 1):
        f.loft([[(e * x, y, z) for x, z in ((h - 0.20, t - 0.34), (h + 0.05, t - 0.30), (h + 0.05, t + 0.02), (h - 0.20, t + 0.06))] for y in (3.12, 4.24)],
               "hull_dark", 0.04, lv=1)
    for x in (-0.75, -0.25, 0.25, 0.75):
        tooth(f, f.m @ Vector((x, hi - 0.05, t + 0.20)), f.turn @ Vector((0, 0.12, 1)), X, 0.44)


def big_wheel(r, g):
    """Stage 3 (wheel diameter 13 m in the rules): long lips with bigger teeth on every bucket, cutters between them."""
    for k in range(BUCKETS):
        ang = 2 * math.pi * k / BUCKETS
        f = HPen(g, bucket_frame(ang))
        f.loft([section8(1.00, 4.36, 4.56, -0.40, 0.05), section8(1.16, 4.44, 4.84, 0.30, 0.08), section8(1.16, 4.46, 4.86, 0.62, 0.08)], "hazard", 0.03, lv=2)
        for x in (-0.70, 0.0, 0.70):
            tooth(f, f.m @ Vector((x, 4.70, 0.58)), f.turn @ Vector((0, 0.05, 1)), X, 0.52)
        f = HPen(g, bucket_frame(ang + math.pi / BUCKETS))
        for e in (-1, 1):
            f.box((e * 0.80, 3.50, 0.10), (0.34, 0.46, 0.44), "graphite", bevel=0.05, lv=1)
            tooth(f, f.m @ Vector((e * 0.80, 3.72, 0.14)), f.turn @ Vector((0, 1, 0.75)), X, 0.46)


# ====================================================================== stage parts
def slew_drives(r, p):
    b = HPen(p)
    for x, z in ((-2.62, 2.80), (2.62, 2.80), (-3.66, -1.62), (3.66, -1.90)):
        rows = [(0, 3.90, "graphite"), (0.36, 3.90, "graphite"), (0.36, 4.16, "graphite"), (0.30, 4.20, "safety"), (0.30, 4.78, "glow_cyan"), (0.31, 4.80, "glow_cyan"), (0.31, 4.90, "safety"),
                (0.30, 4.92, "safety"), (0.30, 5.06, "graphite_dark"), (0.24, 5.16, "graphite_dark"), (0, 5.18, "graphite_dark")]
        b.revolve((x, 0, z), Y, rows, 24, 2, [(0, 3.90, "graphite"), (0.33, 3.90, "safety"), (0.31, 5.10, "graphite_dark"), (0, 5.18, "graphite_dark")])
        for k in range(6 if r.lod == 0 else 0):
            a = 2 * math.pi * (k + 0.5) / 6
            b.box((x + math.cos(a) * 0.30, 4.49, z + math.sin(a) * 0.30), (0.07, 0.50, 0.07), "graphite_dark", (0, -math.degrees(a), 0), 0.0)


def hopper(r, p):
    """Stage 2: ore bin on the counterweight, heaped with rock."""
    b = HPen(p)

    def ring(y, x, z0, z1, c=0.18):
        return [(-x + c, y, z0), (x - c, y, z0), (x, y, z0 + c), (x, y, z1 - c), (x - c, y, z1), (-x + c, y, z1), (-x, y, z1 - c), (-x, y, z0 + c)]
    b.loft([ring(6.86, 1.30, -7.95, -6.35), ring(7.25, 1.62, -8.25, -6.12), ring(8.42, 1.72, -8.32, -6.08)], "hull", 0.06, lv=2)
    b.loft([ring(8.38, 1.80, -8.40, -6.02), ring(8.64, 1.80, -8.40, -6.02)], "safety", 0.05, lv=2)
    b.box((0, 8.62, -7.21), (3.0, 0.08, 1.80), "graphite_dark", bevel=0.0, lv=1)
    if r.lod < 2:
        for i, (x, z, s) in enumerate(((-0.95, -7.45, 0.52), (-0.10, -7.05, 0.66), (0.85, -7.40, 0.56), (0.35, -7.75, 0.38), (-0.55, -6.75, 0.36), (1.05, -6.75, 0.34))):
            b.box((x, 8.66 + s * 0.36, z), (s * 1.3, s * 0.9, s * 1.1), "tooth", (25 + 40 * i, 30 * i, 20 + 15 * i), s * 0.24, lv=1)
    b.lamp_bar((0, 7.85, -8.29), (1.9, 0.18), "glow_cyan", axis="-z", lv=1)
    for s in (-1, 1):
        b.box((s * 1.70, 7.80, -7.20), (0.14, 1.20, 0.30), "safety", bevel=0.03, lv=1)


def beam_thrower(r, p):
    """Stage 4: projector of the discharge beam on a turret, clear of the mast leg behind it."""
    b = HPen(p)
    base = Vector((-2.10, 8.50, 0.40))
    b.revolve((base.x, 0, base.z), Y, [(0, 8.10, "graphite"), (0.72, 8.10, "graphite"), (0.72, 8.66, "graphite"), (0.62, 8.78, "graphite"), (0.42, 8.78, "hull_dark"), (0.36, 9.70, "hull_dark"), (0, 9.70, "hull_dark")], 32, 2)
    head = base + Vector((0, 1.35, 0.20))
    b.revolve(head, Z, [(0, -0.62, "graphite"), (0.30, -0.62, "graphite"), (0.44, -0.48, "hull"), (0.44, 0.30, "safety"), (0.60, 0.34, "safety"), (0.60, 0.50, "safety"), (0.52, 0.56, "safety"),
                        (0.40, 0.56, "graphite_dark"), (0.34, 0.42, "glow_cyan"), (0, 0.36, "glow_cyan")], 32, 2)
    c = head - Vector((0, 0, 0.15))
    q = r.part("Strahlspule", c, p)
    qq = HPen(q)
    for z, col in ((-0.28, "safety"), (-0.02, "glow_cyan"), (0.24, "safety")):
        qq.ring(c + Vector((0, 0, z)), Z, 0.42, 0.56, 0, 0.13, col, 28, 0.03, lv=1)


# ====================================================================== assembly
def build(r):
    r.detail = 2.5
    u = r.part("Unterwagen", (0, 0, 0))
    undercarriage(r, u)
    names = []
    for tr, s, T in zip(TRACK, (-1, 1), "LR"):
        big = tr.rc - tr.t / 2 - 0.004
        yr, yt = tr.yc - tr.rc + tr.t / 2 + ROAD_R, tr.yc + tr.rc - tr.t / 2 - ROLLER_R
        p = r.part("Kettenrad_" + T, (tr.x, tr.yc, tr.z0), u)
        sprocket(HPen(p), p.pivot, big, tr.w, s)
        q = r.part("Leitrad_" + T, (tr.x, tr.yc, tr.z1), u)
        drum_wheel(HPen(q), q.pivot, big, tr.w, s, "hull_dark", "safety", 44, 8)
        names += [p.name, q.name]
        for i, z in enumerate(ROAD_Z):
            p = r.part(f"Laufrad_{T}{i}", (tr.x, yr, z), u)
            drum_wheel(HPen(p), p.pivot, ROAD_R, tr.w, s)
            names.append(p.name)
        for i, z in enumerate(ROLLERS):
            p = r.part(f"Stuetzrolle_{T}{i}", (tr.x, yt, z), u)
            roller(HPen(p), p.pivot, ROLLER_R, tr.w * 0.8)
            names.append(p.name)
        chain(r, u, tr, T)
    r.wheel_names = names
    jacks(r, u)
    reel(r, u)

    ob = r.part("Oberbau", SLEW, u)
    deck(r, ob)
    h = r.part("Rumpf", SLEW, ob)
    house(r, h)
    cab(r, h)
    counterweight(r, h)
    mast(r, h)
    for i, c in enumerate(FANS):
        roof_fan(r, h, f"Luefter{i}", c)
    louvres(r, h)
    door(r, h)
    r.screen_normal = wiper(r, h)
    discharge(r, ob)
    status_lamp(r, h)
    radar(r, h)
    aerial(r, h)
    beacon(r, h, "Warnleuchte0", (-0.55, 14.22, -1.95), 1.4)
    beacon(r, h, "Warnleuchte1", (4.03, 8.56, 2.05), 1.2)
    beacon(r, h, "Warnleuchte2", (-2.30, 6.90, -8.05), 1.4)

    a = r.part("Ausleger", HINGE, ob)
    boom(r, a)
    boom_parts(r, a)
    w = r.part("Schaufelrad", HUB, a)
    wheel(r, w)

    slew_drives(r, r.part("Schwenkantrieb", SLEW, ob, stage=1))
    hopper(r, r.part("Zusatzbunker", (0, 6.9, -7.15), h, stage=2))
    big_wheel(r, r.part("Grossrad", HUB, w, stage=3))
    beam_thrower(r, r.part("Strahlwerfer", (-2.10, 8.50, 0.40), h, stage=4))

    motions(r)
    r.anchor("BW_Seat", SEAT, ob)
    r.anchor("BW_Cam", CAM, ob)
    r.anchor("Radnabe", HUB, "Schaufelrad")


ALWAYS, RIDDEN, PARKED, SPEED, STEER, THROTTLE, BRAKE, BOOST, DIG = "Always", "Ridden", "Parked", "Speed", "Steer", "Throttle", "Brake", "Boost", "Dig"


def motions(r):
    m = r.motion
    tr = TRACK[0]
    big = tr.rc - tr.t / 2

    def radius(n):
        return big if n.startswith(("Kettenrad", "Leitrad")) else ROAD_R if n.startswith("Laufrad") else ROLLER_R
    for n in r.wheel_names:
        rad = radius(n)
        deg = round(math.degrees(DRIVE / rad))
        m(n, "spin", X, 0, deg, f"track wheel r {rad:.2f} m, + rolls forward; {deg} deg/s = {DRIVE:g} m/s at Speed 1", [("Spin", deg, SPEED)])
    for T in "LR":
        for n in ("KetteUnten_", "KetteOben_"):
            m(n + T, "slide", Z, -tr.p, tr.p, f"straight run of links (pitch {tr.p:.4f} m), no table row; a code scroll modulo one pitch would run seamlessly")
        for n in ("KetteVorn_", "KetteHinten_"):
            m(n + T, "turn", X, 0, round(180 / tr.k, 3), f"half round of {tr.k} links round the wheel centre, no table row; repeats every {180 / tr.k:.1f} deg")
    m("Oberbau", "turn", Y, -50, 50, "moved by code (BucketWheelRig: slew about the vertical through this pivot); no table rows")
    m("Ausleger", "turn", X, -30, 30, "moved by code (BucketWheelRig: luff about the hinge, - raises the wheel); no table rows")
    m("Schaufelrad", "spin", X, 0, 40, "moved by code (BucketWheelRig: 40 deg/s about x while digging or slewing); buckets open towards +spin; no table rows")
    for key, (s, z) in JACKS.items():
        m("Pratze_" + key, "slide", Y, -JACK_DROP, 0, "outrigger jack: the foot presses down onto the ground while digging", [("Slide", -JACK_DROP, DIG)])
    m("Kabeltrommel", "spin", X, -120, 120, "cable reel at the rear: pays out with speed, winds slowly while digging", [("Spin", -70, SPEED), ("Spin", 8, DIG)])
    for i in range(3):
        sg = 1 if i % 2 == 0 else -1
        m(f"Luefter{i}", "spin", Y, -600, 600, "roof fan of the machine house", [("Spin", 90 * sg, ALWAYS), ("Spin", 260 * sg, RIDDEN), ("Spin", 300 * sg, DIG)])
    for i in range(6):
        m(f"Lamelle{i}", "turn", Z, -55, 0, "louvre on the left flank, - opens (lower edge out): while digging (table: 'Lamelle*', delay 0.1)",
          [("Turn", -45, DIG), ("Turn", -15, RIDDEN)])
    m("Kabinentuer", "turn", Y, 0, 85, "cab door (hinge at its rear edge), + swings it open: open while parked", [("Turn", 80, PARKED)])
    m("Wischer", "turn", tuple(r.screen_normal), -60, 60, "windscreen wiper, axis = normal of the glass: sweeps while digging", [("Sway", 55, DIG)])
    for i in range(4):
        m(f"Warnleuchte{i}", "spin", Y, 0, 540, "rotating beacon", [("Spin", 400, DIG), ("Spin", 140, RIDDEN)])
    m("Radar", "spin", Y, 0, 120, "radar bar on the mast", [("Spin", 45, ALWAYS), ("Spin", 45, RIDDEN)])
    m("Antenne0", "turn", X, -15, 15, "whip aerial on the mast", [("Sway", 3, ALWAYS), ("Sway", 6, DIG), ("Turn", -8, SPEED)])
    m("Abwurfausleger", "turn", Y, -14, 14, "discharge boom: swings to and fro while digging", [("Sway", 12, DIG)])
    m("Abwurfrutsche", "turn", Z, -20, 20, "chute at the end of the discharge boom: rocks while digging", [("Sway", 10, DIG), ("Turn", -6, DIG)])
    for i in range(2):
        m(f"Bandtrommel{i}", "spin", X, -400, 0, "conveyor drum of the boom belt (runs towards the house)", [("Spin", -300, DIG), ("Spin", -20, RIDDEN)])
    m("Radantrieb", "spin", X, 0, 400, "coupling of the wheel gearbox (fast while the wheel turns)", [("Spin", 280, DIG)])
    m("Strahlspule", "spin", Z, 0, 360, "coils of the discharge beam (stage 4)", [("Spin", 260, DIG), ("Spin", 20, ALWAYS)])


# ------------------------------------------------------------------ preview and checks
def dig_pose():
    turns = {"Oberbau": ((0, 1, 0), 22), "Ausleger": ((1, 0, 0), 9), "Schaufelrad": 12}
    turns.update({f"Lamelle{i}": -45 for i in range(6)})
    turns.update({"Abwurfausleger": 10, "Abwurfrutsche": -12, "Wischer": 40, "Warnleuchte0": 30, "Warnleuchte1": 100, "Warnleuchte2": 200,
                  "Warnleuchte3": 300, "Radar": 70})
    slides = {"Pratze_" + k: (0, -JACK_DROP, 0) for k in JACKS}
    return dict(turns=turns, slides=slides)


POSES = {
    "graben": dig_pose(),
    "geparkt": dict(turns={"Kabinentuer": 80}),
    "schwenk": dict(turns={"Oberbau": ((0, 1, 0), 50), "Ausleger": ((1, 0, 0), -30)}),
    "senken": dict(turns={"Oberbau": ((0, 1, 0), -50), "Ausleger": ((1, 0, 0), 30)}),
}
CLEAR = [("graben", "Pratze_" + k, ("Unterwagen",)) for k in JACKS] + \
        [("graben", "Abwurfausleger", ("Rumpf", "Oberbau")), ("graben", "Lamelle0", ("Rumpf", "Lamelle1")), ("geparkt", "Kabinentuer", ("Rumpf", "Oberbau")),
         ("schwenk", "Ausleger", ("Oberbau", "Rumpf")), ("senken", "Ausleger", ("Oberbau", "Rumpf")),
         ("schwenk", "Schaufelrad", ("Unterwagen", "Oberbau")), ("senken", "Oberbau", ("Unterwagen", "Kabeltrommel", "Pratze_HL", "Pratze_HR")),
         ("schwenk", "Rumpf", ("Unterwagen", "Kabeltrommel", "Warnleuchte2"))]

# Findings of the audit that are right by design (fahrzeug_audit.py).
AUDIT_ALLOW = (
    ("motion", "Kette*", "Kette*", None, 0.0, "chain: the game scrolls all four pieces of a track together by less than one link and jumps back; the audit "
     "moves one piece alone into its neighbour"),
    ("float", "Kette*", "*", None, 0.0, "track shoes lie one by one with a gap of a tenth of the pitch, the pins between them are not modelled; "
     "the chain runs clear of the wheels"),
    ("motion", "Warnleuchte*", "Rumpf", None, 0.0, "beacon lens turns on its foot (round contact face, bearing)"),
    ("motion", "Warnleuchte*", "Ausleger", None, 0.0, "beacon lens turns on its foot (round contact face, bearing)"),
)

# Scale figure on the deck in front of the house (the rider proper stands in the closed cab at BW_Seat, as in the old model).
_F = DECK[1]
_P = (-3.88, -0.6)
RIDER = {"hip": (_P[0], _F + 0.95, _P[1]), "chest": (_P[0], _F + 1.30, _P[1] + 0.02), "head": (_P[0], _F + 1.62, _P[1] + 0.04),
         "thigh": (_P[0] + 0.10, _F + 0.92, _P[1]), "knee": (_P[0] + 0.11, _F + 0.50, _P[1] + 0.04), "ankle": (_P[0] + 0.11, _F + 0.08, _P[1]),
         "toe": (_P[0] + 0.12, _F + 0.03, _P[1] + 0.15), "shoulder": (_P[0] + 0.20, _F + 1.46, _P[1]), "elbow": (_P[0] + 0.30, _F + 1.18, _P[1] + 0.10),
         "hand": (_P[0] + 0.34, _F + 0.98, _P[1] + 0.28)}
MID = (0, 6.2, 5.6)
SHOTS = (
    ("senken", dict(target=(-2, 5.5, 6.0), yaw=235, pitch=12, distance=42, stage=0, pose="senken")),
    ("vorne", dict(target=MID, yaw=218, pitch=16, distance=41, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=3, distance=40, stage=0)),
    ("hinten", dict(target=MID, yaw=38, pitch=20, distance=41, stage=0)),
    ("oben", dict(target=MID, yaw=90, pitch=78, distance=41, stage=0)),
    ("cockpit", dict(eye=tuple(CAM), target=tuple(HUB), fov=70, stage=0)),
    ("ausbau", dict(target=MID, yaw=142, pitch=18, distance=41, stage=4)),
    ("ausbau_hinten", dict(target=MID, yaw=-36, pitch=22, distance=41, stage=4)),
    ("graben", dict(target=MID, yaw=245, pitch=14, distance=42, stage=4, pose="graben")),
    ("graben_hinten", dict(target=MID, yaw=40, pitch=16, distance=42, stage=0, pose="graben")),
    ("geparkt", dict(target=(4.6, 7.0, 1.2), yaw=-60, pitch=18, distance=14, stage=0, pose="geparkt")),
    ("fahrer", dict(target=(-3.6, 5.2, -0.6), yaw=115, pitch=10, distance=17, stage=1, dummy=True)),
    ("rad", dict(target=(0, 5.4, 15.0), yaw=230, pitch=10, distance=20, stage=0)),
    ("kette", dict(target=(3.4, 1.4, 0.0), yaw=-70, pitch=8, distance=17, stage=0)),
    ("schwenk", dict(target=MID, yaw=200, pitch=20, distance=44, stage=0, pose="schwenk")),
    ("lod0", dict(target=MID, yaw=218, pitch=16, distance=41, stage=4, level=0)),
    ("lod1", dict(target=MID, yaw=218, pitch=16, distance=41, stage=4, level=1)),
    ("lod2", dict(target=MID, yaw=218, pitch=16, distance=41, stage=4, level=2)),
)
RIG = {"leans": False, "driveSpeed": DRIVE, "slewPivot": list(SLEW), "boomHinge": list(HINGE), "hub": list(HUB), "wheelRadius": WHEEL_R + 0.98,
       "seat": [round(c, 3) for c in SEAT], "camera": list(CAM), "jackDrop": JACK_DROP}
