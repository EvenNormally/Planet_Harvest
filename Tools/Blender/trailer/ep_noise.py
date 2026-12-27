"""Stand-in planet: deterministic noises of a 3D position (numpy). Position in, value out: seamless on the sphere by construction."""
import numpy as np

F4 = np.float32
_rng = np.random.default_rng(340)
PERM = _rng.permutation(256).astype(np.int32)
PERM = np.concatenate([PERM, PERM, PERM])
_g = _rng.normal(size=(256, 3))
GRAD = (_g / np.linalg.norm(_g, axis=1, keepdims=True)).astype(F4)
CELL = _rng.random((256, 5)).astype(F4)                 # feature point (3), height, spare


def _hash(x, y, z):
    return PERM[PERM[PERM[x & 255] + (y & 255)] + (z & 255)]


def noise(p, size, salt=0):
    """Gradient noise, about -1..1, features of about `size` metres."""
    q = p / F4(size) + F4(salt * 17.31)
    c = np.floor(q)
    f = (q - c).astype(F4)
    c = c.astype(np.int32)
    w = f * f * f * (f * (f * 6 - 15) + 10)
    x, y, z = c[..., 0], c[..., 1], c[..., 2]
    fx, fy, fz = f[..., 0], f[..., 1], f[..., 2]
    a = [PERM[(x + i) & 255] for i in (0, 1)]
    out = 0
    for i in (0, 1):
        wi = w[..., 0] if i else 1 - w[..., 0]
        for j in (0, 1):
            wj = wi * (w[..., 1] if j else 1 - w[..., 1])
            b = PERM[a[i] + ((y + j) & 255)]
            for k in (0, 1):
                g = GRAD[PERM[b + ((z + k) & 255)]]
                out = out + wj * (w[..., 2] if k else 1 - w[..., 2]) * (g[..., 0] * (fx - i) + g[..., 1] * (fy - j) + g[..., 2] * (fz - k))
    return out * F4(1.6)


def fbm(p, size, octaves=3, salt=0, gain=0.5):
    total, amp, norm = 0, 1.0, 0.0
    for o in range(octaves):
        total = total + amp * noise(p, size / 2 ** o, salt + 7 * o)
        norm += amp
        amp *= gain
    return total / F4(norm)


def ridged(p, size, octaves=2, salt=0):
    """Rounded crests with narrow valleys turned upside down: 0..1, 1 on the crest line."""
    total, amp, norm = 0, 1.0, 0.0
    for o in range(octaves):
        v = np.clip(1 - np.abs(noise(p, size / 2 ** o, salt + 11 * o)) * 1.5, 0, 1)
        total = total + amp * v * v
        norm += amp
        amp *= 0.45
    return total / F4(norm)


def blocks(p, size, salt=0, tilt=0.5):
    """Chunky rock: Voronoi blocks with a tilted flat top each. Returns (top height -1..1, gap 0..1: distance to the next block)."""
    q = p / F4(size) + F4(salt * 13.7)
    c = np.floor(q).astype(np.int32)
    f = (q - c).astype(F4)
    shape = p.shape[:-1]
    f1, f2 = np.full(shape, 9, F4), np.full(shape, 9, F4)
    top = np.zeros(shape, F4)
    for i in (-1, 0, 1):
        for j in (-1, 0, 1):
            for k in (-1, 0, 1):
                h = _hash(c[..., 0] + i, c[..., 1] + j, c[..., 2] + k)
                r = CELL[h]
                dx = f[..., 0] - (i + r[..., 0])
                dy = f[..., 1] - (j + r[..., 1])
                dz = f[..., 2] - (k + r[..., 2])
                d = np.sqrt(dx * dx + dy * dy + dz * dz)
                g = GRAD[h]
                t = (r[..., 3] * 2 - 1) * F4(0.75) + F4(tilt) * (g[..., 0] * dx + g[..., 1] * dy + g[..., 2] * dz)
                near = d < f1
                f2 = np.where(near, f1, np.minimum(f2, d))
                top = np.where(near, t, top)
                f1 = np.where(near, d, f1)
    return top, f2 - f1
