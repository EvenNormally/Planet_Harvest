"""Planet Harvest · vehicle kit (Blender 5.x, headless), a layer on Tools/Blender/roboter/robot_kit.py.

Same conventions as the robots (Editor/RobotModelImport.cs): Unity space in the scripts (metres, x right, y up, z forward,
ground = y 0), three levels of detail in one FBX ("<Part>__L1", "__L2" below the part), baked occlusion in the alpha of the
vertex colour "Col", material class and edge mask in the second UV set "Surface", at most two material slots per part
(PH_finish, PH_glow_light). Every moving part is an object of its own, its origin is the joint, its rest rotation is identity.

What this kit adds:
  * Hull        smooth body surface along z (super-ellipse sections); skins, strips, frames ON that surface, so panels follow
                the shape, have real gaps and never fight with the core below;
  * shapes      limb (bent girder), shell / sector (turned ring with several colours, slice of a ring), fan, helix, patch;
  * motion      r.motion(...) records axis, range, a hint and the rows for the game's movement table (Art/PartMotion.cs:
                Spin, Turn, Slide, Sway, Bob, Swell driven by a signal) per moving part; all of it goes into the manifest;
  * suspension  r.strut(...) / federbein(...) declare a strut of three parts between a body part and a part that moves
                against it ("Federbein<N>_Zylinder", "_Stange", "_Spirale"); the game aims both halves at each other and
                squeezes the spring every frame (Vehicles/StrutPairs.cs), pose() does the same for previews and the audit.
                r.station(i, point, ...) marks the place where the running gear meets the ground ("Federpunkt<i>"), the
                game probes the ground there and feeds the signal Travel<i> (-1 hanging out … 1 pushed in);
  * stage parts r.part(..., stage=n): shown from upgrade stage n on. They do not darken the parts below them, because the
                game hides them on the lower stages;
  * preview     pose(turns, slides, scales), studio renders with the baked occlusion, dummy rider, collision probe;
  * clean mesh  every shape is drawn into a bmesh of its own, welded (WELD), freed of faces without area and turned the
                right way round before it joins its part; faces buried inside another closed body of the same part are
                dropped (cull_buried); every face remembers the line of the vehicle module that drew it (layer "src",
                read by fahrzeug_audit.py).

Names with a meaning in the game (Vehicles/VehicleBay.cs turns every transform whose name STARTS with one of these about its
local y, the rotation is overwritten each frame): "Schweber", "Schwebekissen", "Ring". Use them only for parts that may spin.
"Bein" is reserved for walking legs. "Federbein<N>_…" and "Federpunkt<N>" belong to the suspension (see above).
"""
import json
import math
import os
import re
import sys
from types import SimpleNamespace

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "roboter")))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "common")))

import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Quaternion, Vector  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

import mesh_audit  # noqa: E402
import mesh_clean  # noqa: E402
import robot_kit as R  # noqa: E402
from robot_kit import K, axis_frame, circle, hexc, rounded_path, rounded_rect, trs  # noqa: E402,F401
import r01_praezision as R01  # noqa: E402
from r01_praezision import bone_frame, outline, turned  # noqa: E402,F401

X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)

K.PALETTE.update({
    "petrol": (hexc("#1F9C9C"), K.PAINTED),
    "petrol_dark": (hexc("#16716F"), K.PAINTED),
    "aubergine": (hexc("#54427E"), K.PAINTED),
    "aubergine_dark": (hexc("#3A2E5A"), K.PAINTED),
    "thread": (hexc("#F2C879"), K.PAINTED),
    "visor": (hexc("#1C4654"), K.GLASS),
    "dial": (hexc("#10242C"), K.JOINT),
    "plate": (hexc("#F3EFE2"), K.PAINTED),
    "glow_red": (hexc("#FF5A3C"), K.CRYSTAL),
    "glow_mint": (hexc("#80F0C4"), K.CRYSTAL),
})


class Pen(R01.Pen):
    """Pen of the robots; shapes below 4.5 cm get no chamfer (44 triangles per box would go unseen)."""

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        if bevel and not self.lod:
            pts = [m @ Vector(v) for v in geo[0]]
            if max(max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3)) < 0.045:
                bevel = 0.0
        super().put(geo, m, color, bevel, angle, seg, lv)

    def band(self, c, axis, r_in, r_out, z0, z1, color, n=20, lv=None):
        """Raised band around a cylinder of radius r_in. Its two rims end BELOW that cylinder, on the line of the flanks:
        the facets of the cylinder sag, a rim exactly at r_in would hang in the air between them."""
        e = min(0.003, (z1 - z0) * 0.25)
        d = min(max(0.0015, r_in * 0.035), 2 * (r_out - r_in), r_in * 0.5)
        k = e * d / max(1e-9, r_out - r_in)
        self.lathe(c, axis, [(r_in - d, z0 - k), (r_out, z0 + e), (r_out, z1 - e), (r_in - d, z1 + k)], color, n, lv)

    def screw(self, pos, axis, r=0.007, color="iron"):
        """Screw head; its open foot reaches half a radius (3 mm at least) into what it sits on, along the same cone."""
        if self.lod == 0:
            d = max(0.003, r * 0.5)
            foot = r * (1 + 0.2 * (d - 0.001) / (r * 0.6 + 0.001))
            self.p.add(turned([(foot, -d), (r * 0.8, r * 0.6), (0, r * 0.6)], 6), axis_frame(self.at(pos), self.turn @ Vector(axis)), color)


# ------------------------------------------------------------------ curves
def monotone(keys):
    """Smooth interpolation without overshoot (PCHIP) through rows (t, a, b, ...); returns f(t) -> tuple."""
    keys = sorted(keys)
    ts = [k[0] for k in keys]
    cols = list(zip(*[k[1:] for k in keys]))
    h = [b - a for a, b in zip(ts, ts[1:])]

    def slopes(v):
        d = [(v[i + 1] - v[i]) / h[i] for i in range(len(h))]
        m = [d[0]]
        for i in range(1, len(d)):
            if d[i - 1] * d[i] <= 0:
                m.append(0.0)
            else:
                w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
                m.append((w1 + w2) / (w1 / d[i - 1] + w2 / d[i]))
        return m + [d[-1]]

    tangents = [slopes(c) for c in cols]

    def f(t):
        t = min(max(t, ts[0]), ts[-1])
        i = next(k for k in range(len(h)) if t <= ts[k + 1] + 1e-12)
        s = (t - ts[i]) / h[i]
        a, b, c, d = 2 * s ** 3 - 3 * s * s + 1, s ** 3 - 2 * s * s + s, -2 * s ** 3 + 3 * s * s, s ** 3 - s * s
        return tuple(a * v[i] + b * h[i] * m[i] + c * v[i + 1] + d * h[i] * m[i + 1] for v, m in zip(cols, tangents))
    return f


