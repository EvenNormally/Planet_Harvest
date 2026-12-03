"""Planet Harvest · hand tool kit v3 (Blender 5.1, stand-alone).

Builds the 13 hand tools from scratch after the reference sheets in Werkzeuge/bilder_neu. Same conventions as the
v2 pipeline (BlenderExports/README.md, ph_lib.py), so the FBX files replace the old ones 1:1:

  * all coordinates in the tool scripts are UNITY space: metres, x right, y up, z forward (working direction);
    pivot = grip. They are mirrored into Blender's Z-up space when a mesh is written and the FBX export
    (-Z forward, Y up, apply transform) turns them back, so Unity shows exactly the numbers of the script;
  * every colour is a material "PH_<colour>" AND a vertex colour "Col" (sRGB); the game renders every slot with the
    shared vertex-colour Field Finish, glow slots (PH_glow_*) with its emissive variant;
  * second UV set "Surface": u = Field Finish material class + 1, v = convex edge mask; alpha of "Col" = baked AO;
  * moving parts are separate objects (direct children of the root) with their pivot on the rotation axis;
  * one baked take with timeline markers; the clip ranges go to manifest.json and from there into the Unity importer.
"""
import json
import math
import os

import bmesh
import bpy
from mathutils import Euler, Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

FPS = 24
SMOOTH_ANGLE = 40.0

# Field Finish classes (FieldFinish.shader, uv1.x = class + 1)
MATTE, LAYERED, PAINTED, JOINT, METAL, GLASS, CRYSTAL = range(7)

# name: (sRGB colour, class)
PALETTE = {
    "orange": ((0.97, 0.43, 0.05), PAINTED),
    "orange_dark": ((0.78, 0.33, 0.06), PAINTED),
    "cream": ((0.86, 0.76, 0.60), PAINTED),
    "cream_dark": ((0.72, 0.62, 0.46), PAINTED),
    "gunmetal": ((0.40, 0.40, 0.42), PAINTED),
    "gunmetal_dark": ((0.25, 0.25, 0.27), PAINTED),
    "motor": ((0.52, 0.52, 0.54), PAINTED),
    "steel": ((0.60, 0.60, 0.60), METAL),
    "steel_dark": ((0.40, 0.40, 0.41), METAL),
    "carbide": ((0.66, 0.62, 0.56), METAL),
    "rubber": ((0.19, 0.19, 0.21), JOINT),
    "rubber_light": ((0.27, 0.27, 0.29), JOINT),
    "vent": ((0.06, 0.06, 0.08), JOINT),
    "screen": ((0.05, 0.10, 0.13), JOINT),
    "frame_dark": ((0.16, 0.17, 0.20), JOINT),
    "glow_cyan": ((0.10, 0.86, 1.00), CRYSTAL),
}


def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


# ------------------------------------------------------------------ Unity <-> Blender
def B(v):
    """Unity (x, y, z) -> Blender (x, z, y). The FBX is written in Blender's Z-up space and Unity's importer bakes
    the axis conversion (bakeAxisConversion), which maps Blender (x, y, z) to Unity (x, z, y): exactly back.
    B is a mirror (determinant -1): key_angle(theta) is Unity AngleAxis(-theta) about the same axis."""
    return Vector((v[0], v[2], v[1]))


def B_axis(v):
    return B(v).normalized()


def trs(pos=(0, 0, 0), rot=(0, 0, 0), size=(1, 1, 1)):
    """Unity-style TRS in Unity space (Euler applied Z, X, Y like Unity)."""
    r = Euler(tuple(math.radians(a) for a in rot), 'ZXY').to_matrix().to_4x4()
    return Matrix.Translation(Vector(pos)) @ r @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))


def axis_frame(origin, axis):
    """Matrix whose local +Z points along `axis` (Unity space), local +Y as close to world up as possible."""
    z = Vector(axis).normalized()
    ref = Vector((0, 1, 0)) if abs(z.y) < 0.95 else Vector((1, 0, 0))
    x = ref.cross(z).normalized()
    y = z.cross(x)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


