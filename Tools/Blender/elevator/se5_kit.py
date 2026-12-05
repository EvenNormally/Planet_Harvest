"""Planet Harvest · Space Elevator v5 kit (Blender 5.1, stand-alone, headless).

Conventions are those of the v4 pipeline (BlenderExports/SpaceElevator/README.md, se_build.py), so the FBX replaces
SpaceElevator_v4 1:1 and Logistics/SpaceElevatorRig + Editor/SpaceElevatorImport keep working unchanged:

  * every number in the build script is UNITY space: metres, x right, y up, z forward (main ramp side);
    origin = original planet surface on the tower axis. B() maps it to Blender (-x, -z, y); the FBX export
    (-Z forward, Y up, apply transform) turns it back, Unity mirrors X: the script numbers are Unity's local values;
  * a flat hierarchy: every part is a direct child of PH_SpaceElevator (deeper FBX hierarchies are converted wrong
    by apply-transform); who follows whom is the custom property ph_follows, read by SpaceElevatorImport;
  * colliders are COL_* proxies (boxes / convex cylinders) without material;
  * colours: one material per palette entry (editable in Blender, procedural wear + image textures) AND a vertex
    colour "Col" (sRGB, alpha = baked ambient occlusion) plus a second UV set "Surface"
    (u = Field Finish class + 1, v = edge / wear mask) for the shared Unity shader (Resources/FieldFinish.shader);
  * emissive slots are named SE_Glow_* (Unity puts them on FieldGlow), see-through field slots SE_Field_*
    (Unity puts them on FieldVeil).
"""
import math
import os
import random

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
EXPORTS = r"E:\Planet_Miner\BlenderExports\SpaceElevator"
OUT = os.path.join(EXPORTS, "v5")
TEXTURES = os.path.join(OUT, "Textures")
REF_FBX = os.path.join(EXPORTS, "PlanetHarvest_SpaceElevator_v4.fbx")
UNITY_MODELS = os.path.join(PROJECT, "Assets", "_Game", "Art", "Models", "Base")
UNITY_NAME = "SpaceElevator_v4"     # asset name kept: same GUIDs, prefab and model library entry

# ------------------------------------------------------------------ Field Finish classes (uv1.x = class + 1)
# 0-based as in the shader's fragment code: 3 = joint / rubber, 4 = bare metal (metallic, smooth)
MATTE, LAYERED, PAINTED, JOINT, METAL, GLASS, CRYSTAL = 0, 1, 2, 3, 4, 5, 6
WORN_PAINT, ANTI_SLIP = 11, 12      # added to FieldFinish.shader for v5
PAINT_WEAR = 0.0                    # chip strength of the painted palette in Blender (0 = clean paint, #139)


def hexc(h):
    return tuple(int(h[i:i + 2], 16) / 255 for i in (1, 3, 5))


# key: (material name, sRGB colour, class, roughness, metallic)
PALETTE = {
    "ivory": ("SE_Ivory", hexc("#E9DFCB"), PAINTED, 0.42, 0.0),
    "ivory_dark": ("SE_IvoryShade", hexc("#CBBEA6"), PAINTED, 0.46, 0.0),
    "orange": ("SE_SafetyOrange", hexc("#F2761B"), PAINTED, 0.40, 0.0),
    "orange_dark": ("SE_SafetyOrangeShade", hexc("#C95A12"), PAINTED, 0.44, 0.0),
    "graphite": ("SE_Graphite", hexc("#41464E"), PAINTED, 0.48, 0.0),
    "graphite_dark": ("SE_GraphiteDeep", hexc("#2B2F35"), PAINTED, 0.55, 0.0),
    "deck": ("SE_AntiSlipDeck", hexc("#5A5F67"), ANTI_SLIP, 0.88, 0.0),
    "deck_dark": ("SE_AntiSlipDeckDark", hexc("#464B53"), ANTI_SLIP, 0.9, 0.0),
    "steel": ("SE_BrushedSteel", hexc("#AEB2B7"), METAL, 0.3, 1.0),
    "steel_dark": ("SE_SteelDark", hexc("#7C8187"), METAL, 0.36, 1.0),
    "rubber": ("SE_Rubber", hexc("#1F2125"), JOINT, 0.8, 0.0),
    "glass": ("SE_Glass", hexc("#3E7E9C"), GLASS, 0.06, 0.0),
    "screen": ("SE_ScreenBlack", hexc("#0E1A22"), GLASS, 0.12, 0.0),
    "hazard": ("SE_WarningPaint", hexc("#F7C531"), PAINTED, 0.45, 0.0),
    "white": ("SE_PortTint", (0.96, 0.96, 0.96), PAINTED, 0.4, 0.0),
    "cyan": ("SE_Glow_Cyan", hexc("#22DDF0"), CRYSTAL, 0.3, 0.0),
    "cyan_soft": ("SE_Glow_CyanSoft", hexc("#5FC9D6"), CRYSTAL, 0.3, 0.0),
    "warn": ("SE_Glow_Warning", hexc("#FFC24A"), CRYSTAL, 0.3, 0.0),
    "field": ("SE_Field_Cyan", hexc("#5CEBFF"), GLASS, 0.1, 0.0),
}
EMISSION = {"cyan": 6.0, "cyan_soft": 2.2, "warn": 5.0, "field": 1.6}

CUR_LOD = 0
SUFFIX = ""


def set_lod(lod):
    global CUR_LOD, SUFFIX
    CUR_LOD = lod
    SUFFIX = "" if lod == 0 else "_LOD%d" % lod


def seg(n):
    """Segment count of a round shape for the current LOD."""
    if CUR_LOD == 0:
        return n
    return max(6, int(round(n * (0.5 if CUR_LOD == 1 else 0.28))))


def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


# ------------------------------------------------------------------ Unity <-> Blender
def B(v):
    """Unity (x, y, z) -> Blender (-x, -z, y), as ph_lib.B of the v4 pipeline."""
    return Vector((-v[0], -v[2], v[1]))