def smooth(points, steps):
    """Catmull-Rom through tuples of any length, `steps` pieces per span."""
    pts = [tuple(p) for p in points]
    ext = [tuple(2 * a - b for a, b in zip(pts[0], pts[1]))] + pts + [tuple(2 * a - b for a, b in zip(pts[-1], pts[-2]))]
    out = []
    for i in range(1, len(ext) - 2):
        p0, p1, p2, p3 = ext[i - 1:i + 3]
        for k in range(steps):
            t = k / steps
            out.append(tuple(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)
                             for a, b, c, d in zip(p0, p1, p2, p3)))
    return out + [pts[-1]]


# ------------------------------------------------------------------ clean shapes
# The work is done in Tools/Blender/common/mesh_clean.py; the names below stay for the modules.
WELD = mesh_clean.WELD
CULL = True                     # drop faces buried in another closed body of the same part
SRC = mesh_clean.Sources(re.compile(r"f\d\d_\w+\.py$"), skip=(R01.Pen,))      # number in the face layer "src" -> where it was drawn
_islands, _closed, _volume, _source = mesh_clean.islands, mesh_clean.closed, mesh_clean.volume, SRC.here


def Scratch(part):
    """`with Scratch(part):` whatever is drawn into part.bm inside lands in an empty bmesh, is tidied there and only then
    joins the part. One shape can so never weld itself to a neighbour, and bevels never see another shape."""
    return mesh_clean.Scratch(part, SRC)


# ------------------------------------------------------------------ raw faces
def add_faces(part, verts, faces, colors):
    """Closed mesh with one colour per face."""
    with Scratch(part) as bm:
        new = [bm.verts.new(K.B(v)) for v in verts]
        made = []
        for f, c in zip(faces, colors):
            try:
                face = bm.faces.new([new[i] for i in f])
            except ValueError:
                continue
            face.material_index = part._slot(c)
            face.smooth = True
            made.append(face)
        K.bmesh.ops.recalc_face_normals(bm, faces=made)


def add_open(part, verts, faces, color, sample, outward):
    """Open mesh with consistent winding; face `sample` has to look along `outward` (Unity space)."""
    a, b, c = (Vector(verts[i]) for i in faces[sample][:3])
    if (b - a).cross(c - a).dot(Vector(outward)) < 0:
        faces = [tuple(reversed(f)) for f in faces]
    with Scratch(part) as bm:
        new = [bm.verts.new(K.B(v)) for v in verts]
        slot = part._slot(color)
        for f in faces:                     # B() is a mirror: the winding turns round
            try:
                face = bm.faces.new([new[i] for i in reversed(f)])
            except ValueError:
                continue
            face.material_index = slot
            face.smooth = True


