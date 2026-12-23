"""Shapes and units of g10_pumpwerk, g12_sortierer and g13_zusammenfuehrer (on top of gebaeude_kit, which stays untouched).

Own copy on purpose: the shared helpers g_hilfe_pumpe / g_hilfe_logistik draw open lathes and coplanar plates that the mesh audit
refuses. Form is the kit's pen with two other habits: a shape without an explicit level is a close-up detail (level 0 only), and it
has no chamfer unless it asks for one. Every shape it adds is ONE closed body.

Rule for every contact: sink by at least 4 mm or stand clear by at least 8 mm, and never end two shapes in the same plane.

Additions to the kit, for the Blender process that imports this file only:
  * the signal "fill" (BuildingRig.Fill) is allowed in r.moving;
  * coded(r, name, ...) declares a part PumpRig / LogisticsRig moves; r.rig_pose(values, seconds) poses them together with the signals
    (working pictures and AUDIT_GROUPS);
  * the manifest gets "rig" (r.rig) and the list of coded parts (r.rig_key: "pump_rig" or "logistics_rig").
"""
import json
import math

import bpy
from mathutils import Matrix, Quaternion, Vector

import gebaeude_kit as G
from gebaeude_kit import K, PLAN, X, Y, Z, Pen, axis_frame, bone_frame, cut_rect, hexc, rounded_path, trs  # noqa: F401

if "fill" not in G.SIGNALS:
    G.SIGNALS = G.SIGNALS + ("fill",)              # BuildingRig.Fill (0..1)

K.PALETTE.update({
    "steel_light": (hexc("#DADCDD"), K.METAL),
    "steel_mid": (hexc("#B4B7BA"), K.METAL),
    "steel_deep": (hexc("#777C82"), K.METAL),
    "aqua": (hexc("#2E86B8"), K.PAINTED),
    "aqua_dark": (hexc("#1F5F86"), K.PAINTED),
    "dial": (hexc("#EFE9DA"), K.PAINTED),
    "brass": (hexc("#C9A24A"), K.METAL),
    # the function colours of sorter and merger, values of Tools/Blender/logistics/logistics_kit.py
    "sort": (hexc("#8C5CC9"), K.PAINTED),
    "sort_dark": (hexc("#62408F"), K.PAINTED),
    "merge": (hexc("#3E9CC4"), K.PAINTED),
    "merge_dark": (hexc("#2A6F8E"), K.PAINTED),
    "outlet_a": (hexc("#F2761B"), K.PAINTED),
    "outlet_b": (hexc("#22B8E0"), K.PAINTED),
    "outlet_c": (hexc("#B6E04A"), K.PAINTED),
    "glow_violet": (hexc("#C58CFF"), K.CRYSTAL),
    "glow_orange": (hexc("#FF9B42"), K.CRYSTAL),
    "glow_lime": (hexc("#D6FF6A"), K.CRYSTAL),
    "glow_water": (hexc("#5CD6FF"), K.CRYSTAL),
    "ore_stone": (hexc("#8F7F88"), K.PAINTED),
    "ore_copper": (hexc("#33BFC4"), K.CRYSTAL),
    "ore_rust": (hexc("#A85B34"), K.PAINTED),
})
GLOW_OF = {"outlet_a": "glow_orange", "outlet_b": "glow_cyan", "outlet_c": "glow_lime", "hazard": "glow_amber"}

# ------------------------------------------------------------------ kit additions (this process only)
_write_to, _signals = G.Building.write_to, G.Building.signals


def _write(self, module, out=None):
    fbx, path = _write_to(self, module, out)
    if getattr(self, "rig_key", None):
        with open(path, encoding="utf-8") as fh:
            entry = json.load(fh)
        entry["rig"] = self.rig
        entry[self.rig_key] = [n for n in getattr(self, "coded", []) if n in entry["parts"]]
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(entry, fh, indent=1, ensure_ascii=False)
            fh.write("\n")
    return fbx, path


def _pose_all(self, values, seconds=1.0):
    """The kit's signals() plus the parts the game's rig classes drive."""
    _signals(self, values, seconds)
    if not getattr(self, "rig_key", None):
        return                                     # a building of another module in the same process
    for p in self.parts:
        p.obj.scale = (1, 1, 1)
    act = getattr(self, "rig_pose", None)
    if values and act:
        turns, slides, scales = act(values, seconds)
        add_pose(self, turns, slides, scales)


if getattr(G.Building.write_to, "__name__", "") != "_write":
    G.Building.write_to, G.Building.signals = _write, _pose_all


def add_pose(r, turns, slides=None, scales=None):
    """Adds turns {part: (axis, degrees)}, slides {part: (x, y, z)}, scales {part: factor along y} to the current pose."""
    for name, (axis, deg) in turns.items():
        r.obj(name).rotation_quaternion = Quaternion(K.B_axis(axis), math.radians(-deg))
    for name, d in (slides or {}).items():
        o = r.obj(name)
        o.location = o.location + K.B(d)
    for name, f in (scales or {}).items():
        r.obj(name).scale = (1, 1, f)
    bpy.context.view_layer.update()


def coded(r, name, pivot, parent):
    """A part the game's rig class moves by code: plain part, never in the motion table."""
    if r.lod == 0:
        r.coded = getattr(r, "coded", [])
        if name not in r.coded:
            r.coded.append(name)
    return r.part(name, tuple(pivot), parent)


def move(r, name, pivot, parent, kind, axis, amount, signal, hint, ease=None):
    """r.moving; `ease` = MoveSpec.Ease of the row, noted in the manifest for manifest_to_cs.py."""
    p = r.moving(name, tuple(pivot), parent, kind, tuple(round(c, 6) for c in axis), amount, signal, hint)
    if r.lod == 0 and ease is not None:
        r.motion[name]["ease"] = ease
    return p


# ------------------------------------------------------------------ pen
def d2(a):
    """Direction (x, z) at `a` degrees from +x towards +z."""
    return math.cos(math.radians(a)), math.sin(math.radians(a))


def arc(r, a0, a1, n, c=(0.0, 0.0)):
    return [(c[0] + r * math.cos(math.radians(a0 + (a1 - a0) * k / n)), c[1] + r * math.sin(math.radians(a0 + (a1 - a0) * k / n))) for k in range(n + 1)]


def rounds(n, radius):
    """Like gebaeude_kit.segments, but dials, rings and flanges between 8 and 50 cm stay round close up."""
    return min(n, 6 if radius < 0.045 else 8 if radius < 0.08 else 10 if radius < 0.12 else 16 if radius < 0.25 else 20 if radius < 0.5 else 30 if radius < 1.0 else 48)