def U(v):
    """Blender -> Unity, the inverse of B()."""
    return Vector((-v[0], v[2], -v[1]))


def polar(r, a, y=0.0):
    """Point at radius r, angle a (degrees from +z towards +x), height y."""
    a = math.radians(a)
    return Vector((r * math.sin(a), y, r * math.cos(a)))


def trs(pos=(0, 0, 0), rot=(0, 0, 0), size=(1, 1, 1)):
    """Unity-style TRS (Euler applied Z, X, Y like Unity)."""
    r = Euler(tuple(math.radians(a) for a in rot), 'ZXY').to_matrix().to_4x4()
    return Matrix.Translation(Vector(pos)) @ r @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))


def frame(origin, x_axis, y_axis):
    """Matrix with local x along x_axis, local y as close to y_axis as possible (z = x cross y... right-handed)."""
    x = Vector(x_axis).normalized()
    y = Vector(y_axis)
    y = (y - x * y.dot(x)).normalized()
    z = x.cross(y)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def radial(a, origin):
    """Frame at `origin` whose local +z points away from the tower axis at angle a, +y up, +x tangential."""
    out = polar(1, a)
    side = Vector((out.z, 0, -out.x))      # local +x (to the right when looking outward... a + 90 deg)
    return frame(origin, -side, (0, 1, 0))


# ------------------------------------------------------------------ geometry (Unity local)
def geo_box():
    v = [(x, y, z) for x in (-.5, .5) for y in (-.5, .5) for z in (-.5, .5)]
    f = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    return v, f


def geo_lathe(profile, n=24, closed=False, a0=0.0, a1=360.0, caps=True):
    """Revolves (r, y) points around Unity Y. Partial sweeps (a1 - a0 < 360) get end caps when the profile is closed."""
    full = (a1 - a0) >= 359.999
    count = n if full else n + 1
    verts, faces, rings = [], [], []
    for r, y in profile:
        ring = []
        if r <= 1e-7:
            verts.append((0.0, y, 0.0))
            ring = [len(verts) - 1] * count
        else:
            for k in range(count):
                a = math.radians(a0 + (a1 - a0) * k / n)
                verts.append((r * math.sin(a), y, r * math.cos(a)))
                ring.append(len(verts) - 1)
        rings.append(ring)
    pairs = [(i, i + 1) for i in range(len(rings) - 1)] + ([(len(rings) - 1, 0)] if closed else [])
    for ia, ib in pairs:
        ra, rb = rings[ia], rings[ib]
        for k in range(n):
            k2 = (k + 1) % count
            quad = [ra[k], ra[k2], rb[k2], rb[k]]
            uniq = []
            for q in quad:
                if q not in uniq:
                    uniq.append(q)
            if len(uniq) >= 3:
                faces.append(tuple(uniq))
    if not full and closed and caps and len(profile) >= 3:
        faces.append(tuple(r[0] for r in rings))
        faces.append(tuple(reversed([r[count - 1] for r in rings])))
    if full and not closed and caps:
        if profile[0][0] > 1e-7:
            faces.append(tuple(reversed(rings[0][:n])))
        if profile[-1][0] > 1e-7:
            faces.append(tuple(rings[-1][:n]))
    return verts, faces


def geo_prism(poly, w0, w1):
    """Polygon (x, y) extruded along z from w0 to w1."""
    n = len(poly)
    verts = [(u, v, w0) for u, v in poly] + [(u, v, w1) for u, v in poly]
    faces = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))]
    faces += [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    return verts, faces


def poly_inset(poly, d):
    """Inset of a counter-clockwise polygon by distance d (mitred corners)."""
    n = len(poly)
    out = []
    for i in range(n):
        p0, p1, p2 = Vector(poly[i - 1]), Vector(poly[i]), Vector(poly[(i + 1) % n])
        e0, e1 = (p1 - p0).normalized(), (p2 - p1).normalized()
        n0, n1 = Vector((-e0.y, e0.x)), Vector((-e1.y, e1.x))
        bis = (n0 + n1)
        if bis.length < 1e-6:
            bis = n0
        bis.normalize()
        k = d / max(0.3, bis.dot(n0))
        q = p1 + bis * k
        out.append((q.x, q.y))
    return out


def geo_frame_prism(outer, inner, w0, w1):
    """Plate with a cut-out: outer and inner outlines (same vertex count, counter-clockwise) extruded along z."""
    n = len(outer)
    assert len(inner) == n
    verts = []
    for w in (w0, w1):
        verts += [(u, v, w) for u, v in outer]
        verts += [(u, v, w) for u, v in inner]
    o0, i0, o1, i1 = 0, n, 2 * n, 3 * n
    faces = []
    for k in range(n):
        k2 = (k + 1) % n
        faces.append((o0 + k, i0 + k, i0 + k2, o0 + k2))          # back face ring
        faces.append((o1 + k, o1 + k2, i1 + k2, i1 + k))          # front face ring
        faces.append((o0 + k, o0 + k2, o1 + k2, o1 + k))          # outer wall
        faces.append((i0 + k, i1 + k, i1 + k2, i0 + k2))          # inner wall (hole)
    return verts, faces


def geo_sweep(points, section, caps=True, closed=False, up=(0, 1, 0), scales=None):
    """Sweeps a 2D section (x, y) along a polyline (Unity space). The section's y follows `up` where possible.
    `scales` (optional, one (sx, sy) per point) changes the cross-section along the path."""
    pts = [Vector(p) for p in points]
    n = len(section)
    verts, faces, rings = [], [], []
    upv = Vector(up)
    for i, p in enumerate(pts):
        if closed:
            t = (pts[(i + 1) % len(pts)] - pts[i - 1]).normalized()
        elif i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            t = (pts[i] - pts[i - 1]).normalized()
        else:
            t = ((p - pts[i - 1]).normalized() + (pts[i + 1] - p).normalized()).normalized()
        ref = upv if abs(t.dot(upv)) < 0.97 else Vector((1, 0, 0))
        x = ref.cross(t).normalized()
        y = t.cross(x).normalized()
        # mitre: keep the section width across sharp corners
        mitre = 1.0
        if 0 < i < len(pts) - 1 and not closed:
            d0 = (p - pts[i - 1]).normalized()
            mitre = 1.0 / max(0.5, d0.dot(t))
        sx, sy = scales[i] if scales else (1.0, 1.0)
        ring = []
        for u, v in section:
            verts.append(tuple(p + x * (u * sx * mitre) + y * (v * sy)))
            ring.append(len(verts) - 1)
        rings.append(ring)
    links = list(zip(rings, rings[1:])) + ([(rings[-1], rings[0])] if closed else [])
    for a, b in links:
        faces += [(a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]) for k in range(n)]
    if caps and not closed:
        faces.append(tuple(reversed(rings[0])))
        faces.append(tuple(rings[-1]))
    return verts, faces


