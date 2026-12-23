"""g05 / g14 / g15 · drawing helpers and small machines the drone buildings share (hangar, drone sender, drone receiver).

`Form` is the kit's pen with other habits: a shape without an explicit level is a close-up detail (level 0 only) and gets no
chamfer unless it asks for one. Rules that keep the mesh audit quiet and hold for everything drawn here:

  * one shape = one closed body (frames with their hole, wall sheets with openings, toothed racks); only a rim that is sunk
    into another body may stay open;
  * a foot is sunk SINK into what it stands on, never flush with it; what lies on a surface stands at least 4 mm proud;
  * a moving part keeps 8 mm of air to its neighbours over its whole way.

The small machines (fan, dial, lamp, beacon, radar, wind vane, dish, console) are new drawings of what g_hilfe_logistik offers
the sorter and the merger: those have feet flush with their base, which the audit does not accept.
"""
import math

from mathutils import Matrix, Vector

import gebaeude_kit as G
import g_hilfe_logistik as L                     # palette of the logistics family, coded(), "rig" block of the manifest
import pump_kit as P
from gebaeude_kit import PLAN, X, Y, Z, Pen, axis_frame, bone_frame, cut_rect, segments, trs  # noqa: F401

SINK = 0.02
G.K.PALETTE.update({
    "steel": (G.hexc("#A9ADB1"), G.K.PAINTED),
    "steel_dark": (G.hexc("#6A7078"), G.K.PAINTED),
})
# Signal of BuildingRig that runs to both sides (-1 .. 1); the drone sender asks for it (destination pointer).
G.SIGNALS = tuple(dict.fromkeys(G.SIGNALS + ("turn",)))