# ------------------------------------------------------------------ geometry (unit / explicit, Unity local)
def geo_box():
    v = [(x, y, z) for x in (-.5, .5) for y in (-.5, .5) for z in (-.5, .5)]
    f = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    return v, f


def geo_frustum(bottom, top, height, shift=(0.0, 0.0)):
    """Box tapering along +Y from a bottom rectangle (bx, bz) at y=0 to a top rectangle (tx, tz) at y=height;
    the top can be shifted (sx, sz) to lean the block."""
    (bx, bz), (tx, tz) = bottom, top
    v = [(-bx / 2, 0, -bz / 2), (bx / 2, 0, -bz / 2), (bx / 2, 0, bz / 2), (-bx / 2, 0, bz / 2)]
    v += [(-tx / 2 + shift[0], height, -tz / 2 + shift[1]), (tx / 2 + shift[0], height, -tz / 2 + shift[1]),
          (tx / 2 + shift[0], height, tz / 2 + shift[1]), (-tx / 2 + shift[0], height, tz / 2 + shift[1])]
    f = [(0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
    return v, f


def geo_lathe_z(profile, n=24, offset=0.5, closed=False):
    """Revolves (radius, z) points around the local Z axis. r == 0 makes a pole."""
    verts, faces, rings = [], [], []
    step = 2 * math.pi / n
    for r, z in profile:
        if r <= 1e-7:
            verts.append((0.0, 0.0, z))
            rings.append([len(verts) - 1])
        else:
            ring = []
            for k in range(n):
                a = (k + offset) * step
                verts.append((r * math.cos(a), r * math.sin(a), z))
                ring.append(len(verts) - 1)
            rings.append(ring)
    pairs = [(i, i + 1) for i in range(len(rings) - 1)] + ([(len(rings) - 1, 0)] if closed else [])
    for a, b in pairs:
        ra, rb = rings[a], rings[b]
        if len(ra) == 1 and len(rb) == 1:
            continue
        if len(ra) == 1:
            faces += [(ra[0], rb[(k + 1) % n], rb[k]) for k in range(n)]
        elif len(rb) == 1:
            faces += [(ra[k], ra[(k + 1) % n], rb[0]) for k in range(n)]
        else:
            faces += [(ra[k], ra[(k + 1) % n], rb[(k + 1) % n], rb[k]) for k in range(n)]
    if not closed:
        if len(rings[0]) > 1:
            faces.append(tuple(reversed(rings[0])))
        if len(rings[-1]) > 1:
            faces.append(tuple(rings[-1]))
    return verts, faces


def geo_cyl_z(radius, z0, z1, n=24, r1=None):
    r1 = radius if r1 is None else r1
    return geo_lathe_z([(0, z0), (radius, z0), (r1, z1), (0, z1)], n)


def geo_ring_z(r_in, r_out, z0, z1, n=24):
    return geo_lathe_z([(r_in, z0), (r_out, z0), (r_out, z1), (r_in, z1)], n, closed=True)


def geo_prism(poly, w0, w1):
    """Polygon (u, v) extruded along w from w0 to w1; returns local (u, v, w) = (x, y, z)."""
    n = len(poly)
    verts = [(u, v, w0) for u, v in poly] + [(u, v, w1) for u, v in poly]
    faces = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))]
    faces += [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    return verts, faces


def rounded_rect(w, h, r, steps=4):
    """Closed outline (counter-clockwise) of a rounded rectangle centred on the origin."""
    r = min(r, w / 2 - 1e-4, h / 2 - 1e-4)
    pts = []
    for cx, cy, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180),
                       (w / 2 - r, -h / 2 + r, 270)):
        for i in range(steps + 1):
            a = math.radians(a0 + 90 * i / steps)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def geo_sweep(points, section, caps=True, closed=False):
    """Sweeps a 2D section (x, y around the path) along a polyline in model space (parallel transport frames)."""
    pts = [Vector(p) for p in points]
    if closed:
        pts = pts + [pts[0]]
    t0 = (pts[1] - pts[0]).normalized()
    ref = Vector((0, 1, 0)) if abs(t0.y) < 0.9 else Vector((1, 0, 0))
    normal = t0.cross(ref).normalized()
    verts, faces, rings = [], [], []
    count = len(pts) - (1 if closed else 0)
    for i in range(count):
        p = pts[i]
        if i == 0 and not closed:
            t = t0
        elif i == len(pts) - 1:
            t = (pts[i] - pts[i - 1]).normalized()
        else:
            prev = pts[i - 1] if i > 0 else pts[-2]
            t = ((p - prev).normalized() + (pts[i + 1] - p).normalized()).normalized()
        normal = (normal - t * normal.dot(t)).normalized()
        binormal = t.cross(normal)
        ring = []
        for sx, sy in section:
            verts.append(tuple(p + normal * sx + binormal * sy))
            ring.append(len(verts) - 1)
        rings.append(ring)
    n = len(section)
    links = list(zip(rings, rings[1:])) + ([(rings[-1], rings[0])] if closed else [])
    for a, b in links:
        faces += [(a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]) for k in range(n)]
    if caps and not closed:
        faces.append(tuple(reversed(rings[0])))
        faces.append(tuple(rings[-1]))
    return verts, faces