def rounded_rect(w, h, r, steps=3):
    """Closed outline (counter-clockwise) of a rounded rectangle centred on the origin."""
    r = min(r, w / 2 - 1e-4, h / 2 - 1e-4)
    pts = []
    for cx, cy, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180),
                       (w / 2 - r, -h / 2 + r, 270)):
        for i in range(steps + 1):
            a = math.radians(a0 + 90 * i / steps)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def chamfer_rect(w, h, c):
    """Octagon-like outline: rectangle with chamfered corners (counter-clockwise)."""
    c = min(c, w / 2 - 1e-4, h / 2 - 1e-4)
    x, y = w / 2, h / 2
    return [(x, -y + c), (x, y - c), (x - c, y), (-x + c, y), (-x, y - c), (-x, -y + c), (-x + c, -y), (x - c, -y)]


def circle(r, n=16, start=0.0):
    return [(r * math.cos(2 * math.pi * (k + start) / n), r * math.sin(2 * math.pi * (k + start) / n)) for k in range(n)]


def bezier(p0, p1, p2, p3, steps):
    p0, p1, p2, p3 = Vector(p0), Vector(p1), Vector(p2), Vector(p3)
    out = []
    for i in range(steps + 1):
        t = i / steps
        out.append((1 - t) ** 3 * p0 + 3 * (1 - t) ** 2 * t * p1 + 3 * (1 - t) * t * t * p2 + t ** 3 * p3)
    return out


def arc_points(r, a0, a1, y, n):
    return [polar(r, a0 + (a1 - a0) * i / n, y) for i in range(n + 1)]


