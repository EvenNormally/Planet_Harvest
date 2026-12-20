"""Planet Harvest · character kit (Blender 5.x, headless), on top of Tools/Blender/werkzeuge/werkzeug_kit.py.

Builds the four playable miners (reference Docs/Art/Referenzen/Referenz_Charaktere.png) as ONE skinned mesh per level of
detail on a shared humanoid skeleton:

  * every coordinate in the build scripts is UNITY space (metres, x right, y up, z forward = the way the miner looks);
    B() of the tool kit mirrors it into Blender and Unity's importer (bakeAxisConversion) mirrors it back;
  * feet on y = 0, the game puts the model 1.1 m below the player's capsule centre;
  * every piece is weighted rigidly to one bone (or blended between two along y); pieces overlap at the joints so a
    bent joint never opens a gap;
  * colours are vertex colours ("Col", sRGB, alpha = baked AO) with the Field Finish class in the UV set "Surface";
  * material slots (= draws): PH_finish (the whole suit), PH_glow_lamp (lamps), PH_visor (black visor with the pixel
    face, UV0 = visor coordinates), PH_pack (ore lumps and fill gauge, UV0 = lump / segment code), PH_glass (pack windows);
  * faceted look: flat shading everywhere but on the visor and the glass.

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
    "cream": (hexc("#D9C3A0"), PAINTED),
    "cream_dark": (hexc("#B9A07C"), PAINTED),
    "strap": (hexc("#4B4039"), PAINTED),
    "strap_dark": (hexc("#3A312C"), PAINTED),
    "glove": (hexc("#4A4440"), PAINTED),
    "glove_dark": (hexc("#38332F"), PAINTED),
    "boot": (hexc("#463C36"), PAINTED),
    "sole": (hexc("#CDB48D"), PAINTED),
    "frame": (hexc("#2E2A28"), PAINTED),
    "pack": (hexc("#4D4540"), PAINTED),
    "visor_rim": (hexc("#1E1C1B"), PAINTED),
    "visor": (hexc("#0B0C0E"), GLASS),
    "lamp": (hexc("#FFF1B8"), CRYSTAL),
    "glow_cyan": (hexc("#38E8F2"), CRYSTAL),
    "lump": (hexc("#9A5A34"), MATTE),
    "glass": (hexc("#9FD8E6"), GLASS),
}

# slot name -> Blender material
SLOTS = ("PH_finish", "PH_glow_lamp", "PH_visor", "PH_pack", "PH_glass")
FLAT_SLOTS = {"PH_finish", "PH_glow_lamp", "PH_pack"}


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
    pts = []
    for k in range(n):
        t = 2 * math.pi * (k + offset) / n
        c, s = math.cos(t), math.sin(t)
        pts.append((w / 2 * math.copysign(abs(c) ** (2 / e), c), d / 2 * math.copysign(abs(s) ** (2 / e), s)))
    return pts


# ------------------------------------------------------------------ geometry builders -> (verts, faces[, uvs])
def loft(sections, n, cap0="flat", cap1="flat"):
    """Rings of superellipse sections along local +Y.
    sections: (y, w, d, e[, cx, cz]); cap: "flat", None, or a number = a pole at that local y."""
    verts, faces, rings = [], [], []
    for s in sections:
        y, w, d, e = s[:4]
        cx = s[4] if len(s) > 4 else 0.0
        cz = s[5] if len(s) > 5 else 0.0
        ring = []
        for x, z in superellipse(w, d, e, n):
            verts.append((cx + x, y, cz + z))
            ring.append(len(verts) - 1)
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        faces += [(a[k], b[k], b[(k + 1) % n], a[(k + 1) % n]) for k in range(n)]
    for cap, ring, sign, s in ((cap0, rings[0], -1, sections[0]), (cap1, rings[-1], 1, sections[-1])):
        if cap == "flat":
            faces.append(tuple(ring) if sign < 0 else tuple(reversed(ring)))
        elif cap is not None:
            # pole at local y = cap (domes, rounded ends)
            cx = s[4] if len(s) > 4 else 0.0
            cz = s[5] if len(s) > 5 else 0.0
            verts.append((cx, float(cap), cz))
            p = len(verts) - 1
            if sign < 0:
                faces += [(ring[(k + 1) % n], ring[k], p) for k in range(n)]
            else:
                faces += [(ring[k], ring[(k + 1) % n], p) for k in range(n)]
    return verts, faces


def dome(rx, ry, rz, n, rings, lat0=-90.0, lat1=90.0, cap0="flat"):
    """Ellipsoid (or a latitude band of it) centred on the origin, axis +Y. Full ends close with poles."""
    sections = []
    for i in range(rings + 1):
        lat = math.radians(lerp(lat0, lat1, i / rings))
        c = math.cos(lat)
        if c < 1e-3:
            continue
        sections.append((ry * math.sin(lat), 2 * rx * c, 2 * rz * c, 2.0))
    c0 = -ry if lat0 <= -89.9 else cap0
    c1 = ry if lat1 >= 89.9 else "flat"
    return loft(sections, n, c0, c1)


def rbox(w, h, d, n=12, e=5.0, rows=None, taper=1.0, radius=0.3):
    """Rounded box along +Y (centred): superellipse sections (exponent e rounds the vertical edges), the top and
    bottom edges rounded with `radius` (share of the smallest size) over `rows` steps; `taper` scales the top."""
    rows = max(1, rows or 2)
    rr = min(w, h, d) * radius
    sections = []
    for end_sign in (-1, 1):
        steps = range(rows + 1) if end_sign < 0 else range(rows, -1, -1)
        for i in steps:
            th = math.pi / 2 * i / rows
            y = end_sign * (h / 2 - rr * (1 - math.cos(th)))
            inset = rr * (1 - math.sin(th))
            sc = lerp(1.0, taper, (y + h / 2) / h)
            sections.append((y, max(0.002, (w - 2 * inset) * sc), max(0.002, (d - 2 * inset) * sc), e))
    # drop duplicate middle rings
    clean = [sections[0]]
    for s in sections[1:]:
        if abs(s[0] - clean[-1][0]) > 1e-6:
            clean.append(s)
    return loft(clean, n, "flat", "flat")


def sweep(points, section, caps=True):
    return K.geo_sweep(points, section, caps)


def rect_section(w, t):
    return [(-t / 2, -w / 2), (t / 2, -w / 2), (t / 2, w / 2), (-t / 2, w / 2)]


def transform(geo, m):
    verts, faces = geo[0], geo[1]
    return [tuple(m @ Vector(v)) for v in verts], faces


# ------------------------------------------------------------------ the mesh accumulator
class Mesher:
    """Collects pieces in Unity space with colour, slot, bone weights, flat/smooth and optional UV0."""

    def __init__(self, palette, lod):
        self.palette = palette
        self.lod = lod
        self.verts = []        # Unity space
        self.weights = []      # per vertex {bone: weight}
        self.faces = []        # (vertex tuple, colour, slot, smooth)
        self.uv = {}           # (face index, corner) -> (u, v)
        self.vuv = {}          # vertex -> (u, v) (simpler: per-vertex UV0)

    def seg(self, n, low=6):
        """Round segment count for this level of detail."""
        f = (1.0, 0.6, 0.38)[self.lod]
        return max(low, int(round(n * f / 2)) * 2)

    def add(self, geo, color, bone, matrix=None, slot="PH_finish", smooth=None, uv=None, blend=None):
        """smooth: None = smooth by angle (curves soft, edges over SHARP_ANGLE crisp), True = all smooth,
        False = faceted (ore lumps). geo = (verts, faces); `bone` a bone name, or a function(Unity point) -> {bone: weight}; `uv` optional
        function(vertex index in geo, Unity point) -> (u, v)."""
        if color not in self.palette:
            raise KeyError("unknown colour " + color)
        m = matrix if matrix is not None else Matrix.Identity(4)
        base = len(self.verts)
        for i, v in enumerate(geo[0]):
            p = m @ Vector(v)
            self.verts.append(p)
            w = bone(p) if callable(bone) else {bone: 1.0}
            self.weights.append(w)
            if uv:
                self.vuv[base + i] = uv(i, p)
        for f in geo[1]:
            self.faces.append((tuple(base + i for i in f), color, slot, smooth))
        return base

    # --- convenience shapes
    def loft(self, sections, n, color, bone, matrix=None, cap0="flat", cap1="flat", **kw):
        return self.add(loft(sections, self.seg(n), cap0, cap1), color, bone, matrix, **kw)

    def rbox(self, size, color, bone, matrix=None, n=12, e=5.0, rows=2, taper=1.0, radius=0.3, **kw):
        w, h, d = size
        rows = rows if self.lod == 0 else 1
        return self.add(rbox(w, h, d, self.seg(n, 8), e, rows, taper, radius), color, bone, matrix, **kw)

    def dome(self, radii, color, bone, matrix=None, n=16, rings=6, lat0=-90.0, lat1=90.0, **kw):
        rings = max(3, int(round(rings * (1.0, 0.7, 0.5)[self.lod])))
        return self.add(dome(radii[0], radii[1], radii[2], self.seg(n), rings, lat0, lat1), color, bone, matrix, **kw)

    def tube(self, a, b, r0, r1, color, bone, n=12, forward=(0, 0, 1), e=2.0, rows=1, cap0="flat", cap1="flat", **kw):
        a, b = Vector(a), Vector(b)
        length = (b - a).length
        sections = [(length * i / rows, 2 * lerp(r0, r1, i / rows), 2 * lerp(r0, r1, i / rows), e) for i in range(rows + 1)]
        return self.loft(sections, n, color, bone, frame_y(a, b - a, forward), cap0, cap1, **kw)

    def limb(self, a, b, profile, color, bone, n=10, e=2.3, forward=(0, 0, 1), cap0="flat", cap1="flat", **kw):
        """One clean faceted limb from a to b; profile = [(t 0..1, radius x, radius z)]."""
        a, b = Vector(a), Vector(b)
        length = (b - a).length
        sections = [(length * t, 2 * rx, 2 * rz, e) for t, rx, rz in profile]
        return self.loft(sections, n, color, bone, frame_y(a, b - a, forward), cap0, cap1, **kw)

    def strip(self, points, width, thick, color, bone, **kw):
        return self.add(sweep(points, rect_section(width, thick)), color, bone, **kw)

    def triangles(self):
        return sum(len(f[0]) - 2 for f in self.faces)

    # --- output
    def build(self, name, rig, materials):
        return self._build_mesh(name, rig, materials)

    def _build_mesh(self, name, rig, materials):
        bm = bmesh.new()
        colour_layer = bm.faces.layers.int.new("colour")
        colours = sorted({c for _, c, _, _ in self.faces})
        cindex = {c: i for i, c in enumerate(colours)}
        bverts = [bm.verts.new(B(p)) for p in self.verts]
        bm.verts.ensure_lookup_table()
        slot_index = {s: i for i, s in enumerate(SLOTS)}
        made = []
        face_mode = {}
        for vs, color, slot, smooth_face in self.faces:
            try:
                f = bm.faces.new([bverts[i] for i in vs])
            except ValueError:
                continue
            f.material_index = slot_index[slot]
            face_mode[f] = smooth_face
            f[colour_layer] = cindex[color]
            made.append(f)
        bmesh.ops.recalc_face_normals(bm, faces=made)
        # rounded look: smooth shading, crisp only where two faces meet at a real edge (and around faceted pieces)
        for f in made:
            f.smooth = face_mode[f] is not False
        for e in bm.edges:
            if len(e.link_faces) != 2:
                continue
            a, b = e.link_faces
            if not a.smooth or not b.smooth:
                e.smooth = False
            elif face_mode.get(a) is True and face_mode.get(b) is True:
                e.smooth = True
            else:
                e.smooth = e.calc_face_angle(0.0) < SHARP_ANGLE
        big = [f for f in bm.faces if len(f.verts) > 4]
        if big:
            bmesh.ops.triangulate(bm, faces=big, quad_method='BEAUTY', ngon_method='BEAUTY')
        uv0 = bm.loops.layers.uv.new("UVMap")
        for f in bm.faces:
            for loop in f.loops:
                loop[uv0].uv = self.vuv.get(loop.vert.index, (0.0, 0.0))
        mesh = bpy.data.meshes.new(name)
        bm.to_mesh(mesh)
        face_colour = [0] * len(mesh.polygons)
        bm.faces.ensure_lookup_table()
        for i, f in enumerate(bm.faces):
            face_colour[i] = f[colour_layer]
        bm.free()
        for s in SLOTS:
            mesh.materials.append(materials[s])
        # vertex colours (sRGB) per corner
        attr = mesh.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
        cols = []
        classes = []
        for i, poly in enumerate(mesh.polygons):
            rgb, cls = self.palette[colours[face_colour[i]]]
            cols.extend((rgb[0], rgb[1], rgb[2], 1.0) * poly.loop_total)
            classes.extend([cls] * poly.loop_total)
        attr.data.foreach_set("color_srgb", cols)
        mesh.color_attributes.active_color = attr
        mesh.color_attributes.render_color_index = 0
        surface = mesh.uv_layers.new(name="Surface")
        flat = []
        for c in classes:
            flat.extend((c + 1.0, 0.0))
        surface.data.foreach_set("uv", flat)
        mesh.uv_layers.active = mesh.uv_layers[0]
        mesh.uv_layers[0].active_render = True
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        # vertex groups (vertex order is kept by bmesh for created verts)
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


SHARP_ANGLE = math.radians(46.0)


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
            bsdf.inputs["Roughness"].default_value = 0.62
            if s == "PH_glow_lamp":
                nt.links.new(attr.outputs["Color"], bsdf.inputs["Emission Color"])
                bsdf.inputs["Emission Strength"].default_value = 3.0
            if s == "PH_pack":
                # preview: lumps and the lit gauge both glow a little (Unity's pack shader drives them by fill)
                nt.links.new(attr.outputs["Color"], bsdf.inputs["Emission Color"])
                bsdf.inputs["Emission Strength"].default_value = 0.15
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
    "ToolSocket": "Hand_R",
    "UpperLeg_L": "Hips", "LowerLeg_L": "UpperLeg_L", "Foot_L": "LowerLeg_L", "Toe_L": "Foot_L",
    "UpperLeg_R": "Hips", "LowerLeg_R": "UpperLeg_R", "Foot_R": "LowerLeg_R", "Toe_R": "Foot_R",
}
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
    """pose: bone -> (rx, ry, rz) degrees in the bone's local frame; "Root@" -> Unity offset of the root."""
    clear_pose(rig)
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
    """clips: [(name, frames, loop, function(t in 0..1) -> pose dict)]. One action per clip, kept on NLA tracks."""
    rig.animation_data_create()
    made = []
    for name, frames, loop, fn in clips:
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
        made.append({"name": name, "frames": frames, "loop": loop})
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
    r.engine = 'BLENDER_EEVEE'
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
    bg.inputs[0].default_value = (0.62, 0.64, 0.68, 1)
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
    for name, energy, rot in (("Key", 4.2, (42, 0, 32)), ("Fill", 0.9, (65, 0, -70)), ("Rim", 2.0, (115, 0, 190))):
        if bpy.data.objects.get(name):
            continue
        data = bpy.data.lights.new(name, 'SUN')
        data.energy = energy
        data.angle = math.radians(8)
        o = bpy.data.objects.new(name, data)
        scene.collection.objects.link(o)
        o.rotation_euler = tuple(math.radians(a) for a in rot)
    try:
        scene.eevee.use_shadows = True
    except AttributeError:
        pass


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
