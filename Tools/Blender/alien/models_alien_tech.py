"""Planet Harvest · Alien-Tech kit (Art Bible "Alien-Tech", 02.12.2026).

Alien hand tools (MiningTool 6-11), alien vehicles (VehicleKind 4-6) and the grav-lift anchor. Self-contained (does
not need ph_lib from the E:\\Planet_Miner export folder): primitives with flat vertex colours like
Tools/Blender/build_models.py, plus

  * material slots "PH_<colour>" and "PH_glow_<colour>" (the game gives glow slots the emissive FieldGlow material),
  * a second UV set "Surface" (u = material class + 1, v = edge mask) read by the FieldFinish shader; alien shells use
    class 10 (iridescent thin film), glow parts class 6 (crystal), dark joints class 3.

Design rules: organic-crystalline, floating segments without axles, rings and lenses, bioluminescent veins, one accent
colour per device. No drill bits, no shovels. Rotating parts are named "Ring" (tools) or "Ring", "Ring2", ...
(vehicles); crawler legs are "Bein0".."Bein5". Hand tools: origin at the grip, working end along +Z, about 0.5 m.

Coordinates are Unity space (x right, y up, z forward, metres). Run headless:

    blender --background --factory-startup --python Tools/Blender/alien/models_alien_tech.py
    blender --background --factory-startup --python Tools/Blender/alien/models_alien_tech.py -- AlienTool_PlasmaLash

Exports FBX to Assets/_Game/Art/Models/AlienTech and writes manifest.json next to this script (sizes, parts, triangles).
Then in Unity: Planet Harvest > Modelle > Import-Einstellungen und Prefabs aktualisieren.
"""
import json
import math
import os
import sys

import bmesh
import bpy

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "Models", "AlienTech")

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


def grip(parent, color="shell_night", length=0.2):
    """Organic grip: tapered stem with three knuckle rings, origin at the hand."""
    stem = part("Griff", "cone", (0, -0.02, -0.02), (0.06, length, 0.06), color, rotation=(-10, 0, 0), vertices=10, top=0.7)
    rings = [torus(f"Knoechel{i}", (0, -0.08 + i * 0.05, -0.02), 0.032, 0.012, "bone", rotation=(0, 0, 0), segments=12, sides=6)
             for i in range(3)]
    return group("Griff", [stem] + rings, (0, 0, 0), parent)


# ---------------------------------------------------------------- hand tools

def resonance_fork():
    """Resonance fork (turquoise): pearl stem, two floating tines without contact, a sound ring between them."""
    r = root("AlienTool_ResonanceFork")
    grip(r)
    body = [part("Schale", "sphere", (0, 0.05, 0.12), (0.11, 0.1, 0.26), "pearl_teal"),
            part("Ader", "cylinder", (0, 0.1, 0.12), (0.012, 0.22, 0.012), "glow_cyan", rotation=(90, 0, 0), vertices=6),
            part("Kragen", "cylinder", (0, 0.05, 0.25), (0.1, 0.04, 0.1), "shell_deep", rotation=(90, 0, 0), vertices=12, bevel=0.005)]
    group("Koerper", body, (0, 0.05, 0.1), r)
    tines = []
    for side in (-1, 1):
        tines.append(part("Zinke", "cone", (side * 0.055, 0.05, 0.42), (0.04, 0.3, 0.05), "pearl", rotation=(90, 0, side * 4),
                          vertices=8, top=0.25))
        tines.append(part("Zinkenspitze", "crystal", (side * 0.06, 0.05, 0.6), (0.03, 0.06, 0.03), "crystal_cyan", rotation=(90, 0, 0)))
    group("Zinken", tines, (0, 0.05, 0.42), r)
    ring = [torus("Ring", (0, 0.05, 0.4), 0.035, 0.01, "glow_cyan", rotation=(90, 0, 0), segments=18, sides=6),
            torus("Ring_Aussen", (0, 0.05, 0.47), 0.05, 0.008, "glow_cyan", rotation=(90, 0, 0), segments=18, sides=6)]
    group("Ring", ring, (0, 0.05, 0.43), r)
    export("AlienTool_ResonanceFork", "Kegel 9 m, Schallringe laufen entlang +Z")