# ------------------------------------------------------------------ parts
class Part:
    """One exported object. d = detail level (0 silhouette, 1 secondary, 2 fine); LODn keeps d <= 2 - n."""

    def __init__(self, model, name, coll, pivot=(0, 0, 0), props=None, collider=False):
        self.model, self.name, self.coll = model, name + SUFFIX, coll
        self.pivot = Vector(pivot)
        self.props = dict(props or {})
        self.collider = collider
        self.bm = bmesh.new()
        self.wear = self.bm.faces.layers.float.new("wear")
        self.colors = []
        self.obj = None
        self.mesh_transform = None
        model.parts.append(self)

    def _slot(self, c):
        if c not in PALETTE:
            raise KeyError("unknown colour " + c)
        if c not in self.colors:
            self.colors.append(c)
        return self.colors.index(c)

    def add(self, geo, m, color, bev=0.0, d=0, wear=0.0, angle=40.0, segments=1):
        if d > 2 - CUR_LOD:
            return self
        verts, faces = geo
        bm = self.bm
        mm = m if m is not None else Matrix.Identity(4)
        new = [bm.verts.new(B(mm @ Vector(v))) for v in verts]
        slot = self._slot(color)
        made = []
        for f in faces:
            try:
                face = bm.faces.new([new[i] for i in f])
            except ValueError:
                continue
            face.material_index = slot
            face[self.wear] = wear
            made.append(face)
        if made:
            bmesh.ops.recalc_face_normals(bm, faces=made)
        if bev > 0 and CUR_LOD == 0 and d < 2 and made and not self.collider:
            bm.normal_update()
            edges = {e for f in made for e in f.edges}
            sharp = [e for e in edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(angle)]
            if sharp:
                bmesh.ops.bevel(bm, geom=sharp, offset=bev, offset_type='OFFSET', segments=segments if CUR_LOD == 0 else 1,
                                profile=0.5, affect='EDGES', clamp_overlap=True, material=slot)
        return self

    # shapes (Unity space) ----------------------------------------------
    def box(self, pos, size, color, rot=(0, 0, 0), bev=None, d=0, m=None, wear=0.0, segments=1):
        bev = auto_bev(size) if bev is None else bev
        M = (m if m is not None else Matrix.Identity(4)) @ trs(pos, rot, size)
        return self.add(geo_box(), M, color, bev, d, wear, segments=segments)

    def beam(self, p0, p1, w, h, color, up=(0, 1, 0), bev=None, d=0, wear=0.0):
        bev = auto_bev((w, h)) if bev is None else bev
        return self.add(geo_box(), beam_matrix(p0, p1, w, h, up), color, bev, d, wear)

    def cyl(self, pos, r, h, color, n=16, rot=(0, 0, 0), r_top=None, bev=0.0, d=0, m=None, wear=0.0):
        rt = r if r_top is None else r_top
        prof = [(0, -h / 2), (r, -h / 2), (rt, h / 2), (0, h / 2)]
        M = (m if m is not None else Matrix.Identity(4)) @ trs(pos, rot)
        return self.add(geo_lathe(prof, seg(n)), M, color, bev, d, wear)

    def rod(self, p0, p1, r, color, n=8, bev=0.0, d=0, wear=0.0):
        p0, p1 = Vector(p0), Vector(p1)
        ln = (p1 - p0).length
        prof = [(0, 0), (r, 0), (r, ln), (0, ln)]
        return self.add(geo_lathe(prof, seg(n)), axis_matrix(p0, p1 - p0), color, bev, d, wear)

    def lathe(self, profile, color, pos=(0, 0, 0), n=24, closed=False, a0=0.0, a1=360.0, bev=0.0, d=0, m=None, wear=0.0,
              caps=True):
        k = n if (a1 - a0) >= 359.999 else max(1, int(round(n * (a1 - a0) / 360.0)))
        M = (m if m is not None else Matrix.Identity(4)) @ Matrix.Translation(Vector(pos))
        return self.add(geo_lathe(profile, seg(k) if (a1 - a0) >= 359.999 else max(1, int(round(seg(n) * (a1 - a0) / 360.0))),
                                  closed, a0, a1, caps), M, color, bev, d, wear)

    def ring(self, r0, r1, y0, y1, color, n=32, a0=0.0, a1=360.0, pos=(0, 0, 0), bev=0.0, d=0, wear=0.0, m=None):
        prof = [(r0, y0), (r1, y0), (r1, y1), (r0, y1)]
        return self.lathe(prof, color, pos, n, True, a0, a1, bev, d, m, wear)

    def prism(self, poly, w0, w1, color, m=None, bev=0.0, d=0, wear=0.0, segments=1):
        return self.add(geo_prism(poly, w0, w1), m, color, bev, d, wear, segments=segments)

    def frame_prism(self, outer, inset, w0, w1, color, m=None, bev=0.0, d=0, wear=0.0):
        """Plate with a real cut-out (lightening hole): outline `outer`, hole = outline inset by `inset`."""
        if CUR_LOD == 2:
            return self.prism(outer, w0, w1, color, m, 0, d, wear)
        inner = list(inset) if isinstance(inset, (list, tuple)) else poly_inset(outer, inset)
        return self.add(geo_frame_prism(outer, inner, w0, w1), m, color, bev, d, wear)

    def sweep(self, points, section, color, caps=True, closed=False, up=(0, 1, 0), bev=0.0, d=0, wear=0.0, scales=None):
        return self.add(geo_sweep(points, section, caps, closed, up, scales), None, color, bev, d, wear)

    def bolt(self, pos, normal, color="steel", r=0.05, h=0.04, d=2):
        """Hex bolt head on a surface (Unity space)."""
        n = Vector(normal).normalized()
        return self.add(geo_lathe([(0, 0), (r, 0), (r, h * 0.7), (r * 0.7, h), (0, h)], 6), axis_matrix(Vector(pos) - n * 0.01, n),
                        color, 0, d, 0.3)

    def hazard(self, p0, p1, w, n, y=0.03, d=1, m=None):
        """Alternating yellow / graphite stripes painted on a surface between two points."""
        p0, p1 = Vector(p0), Vector(p1)
        for i in range(n):
            a, b = p0.lerp(p1, i / n), p0.lerp(p1, (i + 1) / n)
            self.beam(a + Vector((0, y, 0)), b + Vector((0, y, 0)), w, 0.03, "hazard" if i % 2 == 0 else "graphite_dark",
                      bev=0, d=d, wear=0.5)
        return self

    # output ---------------------------------------------------------------
    def finish(self, root):
        bm = self.bm
        if not bm.verts:
            bm.free()
            return None
        if self.mesh_transform is not None:
            bm.transform(self.mesh_transform)
        bmesh.ops.dissolve_degenerate(bm, edges=list(bm.edges), dist=0.00005)
        loose = [v for v in bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(bm, geom=loose, context='VERTS')
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4], quad_method='BEAUTY', ngon_method='BEAUTY')
        piv = B(self.pivot)
        bmesh.ops.translate(bm, verts=bm.verts, vec=-piv)
        wear_faces = [f[self.wear] for f in bm.faces]
        if not self.collider:
            uv = bm.loops.layers.uv.new("UVMap")
            bm.normal_update()
            for f in bm.faces:
                n = f.normal
                ax = max(range(3), key=lambda i: abs(n[i]))
                for lp in f.loops:
                    c = lp.vert.co + piv
                    lp[uv].uv = (c.y, c.z) if ax == 0 else ((c.x, c.z) if ax == 1 else (c.x, c.y))
        mesh = bpy.data.meshes.new(self.name)
        bm.to_mesh(mesh)
        bm.free()
        obj = bpy.data.objects.new(self.name, mesh)
        self.coll.objects.link(obj)
        if self.collider:
            obj.display_type = 'WIRE'
            obj.hide_render = True
            obj["ph_collider"] = True
        else:
            for p in mesh.polygons:
                p.use_smooth = True
            mesh.set_sharp_from_angle(angle=math.radians(36))
            for c in self.colors:
                mesh.materials.append(material(c))
            attr = mesh.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
            cols = []
            for p in mesh.polygons:
                rgb = PALETTE[self.colors[p.material_index]][1]
                cols.extend((rgb[0], rgb[1], rgb[2], 1.0) * p.loop_total)
            attr.data.foreach_set("color_srgb", cols)
            mesh.color_attributes.active_color = attr
            mesh.color_attributes.render_color_index = 0
            fw = mesh.attributes.new("wear", 'FLOAT', 'FACE')
            fw.data.foreach_set("value", wear_faces)
        obj.parent = root
        obj.location = piv
        for k, v in self.props.items():
            obj[k] = v
        self.obj = obj
        return obj


def auto_bev(size):
    m = min(abs(s) for s in size)
    return 0.0 if m < 0.15 else min(m * 0.14, 0.09)


def beam_matrix(p0, p1, w, h, up=(0, 1, 0)):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    ln = d.length
    z = d.normalized()
    upv = Vector(up)
    if abs(z.dot(upv.normalized())) > 0.98:
        upv = Vector((1, 0, 0)) if abs(z.x) < 0.9 else Vector((0, 0, 1))
    x = upv.cross(z).normalized()
    y = z.cross(x).normalized()
    mid = (p0 + p1) / 2
    return Matrix(((x.x * w, y.x * h, z.x * ln, mid.x), (x.y * w, y.y * h, z.y * ln, mid.y),
                   (x.z * w, y.z * h, z.z * ln, mid.z), (0, 0, 0, 1)))