def moving(r, name, pivot, parent, move, axis, amount, signal, hint, ease=None, bright=False, rate=None, delay=None):
    """r.moving with what the motion table (BuildingMotions) also knows: an answer speed (ease), repeating movements (Sway, Bob
    with rate and delay = phase between numbered neighbours) and the full range of two-sided signals."""
    axis = tuple(round(c, 6) for c in axis)
    wave = move in ("Sway", "Bob")
    p = r.moving(name, pivot, parent, "Turn" if wave else move, axis, amount, signal, hint, bright)
    if r.lod == 0:
        m = r.motion[name]
        if wave:
            m.update(move=move, unit="deg" if move == "Sway" else "m", range=[-abs(amount), abs(amount)])
        if signal == "turn":
            m["range"] = [-abs(amount), abs(amount)]
        m.update({k: v for k, v in (("ease", ease), ("rate", rate), ("delay", delay)) if v is not None})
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

    def line(self, points, r, color="hose", bend=0.12, n=7, lv=0):
        """Hose, pipe or bent bar: closed sweep."""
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

    def frame(self, u, v, w, bar, color, bevel=0.0, lv=None):
        self.annulus(cut_rect(*u, *v), cut_rect(u[0] + bar, u[1] - bar, v[0] + bar, v[1] - bar), *w, color, bevel, lv)

    def sheet(self, u, v, w, holes, color, lv=None):
        """Slab with rectangular openings (u0, u1, v0, v1) as ONE closed body; an opening at the rim makes a notch."""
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

    def beam(self, a, b, width, height, color, up=Y, lv=0, bevel=0.0):
        """Rectangular bar from a to b; `height` along `up`."""
        a, b = Vector(a), Vector(b)
        z = (b - a).normalized()
        y = Vector(up)
        if abs(z.dot(y.normalized())) > 0.98:
            y = Vector(X)
        y = (y - z * y.dot(z)).normalized()
        self.sub(bone_frame(a, y.cross(z), y, z)).plate(cut_rect(-width / 2, width / 2, -height / 2, height / 2), 0, (b - a).length, color, bevel, lv=lv)

    def girder(self, a, b, up, height, width, color, flange=0.022, web=0.026, lv=1):
        """Rolled H section from a to b (a plain bar on the coarser levels)."""
        if self.lod:
            return self.beam(a, b, width, height, color, up, lv)
        a, b = Vector(a), Vector(b)
        w = (b - a).normalized()
        v = Vector(up)
        v = (v - w * v.dot(w)).normalized()
        h, d, t = height / 2, width / 2, web / 2
        self.sub(bone_frame(a, v.cross(w), v, w)).plate(
            [(-d, -h), (d, -h), (d, -h + flange), (t, -h + flange), (t, h - flange), (d, h - flange), (d, h), (-d, h), (-d, h - flange),
             (-t, h - flange), (-t, -h + flange), (-d, -h + flange)], 0, (b - a).length, color, lv=lv)

    def drum(self, c, axis, profile, color, n=20, lv=None, sink=SINK):
        """Turned body standing on a surface at c: `profile` (radius, height) starts at height 0; its open foot is sunk."""
        self.lathe(c, axis, [(profile[0][0], -sink)] + list(profile), color, n, lv)

    def glow(self, u, v, w, color="glow_cyan", rim=0.022, base="graphite_dark", lv=0, light=1):
        """Light strip in a dark holder; w = (foot sunk into the wall, face of the light)."""
        self.span((u[0] - rim, u[1] + rim), (v[0] - rim, v[1] + rim), (w[0], w[1] - 0.008), base, lv=lv)
        self.span(u, v, (w[0] + 0.004, w[1]), color, lv=light)

    def vent(self, u, v, w, count, color="steel_dark", frame="graphite", lv=0):
        """Framed louvre on a wall: dark back, picture frame, slanted blades; w = (sunk foot, face)."""
        self.span((u[0] + 0.01, u[1] - 0.01), (v[0] + 0.01, v[1] - 0.01), (w[0] + 0.004, w[0] + (w[1] - w[0]) * 0.35), "graphite_dark", lv=max(lv, 1))
        self.frame(u, v, w, 0.035, frame, lv=max(lv, 1))
        step = (v[1] - v[0] - 0.07) / count
        t = (w[1] - w[0]) * 0.6
        for i in range(count):
            self.box(((u[0] + u[1]) / 2, v[0] + 0.035 + step * (i + 0.5), w[1] - t * 0.55), (u[1] - u[0] - 0.05, 0.012, t), color, (35, 0, 0))

    def sign(self, u, v, w, color, rim="graphite", cut=0.08, lv=1):
        """Board with cut corners: rim plate and coloured field; w = (sunk foot, face)."""
        d = (w[1] - w[0]) * 0.35
        self.plate(cut_rect(*u, *v, cut), w[0], w[1] - d, rim, lv=lv)
        self.plate(cut_rect(u[0] + 0.035, u[1] - 0.035, v[0] + 0.035, v[1] - 0.035, cut * 0.85), w[0] + 0.004, w[1], color, lv=lv)

    def armour(self, u, v, w, color, cut=0.0, corners="abcd", bevel=0.012, bolts=True, lv=1):
        """Cladding plate with chamfered rim and bolts in its corners; w = (sunk foot, face)."""
        self.plate(cut_rect(*u, *v, cut, corners), w[0], w[1], color, bevel, lv=lv)
        if bolts:
            e = 0.055 + cut * 0.45
            for a in (u[0] + e, u[1] - e):
                for c in (v[0] + e, v[1] - e):
                    self.screw((a, c, w[1]), Z, 0.017)

    def stripes(self, u, v, w, count, base="graphite_dark", color="hazard", lv=0):
        """Slanted warning stripes on a plate; w = (sunk foot, face of the plate), stripes 5 mm proud."""
        self.span(u, v, w, base, lv=lv)
        h = v[1] - v[0]
        step = (u[1] - u[0] - h * 0.5) / count
        for i in range(count):
            x = u[0] + step * (i + 0.25)
            self.plate([(x, v[0] + h * 0.06), (x + step * 0.5, v[0] + h * 0.06), (x + step * 0.5 + h * 0.44, v[1] - h * 0.06), (x + h * 0.44, v[1] - h * 0.06)],
                       w[1] - 0.006, w[1] + 0.005, color, lv=lv)

    def mark(self, poly, w, color, lv=0, proud=0.005):
        """Painted sign lying on a surface at w."""
        self.plate(poly, w - 0.006, w + proud, color, lv=lv)

    def arc(self, r0, r1, a0, a1, w0, w1, color, step=11.25, lv=None):
        """Curved slab about the pen's origin, angles in degrees from +u towards +v."""
        step = (step, step * 2, step * 3)[self.lod]
        n = max(1, int(math.ceil(abs(a1 - a0) / step - 1e-6)))
        ang = [math.radians(a0 + (a1 - a0) * k / n) for k in range(n + 1)]
        self.plate([(r1 * math.cos(a), r1 * math.sin(a)) for a in ang] + [(r0 * math.cos(a), r0 * math.sin(a)) for a in reversed(ang)], w0, w1, color, lv=lv)

    def pierced(self, poly, radius, w0, w1, color, n=32, centre=(0.0, 0.0), bevel=0.0, lv=None):
        """Convex plate with a round hole as one closed body: both rims are sampled at the same angles."""
        n = segments(n, radius)
        cx, cz = centre
        corners = [math.atan2(v - cz, u - cx) % (2 * math.pi) for u, v in poly]
        gap = math.pi / n
        ring = [2 * math.pi * k / n for k in range(n)]
        ring = [a for a in ring if all(min(abs(a - c), 2 * math.pi - abs(a - c)) > gap for c in corners)]
        ang = sorted(set(round(a, 6) for a in ring + corners))
        outer = []
        for a in ang:
            du, dv = math.cos(a), math.sin(a)
            best = None
            for (u0, v0), (u1, v1) in zip(poly, list(poly[1:]) + [poly[0]]):
                eu, ev = u1 - u0, v1 - v0
                det = du * -ev + eu * dv
                if abs(det) < 1e-9:
                    continue
                t = ((u0 - cx) * -ev + eu * (v0 - cz)) / det
                k = (du * (v0 - cz) - dv * (u0 - cx)) / det
                if t > 0 and -1e-4 <= k <= 1 + 1e-4 and (best is None or t < best):
                    best = t
            outer.append((cx + du * best, cz + dv * best))
        self.annulus(outer, [(cx + radius * math.cos(a), cz + radius * math.sin(a)) for a in ang], w0, w1, color, bevel, lv)

    def grate(self, u, v, w, nu, color="steel_dark", rim="graphite", bar=0.014, lv=0):
        """Grating: rim frame and bars along v; w = (foot, top)."""
        self.frame(u, v, w, 0.03, rim, lv=lv)
        for k in range(nu):
            c = u[0] + 0.03 + (u[1] - u[0] - 0.06) * (k + 0.5) / nu
            self.span((c - bar / 2, c + bar / 2), (v[0] + 0.02, v[1] - 0.02), (w[0] + 0.003, w[1] - 0.004), color, lv=lv)


