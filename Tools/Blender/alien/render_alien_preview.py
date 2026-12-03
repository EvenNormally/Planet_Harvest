"""Contact sheet of the Alien-Tech kit: Docs/Art/Alien_Tech_Vorschau.png (tools in front, vehicles behind).

    blender --background --factory-startup --python Tools/Blender/alien/render_alien_preview.py
"""
import math
import os

import bpy

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
MODELS = os.path.join(ROOT, "Assets", "_Game", "Art", "Models", "AlienTech")
OUT = os.path.join(ROOT, "Docs", "Art", "Alien_Tech_Vorschau.png")

# (name, scale, x, y) on the sheet; tools are scaled up to read next to the vehicles.
LAYOUT = [
    ("AlienTool_ResonanceFork", 7, -7.5, 0), ("AlienTool_PlasmaLash", 7, -4.5, 0), ("AlienTool_GravityGrapple", 7, -1.5, 0),
    ("AlienTool_PhaseSplitter", 7, 1.5, 0), ("AlienTool_NaniteHive", 7, 4.5, 0), ("AlienTool_SingularityLauncher", 7, 7.5, 0),
    ("AlienVehicle_DriftCollector", .7, -6.5, 6), ("AlienVehicle_CrystalCrawler", .35, -1.5, 6),
    ("AlienVehicle_Leviathan", .07, 3.5, 6), ("GravLift_Anchor", .9, 8, 6),
]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    for name, scale, x, y in LAYOUT:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=os.path.join(MODELS, name + ".fbx"))
        added = [o for o in bpy.data.objects if o not in before]
        for obj in (o for o in added if o.parent is None):
            obj.scale = tuple(s * scale for s in obj.scale)
            obj.location = (x, y, 0)
            obj.rotation_euler = (obj.rotation_euler[0], obj.rotation_euler[1], math.radians(-35))
    bpy.ops.object.camera_add(location=(0, -16, 10), rotation=(math.radians(62), 0, 0))
    camera = bpy.context.active_object
    camera.data.type = 'ORTHO'
    camera.data.ortho_scale = 21
    scene.camera = camera
    scene.render.engine = 'BLENDER_WORKBENCH'
    shading = scene.display.shading
    shading.light = 'STUDIO'
    shading.color_type = 'VERTEX'
    shading.show_shadows = True
    shading.show_cavity = True
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 900
    world = bpy.data.worlds.new("Hintergrund")
    scene.world = world
    world.color = (0.12, 0.13, 0.2)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    scene.render.filepath = OUT
    bpy.ops.render.render(write_still=True)
    print("rendered", OUT)


main()
