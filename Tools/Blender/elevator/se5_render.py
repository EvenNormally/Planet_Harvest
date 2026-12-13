"""Planet Harvest · Space Elevator v5: review renders (presentation objects are temporary, never saved).

    blender -b <v5>.blend --factory-startup --python Tools/Blender/elevator/se5_render.py -- [names...]

Names: overview overview_v4 top top_v4 teleporter clay_foot clay_edge clay_arch water (default: all).
Writes BlenderExports/SpaceElevator/v5/Renders/SE5_*.png.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import se5_kit as K  # noqa: E402
import se5_layout as Lo  # noqa: E402

RENDERS = os.path.join(K.OUT, "Renders")
PLANET_R = 120.0


def lin(h):
    return tuple(K.srgb_to_linear(c) for c in K.hexc(h))


def simple_mat(name, color, rough=0.85, vc=False):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bs = m.node_tree.nodes.get("Principled BSDF")
    bs.inputs["Base Color"].default_value = (*color, 1)
    bs.inputs["Roughness"].default_value = rough
    if vc:
        node = m.node_tree.nodes.new("ShaderNodeVertexColor")
        node.layer_name = "Col"
        m.node_tree.links.new(node.outputs["Color"], bs.inputs["Base Color"])
    return m


def setup_world():
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE'
    sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    sc.render.film_transparent = False
    sc.view_settings.view_transform = 'Standard'
    sc.view_settings.look = 'None'
    sc.view_settings.exposure = -0.35
    try:
        sc.eevee.taa_render_samples = 64
        sc.eevee.use_shadows = True
        sc.eevee.use_raytracing = True
    except AttributeError:
        pass
    w = bpy.data.worlds.get("SE5_World") or bpy.data.worlds.new("SE5_World")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes.get("Background")
    sky = nt.nodes.get("SE5_Sky") or nt.nodes.new("ShaderNodeTexSky")
    sky.name = "SE5_Sky"
    try:
        sky.sky_type = 'MULTIPLE_SCATTERING'
    except TypeError:
        sky.sky_type = 'NISHITA'
    sky.sun_elevation = math.radians(38)
    sky.sun_rotation = math.radians(150)
    nt.links.new(sky.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = 0.28
    sun = bpy.data.objects.get("SE5_Sun")
    if not sun:
        sun = bpy.data.objects.new("SE5_Sun", bpy.data.lights.new("SE5_Sun", 'SUN'))
        sc.collection.objects.link(sun)
    sun.data.energy = 3.6
    sun.data.angle = math.radians(1.5)
    return sun


def aim(sun, elev, azim):
    sun.rotation_euler = (math.radians(90 - elev), 0, math.radians(azim))


def planet():
    if bpy.data.objects.get("SE5_Planet"):
        return bpy.data.objects["SE5_Planet"]
    bpy.ops.mesh.primitive_uv_sphere_add(segments=160, ring_count=80, radius=PLANET_R, location=K.B((0, -PLANET_R - 0.35, 0)))
    p = bpy.context.active_object
    p.name = "SE5_Planet"
    p.data.materials.append(simple_mat("SE5_Grass", lin("#6FBF4A"), 0.9))
    for poly in p.data.polygons:
        poly.use_smooth = True
    return p


def camera(name, pos, target, lens=24.0, ortho=None):
    cam = bpy.data.objects.get(name)
    if not cam:
        cam = bpy.data.objects.new(name, bpy.data.cameras.new(name))
        bpy.context.scene.collection.objects.link(cam)
    cam.location = K.B(pos)
    d = K.B(target) - K.B(pos)
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    if ortho:
        cam.data.type = 'ORTHO'
        cam.data.ortho_scale = ortho
    else:
        cam.data.type = 'PERSP'
        cam.data.lens = lens
    cam.data.clip_end = 2000
    bpy.context.scene.camera = cam
    return cam


def show(v5=True, v4=False):
    lc = bpy.context.view_layer.layer_collection.children
    for c in lc:
        if c.name == "PH_SpaceElevator":
            c.exclude = not v5
        elif c.name.startswith("REF_"):
            c.exclude = not v4
        elif c.name.startswith("PH_Elevator_LOD"):
            c.exclude = True
    if v4:
        vc = simple_mat("SE5_RefVertexColour", (0.8, 0.8, 0.8), 0.6, vc=True)
        for o in bpy.data.collections["REF_SpaceElevator_v4"].objects:
            if o.type == 'MESH':
                if o.name.startswith("REF_COL_"):
                    o.hide_render = True
                    continue
                for s in o.material_slots:
                    if s.material and "Glow" not in s.material.name and "glow" not in s.material.name:
                        s.material = vc
    for o in bpy.data.objects:
        if o.get("ph_collider"):
            o.hide_render = True


def render(name, clay=False):
    vl = bpy.context.view_layer
    vl.material_override = simple_mat("SE5_Clay", (0.62, 0.62, 0.62), 0.7) if clay else None
    os.makedirs(RENDERS, exist_ok=True)
    path = os.path.join(RENDERS, "SE5_%s.png" % name)
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("[se5] render", path)


def main(names):
    sun = setup_world()
    planet()
    W = Lo.WALK
    tp = Lo.tp_centre()
    jobs = {
        # front-reference camera of Docs/Reports/Screenshots/Elevator/basis_vorn.jpg (ramp towards the camera)
        "overview": lambda: (show(True), aim(sun, 38, 160), camera("SE5_CamFront", (0, 17.0, 72.0), (0, 24.0, 0), 20.0),
                             render("01_Overview_v5")),
        "overview_v4": lambda: (show(False, True), aim(sun, 38, 160), camera("SE5_CamFront", (0, 17.0, 72.0), (0, 24.0, 0), 20.0),
                                render("01_Overview_v4")),
        "top": lambda: (show(True), aim(sun, 60, 160), camera("SE5_CamTop", (0, 140, 0.01), (0, 0, 0), ortho=48.0),
                        render("02_DeckTop_v5")),
        "top_v4": lambda: (show(False, True), aim(sun, 60, 160), camera("SE5_CamTop", (0, 140, 0.01), (0, 0, 0), ortho=48.0),
                           render("02_DeckTop_v4")),
        # player eye height on the deck in front of the intake hopper, looking out onto the balcony
        "teleporter": lambda: (show(True), aim(sun, 32, 120),
                               camera("SE5_CamTele", (15.75, W + 1.7, -1.1), (tp.x + 0.3, W + 1.5, tp.z + 0.4), 16.0),
                               render("03_Teleporter_EyeHeight")),
        "clay_foot": lambda: (show(True), aim(sun, 12, 200), camera("SE5_CamFoot", (6.5, W + 2.6, 15.5), (0, W + 3.4, 4.0), 22.0),
                              render("04_Clay_MastFoot", clay=True)),
        "clay_edge": lambda: (show(True), aim(sun, 10, 250), camera("SE5_CamEdge", tuple(K.polar(23.5, 30, 1.6)),
                                                                     tuple(K.polar(17.0, 52, 2.0)), 22.0),
                              render("05_Clay_DeckEdge", clay=True)),
        "clay_arch": lambda: (show(True), aim(sun, 14, 60), camera("SE5_CamArch", tuple(Lo.tp_point(1.6, 5.2, 1.9)),
                                                                    tuple(Lo.tp_point(0.2, 1.6, 2.2)), 20.0),
                              render("06_Clay_FieldArch", clay=True)),
        # v5.1: the water connection on the rim and its riser up the tower (ENTSCHEIDUNGEN.md #239)
        "water": lambda: (show(True), aim(sun, 30, 140), camera("SE5_CamWater", tuple(K.polar(31.0, 8, 9.0)),
                                                                 tuple(K.polar(12.0, 34, 7.0)), 22.0),
                          render("07_WaterPort")),
    }
    for n in names or list(jobs):
        jobs[n]()


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    main(argv)
