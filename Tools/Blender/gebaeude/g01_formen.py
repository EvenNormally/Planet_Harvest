"""g01 workshop · shapes shared by its helper modules (g01_halle, g01_dach, g01_technik, g01_innen).

Form is the kit's pen with two different habits: a shape without an explicit level is a close-up detail (level 0 only) and gets
no chamfer unless it asks for one. Every shape it adds is ONE closed body (frames with their hole, wall sheets with openings,
ribbed cladding, steel sections), so nothing meets edge to edge inside a wall and nothing lies in the same plane twice.
"""
import math

from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import PLAN, X, Y, Z, Pen, axis_frame, bone_frame, cut_rect, trs  # noqa: F401

# Signals of the workshop rig (Assets/_Game/Buildings/BuildingRig.cs) the kit does not know yet; the names become R.CraneX ...
RIG_SIGNALS = ("craneX", "craneZ", "hoist", "scan", "lift", "turn")
G.SIGNALS = tuple(dict.fromkeys(G.SIGNALS + RIG_SIGNALS))
BOTH_WAYS = ("craneZ", "turn")

HX, HZ, H, FL = 7.0, 6.0, 4.5, 0.08          # half footprint, clear height, floor level
GATE = (-4.0, 2.0, 3.6)                      # z from, z to, clear height
DOOR = (3.8, 5.2, 2.6)                       # x from, x to, clear height
BAY = (-2.7, -1.0)                           # x, z of the turntable
FRAMES = (-4.55, -2.2, 0.15, 2.5)            # x of the portal frames (columns of front and back wall, beams on the roof)
BACK_FRAMES = FRAMES + (4.6,)
SIDE_FRAMES = (-2.3, 0.3, 2.9)               # z of the columns of the right wall
MONITOR = (-5.9, 1.1, -3.1, 1.1)             # roof opening over the crane x0, x1, z0, z1
DECK = 4.84                                  # top of the roof sheet's ribs


