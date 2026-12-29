"""Puts pictures side by side: blender -b --factory-startup --python bogen.py -- ZIEL.png SPALTEN BILD ..."""
import sys

import bpy
import numpy as np

out, cols, *names = sys.argv[sys.argv.index("--") + 1:]
cols, tiles = int(cols), []
for n in names:
    i = bpy.data.images.load(n)
    i.colorspace_settings.name = 'Non-Color'
    a = np.empty(i.size[0] * i.size[1] * 4, dtype=np.float32)
    i.pixels.foreach_get(a)
    tiles.append(a.reshape(i.size[1], i.size[0], 4))
while len(tiles) % cols:
    tiles.append(np.ones_like(tiles[0]))
rows = [np.concatenate(tiles[k:k + cols], axis=1) for k in range(0, len(tiles), cols)]
sheet = np.concatenate(rows[::-1], axis=0)
img = bpy.data.images.new("Bogen", sheet.shape[1], sheet.shape[0])
img.colorspace_settings.name = 'Non-Color'
img.pixels.foreach_set(sheet.ravel())
img.filepath_raw, img.file_format = out, 'PNG'
img.save()
