"""Planet Harvest · Space Elevator v5: tileable surface textures for the Blender materials (Blender 5.1, numpy).

    blender --background --factory-startup --python Tools/Blender/elevator/se5_textures.py

Writes BlenderExports/SpaceElevator/v5/Textures/SE_T_*.png (greyscale, 512 px, seamless):
  SE_T_Grunge      paint wear mask (fractal noise; low values chip first)
  SE_T_AntiSlip    raised diamond tread with grit (bump height)
  SE_T_PanelSeams  fine panel seams and rivet rows (bump height)
  SE_T_Brushed     brushed-steel streaks (roughness variation)
The game uses the same ideas procedurally in Resources/FieldFinish.shader (no image textures in Unity, ART_BIBLE).
"""
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import se5_kit as K  # noqa: E402

N = 512
rng = np.random.default_rng(5)


def value_noise(cells):
    """Seamless value noise: random grid with wrap-around, smooth interpolation."""
    grid = rng.random((cells, cells))
    t = np.arange(N) * cells / N
    i0 = np.floor(t).astype(int)
    f = t - i0
    f = f * f * (3 - 2 * f)
    i1 = (i0 + 1) % cells
    a = grid[np.ix_(i0, i0)]
    b = grid[np.ix_(i0, i1)]
    c = grid[np.ix_(i1, i0)]
    d = grid[np.ix_(i1, i1)]
    fx = f[None, :]
    fy = f[:, None]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def fractal(base, octaves, gain=0.5):
    out = np.zeros((N, N))
    amp, total = 1.0, 0.0
    for o in range(octaves):
        out += value_noise(base * 2 ** o) * amp
        total += amp
        amp *= gain
    return out / total


def norm(a):
    a = a - a.min()
    return a / max(1e-6, a.max())


def save(name, a):
    a = np.clip(a, 0, 1)
    img = bpy.data.images.new(name, N, N, alpha=False, float_buffer=False)
    rgba = np.ones((N, N, 4), dtype=np.float32)
    rgba[..., 0] = rgba[..., 1] = rgba[..., 2] = a
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = os.path.join(K.TEXTURES, name + ".png")
    img.file_format = 'PNG'
    img.save()
    print("[se5] texture", img.filepath_raw)


os.makedirs(K.TEXTURES, exist_ok=True)

# paint wear: blotchy, with fine speckle so chips have ragged borders
grunge = norm(fractal(4, 6, 0.55) * 0.8 + value_noise(64) * 0.2)
save("SE_T_Grunge", grunge)

# anti-slip: raised diamond lozenges in alternating directions (classic tread plate) + grit
y, x = np.mgrid[0:N, 0:N] / N
cells = 8
u, v = (x * cells) % 1.0, (y * cells) % 1.0
odd = ((np.floor(x * cells) + np.floor(y * cells)) % 2).astype(bool)
du, dv = u - 0.5, v - 0.5
c, s = np.cos(np.pi / 4), np.sin(np.pi / 4)
ru = np.where(odd, du * c - dv * s, du * c + dv * s)
rv = np.where(odd, du * s + dv * c, -du * s + dv * c)
lozenge = np.clip(1 - (np.abs(ru) / 0.36) ** 2 - (np.abs(rv) / 0.09) ** 2, 0, 1) ** 0.5
grit = value_noise(256)
save("SE_T_AntiSlip", np.clip(lozenge * 0.75 + grit * 0.25, 0, 1))

# panel seams: 4 x 4 panels per tile, recessed 2 px seams, rivet rows 10 px inside the seams
seams = np.ones((N, N))
pitch = N // 4
for k in range(4):
    seams[k * pitch:k * pitch + 2, :] = 0.15
    seams[:, k * pitch:k * pitch + 2] = 0.15
rivet = np.zeros((N, N))
yy, xx = np.mgrid[0:N, 0:N]
for k in range(4):
    for j in range(16):
        for cx, cy in ((k * pitch + 10, j * 32 + 16), (j * 32 + 16, k * pitch + 10)):
            rivet = np.maximum(rivet, np.clip(1 - ((xx - cx) ** 2 + (yy - cy) ** 2) / 9.0, 0, 1))
seams = np.clip(seams * (0.92 + 0.08 * value_noise(32)) + rivet * 0.25, 0, 1)
save("SE_T_PanelSeams", seams)

# brushed steel: long streaks along x
streak = value_noise(8)[:, :1].repeat(N, axis=1) * 0.3
fine = np.repeat(rng.random((N, 1)), N, axis=1)
brushed = norm(streak + fine * 0.5 + value_noise(128) * 0.2)
save("SE_T_Brushed", brushed)