def circle(r, n=16):
    return [(r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n)) for k in range(n)]


def rounded_path(corners, radius, steps=5):
    """Polyline through `corners` (3D, Unity space) with every inner corner rounded by `radius`."""
    pts = [Vector(c) for c in corners]
    out = [pts[0]]
    for i in range(1, len(pts) - 1):
        a, p, b = pts[i - 1], pts[i], pts[i + 1]
        da, db = (a - p).normalized(), (b - p).normalized()
        r = min(radius, (a - p).length * 0.45, (b - p).length * 0.45)
        s, e = p + da * r, p + db * r
        for k in range(steps + 1):
            t = k / steps
            out.append((1 - t) ** 2 * s + 2 * (1 - t) * t * p + t * t * e)
    out.append(pts[-1])
    return [tuple(v) for v in out]


# ------------------------------------------------------------------ parts (one exported object each)
class Part:
    def __init__(self, tool, name, pivot=(0, 0, 0), parent=None):
        self.tool, self.name, self.pivot, self.parent = tool, name, tuple(pivot), parent
        self.bm = bmesh.new()
        self.colors = []
        self.obj = None

    def _slot(self, color):
        if color not in PALETTE:
            raise KeyError("unknown colour " + color)
        if color not in self.colors:
            self.colors.append(color)
        return self.colors.index(color)

    def add(self, geo, matrix, color, bevel=0.0, angle=45.0, segments=2):
        verts, faces = geo
        bm = self.bm
        m = matrix if matrix is not None else Matrix.Identity(4)
        new = [bm.verts.new(B(m @ Vector(v))) for v in verts]
        slot = self._slot(color)
        made = []
        for f in faces:
            try:
                face = bm.faces.new([new[i] for i in f])
            except ValueError:
                continue
            face.material_index = slot
            face.smooth = True
            made.append(face)
        bmesh.ops.recalc_face_normals(bm, faces=made)
        if bevel > 0 and made:
            bm.normal_update()
            edges = {e for f in made for e in f.edges}
            sharp = [e for e in edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(angle)]
            if sharp:
                bmesh.ops.bevel(bm, geom=sharp, offset=bevel, offset_type='OFFSET', segments=segments, profile=0.5,
                                affect='EDGES', clamp_overlap=True, material=slot)
        return self

    # convenience shapes (Unity space)
    def box(self, pos, size, color, rot=(0, 0, 0), bevel=None, matrix=None, segments=2):
        bevel = min(size) * 0.18 if bevel is None else bevel
        M = (matrix if matrix is not None else Matrix.Identity(4)) @ trs(pos, rot, size)
        # bevel in model units: the unit box is scaled, so bevel after scaling (vertices are already transformed)
        return self.add(geo_box(), M, color, bevel, segments=segments)

    def cyl(self, matrix, radius, z0, z1, color, n=24, r1=None, bevel=0.003):
        return self.add(geo_cyl_z(radius, z0, z1, n, r1), matrix, color, bevel)

    def ring(self, matrix, r_in, r_out, z0, z1, color, n=24, bevel=0.002):
        return self.add(geo_ring_z(r_in, r_out, z0, z1, n), matrix, color, bevel)

    def lathe(self, matrix, profile, color, n=24, closed=False, bevel=0.0):
        return self.add(geo_lathe_z(profile, n, closed=closed), matrix, color, bevel)

    def prism(self, matrix, poly, w0, w1, color, bevel=0.003):
        return self.add(geo_prism(poly, w0, w1), matrix, color, bevel)

    def sweep(self, points, section, color, caps=True, bevel=0.0):
        return self.add(geo_sweep(points, section, caps), None, color, bevel)

    def frustum(self, matrix, bottom, top, height, color, shift=(0, 0), bevel=0.0015):
        return self.add(geo_frustum(bottom, top, height, shift), matrix, color, bevel, angle=30)

    # -- object
    def finish(self):
        bm = self.bm
        # Concave n-gons (profiles, plates) are triangulated here with Blender's polyfill; importers may not.
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4], quad_method='BEAUTY',
                              ngon_method='BEAUTY')
        bmesh.ops.translate(bm, verts=bm.verts, vec=-B(self.pivot))
        uv = bm.loops.layers.uv.new("UVMap")
        bm.normal_update()
        for f in bm.faces:
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            for loop in f.loops:
                c = loop.vert.co + B(self.pivot)
                loop[uv].uv = (c.y, c.z) if ax == 0 else (c.x, c.z) if ax == 1 else (c.x, c.y)
        mesh = bpy.data.meshes.new(self.name)
        bm.to_mesh(mesh)
        bm.free()
        for poly in mesh.polygons:
            poly.use_smooth = True
        mesh.set_sharp_from_angle(angle=math.radians(SMOOTH_ANGLE))
        for color in self.colors:
            mesh.materials.append(self.tool.material(color))
        attr = mesh.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
        cols = []
        for poly in mesh.polygons:
            rgb = PALETTE[self.colors[poly.material_index]][0]
            cols.extend((rgb[0], rgb[1], rgb[2], 1.0) * poly.loop_total)
        attr.data.foreach_set("color_srgb", cols)
        mesh.color_attributes.active_color = attr
        mesh.color_attributes.render_color_index = 0
        obj = bpy.data.objects.new(self.name, mesh)
        self.tool.collection.objects.link(obj)
        # a child part (chain links, finger joints, nested rings) hangs below its parent part, which was finished first
        obj.parent = self.parent.obj if self.parent else self.tool.root
        obj.location = B(self.pivot) - (B(self.parent.pivot) if self.parent else Vector())
        obj.rotation_mode = 'QUATERNION'
        self.obj = obj
        return obj


