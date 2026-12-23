"""g02 survey station and g03 teleporter · shapes shared by their modules (g02_gestell, g02_mast, g02_pult, g03_teleporter, g03_arme).

Form is the kit's pen with two different habits: a shape without an explicit level is a close-up detail (level 0 only) and gets no
chamfer unless it asks for one. Every shape it adds is ONE closed body: plates with a round hole, floor tiles cut around a circle,
ring sectors, sections swept along a curve. So nothing meets edge to edge inside a wall and nothing lies in the same plane twice.

moving() declares a part for the motion table of the game: besides the kit's rows it takes Sway, Bob and Swell, the timing of a
row (ease, rate, delay, phase) and further rows of the same part (`also`), which tools/manifest_to_cs.py writes out one by one.
"""
import math

from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import K, PLAN, X, Y, Z, Pen, axis_frame, bone_frame, cut_rect, trs  # noqa: F401

K.PALETTE.update({
    "glow_violet": (G.hexc("#B48CFF"), K.CRYSTAL),
    "glow_mint": (G.hexc("#7DFFD0"), K.CRYSTAL),
    "glow_green": (G.hexc("#8CF55A"), K.CRYSTAL),
    "clay": (G.hexc("#B36133"), K.PAINTED),
    "clay_light": (G.hexc("#D98745"), K.PAINTED),
    "stone": (G.hexc("#8F7385"), K.PAINTED),
    "stone_dark": (G.hexc("#5E4A5C"), K.PAINTED),
})

SIGNAL = {"work": "working", "reach": "swing"}
UNIT = {"Spin": "deg/s", "Turn": "deg", "Slide": "m", "Sway": "deg", "Bob": "m", "Swell": "share"}


def moving(r, name, pivot, parent, move, axis, amount, signal, hint, bright=False, ease=None, rate=None, delay=None, phase=None, also=()):
    """r.moving() for the full motion table (Art/PartMotion.cs). also = further rows (move, axis, amount, signal, {timing})."""
    sig = SIGNAL.get(signal, signal)
    plain = move in ("Spin", "Turn", "Slide")
    axis = tuple(round(c, 5) + 0.0 for c in axis)
    part = r.moving(name, pivot, parent, move if plain else "Turn", axis, amount if plain else 0.0, sig, hint, bright)
    if r.lod == 0:
        m = r.motion[name]
        if not plain:
            m.update(move=move, amount=amount, unit=UNIT[move], range=[-amount, amount] if move in ("Sway", "Bob") else sorted((0.0, amount)))
        timing = {k: v for k, v in (("ease", ease), ("rate", rate), ("delay", delay), ("phase", phase)) if v is not None}
        m.update(timing)
        if also:
            m["drive"] = [dict(move=move, axis=list(axis), amount=amount, signal=sig, **timing)]
            m["drive"] += [dict(move=v, axis=list(x), amount=a, signal=SIGNAL.get(s, s), **t) for v, x, a, s, t in also]
    return part


