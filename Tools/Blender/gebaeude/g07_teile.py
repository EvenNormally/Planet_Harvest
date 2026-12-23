"""g07/g08 water pumps · shapes shared by the shore pump (g07_uferpumpe) and the floating pump (g08_schwimmpumpe).

The old helper g_hilfe_pumpe.py stays in use for what is no geometry: the PumpRig pose of the working pictures, the water plane of
the previews and the "rig" block of the manifest. Every shape is drawn here again, because the old ones stand edge to edge, have
open feet or lie in one plane with their neighbour.

Rules of this file
  * every shape is ONE closed body (tubes and lathes carry their caps), it sinks clearly into what carries it (8 mm and more) or
    keeps clearly away from it (3 mm and more), and never shares a plane with a neighbour;
  * a shape without a level is a close-up detail (level 0); lv=1 also shows on level 1, lv=2 always;
  * a moving part keeps its own air: bearings are plates with a real hole, eyes are real rings around their pins.

Crank drive (PumpRig: Schwungrad0, Kolben{i}, Pleuel{i}): the crankshaft with webs, pins and counterweights is part of Schwungrad0,
which PumpRig turns by the crank angle, so the pins run exactly under the big ends of the rods.
"""
import math

from mathutils import Matrix, Vector

import gebaeude_kit as G
import g_hilfe_pumpe as H
from gebaeude_kit import K, PLAN, X, Y, Z, Pen, axis_frame, bone_frame, cut_rect, outline, rounded_path, trs  # noqa: F401

NX, NY, NZ = (-1, 0, 0), (0, -1, 0), (0, 0, -1)


def sides(r, lod):
    """Round segments for a radius: closer to a circle than the kit's table where the eye rests (drums, wheels)."""
    n = 5 if r < 0.016 else 6 if r < 0.035 else 8 if r < 0.07 else 12 if r < 0.13 else 16 if r < 0.24 else 24 if r < 0.45 else 32 if r < 0.75 else 40
    return n if lod == 0 else max(5, round(n * 0.6)) if lod == 1 else max(5, round(n * 0.36))


