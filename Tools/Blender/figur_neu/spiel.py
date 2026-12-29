"""The miners for the game: the shell of panzer.py brought down to three skinned levels of detail plus two baked textures.

    build(name, rig, textures) -> [Body_LOD0, Body_LOD1, Body_LOD2]

The dense parts are reduced together (surfaces no pose ever shows go first), unwrapped once and baked part by part from the
dense model: base colour with scratches and dust, and a normal map. Slots, "Surface" classes, "Col" and the codes of visor and
pack keep the contract of charaktere/char_kit.py. Called by charaktere/build_characters.py."""
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

import char_kit as C
import stoffe as M
import wesen
from sdf import V

GERMAN = {"Orange": "Orange", "Blue": "Blau", "Yellow": "Gelb", "Green": "Gruen", "Red": "Rot"}
# what the clips need to know about a build (char_anims.py): arms off the trunk, temperament, thickness of the limbs
MANNER = {"Orange": ("steady", 5.0), "Blue": ("light", 5.0), "Yellow": ("heavy", 9.0), "Green": ("nimble", 5.0), "Red": ("steady", 6.0)}
BUDGET = (19900, 5950, 2990)
SIZE = 2048
UNUSED = ("Helmfutter", "Visier", "Anzeige", "Erz", "Behaelter_Anzeige", "Lampenglas", "Grubenlampe_Glas")
MATT, STEEL, GLASS = 1.0, 5.0, 6.0   # uv1.x = class + 1 of the field finish


def spec(name):
    p = wesen.FIGURES[GERMAN[name]]
    style, out = MANNER[name]
    return dict(W=p["W"], D=p["D"], G=p["G"] * 1.2 / 1.1, L=1 + (p["W"] - 1) * .8, STYLE=style, ARM_OUT=out)


def choose(name):
    return wesen.choose(GERMAN[name])


def joints(name):
    """Bone -> (head, tail) in the Unity space of char_kit."""
    choose(name)
    import figur as K
    for s in "LR":
        K.PARENTS["Knee_" + s] = "UpperLeg_" + s
    J = K.joints()
    J["ToolSocket"] = (J["ToolSocket"][0], J["ToolSocket"][0] + V(0, .08, 0))
    top = J["HelmetSocket"][0]
    J["HelmetSocket"] = (top, top + V(0, 0, .08))
    return {k: tuple(Vector((p[0], p[2], p[1])) for p in ends) for k, ends in J.items() if k in C.BONE_PARENTS}


def slot_of(material):
    return {"lamp": "PH_glow_lamp", "led": "PH_glow_lamp", "window": "PH_glass"}.get(material, "PH_finish")


def flat(n, base, *_, **__):
    """Stands in for stoffe.toon: only the painted colour, for the bake."""
    n.put(n.t.nodes["Material Output"].inputs[0], n.node('ShaderNodeEmission', {'Color': base}))
    n.t.nodes.remove(n.bsdf)
    return n.mat


def activate(objs):
    for o in bpy.context.view_layer.objects:
        o.select_set(o in objs)
    bpy.context.view_layer.objects.active = objs[0]


def join(objs):
    activate(objs)
    if len(objs) > 1:
        bpy.ops.object.join()
    return objs[0]


def copy(obj):
    new = obj.copy()
    new.data = obj.data.copy()
    bpy.context.scene.collection.objects.link(new)
    return new


def array(items, key, size, kind=np.float32):
    out = np.empty(len(items) * size, dtype=kind)
    items.foreach_get(key, out)
    return out.reshape(-1, size) if size > 1 else out


# ------------------------------------------------------------------ reduction
def collapse(obj, target):
    count = C.triangles_of(obj)
    return C.decimate(obj, target / count) if count > target else obj


def group_table(obj):
    names = [g.name for g in obj.vertex_groups]
    w = np.zeros((len(obj.data.vertices), len(names)))
    for v in obj.data.vertices:
        for g in v.groups:
            w[v.index, g.group] = g.weight
    return names, w / np.maximum(w.sum(axis=1, keepdims=True), 1e-9)