# ------------------------------------------------------------------ frames
def wall(part, side, half, inside=False):
    """u along the wall, v up, w outwards from the plane `half` metres from the centre. Front: u = x, back: u = -x,
    right (+x): u = -z, left (-x): u = z."""
    n = Vector({"front": Z, "back": (0, 0, -1), "right": X, "left": (-1, 0, 0)}[side])
    return Form(part, bone_frame(n * half, Vector(Y).cross(n), Y, n), inside)


def plan(part, y=0.0, inside=False):
    """u = x, v = z, w = height above y."""
    return Form(part, Matrix.Translation((0, y, 0)) @ PLAN, inside)


def radial(part, d, inside=False):
    """Frame through the centre axis: u = d (horizontal, outwards), v = up, w = sideways."""
    d = Vector(d).normalized()
    return Form(part, bone_frame((0, 0, 0), d, Y, d.cross(Vector(Y))), inside)


def at(part, origin, inside=False):
    return Form(part, Matrix.Translation(origin), inside)


def square(h, cut):
    return cut_rect(-h, h, -h, h, cut)


# ------------------------------------------------------------------ small machines
def foot(b, x, y, z, r=0.12, color="graphite"):
    """Round foot plate with four bolts standing on y."""
    b.drum((x, y, z), Y, [(r, 0), (r, 0.022), (r - 0.02, 0.035), (0, 0.035)], color, 14, lv=1)
    b.screws((x, y + 0.035, z), Y, r - 0.035, 4, 0.013, phase=math.pi / 4)


def bollard(b, x, y, z, glow="glow_cyan"):
    """Low corner light."""
    b.drum((x, y, z), Y, [(0.085, 0), (0.085, 0.07), (0.06, 0.09), (0.06, 0.17), (0.08, 0.18), (0.07, 0.21), (0, 0.215)], "graphite", 12, lv=1)
    b.ring((x, y + 0.10, z), Y, 0.052, 0.068, 0, 0.055, glow, 12, lv=0)
    b.ring((x, y + 0.02, z), Y, 0.078, 0.094, 0, 0.035, "safety", 12, lv=0)


