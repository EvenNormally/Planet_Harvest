"""Planet Harvest · character kit (Blender 5.x, headless), on top of Tools/Blender/werkzeuge/werkzeug_kit.py.

Builds the four playable miners (reference Docs/Art/Referenzen/Referenz_Charaktere.png) as ONE skinned mesh per level of
detail on a shared humanoid skeleton:

  * every coordinate in the build scripts is UNITY space (metres, x right, y up, z forward = the way the miner looks);
    B() of the tool kit mirrors it into Blender and Unity's importer (bakeAxisConversion) mirrors it back;
  * feet on y = 0, the game puts the model 1.1 m below the player's capsule centre;
  * suit shells are rigid to one bone; under each joint runs a dark sleeve blended between both bones with a ball
    inside, so a bent joint never opens a gap;
  * colours are vertex colours ("Col", sRGB, alpha = baked AO) with the Field Finish class in the UV set "Surface";
  * material slots (= draws): PH_finish (the whole suit), PH_glow_lamp (lamps), PH_visor (black visor with the pixel
    face, UV0 = visor coordinates), PH_pack (ore lumps and fill gauge, UV0 = lump / segment code), PH_glass (pack windows);
  * look: broad flat facets with narrow soft edges (Mesher, shade_mesh); visor and glass are smooth.

Bone contract (Assets/_Game/Characters/CharacterRig.cs looks these names up):
  Root > Hips > Spine > Chest > Neck > Head > HelmetSocket
                        Chest > Shoulder_L|R > UpperArm_L|R > LowerArm_L|R > Hand_L|R (> ToolSocket on the right)
                        Chest > BackpackSocket
         Hips > UpperLeg_L|R > LowerLeg_L|R > Foot_L|R > Toe_L|R
  ToolSocket: origin = centre of the right fist; in the "Hold" pose its frame is the model frame (x right, y up,
  z forward), so a tool model (grip at its origin, +z working direction) hangs below it without any offset.
"""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "werkzeuge")))

import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Matrix, Quaternion, Vector  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

import werkzeug_kit as K  # noqa: E402
from werkzeug_kit import B, srgb_to_linear  # noqa: E402

PROJECT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
MODEL_DIR = os.path.join(PROJECT, "Assets", "_Game", "Art", "Models", "Characters")
FPS = 24

# Field Finish classes (uv1.x = class + 1)
MATTE, LAYERED, PAINTED, JOINT, METAL, GLASS, CRYSTAL = range(7)


def hexc(h):
    return tuple(int(h[i:i + 2], 16) / 255 for i in (1, 3, 5))


# Shared crew colours (sampled from the reference sheet). Suit colours come from the character specs.
SHARED = {
    "cream": (hexc("#DDBF94"), PAINTED),
    "cream_dark": (hexc("#B2946B"), PAINTED),
    "strap": (hexc("#4F453F"), PAINTED),
    "strap_dark": (hexc("#453B36"), PAINTED),
    "glove": (hexc("#5A504A"), PAINTED),
    "glove_dark": (hexc("#38332F"), PAINTED),
    "boot": (hexc("#5C514B"), PAINTED),
    "sole": (hexc("#DDBE94"), PAINTED),
    "frame": (hexc("#2E2A28"), PAINTED),
    "pack": (hexc("#544A45"), PAINTED),
    "visor_rim": (hexc("#1E1C1B"), PAINTED),
    "visor": (hexc("#0B0C0E"), GLASS),
    "lamp": (hexc("#FFF1B8"), CRYSTAL),
    "glow_cyan": (hexc("#38E8F2"), CRYSTAL),
    "lump": (hexc("#9A5A34"), MATTE),
    "glass": (hexc("#9FD8E6"), GLASS),
}

# slot name -> Blender material
SLOTS = ("PH_finish", "PH_glow_lamp", "PH_visor", "PH_pack", "PH_glass")


# ------------------------------------------------------------------ small math helpers (Unity space)
def V(*a):
    return Vector(a[0] if len(a) == 1 else a)


def lerp(a, b, t):
    return a + (b - a) * t


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def frame_y(origin, direction, forward=(0, 0, 1)):
    """Matrix whose local +Y points along `direction`, local +Z as close to `forward` as possible (Unity space)."""
    y = Vector(direction).normalized()
    f = Vector(forward)
    if abs(f.normalized().dot(y)) > 0.95:
        f = Vector((1, 0, 0)) if abs(y.x) < 0.9 else Vector((0, 1, 0))
    x = y.cross(f).normalized()
    z = x.cross(y).normalized()
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def trs(pos=(0, 0, 0), rot=(0, 0, 0), size=(1, 1, 1)):
    return K.trs(pos, rot, size)


def superellipse(w, d, e, n, offset=0.5):
    """Closed section in the x-z plane: width w (x), depth d (z), exponent e (2 ellipse, 4+ rounded box)."""
    if n == 4:
        e = 8.0  # a four-sided stand-in keeps the full width
    pts = []
    for k in range(n):
        t = 2 * math.pi * (k + offset) / n
        c, s = math.cos(t), math.sin(t)
        pts.append((w / 2 * math.copysign(abs(c) ** (2 / e), c), d / 2 * math.copysign(abs(s) ** (2 / e), s)))
    return pts


