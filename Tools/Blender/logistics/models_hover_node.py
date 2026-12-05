"""Planet Harvest · Schwebeknoten Mk IV (hover node and hover hopper, ENTSCHEIDUNGEN.md #197, 05.12.2026).

Alien-tech style like Tools/Blender/alien/models_alien_tech.py (its helpers are copied here, the script stays
self-contained): pearl shell, floating segments, one glow accent. The beam tier colour comes from the game, which tints
the parts named "Ring" at runtime; "Strahlkern" is the beam emitter, "Feld" the tractor field below the body.

Origin = the node's anchor point (where a normal mast stands on the ground). The hover node's emitter sits at
3.2 m (BeamNetwork.OrbHeight), the hover hopper's at 1.25 m (HopperHeight), so beams, ranges and ports are unchanged.
The shell comes in three levels of detail "Schale_LOD0" .. "Schale_LOD2" (Unity builds the LODGroup on import);
ring, emitter and field are always shown.

Coordinates are Unity space (x right, y up, z forward, metres). Run headless:

    blender --background --factory-startup --python Tools/Blender/logistics/models_hover_node.py

Exports FBX to Assets/_Game/Art/Models/Logistics and writes manifest.json next to this script.
Then in Unity: Planet Harvest > Modelle > Import-Einstellungen und Prefabs aktualisieren.
"""
import json
import math
import os
import sys

import bmesh
import bpy

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "Models", "Logistics")

# sRGB palette of the alien kit: pearl shells, deep bodies, one glow accent per device.
PALETTE = {
    "pearl": (0.86, 0.84, 0.95), "pearl_rose": (0.94, 0.80, 0.90), "pearl_teal": (0.74, 0.92, 0.90),
    "shell_violet": (0.52, 0.42, 0.78), "shell_deep": (0.24, 0.20, 0.42), "shell_night": (0.10, 0.09, 0.16),
    "flesh": (0.70, 0.42, 0.62), "bone": (0.93, 0.88, 0.78), "dark": (0.11, 0.10, 0.18),
    "crystal_pink": (0.97, 0.52, 0.88), "crystal_cyan": (0.42, 0.92, 0.95),
    "glow_cyan": (0.30, 0.98, 0.94), "glow_magenta": (1.00, 0.30, 0.82), "glow_violet": (0.70, 0.50, 1.00),
    "glow_mint": (0.45, 1.00, 0.74), "glow_lime": (0.80, 1.00, 0.30), "glow_white": (0.98, 0.97, 1.00),
    "glow_orange": (1.00, 0.56, 0.22),
}

# FieldFinish classes (uv1.x = class + 1)
PAINTED_METAL, JOINT, CRYSTAL, ALIEN_SHELL = 2, 3, 6, 10


def surface_class(color):
    if color.startswith("glow_") or color.startswith("crystal_"):
        return CRYSTAL
    if color in ("dark", "shell_night"):
        return JOINT
    if color in ("bone", "flesh"):
        return PAINTED_METAL
    return ALIEN_SHELL


def B(v):
    """Unity (x, y, z) to Blender (x, -z, y)."""
    return (v[0], -v[2], v[1])


def S(v):
    return (v[0], v[2], v[1])


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


_materials = {}


def material(color):
    name = ("PH_" + color) if not color.startswith("glow_") else "PH_glow_" + color[5:]
    if name not in _materials or _materials[name].name not in bpy.data.materials:
        mat = bpy.data.materials.new(name)
        rgb = PALETTE[color]
        mat.diffuse_color = (rgb[0], rgb[1], rgb[2], 1)
        _materials[name] = mat
    return _materials[name]


def paint(obj, color, edge=0.0):
    mesh = obj.data
    attr = mesh.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
    rgb = PALETTE[color]
    for item in attr.data:
        item.color_srgb = (rgb[0], rgb[1], rgb[2], 1.0)
    mesh.color_attributes.active_color = attr
    while len(mesh.uv_layers) < 1:
        mesh.uv_layers.new(name="UVMap")
    mesh.uv_layers[0].name = "UVMap"
    surface = mesh.uv_layers.new(name="Surface")
    u = surface_class(color) + 1
    for loop in surface.data:
        loop.uv = (u, edge)
    mesh.materials.clear()
    mesh.materials.append(material(color))


def _finish(obj, name, size, color, bevel):
    obj.name = name
    obj.scale = S(size)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if bevel > 0:
        modifier = obj.modifiers.new("Fase", 'BEVEL')
        modifier.width = bevel
        modifier.segments = 2
        modifier.limit_method = 'ANGLE'
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    paint(obj, color, 0.4 if bevel > 0 else 0.0)
    return obj