def fan(r, body, name, c, axis, radius, speed, signal="power", hint="", collar="safety", blades=6, depth=0.16, spin=None):
    """Cooling fan standing out of a wall: `c` = middle of the rotor, the wall lies depth * 0.6 behind it."""
    a = Vector(axis).normalized()
    c = Vector(c)
    b = Form(body)
    b.ring(tuple(c - a * depth * 0.72), a, radius + 0.012, radius + 0.075, 0, depth * 1.32, "graphite", 24, 0.01, lv=1)
    b.ring(tuple(c + a * depth * 0.45), a, radius + 0.024, radius + 0.092, 0, depth * 0.25, collar, 24, 0.008, lv=1)
    b.lathe(tuple(c - a * depth * 0.68), a, [(radius + 0.04, 0), (0, 0)], "graphite_dark", 20, lv=1)
    b.tube(tuple(c - a * depth * 0.75), tuple(c - a * depth * 0.42), radius * 0.16, "iron", 10, lv=0)
    m = axis_frame(tuple(c + a * depth * 0.56), a)
    for k in range(2):
        rr = radius * (0.42 + 0.33 * k)
        b.ring(tuple(c + a * depth * 0.53), a, rr, rr + 0.014, 0, depth * 0.085, "iron", 14, lv=0)
    for k in range(3):
        d = m.to_3x3() @ Vector((math.cos(math.radians(30 + 60 * k)), math.sin(math.radians(30 + 60 * k)), 0))
        q = c + a * (depth * 0.59 + 0.0032 * k)
        b.beam(tuple(q - d * (radius + 0.04)), tuple(q + d * (radius + 0.04)), 0.016, 0.012, "iron", tuple(a))
    part = moving(r, name, tuple(c), body, "Spin", spin or tuple(a), speed, signal, hint or "cooling fan runs while the building has power")
    f = Form(part, axis_frame(tuple(c), a))
    h = depth * 0.34
    f.lathe((0, 0, 0), Z, [(0, -h), (radius * 0.24, -h), (radius * 0.24, h * 0.5), (radius * 0.12, h * 0.95), (0, h)], collar, 14, lv=1)
    for i in range(blades):
        g = f.sub(Matrix.Rotation(2 * math.pi * i / blades, 4, 'Z'))
        secs = []
        for rr, half, turn in ((radius * 0.16, radius * 0.13, 46), (radius * 0.58, radius * 0.21, 32), (radius * 0.965, radius * 0.23, 22)):
            t = math.radians(turn)
            half = min(half, h * 0.9 / math.sin(t))
            du, dw, nu, nw = math.cos(t) * half, math.sin(t) * half, -math.sin(t) * 0.009, math.cos(t) * 0.009
            secs.append([(rr, -du - nu, dw - nw), (rr, du - nu, -dw - nw), (rr, du + nu, -dw + nw), (rr, -du + nu, dw + nw)])
        g.loft(secs, "hull_shade", 0.0, lv=1)
    return part


def dial(r, body, name, c, axis, radius, signal=None, amount=-240.0, hint="", scale="glow_cyan"):
    """Round gauge facing `axis` (c = its face); the needle points up at rest. Without `signal` LogisticsRig turns it
    (Zeiger{i}: +120 empty .. -120 full)."""
    a = Vector(axis).normalized()
    m = axis_frame(tuple(c), a)
    b = Form(body, m)
    rr = radius
    b.lathe((0, 0, 0), Z, [(rr * 1.1, -rr * 0.35 - 0.03), (rr * 1.1, -0.012), (0, -0.012)], "graphite", 24, lv=2)
    b.lathe((0, 0, 0), Z, [(rr * 1.02, -0.02), (rr * 1.02, 0), (0, 0)], "dial", 24, lv=2)
    b.ring((0, 0, 0), Z, rr * 1.0, rr * 1.15, -0.03, 0.05, "brass", 24, 0.006, lv=1)
    for k in range(9):
        ang = math.radians(210 - k * 30)
        q = Vector((math.cos(ang), math.sin(ang), 0)) * rr * 0.86
        b.box((q.x, q.y, 0.003), (rr * 0.16 if k % 2 == 0 else rr * 0.09, rr * 0.06, 0.012), "safety" if k > 6 else "graphite_dark", (0, 0, math.degrees(ang)))
    for a0, a1, col in ((-28, 28, "safety"), (34, 206, scale)):
        b.arc(rr * 0.66, rr * 0.73, a0, a1, -0.005, 0.005, col, 15, lv=1 if a1 > 90 else 0)
    n = L.coded(r, name, tuple(c), body) if signal is None else moving(r, name, tuple(c), body, "Turn", tuple(a), amount, signal, hint)
    q = Form(n, m)
    q.lathe((0, 0, 0), Z, [(0, 0.012), (rr * 0.13, 0.012), (rr * 0.13, 0.034), (rr * 0.08, 0.042), (0, 0.042)], "graphite_dark", 10, lv=0)
    q.plate([(-rr * 0.05, -rr * 0.22), (rr * 0.05, -rr * 0.22), (rr * 0.035, rr * 0.7), (0, rr * 0.8), (-rr * 0.035, rr * 0.7)], 0.018, 0.028, "safety", lv=1)
    return n


