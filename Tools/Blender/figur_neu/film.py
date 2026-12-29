"""Pictures of clips from the finished file, then one film.
  blender -b Figur_Orange.blend --python film.py -- bild CLIP:RUNDEN ...
  blender -b --factory-startup --python film.py -- film ZIEL.mp4 CLIP ..."""
import glob
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import szene  # noqa: E402

mode, *args = sys.argv[sys.argv.index("--") + 1:]
out = os.path.join(HERE, "out", "film")
s = bpy.context.scene
if mode == "bild":
    szene.eevee((720, 900), 16)
    for part in args:
        clip, rounds = part.split(":")
        rig, act = bpy.data.objects["Rig"], bpy.data.actions[clip]
        rig.animation_data.action = act
        szene.look((3.1, 5.0, 1.6), (0, 0, 1.06), 82)
        n = int(act.frame_end) + (0 if act.use_cyclic else 1)
        for i in range(n):
            s.frame_set(i)
            szene.shot(os.path.join(out, clip, "%04d.png" % i))
        print("CLIP", clip, n, flush=True)
else:
    s.sequence_editor_create()
    at = 1
    strips = s.sequence_editor.strips
    for part in args[1:]:
        clip, rounds = part.split(":")
        files = sorted(glob.glob(os.path.join(out, clip, "*.png"))) * int(rounds)
        strip = strips.new_image(clip + str(at), files[0], 1, at)
        for f in files[1:]:
            strip.elements.append(os.path.basename(f))
        at += len(files)
    s.frame_start, s.frame_end = 1, at - 1
    s.render.fps = 30
    size = bpy.data.images.load(files[0]).size
    s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = size[0], size[1], 100
    s.view_settings.view_transform = 'Standard'
    s.render.image_settings.media_type = 'VIDEO'
    s.render.image_settings.file_format = 'FFMPEG'
    s.render.ffmpeg.format, s.render.ffmpeg.codec = 'MPEG4', 'H264'
    s.render.ffmpeg.constant_rate_factor = 'HIGH'
    s.render.filepath = args[0]
    bpy.ops.render.render(animation=True)
    print("FILM", at - 1)
