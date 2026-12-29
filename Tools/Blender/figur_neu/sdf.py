"""Smooth surfaces from distance fields: every part of the figure is a function (points -> signed distance), meshed as even
quads and pulled onto the exact surface, so nothing is faceted. Space: x = right hand side of the figure, y = forward,
z = up, metres."""
import bpy
import numpy as np
import openvdb


def V(*a):
    return np.array(a, dtype=np.float64)


def smin(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def ease(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def keys(x, table):
    """Smooth curve through (x, value) pairs."""
    xs, ys = np.array([k[0] for k in table], float), np.array([k[1] for k in table], float)
    m = np.gradient(ys, xs)
    x = np.clip(x, xs[0], xs[-1])
    i = np.clip(np.searchsorted(xs, x, side="right") - 1, 0, len(xs) - 2)
    h = xs[i + 1] - xs[i]
    u = (x - xs[i]) / h
    u2, u3 = u * u, u * u * u
    return ys[i] * (2 * u3 - 3 * u2 + 1) + m[i] * h * (u3 - 2 * u2 + u) + ys[i + 1] * (3 * u2 - 2 * u3) + m[i + 1] * h * (u3 - u2)


def ellipsoid(p, c, r):
    q = p - np.asarray(c)
    r = np.asarray(r, float)
    k0 = np.linalg.norm(q / r, axis=1)
    k1 = np.linalg.norm(q / (r * r), axis=1)
    return k0 * (k0 - 1) / np.maximum(k1, 1e-9)


def chain(p, pts):
    """Distance to a polyline and metres along it at the nearest point."""
    best, along, run = np.full(len(p), 1e9), np.zeros(len(p)), 0.0
    for a, b in zip(pts[:-1], pts[1:]):
        a, b = np.asarray(a, float), np.asarray(b, float)
        ab = b - a
        n = float(np.linalg.norm(ab))
        t = np.clip((p - a) @ ab / (n * n), 0, 1)
        d = np.linalg.norm(p - a - t[:, None] * ab, axis=1)
        near = d < best
        best = np.where(near, d, best)
        along = np.where(near, run + t * n, along)
        run += n
    return best, along


def limb(p, pts, radius):
    d, s = chain(p, pts)
    return d - keys(s, radius)


def rod(p, a, b, ra, rb=None):
    n = float(np.linalg.norm(np.asarray(b, float) - np.asarray(a, float)))
    d, s = chain(p, [a, b])
    return d - (ra + ((rb if rb is not None else ra) - ra) * s / n)


def frame(z, y=(0, 0, 1)):
    """Rows: local axes x, y, z in world space, z given, y near the given one."""
    z = np.asarray(z, float) / np.linalg.norm(z)
    x = np.cross(y, z)
    x /= np.linalg.norm(x)
    return np.stack([x, np.cross(z, x), z])


def box(p, c, half, r, R=None):
    q = p - np.asarray(c)
    if R is not None:
        q = q @ R.T
    q = np.abs(q) - (np.asarray(half) - r)
    return np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(axis=1), 0) - r


def disc(p, c, axis, radius, half, r):
    """Rounded cylinder."""
    q = p - np.asarray(c)
    axis = np.asarray(axis, float) / np.linalg.norm(axis)
    h = q @ axis
    rad = np.sqrt(np.maximum((q * q).sum(axis=1) - h * h, 0))
    a, b = rad - radius + r, np.abs(h) - half + r
    return np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - r


def ring(p, c, axis, radius, tube):
    q = p - np.asarray(c)
    axis = np.asarray(axis, float) / np.linalg.norm(axis)
    h = q @ axis
    rad = np.sqrt(np.maximum((q * q).sum(axis=1) - h * h, 0))
    return np.hypot(rad - radius, h) - tube


def polygon(x, y, pts, r=0.0):
    """Signed distance to a polygon in a plane, corners rounded by r."""
    pts = np.asarray(pts, float)
    d, sign = np.full(len(x), 1e9), np.ones(len(x))
    for i in range(len(pts)):
        (ax, ay), (bx, by) = pts[i], pts[i - 1]
        ex, ey, wx, wy = bx - ax, by - ay, x - ax, y - ay
        t = np.clip((wx * ex + wy * ey) / (ex * ex + ey * ey), 0, 1)
        d = np.minimum(d, (wx - ex * t) ** 2 + (wy - ey * t) ** 2)
        c1, c2, c3 = y >= ay, y < by, ex * wy > ey * wx
        sign = np.where((c1 & c2 & c3) | (~c1 & ~c2 & ~c3), -sign, sign)
    return sign * np.sqrt(d) - r


def shell(region, surface, offset, thick, k=0.010):
    """A plate that follows a surface: inside `region`, `offset` above it, half as thick as `thick`; soft edges."""
    return smax(region, np.abs(surface - offset) - thick, k)


# ------------------------------------------------------------------ noise
def noise(p, seed=0):
    """Smooth value noise, -1 .. 1."""
    i = np.floor(p).astype(np.int64)
    f = p - i
    f = f * f * f * (f * (f * 6 - 15) + 10)

    def corner(dx, dy, dz):
        n = ((i[:, 0] + dx) * 374761393 + (i[:, 1] + dy) * 668265263 + (i[:, 2] + dz) * 2147483647 + seed * 1274126177) & 0xFFFFFFFF
        n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF
        return ((n ^ (n >> 16)) & 0xFFFF) / 32767.5 - 1

    x, y, z = f[:, 0], f[:, 1], f[:, 2]
    mix = lambda a, b, t: a + (b - a) * t
    a = mix(mix(corner(0, 0, 0), corner(1, 0, 0), x), mix(corner(0, 1, 0), corner(1, 1, 0), x), y)
    b = mix(mix(corner(0, 0, 1), corner(1, 0, 1), x), mix(corner(0, 1, 1), corner(1, 1, 1), x), y)
    return mix(a, b, z)


# ------------------------------------------------------------------ meshing
def gradient(fn, p, e=5e-4):
    g = np.empty_like(p)
    for k in range(3):
        d = np.zeros(3)
        d[k] = e
        g[:, k] = (fn(p + d) - fn(p - d)) / (2 * e)
    return g


def pull(fn, p, rounds=4, step=0.01):
    """Moves points onto the surface fn = 0."""
    for _ in range(rounds):
        g = gradient(fn, p)
        move = (fn(p) / np.maximum((g * g).sum(axis=1), 0.05))[:, None] * g
        size = np.linalg.norm(move, axis=1, keepdims=True)
        p = p - move * np.minimum(1, step / np.maximum(size, 1e-12))
    return p


def surface(fn, lo, hi, cell, relax=4):
    """(points, quads) of fn = 0 within the box, even quads of size `cell`."""
    lo, hi = np.asarray(lo, float), np.asarray(hi, float)
    n = np.ceil((hi - lo) / cell).astype(int) + 1
    xs = [lo[k] + cell * np.arange(n[k]) for k in range(3)]
    field = np.empty(n, dtype=np.float32)
    yz = np.stack(np.meshgrid(xs[1], xs[2], indexing="ij"), -1).reshape(-1, 2)
    slab = max(1, 400000 // len(yz))
    for i in range(0, n[0], slab):
        part = xs[0][i:i + slab]
        p = np.concatenate([np.column_stack([np.full(len(yz), x), yz]) for x in part])
        field[i:i + slab] = fn(p).reshape(len(part), n[1], n[2])
    grid = openvdb.FloatGrid(1.0)
    grid.copyFromArray(np.clip(field, -4 * cell, 4 * cell))
    pts, quads = grid.convertToQuads(isovalue=0.0)
    p = pts.astype(np.float64) * cell + lo
    quads = np.asarray(quads, dtype=np.int64)
    # even out the quads and go back to the surface
    a = np.concatenate([quads[:, 0], quads[:, 1], quads[:, 2], quads[:, 3]])
    b = np.concatenate([quads[:, 1], quads[:, 2], quads[:, 3], quads[:, 0]])
    count = np.maximum(np.bincount(a, minlength=len(p)) + np.bincount(b, minlength=len(p)), 1)[:, None]
    p = pull(fn, p, 2, cell)
    for _ in range(relax):
        near = np.zeros_like(p)
        for k in range(3):
            near[:, k] = np.bincount(a, p[b, k], len(p)) + np.bincount(b, p[a, k], len(p))
        p = pull(fn, p + 0.6 * (near / count - p), 1, cell)
    p = pull(fn, p, 3, cell)
    # outward winding
    q = p[quads]
    normal = np.cross(q[:, 2] - q[:, 0], q[:, 3] - q[:, 1])
    if (normal * gradient(fn, q.mean(axis=1))).sum() < 0:
        quads = quads[:, ::-1]
    return p, quads


def normals(p, quads):
    q = p[quads]
    n = np.cross(q[:, 2] - q[:, 0], q[:, 3] - q[:, 1])
    out = np.zeros_like(p)
    for c in range(4):
        for k in range(3):
            out[:, k] += np.bincount(quads[:, c], n[:, k], len(p))
    return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-12)


def mesh_object(name, p, quads, material=None, **attributes):
    """Smooth-shaded object; the undeformed place and normal go along as attributes, so weave and seams stick to the cloth."""
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(p.tolist(), [], quads.tolist())
    mesh.shade_smooth()
    data = {"rest": p, "restn": normals(p, quads), **attributes}
    for key, value in data.items():
        value = np.asarray(value, dtype=np.float32)
        vector = value.ndim == 2
        a = mesh.attributes.new(key, 'FLOAT_VECTOR' if vector else 'FLOAT', 'POINT')
        a.data.foreach_set("vector" if vector else "value", value.ravel())
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if material:
        mesh.materials.append(material)
    return obj