def status_lamp(r, body, pos, holder=True):
    """Statuslampe (white, tinted by the game). `holder` draws the socket it sits in: its foot is at y - 0.2."""
    x, y, z = pos
    b = Form(body)
    if holder:
        b.lathe((x, y - 0.2, z), Y, [(0, 0), (0.09, 0), (0.15, 0.03), (0.15, 0.075), (0.115, 0.085), (0, 0.085)], "graphite", 14, lv=1)
        b.ring((x, y - 0.165, z), Y, 0.142, 0.162, 0, 0.025, "safety", 14, lv=0)
        for k in range(4):
            c, s = math.cos(math.radians(45 + 90 * k)), math.sin(math.radians(45 + 90 * k))
            b.beam((x + 0.135 * c, y - 0.13, z + 0.135 * s), (x + 0.135 * c, y + 0.15, z + 0.135 * s), 0.014, 0.014, "graphite")
        b.ring((x, y + 0.14, z), Y, 0.122, 0.146, 0, 0.02, "graphite", 14, lv=0)
    p = r.part("Statuslampe", pivot=pos, parent=body)
    Form(p).lathe((x, y - 0.13, z), Y, [(0, 0), (0.1, 0), (0.112, 0.03), (0.112, 0.2), (0.085, 0.27), (0, 0.3)], "lamp", 14, lv=2)
    return p


def beacon(r, body, base, name, code=True, signal="gate", hint=""):
    """Rotating beacon on a cap standing on `base` (0.36 m tall): the amber lens and its mirror turn inside four bars."""
    x, y, z = base
    b = Form(body)
    b.drum((x, y, z), Y, [(0.13, 0), (0.13, 0.05), (0.1, 0.075), (0, 0.075)], "graphite", 14, lv=2)
    b.ring((x, y + 0.012, z), Y, 0.122, 0.14, 0, 0.028, "safety", 14, lv=0)
    b.tube((x, y + 0.06, z), (x, y + 0.095, z), 0.03, "iron", 8, lv=0)
    for k in range(4):
        c, s = math.cos(math.radians(45 + 90 * k)), math.sin(math.radians(45 + 90 * k))
        b.beam((x + 0.112 * c, y + 0.03, z + 0.112 * s), (x + 0.112 * c, y + 0.345, z + 0.112 * s), 0.013, 0.013, "graphite")
    b.ring((x, y + 0.335, z), Y, 0.095, 0.128, 0, 0.018, "graphite", 14, lv=0)
    pivot = (x, y + 0.11, z)
    part = L.coded(r, name, pivot, body) if code else moving(r, name, pivot, body, "Spin", Y, 200, signal, hint, 3)
    f = Form(part)
    f.lathe((x, y, z), Y, [(0, 0.105), (0.058, 0.105), (0.066, 0.13), (0.066, 0.26), (0.04, 0.305), (0, 0.312)], "glow_amber", 12, lv=2)
    f.sub(Matrix.Translation((x, y, z)) @ PLAN).plate(
        [(0.086 * math.cos(math.radians(a)), 0.086 * math.sin(math.radians(a))) for a in range(-75, 76, 25)] +
        [(0.05 * math.cos(math.radians(a)), 0.05 * math.sin(math.radians(a))) for a in range(75, -76, -25)], 0.115, 0.27, "chrome")
    return part


def radar(r, body, base, speed=50, signal="power", reach=0.34, hint="radar bar sweeps round while the building has power"):
    """Bar radar on a turning head standing on `base` (0.34 m tall)."""
    x, y, z = base
    b = Form(body)
    b.drum((x, y, z), Y, [(0.11, 0), (0.11, 0.03), (0.07, 0.06), (0.06, 0.115), (0, 0.115)], "graphite", 12, lv=1)
    b.screws((x, y + 0.03, z), Y, 0.09, 4, 0.01)
    part = moving(r, "Radar", (x, y + 0.13, z), body, "Spin", Y, speed, signal, hint)
    f = at(part, (x, y, z))
    f.tube((0, 0.123, 0), (0, 0.2, 0), 0.05, "safety", 12, lv=1)
    f.box((0, 0.20, -0.03), (0.16, 0.07, 0.07), "graphite", lv=1)
    g = f.sub(bone_frame((0, 0.27, 0), X, Y, Z))
    g.plate([(-reach, -0.05), (reach, -0.05), (reach + 0.03, 0), (reach, 0.06), (-reach, 0.06), (-reach - 0.03, 0)], -0.045, 0.02, "hull", 0.01, lv=1)
    g.span((-reach + 0.03, reach - 0.03), (-0.028, 0.036), (0.012, 0.027), "graphite_dark")
    g.span((-reach + 0.06, reach - 0.06), (-0.005, 0.012), (0.02, 0.034), "glow_cyan", lv=1)
    for k in range(3):
        g.span((-0.2 + k * 0.17, -0.14 + k * 0.17), (-0.03, 0.04), (-0.062, -0.04), "steel_dark")
    return part