# ------------------------------------------------------------------ geometry builders -> (verts, faces)
def skin(rows, wrap_row=False, wrap_col=True, cap0=False, cap1=False):
    """Quads between rows of points (all rows the same length). wrap_col closes each row to a ring, wrap_row joins the
    last row to the first; cap0 / cap1 close the first / last ring with one n-gon."""
    n = len(rows[0])
    verts = [tuple(p) for r in rows for p in r]
    faces = []
    count = len(rows)
    for r in range(count if wrap_row else count - 1):
        a, b = r * n, ((r + 1) % count) * n
        for k in range(n if wrap_col else n - 1):
            k2 = (k + 1) % n
            faces.append((a + k, b + k, b + k2, a + k2))
    if cap0:
        faces.append(tuple(range(n)))
    if cap1:
        faces.append(tuple(reversed(range((count - 1) * n, count * n))))
    return verts, faces


def loft(sections, n, cap0="flat", cap1="flat"):
    """Rings of superellipse sections along local +Y.
    sections: (y, w, d, e[, cx, cz]); cap: "flat", None, or a number = a pole at that local y."""
    rows = []
    for s in sections:
        cx = s[4] if len(s) > 4 else 0.0
        cz = s[5] if len(s) > 5 else 0.0
        rows.append([(cx + x, s[0], cz + z) for x, z in superellipse(s[1], s[2], s[3], n)])
    verts, faces = skin(rows, cap0=cap0 == "flat", cap1=cap1 == "flat")
    for cap, first, s in ((cap0, 0, sections[0]), (cap1, (len(rows) - 1) * n, sections[-1])):
        if cap is None or cap == "flat":
            continue
        verts.append((s[4] if len(s) > 4 else 0.0, float(cap), s[5] if len(s) > 5 else 0.0))
        p = len(verts) - 1
        for k in range(n):
            a, b = first + k, first + (k + 1) % n
            faces.append((b, a, p) if first == 0 else (a, b, p))
    return verts, faces


def dome(rx, ry, rz, n, rings, lat0=-90.0, lat1=90.0):
    """Ellipsoid (or a latitude band of it) centred on the origin, axis +Y. Full ends close with poles."""
    sections = []
    for i in range(rings + 1):
        lat = math.radians(lerp(lat0, lat1, i / rings))
        c = math.cos(lat)
        if c > 1e-3:
            sections.append((ry * math.sin(lat), 2 * rx * c, 2 * rz * c, 2.0))
    return loft(sections, n, -ry if lat0 <= -89.9 else "flat", ry if lat1 >= 89.9 else "flat")


def cut_corners(w, h, c):
    """Rectangle with cut corners (octagon) around the origin."""
    c = min(c, w * 0.49, h * 0.49)
    x, y = w / 2, h / 2
    return [(x, -y + c), (x, y - c), (x - c, y), (-x + c, y), (-x, y - c), (-x, -y + c), (-x + c, -y), (x - c, -y)]


def slab(outline, thick, chamfer):
    """Plate in the local x-y plane standing on z = 0, front face at z = thick with a chamfered rim (convex outline)."""
    hw = max(abs(p[0]) for p in outline)
    hh = max(abs(p[1]) for p in outline)
    if chamfer <= 0:
        return skin([[(x, y, z) for x, y in outline] for z in (0.0, thick)], cap0=True, cap1=True)
    kx, ky = 1 - chamfer / hw, 1 - chamfer / hh
    rows = [[(x, y, 0.0) for x, y in outline], [(x, y, thick - chamfer) for x, y in outline],
            [(x * kx, y * ky, thick) for x, y in outline]]
    return skin(rows, cap0=True, cap1=True)


def cbox(w, h, d, c, top=None, bottom=None, corner=None, top_scale=(1, 1), corners=True):
    """Box centred on the origin with every edge chamfered: c (sides), top / bottom chamfer heights, `corner` = cut of
    the four upright edges, `top_scale` tapers the upper face in x and z."""
    top = c if top is None else top
    bottom = c if bottom is None else bottom
    corner = c if corner is None else corner
    if corners:
        o = cut_corners(w, d, corner)
    else:
        o = [(w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2), (-w / 2, -d / 2)]

    def ring(y, inset, sx=1.0, sz=1.0):
        kx, kz = 1 - 2 * inset / w, 1 - 2 * inset / d
        return [(x * kx * sx, y, z * kz * sz) for x, z in o]

    rows = []
    if bottom > 0:
        rows.append(ring(-h / 2, bottom))
    rows.append(ring(-h / 2 + bottom, 0))
    rows.append(ring(h / 2 - top, 0, *(top_scale if top <= 0 else (1, 1))))
    if top > 0:
        rows.append(ring(h / 2, top, *top_scale))
    return skin(rows, cap0=True, cap1=True)


def ribbon(points, normals, width, thick, sink=0.012, chamfer=0.35):
    """Flat band along `points`, its face turned to `normals`: `thick` proud of the path, `sink` below it, long edges
    chamfered (share of the thickness; 0 = plain box section)."""
    pts = [Vector(p) for p in points]
    rows = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        n = Vector(normals[i])
        n = (n - t * n.dot(t)).normalized()
        side = t.cross(n)
        w = (width[i] if isinstance(width, (list, tuple)) else width) / 2
        c = thick * chamfer
        sec = [(-w, -sink), (-w, thick - c), (-w + c * 1.3, thick), (w - c * 1.3, thick), (w, thick - c), (w, -sink)] if c else \
              [(-w, -sink), (-w, thick), (w, thick), (w, -sink)]
        rows.append([p + side * x + n * y for x, y in sec])
    return skin(rows, cap0=True, cap1=True)