def part(name, shape, position, size, color, rotation=(0, 0, 0), vertices=10, top=0.0, bevel=0.0, subdivisions=2):
    """Primitive with full extent `size` along Unity x, y, z. shape: cube, cylinder, cone, sphere, facet, torus."""
    loc = B(position)
    rot = tuple(math.radians(r) for r in rotation)
    if shape == "cube":
        bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    elif shape == "cylinder":
        bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=0.5, depth=1, location=loc, rotation=rot)
    elif shape == "cone":
        bpy.ops.mesh.primitive_cone_add(vertices=vertices, radius1=0.5, radius2=0.5 * top, depth=1, location=loc, rotation=rot)
    elif shape == "sphere":
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdivisions, radius=0.5, location=loc, rotation=rot)
    elif shape == "facet":
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.5, location=loc, rotation=rot)
    elif shape == "crystal":
        # Double pyramid (octahedron stretched along local y).
        bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.5, radius2=0, depth=0.5, location=(0, 0, 0))
        upper = bpy.context.active_object
        upper.location = (0, 0, 0.25)
        bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.5, radius2=0, depth=0.5, location=(0, 0, -0.25),
                                        rotation=(math.pi, 0, 0))
        lower = bpy.context.active_object
        upper.select_set(True)
        bpy.context.view_layer.objects.active = upper
        bpy.ops.object.join()
        obj = bpy.context.active_object
        obj.location = loc
        obj.rotation_euler = rot
        return _finish(obj, name, size, color, bevel)
    else:
        raise ValueError(shape)
    return _finish(bpy.context.active_object, name, size, color, bevel)


def torus(name, position, radius, thickness, color, rotation=(0, 0, 0), segments=24, sides=8):
    """Ring of `radius` (centre line) and tube `thickness`, lying in the Unity x-z plane before rotation."""
    bpy.ops.mesh.primitive_torus_add(major_segments=segments, minor_segments=sides, major_radius=radius,
                                     minor_radius=thickness / 2, location=B(position),
                                     rotation=tuple(math.radians(r) for r in rotation))
    obj = bpy.context.active_object
    obj.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    paint(obj, color)
    return obj


def group(name, objects, pivot=(0, 0, 0), parent=None):
    """Joins objects into one mesh named `name` with its origin at `pivot` (Unity space)."""
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    if len(objects) > 1:
        bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = name
    obj.data.name = name
    bpy.context.scene.cursor.location = B(pivot)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    if parent is not None:
        world = obj.matrix_world.copy()
        obj.parent = parent
        obj.matrix_world = world
    return obj


def root(name):
    bpy.ops.object.empty_add(type='PLAIN_AXES', location=(0, 0, 0))
    obj = bpy.context.active_object
    obj.name = name
    return obj


MANIFEST = {}


def export(name, notes):
    os.makedirs(OUT, exist_ok=True)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    triangles = 0
    for obj in meshes:
        triangles += sum(len(p.vertices) - 2 for p in obj.data.polygons)
    lo = [min((obj.matrix_world @ v.co)[k] for obj in meshes for v in obj.data.vertices) for k in range(3)]
    hi = [max((obj.matrix_world @ v.co)[k] for obj in meshes for v in obj.data.vertices) for k in range(3)]
    size_unity = (hi[0] - lo[0], hi[2] - lo[2], hi[1] - lo[1])
    bpy.ops.object.select_all(action='SELECT')
    path = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'},
        apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        mesh_smooth_type='FACE', colors_type='SRGB', add_leaf_bones=False, use_mesh_modifiers=True,
        use_custom_props=False, path_mode='STRIP', embed_textures=False)
    MANIFEST[name] = {
        "size_m": [round(s, 3) for s in size_unity], "triangles": triangles,
        "parts": sorted(o.name for o in bpy.context.scene.objects if o.parent is not None), "notes": notes,
    }
    print("exported", path, triangles, "tris")




# Detail levels of the shell: (segments of round parts, ico subdivisions)
LODS = ((24, 3), (12, 2), (6, 1))