def cull_buried(part, margin):
    """Deletes the faces of part.bm that lie completely inside ONE other closed, opaque body of the same part, at least
    `margin` below its surface. The outside of every union of bodies stays whole, so nothing that can be seen changes.
    Glass and light do not hide anything. Returns the number of faces removed."""
    bm = part.bm
    bm.faces.ensure_lookup_table()
    clear = {i for i, c in enumerate(part.colors) if K.PALETTE[c][1] in (K.GLASS, K.CRYSTAL)}
    bodies = []
    for faces in _islands(bm):
        pts = [v.co for f in faces for v in f.verts]
        lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        hides = len(faces) >= 4 and _closed(faces) and not any(f.material_index in clear for f in faces)
        bodies.append(SimpleNamespace(faces=faces, lo=lo, hi=hi, hides=hides, tree=None, owner=None))

    def tree(b):
        """Triangles of a body; owner[i] = its face."""
        if b.tree is None:
            index, pts, tris, b.owner = {}, [], [], []
            for f in b.faces:
                ids = []
                for v in f.verts:
                    if v not in index:
                        index[v] = len(pts)
                        pts.append(v.co.copy())
                    ids.append(index[v])
                for i in range(1, len(ids) - 1):
                    tris.append((ids[0], ids[i], ids[i + 1]))
                    b.owner.append(f)
            b.tree = BVHTree.FromPolygons(pts, tris, all_triangles=True, epsilon=0.0)
        return b.tree

    rays = [Vector(d).normalized() for d in ((0.41, 0.83, 0.37), (-0.79, 0.23, 0.57), (0.31, -0.52, -0.79))]

    def inside(t, p):
        for d in rays:
            o, n = p, 0
            for _ in range(64):
                loc, _, _, _ = t.ray_cast(o, d)
                if loc is None:
                    break
                n += 1
                o = loc + d * margin * 0.05
            if n % 2 == 0:
                return False
        return True

    dead = set()
    for a in bodies:
        for s in bodies:
            if s is a or not s.hides or any(a.hi[i] < s.lo[i] + margin or a.lo[i] > s.hi[i] - margin for i in range(3)):
                continue
            cut = {a.owner[i] for i, _ in tree(a).overlap(tree(s))}
            for f in a.faces:
                if f in dead or f in cut:
                    continue
                pts = [v.co for v in f.verts]
                if any(p[i] < s.lo[i] + margin or p[i] > s.hi[i] - margin for p in pts for i in range(3)):
                    continue
                centre = f.calc_center_median()
                if any(s.tree.find_nearest(p)[3] < margin for p in pts + [centre]):
                    continue
                if inside(s.tree, centre):
                    dead.add(f)
    if dead:
        bmesh.ops.delete(bm, geom=list(dead), context='FACES')
        loose = [v for v in bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(bm, geom=loose, context='VERTS')
    return len(dead)


# ------------------------------------------------------------------ body surface
class Hull:
    """Surface along z. Keys: (z, top, waist, bottom, half width, exponent above, exponent below the waist[, x centre]).
    Angles: 0 = +x side, 90 = top, 180 = -x side, -90 = bottom. Exponent 2 = ellipse, 4 = rounded box."""

    def __init__(self, keys):
        self.f = monotone([tuple(k) + (0.0,) * (8 - len(k)) for k in keys])
        self.z0, self.z1 = min(k[0] for k in keys), max(k[0] for k in keys)

    def raw(self, z, a):
        top, waist, bottom, w, nt, nb, x0 = self.f(z)
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        n = nt if s >= 0 else nb
        r = (abs(c) ** n + abs(s) ** n) ** (-1.0 / n)
        return Vector((x0 + w * r * c, waist + (top - waist if s >= 0 else waist - bottom) * r * s, z))

    def tangents(self, z, a):
        e = 0.002
        z0, z1 = max(self.z0, z - e), min(self.z1, z + e)
        return (self.raw(z1, a) - self.raw(z0, a)).normalized(), (self.raw(z, a + 0.4) - self.raw(z, a - 0.4)).normalized()

    def normal(self, z, a):
        dz, da = self.tangents(z, a)
        return da.cross(dz).normalized()

    def at(self, z, a, off=0.0):
        return self.raw(z, a) + (self.normal(z, a) * off if off else Vector())

    def frame(self, z, a, off=0.0):
        """Local frame on the surface: u = forward, v = round the section (right side: up), w = outward."""
        n = self.normal(z, a)
        dz, _ = self.tangents(z, a)
        u = (dz - n * dz.dot(n)).normalized()
        v = u.cross(n)
        if v.dot(self.tangents(z, a)[1]) < 0:
            v = -v
        return bone_frame(self.at(z, a, off), u, v, n)

    def core(self, part, z0, z1, off, color, nz=20, na=28):
        """Closed body between two sections."""
        share = R.LEVELS[part.tool.lod][0]
        nz, na = max(3, int(nz * share)), max(8, int(na * share))
        verts, faces = [], []
        for i in range(nz + 1):
            z = z0 + (z1 - z0) * i / nz
            for k in range(na):
                p = self.at(z, 360.0 * k / na, off)
                verts.append((p.x, p.y, z))
        for i in range(nz):
            for k in range(na):
                j = (k + 1) % na
                faces.append((i * na + k, i * na + j, (i + 1) * na + j, (i + 1) * na + k))
        faces += [tuple(range(na))[::-1], tuple(range(nz * na, (nz + 1) * na))]
        part.add((verts, faces), None, color, keep=True)
        # the skins of this level seat their hidden rim in the body as it is really drawn (coarse levels sag a lot)
        part.tool.__dict__.setdefault("hull_cores", {}).setdefault((id(self), part.tool.lod), []).append(
            BVHTree.FromPolygons([Vector(v) for v in verts], faces, all_triangles=False, epsilon=0.0))

    def _seated(self, part, z, a, off, lift, flip):
        """Point of a skin's hidden rim: at `off` below the surface, deeper where the drawn body lies deeper than that."""
        p, n = self.at(z, a, off), self.normal(z, a)
        top = self.raw(z, a) + n * max(lift, 0.0)
        if flip:
            p, n, top = Vector((-p.x, p.y, p.z)), Vector((-n.x, n.y, n.z)), Vector((-top.x, top.y, top.z))
        trees = part.tool.__dict__.get("hull_cores", {}).get((id(self), part.tool.lod))
        if not trees:
            return p
        gap = max(0.002, part.tool.size * 0.0008)
        have = max(lift, 0.0) - off
        hits = [t.ray_cast(top, -n, have + max(12 * gap, have))[3] for t in trees]
        hits = [d for d in hits if d is not None]
        return p if not hits or have >= min(hits) + gap else top - n * (min(hits) + gap)

    def skin(self, part, z0, z1, a0, a1, color, lift=0.012, sink=0.006, corner=0.03, bevel=0.005, slant=(0.0, 0.0), res=0.045,
             mirror=True, lv=2):
        """Panel lying on the surface with rounded corners and edges. `slant` shifts the rear / front edge in z at the a1 side."""
        lod = part.tool.lod
        if lod > lv:
            return
        for flip in ((False, True) if mirror else (False,)):
            self._skin(part, z0, z1, a0, a1, color, lift, sink, corner, bevel, slant, res * (1.14, 2.4, 3.8)[lod], flip)

    def _skin(self, part, z0, z1, a0, a1, color, lift, sink, corner, bevel, slant, res, flip):
        lod = part.tool.lod
        zm = (z0 + z1) / 2 + (slant[0] + slant[1]) / 4
        steps = 40
        table = [0.0]
        for i in range(steps):
            table.append(table[-1] + (self.raw(zm, a0 + (a1 - a0) * (i + 1) / steps) - self.raw(zm, a0 + (a1 - a0) * i / steps)).length)
        length = table[-1]

        def angle(d):
            d = min(max(d, 0.0), length)
            i = max(0, min(steps - 1, next((k for k in range(steps) if table[k + 1] >= d), steps - 1)))
            return a0 + (a1 - a0) * (i + (d - table[i]) / max(1e-9, table[i + 1] - table[i])) / steps

        corner = min(corner, length * 0.45, (z1 - z0) * 0.45)
        turns = (3 if corner > 0.02 else 2, 1, 0)[lod]
        mid = max(1, int(math.ceil((length - 2 * corner) / res)))
        nz = max(1, int(math.ceil((z1 - z0) / res * 0.62)))             # the surface bends less along z

        def grid(inset, off, seat=False):
            rc = max(0.0, corner - inset)
            rows = []
            lo, hi = inset, length - inset
            if turns:
                rows += [(lo + rc * (1 - math.cos(math.radians(90 * k / turns))), rc * (1 - math.sin(math.radians(90 * k / turns)))) for k in range(turns)]
            rows += [(lo + (rc if turns else 0) + (hi - lo - (2 * rc if turns else 0)) * k / mid, 0.0) for k in range(mid + 1)]
            if turns:
                rows += [(hi - rc * (1 - math.cos(math.radians(90 * k / turns))), rc * (1 - math.sin(math.radians(90 * k / turns)))) for k in reversed(range(turns))]
            out = []
            for d, cut in rows:
                a, s = angle(d), d / length
                lo_z, hi_z = z0 + slant[0] * s + inset + cut, z1 + slant[1] * s - inset - cut
                for i in range(nz + 1):
                    if seat:
                        out.append(self._seated(part, lo_z + (hi_z - lo_z) * i / nz, a, off, lift, flip))
                        continue
                    p = self.at(lo_z + (hi_z - lo_z) * i / nz, a, off)
                    out.append(Vector((-p.x, p.y, p.z)) if flip else p)
            return out, len(rows)

        b = min(bevel, lift * 0.8) if lod == 0 else 0.0
        top, nr = grid(b, lift)
        w = nz + 1
        faces = [(r * w + i, r * w + i + 1, (r + 1) * w + i + 1, (r + 1) * w + i) for r in range(nr - 1) for i in range(nz)]
        loop = list(range(w)) + [r * w + nz for r in range(1, nr)] + [(nr - 1) * w + i for i in reversed(range(nz))] + [r * w for r in reversed(range(1, nr - 1))]
        verts = list(top)
        last = loop
        edge = ((b * 0.3, lift - b * 0.3), (0.0, lift - b)) if b > 0.0035 and corner >= 0.03 else ((0.0, lift - b),) if b else ()
        for inset, off in edge + ((0.0, -sink),):
            ring, _ = grid(inset, off, off < 0)
            base = len(verts)
            verts += [ring[i] for i in loop]
            cur = list(range(base, base + len(loop)))
            n = len(loop)
            faces += [(last[(i + 1) % n], last[i], cur[i], cur[(i + 1) % n]) for i in range(n)]
            last = cur
        mid_face = ((nr - 1) // 2) * nz + nz // 2
        out = self.normal(zm, angle(length / 2))
        add_open(part, verts, faces, color, mid_face, Vector((-out.x, out.y, out.z)) if flip else out)


# ------------------------------------------------------------------ shapes
def both(poly):
    """The profile and its mirror image as (sign, points)."""
    return [(1, poly), (-1, [(-p[0],) + tuple(p[1:]) for p in poly])]


def limb(part, points, color, steps=3, n=2, r=0.35, up=Y, lv=2, bevel=0.0):
    """Bent girder: points (x, y, z, width across, height), smooth between them, rounded-rectangle section."""
    lod = part.tool.lod
    if lod > lv:
        return
    path = smooth(points, (steps, 2, 1)[lod])
    verts, faces, rings = [], [], []
    for i, p in enumerate(path):
        q = [Vector(a[:3]) for a in (path[max(0, i - 1)], path[min(len(path) - 1, i + 1)])]
        t = (q[1] - q[0]).normalized()
        side = t.cross(Vector(up)).normalized()
        top = side.cross(t)
        sec = rounded_rect(p[3], p[4], min(p[3], p[4]) * r, (n, 1, 0)[lod]) if lod < 2 else \
            [(p[3] / 2, p[4] / 2), (-p[3] / 2, p[4] / 2), (-p[3] / 2, -p[4] / 2), (p[3] / 2, -p[4] / 2)]
        rings.append([len(verts) + k for k in range(len(sec))])
        verts += [tuple(Vector(p[:3]) + side * u + top * v) for u, v in sec]
    m = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        faces += [(a[k], a[(k + 1) % m], b[(k + 1) % m], b[k]) for k in range(m)]
    faces += [tuple(reversed(rings[0])), tuple(rings[-1])]
    part.add((verts, faces), None, color, bevel if lod == 0 else 0.0, 50.0, 1, keep=True)


def shell(part, centre, axis, profile, n=40, lv=2):
    """Closed turned ring; profile rows (radius, height along the axis, colour of the stretch to the next row)."""
    if part.tool.lod > lv:
        return
    n = max(10, part._n(n))
    if part.tool.lod == 2 and len(profile) > 8:
        profile = profile[::2]
    m = axis_frame(centre, axis)
    verts = [tuple(m @ Vector((r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n), h))) for r, h, _ in profile for k in range(n)]
    faces, colors = [], []
    for i in range(len(profile)):
        j = (i + 1) % len(profile)
        for k in range(n):
            l = (k + 1) % n
            faces.append((i * n + k, i * n + l, j * n + l, j * n + k))
            colors.append(profile[i][2])
    add_faces(part, verts, faces, colors)


def sector(part, centre, axis, profile, a0, a1, color, n=4, lv=1, bevel=0.0):
    """Slice of a turned ring between two angles (degrees; axis y: 0 = +z, 90 = +x; axis z: 0 = +x, 90 = +y)."""
    if part.tool.lod > lv:
        return
    n = max(1, int(round(n * (1.0, 0.5, 0.34)[part.tool.lod])))
    m = axis_frame(centre, axis)
    c = len(profile)
    verts, faces = [], []
    for i in range(n + 1):
        a = math.radians(a0 + (a1 - a0) * i / n)
        verts += [tuple(m @ Vector((r * math.cos(a), r * math.sin(a), h))) for r, h in profile]
    for i in range(n):
        faces += [(i * c + k, i * c + (k + 1) % c, (i + 1) * c + (k + 1) % c, (i + 1) * c + k) for k in range(c)]
    faces += [tuple(range(c))[::-1], tuple(range(n * c, (n + 1) * c))]
    part.add((verts, faces), None, color, bevel if part.tool.lod == 0 else 0.0, 50.0, 1, keep=True)


def fan(part, centre, axis, r0, r1, count, chord, pitch, color, tip=None, sweep=0.0, thick=0.10, phase=0.0, lv=2, fine=True):
    """Twisted blades. chord and pitch (degrees) are (root, tip); `tip` colours the outer fifth."""
    lod = part.tool.lod
    if lod > lv:
        return
    m = axis_frame(centre, axis)
    stations = ((0.0, 0.28, 0.55, 0.79, 0.80, 1.0) if fine else (0.0, 0.5, 1.0), (0.0, 0.5, 1.0) if fine else (0.0, 1.0), (0.0, 1.0))[lod]
    sec = [(-0.5, 0.0), (-0.18, 0.5), (0.22, 0.42), (0.5, 0.0), (0.1, -0.35)] if lod == 0 and fine else [(-0.5, 0.0), (0.0, 0.5), (0.5, 0.0), (0.0, -0.4)]
    for b in range(count):
        verts, faces, colors = [], [], []
        for s in stations:
            rad = r0 + (r1 - r0) * s
            c = chord[0] + (chord[1] - chord[0]) * s
            pit = math.radians(pitch[0] + (pitch[1] - pitch[0]) * s)
            mid = 2 * math.pi * b / count + math.radians(phase + sweep * s * s)
            for u, v in sec:
                along, h = c * (u * math.cos(pit) - v * thick * math.sin(pit)), c * (u * math.sin(pit) + v * thick * math.cos(pit))
                a = mid + along / rad
                verts.append(tuple(m @ Vector((rad * math.cos(a), rad * math.sin(a), h))))
        q = len(sec)
        for i in range(len(stations) - 1):
            for k in range(q):
                faces.append((i * q + k, i * q + (k + 1) % q, (i + 1) * q + (k + 1) % q, (i + 1) * q + k))
                colors.append(tip if tip and stations[i] >= 0.8 else color)
        faces += [tuple(range(q))[::-1], tuple(range((len(stations) - 1) * q, len(stations) * q))]
        add_faces(part, verts, faces, colors + [color, tip or color])


def helix(part, a, b, radius, wire, turns, color, n=12, lv=1):
    """Coil spring from a to b."""
    if part.tool.lod > lv:
        return
    m = axis_frame(a, Vector(b) - Vector(a))
    h = (Vector(b) - Vector(a)).length
    count = int(turns * (n if part.tool.lod == 0 else 5))
    pts = [tuple(m @ Vector((radius * math.cos(2 * math.pi * turns * i / count), radius * math.sin(2 * math.pi * turns * i / count), h * i / count))) for i in range(count + 1)]
    part.add(K.geo_sweep(pts, circle(wire, 3 if part.tool.lod else 5 if wire > 0.003 else 4)), None, color, keep=True)


def patch(part, fn, nu, nv, thick, color, lv=2):
    """Curved plate: fn(u, v) -> (point, normal), u and v from 0 to 1; closed body of the given thickness."""
    lod = part.tool.lod
    if lod > lv:
        return
    nu, nv = max(1, int(round(nu * (1, 0.5, 0.25)[lod]))), max(1, int(round(nv * (1, 0.5, 0.25)[lod])))
    w = nu + 1
    front, back = [], []
    for j in range(nv + 1):
        for i in range(w):
            p, n = fn(i / nu, j / nv)
            p, n = Vector(p), Vector(n).normalized()
            front.append(tuple(p + n * thick / 2))
            back.append(tuple(p - n * thick / 2))
    o = len(front)
    faces = []
    for j in range(nv):
        for i in range(nu):
            q = (j * w + i, j * w + i + 1, (j + 1) * w + i + 1, (j + 1) * w + i)
            faces += [q, tuple(o + k for k in reversed(q))]
    loop = list(range(w)) + [r * w + nu for r in range(1, nv + 1)] + [nv * w + i for i in reversed(range(nu))] + [r * w for r in reversed(range(1, nv))]
    n = len(loop)
    faces += [(loop[(i + 1) % n], loop[i], o + loop[i], o + loop[(i + 1) % n]) for i in range(n)]
    part.add((front + back, faces), None, color, keep=True)


def ball(part, centre, r, color, n=16, squash=(1, 1, 1), lv=1):
    if part.tool.lod > lv:
        return
    steps = (8, 5, 4)[part.tool.lod]
    prof = [(r * math.sin(math.pi * i / steps), -r * math.cos(math.pi * i / steps)) for i in range(steps + 1)]
    prof[0], prof[-1] = (0, -r), (0, r)
    part.add(turned(prof, part._n(n)), Matrix.Translation(Vector(centre)) @ Matrix.Diagonal((*squash, 1)), color, keep=True)


# ------------------------------------------------------------------ the vehicle
class VehiclePart(R.RobotPart):
    culled = 0

    def __init__(self, tool, name, pivot=(0, 0, 0), parent=None):
        super().__init__(tool, name, pivot, parent)
        self.bm.faces.layers.int.new("src")

    def _n(self, n):
        return super()._n(n) if self.tool.lod else n if n < 14 else max(12, int(round(n * 0.64 / 2)) * 2)

    def add(self, geo, matrix, color, bevel=0.0, angle=45.0, segments=2, keep=False):
        with Scratch(self):
            super().add(geo, matrix, color, bevel, angle, segments, keep)
        return self

    def finish(self):
        if CULL:
            self.culled = cull_buried(self, max(2e-4, self.tool.size * 2e-5))
        return super().finish()


class Vehicle(R.Robot):
    def __init__(self, mod):
        super().__init__(mod.NAME, "", mod.DESCRIPTION, mod.SIZE, getattr(mod, "AO_REACH", None))
        self.folder = mod.CATEGORY
        self.stages, self.motions = {}, {}
        self.struts, self.stations = {}, {}
        self.bake = True                      # False: no occlusion bake (quick audit runs, never for an export)

    def part(self, name, pivot=(0, 0, 0), parent=None, stage=0):
        if isinstance(parent, str):
            parent = next(q for q in self.parts if q.name == parent)
        p = VehiclePart(self, name, tuple(pivot), parent)
        self.parts.append(p)
        if stage or p.parent and p.parent.name in self.stages:
            self.stages[name] = stage or self.stages[p.parent.name]
        return p

    def motion(self, name, kind, axis, lo, hi, hint, drive=(), unit=None):
        """kind: turn | spin | slide | scale; axis = local axis (Unity, = the parent's frame, all rest rotations are identity);
        range away from the rest pose (0, scale: 1). `drive` = rows for the game's movement table (Art/PartMotion.cs):
        (move, amount, signal), move = Spin | Turn | Slide | Sway | Bob | Swell, several rows of one part add up."""
        axis = Vector(axis).normalized()
        self.motions[name] = {"kind": kind, "axis": [round(c, 4) + 0.0 for c in axis], "rest": 1 if kind == "scale" else 0,
                              "min": lo, "max": hi, "unit": unit or {"turn": "deg", "spin": "deg/s", "slide": "m", "scale": "factor"}[kind],
                              "hint": hint, "drive": [{"move": d[0], "amount": d[1], "signal": d[2]} for d in drive]}

    # -- suspension
    def strut(self, n, body, mover, a, b, stroke, seats=(0.0, 0.0), spring=True):
        """Declares strut n between joint `a` on `body` and joint `b` on `mover` (Unity model space, rest pose) and
        returns its parts (cylinder, rod, spring or None). Draw the cylinder from `a` towards `b`, the rod from `b`
        towards `a` and the spring between the seats; nothing else may hang on these parts.
        stroke = (in, out): metres the joints come closer / move apart at most. seats = distance of the spring's two
        ends from a and from b; the game scales the spring along the strut so that it always spans them."""
        name = lambda k: self.find(k) if isinstance(k, str) else k
        body, mover = name(body), name(mover)
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        cyl = self.part(f"Federbein{n}_Zylinder", a, body)
        rod = self.part(f"Federbein{n}_Stange", b, mover)
        coil = self.part(f"Federbein{n}_Spirale", a + d * seats[0], cyl) if spring else None
        if spring:
            self.anchor(f"Federbein{n}_Sitz", b - d * seats[1], rod)
        self.struts[n] = {"body": body.name, "mover": mover.name, "a": [round(c, 4) for c in a], "b": [round(c, 4) for c in b],
                          "in": stroke[0], "out": stroke[1], "seats": list(seats), "spring": bool(spring)}
        return cyl, rod, coil

    def station(self, i, point, travel, parent="Rumpf", hint=""):
        """Where running gear i meets the ground at rest (Unity model space): anchor "Federpunkt<i>" for the game, which
        probes the ground there. travel = (in, out) metres; the signal Travel<i> runs from -1 (out) to 1 (in) of the larger."""
        self.anchor(f"Federpunkt{i}", point, parent)
        self.stations[i] = {"at": [round(c, 4) for c in point], "in": travel[0], "out": travel[1], "signal": f"Travel{i}", "hint": hint}

    def find(self, name):
        return next(q for q in self.parts if q.name == name)

    def aim(self):
        """Posed struts: both halves look at each other, the spring spans its seats (what Vehicles/StrutPairs.cs does)."""
        bpy.context.view_layer.update()
        for n, s in self.struts.items():
            try:
                cyl, rod = self.obj(f"Federbein{n}_Zylinder"), self.obj(f"Federbein{n}_Stange")
            except KeyError:
                continue
            a, b = K.B(s["a"]), K.B(s["b"])
            rest = (b - a).length
            d0 = (b - a).normalized()
            d = rod.matrix_world.translation - cyl.matrix_world.translation
            length = d.length
            d.normalize()
            for o in (cyl, rod):
                turn = o.parent.matrix_world.to_quaternion() if o.parent else Quaternion()
                o.rotation_quaternion = d0.rotation_difference(turn.inverted() @ d)
            if s["spring"]:
                coil = self.obj(f"Federbein{n}_Spirale")
                span = rest - s["seats"][0] - s["seats"][1]
                f = (length - s["seats"][0] - s["seats"][1]) / span
                squeeze = Matrix.Identity(3) + (f - 1) * Matrix([[d0[i] * d0[k] for k in range(3)] for i in range(3)])
                c = coil.location.copy()
                coil.matrix_parent_inverse = Matrix.Translation(c) @ squeeze.to_4x4() @ Matrix.Translation(-c)
        bpy.context.view_layer.update()

    # -- materials: the preview shows the baked occlusion like Field Finish does
    def material(self, color):
        fresh = color not in self._materials
        mat = super().material(color)
        if fresh:
            nt = mat.node_tree
            bsdf = nt.nodes.get("Principled BSDF")
            attr = nt.nodes.new("ShaderNodeVertexColor")
            attr.layer_name = "Col"
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = 'RGBA'
            base = bsdf.inputs["Base Color"].default_value
            lit = color.startswith("glow_")
            mix.inputs[6].default_value = tuple(base) if lit else (base[0] * 0.30, base[1] * 0.28, base[2] * 0.36, 1)
            mix.inputs[7].default_value = tuple(base)
            nt.links.new(attr.outputs["Alpha"], mix.inputs[0])
            nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
        return mat

    # -- levels of detail; stage parts are darkened by the vehicle but do not darken it
    def build_levels(self, build):
        plain = K.bake_surface

        def bake(tool, reach):
            if not self.bake:
                return
            plain(tool, reach)
            base = [p for p in tool.parts if p.name not in self.stages]
            if len(base) < len(tool.parts):
                for p in base:
                    me = p.obj.data
                    me.uv_layers.remove(me.uv_layers["Surface"])
                plain(SimpleNamespace(parts=base), reach)
        K.bake_surface = bake
        try:
            return super().build_levels(build)
        finally:
            K.bake_surface = plain

    # -- preview
    def pose(self, turns=None, slides=None, scales=None):
        super().pose(turns or {})
        for p in self.parts:
            p.obj.location = K.B(p.pivot) - K.B(p.parent.pivot if p.parent else (0, 0, 0))
            p.obj.scale = (1, 1, 1)
        for name, d in (slides or {}).items():
            self.obj(name).location = self.obj(name).location + K.B(d)
        for name, s in (scales or {}).items():
            self.obj(name).scale = K.B(s)
        for n, s in self.struts.items():
            if s["spring"]:
                self.obj(f"Federbein{n}_Spirale").matrix_parent_inverse = Matrix.Identity(4)
        if self.struts and (turns or slides or scales):
            self.aim()
        bpy.context.view_layer.update()

    def show_stage(self, stage, level=0):
        """Preview: shows what the vehicle wears on an upgrade stage."""
        self.show_level(level)
        for o in self.collection.objects:
            if self.stages.get(o.name.split("__L")[0], 0) > stage:
                o.hide_render = True

    def tree(self, name, posed=True):
        p = next(p for p in self.parts if p.name == name)
        me = p.obj.data
        return BVHTree.FromPolygons([p.obj.matrix_world @ v.co for v in me.vertices], [tuple(f.vertices) for f in me.polygons])

    def hits(self, name, others):
        """{other part: number of touching face pairs} in the current pose."""
        t = self.tree(name)
        return {o: len(t.overlap(self.tree(o))) for o in others}

    # -- output
    def write(self, module, out, extra=None):
        """<out>/<Name>.fbx, <out>/blend/<Name>.blend, <out>/manifest/<Name>.json."""
        old = R.HERE, R.MODELS
        R.HERE = R.MODELS = os.path.abspath(out)
        os.makedirs(R.MODELS, exist_ok=True)
        try:
            self.pose()
            fbx = super().write(module)
        finally:
            R.HERE, R.MODELS = old
        path = os.path.join(os.path.abspath(out), "manifest", self.name + ".json")
        with open(path, encoding="utf-8") as fh:
            entry = json.load(fh)
        entry["fbx"] = f"Assets/_Game/Art/Models/{self.folder}/{self.name}.fbx"
        for name, part in entry["parts"].items():
            if name in self.stages:
                part["stage"] = self.stages[name]
            if name in self.motions:
                part["motion"] = self.motions[name]
        entry["moving"] = [{"name": n, "parent": entry["parts"][n]["parent"], "pivot": entry["parts"][n]["pivot"], **m} for n, m in self.motions.items()]
        entry["struts"] = [{"n": n, **s} for n, s in sorted(self.struts.items())]
        entry["stations"] = [{"n": n, **s} for n, s in sorted(self.stations.items())]
        entry["stages"] = {str(s): sorted(n for n, k in self.stages.items() if k == s) for s in sorted(set(self.stages.values()))}
        entry.update(extra or {})
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(entry, fh, indent=1, ensure_ascii=False)
            fh.write("\n")
        return fbx


def check(r, mod):
    """Contract violations (empty = fine)."""
    bad = []
    names = [p.name for p in r.parts]
    if len(set(names)) < len(names):
        bad.append("a part name is used twice")
    for n in ("Rumpf",) + tuple(mod.PARTS):
        if n not in names:
            bad.append(f"part {n} missing")
    anchors = {n for n, _, _ in r.anchors}
    for n in mod.ANCHORS:
        if n not in anchors:
            bad.append(f"anchor {n} missing")
    spun = ("Schweber", "Schwebekissen", "Ring")
    for n in names:
        if n.startswith(spun) and r.motions.get(n, {}).get("axis") != [0, 1, 0]:
            bad.append(f"{n}: the game turns this name about y")
        if n.startswith("Bein"):
            bad.append(f"{n}: name reserved for walking legs")
    for n in r.motions:
        if n not in names:
            bad.append(f"motion of unknown part {n}")
    bad += strut_problems(r, names)
    size, want = r.size_of(), mod.OLD_SIZE
    for i, axis in enumerate("xyz"):
        if want and abs(size[i] - want[i]) > want[i] * 0.101:
            bad.append(f"size {axis} {size[i]:.3f} m, the old model has {want[i]} m")
    if getattr(mod, "BUDGET", None):
        bad += mesh_audit.budget_problems(r.level_triangles(), mod.BUDGET)
    return bad


def strut_problems(r, names):
    """Contract of the suspension: numbered without a gap, each strut long enough for its stroke, nothing rides on it."""
    bad = []
    for what, have in (("Federbein", r.struts), ("Federpunkt", r.stations)):
        if sorted(have) != list(range(len(have))):
            bad.append(f"{what}: numbered {sorted(have)}, the game counts from 0 without a gap")
    if len(r.stations) > 12:
        bad.append(f"{len(r.stations)} stations, the game has the signals Travel0 … Travel11")
    owners = {p.name: p.parent.name if p.parent else None for p in r.parts}
    for n, s in r.struts.items():
        own = (f"Federbein{n}_Zylinder", f"Federbein{n}_Stange", f"Federbein{n}_Spirale")
        rest = (Vector(s["b"]) - Vector(s["a"])).length
        if s["in"] < 0 or s["out"] < 0 or rest - s["in"] < 0.35 * rest:
            bad.append(f"Federbein{n}: {rest:.3f} m long, stroke in {s['in']} / out {s['out']} m does not fit")
        if s["spring"] and rest - s["in"] - s["seats"][0] - s["seats"][1] < 0.25 * (rest - s["seats"][0] - s["seats"][1]):
            bad.append(f"Federbein{n}: the spring is squeezed below a quarter of its length")
        for child, parent in owners.items():
            if parent in own and child not in own:
                bad.append(f"{child} hangs on {parent}: the game turns that part every frame")
        if s["mover"] == s["body"]:
            bad.append(f"Federbein{n}: both ends on {s['body']}, the strut would never work")
    for n in names:
        if n.startswith("Federbein") and not re.match(r"^Federbein\d+_(Zylinder|Stange|Spirale)$", n):
            bad.append(f"{n}: name reserved for the suspension (r.strut)")
    return bad


def federbein(r, n, body, mover, a, b, stroke, bore, style="feder", colors=None, turns=None, eye=None):
    """Standard strut n from joint a (on `body`) to joint b (on `mover`): r.strut plus its shapes.
    bore = radius of the cylinder. style:
      feder      coil-over: dark cylinder, chrome rod, spring in a signal colour between two seats (human technology)
      hydraulik  thick cylinder with gland, chrome rod, no spring (heavy machines)
      balg       bellows between two collars; the bellows are the spring part and fold as the strut closes (alien)
      kristall   faceted sleeve and glowing crystal rod, no spring (alien)
    colors = (cylinder, rod, spring, joint) overrides the style's palette names; eye = joint axis (default: sideways x).
    Level 1 keeps cylinder and rod as plain bars, level 2 draws nothing."""
    palette = {"feder": ("graphite_dark", "chrome", "safety", "graphite"), "hydraulik": ("graphite", "chrome", None, "graphite_dark"),
               "balg": ("aubergine_dark", "aubergine", "aubergine", "thread"), "kristall": ("aubergine_dark", "glow_mint", None, "thread")}[style]
    c_cyl, c_rod, c_coil, c_eye = colors or palette
    a, b = Vector(a), Vector(b)
    rest = (b - a).length
    d = (b - a) / rest
    lod = r.lod
    head = bore * (1.15 if style != "balg" else 0.5)            # joint eye at either end
    gap = max(0.0015, r.size * 0.00025)
    spring = style in ("feder", "balg")
    seats = (head + bore * 0.9, head + bore * 0.6) if style == "feder" else (head, head) if style == "balg" else (0.0, 0.0)
    cyl, rod, coil = r.strut(n, body, mover, a, b, stroke, seats, spring)
    if lod > 1:
        return cyl, rod, coil
    short = rest - stroke[0]                                    # shortest length the strut ever has
    if short * 2 - head * 2 < rest + stroke[1] + bore:
        raise ValueError(f"Federbein{n}: {rest:.3f} m is too short for the stroke {stroke} with bore {bore}")
    axis = Vector(eye or X).normalized()
    sides = (14 if bore > 0.03 else 10) if lod == 0 else 6
    facets = 6 if style == "kristall" else sides
    if style == "balg":
        collar = bore * 1.25
        cyl.tube(a, a + d * head, collar, c_cyl, sides, bevel=0)
        rod.tube(b, b - d * head, collar, c_cyl, sides, bevel=0)
        folds = turns or max(3, int(round((rest - 2 * head) / (bore * 0.9))))
        span = rest - 2 * head - 2 * gap
        if lod == 0:
            profile = [(0.0, gap)]
            for k in range(folds * 2 + 1):
                profile.append((bore * (1.0 if k % 2 else 0.62), gap + span * k / (folds * 2)))
            coil.lathe(axis_frame(a + d * head, d), profile + [(0.0, gap + span)], c_coil, sides)
        else:
            coil.tube(a + d * (head + gap), b - d * (head + gap), bore * 0.8, c_coil, sides, bevel=0)
        return cyl, rod, coil
    # joint eyes: a short drum across the strut at either end
    if lod == 0:
        for part, p in ((cyl, a), (rod, b)):
            part.tube(Vector(p) - axis * bore * 0.75, Vector(p) + axis * bore * 0.75, head * 0.85, c_eye, sides, bevel=0)
    body_len = short - head * (1.0 if style != "feder" else 1.6)
    cyl.tube(a + d * head * 0.4, a + d * body_len, bore * (1.0 if style != "hydraulik" else 1.12), c_cyl, facets, bevel=0)
    if style == "hydraulik" and lod == 0:
        cyl.tube(a + d * (body_len - bore * 0.5), a + d * (body_len + bore * 0.12), bore * 1.3, c_eye, sides, bevel=0)
    rod_r = bore * (0.42 if style != "kristall" else 0.55)
    rod.tube(b - d * head * 0.4, b - d * (short - head), rod_r, c_rod, facets if style == "kristall" else max(6, sides - 4), bevel=0)
    if style == "feder":
        seat_r, wire = bore * 1.7, bore * 0.2
        if lod == 0:
            cyl.tube(a + d * (seats[0] - bore * 0.22), a + d * (seats[0] - gap), seat_r, c_eye, sides, bevel=0)
            rod.tube(b - d * (seats[1] - bore * 0.22), b - d * (seats[1] - gap), seat_r, c_eye, sides, bevel=0)
            span = rest - seats[0] - seats[1]
            count = turns or max(4, min(9, int(round(span / (wire * 5.0)))))
            helix(coil, a + d * seats[0], a + d * (seats[0] + span), bore * 1.42, wire, count, c_coil, 10, lv=0)
        else:
            cyl.tube(a + d * seats[0], a + d * (body_len - bore * 0.4), bore * 1.45, c_coil, sides, bevel=0)
    return cyl, rod, coil


def _size_of(self, skip=("Antenne",)):
    lo, hi = [1e9] * 3, [-1e9] * 3
    for p in self.parts:
        if p.name.startswith(skip):
            continue
        for v in p.obj.data.vertices:
            w = p.obj.matrix_world @ v.co
            for i, c in enumerate((w.x, w.z, w.y)):
                lo[i], hi[i] = min(lo[i], c), max(hi[i], c)
    self.extent = lo, hi
    return [hi[i] - lo[i] for i in range(3)]


Vehicle.size_of = _size_of


# ------------------------------------------------------------------ studio
# EEVEE needs a GPU context, which a headless Blender on macOS does not get (it ends in the Metal driver); there the
# previews come from Cycles on the CPU. PH_RENDER_ENGINE = BLENDER_EEVEE | CYCLES overrides the choice.
ENGINE = os.environ.get("PH_RENDER_ENGINE") or ("CYCLES" if sys.platform == "darwin" else "BLENDER_EEVEE")
CYCLES_SAMPLES = int(os.environ.get("PH_RENDER_SAMPLES", "24"))


def studio(scene, ground=True):
    """Bright outdoor light as in the game, light backdrop, matt floor."""
    K.setup_lighting(scene)
    nodes = scene.world.node_tree.nodes
    nodes["Background"].inputs[0].default_value = (0.20, 0.23, 0.40, 1)
    nodes["Ambient"].inputs[0].default_value = (0.34, 0.37, 0.46, 1)
    bpy.data.objects["Key"].data.energy = 3.4
    bpy.data.objects["Key"].data.angle = math.radians(6)
    bpy.data.objects["Fill"].data.energy = 0.7
    if ground and not bpy.data.objects.get("Boden"):
        me = bpy.data.meshes.new("Boden")
        me.from_pydata([(140 * math.cos(math.radians(a * 6)), 140 * math.sin(math.radians(a * 6)), 0) for a in range(60)], [], [tuple(range(60))])
        mat = bpy.data.materials.new("Boden")
        mat.use_nodes = True
        b = mat.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (0.085, 0.095, 0.15, 1)
        b.inputs["Roughness"].default_value = 0.95
        me.materials.append(mat)
        scene.collection.objects.link(bpy.data.objects.new("Boden", me))
    scene.view_settings.view_transform = 'Standard'


def shoot(r, path, eye=None, target=None, yaw=0.0, pitch=0.0, distance=4.0, fov=32.0, size=(1280, 720)):
    """One picture. Either eye + target or target + camera Euler(pitch, yaw) + distance (Unity space)."""
    scene = r.scene
    studio(scene)
    target = Vector(target)
    eye = Vector(eye) if eye is not None else target - K.unity_forward(yaw, pitch) * distance
    data = bpy.data.cameras.new("Kamera")
    data.sensor_fit = 'VERTICAL'
    data.angle_y = math.radians(fov)
    data.clip_start = 0.02
    data.clip_end = 600
    cam = bpy.data.objects.new("Kamera", data)
    scene.collection.objects.link(cam)
    cam.location = K.B(eye)
    cam.rotation_euler = (K.B(target) - K.B(eye)).to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam
    s = scene.render
    s.engine = ENGINE
    if ENGINE == 'CYCLES':
        scene.cycles.device = 'CPU'
        scene.cycles.samples = CYCLES_SAMPLES
        scene.cycles.use_denoising = True
        scene.cycles.max_bounces = 3
    else:
        scene.eevee.taa_render_samples = 48
    s.resolution_x, s.resolution_y = size
    s.image_settings.file_format = 'PNG'
    os.makedirs(os.path.dirname(path), exist_ok=True)
    s.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
    return path


def dummy(r, joints, name="Puppe"):
    """Simple figure for seat checks: joints {name: (x, y, z)} of the right side plus hip, chest, head; returns its objects."""
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.75, 0.48, 0.16, 1)
    made = []

    def capsule(a, b, ra, rb):
        a, b = Vector(a), Vector(b)
        h = (b - a).length
        prof = [(0, -ra)] + [(ra * math.sin(math.radians(t)), -ra * math.cos(math.radians(t))) for t in (30, 60, 90)] + \
               [(rb * math.cos(math.radians(t)), h + rb * math.sin(math.radians(t))) for t in (0, 30, 60)] + [(0, h + rb)]
        v, f = turned(prof, 16)
        m = axis_frame(a, b - a if h > 1e-4 else Y)
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(K.B(m @ Vector(p))) for p in v], [], f)
        me.materials.append(mat)
        for q in me.polygons:
            q.use_smooth = True
        o = bpy.data.objects.new(name, me)
        r.scene.collection.objects.link(o)
        made.append(o)

    j = joints
    capsule(j["hip"], j["chest"], 0.13, 0.15)
    capsule(j["chest"], j["head"], 0.06, 0.06)
    capsule(j["head"], Vector(j["head"]) + Vector((0, 0.06, 0.01)), 0.10, 0.10)
    for s in (-1, 1):
        def q(n):
            return (j[n][0] * s, j[n][1], j[n][2])
        capsule(q("thigh"), q("knee"), 0.075, 0.058)
        capsule(q("knee"), q("ankle"), 0.055, 0.042)
        capsule(q("ankle"), q("toe"), 0.045, 0.035)
        capsule(q("shoulder"), q("elbow"), 0.052, 0.042)
        capsule(q("elbow"), q("hand"), 0.040, 0.036)
    return made