def tube_path(points, sizes, n, across=(0, 0, 1), e=2.6, tip=None):
    """Loft along a polyline: sizes (w along `across`, d) per point; `tip` = rounded end that far beyond the last point."""
    pts = [Vector(p) for p in points]
    rows = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        x = Vector(across)
        x = (x - t * x.dot(t)).normalized()
        z = t.cross(x)
        rows.append([p + x * a + z * b for a, b in superellipse(sizes[i][0], sizes[i][1], e, n)])
    if tip:
        t = (pts[-1] - pts[-2]).normalized()
        centre = pts[-1]
        rows.append([centre + (q - centre) * 0.62 + t * tip for q in rows[-1]])
    return skin(rows, cap0=True, cap1=True)


def transform(geo, m):
    return [tuple(m @ Vector(v)) for v in geo[0]], geo[1]


def cut(geo, cutter):
    """geo minus cutter (exact boolean through two throw-away objects)."""
    objs = []
    for name, g in (("cut_a", geo), ("cut_b", cutter)):
        me = bpy.data.meshes.new(name)
        bm = bmesh.new()
        vs = [bm.verts.new(v) for v in g[0]]
        for f in g[1]:
            bm.faces.new([vs[i] for i in f])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(o)
        objs.append(o)
    mod = objs[0].modifiers.new("Cut", 'BOOLEAN')
    mod.operation = 'DIFFERENCE'
    mod.solver = 'EXACT'
    mod.object = objs[1]
    ev = objs[0].evaluated_get(bpy.context.evaluated_depsgraph_get())
    me = ev.to_mesh()
    out = [tuple(v.co) for v in me.vertices], [tuple(p.vertices) for p in me.polygons]
    ev.to_mesh_clear()
    for o in objs:
        me = o.data
        bpy.data.objects.remove(o)
        bpy.data.meshes.remove(me)
    return out


def bevelled(geo, width, angle=14.0):
    """Every edge sharper than `angle` degrees replaced by a narrow strip: the soft facet edges of the reference."""
    m = Mesher({"x": ((0, 0, 0), 0)}, 0)
    m.add(geo, "x", "Root", bevel=width, angle=angle)
    return [tuple(v) for v in m.verts], [f[0] for f in m.faces]


# ------------------------------------------------------------------ the mesh accumulator
FLAT, SOFT, SMOOTH = 0, 1, 2