def windsock(r, body, base, height=0.5, signal="swing", amount=70, hint="windsock swings round its mast as the air moves over the busy pad"):
    """Mast with a striped sock on a turning collar."""
    x, y, z = base
    b = Form(body)
    foot(b, x, y, z, 0.1)
    b.tube((x, y + 0.02, z), (x, y + height, z), 0.022, "chrome", 8, lv=1)
    b.lathe((x, y + height - 0.012, z), Y, [(0, 0), (0.035, 0), (0.035, 0.02), (0, 0.045)], "safety", 8)
    yy = y + height - 0.11
    part = moving(r, "Windsack", (x, yy, z), body, "Turn", Y, amount, signal, hint)
    f = at(part, (x, yy, z))
    f.ring((0, -0.03, 0), Y, 0.03, 0.05, 0, 0.06, "graphite", 10, lv=1)
    f.ring((-0.055, 0, 0), (-1, 0, 0), 0.062, 0.1, 0, 0.05, "graphite", 12, lv=1)
    for s in (-1, 1):
        f.beam((-0.03, 0, s * 0.028), (-0.07, 0, s * 0.082), 0.014, 0.014, "graphite", lv=1)
    way = (-1, -0.16, 0)
    f.lathe((-0.082, 0, 0), way, [(0, 0.02), (0.072, 0), (0.082, 0), (0.044, 0.42), (0.036, 0.42), (0, 0.38)], "hull", 12, lv=1)
    for k in range(3):
        q0, q1 = 0.004 + 0.16 * k, 0.084 + 0.16 * k
        r0, r1 = (0.082 - 0.038 * q / 0.42 for q in (q0, q1))
        f.lathe((-0.082, 0, 0), way, [(r0 - 0.012, q0), (r0 + 0.004, q0), (r1 + 0.004, q1), (r1 - 0.012, q1), (r0 - 0.012, q0)], "safety", 12, lv=0)
    return part


def dish(r, body, base, size=0.2, signal="swing"):
    """Dish on a turning fork: Antenne (yaw) and Antennenschuessel (nod about x)."""
    x, y, z = base
    b = Form(body)
    b.drum((x, y, z), Y, [(0.12, 0), (0.12, 0.028), (0.08, 0.05), (0, 0.05)], "graphite", 14, lv=1)
    b.screws((x, y + 0.028, z), Y, 0.1, 4, 0.01)
    fork = moving(r, "Antenne", (x, y + 0.06, z), body, "Turn", Y, 60, signal, "dish follows the drones to and fro while the station works")
    f = at(fork, (x, y, z))
    hy, cheek = size + 0.13, size + 0.05
    f.tube((0, 0.058, 0), (0, 0.088, 0), 0.085, "steel_dark", 14, lv=1)
    f.sub(bone_frame((0, 0, 0), X, Y, Z)).plate(
        [(-cheek - 0.03, 0.078), (cheek + 0.03, 0.078), (cheek + 0.03, hy + 0.05), (cheek, hy + 0.05), (cheek, 0.108), (-cheek, 0.108), (-cheek, hy + 0.05),
         (-cheek - 0.03, hy + 0.05)], -0.03, 0.03, "safety", lv=1)
    for s in (-1, 1):
        f.tube((s * (cheek + 0.02), hy, 0), (s * (cheek + 0.045), hy, 0), 0.026, "graphite", 8)
    plate = moving(r, "Antennenschuessel", (x, y + hy, z), fork, "Turn", X, 12, signal, "dish nods with its swing")
    q = Form(plate, axis_frame((x, y + hy, z), (0, 0.72, 0.69)))
    o = -0.05
    q.lathe((0, 0, o), Z, [(0, -0.02), (size * 0.35, -0.012), (size * 0.8, 0.03), (size, 0.075), (size * 0.955, 0.085), (size * 0.74, 0.045), (size * 0.3, 0.008), (0, 0.0)],
            "hull", 20, lv=1)
    q.tube((0, 0, o - 0.01), (0, 0, o + size * 0.62), 0.009, "chrome", 5)
    q.lathe((0, 0, o + size * 0.58), Z, [(0, 0), (0.024, 0.006), (0.024, 0.032), (0, 0.042)], "glow_cyan", 8)
    for s in (-1, 1):
        q.tube((s * size * 0.72, 0, o + 0.028), (s * (cheek + 0.012), 0, 0), 0.014, "iron", 6)
    q.box((0, 0, o - 0.035), (0.09, 0.09, 0.06), "graphite")
    return fork, plate


