"""Encodes a folder of numbered frames (f0000.jpg …) into an H.264 MP4 with Blender's built-in FFmpeg.

    blender --background --factory-startup --python encode_frames.py -- <frame_dir> <out.mp4> <fps>
"""
import os
import sys

import bpy

frame_dir, out_path, fps = sys.argv[sys.argv.index("--") + 1:][:3]
frames = sorted(f for f in os.listdir(frame_dir) if f.lower().endswith((".jpg", ".png")))
if not frames:
    raise SystemExit(f"no frames in {frame_dir}")

scene = bpy.context.scene
first = bpy.data.images.load(os.path.join(frame_dir, frames[0]))
width, height = first.size
scene.render.resolution_x, scene.render.resolution_y = width, height
scene.render.resolution_percentage = 100
scene.render.fps = int(fps)
scene.render.fps_base = 1.0
scene.sequence_editor_create()
strip = scene.sequence_editor.strips.new_image("frames", os.path.join(frame_dir, frames[0]), 1, 1) \
    if hasattr(scene.sequence_editor, "strips") else \
    scene.sequence_editor.sequences.new_image("frames", os.path.join(frame_dir, frames[0]), 1, 1)
for name in frames[1:]:
    strip.elements.append(name)
scene.frame_start, scene.frame_end = 1, len(frames)
scene.render.use_sequencer = True
if hasattr(scene.render.image_settings, "media_type"):
    scene.render.image_settings.media_type = 'VIDEO'  # Blender 5: video formats sit behind the media type
scene.render.image_settings.file_format = 'FFMPEG'
scene.render.ffmpeg.format = 'MPEG4'
scene.render.ffmpeg.codec = 'H264'
scene.render.ffmpeg.constant_rate_factor = 'HIGH'
scene.render.ffmpeg.ffmpeg_preset = 'GOOD'
scene.render.filepath = out_path
bpy.ops.render.render(animation=True)
print(f"[encode] {len(frames)} frames at {fps} fps -> {out_path}")