class Mesher:
    """Collects pieces in Unity space with colour, slot, bone weights, shading and optional UV0.

    The look of the reference sheet: broad flat facets with soft edges. A piece gets its facets from few sides and
    rings, its soft edges from a one-step bevel (`bevel`) or a modelled chamfer, and SOFT shading = normals weighted by
    face area, so the facets stay flat and only the narrow strips between them bend the light. Lower levels of detail
    leave the strips out and are shaded flat."""

    def __init__(self, palette, lod):
        self.palette = palette
        self.lod = lod
        self.verts = []        # Unity space
        self.weights = []      # per vertex {bone: weight}
        self.faces = []        # (vertex tuple wound outwards in Unity space, colour, slot, shading)
        self.vuv = {}          # vertex -> (u, v)

    def seg(self, n, low=6):
        """Side count for this level of detail (even)."""
        return max(min(low, (6, 6, 4)[self.lod]), int(round(n * (1.0, 0.75, 0.5)[self.lod] / 2)) * 2)

    def add(self, geo, color, bone, matrix=None, slot="PH_finish", shade=None, uv=None, bevel=0.0, angle=14.0,
            paint=None, recess=None, facing=None):
        """geo = (verts, faces); `bone` a bone name or a function(Unity point) -> {bone: weight}; `uv` a function(vertex
        index in geo, Unity point) -> (u, v). `paint`(face centre, face normal) -> colour or None recolours facets;
        `recess` = ({colours}, depth) sinks the facets of those colours below their neighbours. `facing` orients an open
        surface (a direction it looks along); closed pieces find their outside themselves."""
        m = matrix if matrix is not None else Matrix.Identity(4)
        bm = bmesh.new()
        tag = bm.verts.layers.int.new("source")
        col = bm.faces.layers.int.new("colour")
        names = [color]
        new = []
        for i, v in enumerate(geo[0]):
            bv = bm.verts.new(m @ Vector(v))
            bv[tag] = i
            new.append(bv)
        for f in geo[1]:
            try:
                bm.faces.new([new[i] for i in f])
            except ValueError:
                pass
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.normal_update()
        if facing is not None and sum(f.normal.dot(Vector(facing)) * f.calc_area() for f in bm.faces) < 0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
            bm.normal_update()
        if paint:
            for f in bm.faces:
                c = paint(f.calc_center_median(), f.normal)
                if c:
                    if c not in names:
                        names.append(c)
                    f[col] = names.index(c)
        fine = self.lod == 0
        if bevel > 0 and fine:
            # not along colour borders: a strip there would fray the border
            sharp = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(angle) and
                     e.link_faces[0][col] == e.link_faces[1][col]]
            if sharp:
                bmesh.ops.bevel(bm, geom=sharp, offset=bevel, offset_type='OFFSET', segments=1, profile=0.5,
                                affect='EDGES', clamp_overlap=True, material=-1)
                bm.normal_update()
        if recess and fine:
            low = [f for f in bm.faces if names[f[col]] in recess[0]]
            if low and len(low) < len(bm.faces):
                key = low[0][col]
                before = set(bm.faces)
                bmesh.ops.inset_region(bm, faces=low, use_boundary=True, use_even_offset=True, thickness=recess[1] * 0.8,
                                       depth=-recess[1])
                for f in bm.faces:
                    if f not in before:
                        f[col] = key
                bm.normal_update()
        big = [f for f in bm.faces if len(f.verts) > 4]
        if big:
            bmesh.ops.triangulate(bm, faces=big, quad_method='BEAUTY', ngon_method='BEAUTY')
        if shade is None:
            shade = SOFT if fine else FLAT
        base = len(self.verts)
        bm.verts.index_update()
        for v in bm.verts:
            p = v.co.copy()
            self.verts.append(p)
            self.weights.append(bone(p) if callable(bone) else {bone: 1.0})
            if uv:
                self.vuv[base + v.index] = uv(v[tag], p)
        for f in bm.faces:
            c = names[f[col]]
            if c not in self.palette:
                raise KeyError("unknown colour " + c)
            self.faces.append((tuple(base + v.index for v in f.verts), c, slot, shade))
        bm.free()
        return base

    # --- convenience shapes
    def loft(self, sections, n, color, bone, matrix=None, cap0="flat", cap1="flat", low=6, **kw):
        return self.add(loft(sections, self.seg(n, low), cap0, cap1), color, bone, matrix, **kw)

    def limb(self, a, b, profile, color, bone, n=8, e=2.4, forward=(0, 0, 1), cap0="flat", cap1="flat", **kw):
        """Faceted limb from a to b; profile = [(t 0..1, half width x, half depth z[, offset x, offset z])]."""
        a, b = Vector(a), Vector(b)
        length = (b - a).length
        sections = [(length * p[0], 2 * p[1], 2 * p[2], e, *(p[3:] or (0.0, 0.0))) for p in profile]
        return self.loft(sections, n, color, bone, frame_y(a, b - a, forward), cap0, cap1, **kw)

    def dome(self, radii, color, bone, matrix=None, n=8, rings=5, lat0=-90.0, lat1=90.0, **kw):
        rings = max(3, int(round(rings * (1.0, 0.8, 0.6)[self.lod])))
        return self.add(dome(*radii, self.seg(n), rings, lat0, lat1), color, bone, matrix, **kw)

    def cbox(self, size, color, bone, matrix=None, c=0.01, **kw):
        shape = {k: kw.pop(k) for k in ("top", "bottom", "corner", "top_scale", "corners") if k in kw}
        if self.lod == 2:
            shape["corners"] = False
        if self.lod >= 1:
            # keep big slopes, drop the small chamfers
            for k in ("top", "bottom"):
                if shape.get(k, c) < 0.02:
                    shape[k] = 0
        return self.add(cbox(*size, c, **shape), color, bone, matrix, **kw)

    def slab(self, outline, thick, color, bone, matrix, c=0.008, **kw):
        return self.add(slab(outline, thick, c if self.lod == 0 else 0), color, bone, matrix, **kw)

    def disc(self, rings, n, color, bone, origin, axis, **kw):
        """Turned part along `axis`: rings = [(distance, radius)]."""
        return self.loft([(d, 2 * r, 2 * r, 2.0) for d, r in rings], n, color, bone, frame_y(origin, axis), **kw)

    def ribbon(self, points, normals, width, thick, color, bone, sink=0.012, **kw):
        if self.lod == 2 and len(points) > 4 and not isinstance(width, (list, tuple)):
            keep = [0] + list(range(2, len(points) - 1, 2)) + [len(points) - 1]
            points, normals = [points[i] for i in keep], [normals[i] for i in keep]
        return self.add(ribbon(points, normals, width, thick, sink, 0.35 if self.lod == 0 else 0), color, bone, **kw)

    def triangles(self):
        return sum(len(f[0]) - 2 for f in self.faces)

    def tally(self):
        """Triangles per piece owner (first bone, colour), largest first."""
        out = {}
        for f in self.faces:
            key = f"{max(self.weights[f[0][0]].items(), key=lambda w: w[1])[0]}/{f[1]}"
            out[key] = out.get(key, 0) + len(f[0]) - 2
        return sorted(out.items(), key=lambda kv: -kv[1])

    # --- output
    def build(self, name, rig, materials):
        colours = sorted({f[1] for f in self.faces})
        slot_index = {s: i for i, s in enumerate(SLOTS)}
        mesh = bpy.data.meshes.new(name)
        # B() swaps two axes (a reflection): reversed corners keep the outside outside
        polys = [tuple(reversed(f[0])) for f in self.faces]
        mesh.from_pydata([B(p) for p in self.verts], [], polys)
        mesh.polygons.foreach_set("material_index", [slot_index[f[2]] for f in self.faces])
        mesh.polygons.foreach_set("use_smooth", [True] * len(polys))
        shade = mesh.attributes.new("shade", 'INT', 'FACE')
        shade.data.foreach_set("value", [f[3] for f in self.faces])
        uv0, cols, surf = [], [], []
        for vs, f in zip(polys, self.faces):
            rgb, cls = self.palette[f[1]]
            for i in vs:
                uv0.extend(self.vuv.get(i, (0.0, 0.0)))
                cols.extend((rgb[0], rgb[1], rgb[2], 1.0))
                surf.extend((cls + 1.0, 0.0))
        mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", uv0)
        mesh.uv_layers.new(name="Surface").data.foreach_set("uv", surf)
        mesh.uv_layers.active = mesh.uv_layers[0]
        mesh.uv_layers[0].active_render = True
        for s in SLOTS:
            mesh.materials.append(materials[s])
        attr = mesh.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
        attr.data.foreach_set("color_srgb", cols)
        mesh.color_attributes.active_color = attr
        mesh.color_attributes.render_color_index = 0
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        groups = {}
        for vi, w in enumerate(self.weights):
            for bone, weight in w.items():
                if weight <= 0:
                    continue
                g = groups.get(bone)
                if g is None:
                    g = groups[bone] = obj.vertex_groups.new(name=bone)
                g.add([vi], weight, 'REPLACE')
        if rig:
            obj.parent = rig
            mod = obj.modifiers.new("Armature", 'ARMATURE')
            mod.object = rig
        return obj