def axis_matrix(origin, axis):
    """Frame whose local +Y points along `axis` (lathes revolve around local Y)."""
    yv = Vector(axis).normalized()
    ref = Vector((0, 0, 1)) if abs(yv.z) < 0.9 else Vector((1, 0, 0))
    x = ref.cross(yv).normalized()
    z = x.cross(yv).normalized()
    m = Matrix((x, yv, z)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


class Model:
    def __init__(self, colls, root):
        self.parts, self.colls, self.root = [], colls, root

    def part(self, name, coll, pivot=(0, 0, 0), props=None):
        return Part(self, name, self.colls[coll], pivot, props)

    def col(self, name, pivot=(0, 0, 0), props=None):
        return Part(self, name, self.colls["COL"], pivot, props, collider=True)

    def col_box(self, name, pos, size, rot=(0, 0, 0), props=None):
        c = self.col(name, pos, props)
        c.add(geo_box(), trs(pos, rot, size), "graphite")
        return c

    def col_cyl(self, name, pos, r, h, n=16, props=None):
        c = self.col(name, pos, props)
        c.add(geo_lathe([(0, -.5), (.5, -.5), (.5, .5), (0, .5)], n), trs(pos, (0, 0, 0), (2 * r, h, 2 * r)), "graphite")
        return c


# ------------------------------------------------------------------ materials and textures
_TEX = {}


def texture(name):
    """Tileable texture generated by se5_textures.py (relative path in the .blend, so it resolves next to it)."""
    if name in _TEX:
        return _TEX[name]
    path = os.path.join(TEXTURES, name + ".png")
    img = bpy.data.images.get(name + ".png") or bpy.data.images.load(path, check_existing=True)
    img.colorspace_settings.name = 'Non-Color'
    _TEX[name] = img
    return img


def material(key):
    name, rgb, cls, rough, metal = PALETTE[key]
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    lin = tuple(srgb_to_linear(c) for c in rgb)
    mat.diffuse_color = (*lin, 1.0)
    mat.use_nodes = True
    nt = mat.node_tree
    nodes, links = nt.nodes, nt.links
    bsdf = nodes.get("Principled BSDF")
    bsdf.location = (300, 0)
    base = nodes.new("ShaderNodeRGB")
    base.name = base.label = "Grundfarbe"
    base.outputs[0].default_value = (*lin, 1.0)
    base.location = (-900, 200)
    col = nodes.new("ShaderNodeVertexColor")
    col.layer_name = "Col"
    col.location = (-900, -60)
    ao = nodes.new("ShaderNodeMath")
    ao.operation = 'MULTIPLY_ADD'
    ao.inputs[1].default_value = 0.7
    ao.inputs[2].default_value = 0.3
    links.new(col.outputs["Alpha"], ao.inputs[0])
    ao.location = (-700, -60)
    surf = nodes.new("ShaderNodeUVMap")
    surf.uv_map = "Surface"
    surf.location = (-1100, -300)
    sep = nodes.new("ShaderNodeSeparateXYZ")
    links.new(surf.outputs[0], sep.inputs[0])
    sep.location = (-900, -300)
    uvmap = nodes.new("ShaderNodeUVMap")
    uvmap.uv_map = "UVMap"
    uvmap.location = (-1300, -560)
    color_out = base.outputs[0]
    rough_out, metal_out = None, None
    if cls in (WORN_PAINT, PAINTED):
        # Paint wear: the edge / wear mask (Surface.v) against a grunge texture reveals bare steel.
        mapping = nodes.new("ShaderNodeMapping")
        mapping.inputs["Scale"].default_value = (1.8, 1.8, 1.8)
        links.new(uvmap.outputs[0], mapping.inputs[0])
        mapping.location = (-1100, -560)
        grunge = nodes.new("ShaderNodeTexImage")
        grunge.image = texture("SE_T_Grunge")
        links.new(mapping.outputs[0], grunge.inputs[0])
        grunge.location = (-900, -560)
        # chip where the edge / wear mask beats the grunge (mask 0 never chips)
        msk = nodes.new("ShaderNodeMath")
        msk.operation = 'MULTIPLY'
        msk.inputs[1].default_value = 0.45
        links.new(sep.outputs["Y"], msk.inputs[0])
        msk.location = (-800, -300)
        thr = nodes.new("ShaderNodeMath")
        thr.operation = 'SUBTRACT'
        links.new(msk.outputs[0], thr.inputs[0])
        links.new(grunge.outputs["Color"], thr.inputs[1])
        thr.location = (-650, -400)
        chip = nodes.new("ShaderNodeMapRange")
        chip.inputs["From Min"].default_value = 0.0
        chip.inputs["From Max"].default_value = 0.06
        links.new(thr.outputs[0], chip.inputs["Value"])
        chip.location = (-450, -400)
        if cls == PAINTED:
            # Clean look (user decision, ENTSCHEIDUNGEN.md #139): the chip network stays editable but is off.
            chip.inputs["To Max"].default_value = PAINT_WEAR
        mix = nodes.new("ShaderNodeMix")
        mix.data_type = 'RGBA'
        mix.inputs["B"].default_value = (*(srgb_to_linear(c) for c in hexc("#9EA3A8")), 1.0)
        links.new(chip.outputs[0], mix.inputs["Factor"])
        links.new(base.outputs[0], mix.inputs["A"])
        mix.location = (-250, 150)
        color_out = mix.outputs["Result"]
        rmix = nodes.new("ShaderNodeMapRange")
        rmix.inputs["To Min"].default_value = rough
        rmix.inputs["To Max"].default_value = 0.32
        links.new(chip.outputs[0], rmix.inputs["Value"])
        rmix.location = (-250, -200)
        rough_out = rmix.outputs[0]
        mmix = nodes.new("ShaderNodeMapRange")
        mmix.inputs["To Min"].default_value = metal
        mmix.inputs["To Max"].default_value = 1.0
        links.new(chip.outputs[0], mmix.inputs["Value"])
        mmix.location = (-250, -350)
        metal_out = mmix.outputs[0]
        # fine paint texture and seams as bump
        seams = nodes.new("ShaderNodeTexImage")
        seams.image = texture("SE_T_PanelSeams")
        smap = nodes.new("ShaderNodeMapping")
        smap.inputs["Scale"].default_value = (0.35, 0.35, 0.35)
        links.new(uvmap.outputs[0], smap.inputs[0])
        links.new(smap.outputs[0], seams.inputs[0])
        smap.location = (-1100, -800)
        seams.location = (-900, -800)
        bump = nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = 0.25
        bump.inputs["Distance"].default_value = 0.004
        links.new(seams.outputs["Color"], bump.inputs["Height"])
        bump.location = (0, -560)
        links.new(bump.outputs[0], bsdf.inputs["Normal"])
    elif cls == ANTI_SLIP:
        mapping = nodes.new("ShaderNodeMapping")
        mapping.inputs["Scale"].default_value = (2.2, 2.2, 2.2)
        links.new(uvmap.outputs[0], mapping.inputs[0])
        mapping.location = (-1100, -560)
        tread = nodes.new("ShaderNodeTexImage")
        tread.image = texture("SE_T_AntiSlip")
        links.new(mapping.outputs[0], tread.inputs[0])
        tread.location = (-900, -560)
        bump = nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = 0.6
        bump.inputs["Distance"].default_value = 0.01
        links.new(tread.outputs["Color"], bump.inputs["Height"])
        bump.location = (0, -560)
        links.new(bump.outputs[0], bsdf.inputs["Normal"])
        # walkway wear (Surface.v): polished, lighter paths
        lighten = nodes.new("ShaderNodeMix")
        lighten.data_type = 'RGBA'
        lighten.blend_type = 'SCREEN'
        lighten.inputs["B"].default_value = (0.16, 0.16, 0.17, 1)
        links.new(sep.outputs["Y"], lighten.inputs["Factor"])
        links.new(base.outputs[0], lighten.inputs["A"])
        lighten.location = (-250, 150)
        color_out = lighten.outputs["Result"]
        rmix = nodes.new("ShaderNodeMapRange")
        rmix.inputs["To Min"].default_value = rough
        rmix.inputs["To Max"].default_value = 0.55
        links.new(sep.outputs["Y"], rmix.inputs["Value"])
        rmix.location = (-250, -200)
        rough_out = rmix.outputs[0]
    elif cls == METAL:
        brushed = nodes.new("ShaderNodeTexImage")
        brushed.image = texture("SE_T_Brushed")
        bmap = nodes.new("ShaderNodeMapping")
        bmap.inputs["Scale"].default_value = (1.5, 1.5, 1.5)
        links.new(uvmap.outputs[0], bmap.inputs[0])
        links.new(bmap.outputs[0], brushed.inputs[0])
        bmap.location = (-1100, -560)
        brushed.location = (-900, -560)
        rr = nodes.new("ShaderNodeMapRange")
        rr.inputs["To Min"].default_value = rough - 0.08
        rr.inputs["To Max"].default_value = rough + 0.1
        links.new(brushed.outputs["Color"], rr.inputs["Value"])
        rr.location = (-250, -200)
        rough_out = rr.outputs[0]
    shade = nodes.new("ShaderNodeMix")
    shade.data_type = 'RGBA'
    shade.blend_type = 'MULTIPLY'
    shade.inputs["Factor"].default_value = 1.0
    links.new(color_out, shade.inputs["A"])
    links.new(ao.outputs[0], shade.inputs["B"])
    shade.location = (0, 200)
    links.new(shade.outputs["Result"], bsdf.inputs["Base Color"])
    if rough_out:
        links.new(rough_out, bsdf.inputs["Roughness"])
    else:
        bsdf.inputs["Roughness"].default_value = rough
    if metal_out:
        links.new(metal_out, bsdf.inputs["Metallic"])
    else:
        bsdf.inputs["Metallic"].default_value = metal
    if key in EMISSION:
        bsdf.inputs["Emission Color"].default_value = (*lin, 1.0)
        bsdf.inputs["Emission Strength"].default_value = EMISSION[key]
    if key == "glass":
        bsdf.inputs["Alpha"].default_value = 0.55
        mat.surface_render_method = 'BLENDED'
    if key == "field":
        bsdf.inputs["Alpha"].default_value = 0.22
        bsdf.inputs["Base Color"].default_value = (*lin, 1.0)
        mat.surface_render_method = 'BLENDED'
        mat.use_backface_culling = False
    mat["ph_field_finish_class"] = cls + 1
    return mat


# ------------------------------------------------------------------ surface bake (AO, classes, edge / wear)
def _hemisphere(n):
    dirs = []
    golden = math.pi * (3 - math.sqrt(5))
    for i in range(n):
        z = 1 - (i + 0.5) / n
        r = math.sqrt(max(0, 1 - z * z))
        a = i * golden
        dirs.append(Vector((math.cos(a) * r, math.sin(a) * r, max(0.08, z))).normalized())
    return dirs


def bake_surface(objs, reach=1.2, rays=14, strength=0.85):
    """Vertex AO into the alpha of "Col", class + edge / wear mask into the UV set "Surface"."""
    meshes = [o for o in objs if o.type == 'MESH' and not o.get("ph_collider")]
    verts, polys = [], []
    for o in meshes:
        mw = o.matrix_world
        base = len(verts)
        verts.extend(mw @ v.co for v in o.data.vertices)
        polys.extend([base + i for i in p.vertices] for p in o.data.polygons)
    bvh = BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=0.0)
    dirs = _hemisphere(rays)
    for o in meshes:
        me = o.data
        mw = o.matrix_world
        rot = mw.to_3x3().normalized()
        ao = []
        for v in me.vertices:
            p = mw @ v.co
            n = (rot @ v.normal).normalized()
            t = n.orthogonal().normalized()
            b = n.cross(t)
            hit = 0.0
            origin = p + n * 0.004
            for d in dirs:
                w = t * d.x + b * d.y + n * d.z
                loc, _, _, dist = bvh.ray_cast(origin, w, reach)
                if loc is not None:
                    hit += 1 - (dist / reach) * 0.6
            ao.append(max(0.0, 1 - strength * hit / len(dirs)))
        bm = bmesh.new()
        bm.from_mesh(me)
        edge = [0.0] * len(bm.verts)
        for e in bm.edges:
            if len(e.link_faces) != 2 or not e.is_convex:
                continue
            k = min(1.0, max(0.0, (e.calc_face_angle(0) - math.radians(20)) / math.radians(45)))
            for v in e.verts:
                edge[v.index] = max(edge[v.index], k)
        bm.free()
        loops = me.loops
        vidx = [0] * len(loops)
        loops.foreach_get("vertex_index", vidx)
        col = me.color_attributes.get("Col")
        data = [0.0] * (len(loops) * 4)
        col.data.foreach_get("color_srgb", data)
        for i, vi in enumerate(vidx):
            data[i * 4 + 3] = ao[vi]
        col.data.foreach_set("color_srgb", data)
        classes = []
        for m in me.materials:
            key = next(k for k, v in PALETTE.items() if v[0] == m.name)
            classes.append(PALETTE[key][2])
        wear = [0.0] * len(me.polygons)
        if "wear" in me.attributes:
            me.attributes["wear"].data.foreach_get("value", wear)
        uv = me.uv_layers.new(name="Surface")
        flat = []
        for poly in me.polygons:
            cls = classes[poly.material_index]
            for li in range(poly.loop_start, poly.loop_start + poly.loop_total):
                vi = vidx[li]
                if cls == ANTI_SLIP:
                    mask = wear[poly.index]
                else:
                    mask = min(1.0, edge[vi] * 0.65 + wear[poly.index] * (0.4 + 0.6 * edge[vi]))
                flat.extend((cls + 1, mask))
        uv.data.foreach_set("uv", flat)
        me.uv_layers.active = me.uv_layers["UVMap"]