# ------------------------------------------------------------------ the tool
class Tool:
    def __init__(self, name, category, description):
        self.name, self.category, self.description = name, category, description
        reset_scene()
        self.scene = bpy.context.scene
        self.collection = bpy.data.collections.new(name)
        self.scene.collection.children.link(self.collection)
        self.root = bpy.data.objects.new(name, None)
        self.root.empty_display_type = 'PLAIN_AXES'
        self.root.empty_display_size = 0.1
        self.collection.objects.link(self.root)
        self.parts = []
        self._materials = {}
        self.markers = []      # (name, frame, loop)
        self.frames = 0

    def material(self, color):
        if color in self._materials:
            return self._materials[color]
        rgb, cls = PALETTE[color]
        name = "PH_" + color
        mat = bpy.data.materials.new(name)
        lin = tuple(srgb_to_linear(c) for c in rgb)
        mat.diffuse_color = (*lin, 1.0)
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (*lin, 1.0)
            bsdf.inputs["Roughness"].default_value = {METAL: 0.32, JOINT: 0.75, PAINTED: 0.5}.get(cls, 0.55)
            bsdf.inputs["Metallic"].default_value = 0.85 if cls == METAL else 0.0
            if color.startswith("glow_"):
                bsdf.inputs["Emission Color"].default_value = (*lin, 1.0)
                bsdf.inputs["Emission Strength"].default_value = 1.6
        self._materials[color] = mat
        return mat

    def part(self, name, pivot=(0, 0, 0), parent=None):
        """A separately moving object. `parent` (another Part, created earlier) makes it follow that part's motion."""
        p = Part(self, name, pivot, parent)
        self.parts.append(p)
        return p

    def obj(self, name):
        for p in self.parts:
            if p.name == name:
                return p.obj
        raise KeyError(name)

    def build(self):
        for p in self.parts:
            p.finish()
        bpy.context.view_layer.update()
        bake_surface(self)
        return self

    # -- animation: one take, sections marked on the timeline
    def section(self, name, start, loop):
        self.markers.append((name, start, loop))
        self.scene.timeline_markers.new(name, frame=int(start))

    def end(self, frame):
        self.frames = int(frame)
        self.scene.frame_start, self.scene.frame_end = 0, self.frames
        self.scene.render.fps = FPS

    def key_angle(self, name, frame, axis, degrees):
        obj = self.obj(name)
        obj.rotation_quaternion = Quaternion(B_axis(axis), math.radians(degrees))
        obj.keyframe_insert("rotation_quaternion", frame=frame)

    def key_offset(self, name, frame, offset):
        obj = self.obj(name)
        part = next(p for p in self.parts if p.name == name)
        base = B(part.pivot) - (B(part.parent.pivot) if part.parent else Vector())
        obj.location = base + B(offset)
        obj.keyframe_insert("location", frame=frame)

    def key_scale(self, name, frame, factor):
        """Uniform scale of a part about its pivot (grow / shrink, e.g. a projectile or a field)."""
        obj = self.obj(name)
        obj.scale = (factor, factor, factor)
        obj.keyframe_insert("scale", frame=frame)

    def key_turns(self, name, frame, rotations):
        """Several rotations combined, applied in order: [(axis, degrees), ...] (Unity space)."""
        obj = self.obj(name)
        q = Quaternion()
        for axis, degrees in rotations:
            q = q @ Quaternion(B_axis(axis), math.radians(degrees))
        obj.rotation_quaternion = q
        obj.keyframe_insert("rotation_quaternion", frame=frame)

    def name_actions(self, prefix):
        for p in self.parts:
            ad = p.obj.animation_data
            if ad and ad.action:
                ad.action.name = f"{prefix}_{p.name}"
                ad.action.use_fake_user = True

    def clips(self):
        out = []
        ordered = sorted(self.markers, key=lambda m: m[1])
        for i, (name, start, loop) in enumerate(ordered):
            stop = ordered[i + 1][1] if i + 1 < len(ordered) else self.frames
            out.append({"name": name, "first": int(start), "last": int(stop), "loop": bool(loop)})
        return out

    # -- output
    def export(self, fbx_path, blend_path, manifest_path=None, extra=None):
        os.makedirs(os.path.dirname(fbx_path), exist_ok=True)
        os.makedirs(os.path.dirname(blend_path), exist_ok=True)
        self.scene.frame_set(0)
        objs = [self.root] + list(self.root.children_recursive)
        for o in bpy.context.view_layer.objects:
            o.select_set(o in objs)
        bpy.context.view_layer.objects.active = self.root
        bpy.ops.export_scene.fbx(
            filepath=fbx_path, use_selection=True, object_types={'EMPTY', 'MESH'},
            # Blender's own Z-up space; Unity bakes the axis conversion into the whole hierarchy and the clips
            # (ModelImporter.bakeAxisConversion, set by ModelImportTool for these files). Blender's
            # bake_space_transform is wrong below the first hierarchy level (children of parts got a 90° turn).
            apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='Y', axis_up='Z',
            bake_space_transform=False, mesh_smooth_type='OFF', use_mesh_modifiers=True, colors_type='SRGB',
            add_leaf_bones=False, bake_anim=self.frames > 0, bake_anim_use_all_bones=False,
            bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
            bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
            path_mode='STRIP', embed_textures=False, use_custom_props=False)
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=blend_path, compress=True)
        if manifest_path:
            # one JSON per tool (manifest/<Name>.json, parallel builds never collide), read by Editor/ToolModelImport
            fbx = fbx_path.replace("\\", "/")
            lo, hi = self.bounds()
            entry = {
                "name": self.name,
                "description": self.description,
                "fbx": fbx[fbx.find("Assets/"):],
                "blend": os.path.relpath(blend_path, os.path.dirname(manifest_path)).replace("\\", "/"),
                "parts": [p.name for p in self.parts],
                "clips": self.clips(),
                "fps": FPS,
                "size": [round(hi[i] - lo[i], 3) for i in range(3)],
                "triangles": self.triangles(),
            }
            if extra:
                entry.update(extra)
            os.makedirs(os.path.dirname(manifest_path), exist_ok=True)
            with open(manifest_path, "w", encoding="utf-8") as fh:
                json.dump(entry, fh, indent=1, ensure_ascii=False)
                fh.write("\n")

    def bounds(self):
        """Bounds in UNITY space (x, y, z)."""
        lo = [1e9] * 3
        hi = [-1e9] * 3
        for p in self.parts:
            o = p.obj
            for v in o.data.vertices:
                w = o.matrix_world @ v.co
                u = (w.x, w.z, w.y)  # Blender -> Unity, the inverse of B()
                for i in range(3):
                    lo[i], hi[i] = min(lo[i], u[i]), max(hi[i], u[i])
        return lo, hi

    def triangles(self):
        return sum(sum(len(poly.vertices) - 2 for poly in p.obj.data.polygons) for p in self.parts)