def shade_mesh(obj):
    """Writes the corner normals from the "shade" face attribute (call last, after any decimation): FLAT = the face,
    SMOOTH = area-weighted over all neighbours, SOFT = facets flat, but a face much smaller than its neighbours (a bevel
    strip, a chamfer) takes their normals at the shared corners and so becomes the soft edge between them."""
    me = obj.data
    attr = me.attributes.get("shade")
    modes = [0] * len(me.polygons)
    if attr:
        attr.data.foreach_get("value", modes)
    around = [[] for _ in me.vertices]
    for p in me.polygons:
        for v in p.vertices:
            around[v].append(p.index)
    # facets = connected coplanar faces (triangulated caps, boolean leftovers)
    owner = list(range(len(me.polygons)))

    def find(i):
        while owner[i] != i:
            owner[i] = owner[owner[i]]
            i = owner[i]
        return i

    by_edge = {}
    for p in me.polygons:
        for key in p.edge_keys:
            by_edge.setdefault(key, []).append(p.index)
    for pair in by_edge.values():
        if len(pair) == 2 and me.polygons[pair[0]].normal.dot(me.polygons[pair[1]].normal) > 0.9995:
            owner[find(pair[0])] = find(pair[1])
    facet = [find(i) for i in range(len(owner))]
    sums, areas = {}, {}
    for p in me.polygons:
        g = facet[p.index]
        sums[g] = sums.get(g, Vector((0, 0, 0))) + p.normal * p.area
        areas[g] = areas.get(g, 0.0) + p.area
    normal = [sums[g].normalized() if sums[g].length > 1e-12 else me.polygons[i].normal.copy() for i, g in enumerate(facet)]
    area = [areas[g] for g in facet]
    limit = math.cos(math.radians(75))
    out = [None] * len(me.loops)
    for p in me.polygons:
        mode, i = modes[p.index], p.index
        for li, v in zip(p.loop_indices, p.vertices):
            n = normal[i]
            if mode != FLAT:
                total = Vector((0, 0, 0))
                for q in around[v]:
                    if mode == SMOOTH or (area[q] > 2.5 * area[i] and normal[q].dot(n) > limit):
                        total += normal[q] * area[q]
                if total.length > 1e-12:
                    n = total.normalized()
            out[li] = tuple(n)
    me.normals_split_custom_set(out)
    if attr:
        me.attributes.remove(me.attributes["shade"])
    return obj


def decimate(obj, ratio):
    """Collapse decimation (keeps vertex groups, colours and UVs) for the lower levels of detail."""
    if ratio >= 0.999:
        return obj
    mod = obj.modifiers.new("Decimate", 'DECIMATE')
    mod.decimate_type = 'COLLAPSE'
    mod.ratio = ratio
    mod.use_collapse_triangulate = True
    # the armature modifier must not be applied: move decimate first and apply only it
    bpy.context.view_layer.objects.active = obj
    with bpy.context.temp_override(object=obj, active_object=obj):
        bpy.ops.object.modifier_move_to_index(modifier="Decimate", index=0)
        bpy.ops.object.modifier_apply(modifier="Decimate")
    return obj


def triangles_of(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def bake_ao(objs, reach=0.10, strength=0.7, samples=48, passes=3):
    """Vertex AO of the rest pose into the alpha of "Col" (all objects occlude each other)."""
    verts, polys = [], []
    for o in objs:
        mw = o.matrix_world
        base = len(verts)
        verts.extend(mw @ v.co for v in o.data.vertices)
        polys.extend([base + i for i in p.vertices] for p in o.data.polygons)
    bvh = BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=0.0)
    dirs = K._hemisphere(samples)
    for o in objs:
        me = o.data
        mw = o.matrix_world
        rot = mw.to_3x3().normalized()
        # vertex normals of a flat-shaded mesh are still the averaged ones: fine for AO
        ao = []
        for v in me.vertices:
            p = mw @ v.co
            n = (rot @ v.normal).normalized()
            t = n.orthogonal().normalized()
            b = n.cross(t)
            hit = 0.0
            origin = p + n * 0.002
            for d in dirs:
                w = t * d.x + b * d.y + n * d.z
                loc, _, _, dist = bvh.ray_cast(origin, w, reach)
                if loc is not None:
                    hit += 1 - (dist / reach) * 0.6
            ao.append(max(0.0, 1 - strength * hit / len(dirs)))
        # smooth shading shows per-vertex noise as blotches: relax the AO over each vertex's neighbours
        nbr = [[] for _ in me.vertices]
        for e in me.edges:
            a, b = e.vertices
            nbr[a].append(b)
            nbr[b].append(a)
        for _ in range(passes):
            ao = [0.5 * ao[i] + 0.5 * (sum(ao[j] for j in nb) / len(nb)) if nb else ao[i] for i, nb in enumerate(nbr)]
        loops = me.loops
        vidx = [0] * len(loops)
        loops.foreach_get("vertex_index", vidx)
        col = me.color_attributes.get("Col")
        data = [0.0] * (len(loops) * 4)
        col.data.foreach_get("color_srgb", data)
        for i, vi in enumerate(vidx):
            data[i * 4 + 3] = ao[vi]
        col.data.foreach_set("color_srgb", data)


