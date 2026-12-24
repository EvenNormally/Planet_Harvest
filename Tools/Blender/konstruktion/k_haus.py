"""Pictures of a small house made of all ten parts (level 0 as exported, from OUT/blend): two storeys of plates, walls with door frame,
posts, stairs and ramp to the roof, railing. The places are those of the joint check (k_fugen.HOUSE)."""
import math
import os

import bpy
from mathutils import Matrix

import k_kit
from k_fugen import HOUSE

K = k_kit.G.K
VIEWS = (
    ("vorne", (13.5, 8.5, 17.0), (1.2, 1.9, 0.4), 38, (-2.0, 0, 5.2, 200)),
    ("hinten", (-15.0, 9.5, -17.5), (0.4, 1.8, -1.2), 38, (2.6, 0, -6.0, 20)),
    ("wandecke", (-6.3, 2.6, 6.6), (-4.0, 2.4, 4.0), 44, None),
    ("deckenecke", (-6.0, 5.6, 5.8), (-3.9, 4.0, 3.9), 40, None),
    ("plattenstoss", (15.6, 1.7, 1.5), (14.0, 0.0, 0.0), 46, None),
    ("plattform_platten", (18.6, 4.2, 1.6), (14.2, 0.0, -4.4), 46, (12.4, 0, -5.6, 60)),
    ("dach", (-1.2, 6.6, 1.5), (1.6, 4.0, -0.6), 50, None),
    ("treppenkopf", (5.4, 5.9, 5.6), (4.2, 4.0, 3.0), 46, None),
    ("rampenfuss", (0.8, 1.9, -14.2), (-1.6, 0.6, -10.6), 46, None),
    ("rampenkopf", (0.6, 5.7, -6.2), (-1.8, 4.0, -4.0), 46, None),
)


LIFT = 0.07                       # the plates are sunk into the ground, which stays below their deck sheets


class Scene:
    """What gebaeude_kit.shots needs of a model."""
    name = "Haus"

    def __init__(self):
        bpy.ops.wm.read_factory_settings(use_empty=True)      # the last part exported is the open file, nothing can be appended from it
        K.reset_scene()
        self.scene = bpy.context.scene


def load(out_dir, name):
    path = os.path.join(out_dir, "blend", name + ".blend")
    with bpy.data.libraries.load(path, link=False) as (source, target):
        target.objects = list(source.objects)
    objects = [o for o in target.objects if o]
    for o in objects:
        bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.update()
    meshes = [(o.data, o.matrix_world.copy()) for o in objects if o.type == 'MESH' and "__L" not in o.name and not o.name.startswith("COL_")]
    for o in objects:
        bpy.data.objects.remove(o)
    return meshes


def pictures(out_dir, house_dir, size=(1600, 900)):
    scene = Scene()
    parts = {name: load(out_dir, name) for name in sorted({p[0] for p in HOUSE})}
    for name, at, quarters in HOUSE:
        place = Matrix.Translation(K.B((at[0], at[1] + LIFT, at[2]))) @ Matrix.Rotation(-math.pi / 2 * quarters, 4, 'Z')
        for mesh, own in parts[name]:
            o = bpy.data.objects.new(name, mesh)
            o.matrix_world = place @ own
            scene.scene.collection.objects.link(o)
    bpy.context.view_layer.update()
    return k_kit.G.shots(scene, house_dir, VIEWS, size)