# ------------------------------------------------------------------ scene helpers
def get_coll(name, parent):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        parent.children.link(c)
    return c


def clear_all():
    for coll in (bpy.data.objects, bpy.data.meshes, bpy.data.materials, bpy.data.cameras, bpy.data.lights,
                 bpy.data.images, bpy.data.actions):
        for item in list(coll):
            if coll is bpy.data.images and item.name in ("Render Result", "Viewer Node"):
                continue
            coll.remove(item)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for ng in list(bpy.data.node_groups):
        bpy.data.node_groups.remove(ng)
    _TEX.clear()
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 1.0


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons) if o.type == 'MESH' else 0


def import_reference(scene):
    """Imports the v4 FBX 1:1 into REF_SpaceElevator_v4 (never exported, hidden in the viewport)."""
    coll = get_coll("REF_SpaceElevator_v4", scene.collection)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=REF_FBX, use_custom_props=True, axis_forward='-Z', axis_up='Y',
                             global_scale=1.0, bake_space_transform=True)
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        for c in list(o.users_collection):
            c.objects.unlink(o)
        coll.objects.link(o)
        o.name = "REF_" + o.name
        o["ph_reference"] = True
    for m in {s.material for o in new if o.type == 'MESH' for s in o.material_slots if s.material}:
        if not m.name.startswith("REF_"):
            m.name = "REF_" + m.name
    bpy.context.view_layer.update()
    return coll