# ------------------------------------------------------------------ materials (Blender preview; Unity replaces them)
PREVIEW_LUMPS = 3


def make_materials(face_image=None, face_rect=(0, 0, 1, 1)):
    mats = {}
    for s in SLOTS:
        m = bpy.data.materials.new(s)
        m.use_nodes = True
        nt = m.node_tree
        bsdf = nt.nodes.get("Principled BSDF")
        if s in ("PH_finish", "PH_glow_lamp", "PH_pack"):
            attr = nt.nodes.new("ShaderNodeVertexColor")
            attr.layer_name = "Col"
            # baked AO in the colour alpha darkens creases like the game shader does
            ao = nt.nodes.new("ShaderNodeMix")
            ao.data_type = 'RGBA'
            ao.blend_type = 'MULTIPLY'
            ao.inputs[0].default_value = 0.85
            nt.links.new(attr.outputs["Color"], ao.inputs[6])
            nt.links.new(attr.outputs["Alpha"], ao.inputs[7])
            nt.links.new(ao.outputs[2], bsdf.inputs["Base Color"])
            bsdf.inputs["Roughness"].default_value = 0.75
            bsdf.inputs["Specular IOR Level"].default_value = 0.2
            if s == "PH_glow_lamp":
                nt.links.new(attr.outputs["Color"], bsdf.inputs["Emission Color"])
                bsdf.inputs["Emission Strength"].default_value = 0.8
            if s == "PH_pack":
                # preview: lumps and the lit gauge both glow a little (Unity's pack shader drives them by fill)
                nt.links.new(attr.outputs["Color"], bsdf.inputs["Emission Color"])
                bsdf.inputs["Emission Strength"].default_value = 0.45
                # like a quarter-full pack: lumps past the third stay hidden (Unity's pack shader does this by fill)
                uv = nt.nodes.new("ShaderNodeUVMap")
                uv.uv_map = "UVMap"
                sep = nt.nodes.new("ShaderNodeSeparateXYZ")
                nt.links.new(uv.outputs["UV"], sep.inputs[0])
                few = nt.nodes.new("ShaderNodeMath")
                few.operation = 'LESS_THAN'
                few.inputs[1].default_value = PREVIEW_LUMPS / 12
                nt.links.new(sep.outputs[0], few.inputs[0])
                shown = nt.nodes.new("ShaderNodeMath")
                shown.operation = 'MAXIMUM'
                nt.links.new(few.outputs[0], shown.inputs[0])
                nt.links.new(sep.outputs[1], shown.inputs[1])
                nt.links.new(shown.outputs[0], bsdf.inputs["Alpha"])
        elif s == "PH_visor":
            bsdf.inputs["Base Color"].default_value = (0.006, 0.007, 0.009, 1)
            bsdf.inputs["Roughness"].default_value = 0.12
            bsdf.inputs["Specular IOR Level"].default_value = 0.7
            if face_image is not None:
                uv = nt.nodes.new("ShaderNodeUVMap")
                uv.uv_map = "UVMap"
                sep = nt.nodes.new("ShaderNodeSeparateXYZ")
                nt.links.new(uv.outputs["UV"], sep.inputs[0])
                u0, v0, u1, v1 = face_rect
                mu = nt.nodes.new("ShaderNodeMapRange")
                mu.inputs[1].default_value, mu.inputs[2].default_value = u0, u1
                mu.clamp = False
                mv = nt.nodes.new("ShaderNodeMapRange")
                mv.inputs[1].default_value, mv.inputs[2].default_value = v0, v1
                mv.clamp = False
                nt.links.new(sep.outputs[0], mu.inputs[0])
                nt.links.new(sep.outputs[1], mv.inputs[0])
                comb = nt.nodes.new("ShaderNodeCombineXYZ")
                nt.links.new(mu.outputs[0], comb.inputs[0])
                nt.links.new(mv.outputs[0], comb.inputs[1])
                tex = nt.nodes.new("ShaderNodeTexImage")
                tex.image = face_image
                tex.interpolation = 'Closest'
                tex.extension = 'CLIP'
                nt.links.new(comb.outputs[0], tex.inputs[0])
                nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
                bsdf.inputs["Emission Strength"].default_value = 4.0
        elif s == "PH_glass":
            bsdf.inputs["Base Color"].default_value = (0.02, 0.035, 0.04, 1)
            bsdf.inputs["Roughness"].default_value = 0.08
            bsdf.inputs["Alpha"].default_value = 0.3
            try:
                m.surface_render_method = 'BLENDED'
            except AttributeError:
                pass
        mats[s] = m
    return mats


# ------------------------------------------------------------------ skeleton
BONE_PARENTS = {
    "Root": None, "Hips": "Root", "Spine": "Hips", "Chest": "Spine", "Neck": "Chest", "Head": "Neck",
    "HelmetSocket": "Head", "BackpackSocket": "Chest",
    "Shoulder_L": "Chest", "UpperArm_L": "Shoulder_L", "LowerArm_L": "UpperArm_L", "Hand_L": "LowerArm_L",
    "Shoulder_R": "Chest", "UpperArm_R": "Shoulder_R", "LowerArm_R": "UpperArm_R", "Hand_R": "LowerArm_R",
    "ToolSocket": "Hand_R", "Fingers_L": "Hand_L", "Thumb_L": "Hand_L", "Fingers_R": "Hand_R", "Thumb_R": "Hand_R",
    "UpperLeg_L": "Hips", "LowerLeg_L": "UpperLeg_L", "Foot_L": "LowerLeg_L", "Toe_L": "Foot_L",
    "UpperLeg_R": "Hips", "LowerLeg_R": "UpperLeg_R", "Foot_R": "LowerLeg_R", "Toe_R": "Foot_R",
    "Knee_L": "UpperLeg_L", "Knee_R": "UpperLeg_R",
}
# never posed by a clip: apply_pose() derives them. The knee cap turns half as far as the knee, "Grip_L|R" (0 open .. 1 fist)
# closes fingers and thumb
KNEE_SHARE, FIST, THUMB = 0.5, 62.0, 30.0
BONE_ORDER = list(BONE_PARENTS)
DEFORM = {b for b in BONE_ORDER if b not in ("Root", "HelmetSocket", "ToolSocket")}


