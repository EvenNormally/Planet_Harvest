"""Stand-in planet: the cube-sphere sample grid (six faces of 1281 x 1281), its seams, filters and metric.

Everything here works in Unity axes (x right, y up, z forward), metres, planet centre at the origin. Fields are arrays [6, side, side]
indexed [face, i, j]. Neighbouring faces share their edge samples; `snap` makes shared samples bit-identical, `pad` continues a field
across the edges so that filters and slopes do not know where a face ends.
"""
import json
import os
from concurrent.futures import ThreadPoolExecutor

import numpy as np

F4, F8 = np.float32, np.float64


def parallel(fn, items):
    """numpy releases the GIL in its loops, so the six faces run side by side."""
    with ThreadPoolExecutor(6) as ex:
        return list(ex.map(fn, items))


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


class Grid:
    PAD = 40                                             # samples a field can be continued across an edge (about 16 m)

    def __init__(self, folder):
        self.folder = folder
        with open(os.path.join(folder, "basis.json"), encoding="utf-8") as f:
            m = self.meta = json.load(f)
        self.n, self.side, self.R0 = m["n"], m["side"], float(m["radius"])
        self.N, self.U, self.V = (np.array(m[k], F8) for k in ("faceN", "faceU", "faceV"))
        s = self.side
        load = lambda name, t: np.stack([np.fromfile(os.path.join(folder, "face%d.%s" % (f, name)), t).reshape(s, s) for f in range(6)])  # noqa: E731
        self.base = load("radius.f32", "<f4")
        self.biome = load("biome.u8", "u1")
        self.water = load("water.u8", "u1")
        levels = np.zeros(256, F4)
        for w in m["water"]:
            levels[w["index"]] = w["level"]
        self.level = levels[self.water]                  # 0 where the sample belongs to no water body
        self.sea = next(w["index"] for w in m["water"] if w["sea"])
        self.dirs = np.stack([self.direction(f, *np.meshgrid(np.arange(s), np.arange(s), indexing="ij")) for f in range(6)])
        self._seams()
        # the baked files disagree by a fraction of a millimetre on a few shared samples: one value for all from here on
        raw = self.base.copy()
        self.raw_differing, _ = self.seam_error(self.base)
        self.snap(self.base)
        self.raw_change = (int(np.count_nonzero(raw != self.base)), float(np.abs(raw - self.base).max()))
        self.class_seams = [int(self.seam_error(x.astype(F4))[0]) for x in (self.biome, self.water)]
        self._border()
        self._metric()

    # -------------------------------------------------------------- mapping
    def direction(self, f, i, j):
        a = np.tan((2 * np.asarray(i, F8) / self.n - 1) * np.pi / 4)[..., None]
        b = np.tan((2 * np.asarray(j, F8) / self.n - 1) * np.pi / 4)[..., None]
        d = self.N[f] + self.U[f] * a + self.V[f] * b
        return d / np.linalg.norm(d, axis=-1, keepdims=True)

    def locate(self, d):
        """Face and fractional sample (i, j) of unit directions [..., 3]."""
        f = np.argmax(d @ self.N.T, axis=-1)
        w = np.sum(d * self.N[f], -1)
        i = (np.arctan(np.sum(d * self.U[f], -1) / w) / (np.pi / 4) + 1) * self.n / 2
        j = (np.arctan(np.sum(d * self.V[f], -1) / w) / (np.pi / 4) + 1) * self.n / 2
        return f, np.clip(i, 0, self.n), np.clip(j, 0, self.n)

    def sample(self, field, d):
        """Bilinear value of a field at unit directions."""
        f, i, j = self.locate(d)
        i0, j0 = np.minimum(i.astype(int), self.n - 1), np.minimum(j.astype(int), self.n - 1)
        a, b = i - i0, j - j0
        g = lambda p, q: field[f, i0 + p, j0 + q]        # noqa: E731
        return (g(0, 0) * (1 - b) + g(0, 1) * b) * (1 - a) + (g(1, 0) * (1 - b) + g(1, 1) * b) * a

    # -------------------------------------------------------------- seams
    def _seams(self):
        """Groups of samples that are one point on the sphere: 12 edges with 1279 pairs, 8 corners with three samples."""
        s, n = self.side, self.n
        ii, jj = np.meshgrid(np.arange(s), np.arange(s), indexing="ij")
        rim = np.flatnonzero((ii == 0) | (ii == n) | (jj == 0) | (jj == n))
        ids = (np.arange(6)[:, None] * s * s + rim).ravel()
        key = np.round(self.dirs.reshape(-1, 3)[ids] * 1e6).astype(np.int64)
        _, inv, count = np.unique(key, axis=0, return_inverse=True, return_counts=True)
        inv = inv.ravel()
        assert np.count_nonzero(count == 2) == 12 * (n - 1) and np.count_nonzero(count == 3) == 8 and count.min() == 2, "seam groups"
        self.seam_ids, self.seam_group, self.seam_count = ids, inv, count

    def snap(self, field):
        """Shared samples get the mean of their two or three values: bit-identical afterwards."""
        flat = field.reshape(-1)
        total = np.bincount(self.seam_group, flat[self.seam_ids].astype(F8))
        flat[self.seam_ids] = (total / self.seam_count)[self.seam_group].astype(field.dtype)
        return field

    def seam_error(self, field):
        """(number of seam groups whose samples differ in any bit, largest difference)."""
        v = field.reshape(-1)[self.seam_ids]
        lo, hi = np.full(len(self.seam_count), np.inf), np.full(len(self.seam_count), -np.inf)
        np.minimum.at(lo, self.seam_group, v)
        np.maximum.at(hi, self.seam_group, v)
        return int(np.count_nonzero(lo != hi)), float((hi - lo).max())

    # -------------------------------------------------------------- continuation across edges
    def _border(self):
        k, s = self.PAD, self.side
        a = np.arange(-k, s + k)
        ii, jj = np.meshgrid(a, a, indexing="ij")
        self._out = np.flatnonzero((ii < 0) | (ii > self.n) | (jj < 0) | (jj > self.n))
        self._src = []
        for f in range(6):
            g, i, j = self.locate(self.direction(f, ii.ravel()[self._out], jj.ravel()[self._out]))
            i0, j0 = np.minimum(i.astype(int), self.n - 1), np.minimum(j.astype(int), self.n - 1)
            self._src.append(((g * s + i0) * s + j0, (i - i0).astype(F4), (j - j0).astype(F4)))

    def pad(self, field, f):
        """Face f of a field with PAD samples of its neighbours on every side."""
        k, s = self.PAD, self.side
        out = np.zeros((s + 2 * k, s + 2 * k), F4)
        out[k:-k, k:-k] = field[f]
        flat = field.reshape(-1)
        at, a, b = self._src[f]
        out.reshape(-1)[self._out] = (flat[at] * (1 - b) + flat[at + 1] * b) * (1 - a) + (flat[at + s] * (1 - b) + flat[at + s + 1] * b) * a
        return out

    # -------------------------------------------------------------- filters
    @staticmethod
    def _box(a, r, axis):
        a = np.moveaxis(a, axis, 0)
        c = np.cumsum(np.concatenate([np.repeat(a[:1], r + 1, 0), a, np.repeat(a[-1:], r, 0)]).astype(F8), axis=0)
        return np.moveaxis(((c[2 * r + 1:] - c[:-2 * r - 1]) / (2 * r + 1)).astype(F4), 0, axis)

    def blur(self, field, metres):
        """Soft (three box passes) low-pass with about this radius on the ground."""
        r = max(1, int(round(metres / 0.42 / 1.8)))
        k = self.PAD

        def one(f):
            a = self.pad(field, f)
            for _ in range(3):
                a = self._box(self._box(a, r, 0), r, 1)
            return a[k:-k, k:-k]
        return self.snap(np.stack(parallel(one, range(6))))

    def shrink(self, field, metres):
        """Minimum over a square neighbourhood of about this radius."""
        k, r = self.PAD, max(1, int(round(metres / 0.4)))

        def one(f):
            a = self.pad(field, f)
            for axis in (0, 1):
                b = np.moveaxis(a, axis, 0).copy()
                src = np.moveaxis(a, axis, 0)
                for d in range(1, r + 1):
                    b[d:] = np.minimum(b[d:], src[:-d])
                    b[:-d] = np.minimum(b[:-d], src[d:])
                a = np.moveaxis(b, 0, axis)
            return a[k:-k, k:-k]
        return self.snap(np.stack(parallel(one, range(6))))

    # -------------------------------------------------------------- metric
    def _metric(self):
        """Inverse first fundamental form of the grid on the sphere of radius R0, per unit of i and j (the same on every face)."""
        c = np.arange(self.side)
        ii, jj = np.meshgrid(c, c, indexing="ij")
        e = 0.5
        tu = (self.direction(0, ii + e, jj) - self.direction(0, ii - e, jj)) * self.R0
        tv = (self.direction(0, ii, jj + e) - self.direction(0, ii, jj - e)) * self.R0
        E, F, G = np.sum(tu * tu, -1), np.sum(tu * tv, -1), np.sum(tv * tv, -1)
        D = E * G - F * F
        self.met = [x.astype(F4) for x in (E, F, G)]
        self.inv = [(x / D).astype(F4) for x in (G, -F, E)]
        self.step = (float(np.sqrt(min(E.min(), G.min()))), float(np.sqrt(max(E.max(), G.max()))))

    def along(self, field, guide, reach, count):
        """Mean of a field along the level lines of `guide`, +-reach metres, with a soft window: cleans the staircase of cliff lines."""
        k, s = self.PAD, self.side
        E, F, G = self.met
        ii, jj = np.meshgrid(np.arange(s, dtype=F4), np.arange(s, dtype=F4), indexing="ij")

        def one(f):
            a, q = self.pad(field, f), self.pad(guide, f)
            hu = q[k + 2:k + 2 + s, k:-k] - q[k - 2:k - 2 + s, k:-k]
            hv = q[k:-k, k + 2:k + 2 + s] - q[k:-k, k - 2:k - 2 + s]
            cu, cv = -hv, hu
            scale = 1 / np.sqrt(np.maximum(E * cu * cu + 2 * F * cu * cv + G * cv * cv, 1e-12))
            cu, cv = cu * scale, cv * scale
            total, norm = 0, 0
            for t in np.linspace(-1, 1, count):
                w = 1 - 0.8 * t * t
                x, y = ii + cu * F4(t * reach) + k, jj + cv * F4(t * reach) + k
                x0, y0 = x.astype(np.int32), y.astype(np.int32)
                u, v = x - x0, y - y0
                at = x0 * a.shape[1] + y0
                r = a.reshape(-1)
                total = total + F4(w) * ((r[at] * (1 - v) + r[at + 1] * v) * (1 - u) + (r[at + a.shape[1]] * (1 - v) + r[at + a.shape[1] + 1] * v) * u)
                norm += w
            return (total / F4(norm)).astype(F4)
        return self.snap(np.stack(parallel(one, range(6))))

    def gradient(self, field, span=1):
        """Rise per metre of ground: magnitude and unit direction uphill (3D tangent vector), central difference over +-span samples."""
        k, s = self.PAD, self.side
        guu, guv, gvv = self.inv

        def one(f):
            a = self.pad(field, f)
            hu = (a[k + span:k + span + s, k:-k] - a[k - span:k - span + s, k:-k]) / (2 * span)
            hv = (a[k:-k, k + span:k + span + s] - a[k:-k, k - span:k - span + s]) / (2 * span)
            cu, cv = guu * hu + guv * hv, guv * hu + gvv * hv
            mag = np.sqrt(np.maximum(cu * hu + cv * hv, 0))
            # tangent vectors of the grid from the analytic mapping
            a_ = np.arange(s)
            q = np.pi / 4 * 2 / self.n
            ta = np.tan((2 * a_ / self.n - 1) * np.pi / 4)
            sec = ((1 + ta * ta) * q).astype(F4)
            inv = 1 / np.sqrt(1 + ta[:, None] ** 2 + ta[None, :] ** 2)
            d = self.dirs[f]

            def tangent(axis, rate):
                t = axis - d * (d @ axis)[..., None]
                return (t * (rate * inv)[..., None] * self.R0).astype(F4)
            g = tangent(self.U[f], sec[:, None]) * cu[..., None] + tangent(self.V[f], sec[None, :]) * cv[..., None]
            g /= np.maximum(np.linalg.norm(g, axis=-1, keepdims=True), 1e-6)
            return mag, g
        r = parallel(one, range(6))
        return self.snap(np.stack([x[0] for x in r])), np.stack([x[1] for x in r])