def wave_lens(r, body, name, c, axis, radius, collar, speed, hint, signal="working", glow="glow_cyan", back=0.32):
    """Tractor beam port standing out of a wall: c = its face, the wall lies a little less than `back` behind it. Static: housing tube,
    coloured ring, glowing throat; moving: the lens ring with three prongs (spins about `axis`)."""
    a = Vector(axis).normalized()
    f = Form(body, axis_frame(tuple(c), a))
    n = 24
    f.lathe((0, 0, 0), Z, [(radius * 1.12, -back), (radius * 1.12, -0.1), (radius * 1.26, -0.07), (radius * 1.26, -0.03), (radius * 1.2, -0.01),
                           (radius * 1.06, -0.01), (radius * 1.06, -0.12), (0, -0.12)], "graphite", n, lv=2)
    f.ring((0, 0, 0), Z, radius * 1.24, radius * 1.33, -0.065, -0.035, collar, n, lv=1)
    f.ring((0, 0, 0), Z, radius * 0.42, radius * 0.6, -0.13, -0.108, glow, n, lv=2)
    f.lathe((0, 0, 0), Z, [(radius * 0.2, -0.13), (radius * 0.2, -0.1), (0, -0.07)], glow, 10)
    f.screws((0, 0, -0.01), Z, radius * 1.13, 8, 0.012)
    part = moving(r, name, tuple(c), body, "Spin", tuple(a), speed, signal, hint)
    q = Form(part, axis_frame(tuple(c), a))
    q.ring((0, 0, 0), Z, radius * 0.8, radius * 0.98, -0.075, 0.0, "steel", n, 0.006, lv=1)
    q.ring((0, 0, 0), Z, radius * 0.86, radius * 0.92, -0.02, 0.006, glow, n, lv=1)
    for k in range(3):
        g = q.sub(Matrix.Rotation(2 * math.pi * k / 3, 4, 'Z'))
        g.plate([(radius * 0.84, -radius * 0.13), (radius * 0.84, radius * 0.13), (radius * 0.5, radius * 0.06), (radius * 0.5, -radius * 0.06)], -0.06, -0.022, collar, lv=1)
        g.box((radius * 0.6, 0, -0.026), (radius * 0.16, radius * 0.06, 0.02), glow)
    return part


def hologram(r, body, base, name="Hologramm", glow="glow_cyan"):
    """Emitter dish on a desk and a small courier drone of light that turns over it."""
    x, y, z = base
    b = Form(body)
    b.drum((x, y, z), Y, [(0.1, 0), (0.1, 0.02), (0.075, 0.035), (0, 0.035)], "graphite", 14)
    b.ring((x, y + 0.025, z), Y, 0.04, 0.06, 0, 0.018, glow, 12)
    part = moving(r, name, (x, y + 0.2, z), body, "Spin", Y, 30, "power", "a courier drone of light turns over the desk")
    f = at(part, (x, y + 0.2, z))
    f.lathe((0, -0.03, 0), Y, [(0, 0), (0.035, 0.012), (0.045, 0.035), (0.025, 0.055), (0, 0.06)], glow, 8)
    for k in range(4):
        c, s = math.cos(math.radians(45 + 90 * k)), math.sin(math.radians(45 + 90 * k))
        f.beam((0.03 * c, 0.005, 0.03 * s), (0.075 * c, 0.012, 0.075 * s), 0.008, 0.008, glow)
        f.ring((0.095 * c, 0.004, 0.095 * s), Y, 0.024, 0.032, 0, 0.014, glow, 8)
    return part