def plasma_lash():
    """Plasma lash (magenta): bulbous pod with two crystal nodes; the plasma thread runs between them."""
    r = root("AlienTool_PlasmaLash")
    grip(r, "dark")
    body = [part("Schale", "sphere", (0, 0.06, 0.1), (0.13, 0.12, 0.22), "pearl_rose"),
            part("Rueckenkamm", "cone", (0, 0.13, 0.08), (0.03, 0.06, 0.16), "shell_violet", rotation=(0, 0, 0), vertices=6, top=0.1),
            part("Ader_L", "cylinder", (-0.05, 0.07, 0.1), (0.01, 0.18, 0.01), "glow_magenta", rotation=(90, 0, 0), vertices=6),
            part("Ader_R", "cylinder", (0.05, 0.07, 0.1), (0.01, 0.18, 0.01), "glow_magenta", rotation=(90, 0, 0), vertices=6)]
    group("Koerper", body, (0, 0.06, 0.1), r)
    nodes = [part("Knoten_L", "crystal", (-0.07, 0.1, 0.3), (0.05, 0.12, 0.05), "crystal_pink", rotation=(70, 0, 20)),
             part("Knoten_R", "crystal", (0.07, 0.02, 0.34), (0.05, 0.12, 0.05), "crystal_pink", rotation=(110, 0, -20)),
             part("Faden", "cylinder", (0, 0.06, 0.32), (0.012, 0.16, 0.012), "glow_magenta", rotation=(90, 0, 60), vertices=6)]
    group("Knoten", nodes, (0, 0.06, 0.32), r)
    ring = [torus("Ring", (0, 0.06, 0.22), 0.06, 0.012, "glow_magenta", rotation=(90, 0, 0), segments=20, sides=6)]
    for i in range(3):
        a = i * 2 * math.pi / 3
        ring.append(part(f"Perle{i}", "sphere", (math.cos(a) * 0.06, 0.06 + math.sin(a) * 0.06, 0.22), (0.02, 0.02, 0.02),
                         "pearl", subdivisions=1))
    group("Ring", ring, (0, 0.06, 0.22), r)
    export("AlienTool_PlasmaLash", "Graben 16 m, Plasmafaden zwischen zwei Kristallknoten")


def gravity_grapple():
    """Gravity grapple (violet): a broad lens ring held by two arched arms in front of a compact body."""
    r = root("AlienTool_GravityGrapple")
    grip(r)
    body = [part("Schale", "sphere", (0, 0.06, 0.08), (0.14, 0.12, 0.18), "shell_violet"),
            part("Bogen_L", "cone", (-0.08, 0.06, 0.2), (0.025, 0.16, 0.025), "pearl", rotation=(80, 0, -25), vertices=6, top=0.4),
            part("Bogen_R", "cone", (0.08, 0.06, 0.2), (0.025, 0.16, 0.025), "pearl", rotation=(80, 0, 25), vertices=6, top=0.4),
            part("Linse", "sphere", (0, 0.06, 0.3), (0.13, 0.13, 0.025), "glow_violet", subdivisions=2)]
    group("Koerper", body, (0, 0.06, 0.1), r)
    ring = [torus("Ring", (0, 0.06, 0.3), 0.1, 0.025, "shell_deep", rotation=(90, 0, 0), segments=24, sides=8),
            torus("Ring_Leuchten", (0, 0.06, 0.31), 0.1, 0.008, "glow_violet", rotation=(90, 0, 0), segments=24, sides=6)]
    for i in range(4):
        a = i * math.pi / 2 + math.pi / 4
        ring.append(part(f"Sporn{i}", "crystal", (math.cos(a) * 0.12, 0.06 + math.sin(a) * 0.12, 0.3), (0.02, 0.05, 0.02),
                         "crystal_cyan", rotation=(0, 90 - math.degrees(a), 0)))
    group("Ring", ring, (0, 0.06, 0.3), r)
    export("AlienTool_GravityGrapple", "Pfropfen r 2,2 m, Linsenring hebt Gestein heraus")