class Form(Pen):
    def sub(self, m):
        return Form(self.p, self.m @ m, self.inside)

    def shift(self, x=0.0, y=0.0, z=0.0):
        return self.sub(Matrix.Translation((x, y, z)))

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        super().put(geo, m, color, bevel, angle, seg, 0 if lv is None else lv)

    # ---- flat shapes: no chamfer unless asked for
    def box(self, pos, size, color, rot=(0, 0, 0), bevel=0.0, seg=1, lv=None):
        super().box(pos, size, color, rot, bevel, seg, lv)

    def span(self, u, v, w, color, bevel=0.0, seg=1, lv=None):
        super().span(u, v, w, color, bevel, seg, lv)

    def plate(self, poly, w0, w1, color, bevel=0.0, seg=1, lv=None):
        super().plate(poly, w0, w1, color, bevel, seg, lv)

    # ---- round shapes, always closed
    def lathe(self, c, axis, profile, color, n=None, lv=None):
        """Turned body; a profile that starts or ends off the axis gets a flat cap there."""
        n = n if n else sides(max(q[0] for q in profile), self.lod)
        self.put(K.geo_lathe_z(profile, n), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def tube(self, a, b, r, color, n=None, r1=None, chamfer=0.0, open=0, lv=None):
        a, b = Vector(a), Vector(b)
        h, r1 = (b - a).length, r if r1 is None else r1
        e = min(chamfer, h * 0.3, r * 0.3) if self.lod == 0 else 0.0
        self.lathe(a, b - a, [(r - e, 0), (r, e), (r1, h - e), (r1 - e, h)] if e else [(r, 0), (r1, h)], color, n, lv)

    def ring(self, c, axis, r_in, r_out, z0, z1, color, n=None, chamfer=0.0, lv=None):
        n = n if n else sides(r_out, self.lod)
        e = chamfer if self.lod == 0 else 0.0
        prof = [(r_in, z0), (r_out - e, z0), (r_out, z0 + e), (r_out, z1 - e), (r_out - e, z1), (r_in, z1)] if e else \
            [(r_in, z0), (r_out, z0), (r_out, z1), (r_in, z1)]
        self.put(K.geo_lathe_z(prof, n, closed=True), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def torus(self, c, axis, R, r, color, n=None, k=8, lv=None):
        n = n if n else sides(R, self.lod)
        k = (k, max(4, k - 2), 4)[self.lod]
        self.put(K.geo_torus(R, r, n, k), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def line(self, points, r, color, bend=0.12, n=None, lv=0, steps=4):
        """Pipe, hose or bent bar: one closed sweep."""
        if self.lod > lv:
            return
        pts = [tuple(self.at(q)) for q in points]
        path = rounded_path(pts, bend, (steps, 2, 1)[self.lod]) if len(pts) > 2 and bend else pts
        n = n if n and self.lod == 0 else max(4, sides(r, self.lod) - (0 if self.lod == 0 else 1))
        self.p.add(K.geo_sweep(path, K.circle(r, n)), None, color, keep=True)

    # ---- closed bodies with holes, sections
    def annulus(self, outer, inner, w0, w1, color, bevel=0.0, lv=None):
        n = len(outer)
        verts = [(u, v, w) for w in (w0, w1) for poly in (outer, inner) for u, v in poly]
        faces = []
        for i in range(n):
            j = (i + 1) % n
            faces += [(i, n + i, n + j, j), (2 * n + i, 2 * n + j, 3 * n + j, 3 * n + i), (i, j, 2 * n + j, 2 * n + i), (n + i, 3 * n + i, 3 * n + j, n + j)]
        self.put((verts, faces), self.m, color, bevel, lv=lv)

    def frame(self, u, v, w, bar, color, cut=0.0, bevel=0.0, lv=None):
        inner = (u[0] + bar, u[1] - bar, v[0] + bar, v[1] - bar)
        c = cut if self.lod == 0 else 0.0
        self.annulus(cut_rect(*u, *v, c), cut_rect(*inner, c * 0.6), *w, color, bevel, lv)

    def section(self, poly, a, b, up, color, bevel=0.0, lv=None):
        """Profile (u across, v along `up`) extruded from a to b."""
        a, b = Vector(a), Vector(b)
        w = b - a
        length = w.length
        w.normalize()
        v = Vector(up)
        if abs(v.normalized().dot(w)) > 0.98:
            v = Vector(X) if abs(w.x) < 0.9 else Vector(Z)
        v = (v - w * v.dot(w)).normalized()
        self.sub(bone_frame(a, v.cross(w), v, w)).plate(poly, 0, length, color, bevel, lv=lv)

    def girder(self, a, b, up, height, width, color, flange=0.02, web=0.024, lv=1):
        """Rolled H section, `up` = direction of its height."""
        h, d, t = height / 2, width / 2, web / 2
        poly = cut_rect(-d, d, -h, h) if self.lod else \
            [(-d, -h), (d, -h), (d, -h + flange), (t, -h + flange), (t, h - flange), (d, h - flange), (d, h), (-d, h), (-d, h - flange), (-t, h - flange),
             (-t, -h + flange), (-d, -h + flange)]
        self.section(poly, a, b, up, color, lv=lv)

    def strut(self, a, b, w, d, color, up=Y, bevel=0.0, lv=0):
        """Flat bar, w wide across `up`, d thick along it."""
        self.section(cut_rect(-w / 2, w / 2, -d / 2, d / 2), a, b, up, color, bevel, lv)

    def angle(self, a, b, leg, t, color, up=Y, lv=0):
        """Rolled angle (L section)."""
        poly = cut_rect(-leg / 2, leg / 2, -leg / 2, leg / 2) if self.lod else \
            [(-leg / 2, -leg / 2), (leg / 2, -leg / 2), (leg / 2, -leg / 2 + t), (-leg / 2 + t, -leg / 2 + t), (-leg / 2 + t, leg / 2), (-leg / 2, leg / 2)]
        self.section(poly, a, b, up, color, lv=lv)

    def glow(self, u, v, w, color="glow_cyan", rim=0.02, base="graphite_dark", lv=0):
        """Light strip in a dark holder; w = (foot sunk into the wall, face of the light)."""
        self.span((u[0] - rim, u[1] + rim), (v[0] - rim, v[1] + rim), (w[0], w[1] - 0.005), base, lv=0)
        self.span(u, v, (w[0] + 0.004, w[1]), color, lv=lv)

    def vent(self, u, v, w, count, color="hull_dark", frame="graphite", lv=0):
        """Framed louvre on a wall; w = (sunk foot, face)."""
        self.span((u[0] + 0.01, u[1] - 0.01), (v[0] + 0.01, v[1] - 0.01), (w[0] + 0.004, w[0] + (w[1] - w[0]) * 0.4), "graphite_dark", lv=lv)
        self.frame(u, v, w, 0.025, frame, lv=lv)
        step = (v[1] - v[0] - 0.05) / count
        t = (w[1] - w[0]) * 0.55
        for i in range(count):
            self.box(((u[0] + u[1]) / 2, v[0] + 0.025 + step * (i + 0.5), w[1] - t * 0.6), (u[1] - u[0] - 0.035, 0.008, t), color, (35, 0, 0))

    def shell(self, c, r_in, r_out, y0, y1, n, windows, color, lv=1):
        """Standing drum wall as ONE closed body with window openings (first column, last column, from y, to y), column k covers
        the angles k .. k+1 of n (0 = +x, a quarter turn = +z)."""
        ys = sorted({y0, y1, *(h[i] for h in windows for i in (2, 3))})

        def full(k, j):
            if not 0 <= j < len(ys) - 1:
                return False
            mid = (ys[j] + ys[j + 1]) / 2
            return not any(h[2] < mid < h[3] and h[0] <= k % n < h[1] for h in windows)
        verts, index, faces = [], {}, []

        def at(k, j, s):
            key = (k % n, j, s)
            if key not in index:
                a = 2 * math.pi * key[0] / n
                index[key] = len(verts)
                rad = (r_in, r_out)[s]
                verts.append((c[0] + rad * math.cos(a), ys[j], c[2] + rad * math.sin(a)))
            return index[key]
        for k in range(n):
            for j in range(len(ys) - 1):
                if not full(k, j):
                    continue
                faces += [(at(k, j, 1), at(k, j + 1, 1), at(k + 1, j + 1, 1), at(k + 1, j, 1)), (at(k, j, 0), at(k + 1, j, 0), at(k + 1, j + 1, 0), at(k, j + 1, 0))]
                for dk, dj, p, q in ((-1, 0, (k, j), (k, j + 1)), (1, 0, (k + 1, j + 1), (k + 1, j)), (0, -1, (k + 1, j), (k, j)), (0, 1, (k, j + 1), (k + 1, j + 1))):
                    if not full(k + dk, j + dj):
                        faces.append((at(*p, 0), at(*p, 1), at(*q, 1), at(*q, 0)))
        self.put((verts, faces), self.m, color, lv=lv)

    def sheet(self, u, v, w, holes, color, lv=1):
        """Wall with rectangular openings (u0, u1, v0, v1) as ONE closed body."""
        us, vs = sorted({*u, *(h[i] for h in holes for i in (0, 1))}), sorted({*v, *(h[i] for h in holes for i in (2, 3))})

        def full(i, j):
            if not (0 <= i < len(us) - 1 and 0 <= j < len(vs) - 1):
                return False
            a, b = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
            return not any(h[0] < a < h[1] and h[2] < b < h[3] for h in holes)
        verts, index, faces = [], {}, []

        def at(i, j, s):
            if (i, j, s) not in index:
                index[i, j, s] = len(verts)
                verts.append((us[i], vs[j], w[s]))
            return index[i, j, s]
        for i in range(len(us) - 1):
            for j in range(len(vs) - 1):
                if not full(i, j):
                    continue
                faces += [(at(i, j, 1), at(i + 1, j, 1), at(i + 1, j + 1, 1), at(i, j + 1, 1)), (at(i, j, 0), at(i, j + 1, 0), at(i + 1, j + 1, 0), at(i + 1, j, 0))]
                for di, dj, p, q in ((-1, 0, (i, j + 1), (i, j)), (1, 0, (i + 1, j), (i + 1, j + 1)), (0, -1, (i, j), (i + 1, j)), (0, 1, (i + 1, j + 1), (i, j + 1))):
                    if not full(i + di, j + dj):
                        faces.append((at(*p, 0), at(*q, 0), at(*q, 1), at(*p, 1)))
        self.put((verts, faces), self.m, color, lv=lv)

    def rotor(self, c, axis, radius, blades, hub, height, color="hull_shade", hub_color="safety", pitch=(48, 26), chord=(0.3, 0.42), t=0.012, lv=1):
        """Propeller or fan centred on c: closed hub and twisted blades that start inside it. hub = its radius, chord = share of the
        radius at root and tip."""
        ax = Vector(axis).normalized()
        self.lathe(Vector(c) - ax * height / 2, ax, [(hub * 0.8, 0), (hub, height * 0.12), (hub, height * 0.8), (hub * 0.55, height)], hub_color, lv=lv)
        m = axis_frame(Vector(c), ax)
        for i in range(blades):
            f = self.sub(m @ Matrix.Rotation(2 * math.pi * i / blades, 4, 'Z'))
            rows = []
            for rad, half, deg, th in ((hub * 0.72, radius * chord[0] / 2, pitch[0], t), (radius * 0.62, radius * (chord[0] + chord[1]) / 4, (pitch[0] + pitch[1]) / 2, t * 0.85),
                                       (radius, radius * chord[1] / 2, pitch[1], t * 0.6))[::1 if self.lod == 0 else 2]:
                a = math.radians(deg)
                du, dw, nu, nw = math.cos(a) * half, math.sin(a) * half, -math.sin(a) * th / 2, math.cos(a) * th / 2
                rows.append([(rad, -du - nu, -dw - nw), (rad, du - nu, dw - nw), (rad, du + nu, dw + nw), (rad, -du + nu, -dw + nw)])
            f.loft(rows, color, 0.0, lv=lv)

    def torn(self, points, r, color, count):
        """Chain: alternating flat links along a straight line (level 0)."""
        a, b = Vector(points[0]), Vector(points[1])
        d = b - a
        for k in range(count):
            p = a + d * ((k + 0.5) / count)
            m = axis_frame(p, d) @ Matrix.Rotation(math.radians(90 * (k % 2)), 4, 'Z')
            h = d.length / count * 0.68
            self.sub(m).section(cut_rect(-r, r, -r * 0.35, r * 0.35), (0, 0, -h), (0, 0, h), Y, color)


# ------------------------------------------------------------------ frames
def front(part, z=0.0):
    """(u, v, w) = (x, y, z - z0)."""
    return Form(part, Matrix.Translation((0, 0, z)))


def plan(part, y=0.0):
    """(u, v, w) = (x, z, y - y0)."""
    return Form(part, Matrix.Translation((0, y, 0)) @ PLAN)


def across(part, x=0.0):
    """(u, v, w) = (z, y, x - x0)."""
    return Form(part, bone_frame((x, 0, 0), Z, Y, X))


def facing(part, origin, axis):
    """u to the right when looking against `axis`, v up, w = axis."""
    return Form(part, axis_frame(Vector(origin), Vector(axis)))


def polar(x, z, radius, degrees):
    a = math.radians(degrees)
    return x + radius * math.cos(a), z + radius * math.sin(a)


# ------------------------------------------------------------------ pipework
def flange(f, pos, axis, r, color="graphite", bolts=6, t=0.032, sink=0.012, lv=1):
    """Bolted disc around a pipe of radius r: from `sink` behind pos to t in front of it."""
    a = Vector(axis).normalized()
    p = Vector(pos)
    f.tube(p - a * sink, p + a * t, r * 1.42 + 0.008, color, lv=lv)
    f.screws(tuple(p + a * t), tuple(a), r * 1.2 + 0.004, bolts, max(0.009, r * 0.12))


def joint(f, pos, axis, r, color="graphite", bolts=6, lv=1):
    """Pair of flanges in the middle of a pipe with a gasket gap."""
    a = Vector(axis).normalized()
    p = Vector(pos)
    f.tube(p - a * 0.036, p - a * 0.003, r * 1.42 + 0.008, color, lv=lv)
    f.tube(p + a * 0.003, p + a * 0.036, r * 1.42 + 0.008, color, lv=0)
    f.screws(tuple(p + a * 0.036), tuple(a), r * 1.2 + 0.004, bolts, max(0.009, r * 0.12))


def pipe(f, pts, r, color="petrol", bend=None, lv=1, n=None):
    f.line(pts, r, color, r * 2.3 if bend is None else bend, n, lv)


def collar(f, c, axis, r, w, color="safety", lv=0, lift=0.012):
    """Raised closed band around a pipe or column of radius r."""
    a = Vector(axis).normalized()
    f.ring(tuple(Vector(c) - a * w / 2), axis, r * 0.9, r + lift, 0, w, color, lv=lv)


def volute(part, c, axis, r0, r1, depth, outlet, color="petrol", start=30, turn=0.0, steps=26, rim="graphite", lv=2):
    """Snail casing of a centrifugal pump: spiral plate (radius r0 .. r1) whose outlet runs `outlet` metres along the spiral's end;
    turn = degrees of the outlet's side about the axis (0: outlet at +u running to +v). Returns the middle of the outlet's end."""
    m = axis_frame(Vector(c), Vector(axis)) @ Matrix.Rotation(math.radians(turn), 4, 'Z')
    f = Form(part, m)
    k = (steps, steps // 2, steps // 3)[f.lod]
    pts = []
    for i in range(k + 1):
        a = start + (360 - start) * i / k
        rad = r0 + (r1 - r0) * (a - start) / (360 - start)
        pts.append((rad * math.cos(math.radians(a)), rad * math.sin(math.radians(a))))
    inner = r0 * math.cos(math.radians(start)) * 0.98
    pts += [(r1, outlet), (inner, outlet)]
    f.plate(pts, -depth / 2, depth / 2, color, min(0.03, depth * 0.2), lv=lv)
    mid = (r1 + inner) / 2
    return tuple(m @ Vector((mid, outlet, 0))), tuple((m.to_3x3() @ Vector((0, 1, 0)))), (r1 - inner) / 2


# ------------------------------------------------------------------ crank drive
SHAFT, PIN, WEB, GAP = 0.052, 0.044, 0.044, 0.056        # radii of shaft and crank pin, web thickness, half the gap between two webs


def bearing(f, x, sy, sz, foot, half=0.17, width=0.1, color="graphite", cap="safety"):
    """Main bearing: standing plate with a real bore 6 mm wider than the shaft and a bolted cap."""
    g = f.sub(bone_frame((x, 0, 0), Z, Y, X))
    top = sy + 0.075
    g.holed((sz - half, sz + half), (foot, top), (-width / 2, width / 2), (sz, sy), SHAFT + 0.007, color, 16, lv=1)
    if f.lod == 0:
        g.span((sz - 0.1, sz + 0.1), (top - 0.012, top + 0.03), (-width / 2 + 0.012, width / 2 - 0.012), cap)
        for s in (-1, 1):
            f.screw((x, top, sz + s * 0.135), Y, 0.02)
        f.lathe((x, top + 0.022, sz), Y, [(0.012, 0), (0.012, 0.02), (0.028, 0.03), (0.028, 0.07), (0.018, 0.078)], "brass")


def flywheel(q, c, R, w, spokes=6, rim="graphite", mark="safety"):
    """Spoked wheel about x: heavy rim, coloured fields on it that show the turning, tapered spokes, bolted hub."""
    x, y, z = c
    n = (44, 24, 14)[q.lod]
    q.ring((x, y, z), X, R * 0.82, R, -w / 2, w / 2, rim, n, 0.014, lv=2)
    q.ring((x, y, z), X, R * 0.75, R * 0.835, -w * 0.3, w * 0.3, "iron", n, lv=0)
    q.lathe((x - w * 0.62, y, z), X, [(R * 0.17, 0), (R * 0.21, w * 0.12), (R * 0.21, w * 1.12), (R * 0.17, w * 1.24)], "iron", lv=2)
    for k in range(spokes):
        a = 2 * math.pi * (k + 0.5) / spokes
        d = Vector((0, math.sin(a), math.cos(a)))
        s = Vector((0, math.cos(a), -math.sin(a)))
        p = Vector(c)
        r0, r1, h0, h1, t = R * 0.12, R * 0.84, R * 0.075, R * 0.05, w * 0.17
        q.loft([[tuple(p + d * rr + s * a_ * hh + Vector((b_ * t, 0, 0))) for a_, b_ in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for rr, hh in ((r0, h0), (r1, h1))],
               "iron", 0.0, lv=2)
    # painted fields: every second sixth of the rim, on both faces and on the running surface
    if q.lod < 2:
        for k in range(3):
            for i in range(3):
                a = 2 * math.pi * (k / 3 + (i - 1) * 0.045)
                up = Vector((0, math.sin(a), math.cos(a)))
                q.box(tuple(Vector(c) + up * R * 0.915), (w + 0.012, R * 0.115, R * 0.19), "hazard" if i == 1 else mark, rot=(90 - math.degrees(a), 0, 0),
                      lv=1 if i == 1 else 0)


def crank_drive(r, body, sy, sz, xs, crank, rod, fly, shaft, reach, web_color="graphite"):
    """Kolben{i}, Pleuel{i} and Schwungrad0 (rest pose = crank angle 0: even pistons at the top, odd ones at the bottom).
    fly = (x, radius, width), shaft = (x0, x1), reach = height of the piston rod's end above the crosshead pin."""
    top, low = sy + crank + rod, sy - crank + rod
    for i, x in enumerate(xs):
        pin = top if i % 2 == 0 else low
        k = r.part(f"Kolben{i}", pivot=(x, pin, sz), parent=body)
        q = Form(k)
        for s in (-1, 1):
            q.box((x + s * 0.052, pin + 0.004, sz), (0.03, 0.152, 0.19), "safety", lv=1)
            q.box((x, pin + 0.002, sz + s * 0.105), (0.086, 0.13, 0.042), "brass", lv=1)
        q.span((x - 0.058, x + 0.058), (pin + 0.066, pin + 0.118), (sz - 0.08, sz + 0.08), "safety_dark", lv=2)
        q.tube((x - 0.078, pin, sz), (x + 0.078, pin, sz), 0.026, "chrome", lv=1)
        q.tube((x, pin + 0.108, sz), (x, pin + reach, sz), 0.04, "chrome", lv=2)
        q.lathe((x, pin + 0.11, sz), Y, [(0.066, 0), (0.066, 0.016)], "graphite")
        c = r.part(f"Pleuel{i}", pivot=(x, pin, sz), parent=k)
        q = Form(c)
        big = pin - rod
        q.ring((x, pin, sz), X, 0.031, 0.057, -0.03, 0.03, "iron", (14, 9, 8)[q.lod], lv=1)
        q.ring((x, big, sz), X, PIN + 0.005, 0.09, -0.045, 0.045, "iron", (18, 11, 8)[q.lod], lv=1)
        q.girder((x, pin - 0.05, sz), (x, big + 0.082, sz), Z, 0.074, 0.044, "chrome", 0.014, 0.014, lv=2)
        q.box((x, big - 0.094, sz), (0.07, 0.034, 0.15), "graphite")
        for s in (-1, 1):
            q.tube((x, big - 0.118, sz + s * 0.058), (x, big - 0.06, sz + s * 0.058), 0.012, "iron")
    # ---- crankshaft
    fx, fr, fw = fly
    p = r.part("Schwungrad0", pivot=(fx, sy, sz), parent=body)
    q = Form(p)
    g = across(p)
    edges = [shaft[0]]
    for x in sorted(xs):
        edges += [x - GAP - WEB * 0.7, x + GAP + WEB * 0.7]
    edges.append(shaft[1])
    for a, b in zip(edges[::2], edges[1::2]) if q.lod < 2 else (shaft,):
        q.tube((a, sy, sz), (b, sy, sz), SHAFT, "chrome", lv=2)
    for i, x in enumerate(xs):
        s = 1 if i % 2 == 0 else -1
        step = (24, 45, 60)[q.lod]
        cw = [(crank * 1.18 * math.sin(math.radians(a)), -s * crank * 1.18 * math.cos(math.radians(a))) for a in range(-56, 57, (14, 28, 56)[q.lod])]
        hull = outline(*([(0, 0, 0.092), (0, s * crank, 0.07)] + cw), step=step)
        shape = [(sz + u, sy + v) for u, v in hull]
        for a in (x - GAP - WEB, x + GAP):
            g.plate(shape, a, a + WEB, web_color, 0.006, lv=1)
        q.tube((x - GAP - WEB * 0.6, sy + s * crank, sz), (x + GAP + WEB * 0.6, sy + s * crank, sz), PIN, "chrome", lv=1)
    flywheel(q, (fx, sy, sz), fr, fw)
    return top, low


def crank_moves(count, crank, rod):
    """Rows of AUDIT_MOVES for the crank drive."""
    swing = math.degrees(math.asin(crank / rod))
    out = [("Schwungrad0", "spin", X, 0, 360)]
    for i in range(count):
        out += [(f"Kolben{i}", "slide", Y, 0.0 if i % 2 else -2 * crank, 2 * crank if i % 2 else 0.0), (f"Pleuel{i}", "turn", X, -swing, swing)]
    return tuple(out)


CRANK_ALLOW = (
    ("motion", "Schwungrad0", "Pleuel*", None, 0, "the shaft never turns alone, the rods follow it: every crank angle is checked in the group Kurbeltrieb"),
    ("motion", "Kolben*", "Schwungrad0", None, 0, "the crosshead never slides alone, the shaft drives it: every crank angle is checked in the group Kurbeltrieb"),
    ("motion", "Pleuel*", "Schwungrad0", None, 0, "the rod never swings alone, its big end sits on the crank pin: every crank angle is checked in the group Kurbeltrieb"),
)


def pose(rig, name, signals=None, seconds=0.4, **kw):
    """Pose for AUDIT_GROUPS and the working pictures: the table parts by their signals, the PumpRig parts as PumpRig.Step would."""
    def act(b):
        b.signals(signals or {}, seconds)
        H.rig_pose(b, rig, **kw)
    act.__name__ = name
    return act


# ------------------------------------------------------------------ instruments, controls
def dial(f, c, R, back=0.05, ring="graphite", marks=9):
    """Round gauge facing +w of f (needle: a part of its own, needle()). c = centre of the face, back = how deep the case reaches."""
    x, y, z = c
    f.lathe((x, y, z - back), Z, [(R * 1.1, 0), (R * 1.1, back - 0.004)], "graphite_dark", lv=1)
    f.lathe((x, y, z - 0.02), Z, [(R * 0.99, 0), (R * 0.99, 0.02)], "dial", lv=1)
    f.ring((x, y, z), Z, R * 0.97, R * 1.17, -0.026, 0.026, ring, lv=1)
    if f.lod:
        return
    g = f.shift(x, y, z)
    for col, a0, a1 in (("dial_green", 208, 122), ("hazard", 118, 2), ("dial_red", -2, -28)):
        outer, inner = H.arc((0, 0), R * 0.88, a0, a1, 5), H.arc((0, 0), R * 0.76, a1, a0, 5)
        g.plate(outer + inner, -0.004, 0.003, col)
    for k in range(marks):
        a = math.radians(210 - k * 240 / (marks - 1))
        g.box((math.cos(a) * R * 0.63, math.sin(a) * R * 0.63, 0.0), (R * 0.05, R * 0.17, 0.008), "graphite_dark", rot=(0, 0, math.degrees(a) - 90))


def needle(r, name, c, R, parent):
    """Needle facing +z, pointing up at rest; pivot = centre of the dial."""
    p = r.part(name, pivot=tuple(c), parent=parent)
    q = front(p, c[2]).shift(c[0], c[1])
    q.plate([(-R * 0.055, -R * 0.24), (R * 0.055, -R * 0.24), (R * 0.022, R * 0.84), (-R * 0.022, R * 0.84)], 0.008, 0.014, "dial_red", lv=1)
    q.lathe((0, 0, 0.0055), Z, [(R * 0.12, 0), (R * 0.12, 0.012), (R * 0.07, 0.017)], "graphite_dark")
    return p


def handwheel(r, name, c, R, parent, color="safety", spokes=5):
    """Hand wheel facing +z, pivot = centre; its stem (drawn by the module) ends 5 mm behind the hub."""
    c = Vector(c)
    p = r.part(name, pivot=tuple(c), parent=parent)
    q = Form(p)
    q.torus(tuple(c), Z, R * 0.9, R * 0.1, color, (24, 14, 9)[q.lod], 6, lv=2)
    q.lathe(tuple(c - Vector((0, 0, R * 0.16))), Z, [(R * 0.2, 0), (R * 0.24, R * 0.06), (R * 0.24, R * 0.26), (R * 0.13, R * 0.36)], "graphite", lv=1)
    for k in range(spokes):
        a = 2 * math.pi * k / spokes + 0.3
        d = Vector((math.cos(a), math.sin(a), 0))
        q.strut(tuple(c + d * R * 0.12), tuple(c + d * R * 0.88), R * 0.13, R * 0.09, color, up=Z, lv=1)
    a = 0.3 + math.pi / spokes
    d = Vector((math.cos(a), math.sin(a), 0))
    q.lathe(tuple(c + d * R * 0.9 + Vector((0, 0, R * 0.05))), Z, [(R * 0.07, 0), (R * 0.05, R * 0.12), (R * 0.1, R * 0.3), (R * 0.06, R * 0.42)], "graphite")
    return p


def valve(f, c, axis, r, color="graphite", bonnet=None, lv=1):
    """Gate valve body on a pipe along `axis`: bulged body, two flanges, bonnet towards `bonnet` (length = to the end of the stem)."""
    a, c = Vector(axis).normalized(), Vector(c)
    h = r * 1.5
    f.lathe(tuple(c - a * h), a, [(r * 1.05, 0), (r * 1.55, h * 0.55), (r * 1.55, h * 1.45), (r * 1.05, h * 2)], color, lv=lv)
    for s in (-1, 1):
        flange(f, tuple(c + a * s * (h + 0.012)), tuple(a * s), r, "iron", 6, 0.026, 0.02, lv=0)
    if bonnet is not None:
        b = Vector(bonnet)
        d = b.normalized()
        f.lathe(tuple(c), tuple(d), [(r * 0.72, 0), (r * 0.72, r * 1.7), (r * 1.2, r * 1.72), (r * 1.2, r * 2.05), (r * 0.55, r * 2.1), (r * 0.4, r * 2.7)], color, lv=lv)
        f.tube(tuple(c + d * 0.012), tuple(c + b), r * 0.2 + 0.004, "chrome", lv=0)


def status_lamp(r, body, pos, foot, post=0.045):
    """Status lamp (white, tinted by the game) on a post with a sheltering cap ring; pivot = pos."""
    x, y, z = pos
    f = Form(body)
    f.span((x - 0.11, x + 0.11), (foot - 0.012, foot + 0.034), (z - 0.11, z + 0.11), "graphite", lv=1)
    for s in (-1, 1):
        for t in (-1, 1):
            f.screw((x + s * 0.08, foot + 0.034, z + t * 0.08), Y, 0.014)
    f.lathe((x, foot + 0.02, z), Y, [(post * 1.7, 0), (post * 1.7, 0.05), (post * 1.1, 0.12)], "graphite", lv=0)
    f.tube((x, foot - 0.02, z), (x, y - 0.17, z), post, "iron", lv=2)
    f.lathe((x, y - 0.25, z), Y, [(post * 1.2, 0), (0.13, 0.07), (0.15, 0.09), (0.15, 0.118)], "graphite", lv=2)
    f.ring((x, y, z), Y, 0.178, 0.196, -0.06, -0.035, "safety", (18, 11, 6)[f.lod], lv=1)
    for k in range(3):
        a = math.radians(k * 120 + 30)
        f.line([(x + math.cos(a) * 0.12, y - 0.15, z + math.sin(a) * 0.12), (x + math.cos(a) * 0.187, y - 0.12, z + math.sin(a) * 0.187),
                (x + math.cos(a) * 0.187, y - 0.045, z + math.sin(a) * 0.187)], 0.009, "safety", 0.03, 5, lv=1)
    p = r.part("Statuslampe", pivot=pos, parent=body)
    Form(p).lathe((x, y - 0.124, z), Y, [(0.105, 0), (0.15, 0.03), (0.158, 0.12), (0.135, 0.22), (0.075, 0.285), (0, 0.305)], "lamp", (18, 11, 7)[p.tool.lod], lv=2)
    return p


def level_marks(r, body, pos, count, step=0.3, depth=0.06):
    """Stufe1..n: orange plates with a chevron, side by side in a dark tray, facing +z; pos = pivot of Stufe1."""
    x, y, z = pos
    f = Form(body)
    f.span((x - 0.14, x + (count - 1) * step + 0.14), (y - 0.14, y + 0.14), (z - depth, z - 0.012), "graphite_dark", lv=1)
    f.frame((x - 0.15, x + (count - 1) * step + 0.15), (y - 0.15, y + 0.15), (z - depth - 0.006, z + 0.016), 0.022, "graphite", 0.03, lv=1)
    for i in range(count):
        p = r.part(f"Stufe{i + 1}", pivot=(x + i * step, y, z), parent=body)
        q = front(p, z).shift(x + i * step, y)
        q.plate(cut_rect(-0.1, 0.1, -0.1, 0.1, 0.028 if q.lod == 0 else 0), -0.018, 0.024, "safety", lv=2)
        for dy in (-0.045, 0.02):
            q.plate([(-0.068, dy - 0.028), (0, dy + 0.03), (0.068, dy - 0.028), (0.068, dy + 0.006), (0, dy + 0.064), (-0.068, dy + 0.006)], 0.012, 0.034, "hazard", lv=1)


def console(r, body, anchor, foot, width=0.86, knee=0.14, screen=0.36):
    """Operating desk: cast pedestal in one profile, sloping desk with controls, throttle lever and a screen behind it that leans
    back when the building has power. anchor = the socket Bedienpult: the front edge of the desk. Nothing reaches beyond it."""
    x, ay, az = anchor
    f = across(body, x)
    w = width / 2
    prof = [(az - 0.44, foot - 0.01), (az - knee + 0.03, foot - 0.01), (az - knee, foot + 0.1), (az - knee, ay - 0.3), (az - 0.012, ay - 0.17), (az - 0.012, ay - 0.07),
            (az - 0.37, ay + 0.137), (az - 0.46, ay + 0.137), (az - 0.46, ay - 0.1)]
    f.plate(prof, -w + 0.03, w - 0.03, "hull", 0.016, lv=2)
    cheek = [(az - 0.475, foot - 0.01), (az - knee + 0.055, foot - 0.01), (az - knee + 0.02, foot + 0.1), (az - knee + 0.02, ay - 0.31), (az, ay - 0.18), (az, ay - 0.055),
             (az - 0.365, ay + 0.157), (az - 0.475, ay + 0.157)]
    for s in (-1, 1):
        f.plate(cheek, s * w - 0.022, s * w + 0.022, "graphite", 0.008, lv=1)
    b = Form(body)
    b.span((x - w - 0.05, x + w + 0.05), (foot - 0.012, foot + 0.05), (az - 0.5, az - knee + 0.09), "graphite_dark", lv=0)
    b.span((x - w + 0.05, x + w - 0.05), (ay - 0.145, ay - 0.1), (az - 0.03, az - 0.004), "safety", lv=0)
    # desk surface: u = x, v up the slope, w = its normal
    a, e = Vector((0, ay - 0.07, az - 0.012)), Vector((0, ay + 0.137, az - 0.37))
    v = (e - a).normalized()
    d = Form(body, bone_frame((x, a.y, a.z), X, v, Vector(X).cross(v)))
    span = (e - a).length
    d.span((-w + 0.06, w * 0.2), (0.07, span - 0.05), (-0.02, 0.008), "graphite_dark", lv=1)
    d.span((-w + 0.085, w * 0.14), (0.095, span - 0.075), (-0.004, 0.012), "screen", lv=1)
    for k, h in enumerate((0.07, 0.13, 0.1, 0.17, 0.08)):
        d.span((-w + 0.105 + k * 0.05, -w + 0.135 + k * 0.05), (0.11, 0.11 + h), (0.004, 0.0155), "glow_cyan")
    d.span((w * 0.26, w * 0.62), (0.07, span - 0.05), (-0.02, 0.008), "graphite_dark", lv=0)
    for k, col in enumerate(("safety", "hazard", "mint", "red", "hull", "glow_amber")):
        d.lathe((w * 0.34 + (k % 2) * w * 0.2, 0.115 + (k // 2) * 0.085, 0.002), Z, [(0.026, 0), (0.026, 0.016), (0.019, 0.026)], col, 8)
    lx = w * 0.78
    d.span((lx - 0.034, lx + 0.034), (0.05, span - 0.05), (-0.02, 0.012), "graphite", lv=0)
    for s in (-1, 1):
        d.span((lx + s * 0.024 - 0.006, lx + s * 0.024 + 0.006), (0.07, span - 0.07), (0.004, 0.034), "iron")
    piv = tuple(d.m @ Vector((lx, span * 0.55, 0.03)))
    lever = r.moving("Fahrhebel", piv, body, "Turn", X, 26, "working", "throttle lever on the desk is pushed over while the pump runs")
    q = Form(lever)
    q.tube((piv[0] - 0.0135, piv[1], piv[2]), (piv[0] + 0.0135, piv[1], piv[2]), 0.017, "chrome")
    q.tube(piv, (piv[0], piv[1] + 0.12, piv[2]), 0.009, "chrome", lv=0)
    q.lathe((piv[0], piv[1] + 0.105, piv[2]), Y, [(0.012, 0), (0.026, 0.014), (0.026, 0.034), (0.014, 0.05)], "red", 8, lv=0)
    r.anchor("Bedienpult", anchor, body)
    # screen on its hinge behind the desk
    sy, sz = ay + 0.2, az - 0.42
    for s in (-1, 1):
        b.span((x + s * 0.2 - 0.014, x + s * 0.2 + 0.014), (ay + 0.12, sy + 0.026), (sz - 0.026, sz + 0.026), "graphite", lv=0)
    p = r.moving("Schirm", (x, sy, sz), body, "Turn", X, -14, "power", "screen over the desk leans back into view when the pump has power")
    q = front(p, sz).shift(x, sy)
    q.tube((-0.18, 0, 0), (0.18, 0, 0), 0.018, "chrome", lv=0)
    q.span((-0.05, 0.05), (-0.006, 0.07), (-0.014, 0.014), "graphite")
    q.plate(cut_rect(-w * 0.86, w * 0.86, 0.045, 0.045 + screen, 0.04 if q.lod == 0 else 0), -0.026, 0.02, "graphite", 0.008, lv=2)
    q.span((-w * 0.86 + 0.035, w * 0.86 - 0.035), (0.08, 0.01 + screen), (0.0, 0.0245), "screen", lv=1)
    if q.lod == 0:
        pts = [(-0.27, 0.13), (-0.18, 0.2), (-0.1, 0.17), (-0.01, 0.26), (0.08, 0.22), (0.17, 0.29), (0.26, 0.25)]
        q.plate([(u * w / 0.43, v_) for u, v_ in pts] + [(u * w / 0.43, v_ - 0.014) for u, v_ in pts[::-1]], 0.015, 0.0285, "glow_cyan")
        q.span((-w * 0.6, -w * 0.15), (0.092, 0.108), (0.015, 0.0285), "glow_amber")
        q.span((w * 0.0, w * 0.6), (0.092, 0.108), (0.015, 0.0285), "glow_water")
    return p


def beacon(r, body, pos, foot):
    """Rotating warning beacon (PumpRig: Warnleuchte): caged lens on a socket from `foot`; the reflector turns with the lens."""
    x, y, z = pos
    f = Form(body)
    f.lathe((x, foot, z), Y, [(0.085, 0), (0.115, y - 0.075 - foot), (0.115, y - 0.045 - foot)] if y - 0.08 > foot else [(0.115, 0), (0.115, y - 0.045 - foot)], "graphite", lv=2)
    f.lathe((x, y + 0.178, z), Y, [(0.115, 0), (0.115, 0.02), (0.05, 0.06), (0, 0.066)], "graphite", lv=1)
    for k in range(4):
        a = math.radians(45 + k * 90)
        f.tube((x + math.cos(a) * 0.1, y - 0.06, z + math.sin(a) * 0.1), (x + math.cos(a) * 0.1, y + 0.19, z + math.sin(a) * 0.1), 0.009, "graphite", lv=1)
    p = r.part("Warnleuchte", pivot=pos, parent=body)
    q = Form(p)
    q.lathe((x, y - 0.036, z), Y, [(0.066, 0), (0.07, 0.03), (0.07, 0.17), (0.06, 0.2)], "glow_amber", (14, 9, 6)[q.lod], lv=2)
    q.span((x - 0.045, x + 0.045), (y - 0.01, y + 0.14), (z - 0.079, z - 0.05), "chrome", lv=1)
    return p


def governor(r, body, foot, height=0.4, arm=0.17, ball=0.048, hinge=0.066):
    """Flyball governor (PumpRig: Regler about y, Reglerarm0 (-x) and Reglerarm1 (+x) swing out about z up to 46 degrees)."""
    x, y, z = foot
    f = Form(body)
    f.lathe((x, y - 0.012, z), Y, [(0.075, 0), (0.075, 0.04), (0.045, 0.07), (0.045, 0.1)], "graphite", lv=1)
    g = r.part("Regler", pivot=(x, y + 0.094, z), parent=body)
    q = Form(g)
    q.tube((x, y + 0.094, z), (x, y + height, z), 0.02, "chrome", lv=1)
    q.lathe((x, y + height - 0.03, z), Y, [(0.044, 0), (0.05, 0.012), (0.05, 0.034), (0.022, 0.05), (0.022, 0.066), (0.038, 0.09), (0.024, 0.116), (0, 0.122)], "brass", lv=1)
    q.lathe((x, y + 0.14, z), Y, [(0.05, 0), (0.05, 0.014), (0.034, 0.02), (0.034, 0.036), (0.05, 0.042), (0.05, 0.056)], "graphite")
    hy = y + height - 0.006
    for i, s in enumerate((-1, 1)):
        for d in (-1, 1):
            q.span((x + s * 0.036, x + s * (hinge + 0.018)), (hy - 0.016, hy + 0.016), (z + d * 0.02 - 0.005, z + d * 0.02 + 0.005), "brass")
        a = r.part(f"Reglerarm{i}", pivot=(x + s * hinge, hy, z), parent=g)
        w = Form(a)
        w.tube((x + s * hinge, hy, z - 0.0125), (x + s * hinge, hy, z + 0.0125), 0.014, "iron")
        end = (x + s * (hinge + 0.012), hy - arm, z)
        w.tube((x + s * hinge, hy, z), end, 0.0095, "chrome", lv=1)
        k = (8, 5, 4)[w.lod]
        w.lathe((end[0], end[1], z), Y, [(ball * math.sin(math.pi * j / k), -ball * math.cos(math.pi * j / k)) for j in range(k + 1)], "brass", (12, 8, 6)[w.lod], lv=1)
    return g


def flow_window(r, body, c, pipe_r, R=0.1, proud=0.12, amount=540):
    """Sight glass in a pipe through c, facing +z: a drum across the pipe, dark well, brass rim and the paddle wheel Durchflussrad
    that turns with the water."""
    x, y, z = c
    f = front(body, z).shift(x, y)
    f.lathe((0, 0, -pipe_r * 1.2), Z, [(R * 1.02, 0), (R * 1.18, 0.02), (R * 1.18, pipe_r * 1.2 + proud - 0.01)], "graphite", lv=1)
    f.lathe((0, 0, proud - 0.03), Z, [(R * 0.92, 0), (R * 0.92, 0.026)], "water_dark", lv=1)
    f.ring((0, 0, proud), Z, R * 0.88, R * 1.28, -0.026, 0.028, "brass", lv=1)
    f.screws((0, 0, proud + 0.028), Z, R * 1.09, 6, 0.01)
    p = r.moving("Durchflussrad", (x, y, z + proud + 0.012), body, "Spin", Z, amount, "working", "sight flow indicator: the paddle wheel turns with the water")
    q = front(p, z + proud + 0.012).shift(x, y)
    for k in range(6):
        a = math.radians(k * 60)
        q.box((math.cos(a) * R * 0.44, math.sin(a) * R * 0.44, 0), (R * 0.74, 0.012, 0.011), "glow_water" if k % 2 else "hull", rot=(0, 0, k * 60), lv=1 if k % 2 else 0)
    q.lathe((0, 0, -0.0085), Z, [(R * 0.16, 0), (R * 0.16, 0.02)], "safety")
    return p


def vent_head(r, name, base, parent, R=0.15, h=0.22, signal="always", amount=160, hint="ventilator on the tank turns in the breeze"):
    """Turbine ventilator: vanes between a foot ring and a cap, spins about y; the pivot stands 6 mm above `base`."""
    x, y, z = base
    y += 0.006
    p = r.moving(name, (x, y, z), parent, "Spin", Y, amount, signal, hint)
    q = Form(p)
    q.lathe((x, y, z), Y, [(R, 0), (R, 0.022)], "graphite", (18, 11, 7)[q.lod], lv=1)
    q.lathe((x, y + h - 0.03, z), Y, [(R * 0.98, 0), (R * 0.98, 0.016), (R * 0.55, 0.06), (0, 0.078)], "hull", (18, 11, 7)[q.lod], lv=2)
    q.tube((x, y + 0.01, z), (x, y + h - 0.01, z), R * 0.4, "graphite_dark", lv=2)
    for k in range((10, 6, 0)[q.lod]):
        a = 2 * math.pi * k / (10, 6)[q.lod]
        d, s = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
        c = Vector((x, 0, z)) + d * R * 0.76
        t = (s * 0.8 + d * 0.6).normalized()
        q.strut(tuple(c + Vector((0, y + 0.012, 0))), tuple(c + Vector((0, y + h - 0.02, 0))), R * 0.4, 0.008, "safety" if k % 2 else "hull_shade", up=tuple(t.cross(Vector(Y))), lv=1)
    return p


# ------------------------------------------------------------------ walkways, rescue
def railing(f, pts, height=0.95, color="safety", spacing=0.8, lv=1, knee=True, foot=0.012, post="graphite"):
    """Hand rail over a line of floor points: one bent top rail, one knee rail, posts that end inside the rail."""
    P = [Vector(q) for q in pts]
    up = Vector((0, height, 0))
    f.line([tuple(q + up) for q in P], 0.024, color, 0.1, 7, lv)
    if knee:
        f.line([tuple(q + up * 0.52) for q in P], 0.014, color, 0.1, 6, 0)
    done = []
    for a, b in zip(P, P[1:]):
        n = max(1, round((b - a).length / spacing))
        for k in range(n + 1):
            q = a + (b - a) * k / n
            corner = any((q - c).length < 1e-6 for c in P[1:-1])
            if corner:                                  # the rail is bent there: the post stands beside the bend
                q = q + (a - b if k else b - a).normalized() * 0.13
            if any((q - c).length < 0.2 for c in done):
                continue
            done.append(q)
            f.tube(tuple(q - Vector((0, foot, 0))), tuple(q + up), 0.0185, post, lv=lv)
            f.box(tuple(q + Vector((0, 0.004, 0))), (0.09, 0.028, 0.09), "graphite_dark")


def ladder(f, foot, height, width=0.38, axis=Z, color="iron", first=0.26, sink=0.012):
    """Ladder standing at `foot`, rungs across `axis`."""
    a = Vector(axis).normalized()
    side = a.cross(Vector(Y)).normalized()
    c = Vector(foot)
    for s in (-1, 1):
        f.tube(tuple(c + side * s * width / 2 - Vector((0, sink, 0))), tuple(c + side * s * width / 2 + Vector((0, height, 0))), 0.021, color, lv=1)
    n = int((height - first) / 0.28)
    for k in range(0, n + 1, 1 if f.lod == 0 else 2):
        q = c + Vector((0, first + 0.28 * k, 0))
        f.tube(tuple(q - side * width / 2), tuple(q + side * width / 2), 0.0125, color, 5, lv=1)


def lifebuoy(f, c, axis, R=0.21, r=0.05):
    """Ring with four coloured sleeves, hanging in front of its post (axis = the way it faces)."""
    m = axis_frame(Vector(c), Vector(axis))
    f.torus(c, axis, R, r, "safety" if f.lod else "hull", (24, 14, 8)[f.lod], 8, lv=1)
    if f.lod == 0:
        for k in range(4):
            a0 = 45 + 90 * k
            pts = [tuple(m @ Vector((math.cos(math.radians(a0 + d)) * R, math.sin(math.radians(a0 + d)) * R, 0))) for d in (-15, 0, 15)]
            f.p.add(K.geo_sweep(pts, K.circle(r + 0.008, 8)), None, "safety", keep=True)


def bollard(f, c, h=0.26, r=0.055, color="safety"):
    """Double mooring bollard cross: foot plate, post with head and cross bar."""
    x, y, z = c
    f.span((x - 0.12, x + 0.12), (y - 0.012, y + 0.026), (z - 0.1, z + 0.1), "graphite_dark", lv=0)
    f.lathe((x, y - 0.006, z), Y, [(r * 1.25, 0), (r, 0.06), (r, h - 0.07), (r * 1.5, h - 0.035), (r * 1.5, h - 0.012), (r * 1.1, h)], color, lv=1)
    f.tube((x - r * 2.3, y + h * 0.52, z), (x + r * 2.3, y + h * 0.52, z), r * 0.34, "iron", lv=0)


def hazard_edge(f, u, v, w, count, lv=1):
    """Warning band on a wall: dark plate and slanted stripes as closed prisms; w = (sunk foot, face)."""
    f.span(u, v, (w[0], w[1] - 0.005), "graphite_dark", lv=lv)
    h, step = v[1] - v[0], (u[1] - u[0] - (v[1] - v[0]) * 0.5) / count
    n = count if f.lod == 0 else count // 2
    step = (u[1] - u[0] - h * 0.5) / n
    for i in range(n):
        x = u[0] + step * (i + 0.25)
        f.plate([(x, v[0] + 0.008), (x + step * 0.5, v[0] + 0.008), (x + step * 0.5 + h * 0.45, v[1] - 0.008), (x + h * 0.45, v[1] - 0.008)], w[0] + 0.003, w[1], "hazard", lv=lv)