def desk(r, body, x, z, width, floor, colour, height=0.96, holo=True, front=True):
    """Slanted operating desk facing +z; z = front face of its foot. Screen with bars, keys, side cheeks."""
    hw = width / 2
    f = Form(body, bone_frame((x, 0, 0), Z, Y, X))
    f.plate([(z - 0.32, floor - SINK), (z - 0.02, floor - SINK), (z - 0.02, floor + 0.1), (z + 0.03, floor + 0.17), (z + 0.03, height - 0.16), (z - 0.13, height + 0.05),
             (z - 0.32, height + 0.05)], -hw, hw, "steel_dark", 0.015, lv=2)
    cheek = [(z - 0.345, floor - 0.03), (z + 0.005, floor - 0.03), (z + 0.055, floor + 0.18), (z + 0.055, height - 0.145), (z - 0.115, height + 0.085), (z - 0.345, height + 0.085)]
    for s in (-1, 1):
        f.plate(cheek, *sorted((s * (hw - 0.012), s * (hw + 0.035))), "safety", 0.01, lv=2)
    g = at(body, (x, 0, z + 0.03))
    if front:
        g.armour((-hw + 0.06, hw - 0.06), (floor + 0.23, height - 0.22), (-0.012, 0.012), colour, 0.05, bevel=0.0, lv=1)
    lo, hi = Vector((0, height - 0.16, z + 0.03)), Vector((0, height + 0.05, z - 0.13))
    vd = (hi - lo).normalized()
    top = Form(body, bone_frame((x, lo.y, lo.z), X, vd, Vector(X).cross(vd)))
    dl = (hi - lo).length
    top.span((-hw + 0.045, hw - 0.045), (0.018, dl - 0.012), (-0.01, 0.012), "graphite", lv=1)
    top.span((-hw * 0.8, hw * 0.2), (0.035, dl - 0.03), (0.002, 0.02), "screen", lv=1)
    for k in range(5):
        h = (0.05, 0.1, 0.075, 0.13, 0.09)[k]
        u = -hw * 0.72 + k * hw * 0.17
        top.span((u, u + hw * 0.1), (0.055, 0.055 + h), (0.012, 0.026), "glow_amber" if k == 3 else "glow_cyan")
    for k in range(6):
        top.box((hw * (0.38 + 0.2 * (k % 3)), 0.08 + (k // 3) * 0.085, 0.016), (hw * 0.13, 0.05, 0.03), ("safety", "hull", "hazard", "hull", "red", "petrol")[k])
    if holo:
        hologram(r, body, (x - hw * 0.45, height + 0.05, z - 0.225))
    return g


def ladder(b, a, height, width=0.4, rung=0.29, start=0.22, stand=0.0, rail="chrome"):
    """Ladder along v of a wall pen at (u, v, w) = a: two stiles, rungs, stand-offs of length `stand` back to the wall."""
    u, v, w = a
    for s in (-1, 1):
        b.tube((u + s * width / 2, v, w), (u + s * width / 2, v + height, w), 0.021, rail, 7, lv=1)
        if stand:
            for k in range(3):
                q = v + 0.3 + (height - 0.6) * k / 2
                b.beam((u + s * width / 2, q, w - stand - 0.02), (u + s * width / 2, q, w), 0.035, 0.03, "graphite")
    k = 0
    while start + k * rung < height - 0.08:
        q = v + start + k * rung
        b.tube((u - width / 2, q, w), (u + width / 2, q, w), 0.013, rail, 6)
        k += 1


def rotor_emblem(b, c, radius, rim="safety", blades=5, lv=1):
    """Rotor of a drone as a sign (static): duct ring, hub and blades; b = wall pen, c = (u, v, w of the wall)."""
    f = b.shift(*c)
    f.ring((0, 0, 0), Z, radius * 0.86, radius, -SINK, 0.075, rim, 24, 0.008, lv=2)
    f.lathe((0, 0, 0), Z, [(radius * 0.93, -SINK), (radius * 0.93, 0.012), (0, 0.012)], "graphite_dark", 24, lv=2)
    f.drum((0, 0, 0.012), Z, [(radius * 0.2, 0), (radius * 0.2, 0.045), (radius * 0.12, 0.065), (0, 0.065)], "graphite", 12)
    for k in range(blades):
        g = f.sub(Matrix.Rotation(2 * math.pi * k / blades + 0.3, 4, 'Z'))
        g.plate([(radius * 0.15, -radius * 0.07), (radius * 0.82, -radius * 0.13), (radius * 0.84, radius * 0.05), (radius * 0.15, radius * 0.07)], 0.022, 0.044, "steel")


def polar(radius, degrees, y=0.0):
    return radius * math.cos(math.radians(degrees)), y, radius * math.sin(math.radians(degrees))


def railing(b, points, height=0.5, color="chrome", post=0.6, lv=1):
    """Hand rail over a straight run (two floor points): posts with feet, top rail and knee rail."""
    a, c = Vector(points[0]), Vector(points[1])
    way = c - a
    n = max(1, int(round(way.length / post)))
    up = Vector((0, height, 0))
    b.tube(tuple(a + up - way.normalized() * 0.02), tuple(c + up + way.normalized() * 0.02), 0.02, color, 7, lv=lv)
    b.tube(tuple(a + up * 0.52), tuple(c + up * 0.52), 0.013, color, 6)
    for k in range(n + 1):
        q = a + way * k / n
        b.tube(tuple(q - Vector((0, SINK, 0))), tuple(q + up), 0.016, color, 6, lv=lv)
        b.box(tuple(q + Vector((0, 0.004, 0))), (0.075, 0.028, 0.075), "graphite")


def level_marks(r, body, pos, count, step):
    P.level_marks(r, body, pos, count, step)