def strip_hidden(obj, visor):
    """Removes what no pose shows: faces covered on all sides by parts that hang on the same bone."""
    me = obj.data
    names, w = group_table(obj)
    co = array(me.vertices, "co", 3)
    tris = [tuple(p.vertices) for p in me.polygons]
    owner = np.where(w.max(axis=1) > .97, w.argmax(axis=1), -1)
    t = np.array(tris)
    face = np.where((owner[t[:, 0]] == owner[t[:, 1]]) & (owner[t[:, 1]] == owner[t[:, 2]]), owner[t[:, 0]], -1)
    rays = []
    for i in range(26):
        z = (i + .5) / 26
        a = i * 2.39996
        rays.append(Vector((math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z)))
    seen = face < 0
    for g in np.unique(face[face >= 0]):
        mine = np.nonzero(face == g)[0]
        verts, polys = [Vector(c) for c in co], [tris[i] for i in mine]
        if names[g] == "Head":
            base = len(verts)
            verts += [v.co.copy() for v in visor.data.vertices]
            polys += [tuple(base + i for i in p.vertices) for p in visor.data.polygons]
        tree = BVHTree.FromPolygons(verts, polys)
        for i in mine:
            n = me.polygons[i].normal
            a = n.orthogonal().normalized()
            b = n.cross(a)
            at = me.polygons[i].center + n * .0008
            free = 0
            for r in rays:
                free += tree.ray_cast(at, a * r.x + b * r.y + n * r.z, 1.2)[0] is None
                if free > 2:
                    seen[i] = True
                    break
    near = np.zeros(len(co), bool)
    near[t[seen].ravel()] = True
    keep = near[t].any(axis=1)
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.nonzero(~keep)[0]], context='FACES')
    bm.to_mesh(me)
    bm.free()
    print("[spiel] hidden faces removed: %d of %d" % ((~keep).sum(), len(keep)), flush=True)


# ------------------------------------------------------------------ pieces the shaders read
def plain_mesh(name, verts, faces, slot, bone, uv, colour, cls=MATT, smooth=False):
    """uv: one (u, v) per vertex."""
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    me.polygons.foreach_set("use_smooth", [smooth] * len(me.polygons))
    vi = array(me.loops, "vertex_index", 1, np.int32)
    layers(me, np.asarray(uv, np.float32)[vi], np.tile(np.array(colour, np.float32), (len(vi), 1)), np.full(len(vi), cls))
    for s in C.SLOTS:
        me.materials.append(MATS[s])
    me.polygons.foreach_set("material_index", [C.SLOTS.index(slot)] * len(me.polygons))
    obj.vertex_groups.new(name=bone).add(range(len(verts)), 1.0, 'REPLACE')
    return obj


def layers(me, uv, rgb, cls):
    first = me.uv_layers.get("UVMap") or me.uv_layers.new(name="UVMap")
    if uv is not None:
        first.data.foreach_set("uv", uv.astype(np.float32).ravel())
    me.uv_layers.new(name="Surface").data.foreach_set("uv", np.column_stack([cls, np.zeros(len(cls))]).astype(np.float32).ravel())
    me.uv_layers.active = me.uv_layers[0]
    me.uv_layers[0].active_render = True
    col = me.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
    col.data.foreach_set("color_srgb", np.column_stack([rgb, np.ones(len(rgb))]).astype(np.float32).ravel())
    me.color_attributes.active_color = col


def srgb(h):
    return [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]