def phase_splitter():
    """Phase splitter (mint): four shell petals around a hollow core; the petals open while cutting."""
    r = root("AlienTool_PhaseSplitter")
    grip(r, "dark", 0.22)
    body = [part("Schale", "cylinder", (0, 0.06, 0.1), (0.13, 0.2, 0.13), "pearl", rotation=(90, 0, 0), vertices=12, bevel=0.01),
            part("Kern", "cylinder", (0, 0.06, 0.28), (0.05, 0.22, 0.05), "glow_mint", rotation=(90, 0, 0), vertices=10),
            part("Kernkragen", "cylinder", (0, 0.06, 0.2), (0.08, 0.03, 0.08), "shell_night", rotation=(90, 0, 0), vertices=12)]
    group("Koerper", body, (0, 0.06, 0.1), r)
    petals = []
    for i in range(4):
        a = i * math.pi / 2
        x, y = math.cos(a) * 0.075, 0.06 + math.sin(a) * 0.075
        petals.append(part(f"Blatt{i}", "sphere", (x, y, 0.32), (0.07, 0.07, 0.24), "pearl_teal"))
        petals.append(part(f"Blattader{i}", "cylinder", (x * 1.35, 0.06 + (y - 0.06) * 1.35, 0.32), (0.008, 0.16, 0.008),
                           "glow_mint", rotation=(90, 0, 0), vertices=5))
    group("Ring", petals, (0, 0.06, 0.32), r)
    export("AlienTool_PhaseSplitter", "Röhre r 3 m, Schalen klappen auf, Voxel zerfallen zu Partikeln")


def nanite_hive():
    """Nanite hive (lime): a cellular orb that releases the swarm; motes circle it."""
    r = root("AlienTool_NaniteHive")
    grip(r, "dark")
    body = [part("Bienenstock", "facet", (0, 0.07, 0.18), (0.17, 0.16, 0.2), "shell_deep"),
            part("Muendung", "cone", (0, 0.07, 0.3), (0.08, 0.06, 0.08), "pearl", rotation=(90, 0, 0), vertices=8, top=0.5)]
    for i in range(7):
        a = i * 2 * math.pi / 7
        body.append(part(f"Zelle{i}", "facet", (math.cos(a) * 0.07, 0.07 + math.sin(a) * 0.06, 0.18 + (i % 2) * 0.03),
                         (0.035, 0.035, 0.035), "glow_lime"))
    group("Koerper", body, (0, 0.07, 0.18), r)
    motes = [torus("Ring", (0, 0.07, 0.18), 0.12, 0.004, "glow_lime", rotation=(90, 0, 0), segments=24, sides=4)]
    for i in range(6):
        a = i * math.pi / 3
        motes.append(part(f"Nanit{i}", "sphere", (math.cos(a) * 0.12, 0.07 + math.sin(a) * 0.12, 0.18), (0.016, 0.016, 0.016),
                          "glow_lime", subdivisions=1))
    group("Ring", motes, (0, 0.07, 0.18), r)
    export("AlienTool_NaniteHive", "Ader, setzt einen Leuchtschwarm aus")