def _bounds_unity(o):
    lo = Vector((1e9, 1e9, 1e9))
    hi = -lo
    for c in o.bound_box:
        w = U(o.matrix_world @ Vector(c))
        lo = Vector((min(lo[i], w[i]) for i in range(3)))
        hi = Vector((max(hi[i], w[i]) for i in range(3)))
    return lo, hi


def measure_reference(coll):
    """Measures the imported v4 model (Unity space, metres)."""
    objs = {o.name[4:]: o for o in coll.objects}

    def bb(name):
        o = objs.get(name)
        return _bounds_unity(o) if o else None

    def piv(name):
        o = objs.get(name)
        return [round(c, 3) for c in U(o.matrix_world.translation)] if o else None

    out = {"objects": {}}
    for name, o in sorted(objs.items()):
        if o.type != 'MESH':
            continue
        lo, hi = _bounds_unity(o)
        out["objects"][name] = {"pivot": piv(name), "min": [round(c, 3) for c in lo], "max": [round(c, 3) for c in hi]}
    plat = bb("SE_Platform")
    seg_a = bb("SE_Tower_SegmentA_01")
    seg_b = bb("SE_Tower_SegmentB_03")
    cabin = bb("SE_Cabin")
    base = bb("SE_Tower_Base")
    crown = bb("SE_Tower_Crown")
    segs = sorted(objs[n].matrix_world.translation.z for n in objs if n.startswith("SE_Tower_Segment"))
    con = bb("SE_Bridge_Connector")
    conb = bb("SE_BridgeB_Connector")
    rail = bb("SE_Platform_Railing")
    shaft = bb("COL_Tower_Shaft")
    s = {
        "deck_top_y": round(piv("SE_Platform")[1], 3),
        "platform_radius": round(max(plat[1].x, -plat[0].x), 3),
        "platform_bottom_y": round(plat[0].y, 3),
        "railing_top_y": round(rail[1].y, 3),
        "mast_diameter_segment_A": round(seg_a[1].x - seg_a[0].x, 3),
        "mast_diameter_segment_B_service_ring": round(seg_b[1].x - seg_b[0].x, 3),
        "segment_height": round(segs[1] - segs[0], 3),
        "segment_count": len(segs),
        "first_segment_y": round(segs[0], 3),
        "tower_base_diameter": round(base[1].x - base[0].x, 3),
        "tower_base_top_y": round(base[1].y, 3),
        "crown_bottom_y": round(crown[0].y, 3),
        "crown_top_y": round(crown[1].y, 3),
        "crown_diameter": round(crown[1].x - crown[0].x, 3),
        "cabin_diameter": round(cabin[1].x - cabin[0].x, 3),
        "cabin_height": round(cabin[1].y - cabin[0].y, 3),
        "cabin_bottom_y": round(cabin[0].y, 3),
        "shaft_collider_diameter": round(shaft[1].x - shaft[0].x, 3),
        "cabin_radial_clearance_to_shaft_collider": round((shaft[1].x - shaft[0].x) / 2 - (cabin[1].x - cabin[0].x) / 2, 3),
        "ramp_connector_main": {"pivot": piv("SE_Bridge_Connector"), "z_from": round(con[0].z, 3), "z_to": round(con[1].z, 3),
                                "width": round(con[1].x - con[0].x, 3), "top_y": round(con[1].y, 3)},
        "ramp_connector_rear": {"pivot": piv("SE_BridgeB_Connector"), "z_from": round(conb[0].z, 3), "z_to": round(conb[1].z, 3)},
        "straight_pivot": piv("SE_Bridge_Straight"),
        "ramp_pivot": piv("SE_Bridge_Ramp"),
        "cabin_pivot": piv("SE_Cabin"),
        "gate_pivot": piv("SE_Cabin_Gate"),
        "crown_ring_pivot": piv("SE_Tower_CrownRing"),
        "tether_pivot": piv("SE_Tether"),
        "ports": len([n for n in objs if n.startswith("SE_Port_") and n.count("_") == 2]),
        "slots": len([n for n in objs if n.startswith("SE_Slot_")]),
        "legs": len([n for n in objs if n.startswith("SE_Leg_") and n.count("_") == 2]),
    }
    out["summary"] = s
    return out