def visor_mesh(F, rings, spokes):
    """Front of the glass pane; uv0 = place on the display, 0..1 over the 16 x 10 pixels."""
    import figur as K
    obj = K.dome(F, "Scheibe", K.HEAD_R + V(-.004, 0, -.004), .0045, .005, "rubber", rings, spokes)
    F.objects.remove(obj)
    n = len(obj.data.vertices) // 2
    P = wesen.P
    k = K.HELMET[1] * P.H
    middle = K.HELMET[0][2] + (P.visor[0] + .002 - K.HELMET[0][2]) * k
    co = [v.co.copy() for v in obj.data.vertices][:n]
    faces = [tuple(p.vertices) for p in obj.data.polygons if max(p.vertices) < n]
    bpy.data.objects.remove(obj)
    uv = [(.5 - c.x / (.355 * k), .5 + (c.z - middle) / (.222 * k)) for c in co]
    return plain_mesh("Scheibe", co, faces, "PH_visor", "Head", uv, (.02, .02, .025), GLASS, True)


def pack_pieces(lod):
    """Twelve lumps, lowest first, and the three segments of the gauge (codes: Shaders/SH_CharacterPack)."""
    import figur as K
    c, out = V(0, -.262, 1.205), []
    for i in range(12):
        rng = np.random.default_rng(40 + i)
        row, column = divmod(i, 4)
        at = c + V(-.139 + .062 * (column + .28 * (row % 2)), -.040 + rng.uniform(-.006, .006), -.062 + .070 * row)
        bm = bmesh.new()
        if lod < 2:
            bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1)
        else:
            bmesh.ops.create_cube(bm, size=1.35)
        q = np.array([v.co for v in bm.verts]) * rng.uniform(.88, 1.10, (len(bm.verts), 1)) * V(.040, .034, .041)
        faces = [tuple(v.index for v in f.verts) for f in bm.faces]
        bm.free()
        a = rng.uniform(0, 6.28)
        q = np.column_stack([q[:, 0] * math.cos(a) - q[:, 2] * math.sin(a), q[:, 1], q[:, 0] * math.sin(a) + q[:, 2] * math.cos(a)])
        out.append(plain_mesh("Erz", K.build_of(at + q, "pack"), faces, "PH_pack", "BackpackSocket", [((i + .5) / 12, 0)] * len(q), srgb("#8C5A3C")))
    corners = np.array([(x, y, z) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)], float)
    # the back that faces the glass, and its four sides
    faces = [(0, 1, 5, 4), (0, 2, 3, 1), (4, 5, 7, 6), (1, 3, 7, 5), (0, 4, 6, 2)][:1 if lod == 2 else 5]
    for j in range(3):
        q = c + V(.122, -.070, .015 + (j - 1) * .062) + corners * V(.024, .010, .022)
        out.append(plain_mesh("Anzeige", K.build_of(q, "pack"), faces, "PH_pack", "BackpackSocket", [((j + .5) / 3, 1)] * 8, srgb(M.GLOW)))
    return out