def reset_scene():
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0
    scene.render.fps = FPS
    for coll in (bpy.data.objects, bpy.data.meshes, bpy.data.materials, bpy.data.actions, bpy.data.cameras,
                 bpy.data.lights):
        for item in list(coll):
            coll.remove(item)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for m in list(scene.timeline_markers):
        scene.timeline_markers.remove(m)
    bpy.context.preferences.edit.keyframe_new_interpolation_type = 'LINEAR'


# ------------------------------------------------------------------ surface bake (AO, classes, edges)
def _hemisphere(n=24):
    dirs = []
    golden = math.pi * (3 - math.sqrt(5))
    for i in range(n):
        z = 1 - (i + 0.5) / n
        r = math.sqrt(max(0, 1 - z * z))
        a = i * golden
        dirs.append(Vector((math.cos(a) * r, math.sin(a) * r, max(0.08, z))).normalized())
    return dirs


def bake_surface(tool, reach=0.07, strength=0.8):
    """Vertex AO into the alpha of "Col", class + edge mask into the UV set "Surface". Moving parts occlude each
    other in their rest pose, which matches what the player sees most of the time."""
    objs = [p.obj for p in tool.parts]
    verts, polys = [], []
    for o in objs:
        mw = o.matrix_world
        base = len(verts)
        verts.extend(mw @ v.co for v in o.data.vertices)
        polys.extend([base + i for i in p.vertices] for p in o.data.polygons)
    bvh = BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=0.0)
    dirs = _hemisphere()
    for o in objs:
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
            origin = p + n * 0.0015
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
            k = min(1.0, max(0.0, (e.calc_face_angle(0) - math.radians(18)) / math.radians(40)))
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
        classes = [PALETTE[m.name[3:]][1] for m in me.materials]
        uv = me.uv_layers.new(name="Surface")
        flat = []
        loop_class = [0.0] * len(loops)
        for poly in me.polygons:
            for li in range(poly.loop_start, poly.loop_start + poly.loop_total):
                loop_class[li] = classes[poly.material_index] + 1
        for i, vi in enumerate(vidx):
            flat.extend((loop_class[i], edge[vi]))
        uv.data.foreach_set("uv", flat)
        me.uv_layers.active = me.uv_layers[0]