class Form(Pen):
    def sub(self, m):
        return Form(self.p, self.m @ m, self.inside)

    def shift(self, x=0.0, y=0.0, z=0.0):
        return self.sub(Matrix.Translation((x, y, z)))

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        super().put(geo, m, color, bevel, angle, seg, 0 if lv is None else lv)

    # ---- no chamfer unless asked for
    def box(self, pos, size, color, rot=(0, 0, 0), bevel=0.0, seg=1, lv=None):
        super().box(pos, size, color, rot, bevel, seg, lv)

    def span(self, u, v, w, color, bevel=0.0, seg=1, lv=None):
        super().span(u, v, w, color, bevel, seg, lv)

    def plate(self, poly, w0, w1, color, bevel=0.0, seg=1, lv=None):
        super().plate(poly, w0, w1, color, bevel, seg, lv)

    def tube(self, a, b, r, color, n=14, r1=None, chamfer=0.0, open=0, lv=None):
        super().tube(a, b, r, color, n, r1, chamfer, open, lv)

    def ring(self, c, axis, r_in, r_out, z0, z1, color, n=24, chamfer=0.0, lv=None):
        super().ring(c, axis, r_in, r_out, z0, z1, color, n, chamfer, lv)

    def lathe(self, c, axis, profile, color, n=20, lv=None):
        """Surface of revolution, always closed at both ends."""
        p = list(profile)
        p = ([] if p[0][0] < 1e-7 else [(0, p[0][1])]) + p + ([] if p[-1][0] < 1e-7 else [(0, p[-1][1])])
        super().lathe(c, axis, p, color, n, lv)

    def hoop(self, c, axis, profile, color, n=32, lv=None):
        """Ring with any section: closed outline of (radius, height) points, counter-clockwise seen with the radius to the right."""
        n = self.p._n(G.segments(n, max(q[0] for q in profile)))
        self.put(K.geo_lathe_z(list(profile), n, closed=True), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def torus(self, c, axis, R, r, color, n=32, m=6, lv=None):
        k = (m, max(4, m - 2), 4)[self.lod]
        self.hoop(c, axis, [(R + r * math.cos(2 * math.pi * i / k), r * math.sin(2 * math.pi * i / k)) for i in range(k)], color, n, lv)

    def line(self, points, r, color="hose", bend=0.10, n=6, lv=0):
        """Hose or bent bar: closed sweep with few steps in its bends."""
        if self.lod > lv:
            return
        pts = [tuple(self.at(q)) for q in points]
        path = G.rounded_path(pts, bend, (3, 2, 1)[self.lod]) if len(pts) > 2 and bend else [Vector(q) for q in pts]
        self.p.add(K.geo_sweep(path, K.circle(r, (n, 5, 4)[self.lod])), None, color, keep=True)

    # ---- closed bodies
    def annulus(self, outer, inner, w0, w1, color, bevel=0.0, lv=None):
        """Plate with a hole; both outlines have the same number of points in the same order."""
        n = len(outer)
        verts = [(u, v, w) for w in (w0, w1) for poly in (outer, inner) for u, v in poly]
        faces = []
        for i in range(n):
            j = (i + 1) % n
            faces += [(i, n + i, n + j, j), (2 * n + i, 2 * n + j, 3 * n + j, 3 * n + i), (i, j, 2 * n + j, 2 * n + i), (n + i, 3 * n + i, 3 * n + j, n + j)]
        self.put((verts, faces), self.m, color, bevel, lv=lv)

    def frame(self, u, v, w, bar, color, cut=0.0, bevel=0.0, lv=None):
        """Picture frame from the outer rectangle inwards; `cut` = corners cut on the outside."""
        inner = (u[0] + bar, u[1] - bar, v[0] + bar, v[1] - bar)
        if cut and self.lod == 0:
            self.annulus(cut_rect(*u, *v, cut), cut_rect(*inner, cut * 0.6), *w, color, bevel, lv)
        else:
            self.annulus(cut_rect(*u, *v), cut_rect(*inner), *w, color, bevel, lv)

    def pierced(self, poly, centre, radius, w0, w1, color, n=40, bevel=0.0, lv=None):
        """Convex plate with one round hole."""
        n = {0: n, 1: max(16, n // 2), 2: 16}[self.lod]
        inner, outer = [], []
        for k in range(n):
            a = 2 * math.pi * (k + 0.5) / n
            inner.append((centre[0] + radius * math.cos(a), centre[1] + radius * math.sin(a)))
            outer.append(ray(poly, centre, a))
        taken = set()
        for q in poly:                              # the rim points next to a corner meet in it
            k = min((i for i in range(n) if i not in taken), key=lambda i: (outer[i][0] - q[0]) ** 2 + (outer[i][1] - q[1]) ** 2)
            taken.add(k)
            outer[k] = q
        self.annulus(outer, inner, w0, w1, color, bevel, lv)

    def sector(self, c, r0, r1, a0, a1, w0, w1, color, step=9.0, bevel=0.0, lv=None):
        """Piece of a flat ring between the angles a0 and a1 (degrees, u towards v)."""
        step = step * (1, 2, 3)[self.lod]
        n = max(1, int(math.ceil((a1 - a0) / step - 1e-6)))
        turn = [math.radians(a0 + (a1 - a0) * k / n) for k in range(n + 1)]
        poly = [(c[0] + r1 * math.cos(a), c[1] + r1 * math.sin(a)) for a in turn] + \
            [(c[0] + r0 * math.cos(a), c[1] + r0 * math.sin(a)) for a in reversed(turn)]
        self.strip(poly, w0, w1, color, bevel, lv)

    def strip(self, poly, w0, w1, color, bevel=0.0, lv=None):
        """Prism over a bent band: the outline runs along one edge and back along the other; its faces stay quads."""
        m = len(poly)
        h = m // 2
        verts = [(u, v, w) for w in (w0, w1) for u, v in poly]
        faces = [(i, (i + 1) % m, m + (i + 1) % m, m + i) for i in range(m)]
        for i in range(h - 1):
            j, k = m - 1 - i, m - 2 - i
            faces += [(i, j, k, i + 1), (m + i, m + i + 1, m + k, m + j)]
        self.put((verts, faces), self.m, color, bevel, lv=lv)

    def sheet(self, u, v, w, holes, color, lv=None):
        """Wall slab with rectangular openings (u0, u1, v0, v1) as ONE closed body."""
        def cuts(lo, hi, values):
            return sorted({lo, hi, *(round(min(max(c, lo), hi), 5) for c in values)})
        us, vs = cuts(*u, [h[i] for h in holes for i in (0, 1)]), cuts(*v, [h[i] for h in holes for i in (2, 3)])
        nu, nv = len(us), len(vs)

        def full(i, k):
            if not (0 <= i < nu - 1 and 0 <= k < nv - 1):
                return False
            a, b = (us[i] + us[i + 1]) / 2, (vs[k] + vs[k + 1]) / 2
            return not any(h[0] < a < h[1] and h[2] < b < h[3] for h in holes)
        verts = [(a, b, c) for c in w for b in vs for a in us]

        def at(i, k, s):
            return s * nu * nv + k * nu + i
        faces = []
        for i in range(nu - 1):
            for k in range(nv - 1):
                if not full(i, k):
                    continue
                faces += [(at(i, k, 0), at(i, k + 1, 0), at(i + 1, k + 1, 0), at(i + 1, k, 0)),
                          (at(i, k, 1), at(i + 1, k, 1), at(i + 1, k + 1, 1), at(i, k + 1, 1))]
                for (di, dk), (p, q) in (((-1, 0), ((i, k), (i, k + 1))), ((1, 0), ((i + 1, k + 1), (i + 1, k))),
                                         ((0, -1), ((i + 1, k), (i, k))), ((0, 1), ((i, k + 1), (i + 1, k + 1)))):
                    if not full(i + di, k + dk):
                        faces.append((at(*p, 0), at(*p, 1), at(*q, 1), at(*q, 0)))
        used = sorted({i for f in faces for i in f})
        index = {i: n for n, i in enumerate(used)}
        self.put(([verts[i] for i in used], [tuple(index[i] for i in f) for f in faces]), self.m, color, lv=lv)

    def strut(self, a, b, w, d, color, up=Y, bevel=0.0, lv=0):
        """Flat or square bar from a to b, w wide across `up`, d thick."""
        a, b = Vector(a), Vector(b)
        z = (b - a).normalized()
        y = Vector(up)
        if abs(z.dot(y.normalized())) > 0.98:
            y = Vector(X)
        y = (y - z * y.dot(z)).normalized()
        self.sub(bone_frame(a, y.cross(z), y, z)).plate(cut_rect(-w / 2, w / 2, -d / 2, d / 2), 0, (b - a).length, color, bevel, lv=lv)

    def glow(self, u, v, w, color="glow_cyan", rim=0.02, base="graphite_dark", lv=0):
        """Light strip in a dark holder; w = (foot sunk into the wall, face of the light)."""
        self.span((u[0] - rim, u[1] + rim), (v[0] - rim, v[1] + rim), (w[0], w[1] - 0.006), base, lv=lv)
        self.span(u, v, (w[0] + 0.004, w[1]), color, lv=lv)

    def vent(self, u, v, w, count, color="hull_dark", frame="graphite", lv=0):
        """Framed louvre on a wall: closed dark back, picture frame, slanted blades; w = (sunk foot, face)."""
        self.span((u[0] + 0.01, u[1] - 0.01), (v[0] + 0.01, v[1] - 0.01), (w[0] + 0.003, w[0] + (w[1] - w[0]) * 0.35), "graphite_dark", lv=lv)
        self.frame(u, v, w, 0.03, frame, lv=lv)
        step = (v[1] - v[0] - 0.06) / count
        t = (w[1] - w[0]) * 0.6
        for i in range(count):
            self.box(((u[0] + u[1]) / 2, v[0] + 0.03 + step * (i + 0.5), w[1] - t * 0.55), (u[1] - u[0] - 0.045, 0.01, t), color, (35, 0, 0))

    def spot(self, c, axis, r, color="glow_warm", body="graphite", depth=0.1):
        """Round lamp: closed housing with collar and a lens; c = back of the housing."""
        self.lathe(c, axis, [(r * 0.7, 0), (r * 1.15, depth * 0.6), (r * 1.15, depth)], body, 12)
        self.lathe(c, axis, [(r * 0.92, depth - 0.01), (r * 0.8, depth + 0.012), (0, depth + 0.016)], color, 10)

    def bars(self, u0, v0, w, cols, colors, width=0.03, gap=0.02, height=0.15):
        """Little bar diagram on a screen (pen plane, standing on (u0, v0)); w = (foot, face)."""
        for k in range(cols):
            h = height * (0.35 + 0.65 * abs(math.sin(k * 1.7 + 0.4)))
            u = u0 + k * (width + gap)
            self.span((u, u + width), (v0, v0 + h), w, colors[k % len(colors)])


def ray(poly, c, a):
    """Where the ray from c at angle a (radians) leaves the convex outline."""
    du, dv, best = math.cos(a), math.sin(a), None
    for i, p in enumerate(poly):
        q = poly[(i + 1) % len(poly)]
        eu, ev = q[0] - p[0], q[1] - p[1]
        det = du * ev - dv * eu
        if abs(det) < 1e-12:
            continue
        t = ((p[0] - c[0]) * ev - (p[1] - c[1]) * eu) / det
        s = ((p[0] - c[0]) * dv - (p[1] - c[1]) * du) / det
        if t > 0 and -1e-9 <= s <= 1 + 1e-9 and (best is None or t < best):
            best = t
    return c[0] + du * best, c[1] + dv * best


def clip(poly, a, b, c):
    """Part of a polygon with a*u + b*v <= c (Sutherland-Hodgman)."""
    out = []
    for i, p in enumerate(poly):
        q = poly[(i + 1) % len(poly)]
        fp, fq = a * p[0] + b * p[1] - c, a * q[0] + b * q[1] - c
        if fp <= 0:
            out.append(p)
        if fp * fq < 0:
            t = fp / (fp - fq)
            out.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
    return out


def inset(poly, d):
    """Convex outline moved inwards by d."""
    n = len(poly)
    area = sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n))
    s = 1 if area > 0 else -1
    out = list(poly)
    for i in range(n):
        p, q = poly[i], poly[(i + 1) % n]
        e = Vector((q[0] - p[0], q[1] - p[1])).normalized()
        a, b = e.y * s, -e.x * s                    # outward normal
        out = clip(out, a, b, a * p[0] + b * p[1] - d)
    return out


# ------------------------------------------------------------------ frames
def plan(part, y=0.0, inside=False):
    """u = x, v = z, w = height above y."""
    return Form(part, Matrix.Translation((0, y, 0)) @ PLAN, inside)


def across(part, x=0.0, inside=False):
    """u = z, v = y, w = x measured from x (for faces to the right)."""
    return Form(part, bone_frame((x, 0, 0), Z, Y, X), inside)


def leftward(part, x=0.0, inside=False):
    """u = z, v = y, w = distance to the left of x."""
    return Form(part, bone_frame((x, 0, 0), Z, Y, (-1, 0, 0)), inside)


def front(part, z=0.0, inside=False):
    """u = x, v = y, w = distance in front of z."""
    return Form(part, bone_frame((0, 0, z), X, Y, Z), inside)


def rear(part, z=0.0, inside=False):
    """u = x, v = y, w = distance behind z."""
    return Form(part, bone_frame((0, 0, z), X, Y, (0, 0, -1)), inside)


def ball(pen, c, r, color, n=14, squash=1.0, lv=None):
    rows = max(4, pen.p._n(n) // 2)
    prof = [(0, -r * squash)] + [(r * math.sin(math.pi * k / rows), -r * squash * math.cos(math.pi * k / rows)) for k in range(1, rows)] + [(0, r * squash)]
    pen.lathe(c, Y, prof, color, n, lv=lv)


# ------------------------------------------------------------------ units
def status_lamp(r, body, pos, foot):
    """Statuslampe (white, tinted by the game) on a post from height `foot`, in a guard cage."""
    x, y, z = pos
    b = Form(body)
    b.tube((x, foot, z), (x, y - 0.2, z), 0.045, "iron", 10, lv=1)
    b.lathe((x, y - 0.24, z), Y, [(0.06, 0), (0.15, 0.03), (0.16, 0.08), (0.14, 0.1)], "graphite", 14, lv=1)
    b.ring((x, y - 0.18, z), Y, 0.13, 0.172, 0.0, 0.03, "safety", 14, lv=0)
    for k in range(4):
        a = math.radians(45 + k * 90)
        c, s = math.cos(a) * 0.163, math.sin(a) * 0.163
        b.line([(x + c, y - 0.17, z + s), (x + c, y + 0.13, z + s), (x + c * 0.15, y + 0.215, z + s * 0.15)], 0.009, "graphite", 0.05, 4)
    b.lathe((x, y + 0.2, z), Y, [(0.045, 0), (0.05, 0.012), (0.03, 0.03)], "graphite", 8)
    p = r.part("Statuslampe", pivot=pos, parent=body)
    Form(p).lathe((x, y - 0.16, z), Y, [(0.12, 0.0), (0.135, 0.05), (0.135, 0.2), (0.1, 0.29), (0.04, 0.325)], "lamp", 14, lv=2)
    return p


def fan(r, body, name, c, axis, radius, speed, hint, depth=0.12, signal="power", blades=6):
    """Framed fan in a wall: tunnel, orange lip and guard bars on `body`, rotor `name` spinning about `axis` (= outwards)."""
    ax = Vector(axis).normalized()
    b = Form(body)
    b.ring(c, ax, radius + 0.012, radius + 0.07, -depth, depth * 0.55, "graphite", 24, lv=1)
    b.ring(c, ax, radius + 0.022, radius + 0.052, depth * 0.4, depth * 0.72, "safety", 24, lv=0)
    b.lathe(tuple(Vector(c) - ax * depth * 0.96), ax, [(radius + 0.03, 0), (radius + 0.03, 0.02)], "graphite_dark", 20, lv=1)
    m = axis_frame(Vector(c), ax)
    for k in range(3):
        g = Form(body, m @ Matrix.Rotation(math.radians(30 + k * 60), 4, 'Z'))
        g.span((-radius - 0.03, radius + 0.03), (-0.008, 0.008), (depth * 0.42 + k * 0.011, depth * 0.42 + k * 0.011 + 0.01), "iron")
    b.ring(tuple(Vector(c) + ax * depth * 0.42), ax, radius * 0.52, radius * 0.60, -0.004, 0.036, "iron", 16, lv=0)
    part = moving(r, name, tuple(c), body, "Spin", tuple(ax), speed, signal, hint)
    Form(part).fan(tuple(Vector(c) - ax * depth * 0.18), ax, radius * 0.94, blades, "hull_shade", "safety", depth * 0.55)
    return part


def gauge(pen, c, r, needle=None):
    """Dial in the plane of the pen (w = outwards) with scale; the needle is a part of its own (needle_shape)."""
    pen.lathe((c[0], c[1], c[2] - 0.03), Z, [(r * 1.12, 0), (r * 1.18, 0.02), (r * 1.18, 0.045), (r * 1.02, 0.05)], "graphite", 20, lv=1)
    pen.lathe(c, Z, [(r, -0.005), (r, 0.024)], "dial", 20, lv=1)
    for k in range(9):
        a = math.radians(-30 + k * 30)
        p = pen.sub(Matrix.Translation(c) @ Matrix.Rotation(a, 4, 'Z'))
        p.span((r * 0.66, r * 0.87), (-r * 0.035, r * 0.035), (0.018, 0.03), "red" if k > 6 else "graphite_dark" if k > 1 else "safety")


def railing(pen, points, height, color="safety", r=0.02, posts=None, lv=1):
    """Hand rail over floor points: one bent top bar, knee bar, posts at `posts` (default: at every point)."""
    up = Vector((0, height, 0))
    pts = [Vector(q) for q in points]
    pen.line([tuple(q + up) for q in pts], r, color, 0.08, 6, lv=lv)
    pen.line([tuple(q + up * 0.52) for q in pts], r * 0.7, color, 0.06, 5, lv=0)
    for q in posts or points:
        q = Vector(q)
        pen.tube(tuple(q - Vector((0, 0.02, 0))), tuple(q + up), r * 0.9, "graphite", 6, lv=lv)
        pen.box(tuple(q + Vector((0, 0.008, 0))), (0.09, 0.03, 0.09), "graphite")