class Form(Pen):
    def sub(self, m):
        return Form(self.p, self.m @ m, self.inside)

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        super().put(geo, m, color, bevel, angle, seg, 0 if lv is None else lv)

    def box(self, pos, size, color, rot=(0, 0, 0), bevel=0.0, seg=1, lv=None):
        super().box(pos, size, color, rot, bevel, seg, lv)

    def span(self, u, v, w, color, bevel=0.0, seg=1, lv=None):
        super().span(u, v, w, color, bevel, seg, lv)

    def plate(self, poly, w0, w1, color, bevel=0.0, seg=1, lv=None):
        super().plate(poly, w0, w1, color, bevel, seg, lv)

    def loft(self, sections, color, bevel=0.0, seg=1, angle=20.0, lv=None):
        super().loft(sections, color, bevel, seg, angle, lv)

    # ---- bodies of revolution
    def lathe(self, c, axis, profile, color, n=20, lv=None):
        G.RobotPen.lathe(self, c, axis, profile, color, rounds(n, max(q[0] for q in profile)), lv)

    def solid(self, c, axis, profile, color, n=20, lv=None):
        """(radius, distance) rows; open ends are closed with a lid."""
        prof = list(profile)
        if prof[0][0] > 1e-6:
            prof.insert(0, (0, prof[0][1]))
        if prof[-1][0] > 1e-6:
            prof.append((0, prof[-1][1]))
        self.lathe(c, axis, prof, color, n, lv)

    def rod(self, a, b, r, color, n=12, lv=None):
        """Plain closed bar."""
        self.tube(a, b, r, color, n, chamfer=0, lv=lv)

    def shell(self, c, axis, loop, color, n=24, lv=None):
        """Closed ring body from a loop of (radius, distance): tubes with a wall, housings, bands."""
        n = self.p._n(rounds(n, max(q[0] for q in loop)))
        self.put(K.geo_lathe_z(loop, n, closed=True), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def hoop(self, c, axis, r0, r1, z0, z1, color, n=24, lv=None, e=0.0):
        """Ring with a rectangular section, the outer edges broken by e."""
        loop = [(r0, z0), (r1 - e, z0), (r1, z0 + e), (r1, z1 - e), (r1 - e, z1), (r0, z1)] if e and not self.lod else [(r0, z0), (r1, z0), (r1, z1), (r0, z1)]
        self.shell(c, axis, loop, color, n, lv)

    def torus(self, c, axis, R, r, color, n=28, m=6, lv=None, fine=False):
        """`fine`: all n segments on level 0, however small the ring is."""
        m = m if self.lod == 0 else 4
        if fine and self.lod == 0:
            loop = [(R + r * math.cos(2 * math.pi * i / m), r * math.sin(2 * math.pi * i / m)) for i in range(m)]
            self.put(K.geo_lathe_z(loop, n, closed=True), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)
            return
        self.shell(c, axis, [(R + r * math.cos(2 * math.pi * i / m), r * math.sin(2 * math.pi * i / m)) for i in range(m)], color, n, lv)

    def pipe(self, points, r, color, bend=0.15, n=14, lv=1):
        """Round pipe with closed ends through the points."""
        if self.lod > lv:
            return
        n = (min(n, 8 if r < 0.05 else 12 if r < 0.12 else 16), 6 if r < 0.1 else 8, 5)[self.lod]
        path = rounded_path([tuple(self.at(p)) for p in points], bend, (5, 2, 1)[self.lod])
        self.p.add(K.geo_sweep(path, K.circle(r, n)), None, color, keep=True)

    def flange(self, c, axis, r, color="graphite", t=0.026, bolts=8, lv=1, wide=1.5):
        """Pair of bolted flanges (one body with a joint line) round a pipe of radius r, centred at c."""
        R, g = r * wide, 0.0035
        loop = [(R, -t), (R, -g), (R * 0.94, -g), (R * 0.94, g), (R, g), (R, t)] if self.lod == 0 and r >= 0.09 else [(R, -t), (R, t)]
        self.solid(c, axis, loop, color, 20, lv)
        if self.lod == 0 and bolts:
            a, c = Vector(axis).normalized(), Vector(c)
            for s in (-1, 1):
                self.screws(c + a * s * t, a * s, r * (1 + wide) / 2 - r * 0.02, bolts, max(0.008, r * 0.12), "iron", math.pi / bolts)

    # ---- frames and bands
    def band(self, outer, inner, w0, w1, color, bevel=0.0, lv=None):
        """Flat ring body between two outlines with the same number of points, from w0 to w1."""
        n = len(outer)
        verts = [(u, v, w) for w in (w0, w1) for poly in (outer, inner) for u, v in poly]
        faces = []
        for i in range(n):
            j = (i + 1) % n
            faces += [(i, j, 2 * n + j, 2 * n + i), (n + i, 3 * n + i, 3 * n + j, n + j),
                      (2 * n + i, 2 * n + j, 3 * n + j, 3 * n + i), (i, n + i, n + j, j)]
        self.put((verts, faces), self.m, color, bevel, 33.0, 1, lv)

    def frame(self, u, v, w, bar, color, lv=None, bevel=0.0):
        self.band(cut_rect(u[0], u[1], v[0], v[1]), cut_rect(u[0] + bar, u[1] - bar, v[0] + bar, v[1] - bar), w[0], w[1], color, bevel, lv)

    def vent(self, u, v, w, count, color="steel_mid", frame="graphite", back="graphite_dark", bar=0.04, lv=0):
        """Louvre: frame, dark back, slanted blades let into the frame. w = (surface, face)."""
        self.frame(u, v, (w[0] - 0.008, w[1]), bar, frame, lv)
        self.span((u[0] + bar * 0.5, u[1] - bar * 0.5), (v[0] + bar * 0.5, v[1] - bar * 0.5), (w[0] - 0.006, w[0] + 0.004), back, lv=lv)
        step = (v[1] - v[0] - 2 * bar) / count
        depth = w[1] - w[0]
        for i in range(count if self.lod == 0 else 0):
            self.box(((u[0] + u[1]) / 2, v[0] + bar + step * (i + 0.5), w[0] + depth * 0.56), (u[1] - u[0] - bar, 0.01, depth * 0.72), color, (35, 0, 0))

    def light(self, u, v, w, color="glow_cyan", holder="graphite_dark", rim=0.018, lv=0, glow_lv=None):
        """Light strip in a dark holder; w = the surface it sits on."""
        self.span((u[0] - rim, u[1] + rim), (v[0] - rim, v[1] + rim), (w - 0.008, w + 0.014), holder, lv=lv)
        self.span(u, v, (w + 0.002, w + 0.024), color, lv=lv if glow_lv is None else glow_lv)

    def warn(self, u, v, w, count, base="graphite_dark", color="hazard", lv=0):
        """Warning stripes on a dark plate that lies on the surface w."""
        self.span(u, v, (w - 0.008, w + 0.012), base, lv=lv)
        width, h = u[1] - u[0], v[1] - v[0]
        step = (width - h * 0.5 - 0.012) / count
        for i in range(count):
            x = u[0] + 0.006 + step * (i + 0.2)
            self.plate([(x, v[0] + 0.006), (x + step * 0.52, v[0] + 0.006), (x + step * 0.52 + h * 0.5, v[1] - 0.006), (x + h * 0.5, v[1] - 0.006)],
                       w + 0.002, w + 0.019, color, lv=lv)

    def chevron(self, c, size, w, color, turn=0.0, lv=0):
        """Arrow mark (one body) of half width `size`, pointing up, turned by `turn` degrees."""
        p = [(-size, -0.45), (0, 0.45), (size, -0.45), (size * 0.55, -0.45), (0, 0.04), (-size * 0.55, -0.45)]
        co, si = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        q = [(a, b * size * 1.1) for a, b in p]
        self.plate([(c[0] + a * co - b * si, c[1] + a * si + b * co) for a, b in q], w[0], w[1], color, lv=lv)

    def flap(self, u, v, w, color="steel_mid", latch="safety", t=0.016):
        """Maintenance flap on the surface w: dark seam, leaf, two hinges at the left edge, latch, screws."""
        self.span((u[0] - 0.012, u[1] + 0.012), (v[0] - 0.012, v[1] + 0.012), (w - 0.006, w + 0.006), "graphite_dark")
        self.span(u, v, (w - 0.002, w + t), color, bevel=0.0)
        h = v[1] - v[0]
        for f in (0.22, 0.78):
            self.rod((u[0], v[0] + h * f - 0.022, w + t), (u[0], v[0] + h * f + 0.022, w + t), 0.011, "graphite", 6)
        self.span((u[1] - 0.045, u[1] - 0.02), (v[0] + h * 0.36, v[0] + h * 0.64), (w + t - 0.004, w + t + 0.014), latch)

    # ---- steel sections between two points (local coordinates)
    def girder(self, a, b, h, width, color, up=None, lv=1):
        """I section; h along `up` (default: as close to local up as possible). A plain bar on level 2."""
        a, b = self.at(a), self.at(b)
        m = axis_frame(a, b - a)
        if up is not None:
            z = (b - a).normalized()
            y = self.turn @ Vector(up)
            y = (y - z * y.dot(z)).normalized()
            m = bone_frame(a, y.cross(z), y, z)
        t, s, q, k = h * 0.17, width * 0.14, width / 2, h / 2
        poly = [(-q, -k), (q, -k), (q, -k + t), (s, -k + t), (s, k - t), (q, k - t), (q, k), (-q, k), (-q, k - t), (-s, k - t), (-s, -k + t), (-q, -k + t)]
        if self.lod:
            poly = [(-q, -k), (q, -k), (q, k), (-q, k)]
        self.put(K.geo_prism(poly, 0.0, (b - a).length), m, color, lv=lv)

    def strut(self, a, b, w, h, color, up=None, lv=1):
        """Rectangular bar from a to b (w across, h along up)."""
        a, b = self.at(a), self.at(b)
        m = axis_frame(a, b - a)
        if up is not None:
            z = (b - a).normalized()
            y = self.turn @ Vector(up)
            y = (y - z * y.dot(z)).normalized()
            m = bone_frame(a, y.cross(z), y, z)
        self.put(K.geo_prism([(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)], 0.0, (b - a).length), m, color, lv=lv)

    def sector(self, r_in, r_out, a0, a1, y0, y1, color, bevel=0.0, lv=None, step=7.5, c=(0.0, 0.0)):
        """Curved slab round the y axis (angles from +x towards +z); draw it with a pen in model space."""
        n = max(2, int(math.ceil(abs(a1 - a0) / (step if self.lod == 0 else step * 2))))
        q = self.sub(Matrix.Translation((c[0], 0, c[1])) @ PLAN)
        q.plate(arc(r_out, a0, a1, n) + arc(r_in, a1, a0, n), y0, y1, color, bevel, lv=lv)


# ------------------------------------------------------------------ frames
def pen(part):
    return Form(part)


def plan(part, y=0.0):
    """u = x, v = z, w = height above y."""
    return Form(part, Matrix.Translation((0, y, 0)) @ PLAN)


def front(part, z=0.0):
    """u = x, v = y, w = z - plane."""
    return Form(part, bone_frame((0, 0, z), X, Y, Z))


def back(part, z=0.0):
    """u = -x, v = y, w = outwards (-z)."""
    return Form(part, bone_frame((0, 0, z), (-1, 0, 0), Y, (0, 0, -1)))


def side(part, x=0.0, s=1):
    """Wall with the normal s * x: u = z, v = y, w = outwards."""
    return Form(part, bone_frame((x, 0, 0), Z, Y, (s, 0, 0)))


def radial(part, a, r=0.0, c=(0.0, 0.0)):
    """Frame at `a` degrees round the y axis: u = tangent (towards larger angles), v = up, w = outwards from radius r."""
    x, z = d2(a)
    return Form(part, bone_frame((c[0] + x * r, 0, c[1] + z * r), (-z, 0, x), Y, (x, 0, z)))


def on(part, c, axis):
    """Frame of axis_frame(c, axis): local z along the axis, local y as close to up as possible."""
    return Form(part, axis_frame(Vector(c), Vector(axis)))


# ------------------------------------------------------------------ foundation
def deck(r, b, cut=0.3, grid=5, colours=("steel_deep", "floor_dark"), warn=True):
    """Foundation 3.9 x 3.9 x 0.24 m: cast foot, orange seam, deck plates with joints, lights and lashing eyes in the rim."""
    q = plan(b)
    q.plate(cut_rect(-1.95, 1.95, -1.95, 1.95, cut), 0.0, 0.15, "graphite", 0.03, lv=2)
    q.plate(cut_rect(-1.925, 1.925, -1.925, 1.925, cut - 0.008), 0.14, 0.174, "safety_dark", lv=1)
    if r.lod == 2:
        q.plate(cut_rect(-1.9, 1.9, -1.9, 1.9, cut - 0.02), 0.13, 0.24, colours[0], lv=2)
    else:
        q.plate(cut_rect(-1.9, 1.9, -1.9, 1.9, cut - 0.02), 0.16, 0.222, "graphite_dark", lv=1)
        n = grid if r.lod == 0 else 3
        s = 3.76 / n
        for i in range(n):
            for k in range(n):
                x0, z0 = -1.88 + s * i, -1.88 + s * k
                corner = {(0, 0): "a", (n - 1, 0): "b", (n - 1, n - 1): "c", (0, n - 1): "d"}.get((i, k), "")
                q.plate(cut_rect(x0 + 0.008, x0 + s - 0.008, z0 + 0.008, z0 + s - 0.008, cut - 0.03 if corner else 0.0, corner), 0.21, 0.24,
                        colours[(i + k) % 2], lv=1)
    for k, f in enumerate((front(b, 1.95), side(b, 1.95), back(b, -1.95), side(b, -1.95, -1))):
        if k == 0 and warn:
            f.warn((-1.05, 1.05), (0.045, 0.115), 0.0, 12)
            f.light((-1.5, -1.2), (0.06, 0.1), 0.0)
            f.light((1.2, 1.5), (0.06, 0.1), 0.0)
        else:
            f.light((-1.3, -0.7), (0.06, 0.1), 0.0)
            f.light((0.7, 1.3), (0.06, 0.1), 0.0)
            f.span((-0.45, 0.45), (0.04, 0.12), (-0.008, 0.012), "steel_deep")
            for u in (-0.38, 0.38):
                f.screw((u, 0.08, 0.012), Z, 0.016)
    p = pen(b)
    for sx in (-1, 1):
        for sz in (-1, 1):
            d = Vector((sx, 0, sz)).normalized()
            c = Vector((sx * (1.95 - cut / 2), 0.075, sz * (1.95 - cut / 2)))
            m = on(b, c, d)
            m.span((-0.1, 0.1), (-0.05, 0.05), (-0.01, 0.016), "safety")
            m.torus((0, 0, 0.02), X, 0.03, 0.009, "iron", 10)
            p.screw((sx * 1.62, 0.24, sz * 1.8), Y, 0.026)
            p.screw((sx * 1.8, 0.24, sz * 1.62), Y, 0.026)


def column(b, x, z, y0, y1, w0, w1, collar=0.5, colour="steel_deep", lights=(), foot=True):
    """Tapered box column on a bolted foot plate; `lights` = sides (dx, dz) that carry a light strip."""
    p = pen(b)
    q = plan(b)

    def sec(y, w):
        return [(x - w / 2, y, z - w / 2), (x + w / 2, y, z - w / 2), (x + w / 2, y, z + w / 2), (x - w / 2, y, z + w / 2)]
    p.loft([sec(y0 - 0.006, w0), sec(y1, w1)], colour, 0.015, lv=2)
    if foot:
        f = w0 / 2 + 0.035
        q.plate(cut_rect(x - f, x + f, z - f, z + f, 0.04), y0 - 0.008, y0 + 0.03, "graphite", lv=1)
        for sx in (-1, 1):
            for sz in (-1, 1):
                p.screw((x + sx * (f - 0.045 + 0.016), y0 + 0.03, z + sz * (f - 0.045 + 0.016)), Y, 0.013)
    if collar:
        yc = y0 + (y1 - y0) * collar
        w = w0 + (w1 - w0) * collar + 0.036
        p.box((x, yc, z), (w, 0.1, w), "safety", bevel=0.0, lv=2)
        p.box((x, yc + 0.075, z), (w - 0.012, 0.016, w - 0.012), "graphite_dark")
    for dx, dz in lights:
        f = on(b, (x + dx * (w0 + w1) / 4, 0, z + dz * (w0 + w1) / 4), (dx, 0, dz))
        lean = math.degrees(math.atan2((w0 - w1) / 2, y1 - y0))
        ya, yb = y0 + (y1 - y0) * (collar + 0.12), y0 + (y1 - y0) * (collar + 0.34)
        ym = (ya + yb) / 2
        t = (w0 - w1) / 2 * ((y0 + y1) / 2 - ym) / (y1 - y0)
        g = f.sub(trs((0, ym, t), (-lean, 0, 0)))
        g.light((-0.018, 0.018), (-(yb - ya) / 2, (yb - ya) / 2), 0.0)


# ------------------------------------------------------------------ instruments
def dial(b, c, r, axis=Z, rim="brass", red=7, depth=0.6, lv=1, face_lv=1):
    """Round gauge on `axis`: housing, face, bezel, nine marks (210 to -30 degrees), zones. Its needle: needle()."""
    f = on(b, c, axis)
    f.solid((0, 0, 0), Z, [(r * 0.8, -r * depth), (r * 1.1, -r * depth * 0.55), (r * 1.1, -r * 0.05)], "graphite", 24, lv=lv)
    f.solid((0, 0, 0), Z, [(r * 1.03, -r * 0.2 if b.tool.lod < 2 else -r * 0.4), (r * 1.03, 0.0)], "dial", 24, lv=face_lv)
    f.shell((0, 0, 0), Z, [(r * 0.97, -r * 0.12), (r * 1.18, -r * 0.12), (r * 1.18, r * 0.16), (r * 1.05, r * 0.22), (r * 0.97, r * 0.1)], rim, 24, lv=lv)
    if b.tool.lod:
        return
    for k in range(9):
        a = math.radians(210 - k * 30)
        long = k % 2 == 0
        f.box((math.cos(a) * r * (0.72 if long else 0.76), math.sin(a) * r * (0.72 if long else 0.76), 0.0), (r * (0.2 if long else 0.12), r * 0.05, 0.008),
              "red" if k >= red else "graphite_dark", rot=(0, 0, math.degrees(a)))
    for a0, a1, colour in ((208, 152, "leaf"), (148, 34, "hazard"), (30, -28, "red")):
        n = 4
        f.plate(arc(r * 0.93, a0, a1, n) + arc(r * 0.87, a1, a0, n), -0.004, 0.005, colour)


def needle(part, c, r, axis=Z, angle=90.0, colour="red"):
    """Needle of a dial, pointing at `angle` (axis frame, 90 = up) in the rest pose; pivot = c."""
    f = Form(part, axis_frame(Vector(c), Vector(axis)) @ Matrix.Rotation(math.radians(angle), 4, 'Z'))
    f.plate([(-r * 0.26, -r * 0.07), (r * 0.6, -r * 0.03), (r * 0.8, 0.0), (r * 0.6, r * 0.03), (-r * 0.26, r * 0.07)], 0.012, 0.012 + r * 0.05, colour, lv=1)
    f.solid((0, 0, 0), Z, [(r * 0.12, -0.006), (r * 0.12, 0.014 + r * 0.09), (r * 0.07, 0.014 + r * 0.13)], "graphite_dark", 10)


def wheel(part, c, axis, r, colour="safety", spokes=4, grip=True, lv=1):
    """Hand wheel round `axis`: rim, hub, spokes, crank grip. Pivot = c."""
    f = on(part, c, axis)
    f.torus((0, 0, 0), Z, r * 0.92, r * 0.09, colour, 24, 6, lv=lv)
    f.solid((0, 0, 0), Z, [(r * 0.2, -r * 0.16), (r * 0.2, r * 0.12), (r * 0.12, r * 0.2)], "graphite", 12, lv=lv)
    for k in range(spokes):
        a = 2 * math.pi * (k + 0.5) / spokes
        f.rod((math.cos(a) * r * 0.15, math.sin(a) * r * 0.15, 0), (math.cos(a) * r * 0.92, math.sin(a) * r * 0.92, 0), r * 0.055, colour, 6, lv=lv)
    if grip:
        f.solid((r * 0.92, 0, r * 0.05), Z, [(r * 0.05, 0), (r * 0.085, r * 0.12), (r * 0.085, r * 0.42), (r * 0.05, r * 0.48)], "graphite_dark", 8)


def valve(b, c, run, stem, rp, h, colour="safety_dark"):
    """Gate valve on a pipe of radius rp: barrel along `run`, bonnet and spindle along `stem`; returns the centre of its wheel."""
    p = pen(b)
    c, u, s = Vector(c), Vector(run).normalized(), Vector(stem).normalized()
    p.solid(c - u * rp * 1.5, u, [(rp * 1.2, 0), (rp * 1.5, rp * 0.6), (rp * 1.62, rp * 1.5), (rp * 1.5, rp * 2.4), (rp * 1.2, rp * 3.0)], colour, 16, lv=1)
    for e in (-1, 1):
        p.flange(c + u * e * rp * 1.75, u, rp, "graphite", 0.022, 8, lv=0)
    p.solid(c, s, [(rp * 1.02, rp), (rp * 1.02, rp * 1.75), (rp * 1.3, rp * 1.8), (rp * 1.3, rp * 2.1), (rp * 0.62, rp * 2.3), (rp * 0.5, h - rp * 0.75), (rp * 0.32, h - rp * 0.6)],
            "graphite", 14, lv=1)
    p.screws(c + s * rp * 2.1, s, rp * 1.12, 6, 0.01)
    p.rod(c + s * rp * 2, c + s * (h + 0.03), rp * 0.2, "chrome", 8)
    return tuple(c + s * h)


def lens(r, body, name, c, axis, radius, collar, speed, hint, glow="glow_cyan", depth=0.18, closed=True, signal="working"):
    """Tractor beam port: housing on `body` (centre of its face = c), glowing throat and the free running lens ring `name`."""
    f = on(body, c, axis)
    R, D = radius, depth
    f.shell((0, 0, 0), Z, [(R * 0.86, -D), (R * 1.12, -D), (R * 1.24, -D * 0.72), (R * 1.24, -D * 0.3), (R * 1.08, 0.0), (R * 0.92, 0.0), (R * 0.86, -D * 0.2)], "graphite", 28, lv=2)
    f.shell((0, 0, 0), Z, [(R * 1.18, -D * 0.66), (R * 1.31, -D * 0.62), (R * 1.31, -D * 0.42), (R * 1.18, -D * 0.38)], collar, 28, lv=1)
    if closed:
        f.solid((0, 0, 0), Z, [(R * 0.95, -D * 0.98), (R * 0.95, -D * 0.84)], "graphite_dark", 20, lv=1)
        f.solid((0, 0, 0), Z, [(R * 0.34, -D * 0.9), (R * 0.34, -D * 0.74), (R * 0.2, -D * 0.6)], glow, 16, lv=1)
    f.shell((0, 0, 0), Z, [(R * 0.8, -D * 0.72), (R * 0.9, -D * 0.72), (R * 0.9, -D * 0.6), (R * 0.8, -D * 0.6)], glow, 24, lv=1)
    if body.tool.lod == 0:
        for k in range(6):
            a = 2 * math.pi * (k + 0.5) / 6
            f.box((math.cos(a) * R * 1.2, math.sin(a) * R * 1.2, -D * 0.52), (R * 0.32, R * 0.2, D * 0.62), "steel_mid", rot=(0, 0, math.degrees(a)))
    part = move(r, name, c, body, "Spin", axis, speed, signal, hint)
    q = on(part, c, axis)
    q.shell((0, 0, 0), Z, [(R * 0.62, -D * 0.42), (R * 0.78, -D * 0.42), (R * 0.78, D * 0.04), (R * 0.68, D * 0.12), (R * 0.62, D * 0.02)], "steel_light", 24, lv=1)
    for k in range(3):
        g = q.sub(Matrix.Rotation(2 * math.pi * k / 3, 4, 'Z'))
        g.plate([(R * 0.7, -R * 0.16), (R * 0.7, R * 0.16), (R * 0.36, R * 0.05), (R * 0.36, -R * 0.05)], -D * 0.3, -D * 0.1, collar, lv=1)
        g.box((R * 0.72, 0, D * 0.09), (R * 0.07, R * 0.2, 0.02), glow)
    return part


def fan(r, body, part, c, axis, R, blades=6, depth=0.16, housing="steel_mid", collar="safety", flip=1):
    """Axial fan whose hub stands at c; the housing reaches depth * 0.6 behind and 0.5 in front of it. `part` = the rotor part."""
    f = on(body, c, axis)
    a, e = -depth * 0.6, depth * 0.5
    f.shell((0, 0, 0), Z, [(R + 0.018, a), (R + 0.09, a), (R + 0.09, e * 0.4), (R + 0.05, e), (R + 0.018, e)], housing, 24, lv=2)
    f.solid((0, 0, 0), Z, [(R + 0.035, a + 0.006), (R + 0.035, a + 0.026)], "graphite_dark", 20, lv=1)
    f.shell((0, 0, 0), Z, [(R + 0.034, e * 0.7), (R + 0.105, e * 0.1), (R + 0.105, e * 0.4), (R + 0.06, e + 0.014), (R + 0.034, e + 0.014)], collar, 24, lv=1)
    if body.tool.lod == 0:
        for k in range(3):
            t = math.radians(60 * k + 15)
            d = Vector((math.cos(t), math.sin(t), 0)) * (R + 0.045)
            w = e * 0.82 + (k - 1) * 0.004
            f.rod(-d + Vector((0, 0, w)), d + Vector((0, 0, w)), 0.007, "iron", 5)
        f.torus((0, 0, e * 0.82), Z, R * 0.52, 0.009, "iron", 16, 4)
    f.rod((0, 0, a + 0.02), (0, 0, -depth * 0.22), R * 0.13, "graphite", 8)
    q = on(part, c, axis)
    q.solid((0, 0, 0), Z, [(R * 0.22, -depth * 0.26), (R * 0.22, depth * 0.1), (R * 0.12, depth * 0.24)], "safety", 12, lv=1)
    for k in range(blades):
        g = q.sub(Matrix.Rotation(2 * math.pi * k / blades, 4, 'Z'))
        secs = []
        for rr, half, t in ((R * 0.17, R * 0.12, 42 * flip), (R * 0.96, R * 0.22, 24 * flip)):
            t = math.radians(t)
            du, dw = math.cos(t) * half, math.sin(t) * half
            nu, nw = -math.sin(t) * 0.006, math.cos(t) * 0.006
            secs.append([(rr, -du - nu, dw - nw), (rr, du - nu, -dw - nw), (rr, du + nu, -dw + nw), (rr, -du + nu, dw + nw)])
        g.loft(secs, "steel_light", lv=1)


def cage(b, foot, R, h, wire=0.008):
    """Guard of a lamp: two arches at right angles, one passing over the other."""
    x, y, z = foot
    for k in range(2):
        c, s = d2(45 + 90 * k)
        t = h + k * wire * 3
        b.hose([(x - c * R, y, z - s * R), (x - c * R, y + t, z - s * R), (x + c * R, y + t, z + s * R), (x + c * R, y, z + s * R)], wire, "graphite", R * 0.75, 5, lv=0)


def beacon(r, body, foot, name, code=False, speed=200, signal="working"):
    """Warning beacon: foot (sinks 8 mm) and cage on `body`, glowing reflector as its own part, 0.3 m tall."""
    x, y, z = foot
    b = pen(body)
    b.solid((x, y - 0.008, z), Y, [(0.12, 0), (0.12, 0.045), (0.085, 0.07), (0.085, 0.1)], "graphite", 14, lv=1)
    b.screws((x, y + 0.037, z), Y, 0.103, 4, 0.011, phase=0.5)
    cage(b, (x, y + 0.02, z), 0.1, 0.27)
    pivot = (x, y + 0.1, z)
    p = coded(r, name, pivot, body) if code else move(r, name, pivot, body, "Spin", Y, speed, signal, "beacon reflector turns while the building works")
    q = pen(p)
    q.solid((x, y + 0.075, z), Y, [(0.03, 0), (0.03, 0.03), (0.062, 0.04), (0.062, 0.16), (0.035, 0.19)], "glow_amber", 12, lv=2)
    pts = arc(0.079, -65, 65, 4) + arc(0.05, 65, -65, 2)
    Form(p, Matrix.Translation((x, y + 0.13, z)) @ PLAN).plate(pts, 0.0, 0.09, "chrome", lv=0)
    return p


def lamp(r, body, foot, R=0.13):
    """Statuslampe (white, tinted by the game) on a collar whose foot stands at `foot` (sinks 8 mm); 0.42 m tall."""
    x, y, z = foot
    b = pen(body)
    b.solid((x, y - 0.008, z), Y, [(0.09, 0), (0.09, 0.03), (R + 0.05, 0.05), (R + 0.05, 0.1), (R + 0.02, 0.13)], "graphite", 16, lv=2)
    b.shell((x, y, z), Y, [(R + 0.03, 0.055), (R + 0.062, 0.055), (R + 0.062, 0.082), (R + 0.03, 0.082)], "safety", 16)
    cage(b, (x, y + 0.1, z), R + 0.034, 0.34, 0.009)
    p = r.part("Statuslampe", pivot=(x, y + 0.26, z), parent=body)
    pen(p).solid((x, y + 0.115, z), Y, [(R, 0), (R + 0.012, 0.06), (R + 0.012, 0.18), (R - 0.03, 0.26), (0.045, 0.295)], "lamp", 16, lv=2)
    return p


def dish(r, body, foot, R, yaw, nod, h=0.2):
    """Aerial: turntable on `body`, fork (Antenne, yaws about y) and bowl (Antennenschuessel, nods about x)."""
    x, y, z = foot
    b = pen(body)
    b.solid((x, y - 0.008, z), Y, [(0.104, 0), (0.104, 0.03), (0.064, 0.03), (0.056, 0.05)], "graphite", 14, lv=1)
    b.screws((x, y + 0.022, z), Y, 0.085, 5, 0.009)
    fork = move(r, "Antenne", (x, y + 0.05, z), body, "Turn", Y, yaw, "swing", "aerial looks to and fro while the building works", 1)
    q = pen(fork)
    q.solid((x, y + 0.036, z), Y, [(0.05, 0), (0.05, 0.03), (0.034, 0.05)], "steel_mid", 12, lv=1)
    cheek, hy = R + 0.045, y + h
    q.box((x, y + 0.075, z), (2 * cheek + 0.05, 0.026, 0.05), "safety", lv=1)
    for s in (-1, 1):
        q.box((x + s * cheek, (y + 0.07 + hy + 0.03) / 2, z), (0.02, hy + 0.03 - y - 0.07, 0.042), "safety", lv=1)
        q.rod((x + s * (cheek - 0.004), hy, z), (x + s * (cheek + 0.02), hy, z), 0.018, "graphite", 8)
    bowl = move(r, "Antennenschuessel", (x, hy, z), fork, "Turn", X, nod, "swing", "bowl nods with its swing", 1)
    q = on(bowl, (x, hy, z), (0, 0.62, 0.78))
    o = -R * 0.22
    q.shell((0, 0, o), Z, [(0.004, -0.012), (R * 0.5, 0.0), (R, R * 0.32), (R * 0.97, R * 0.37), (R * 0.48, R * 0.07), (0.004, 0.006)], "steel_light", 24, lv=1)
    q.solid((0, 0, o), Z, [(R * 0.2, -0.05), (R * 0.2, -0.006), (R * 0.1, 0.012)], "graphite", 10, lv=1)
    q.rod((0, 0, o), (0, 0, o + R * 0.75), 0.007, "chrome", 6)
    q.solid((0, 0, o + R * 0.72), Z, [(0.012, 0), (0.024, 0.01), (0.024, 0.03), (0.01, 0.042)], "glow_cyan", 8)
    for s in (-1, 1):
        q.rod((s * R * 0.86, 0, 0), (s * (cheek + 0.004), 0, 0), 0.012, "iron", 6)
    return fork, bowl


def sight_glass(r, body, foot, height, R=0.06):
    """Sight glass facing +z: socket and head clamps on a back rail, scale, guard rods; the column Fuellstand (code: scaled along
    y by the fill) stands on the socket."""
    x, y, z = foot
    b = pen(body)
    top = y + height
    b.box((x, (y + top) / 2, z - R * 2.1), (R * 2.6, height + 0.16, 0.05), "steel_deep", bevel=0.0, lv=1)
    for yy, h in ((y - 0.05, 0.1), (top - 0.04, 0.1)):
        b.box((x, yy + h / 2, z - R * 0.6), (R * 3.0, h, R * 3.4), "graphite", lv=1)
        b.box((x, yy + h / 2, z + R * 1.16), (R * 1.6, h * 0.4, 0.012), "safety")
    for s in (-1, 1):
        b.rod((x + s * R * 1.32, y, z + R * 0.55), (x + s * R * 1.32, top, z + R * 0.55), 0.009, "chrome", 6)
    f = front(body, z - R * 2.1 + 0.025)
    for k in range(1, 10):
        long = k % 3 == 0
        yy = y + 0.05 + (height - 0.1) * k / 10
        f.span((x - R * 1.26, x - R * (0.5 if long else 0.85)), (yy - 0.005, yy + 0.005), (-0.004, 0.008), "safety" if long else "dial")
    level = coded(r, "Fuellstand", (x, y + 0.05, z), body)
    pen(level).solid((x, y + 0.045, z), Y, [(R, 0), (R, height - 0.11)], "glow_cyan", 12, lv=2)
    return level


def marks(r, body, c, count, z, step=0.26, size=(0.2, 0.17)):
    """Level marks Stufe1..n: orange plates with chevrons side by side in a dark frame on the surface z (facing +z)."""
    x, y = c
    w, h = size
    f = front(body, z)
    half = (count - 1) * step / 2 + w / 2 + 0.025
    f.span((x - half, x + half), (y - h / 2 - 0.025, y + h / 2 + 0.025), (-0.012, 0.01), "graphite_dark", lv=1)
    f.frame((x - half - 0.014, x + half + 0.014), (y - h / 2 - 0.039, y + h / 2 + 0.039), (-0.008, 0.022), 0.02, "steel_mid")
    for i in range(count):
        px = x + (i - (count - 1) / 2) * step
        q = front(r.part(f"Stufe{i + 1}", pivot=(px, y, z), parent=body), z)
        q.plate(cut_rect(px - w / 2, px + w / 2, y - h / 2, y + h / 2, 0.025), 0.003, 0.03, "safety", lv=1)
        for k in range(i + 1):
            q.chevron((px, y + (k - i / 2) * 0.05), 0.055, (0.022, 0.04), "hazard")


def console(r, body, cx, z1, width, colour, anchor, screen="chart", glow="glow_cyan", hood=True, columns=3, lid=(-0.68, 0.22)):
    """Operating desk facing +z whose front edge is z1: body with a foot recess, cheeks, front flap, 45 degree panel with screen,
    keys and levers, and the cover Pultklappe that folds up for a player at the desk (signal door). Returns the panel pen."""
    s = side(body, cx)
    hw = width / 2
    prof = [(z1 - 0.42, 0.234), (z1 - 0.07, 0.234), (z1 - 0.07, 0.36), (z1, 0.44), (z1, 0.84), (z1 - 0.2, 1.04), (z1 - 0.42, 1.04)]
    s.plate(prof, -hw + 0.02, hw - 0.02, "steel_mid", 0.012, lv=2)
    cheek = [(z1 - 0.445, 0.232), (z1 - 0.03, 0.232), (z1 - 0.03, 0.34), (z1 + 0.03, 0.41), (z1 + 0.03, 0.865), (z1 - 0.185, 1.08), (z1 - 0.445, 1.08)]
    for e in (-1, 1):
        s.plate(cheek, *sorted((e * (hw - 0.028), e * (hw + 0.012))), "safety", 0.008, lv=2)
    f = front(body, z1)
    f.span((cx - hw + 0.06, cx + hw - 0.06), (0.77, 0.815), (-0.008, 0.012), "graphite_dark")
    f.span((cx - hw + 0.08, cx + hw - 0.08), (0.782, 0.803), (0.004, 0.022), glow)
    # the panel: u across, v up the slope (0 .. 0.283), w outwards
    q = Form(body, bone_frame((cx, 0.84, z1), X, Vector((0, 1, -1)).normalized(), Vector((0, 1, 1)).normalized()))
    q.span((-hw + 0.045, hw - 0.045), (0.012, 0.27), (-0.012, 0.01), "graphite", lv=1)
    q.frame((-hw * 0.62, hw * 0.16), (0.03, 0.252), (0.002, 0.024), 0.014, "steel_mid")
    q.span((-hw * 0.62 + 0.008, hw * 0.16 - 0.008), (0.038, 0.244), (0.005, 0.015), "screen", lv=1)
    if screen == "chart":
        for k in range(5):
            h = (0.06, 0.12, 0.085, 0.15, 0.1)[k]
            u = -hw * 0.54 + k * hw * 0.125
            q.span((u, u + hw * 0.075), (0.058, 0.058 + h), (0.008, 0.021), "glow_amber" if k == 3 else glow)
    for k in range(6):
        if k % 3 >= columns:
            continue
        u, v = hw * 0.32 + (k % 3) * hw * 0.17, 0.06 + (k // 3) * 0.06
        q.span((u - hw * 0.055, u + hw * 0.055), (v - 0.019, v + 0.019), (0.004, 0.026), ("safety", "steel_light", "leaf", "steel_light", "red", "petrol")[k])
    p = pen(body)
    p.box((cx, 1.05, z1 - 0.33), (width - 0.12, 0.05, 0.1), "graphite", lv=1)
    if hood:
        # cover over the panel: hinged at the rear edge, folds up like the lid of a piano
        hy, hz = 1.088, z1 - 0.252
        leaf = move(r, "Pultklappe", (cx, hy, hz), body, "Turn", X, -108, "door", "cover of the screen folds up for a player at the desk", 3)
        g = Form(leaf, bone_frame((cx, hy, hz), X, Vector((0, -0.62, 1)).normalized(), Vector((0, 1, 0.62)).normalized()))
        a, e = hw * lid[0], hw * lid[1]
        g.span((a, e), (0.018, 0.2), (0.006, 0.018), "steel_light", lv=1)
        g.span((a + 0.03, e - 0.03), (0.15, 0.18), (0.012, 0.026), "safety")
        g.span(((a + e) / 2 - 0.05, (a + e) / 2 + 0.05), (0.196, 0.222), (0.002, 0.022), "graphite")
        for u in (a + 0.07, e - 0.07):
            g.span((u - 0.03, u + 0.03), (-0.004, 0.05), (0.002, 0.012), "graphite")
        g.rod((a, 0, 0), (e, 0, 0), 0.011, "iron", 8)
        for u in (a - 0.012, e + 0.012):
            p.box((cx + u, 1.072, hz), (0.016, 0.06, 0.036), "graphite")
    r.anchor("Bedienpult", anchor, body)
    return q


def ladder(b, x, z0, z1, y0, y1, rungs=0.27, s=1):
    """Ladder in the plane x (climbed from outside): stiles, rungs, wall brackets towards -s."""
    p = pen(b)
    for z in (z0, z1):
        p.rod((x, y0 - 0.006, z), (x, y1, z), 0.018, "safety", 8, lv=1)
    n = int((y1 - y0 - 0.1) / rungs)
    for k in range(n):
        y = y0 + 0.2 + k * rungs
        p.rod((x, y, z0), (x, y, z1), 0.011, "steel_mid", 6)


# ------------------------------------------------------------------ units of the two material buildings
def lump(q, c, r, colour, seed=0, lv=0):
    """Piece of ore: closed, faceted, the same for the same seed."""
    rnd = [((math.sin((seed * 37 + k) * 12.9898) * 43758.5453) % 1.0) for k in range(40)]
    n = 6
    rows, k = [], 0
    for w, f in ((-0.72, 0.62), (-0.1, 1.0), (0.6, 0.7)):
        row = []
        for i in range(n):
            a = 2 * math.pi * (i + w) / n
            s = r * f * (0.82 + 0.3 * rnd[k])
            row.append((c[0] + math.cos(a) * s, c[1] + r * (w + 0.16 * (rnd[k + 20] - 0.5)), c[2] + math.sin(a) * s))
            k += 1
        rows.append(row)
    q.loft(rows, colour, lv=lv)


def signal(r, body, foot, name, glow, collar, speed=240):
    """Small outlet lamp: foot and cap on `body`, a turning coloured reflector as its own part, 0.2 m tall."""
    x, y, z = foot
    b = pen(body)
    b.solid((x, y - 0.008, z), Y, [(0.085, 0), (0.085, 0.034), (0.06, 0.05)], "graphite", 12, lv=1)
    b.shell((x, y, z), Y, [(0.07, 0.004), (0.098, 0.004), (0.098, 0.02), (0.07, 0.02)], collar, 14)
    for k in range(3):
        c, s = d2(120 * k + 30)
        b.rod((x + c * 0.074, y + 0.018, z + s * 0.074), (x + c * 0.074, y + 0.19, z + s * 0.074), 0.006, "graphite", 5, lv=1)
    b.solid((x, y + 0.184, z), Y, [(0.084, 0), (0.084, 0.014), (0.05, 0.03)], "graphite", 12, lv=1)
    p = move(r, name, (x, y + 0.05, z), body, "Spin", Y, speed, "working", "signal lamp of the outlet turns while the building works")
    q = pen(p)
    q.solid((x, y + 0.052, z), Y, [(0.03, 0), (0.046, 0.012), (0.046, 0.108), (0.03, 0.12)], glow, 10, lv=1)
    Form(p, Matrix.Translation((x, y + 0.062, z)) @ PLAN).plate(arc(0.06, -60, 60, 4) + arc(0.04, 60, -60, 2), 0.0, 0.09, "chrome")
    return p


def hologram(r, body, foot, glow="glow_cyan", speed=30, size=0.075):
    """Projector on `body` with a floating wire cube round a small core (light, no body)."""
    x, y, z = foot
    b = pen(body)
    b.solid((x, y - 0.008, z), Y, [(0.075, 0), (0.075, 0.03), (0.052, 0.045)], "graphite", 14, lv=1)
    b.solid((x, y + 0.03, z), Y, [(0.036, 0), (0.036, 0.016)], glow, 12)
    h = (x, y + 0.2, z)
    p = move(r, "Hologramm", h, body, "Spin", Y, speed, "power", "picture of the material turns above the desk")
    q = pen(p)
    s = size
    for i in (-1, 1):
        for k in (-1, 1):
            for e in (-1, 1):
                q.box((x + i * s, h[1] + k * s, z + e * s), (0.02, 0.02, 0.02), glow, lv=1)
            q.box((x, h[1] + i * s, z + k * s), (2 * s - 0.01, 0.009, 0.009), glow, lv=1)
            q.box((x + i * s, h[1], z + k * s), (0.009, 2 * s - 0.01, 0.009), glow, lv=1)
            q.box((x + i * s, h[1] + k * s, z), (0.009, 0.009, 2 * s - 0.01), glow, lv=1)
    return p


def pillar(r, body, x0, x1, z0, z1, top, zeiger, small, colour="steel_deep"):
    """Instrument pillar facing +z: fill gauge (Zeiger0, code) above, drive gauge (Messzeiger0) below, lamps and a flap."""
    b, q = pen(body), plan(body)
    xm = (x0 + x1) / 2
    q.plate(cut_rect(x0 - 0.04, x1 + 0.04, z0 - 0.04, z1 + 0.04, 0.04), 0.234, 0.28, "graphite", lv=1)
    q.plate(cut_rect(x0, x1, z0, z1, 0.035), 0.232, top, colour, 0.012, lv=2)
    q.plate(cut_rect(x0 - 0.018, x1 + 0.018, z0 - 0.018, z1 + 0.018, 0.04), top - 0.02, top + 0.035, "safety", lv=1)
    f = front(body, z1)
    f.frame((x0 + 0.03, x1 - 0.03), (small - 0.16, top - 0.05), (-0.006, 0.01), 0.014, "steel_mid")
    r0 = min(0.15, (x1 - x0) / 2 - 0.075)
    dial(body, (xm, zeiger, z1 + r0 * 0.3), r0, Z, "steel_light", 8)
    needle(coded(r, "Zeiger0", (xm, zeiger, z1 + r0 * 0.3), body), (xm, zeiger, z1 + r0 * 0.3), r0)
    r1 = r0 * 0.62
    c = (xm, small, z1 + r1 * 0.3)
    dial(body, c, r1, Z, "brass")
    needle(move(r, "Messzeiger0", c, body, "Turn", Z, -150, "power", "power gauge of the pillar", 2), c, r1, Z, 210)
    f.flap((x0 + 0.06, x1 - 0.06), (0.42, small - 0.24), 0.0, "steel_mid")
    for k in range(3):
        f.span((x0 + 0.075 + k * 0.05, x0 + 0.105 + k * 0.05), (small - 0.205, small - 0.185), (-0.004, 0.014), ("glow_cyan", "glow_amber", "glow_cyan")[k])
