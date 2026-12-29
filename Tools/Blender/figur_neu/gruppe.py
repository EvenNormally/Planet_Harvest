"""All five miners in one scene: blender -b --factory-startup --python gruppe.py -- bild ZIEL.png | film CLIP:RUNDEN ..."""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import szene  # noqa: E402

mode, *args = sys.argv[sys.argv.index("--") + 1:]
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)
s = bpy.context.scene
rigs = []
for i, name in enumerate(("Rot", "Orange", "Blau", "Gelb", "Gruen")):
    file = os.path.join(HERE, "Figur_%s.blend" % name if mode == "bild" else "out/%s.fern.blend" % name)
    with bpy.data.libraries.load(file) as (src, dst):
        dst.collections = ["Figur_" + name]
        clips = list(src.actions)
        dst.actions = list(clips)
    kit = dst.collections[0]
    s.collection.children.link(kit)
    rig = next(o for o in kit.objects if o.type == 'ARMATURE')
    rig.location.x = (2.26, 1.16, .10, -1.08, -2.26)[i]  # seen from the front, Rot stands on the left
    rigs.append((rig, dict(zip(clips, dst.actions))))
szene.studio()
rigs[0][0].name = "Rig"
s.render.fps = 30


def camera():
    cam = s.camera
    cam.location = (0, 8.6, 1.75)
    szene.look((0, 8.6, 1.75), (0, 0, 1.12), 53)


if mode == "bild":
    szene.eevee((1920, 1080), 48)
    for i, (rig, acts) in enumerate(rigs):
        rig.animation_data.action = acts["Stehen"]
    camera()
    s.frame_set(60)
    szene.shot(args[0])
else:
    szene.eevee((1280, 720), 12)
    camera()
    for part in args:
        clip, first, last = part.split(":")
        for f in range(int(first), int(last)):
            for rig, acts in rigs:
                a = acts[clip]
                rig.animation_data.action = a
                end = a.frame_end
                g = f % end if a.use_cyclic else min(f, end)

                rig["t"] = g
            pose = {}
            for rig, acts in rigs:  # evaluate each at its own frame, keep the pose
                s.frame_set(int(rig["t"]))
                pose[rig.name] = [(pb.name, pb.rotation_quaternion.copy(), pb.location.copy()) for pb in rig.pose.bones]
            for rig, acts in rigs:
                rig.animation_data.action = None
                for n, q, l in pose[rig.name]:
                    rig.pose.bones[n].rotation_quaternion, rig.pose.bones[n].location = q, l
            bpy.context.view_layer.update()
            szene.shot(os.path.join(HERE, "out", "film", clip, "%04d.png" % f))
        print("CLIP", part, flush=True)