def random_seed(k):
    random.seed(k)


def rframe(a, r=0.0, y=0.0):
    """Frame at polar(r, a, y): local x points away from the tower, y up, z tangential (x cross y)."""
    return frame(polar(r, a, y), polar(1, a), (0, 1, 0))


def yflip_frame(origin=(0, 0, 0)):
    """Maps a prism outline drawn in (x, z) and extruded along local z onto world (x, z) extruded along y."""
    m = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    m.translation = Vector(origin)
    return m


def unity_rotation_y(deg):
    """A rotation about Unity Y as the equivalent matrix in Blender space (for mesh_transform)."""
    ex, ey, ez = B((1, 0, 0)), B((0, 1, 0)), B((0, 0, 1))
    C = Matrix(((ex.x, ey.x, ez.x, 0), (ex.y, ey.y, ez.y, 0), (ex.z, ey.z, ez.z, 0), (0, 0, 0, 1)))
    R = Matrix.Rotation(math.radians(deg), 4, 'Y')
    return C @ R @ C.inverted()


def path_frames(points, up=(0, 1, 0)):
    """(point, tangent, x, y) along a polyline, the same frames geo_sweep uses (x = up cross t, y = t cross x)."""
    pts = [Vector(p) for p in points]
    upv = Vector(up)
    out = []
    for i, p in enumerate(pts):
        if i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            t = (pts[i] - pts[i - 1]).normalized()
        else:
            t = ((p - pts[i - 1]).normalized() + (pts[i + 1] - p).normalized()).normalized()
        ref = upv if abs(t.dot(upv)) < 0.97 else Vector((1, 0, 0))
        x = ref.cross(t).normalized()
        y = t.cross(x).normalized()
        out.append((p, t, x, y))
    return out


def basis(origin, x, y, z):
    """Matrix with the given column vectors (not necessarily right-handed) and translation."""
    m = Matrix((Vector(x), Vector(y), Vector(z))).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


EXPORT_SLOTS = ("SE_Finish", "SE_Glow", "SE_Field", "SE_PortTint")


def export_slot(mat_name):
    """Material slot of the exported FBX: the game shades everything from vertex colour + class UV, so all opaque
    paint shares one slot (one draw call per part); emissive, see-through and tinted parts keep their own."""
    if mat_name.startswith("SE_Glow"):
        return "SE_Glow"
    if mat_name.startswith("SE_Field"):
        return "SE_Field"
    if mat_name == "SE_PortTint":
        return "SE_PortTint"
    return "SE_Finish"


def collapse_for_export(objs):
    """Swaps each mesh to a copy with merged export slots; returns the list to restore afterwards."""
    slot_mats = {}
    for n in EXPORT_SLOTS:
        m = bpy.data.materials.get(n) or bpy.data.materials.new(n)
        m["ph_export_slot"] = True
        slot_mats[n] = m
    restore = []
    for o in objs:
        if o.type != 'MESH' or not o.data.materials:
            continue
        src = o.data
        new_names = []
        for m in src.materials:
            n = export_slot(m.name if m else "")
            if n not in new_names:
                new_names.append(n)
        remap = [new_names.index(export_slot(m.name if m else "")) for m in src.materials]
        me = src.copy()
        me.materials.clear()
        for n in new_names:
            me.materials.append(slot_mats[n])
        idx = [0] * len(me.polygons)
        me.polygons.foreach_get("material_index", idx)
        me.polygons.foreach_set("material_index", [remap[i] for i in idx])
        restore.append((o, src))
        o.data = me
    return restore


def restore_after_export(restore):
    for o, src in restore:
        tmp = o.data
        o.data = src
        bpy.data.meshes.remove(tmp)
    for n in EXPORT_SLOTS:
        m = bpy.data.materials.get(n)
        if m and m.users == 0:
            bpy.data.materials.remove(m)
