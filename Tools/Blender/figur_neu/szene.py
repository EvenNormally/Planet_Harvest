"""Studio, cameras and rendering."""
import math

import bpy
from mathutils import Vector


def studio():
    """A plain light room like the reference sheet: one sun, everything else comes from the toon light of the materials."""
    import stoffe as M
    s = bpy.context.scene
    world = bpy.data.worlds.new("Studio")
    s.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0, 0, 0, 1)
    pts, n = [(-9.0, 0.0), (3.0, 0.0)], 24
    pts += [(3.0 + 2.0 * math.sin(a), 2.0 - 2.0 * math.cos(a)) for a in (i / n * math.pi / 2 for i in range(1, n + 1))] + [(5.0, 9.0)]
    verts = [(x, -y, z) for y, z in pts for x in (-14, 14)]
    mesh = bpy.data.meshes.new("Studio")
    mesh.from_pydata(verts, [], [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(pts) - 1)])
    floor = bpy.data.objects.new("Studio", mesh)
    s.collection.objects.link(floor)
    floor.visible_shadow = False
    k = M.Nodes("Studio")
    lamp = k.node('ShaderNodeShaderToRGB', [k.node('ShaderNodeBsdfDiffuse', {'Color': (1, 1, 1, 1), 'Normal': (0, 0, 1)})])
    ao = k.node('ShaderNodeAmbientOcclusion', {'Distance': .35}, out=1, samples=12)
    lit = k.mul(k.step(k.split(lamp)[0], .05, .45), k.step(ao, .1, .9, .55, 1))
    z = k.split(k.node('ShaderNodeNewGeometry'))[2]
    lit = k.math('MAXIMUM', lit, k.step(z, .02, .3))  # no shadow on the wall
    k.put(k.t.nodes["Material Output"].inputs[0], k.node('ShaderNodeEmission', {'Color': k.mix(lit, M.rgb("#A9A3B8"), M.rgb("#E9E6DF"))}))
    k.t.nodes.remove(k.bsdf)
    mesh.materials.append(k.mat)
    d = bpy.data.lights.new("Sonne", 'SUN')
    d.energy, d.angle = math.pi, math.radians(2.5)
    o = bpy.data.objects.new("Sonne", d)
    o.rotation_euler = Vector(M.SUN).to_track_quat('Z', 'Y').to_euler()
    s.collection.objects.link(o)
    cam = bpy.data.objects.new("Kamera", bpy.data.cameras.new("Kamera"))
    s.collection.objects.link(cam)
    s.camera = cam
    s.view_settings.view_transform = 'Standard'  # the colours of the game, no film curve
    s.view_settings.look = 'None'
    return cam


def look(at, target, lens=70, turn=0):
    """`turn` turns the figure, not the camera: the light stays in front."""
    bpy.data.objects["Rig"].rotation_euler.z = math.radians(turn)
    cam = bpy.context.scene.camera
    cam.location = at
    cam.rotation_euler = (Vector(target) - Vector(at)).to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = lens


def eevee(size, samples=32):
    s = bpy.context.scene
    s.render.engine = 'BLENDER_EEVEE'
    s.eevee.taa_render_samples = samples
    s.eevee.use_raytracing = False
    s.render.resolution_x, s.render.resolution_y = size
    s.render.resolution_percentage = 100


def shot(path):
    d = bpy.context.scene.camera.location
    bpy.data.objects["Studio"].rotation_euler.z = math.atan2(-d.x, d.y)  # the wall is always behind the figure
    bpy.context.scene.render.image_settings.file_format = 'PNG'
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


VIEWS = {"vorn": ((0, 6.2, 1.25), (0, 0, 1.0), 85), "schraeg": ((3.0, 4.9, 1.75), (0, 0, 1.0), 85), "hinten": ((3.0, 4.9, 1.9), (0, 0, 1.0), 85, 190),
         "seite": ((3.0, 5.0, 1.4), (0, 0, 1.0), 85, 60), "helm": ((.95, 2.1, 1.85), (0, .05, 1.66), 85), "schulter": ((1.3, 1.9, 1.75), (.27, 0, 1.33), 110), "helmseite": ((1.9, 2.6, 2.35), (0, 0, 1.80), 62), "helmhinten": ((.9, 3.0, 2.2), (0, 0, 1.80), 62, 180), "stoff": ((1.1, 1.9, 1.15), (.12, 0, 1.0), 85),
         "beine": ((1.2, 2.2, .75), (.03, .03, .36), 80), "hand": ((1.7, .9, 1.0), (.36, 0, .92), 85)}
