"""Planet Harvest · Space Elevator v5: comparison sheets (game screenshot | v4 render | v5 render), Blender + numpy.

    blender -b --factory-startup --python Tools/Blender/elevator/se5_compare.py

Writes BlenderExports/SpaceElevator/v5/Renders/SE5_Vergleich_Front.png and SE5_Vergleich_Draufsicht.png.
"""
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import se5_kit as K  # noqa: E402

RENDERS = os.path.join(K.OUT, "Renders")
SHOTS = os.path.join(K.PROJECT, "Docs", "Reports", "Screenshots", "Elevator")
W, H = 960, 540


def load(path):
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    bpy.data.images.remove(img)
    # fit into W x H (nearest neighbour, letterboxed)
    s = min(W / w, H / h)
    nw, nh = int(w * s), int(h * s)
    ys = (np.arange(nh) / s).astype(int).clip(0, h - 1)
    xs = (np.arange(nw) / s).astype(int).clip(0, w - 1)
    out = np.zeros((H, W, 4), dtype=np.float32)
    out[..., 3] = 1
    oy, ox = (H - nh) // 2, (W - nw) // 2
    out[oy:oy + nh, ox:ox + nw] = a[ys][:, xs]
    return out


def sheet(name, paths):
    tiles = [load(p) for p in paths]
    gap = np.ones((H, 8, 4), dtype=np.float32)
    row = tiles[0]
    for t in tiles[1:]:
        row = np.concatenate([row, gap, t], axis=1)
    h, w = row.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=False)
    img.pixels.foreach_set(row.ravel())
    img.filepath_raw = os.path.join(RENDERS, name + ".png")
    img.file_format = 'PNG'
    img.save()
    print("[se5] sheet", img.filepath_raw)


sheet("SE5_Vergleich_Front", [os.path.join(SHOTS, "basis_vorn.jpg"), os.path.join(RENDERS, "SE5_01_Overview_v4.png"),
                              os.path.join(RENDERS, "SE5_01_Overview_v5.png")])
sheet("SE5_Vergleich_Draufsicht", [os.path.join(SHOTS, "basis_oben.jpg"), os.path.join(RENDERS, "SE5_02_DeckTop_v4.png"),
                                   os.path.join(RENDERS, "SE5_02_DeckTop_v5.png")])