def build_rig(joints, name="Rig"):
    """joints: bone -> (head, tail) in Unity space. Rolls: local Z faces the model front (+z) where possible, so +X
    rotation pitches every limb forward."""
    arm = bpy.data.armatures.new(name)
    rig = bpy.data.objects.new(name, arm)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.edit_bones
    for bname in BONE_ORDER:
        head, tail = joints[bname]
        b = eb.new(bname)
        b.head = B(head)
        b.tail = B(tail)
        d = (Vector(tail) - Vector(head)).normalized()
        ref = Vector((0, 0, 1)) if abs(d.z) < 0.8 else Vector((0, 1, 0))
        b.align_roll(B(ref))
        parent = BONE_PARENTS[bname]
        if parent:
            b.parent = eb[parent]
            b.use_connect = False
        b.use_deform = bname in DEFORM
    bpy.ops.object.mode_set(mode='OBJECT')
    for pb in rig.pose.bones:
        pb.rotation_mode = 'XYZ'
    rig.show_in_front = True
    return rig


def place_tool_socket(rig, hold_pose):
    """Gives ToolSocket the rest orientation that makes its frame equal the model frame in the "Hold" pose."""
    apply_pose(rig, hold_pose)
    bpy.context.view_layer.update()
    hand = rig.pose.bones["Hand_R"]
    hand_hold = rig.matrix_world @ hand.matrix
    hand_rest = rig.matrix_world @ hand.bone.matrix_local
    sock = rig.data.bones["ToolSocket"]
    head_rest = sock.head_local.copy()
    # wanted world frame in the hold pose: Unity (x, y, z) -> Blender columns B(x), B(z) ... as a bone matrix:
    # bone Y must point along Unity +z (forward), bone Z along Unity +y (up), bone X = Unity +x.
    want = Matrix((B((1, 0, 0)), B((0, 0, 1)), B((0, 1, 0)))).transposed().to_4x4()
    head_hold = hand_hold @ (hand_rest.inverted() @ head_rest)
    want.translation = head_hold
    rest = hand_rest @ hand_hold.inverted() @ want
    clear_pose(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    e = rig.data.edit_bones["ToolSocket"]
    e.matrix = rest
    e.length = 0.08
    bpy.ops.object.mode_set(mode='OBJECT')
    for pb in rig.pose.bones:
        pb.rotation_mode = 'XYZ'


def apply_pose(rig, pose):
    """pose: bone -> (rx, ry, rz) degrees in the bone's local frame; "Root@" -> Unity offset of the root; "Grip_L|R" ->
    (0 open .. 1 fist, 0, 0)."""
    clear_pose(rig)
    for side, s in (("L", -1), ("R", 1)):
        knee, bend = rig.pose.bones.get("Knee_" + side), pose.get("LowerLeg_" + side)
        if knee and bend:
            knee.rotation_euler = Euler(tuple(math.radians(a * KNEE_SHARE) for a in bend), 'XYZ')
        grip = pose.get("Grip_" + side, (0, 0, 0))[0]
        for bname, full in (("Fingers_" + side, FIST), ("Thumb_" + side, THUMB)):
            pb = rig.pose.bones.get(bname)
            if pb:  # towards the palm, which faces the body in the rest pose
                pb.rotation_euler = Euler((0, 0, math.radians(grip * full) * s * math.copysign(1, pb.bone.matrix_local.col[0].x)), 'XYZ')
    for bname, value in pose.items():
        if bname == "Root@":
            rig.pose.bones["Root"].location = rest_offset(rig, value)
            continue
        pb = rig.pose.bones.get(bname)
        if pb:
            pb.rotation_euler = Euler(tuple(math.radians(a) for a in value), 'XYZ')


def rest_offset(rig, unity_offset):
    """Root moves in its own bone frame; convert a Unity-space offset into it."""
    b = rig.data.bones["Root"]
    return b.matrix_local.to_3x3().inverted() @ B(unity_offset)


def clear_pose(rig):
    for pb in rig.pose.bones:
        pb.rotation_euler = (0, 0, 0)
        pb.location = (0, 0, 0)
        pb.scale = (1, 1, 1)


def bake_clips(rig, clips):
    """clips: [(name, frames, loop, function(t in 0..1) -> pose dict, meta)]. One action per clip, every bone keyed on every
    frame, kept on NLA tracks. meta["speed"] = ground speed (m/s); speed and stride go to the manifest (KIT_READY.md)."""
    rig.animation_data_create()
    made = []
    for name, frames, loop, fn, meta in clips:
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        rig.animation_data.action = action
        for f in range(frames + 1):
            t = f / frames
            pose = fn(t)
            apply_pose(rig, pose)
            for pb in rig.pose.bones:
                pb.keyframe_insert("rotation_euler", frame=f)
            rig.pose.bones["Root"].keyframe_insert("location", frame=f)
        speed = float(meta.get("speed", 0.0))
        made.append({"name": name, "frames": frames, "loop": loop, "speed": round(speed, 3),
                     "stride": round(speed * frames / FPS, 4)})
        track = rig.animation_data.nla_tracks.new()
        track.name = name
        strip = track.strips.new(name, 0, action)
        strip.name = name
        track.mute = True
        rig.animation_data.action = None
    clear_pose(rig)
    return made


# ------------------------------------------------------------------ export
def export_fbx(rig, meshes, fbx_path, blend_path):
    os.makedirs(os.path.dirname(fbx_path), exist_ok=True)
    os.makedirs(os.path.dirname(blend_path), exist_ok=True)
    bpy.context.scene.frame_set(0)
    # the exporter writes one take per NLA strip and skips muted tracks
    if rig.animation_data:
        rig.animation_data.action = None
        for track in rig.animation_data.nla_tracks:
            track.mute = False
    for o in bpy.context.view_layer.objects:
        o.select_set(o == rig or o in meshes)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=fbx_path, use_selection=True, object_types={'ARMATURE', 'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='Y', axis_up='Z',
        bake_space_transform=False, mesh_smooth_type='OFF', use_mesh_modifiers=False, colors_type='SRGB',
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL',
        use_armature_deform_only=False,
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
        path_mode='STRIP', embed_textures=False, use_custom_props=False)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=blend_path, compress=True)