# ------------------------------------------------------------------ review renders (EEVEE, same cameras as Unity)
VIEWS = (("1_vorne-schraeg", 145.0, 33.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 35.0, 42.0))


def unity_forward(yaw, pitch):
    y, p = math.radians(yaw), math.radians(pitch)
    return Vector((math.sin(y) * math.cos(p), -math.sin(p), math.cos(y) * math.cos(p)))


def render_views(tool, folder, size=(1024, 768), fov=25.0, fill=0.86, frame=0, views=None):
    """Renders the three review views like the Unity contact sheet (camera Euler(pitch, yaw, 0), FOV 25°).
    `views` = ((tag, yaw, pitch), ...) matching the reference images; default VIEWS (the 05 Doppelrotor set)."""
    os.makedirs(folder, exist_ok=True)
    scene = tool.scene
    scene.frame_set(frame)
    lo, hi = tool.bounds()
    center = Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2))
    radius = (Vector(hi) - Vector(lo)).length / 2
    cam_data = bpy.data.cameras.new("ReviewCam")
    cam_data.sensor_fit = 'VERTICAL'
    cam_data.angle_y = math.radians(fov)
    cam = bpy.data.objects.new("ReviewCam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    setup_lighting(scene)
    r = scene.render
    r.engine = 'BLENDER_EEVEE'
    r.resolution_x, r.resolution_y = size
    r.image_settings.file_format = 'PNG'
    dist = radius / math.tan(math.radians(fov) / 2) * fill
    out = []
    for tag, yaw, pitch in (views or VIEWS):
        fwd = unity_forward(yaw, pitch)
        pos = center - fwd * dist
        cam.location = B(pos)
        cam.rotation_euler = (B(center) - B(pos)).to_track_quat('-Z', 'Y').to_euler()
        path = os.path.join(folder, f"{tool.name}_{tag}.png")
        r.filepath = path
        bpy.ops.render.render(write_still=True)
        out.append(path)
    bpy.data.objects.remove(cam)
    return out


def setup_lighting(scene):
    world = scene.world or bpy.data.worlds.new("World")
    scene.world = world
    world.use_nodes = True
    nodes, links = world.node_tree.nodes, world.node_tree.links
    bg = nodes.get("Background")
    bg.inputs[0].default_value = (0.022, 0.028, 0.045, 1)  # what the camera sees (reference backdrop)
    bg.inputs[1].default_value = 1.0
    if not nodes.get("Ambient"):
        # brighter ambient for reflections and fill, the backdrop stays dark (camera rays see `bg` only)
        amb = nodes.new("ShaderNodeBackground")
        amb.name = "Ambient"
        amb.inputs[0].default_value = (0.20, 0.22, 0.27, 1)
        amb.inputs[1].default_value = 1.0
        path = nodes.new("ShaderNodeLightPath")
        mix = nodes.new("ShaderNodeMixShader")
        links.new(path.outputs["Is Camera Ray"], mix.inputs[0])
        links.new(amb.outputs[0], mix.inputs[1])
        links.new(bg.outputs[0], mix.inputs[2])
        out = nodes.get("World Output")
        links.new(mix.outputs[0], out.inputs["Surface"])
    for name, energy, rot, color in (("Key", 3.2, (50, 0, 150), (1, 0.97, 0.92)),
                                     ("Fill", 1.1, (60, 0, -40), (0.8, 0.88, 1.0)),
                                     ("Rim", 2.0, (110, 0, 20), (1, 1, 1))):
        if bpy.data.objects.get(name):
            continue
        data = bpy.data.lights.new(name, 'SUN')
        data.energy = energy
        data.color = color
        o = bpy.data.objects.new(name, data)
        scene.collection.objects.link(o)
        # +180° about Blender Z: the lights keep their place relative to the model since B() became (x, z, y)
        o.rotation_euler = (math.radians(rot[0]), math.radians(rot[1]), math.radians(rot[2] + 180))