def singularity_launcher():
    """Singularity launcher (black / white): heavy shell with a dark chamber and two white containment rings."""
    r = root("AlienTool_SingularityLauncher")
    grip(r, "dark", 0.22)
    body = [part("Schale", "sphere", (0, 0.07, 0.08), (0.16, 0.15, 0.28), "shell_night"),
            part("Rueckenplatte", "cone", (0, 0.15, 0.06), (0.1, 0.03, 0.22), "pearl", rotation=(0, 0, 0), vertices=6, top=0.6),
            part("Kammer", "sphere", (0, 0.07, 0.3), (0.1, 0.1, 0.1), "dark", subdivisions=3),
            part("Ereignishorizont", "sphere", (0, 0.07, 0.3), (0.06, 0.06, 0.06), "glow_white", subdivisions=2)]
    for side in (-1, 1):
        body.append(part("Stuetzrippe", "cone", (side * 0.07, 0.07, 0.24), (0.02, 0.14, 0.02), "bone", rotation=(90, 0, side * 15),
                         vertices=6, top=0.3))
    group("Koerper", body, (0, 0.07, 0.15), r)
    ring = [torus("Ring", (0, 0.07, 0.3), 0.085, 0.012, "glow_white", rotation=(90, 0, 0), segments=24, sides=6),
            torus("Ring_Quer", (0, 0.07, 0.3), 0.075, 0.01, "glow_white", rotation=(0, 0, 0), segments=24, sides=6)]
    group("Ring", ring, (0, 0.07, 0.3), r)
    export("AlienTool_SingularityLauncher", "Krater 16 m, Mikro-Singularität wird geworfen")


# ---------------------------------------------------------------- vehicles

def drift_collector():
    """Drift collector (cyan): manta-shaped glider (4.4 x 0.9 x 3.6 m), collecting lens underneath, seat on the back."""
    r = root("AlienVehicle_DriftCollector")
    hull = [part("Rumpf", "sphere", (0, 0.55, 0), (1.5, 0.55, 3.4), "pearl_teal"),
            part("Fluegel_L", "cone", (-1.2, 0.5, -0.1), (1.9, 0.12, 2.2), "shell_violet", rotation=(0, 0, 90), vertices=3, top=0.1),
            part("Fluegel_R", "cone", (1.2, 0.5, -0.1), (1.9, 0.12, 2.2), "shell_violet", rotation=(0, 0, -90), vertices=3, top=0.1),
            part("Schwanz", "cone", (0, 0.55, -2.4), (0.18, 1.6, 0.18), "shell_deep", rotation=(-90, 0, 0), vertices=6, top=0.05),
            part("Sitz", "sphere", (0, 0.92, -0.3), (0.5, 0.22, 0.6), "dark"),
            part("Ader", "cylinder", (0, 0.86, 0.6), (0.05, 1.6, 0.05), "glow_cyan", rotation=(90, 0, 0), vertices=6)]
    for side in (-1, 1):
        hull.append(part("Fluegelader", "cylinder", (side * 1.1, 0.58, 0), (0.04, 1.6, 0.04), "glow_cyan", rotation=(90, 0, side * 50), vertices=5))
    group("Rumpf", hull, (0, 0.5, 0), r)
    lens = [torus("Ring", (0, 0.18, 0.9), 0.55, 0.12, "shell_deep", rotation=(0, 0, 0), segments=24, sides=8),
            part("Linse", "sphere", (0, 0.2, 0.9), (0.9, 0.12, 0.9), "glow_cyan")]
    group("Ring", lens, (0, 0.2, 0.9), r)
    group("Sitzpunkt", [part("Sitzpunkt", "cube", (0, 1.05, -0.3), (0.05, 0.05, 0.05), "dark")], (0, 1.05, -0.3), r)
    export("AlienVehicle_DriftCollector", "Schwebe-Sammler: Sammellinse unten (Ring), Laderaum 400 m³")