# ------------------------------------------------------------------ bake
def bake(low, dense, parts, folder, name):
    """Colour and normals of every finish part from its own dense mesh, so neighbours never leak into each other."""
    s = bpy.context.scene
    s.render.engine = 'CYCLES'
    s.cycles.device, s.cycles.samples, s.cycles.use_denoising = 'CPU', 6, False
    b = s.render.bake
    b.use_selected_to_active, b.use_clear, b.margin = True, False, 0
    b.cage_extrusion, b.max_ray_distance = .012, .045
    images = {}
    for kind, space in (("Color", 'sRGB'), ("Normal", 'Non-Color')):
        img = bpy.data.images.new(name + kind, SIZE, SIZE, alpha=True)
        img.colorspace_settings.name = space
        img.pixels.foreach_set(np.zeros(SIZE * SIZE * 4, np.float32))
        images[kind] = img
    mat = bpy.data.materials.new("Ziel")
    mat.use_nodes = True
    node = mat.node_tree.nodes.new('ShaderNodeTexImage')
    mat.node_tree.nodes.active = node
    index = array(low.data.polygons, "material_index", 1, np.int32)
    for i, part in enumerate(parts):
        if slot_of(part[1]) != "PH_finish" or not (index == i).any():
            continue
        piece = copy(low)
        bm = bmesh.new()
        bm.from_mesh(piece.data)
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index != i], context='FACES')
        bm.to_mesh(piece.data)
        bm.free()
        piece.data.materials.clear()
        piece.data.materials.append(mat)
        piece.data.polygons.foreach_set("material_index", [0] * len(piece.data.polygons))
        for o in s.objects:
            o.hide_render = o not in (piece, dense[part[0]])
        activate([piece, dense[part[0]]])
        for kind, how in (("Color", 'EMIT'), ("Normal", 'NORMAL')):
            node.image = images[kind]
            bpy.ops.object.bake(type=how)
        bpy.data.objects.remove(piece)
    for o in s.objects:
        o.hide_render = False
    paths = {}
    for kind, img in images.items():
        px = np.empty(SIZE * SIZE * 4, np.float32)
        img.pixels.foreach_get(px)
        px = px.reshape(SIZE, SIZE, 4)
        spread(px)
        if kind == "Normal":
            px[px[..., 3] < .5] = (.5, .5, 1, 1)
            px = px.reshape(SIZE // 2, 2, SIZE // 2, 2, 4).mean(axis=(1, 3))
            img.scale(SIZE // 2, SIZE // 2)
        else:
            px[px[..., 3] < .5] = (*srgb(wesen.P.suit), 1)
        px[..., 3] = 1
        img.pixels.foreach_set(px.astype(np.float32).ravel())
        os.makedirs(folder, exist_ok=True)
        img.filepath_raw = paths[kind] = os.path.join(folder, "TX_Character_%s_%s.png" % (name, kind))
        img.file_format = 'PNG'
        img.save()
    return images


def spread(px, rounds=10):
    """Grows the islands into the gaps between them."""
    known = px[..., 3] > .5
    px[~known] = 0
    px[known, :3] /= px[known, 3:4]
    for _ in range(rounds):
        total, count = np.zeros(px.shape[:2] + (3,), np.float32), np.zeros(px.shape[:2], np.float32)
        for axis, step in ((0, 1), (0, -1), (1, 1), (1, -1)):
            k = np.roll(known, step, axis)
            total += np.roll(px[..., :3], step, axis) * k[..., None]
            count += k
        new = ~known & (count > 0)
        px[new, :3] = total[new] / count[new, None]
        known |= new
    px[..., 3] = known


# ------------------------------------------------------------------ all together
MATS = {}


def build(name, rig, textures, fine=1.25, tint=True):
    P = choose(name)
    M.toon = flat
    import figur as K
    import panzer
    MATS.update(C.make_materials(C.face_image("Face_" + name, P.face, {"#": tuple(srgb(P.glow))}), (0, 0, 1, 1)))
    F = panzer.build(fine)
    panes = [visor_mesh(F, *n) for n in ((5, 40), (3, 20), (2, 12))]
    bpy.data.objects.remove(F.rig)
    key_of = {m.name: k for k, m in F.mat.items()}
    dense, parts, low = {}, [], []
    for o in list(F.objects):
        o.modifiers.clear()
        o.parent = None
        if any(o.name.startswith(u) and o.name[len(u):] in ("", "_R", "_L", "_aussen", "_innen") for u in UNUSED) or o.name.split("_R")[0].split("_L")[0].endswith("_Glas") and o.name != "Behaelter_Glas":
            bpy.data.objects.remove(o)
            continue
        dense[o.name] = o
        key = key_of[o.data.materials[0].name]
        parts.append((o.name, key))
        c = copy(o)
        for a in [a for a in c.data.attributes if a.name in ("rest", "restn", "edge")]:
            c.data.attributes.remove(a)
        c.data.materials.clear()
        c.data.materials.append(bpy.data.materials.new("T%03d" % (len(parts) - 1)))
        low.append(collapse(c, max(60, len(c.data.polygons) * 2 * .11)))
    print("[spiel] %s: %d parts, %d dense faces" % (name, len(parts), sum(len(o.data.polygons) for o in dense.values())), flush=True)
    body = join(low)
    order = [int(m.name[1:4]) for m in body.data.materials]
    index = np.array(order)[array(body.data.polygons, "material_index", 1, np.int32)]
    body.data.polygons.foreach_set("material_index", index)
    body.data.materials.clear()
    for i in range(len(parts)):
        body.data.materials.append(bpy.data.materials.new("P%03d" % i))
    body.data.polygons.foreach_set("material_index", index)
    strip_hidden(body, panes[0])
    extras = [[panes[lod], *pack_pieces(lod)] for lod in range(3)]
    count = [sum(C.triangles_of(o) for o in e) for e in extras]
    collapse(body, BUDGET[0] - count[0])
    unwrap(body, parts)
    levels = [body]
    images = bake(body, dense, parts, textures, name)
    for o in dense.values():
        bpy.data.objects.remove(o)
    for lod in (1, 2):
        levels.append(collapse(copy(levels[-1]), BUDGET[lod] - count[lod]))
    out = []
    for lod, obj in enumerate(levels):
        dress(obj, parts, F)
        obj = join([obj, *extras[lod]])
        obj.name = obj.data.name = "Body_LOD%d" % lod
        obj.parent = rig
        mod = obj.modifiers.new("Armature", 'ARMATURE')
        mod.object = rig
        out.append(obj)
    preview(MATS["PH_finish"], images)
    return out


def unwrap(obj, parts):
    me = obj.data
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    activate([obj])
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.set_sharpness_by_angle(angle=math.radians(62))
    bpy.ops.object.mode_set(mode='OBJECT')
    me.uv_layers.new(name="UVMap")
    index = array(me.polygons, "material_index", 1, np.int32)
    me.polygons.foreach_set("select", [slot_of(parts[i][1]) == "PH_finish" for i in index])
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_mode(type='FACE')
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.0022, area_weight=.4, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode='OBJECT')


def dress(obj, parts, F):
    """Part numbers become the material slots of the game."""
    me = obj.data
    index = array(me.polygons, "material_index", 1, np.int32)
    keys = [k for _, k in parts]
    tone = {"lamp": "#FFF1B8", "led": M.GLOW, "steel": "#B8AE9F", "dark_steel": "#4A4441", "plate": wesen.P.suit, "helmet": wesen.P.suit,
            "shade": wesen.P.second, "pad": M.CREAM, "trim": M.CREAM, "sole": "#D6B68B", "tinted": "#2F8F63", "window": "#9FD8E6"}
    cls = {"steel": STEEL, "dark_steel": STEEL, "tinted": GLASS, "window": GLASS}
    total = array(me.polygons, "loop_total", 1, np.int32)
    face = np.repeat(index, total)
    rgb = np.array([srgb(tone.get(k, "#463D39")) for k in keys])
    layers(me, None, rgb[face], np.array([cls.get(k, MATT) for k in keys])[face])
    # the soft body under the plates: clipcheck.py leaves it out, it is one piece from knee to knee
    me.attributes.new("inner", 'INT', 'FACE').data.foreach_set("value", np.array([n == "Anzug" for n, _ in parts], np.int32)[index])
    slots = np.array([C.SLOTS.index(slot_of(k)) for k in keys])[index]
    me.materials.clear()
    for s in C.SLOTS:
        me.materials.append(MATS[s])
    me.polygons.foreach_set("material_index", slots)


def preview(mat, images):
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    for l in list(bsdf.inputs["Base Color"].links):
        nt.links.remove(l)
    tex = {}
    for kind in images:
        tex[kind] = nt.nodes.new('ShaderNodeTexImage')
        tex[kind].image = images[kind]
    nt.links.new(tex["Color"].outputs[0], bsdf.inputs["Base Color"])
    n = nt.nodes.new('ShaderNodeNormalMap')
    n.uv_map = "UVMap"
    nt.links.new(tex["Normal"].outputs[0], n.inputs[1])
    nt.links.new(n.outputs[0], bsdf.inputs["Normal"])