def reset():
    K.reset_scene()
    for coll in (bpy.data.armatures, bpy.data.images):
        for item in list(coll):
            coll.remove(item)
    bpy.context.scene.render.fps = FPS


# ------------------------------------------------------------------ preview renders
def face_image(name, rows, colours):
    """rows: list of strings (top row first), one char per pixel ('.' = off); colours: char -> sRGB."""
    h, w = len(rows), len(rows[0])
    img = bpy.data.images.new(name, w, h, alpha=True)
    img.colorspace_settings.name = 'sRGB'
    px = []
    for y in range(h):
        row = rows[h - 1 - y]
        for x in range(w):
            c = row[x]
            if c == '.':
                px.extend((0, 0, 0, 1))
            else:
                r, g, b = colours[c]
                px.extend((r, g, b, 1))
    img.pixels = px
    img.pack()
    return img


def setup_render(size=(1600, 900), backdrop=(0.93, 0.93, 0.92)):
    scene = bpy.context.scene
    r = scene.render
    r.engine = 'CYCLES'  # EEVEE needs a window on macOS
    scene.cycles.samples = 24
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 4
    r.resolution_x, r.resolution_y = size
    r.resolution_percentage = 100
    r.image_settings.file_format = 'PNG'
    r.film_transparent = False
    scene.view_settings.view_transform = 'Standard'
    world = scene.world or bpy.data.worlds.new("World")
    scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    bg = nt.nodes.get("Background")
    bg.inputs[0].default_value = (0.66, 0.65, 0.64, 1)
    bg.inputs[1].default_value = 0.55
    # the camera sees the backdrop, the model is lit by a dimmer sky: shading reads like the reference sheet
    if not nt.nodes.get("Backdrop"):
        seen = nt.nodes.new("ShaderNodeBackground")
        seen.name = "Backdrop"
        path = nt.nodes.new("ShaderNodeLightPath")
        mix = nt.nodes.new("ShaderNodeMixShader")
        out = nt.nodes.get("World Output")
        nt.links.new(path.outputs["Is Camera Ray"], mix.inputs[0])
        nt.links.new(bg.outputs[0], mix.inputs[1])
        nt.links.new(seen.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], out.inputs["Surface"])
    nt.nodes["Backdrop"].inputs[0].default_value = (*backdrop, 1)
    nt.nodes["Backdrop"].inputs[1].default_value = 1.0
    for name, energy, rot in (("Key", 2.6, (42, 0, 32)), ("Fill", 0.8, (65, 0, -70)), ("Back", 1.3, (50, 0, 170)), ("Rim", 0.8, (115, 0, 190))):
        if bpy.data.objects.get(name):
            continue
        data = bpy.data.lights.new(name, 'SUN')
        data.energy = energy
        data.angle = math.radians(8)
        o = bpy.data.objects.new(name, data)
        scene.collection.objects.link(o)
        o.rotation_euler = tuple(math.radians(a) for a in rot)


def render(path, cam_pos, target, lens=50.0, ortho=None, mirror=False):
    """Camera in Unity space. B() swaps y and z, a reflection that cancels Blender's right-handed against Unity's
    left-handed frame: the still shows the model as Unity does (the miner's right hand on its right)."""
    scene = bpy.context.scene
    cam = bpy.data.objects.get("ReviewCam")
    if not cam:
        data = bpy.data.cameras.new("ReviewCam")
        cam = bpy.data.objects.new("ReviewCam", data)
        scene.collection.objects.link(cam)
    scene.camera = cam
    if ortho:
        cam.data.type = 'ORTHO'
        cam.data.ortho_scale = ortho
    else:
        cam.data.type = 'PERSP'
        cam.data.lens = lens
    cam.data.clip_start = 0.05
    cam.data.clip_end = 100
    p, t = B(cam_pos), B(target)
    cam.location = p
    cam.rotation_euler = (t - p).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    if mirror:
        flip_png(path)
    return path


def flip_png(path):
    import numpy as np
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    px = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)[:, ::-1, :].copy()
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def write_manifest(path, entry):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as fh:
        json.dump(entry, fh, indent=1, ensure_ascii=False)
        fh.write("\n")