def hover_shell(name, lod, segments, subdivisions, y_low, y_high, radius, pivot):
    """Lens-shaped pearl shell between y_low and y_high: dome on top, petal cone below, a seam band in between."""
    mid = (y_low + y_high) * 0.5
    parts = [
        part(f"Kuppel{lod}", "sphere", (0, mid + (y_high - mid) * 0.35, 0), (radius * 2, (y_high - mid) * 1.3, radius * 2),
             "pearl_teal", subdivisions=subdivisions),
        part(f"Bluete{lod}", "cone", (0, y_low + (mid - y_low) * 0.5, 0), (radius * 1.7, mid - y_low, radius * 1.7), "shell_violet",
             rotation=(180, 0, 0), vertices=segments, top=0.25),
        part(f"Naht{lod}", "cylinder", (0, mid, 0), (radius * 2.08, 0.08, radius * 2.08), "shell_deep", vertices=segments),
    ]
    if lod == 0:
        # Fins only on the closest level: four floating petals around the seam.
        for i in range(4):
            a = i * math.pi / 2 + math.pi / 4
            parts.append(part(f"Flosse{i}", "facet", (math.cos(a) * radius * 1.15, mid, math.sin(a) * radius * 1.15),
                              (0.16, 0.42, 0.3), "pearl", rotation=(0, -math.degrees(a), 0)))
    return group(name, parts, pivot)


def hover_node():
    """Hover node (mast, Mk IV): floating lens around the beam emitter at 3.2 m, tractor field down to the anchor."""
    r = root("HoverNode")
    for lod, (segments, subdivisions) in enumerate(LODS):
        shell = hover_shell(f"Schale_LOD{lod}", lod, segments, subdivisions, 2.55, 3.85, 0.62, (0, 3.2, 0))
        shell.parent = r
    ring = torus("Ring", (0, 3.2, 0), 0.82, 0.07, "pearl", segments=24, sides=6)
    group("Ring", [ring], (0, 3.2, 0), r)
    core = part("Strahlkern", "crystal", (0, 3.2, 0), (0.34, 0.5, 0.34), "glow_violet")
    group("Strahlkern", [core], (0, 3.2, 0), r)
    # Thin tractor field from the lens down towards the anchor: reads as a beam, not as a pillar.
    field = part("Feld", "cone", (0, 1.75, 0), (0.32, 1.6, 0.32), "glow_cyan", vertices=10, top=1.8)
    group("Feld", [field], (0, 0, 0), r)
    export("HoverNode", "Schwebeknoten Mk IV, Anker am Ursprung, Strahlkern bei 3,2 m (OrbHeight), Schale LOD0-2")


def hover_hopper():
    """Hover hopper (Mk IV): floating bowl with a glowing rim, emitter at 1.25 m, a short field below."""
    r = root("HoverHopper")
    for lod, (segments, subdivisions) in enumerate(LODS):
        parts = [
            part(f"Schuessel{lod}", "cone", (0, 0.72, 0), (1.75, 0.6, 1.75), "pearl_teal", vertices=segments, top=0.45),
            part(f"Boden{lod}", "sphere", (0, 0.4, 0), (1.0, 0.36, 1.0), "shell_violet", subdivisions=subdivisions),
            part(f"Rand{lod}", "cylinder", (0, 1.04, 0), (1.82, 0.08, 1.82), "shell_deep", vertices=segments),
        ]
        group(f"Schale_LOD{lod}", parts, (0, 0.7, 0), r)
    ring = torus("Ring", (0, 1.04, 0), 0.92, 0.06, "pearl", segments=24, sides=6)
    group("Ring", [ring], (0, 1.04, 0), r)
    core = part("Strahlkern", "crystal", (0, 1.25, 0), (0.36, 0.46, 0.36), "glow_violet")
    group("Strahlkern", [core], (0, 1.25, 0), r)
    lamp = part("Statusleuchte", "sphere", (0.8, 0.75, 0), (0.2, 0.2, 0.2), "glow_mint", subdivisions=1)
    group("Statusleuchte", [lamp], (0.8, 0.75, 0), r)
    field = part("Feld", "cone", (0, 0.12, 0), (1.2, 0.24, 1.2), "glow_cyan", vertices=12, top=0.6)
    group("Feld", [field], (0, 0, 0), r)
    export("HoverHopper", "Schwebetrichter Mk IV, Anker am Ursprung, Strahlkern bei 1,25 m (HopperHeight), Schale LOD0-2")


MODELS = {"HoverNode": hover_node, "HoverHopper": hover_hopper}


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    manifest_path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "manifest.json")
    if os.path.exists(manifest_path):
        with open(manifest_path, encoding="utf-8") as f:
            MANIFEST.update(json.load(f))
    for name, build in MODELS.items():
        if args and name not in args:
            continue
        reset()
        _materials.clear()
        build()
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(MANIFEST, f, indent=2, ensure_ascii=False, sort_keys=True)


main()
