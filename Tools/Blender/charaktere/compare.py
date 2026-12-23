"""Side-by-side check against the reference sheet (Docs/Art/Referenzen/Referenz_Charaktere.png, 4 columns Orange Blue
Yellow Green, rows front / side / back): renders each miner orthographically at the sheet's cell size and writes
<dir>/vergleich_<Name>.png = reference cell | render for front, side and back."""
import os

import bpy
import numpy as np

import char_kit as C

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
REFERENCE = os.path.join(ROOT, "Docs", "Art", "Referenzen", "Referenz_Charaktere.png")
ORDER = ("Orange", "Blue", "Yellow", "Green")
# view, camera, height of the picture centre (the sheet's rows sit at slightly different heights)
VIEWS = (("vorne", (0, 0, 12.0), 0.99), ("seite", (-12.0, 0, 0), 0.95), ("hinten", (0, 0, -12.0), 0.94))


def load(path):
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    px = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    bpy.data.images.remove(img)
    return px.reshape(h, w, 4)  # row 0 = bottom


def save(array, path):
    h, w = array.shape[:2]
    img = bpy.data.images.new("cmp", w, h, alpha=True)
    img.pixels.foreach_set(array.astype(np.float32).ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def reference_cell(name, row):
    ref = load(REFERENCE)
    h, w = ref.shape[:2]
    col = ORDER.index(name)
    cw, ch = w // 4, h // 3
    top = h - (row + 1) * ch  # rows counted from the top of the picture
    return ref[top:top + ch, col * cw:(col + 1) * cw]


ZOOM = 2


def compare(name, out_dir, scale=2.12):
    """Renders the visible meshes of the current scene; call after the character is built."""
    os.makedirs(out_dir, exist_ok=True)
    cells = []
    for row, (tag, pos, mid) in enumerate(VIEWS):
        ref = reference_cell(name, row).repeat(ZOOM, axis=0).repeat(ZOOM, axis=1)
        ch, cw = ref.shape[:2]
        C.setup_render((cw, ch), (1, 1, 1))
        path = os.path.join(out_dir, f"{name}_{tag}_ortho.png")
        C.render(path, (pos[0], mid, pos[2]), (0, mid, 0), ortho=scale)
        ours = load(path)
        cells += [ref, ours]
    sheet = np.concatenate(cells, axis=1)
    save(sheet, os.path.join(out_dir, f"vergleich_{name}.png"))
    return sheet