def crystal_crawler():
    """Crystal crawler (pink): six-legged walker (7 x 4 x 9 m) with a crystal carapace and a front dissolving field."""
    r = root("AlienVehicle_CrystalCrawler")
    shell = [part("Panzer", "facet", (0, 2.6, 0), (5.2, 2.4, 8.0), "shell_violet"),
             part("Bauch", "sphere", (0, 1.9, 0), (4.2, 1.2, 7.0), "flesh"),
             part("Kopf", "facet", (0, 2.3, 4.2), (2.6, 1.6, 2.0), "shell_deep"),
             part("Kabine", "sphere", (0, 3.85, 0.6), (1.4, 0.8, 1.8), "dark"),
             part("Kabinenleuchte", "cylinder", (0, 4.2, 0.6), (0.1, 1.2, 0.1), "glow_magenta", rotation=(90, 0, 0), vertices=6)]
    for i, (x, z, h) in enumerate([(-1.6, -2.5, 1.6), (1.4, -1.0, 1.9), (-0.8, 1.2, 2.2), (1.7, 2.6, 1.4), (0.2, -3.2, 1.2), (-1.9, 0.0, 1.5)]):
        shell.append(part(f"Kristall{i}", "crystal", (x, 3.4 + h * 0.4, z), (0.7, h, 0.7), "crystal_pink", rotation=(0, (1 if x > 0 else -1) * 15, i * 40)))
    group("Panzer", shell, (0, 2.4, 0), r)
    field = [part("Feldplatte", "cylinder", (0, 1.6, 5.3), (4.6, 0.12, 2.4), "glow_magenta", rotation=(90, 0, 0), vertices=12),
             torus("Ring", (0, 1.6, 5.0), 1.6, 0.25, "crystal_pink", rotation=(90, 0, 0), segments=24, sides=8)]
    group("Ring", field, (0, 1.6, 5.0), r)
    for i in range(6):
        side = -1 if i % 2 == 0 else 1
        z = (i // 2 - 1) * 2.6
        # Thigh rises outwards from the body, the shin drops to the ground (spider stance).
        leg = [part("Oberschenkel", "cone", (side * 3.0, 3.1, z), (0.4, 2.2, 0.4), "shell_deep", rotation=(0, side * 60, 0), vertices=6, top=0.6),
               part("Knie", "sphere", (side * 3.95, 3.65, z), (0.5, 0.5, 0.5), "pearl", subdivisions=1),
               part("Unterschenkel", "cone", (side * 4.15, 1.8, z), (0.36, 3.6, 0.36), "pearl", rotation=(0, side * -6, 0), vertices=6, top=0.25),
               part("Kralle", "crystal", (side * 4.3, 0.12, z), (0.32, 0.45, 0.32), "crystal_pink")]
        group(f"Bein{i}", leg, (side * 2.2, 2.6, z), r)
    group("Sitzpunkt", [part("Sitzpunkt", "cube", (0, 4.3, 0.6), (0.05, 0.05, 0.05), "dark")], (0, 4.3, 0.6), r)
    export("AlienVehicle_CrystalCrawler", "Kristall-Krabbler: 6 Beine Bein0..5, Zersetzungsfeld vorn (Ring)")


def leviathan():
    """Leviathan "Corebreaker" (orange): segmented giant (26 x 18 x 60 m); the maw is three counter-rotating rings."""
    r = root("AlienVehicle_Leviathan")
    body = []
    for i in range(9):
        t = i / 8
        z = 18 - i * 5.8
        width = 26 * (1 - 0.55 * t) * (0.85 if i == 0 else 1)
        height = 18 * (1 - 0.6 * t)
        color = "shell_deep" if i % 2 == 0 else "shell_violet"
        body.append(part(f"Segment{i}", "facet", (0, 9, z), (width, height, 8.5), color))
        body.append(part(f"Segmentader{i}", "cylinder", (0, 9 + height * 0.48, z), (0.4, 6, 0.4), "glow_orange", rotation=(90, 0, 0), vertices=6))
        if i in (2, 4, 6):
            for side in (-1, 1):
                body.append(part("Flosse", "cone", (side * width * 0.55, 9, z), (0.8, 7, 4), "pearl", rotation=(0, side * 80, 0), vertices=4, top=0.05))
    body.append(part("Schwanzflosse", "cone", (0, 9, -36), (12, 0.8, 6), "pearl", rotation=(90, 0, 0), vertices=3, top=0.05))
    body.append(part("Kanzel", "sphere", (0, 17.2, 10), (5, 2.6, 7), "dark"))
    body.append(part("Kanzelleuchte", "cylinder", (0, 18.4, 10), (0.3, 5, 0.3), "glow_orange", rotation=(90, 0, 0), vertices=6))
    group("Rumpf", body, (0, 9, 0), r)
    maw = [part("Schlund", "sphere", (0, 9, 22.5), (16, 14, 4), "glow_orange")]
    for k, (radius, name) in enumerate([(11, "Ring"), (8.5, "Ring2"), (6, "Ring3")]):
        ring = [torus(name, (0, 9, 23 + k * 1.2), radius, 1.6 - k * 0.3, "shell_night" if k != 1 else "bone", rotation=(90, 0, 0),
                      segments=32, sides=8)]
        for j in range(8):
            a = j * math.pi / 4 + k * 0.3
            ring.append(part(f"Zahn{k}_{j}", "crystal", (math.cos(a) * radius, 9 + math.sin(a) * radius, 23.6 + k * 1.2),
                             (1.2, 3.2, 1.2), "crystal_cyan", rotation=(0, 270 - math.degrees(a), 0)))
        group(name, ring, (0, 9, 23 + k * 1.2), r)
    group("Schlundkern", maw, (0, 9, 22.5), r)
    group("Sitzpunkt", [part("Sitzpunkt", "cube", (0, 18.8, 10), (0.1, 0.1, 0.1), "dark")], (0, 18.8, 10), r)
    export("AlienVehicle_Leviathan", "Leviathan Kernbrecher: Schlund Ring/Ring2/Ring3 vorn (+Z), Orbitalsog")


def grav_lift_anchor():
    """Grav lift anchor (violet): tripod of bone struts holding a floating crystal; 3.2 m tall."""
    r = root("GravLift_Anchor")
    base = [part("Fuss", "cylinder", (0, 0.15, 0), (1.6, 0.3, 1.6), "shell_deep", vertices=12, bevel=0.04)]
    for i in range(3):
        a = i * 2 * math.pi / 3
        base.append(part(f"Strebe{i}", "cone", (math.cos(a) * 0.45, 1.3, math.sin(a) * 0.45), (0.14, 2.3, 0.14), "bone",
                         rotation=(math.degrees(math.sin(a)) * -0.2, 0, math.degrees(math.cos(a)) * 0.2), vertices=6, top=0.4))
    group("Sockel", base, (0, 0, 0), r)
    crystal = [part("Strahlkern", "crystal", (0, 2.75, 0), (0.5, 0.9, 0.5), "glow_violet"),
               torus("Ring", (0, 2.75, 0), 0.55, 0.06, "pearl", segments=24, sides=6)]
    group("Ring", crystal, (0, 2.75, 0), r)
    export("GravLift_Anchor", "Grav-Lift-Anker am Grubenrand, Strahlkern bei 2,75 m")


MODELS = {
    "AlienTool_ResonanceFork": resonance_fork, "AlienTool_PlasmaLash": plasma_lash,
    "AlienTool_GravityGrapple": gravity_grapple, "AlienTool_PhaseSplitter": phase_splitter,
    "AlienTool_NaniteHive": nanite_hive, "AlienTool_SingularityLauncher": singularity_launcher,
    "AlienVehicle_DriftCollector": drift_collector, "AlienVehicle_CrystalCrawler": crystal_crawler,
    "AlienVehicle_Leviathan": leviathan, "GravLift_Anchor": grav_lift_anchor,
}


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