def moving(r, name, pivot, parent, move, axis, amount, signal, hint, ease=None, bright=False):
    """r.moving with the workshop's own signals: those that run to both sides get their whole range into the manifest."""
    p = r.moving(name, pivot, parent, move, axis, amount, signal, hint, bright)
    if r.lod == 0:
        if signal in BOTH_WAYS:
            r.motion[name]["range"] = [-abs(amount), abs(amount)]
        if ease is not None:
            r.motion[name]["ease"] = ease
    return p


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

    def line(self, points, r, color, bend=0.12, n=7, lv=0):
        """Hose or bent bar: a closed sweep with fewer steps in its bends than the kit's hose."""
        if self.lod > lv:
            return
        pts = [tuple(self.at(q)) for q in points]
        path = G.rounded_path(pts, bend, (3, 1, 1)[self.lod]) if len(pts) > 2 and bend else [Vector(q) for q in pts]
        self.p.add(G.K.geo_sweep(path, G.K.circle(r, (n, 5, 4)[self.lod])), None, color, keep=True)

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
            k = cut * 0.6
            self.annulus(cut_rect(*u, *v, cut), cut_rect(*inner, k), *w, color, bevel, lv)
        else:
            self.annulus(cut_rect(*u, *v), cut_rect(*inner), *w, color, bevel, lv)

    def sheet(self, u, v, w, holes, color, lv=None):
        """Wall or roof slab with rectangular openings (u0, u1, v0, v1) as ONE closed body."""
        def cuts(lo, hi, values):
            return sorted({lo, hi, *(round(min(max(c, lo), hi), 5) for c in values)})
        us = cuts(*u, [h[i] for h in holes for i in (0, 1)])
        vs = cuts(*v, [h[i] for h in holes for i in (2, 3)])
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

    def ribbed(self, u, v, back, valley, crest, color, pitch=0.3, share=0.5, lv=1, flat=None):
        """Trapezoid sheet: ribs along v, one closed body from w = back to the crests. The coarsest level shows a flat plate."""
        if self.lod > lv:
            return
        if self.lod == 2:
            self.span(u, v, (back, crest if flat is None else flat), color, lv=2)
            return
        n = max(1, round((u[1] - u[0]) / pitch))
        step = (u[1] - u[0]) / n
        top, slope = step * share * 0.5, step * 0.12
        pts = [(u[0], back), (u[0], valley)]
        for i in range(n):
            c = u[0] + step * (i + 0.5)
            pts += [(c - top - slope, valley), (c - top, crest), (c + top, crest), (c + top + slope, valley)]
        pts += [(u[1], valley), (u[1], back)]
        g = self.sub(bone_frame((0, 0, 0), X, Z, Y))
        g.plate(pts, v[0], v[1], color, lv=2)

    def corrugated(self, u, v, back, valley, crest, color, pitch, lv=1):
        """Deck sheet like ribbed(), its ends built from quads: long decks get no sliver triangles."""
        n = max(1, round((u[1] - u[0]) / pitch))
        step = (u[1] - u[0]) / n
        line = [(u[0], valley)]
        for i in range(n):
            c = u[0] + step * (i + 0.5)
            line += [(c - 0.11, valley), (c - 0.07, crest), (c + 0.07, crest), (c + 0.11, valley)]
        line.append((u[1], valley))
        m = len(line)
        verts = [(a, b, h) for b in v for a, h in line] + [(a, b, back) for b in v for a, _ in line]
        faces = [(0, m, 3 * m, 2 * m), (m - 1, 3 * m - 1, 4 * m - 1, 2 * m - 1)]
        for i in range(m - 1):
            faces += [(i, i + 1, m + i + 1, m + i), (2 * m + i, 3 * m + i, 3 * m + i + 1, 2 * m + i + 1),
                      (i, 2 * m + i, 2 * m + i + 1, i + 1), (m + i, m + i + 1, 3 * m + i + 1, 3 * m + i)]
        self.put((verts, faces), self.m, color, lv=lv)

    def girder(self, a, b, up, height, width, color, flange=0.025, web=0.03, lv=1):
        """Rolled H section from a to b, `up` = direction of its height, centred on the line."""
        a, b = Vector(a), Vector(b)
        w = (b - a)
        length = w.length
        w.normalize()
        v = Vector(up)
        v = (v - w * v.dot(w)).normalized()
        u = v.cross(w)
        g = self.sub(bone_frame(a, u, v, w))
        h, d, t = height / 2, width / 2, web / 2
        if self.lod:
            g.plate(cut_rect(-d, d, -h, h), 0, length, color, lv=lv)
        else:
            g.plate([(-d, -h), (d, -h), (d, -h + flange), (t, -h + flange), (t, h - flange), (d, h - flange), (d, h), (-d, h), (-d, h - flange),
                     (-t, h - flange), (-t, -h + flange), (-d, -h + flange)], 0, length, color, lv=lv)

    def strut(self, a, b, w, d, color, up=Y, lv=0):
        """Flat bar from a to b, w wide across `up`, d thick."""
        a, b = Vector(a), Vector(b)
        z = (b - a).normalized()
        y = Vector(up)
        if abs(z.dot(y.normalized())) > 0.98:
            y = Vector(X)
        y = (y - z * y.dot(z)).normalized()
        self.sub(bone_frame(a, y.cross(z), y, z)).plate(cut_rect(-w / 2, w / 2, -d / 2, d / 2), 0, (b - a).length, color, lv=lv)

    def glow(self, u, v, w, color="glow_cyan", rim=0.025, base="graphite_dark", lv=0):
        """Light strip in a dark holder; w = (foot sunk into the wall, face of the light)."""
        self.span((u[0] - rim, u[1] + rim), (v[0] - rim, v[1] + rim), (w[0], w[1] - 0.006), base, lv=lv)
        self.span(u, v, (w[0] + 0.004, w[1]), color, lv=max(lv, 1) if self.lod else lv)

    def sash(self, u, v, w, cols, rows, frame="graphite", bar=0.08, lip="safety", panes=(), depth=None, lv=1):
        """Factory window: deep frame, crossing bars, some panes that read as glass (the others are real openings); w = (inner,
        outer) face. u, v = outer rectangle of the frame."""
        if self.lod == 2:
            self.span(u, v, (w[1] - 0.10, w[1]), "glass", lv=2)
            if lip:
                self.span((u[0] - 0.03, u[1] + 0.03), (v[0] - 0.05, v[0] + 0.03), (w[1] - 0.05, w[1] + 0.025), lip, lv=2)
            return
        self.frame(u, v, w, bar, frame, 0.0, 0.0, lv)
        a0, a1, b0, b1 = u[0] + bar, u[1] - bar, v[0] + bar, v[1] - bar
        mid = (w[0] + w[1]) / 2 if depth is None else depth
        du, dv = (a1 - a0) / cols, (b1 - b0) / rows
        for k in range(1, cols):
            c = a0 + du * k
            self.span((c - 0.02, c + 0.02), (b0 - 0.02, b1 + 0.02), (mid - 0.03, mid + 0.03), frame, lv=lv if k * 2 == cols or cols < 3 else 0)
        for k in range(1, rows):
            c = b0 + dv * k
            self.span((a0 - 0.02, a1 + 0.02), (c - 0.018, c + 0.018), (mid - 0.024, mid + 0.024), frame, lv=0)
        for c, q in panes:
            if c >= cols or q >= rows:
                continue
            s, t = (a0 + du * c, a0 + du * (c + 1)), (b0 + dv * q, b0 + dv * (q + 1))
            self.span((s[0] - 0.012, s[1] + 0.012), (t[0] - 0.012, t[1] + 0.012), (mid - 0.006, mid + 0.006), "glass")
            lean = dv * 0.34
            for x, half in ((s[0] + du * 0.30, 0.03), (s[0] + du * 0.44, 0.011)):
                self.plate([(x - half, t[0] + dv * 0.22), (x + half, t[0] + dv * 0.22), (x + half + lean, t[1] - dv * 0.18), (x - half + lean, t[1] - dv * 0.18)],
                           mid - 0.012, mid + 0.012, "glint")
        if lip:
            self.span((u[0] - 0.03, u[1] + 0.03), (v[0] - 0.03, v[0] + 0.03), (w[1] - 0.09, w[1] + 0.025), lip, lv=lv)

    def vent(self, u, v, w, count, color="hull_dark", frame="graphite", lv=0):
        """Framed louvre on a wall: closed dark back, picture frame, slanted blades; w = (sunk foot, face)."""
        self.span((u[0] + 0.01, u[1] - 0.01), (v[0] + 0.01, v[1] - 0.01), (w[0] + 0.004, w[0] + (w[1] - w[0]) * 0.35), "graphite_dark", lv=lv)
        self.frame(u, v, w, 0.035, frame, lv=lv)
        step = (v[1] - v[0] - 0.07) / count
        t = (w[1] - w[0]) * 0.6
        for i in range(count):
            self.box(((u[0] + u[1]) / 2, v[0] + 0.035 + step * (i + 0.5), w[1] - t * 0.55), (u[1] - u[0] - 0.05, 0.012, t), color, (35, 0, 0))

    def plate_sign(self, u, v, w, color="petrol_dark", rim="graphite", cut=0.08, lv=1):
        """Sign board: rim plate and coloured field with cut corners, screws; w = (sunk foot, face)."""
        d = (w[1] - w[0]) * 0.35
        self.plate(cut_rect(*u, *v, cut), w[0], w[1] - d, rim, lv=lv)
        self.plate(cut_rect(u[0] + 0.04, u[1] - 0.04, v[0] + 0.04, v[1] - 0.04, cut * 0.9), w[0] + 0.004, w[1], color, lv=lv)

    def spot(self, c, axis, r, color="glow_warm", body="graphite", depth=0.12):
        """Round lamp: closed housing with collar and a lens; c = back of the housing."""
        self.lathe(c, axis, [(0, 0), (r * 0.7, 0), (r * 1.15, depth * 0.6), (r * 1.15, depth), (0, depth)], body, 14)
        self.lathe(c, axis, [(0, depth - 0.01), (r * 0.92, depth - 0.01), (r * 0.8, depth + 0.012), (0, depth + 0.016)], color, 12)


# ------------------------------------------------------------------ frames
def wall(part, side, inside=False):
    """u along the wall (x or z), v up, w outward from the footprint edge."""
    half = HZ if side in ("front", "back") else HX
    f = {"front": ((0, 0, half), X, Z), "back": ((0, 0, -half), X, (0, 0, -1)), "right": ((half, 0, 0), Z, X), "left": ((-half, 0, 0), Z, (-1, 0, 0))}[side]
    return Form(part, bone_frame(f[0], f[1], Y, f[2]), inside)


def plan(part, y=0.0, inside=False):
    """u = x, v = z, w = height above y."""
    return Form(part, Matrix.Translation((0, y, 0)) @ PLAN, inside)


def across(part, x=0.0, inside=False):
    """u = z, v = y, w = x measured from x."""
    return Form(part, bone_frame((x, 0, 0), Z, Y, X), inside)


def polar(x, z, radius, degrees):
    a = math.radians(degrees)
    return x + radius * math.cos(a), z + radius * math.sin(a)


def rect(x0, x1, z0, z1):
    return cut_rect(x0, x1, z0, z1)
