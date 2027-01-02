"""Planet Harvest · tidies the triangles of a closed skin (pure Python, no Blender): used by mesh_fuse.py after the solver.

    skin = Skin(points, triangles)          # triangles: (a, b, c, colour, source)
    skin.tidy()
    points, triangles = skin.result()

Two moves only, each checked on its own before it is made, so the skin can never tear, pinch or fold:
  collapse(gone, stay)   a point moves onto its neighbour
  flip(a, b)             the edge between two triangles turns to their other two points
tidy() removes needles and caps (hair thin triangles), folds, points that lie on a flat face or a straight edge, and voids nobody can
see; then it turns the edges inside every flat face until the triangles are as even as they can be.
"""
import math

THIN, LOW = 7e-4, 3e-5          # a triangle lower than this share of its longest edge, or than this (metres), is a sliver
WELD = 2e-4                     # edges shorter than this go
NEEDLE = 2.5e-3                 # the short edge of a sliver goes up to this length
FLAT = math.cos(math.radians(0.3))
DRIFT = 5e-5                    # a point may go only if the skin passes this close to its place


def sub(a, b):
    return a[0] - b[0], a[1] - b[1], a[2] - b[2]


def cross(a, b):
    return a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]


def dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def size(a):
    return math.sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2])


class Skin:
    def __init__(self, points, triangles):
        self.p = [tuple(float(c) for c in q) for q in points]
        self.t = {}
        self.at = [set() for _ in self.p]
        for i, (a, b, c, color, src) in enumerate(triangles):
            self.t[i] = (a, b, c, color, src)
            for v in (a, b, c):
                self.at[v].add(i)

    # ---- questions
    def n2(self, a, b, c):
        p = self.p
        return cross(sub(p[b], p[a]), sub(p[c], p[a]))

    def normal(self, t):
        return self.n2(*self.t[t][:3])

    def around(self, v):
        return {q for t in self.at[v] for q in self.t[t][:3]} - {v}

    def length(self, a, b):
        return size(sub(self.p[a], self.p[b]))

    def shape(self, a, b, c):
        """Height over the longest edge, as a share of it, and that height in metres."""
        p = self.p
        long = max(size(sub(p[a], p[b])), size(sub(p[b], p[c])), size(sub(p[c], p[a])))
        if long < 1e-12:
            return 0.0, 0.0
        h = size(self.n2(a, b, c)) / long
        return h / long, h

    def thin(self, t):
        q, h = self.shape(*self.t[t][:3])
        return q < THIN or h < LOW

    def edges(self):
        return {(a, b) if a < b else (b, a) for t in self.t.values() for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0]))}

    def good(self):
        """Closed, and no two triangles on the same points."""
        count = {}
        for a, b, c, *_ in self.t.values():
            for k in ((a, b), (b, c), (c, a)):
                k = k if k[0] < k[1] else (k[1], k[0])
                count[k] = count.get(k, 0) + 1
        return bool(self.t) and all(n == 2 for n in count.values()) and len({frozenset(t[:3]) for t in self.t.values()}) == len(self.t)

    # ---- moves
    def _drop(self, t):
        for v in self.t.pop(t)[:3]:
            self.at[v].discard(t)

    def _may(self, gone, stay, exact):
        both = self.at[gone] & self.at[stay]
        if len(both) != 2:
            return False
        tips = {v for t in both for v in self.t[t][:3]} - {gone, stay}
        if len(tips) != 2 or self.around(gone) & self.around(stay) != tips:
            return False
        if len(self.at[gone]) + len(self.at[stay]) < 9 and len(self.around(gone) | self.around(stay)) <= 4:
            return False                                    # a tetrahedron would fall flat
        for t in self.at[gone] - both:
            tri = self.t[t][:3]
            new = tuple(stay if v == gone else v for v in tri)
            n0, n1 = self.n2(*tri), self.n2(*new)
            s0, s1 = size(n0), size(n1)
            q0, h0 = self.shape(*tri)
            q1, h1 = self.shape(*new)
            if exact:
                if s1 < 1e-12 or abs(dot(n1, sub(self.p[gone], self.p[stay]))) > DRIFT * s1 or dot(n0, n1) < FLAT * s0 * s1 or (q1 < max(THIN * 3, min(q0, 0.03)) or h1 < LOW * 3):
                    return False
            elif q0 > THIN and h0 > LOW:
                if dot(n0, n1) < 0.94 * s0 * s1 or (q1 < THIN and q1 < q0):
                    return False
            elif s1 > 2e-9 and q1 > THIN and not self._fits(t, n1, gone):
                return False
        return True

    def _fits(self, t, n, gone):
        """A sliver may grow into a real triangle only if it does not stand against the faces beside it."""
        for a, b in ((0, 1), (1, 2), (2, 0)):
            a, b = self.t[t][a], self.t[t][b]
            for o in self.at[a] & self.at[b]:
                if o != t and not self.thin(o):
                    m = self.normal(o)
                    if dot(n, m) < -0.9 * size(n) * size(m):
                        return False
        return True

    def collapse(self, gone, stay, exact=False):
        if not self._may(gone, stay, exact):
            return False
        for t in self.at[gone] & self.at[stay]:
            self._drop(t)
        for t in list(self.at[gone]):
            a, b, c, color, src = self.t[t]
            self.t[t] = (stay if a == gone else a, stay if b == gone else b, stay if c == gone else c, color, src)
            self.at[gone].discard(t)
            self.at[stay].add(t)
        return True

    def pair(self, a, b):
        """(left triangle, right triangle, tip left, tip right) of an edge, left = the one that runs from a to b; None if it cannot turn."""
        both = self.at[a] & self.at[b]
        if len(both) != 2:
            return None
        left = right = None
        for t in both:
            x, y, z, *_ = self.t[t]
            if (a, b) in ((x, y), (y, z), (z, x)):
                left = t
            else:
                right = t
        if left is None or right is None:
            return None
        c = next(v for v in self.t[left][:3] if v != a and v != b)
        d = next(v for v in self.t[right][:3] if v != a and v != b)
        return None if c == d or self.at[c] & self.at[d] else (left, right, c, d)

    def flip(self, a, b, like=None):
        """(a, b, c) + (b, a, d)  ->  (a, d, c) + (d, b, c)."""
        q = self.pair(a, b)
        if q is None:
            return False
        left, right, c, d = q
        color = self.t[like if like is not None else left][3:]
        self._drop(left)
        self._drop(right)
        for t, tri in ((left, (a, d, c)), (right, (d, b, c))):
            self.t[t] = (*tri, *color)
            for v in tri:
                self.at[v].add(t)
        return True

    # ---- steps
    def twins(self):
        seen = {}
        for t, tri in list(self.t.items()):
            k = frozenset(tri[:3])
            if len(k) < 3:
                self._drop(t)
            elif k in seen:
                self._drop(t)
                self._drop(seen.pop(k))
            else:
                seen[k] = t

    def _short_first(self, a, b, exact=False):
        return self.collapse(a, b, exact) or self.collapse(b, a, exact) if len(self.at[a]) <= len(self.at[b]) else self.collapse(b, a, exact) or self.collapse(a, b, exact)

    def weld(self, least):
        done = 0
        for a, b in sorted((e for e in self.edges() if self.length(*e) < least), key=lambda e: self.length(*e)):
            if self.at[a] & self.at[b]:
                done += self._short_first(a, b)
        return done

    def slivers(self):
        done = 0
        for t in [t for t in self.t if self.thin(t)]:
            if t not in self.t or not self.thin(t):
                continue
            tri = self.t[t][:3]
            e = sorted(((self.length(tri[i], tri[(i + 1) % 3]), tri[i], tri[(i + 1) % 3]) for i in range(3)))
            if e[0][0] < NEEDLE and self._short_first(e[0][1], e[0][2]):
                done += 1
                continue
            _, a, b = e[2]
            q = self.pair(a, b)
            if q is None:
                continue
            left, right, c, d = q
            if left != t:
                a, b, left, right, c, d = b, a, right, left, d, c
            before = min(self.shape(a, b, c)[0], self.shape(b, a, d)[0])
            n0, n1, m = self.n2(a, d, c), self.n2(d, b, c), self.normal(right)
            after = min(self.shape(a, d, c)[0], self.shape(d, b, c)[0])
            s = size(m)
            if after > before * 1.02 and (self.thin(right) or all(size(n) < 2e-9 or dot(n, m) > 0.9 * size(n) * s for n in (n0, n1))):
                done += self.flip(a, b, right)
        return done

    def folds(self):
        done = 0
        for a, b in self.edges():
            q = self.pair(a, b)
            if q is None:
                continue
            left, right, c, d = q
            n, m = self.normal(left), self.normal(right)
            if dot(n, m) > -0.99 * size(n) * size(m):
                continue
            if size(self.n2(a, d, c)) + size(self.n2(d, b, c)) < (size(n) + size(m)) * 0.999:
                done += self.flip(a, b, left if size(n) > size(m) else right)
        return done

    def spare(self):
        """Points that shape nothing: inside a flat face of one colour, or on a straight edge between two of them."""
        done = 0
        for v in range(len(self.p)):
            ts = self.at[v]
            if not ts:
                continue
            bent, torn = [], False
            for w in self.around(v):
                both = list(self.at[v] & self.at[w])
                if len(both) != 2:
                    torn = True
                    break
                n, m = self.normal(both[0]), self.normal(both[1])
                if self.t[both[0]][3] != self.t[both[1]][3] or dot(n, m) < FLAT * size(n) * size(m):
                    bent.append(w)
            if torn or len(bent) not in (0, 2):
                continue
            if bent:
                u, w = sub(self.p[bent[0]], self.p[v]), sub(self.p[v], self.p[bent[1]])
                if dot(u, w) <= 0 or size(cross(u, w)) > DRIFT * self.length(*bent):
                    continue
            for w in sorted(bent or self.around(v), key=lambda w: self.length(v, w)):
                if self.collapse(v, w, True):
                    done += 1
                    break
        return done

    def even(self):
        """Delaunay inside flat faces of one colour: no needless long triangles."""
        todo, done = list(self.edges()), 0
        limit = len(todo) * 6
        while todo and limit:
            limit -= 1
            a, b = todo.pop()
            q = self.pair(a, b) if self.at[a] & self.at[b] else None
            if q is None:
                continue
            left, right, c, d = q
            if self.t[left][3] != self.t[right][3]:
                continue
            n, m = self.normal(left), self.normal(right)
            s, r = size(n), size(m)
            if s < 1e-12 or r < 1e-12 or dot(n, m) < FLAT * s * r:
                continue
            x, y = self.n2(a, d, c), self.n2(d, b, c)
            if min(dot(x, n), dot(y, n)) < 1e-9 * s or dot(x, n) < 0.99 * size(x) * s or dot(y, n) < 0.99 * size(y) * s:
                continue
            p = self.p
            u, w, e, f = sub(p[a], p[c]), sub(p[b], p[c]), sub(p[a], p[d]), sub(p[b], p[d])
            # the two angles opposite the edge add up to more than 180 degrees
            if s * dot(e, f) + r * dot(u, w) < -1e-9 * (s + r) and self.flip(a, b, left):
                done += 1
                todo += [(a, c), (c, b), (b, d), (d, a)]
        return done

    def split(self, a, b, point):
        """A new point on the edge a-b: both triangles become two."""
        m = len(self.p)
        self.p.append(point)
        self.at.append(set())
        fresh = max(self.t) + 1
        for t in list(self.at[a] & self.at[b]):
            tri = self.t[t]
            self._drop(t)
            for old in (a, b):
                new = tuple(m if v == old else v for v in tri[:3])
                self.t[fresh] = (*new, *tri[3:])
                for v in new:
                    self.at[v].add(fresh)
                fresh += 1
        return m

    def crease(self, a, b):
        """Two faces meet here at an angle or in two colours."""
        two = list(self.at[a] & self.at[b])
        if len(two) != 2:
            return False
        n, m = self.normal(two[0]), self.normal(two[1])
        return self.t[two[0]][3] != self.t[two[1]][3] or dot(n, m) < FLAT * size(n) * size(m)

    def ease(self):
        """A strip with points on one side only leaves thin triangles to its far corner: the other side gets a point across from them."""
        done = 0
        for t in [t for t in self.t if self.thin(t)]:
            if t not in self.t or not self.thin(t):
                continue
            tri = self.t[t][:3]
            near, a, b = min((self.length(tri[i], tri[(i + 1) % 3]), tri[i], tri[(i + 1) % 3]) for i in range(3))
            c = next(v for v in tri if v != a and v != b)
            mid = tuple((x + y) / 2 for x, y in zip(self.p[a], self.p[b]))
            far, best = size(sub(mid, self.p[c])), None
            for x in self.around(c) - {a, b}:
                way = sub(self.p[x], self.p[c])
                long = size(way)
                k = dot(sub(mid, self.p[c]), way) / max(long * long, 1e-18)
                if not 0 < k < 1 or min(k, 1 - k) * long < 4 * WELD:
                    continue
                at = tuple(q + w * k for q, w in zip(self.p[c], way))
                off = size(sub(mid, at))
                if 2 * WELD < off < 0.35 * far and len(self.at[c] & self.at[x]) == 2:
                    rank = (not self.crease(c, x), off)     # the far rim of the strip before an edge inside it
                    if best is None or rank < best[0]:
                        best = (rank, x, at)
            if best:
                self.split(c, best[1], best[2])
                done += 1
                continue
            for e in (a, b):                                # the end of a strip: a point close by on its rim
                long = self.length(e, c)
                k = 12 * near / long
                if k < 0.4 and near > 4 * WELD and self.crease(e, c):
                    self.split(e, c, tuple(q + (w - q) * k for q, w in zip(self.p[e], self.p[c])))
                    done += 1
                    break
        return done

    def apart(self, gap=1e-3, close=6e-5):
        """Two corners of the skin that touch in one point (bodies that meet tip to tip) part by a millimetre."""
        cells = {}
        for v, q in enumerate(self.p):
            if self.at[v]:
                cells.setdefault(tuple(round(c / close) for c in q), []).append(v)
        for (x, y, z), here in list(cells.items()):
            near = [w for i in (-1, 0, 1) for j in (-1, 0, 1) for k in (-1, 0, 1) for w in cells.get((x + i, y + j, z + k), ())]
            for v in here:
                if not any(w < v and self.length(v, w) < close for w in near):
                    continue
                ring = [w for w in self.around(v) if self.length(v, w) > 4 * gap]
                if not ring:
                    continue
                way = [0.0, 0.0, 0.0]
                for w in ring:
                    d = sub(self.p[w], self.p[v])
                    way = [q + c / size(d) for q, c in zip(way, d)]
                long = size(way)
                if long > 1e-6:
                    self.p[v] = tuple(q + c / long * gap for q, c in zip(self.p[v], way))

    def bodies(self):
        seen, out = set(), []
        for t in self.t:
            if t in seen:
                continue
            seen.add(t)
            group, queue = [], [t]
            while queue:
                k = queue.pop()
                group.append(k)
                for v in self.t[k][:3]:
                    for o in self.at[v]:
                        if o not in seen:
                            seen.add(o)
                            queue.append(o)
            out.append(group)
        return out

    def voids(self):
        """Hollows the union closed in, and crumbs without volume."""
        for g in self.bodies():
            v = sum(dot(self.p[self.t[t][0]], cross(self.p[self.t[t][1]], self.p[self.t[t][2]])) for t in g) / 6
            if v < 1e-9:
                for t in g:
                    self._drop(t)

    def tidy(self, spare=True):
        self.twins()
        self.voids()
        for least in (2e-5, WELD):
            for _ in range(6):
                if not self.weld(least) + self.slivers() + self.folds():
                    break
        if spare:
            for _ in range(4):
                if not self.spare():
                    break
        self.even()
        for _ in range(8):
            if not self.slivers() + self.folds():
                break
        for _ in range(6):
            if not self.ease():
                break
            self.even()
            for _ in range(4):
                if not self.slivers() + self.folds():
                    break
        self.twins()
        self.apart()
        for _ in range(4):
            if not self.slivers() + self.folds():
                break
        return self

    def result(self):
        used = sorted({v for t in self.t.values() for v in t[:3]})
        place = {v: i for i, v in enumerate(used)}
        return [self.p[v] for v in used], [(place[a], place[b], place[c], color, src) for a, b, c, color, src in self.t.values()]
