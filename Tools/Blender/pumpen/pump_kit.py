"""Planet Harvest · pump kit (Blender 5.1, headless), a thin layer on Tools/Blender/roboter/robot_kit.py.

The five water buildings (shore pump, floating pump, suction tower, ball tank, pump hub) are grid buildings AND moving
machines, so they follow both conventions:

  * building (Editor/BuildingModelImport.cs, Buildings/BuildingModels.cs): origin = footprint centre at the foot, +z =
    operating side, footprint = catalogue cells x 2 m; "COL_Box_*" = box collider proxies (level 0 only, never drawn);
    anchors "Bedienpult" (console), "Port_Out" (where a chain hopper is fed) and "Port_In" (ball tank); the part
    "Statuslampe" is white and tinted by the game; "Stufe1".."StufeN" are the level marks.
  * machine (Editor/RobotModelImport.cs): three levels of detail in one FBX ("<Part>__L1", "__L2" below the part), every
    moving part is an object of its own with rest rotation identity and its pivot on the axis; the game moves them by
    code (Buildings/PumpRig.cs), there are no clips.

------------------------------------------------------------------ MOTION CONTRACT (Assets/_Game/Buildings/PumpRig.cs)
Unity space: metres, x right, y up, z forward. All parts are optional; i counts from 0.

  Schwungrad{i}      flywheel on the crankshaft, spins about x by the crank angle
  Kolben{i}          crosshead above the crankshaft, slides along y. Crank radius and rod length are RIG["crank"] and
                     RIG["rod"]; odd pistons run half a turn later. Rest pose = crank angle 0: even pistons at the top,
                     odd ones at the bottom, all rods vertical.
  Pleuel{i}          connecting rod, child of Kolben{i}, pivot = crosshead pin; swings about x so its lower eye follows
                     the crank pin
  Turbine{i}         rotor, spins about y
  Kuehlluefter{i}    fan, spins about y
  Warnleuchte        beacon reflector, spins about y
  Regler             flyball governor, spins about y; Reglerarm{i} = its arms (children), swing out about z
  Schlauchtrommel    hose reel, turns about x
  Ventilrad{i}       hand wheel facing +z, turns about z
  Zeiger{i}          gauge needle facing +z, turns about z. Rest pose = middle of the scale (pointing up);
                     +120 degrees = zero, -120 degrees = full
  Fuellstand         column in the sight glass, pivot at its foot, scaled along y by the tank's fill
  Schwimmer          float on the level rail, slides up along y by fill x RIG["float"]
  Stelze{i}          outrigger of the floating pump, pivot at the deck edge; swings about x by 180 degrees to stand on
                     the bed (outward: +180 for legs with z > 0, -180 for the others)
  Saugrohr{i}        telescopic suction pipe of the tower, children of each other, each slides down along y by up to
                     RIG["telescope"]; Saugkopf = the nozzle (child of the last one)
  Saugarm            suction spout of the shore pump, pitches about x (positive = down to the water)
  Ausleger           jib of the suction tower, yaws about y towards the intake (rest pose: pointing along -z)

RIG numbers go into the manifest; PumpRig carries the same table and an EditMode test compares both.
"""
import math
import os
import sys
from types import SimpleNamespace

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "roboter")))

import bpy  # noqa: E402
from mathutils import Matrix, Quaternion, Vector  # noqa: E402

import robot_kit as R  # noqa: E402
from robot_kit import K, axis_frame, circle, hexc, rounded_path, rounded_rect, trs  # noqa: E402,F401

COLLIDER = "COL_Box_"
X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)

K.PALETTE.update({
    "tank": (hexc("#E4E2DC"), K.PAINTED),
    "tank_shade": (hexc("#C2C1BC"), K.PAINTED),
    "aqua": (hexc("#2E86B8"), K.PAINTED),
    "aqua_dark": (hexc("#1F5F86"), K.PAINTED),
    "water": (hexc("#35B4E6"), K.GLASS),
    "dial": (hexc("#EFE9DA"), K.PAINTED),
    "brass": (hexc("#C9A24A"), K.METAL),
    "deck": (hexc("#565B63"), K.PAINTED),
    "white": ((0.98, 0.98, 0.98), K.PAINTED),
})


class Pump(R.Robot):
    """One water building. The module's build(r) declares parts, anchors and colliders."""

    def __init__(self, mod):
        super().__init__(mod.NAME, "Buildings", mod.DESCRIPTION, mod.SIZE)
        self.footprint = mod.FOOTPRINT
        self.height = mod.HEIGHT

    def collider(self, name, pos, size):
        """Box collider proxy (level 0 only)."""
        if self.lod:
            return
        p = self.part(COLLIDER + name, pivot=pos)
        p.add(K.geo_box(), trs(pos, (0, 0, 0), size), "graphite", 0.0, keep=True)

    @staticmethod
    def _proxy(name):
        return name.startswith(COLLIDER)

    def build_levels(self, build):
        for lod in range(len(R.LEVELS)):
            self.lod = lod
            self.parts = []
            build(self)
            for p in self.parts:
                p.finish()
            bpy.context.view_layer.update()
            # Collider proxies neither receive nor cast baked occlusion.
            K.bake_surface(SimpleNamespace(parts=[p for p in self.parts
                                                  if len(p.obj.data.polygons) > 0 and not self._proxy(p.name)]), self.reach)
            self.levels.append(self.parts)
        main = {p.name: p for p in self.levels[0]}
        for lod in (1, 2):
            objs = {p.name: p.obj for p in self.levels[lod]}
            for obj in objs.values():
                obj.parent = None
            for name, obj in objs.items():
                owner = main[name].obj
                if len(obj.data.polygons) == 0:
                    bpy.data.objects.remove(obj)
                    continue
                obj.parent = owner
                obj.matrix_parent_inverse = Matrix.Identity(4)
                obj.location = (0, 0, 0)
                obj.rotation_quaternion = Quaternion()
                obj.name = f"{name}__L{lod}"
                obj.data.name = obj.name
        self.lod = 0
        self.parts = self.levels[0]
        for p in self.parts:
            p.obj.name = p.name
            p.obj.data.name = p.name
        for name, point, parent in self.anchors:
            owner = main[parent]
            o = bpy.data.objects.new(name, None)
            o.empty_display_size = self.size * 0.03
            self.collection.objects.link(o)
            o.parent = owner.obj
            o.location = K.B(point) - K.B(owner.pivot)
        bpy.context.view_layer.update()
        self.show_level(0)
        return self

    def show_level(self, level):
        super().show_level(level)
        for o in self.collection.objects:
            if o.type == 'MESH' and self._proxy(o.name):
                o.hide_render = True

    def visible_bounds(self):
        """Bounds in Unity space without the collider proxies."""
        lo, hi = [1e9] * 3, [-1e9] * 3
        for p in self.parts:
            if self._proxy(p.name):
                continue
            o = p.obj
            for v in o.data.vertices:
                w = o.matrix_world @ v.co
                u = (w.x, w.z, w.y)
                for i in range(3):
                    lo[i], hi[i] = min(lo[i], u[i]), max(hi[i], u[i])
        return lo, hi

    def bounds(self):
        return self.visible_bounds()

    def slide(self, offsets):
        """Preview offsets {part: (dx, dy, dz)} in Unity space on top of the rest pose ({} = rest)."""
        for p in self.parts:
            parent = p.parent.pivot if p.parent else (0, 0, 0)
            p.obj.location = K.B(p.pivot) - K.B(parent)
        for name, d in offsets.items():
            self.obj(name).location = self.obj(name).location + K.B(d)
        bpy.context.view_layer.update()

    def stretch(self, name, factor):
        """Preview scale along Unity y."""
        self.obj(name).scale = (1, 1, factor)
        bpy.context.view_layer.update()

    def write(self, module, rig):
        old = R.HERE
        R.HERE = HERE
        try:
            fbx = super().write(module)
        finally:
            R.HERE = old
        import json
        path = os.path.join(HERE, "manifest", self.name + ".json")
        with open(path, encoding="utf-8") as fh:
            entry = json.load(fh)
        entry["footprint"] = list(self.footprint)
        entry["height"] = self.height
        entry["rig"] = rig
        entry["parts"] = {k: v for k, v in entry["parts"].items() if not self._proxy(k)}
        entry["colliders"] = [p.name for p in self.parts if self._proxy(p.name)]
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(entry, fh, indent=1, ensure_ascii=False)
            fh.write("\n")
        return fbx


def check(r, mod):
    """Contract violations of a water building (empty = fine)."""
    bad = []
    parts = {p.name: p for p in r.parts}
    anchors = {n for n, _, _ in r.anchors}
    for name in ("Statuslampe",) + tuple(mod.PARTS):
        if name not in parts:
            bad.append(f"part {name} missing")
    for name in ("Bedienpult",) + (() if getattr(mod, "NO_PORT", False) else ("Port_Out",)) + tuple(getattr(mod, "ANCHORS", ())):
        if name not in anchors:
            bad.append(f"anchor {name} missing")
    for i in range(1, mod.LEVELS + 1):
        if f"Stufe{i}" not in parts:
            bad.append(f"level mark Stufe{i} missing")
    if not any(Pump._proxy(n) for n in parts):
        bad.append("no collider proxy")
    k = 0
    while f"Pleuel{k}" in parts:
        if parts[f"Pleuel{k}"].parent is None or parts[f"Pleuel{k}"].parent.name != f"Kolben{k}":
            bad.append(f"Pleuel{k} must hang below Kolben{k}")
        k += 1
    lo, hi = r.visible_bounds()
    hx, hz, margin = r.footprint[0] / 2, r.footprint[1] / 2, 0.08
    if lo[0] < -hx - margin or hi[0] > hx + margin:
        bad.append(f"x {lo[0]:.3f}..{hi[0]:.3f} leaves the footprint of {r.footprint[0]} m")
    if lo[2] < -hz - margin or hi[2] > hz + margin:
        bad.append(f"z {lo[2]:.3f}..{hi[2]:.3f} leaves the footprint of {r.footprint[1]} m")
    if lo[1] < -0.04:
        bad.append(f"reaches {lo[1]:.3f} m below the foot")
    if hi[1] > r.height + margin or hi[1] < 2.5:
        bad.append(f"top at {hi[1]:.3f} m, the rules assume {r.height} m")
    return bad


# ------------------------------------------------------------------ shapes (every one thins out on the lower levels)
THIN = (0.0, 0.05, 0.22)      # per level: shapes whose second largest extent is smaller are dropped


def put(p, geo, m, color, b=0.0, angle=45.0, seg=1, keep=False):
    lod = p.tool.lod
    if lod and not keep:
        pts = [m @ Vector(v) for v in geo[0]] if m is not None else [Vector(v) for v in geo[0]]
        if sorted(max(q[i] for q in pts) - min(q[i] for q in pts) for i in range(3))[1] < THIN[lod]:
            return
    p.add(geo, m, color, 0.0 if lod else b, angle, seg, True)


def bx(p, pos, size, color, rot=(0, 0, 0), b=None, keep=False, m=None):
    b = min(min(size) * 0.2, 0.02) if b is None else b
    put(p, K.geo_box(), (m if m is not None else Matrix.Identity(4)) @ trs(pos, rot, size), color, b, 45.0, 1, keep)


def cy(p, base, axis, r, length, color, n=20, r1=None, b=0.0, keep=False):
    """Cylinder from `base` along `axis`."""
    put(p, K.geo_cyl_z(r, 0, length, p._n(n), r1), axis_frame(base, axis), color, b, 45.0, 1, keep)


def rg(p, base, axis, r_in, r_out, length, color, n=24, b=0.0, keep=False):
    put(p, K.geo_ring_z(r_in, r_out, 0, length, p._n(n)), axis_frame(base, axis), color, b, 45.0, 1, keep)


def lathe(p, base, axis, profile, color, n=24, keep=False):
    """Profile of (radius, distance along the axis)."""
    put(p, K.geo_lathe_z(profile, p._n(n)), axis_frame(base, axis), color, 0.0, 45.0, 1, keep)


def bar(p, a, b, r, color, n=10, keep=False):
    d = Vector(b) - Vector(a)
    cy(p, a, d, r, d.length, color, n, keep=keep)


def beam(p, a, b, w, h, color, keep=False):
    """Rectangular girder from a to b."""
    d = Vector(b) - Vector(a)
    m = axis_frame(a, d) @ trs((0, 0, d.length / 2), (0, 0, 0), (w, h, d.length))
    put(p, K.geo_box(), m, color, min(w, h) * 0.12, 45.0, 1, keep)


def ball(p, centre, r, color, n=20, squash=1.0, keep=False):
    steps = 10 if p.tool.lod == 0 else 6 if p.tool.lod == 1 else 4
    prof = [(r * math.sin(math.pi * i / steps), -r * squash * math.cos(math.pi * i / steps)) for i in range(steps + 1)]
    prof[0], prof[-1] = (0, -r * squash), (0, r * squash)
    lathe(p, centre, Y, prof, color, n, keep)


def dome(p, base, axis, r, rise, color, n=24, keep=False):
    """Dished end standing on `base`."""
    steps = 6 if p.tool.lod == 0 else 3
    prof = [(r, 0)] + [(r * math.cos(math.pi / 2 * i / steps), rise * math.sin(math.pi / 2 * i / steps)) for i in range(1, steps)] + [(0, rise)]
    lathe(p, base, axis, [(0, 0)] + prof, color, n, keep)


def pipe(p, points, r, color="tank_shade", bend=0.18, flanges=True, n=12, keep=False):
    """Round pipe through the points with flanges at both ends."""
    path = rounded_path(points, bend, 5 if p.tool.lod == 0 else 2)
    geo = K.geo_sweep(path, circle(r, p._n(n)))
    put(p, geo, None, color, keep=keep)
    if flanges:
        for end, nxt in ((points[0], points[1]), (points[-1], points[-2])):
            flange(p, end, Vector(nxt) - Vector(end), r)


def flange(p, pos, axis, r, color="graphite", bolts=6):
    a = Vector(axis).normalized()
    cy(p, tuple(Vector(pos) - a * 0.0), a, r * 1.45, max(0.03, r * 0.3), color, 16)
    if p.tool.lod == 0:
        p.bolts(tuple(Vector(pos) + a * max(0.03, r * 0.3)), tuple(a), r * 1.2, bolts, r * 0.14)


def handwheel(p, centre, r, color="safety", axis=Z):
    """Hand wheel around `axis` (default: facing +z); the part's pivot should be `centre`."""
    a = Vector(axis).normalized()
    c = Vector(centre)
    rg(p, tuple(c - a * r * 0.09), a, r * 0.82, r, r * 0.18, color, 20, keep=True)
    cy(p, tuple(c - a * r * 0.14), a, r * 0.22, r * 0.34, "graphite", 10, keep=True)
    m = axis_frame(centre, a)
    for k in range(4):
        ang = math.pi / 4 + k * math.pi / 2
        d = m.to_3x3() @ Vector((math.cos(ang), math.sin(ang), 0))
        bar(p, tuple(c + d * r * 0.15), tuple(c + d * r * 0.86), r * 0.07, color, 6)


def gauge(p, centre, r, axis=Z):
    """Dial facing `axis`: bezel, face and scale marks. The needle is a part of its own (needle())."""
    a = Vector(axis).normalized()
    c = Vector(centre)
    cy(p, tuple(c - a * r * 0.5), a, r * 1.12, r * 0.5, "graphite", 20)
    cy(p, tuple(c), a, r, r * 0.06, "dial", 20, keep=True)
    rg(p, tuple(c), a, r * 0.98, r * 1.14, r * 0.14, "brass", 20)
    if p.tool.lod == 0:
        m = axis_frame(centre, a)
        for k in range(9):
            ang = math.radians(210 - k * 30)
            d = m.to_3x3() @ Vector((math.cos(ang), math.sin(ang), 0))
            col = "safety" if k >= 7 else "graphite_dark"
            bar(p, tuple(c + d * r * 0.72 + a * r * 0.07), tuple(c + d * r * 0.92 + a * r * 0.07), r * 0.035, col, 4, keep=True)


def needle(p, centre, r, axis=Z):
    """Needle pointing up in the rest pose; pivot = centre."""
    a = Vector(axis).normalized()
    c = Vector(centre) + a * r * 0.12
    m = axis_frame(tuple(c), a)
    up = m.to_3x3() @ Vector((0, 1, 0))
    bar(p, tuple(c - up * r * 0.2), tuple(c + up * r * 0.82), r * 0.05, "safety", 4, keep=True)
    cy(p, tuple(c - a * r * 0.04), a, r * 0.13, r * 0.12, "graphite_dark", 8, keep=True)


def flywheel(p, centre, r, width, spokes=6, rim="safety", axis=X):
    """Spoked flywheel on `axis`; pivot = centre."""
    a = Vector(axis).normalized()
    c = Vector(centre)
    rg(p, tuple(c - a * width / 2), a, r * 0.8, r, width, rim, 32, b=width * 0.12, keep=True)
    rg(p, tuple(c - a * width * 0.3), a, r * 0.74, r * 0.82, width * 0.6, "graphite", 32, keep=True)
    cy(p, tuple(c - a * width * 0.7), a, r * 0.2, width * 1.4, "graphite", 14, keep=True)
    cy(p, tuple(c + a * width * 0.7), a, r * 0.1, width * 0.12, "chrome", 10)
    m = axis_frame(centre, a).to_3x3()
    for k in range(spokes):
        ang = 2 * math.pi * k / spokes
        d = m @ Vector((math.cos(ang), math.sin(ang), 0))
        beam(p, tuple(c + d * r * 0.16), tuple(c + d * r * 0.78), width * 0.5, r * 0.1, "graphite", keep=True)
    # counterweight opposite the crank pin (pin = +y in the rest pose)
    d = m @ Vector((0, -1, 0)) if abs(a.y) < 0.5 else m @ Vector((1, 0, 0))
    side = a.cross(d)
    for s in (-0.5, 0, 0.5):
        q = c + d * r * 0.58 + side * s * r * 0.5
        bx(p, tuple(q), (width * 0.9, r * 0.3, r * 0.26) if abs(a.x) > 0.5 else (r * 0.26, width * 0.9, r * 0.3), "iron")


def sight_glass(body, level, foot, height, r, axis=Z):
    """Sight glass in front of a tank: brackets and frame on `body`, the water column on `level` (pivot = foot)."""
    a = Vector(axis).normalized()
    f = Vector(foot)
    top = f + Vector((0, height, 0))
    for q in (f, top):
        bx(body, tuple(q - a * r * 1.4), (r * 3.2, r * 1.6, r * 3.4), "graphite")
    side = a.cross(Vector(Y)).normalized()
    for s in (-1, 1):
        bar(body, tuple(f + side * s * r * 1.25), tuple(top + side * s * r * 1.25), r * 0.22, "chrome", 6)
    bar(body, tuple(f - a * r * 0.9), tuple(top - a * r * 0.9), r * 0.5, "graphite_dark", 6)
    if body.tool.lod == 0:
        for k in range(1, 8):
            q = f + Vector((0, height * k / 8, 0)) + side * r * 1.25
            bx(body, tuple(q + side * r * 0.5), (r * 0.9, r * 0.14, r * 0.3) if abs(side.x) > 0.5 else (r * 0.3, r * 0.14, r * 0.9),
               "safety" if k in (2, 6) else "dial", keep=True)
    cy(level, tuple(f + Vector((0, r * 0.8, 0))), Y, r, height - r * 1.6, "glow_cyan", 12, keep=True)


def plinth(p, w, d, h=0.24, stripe=True):
    """Foundation slab with a chamfered rim, anchor bolts and hazard edges on the operating side."""
    bx(p, (0, h * 0.4, 0), (w, h * 0.8, d), "graphite", b=0.04, keep=True)
    bx(p, (0, h * 0.9, 0), (w - 0.16, h * 0.2, d - 0.16), "deck", b=0.02, keep=True)
    if p.tool.lod == 0:
        for sx in (-1, 1):
            for sz in (-1, 1):
                p.bolt((sx * (w / 2 - 0.2), h, sz * (d / 2 - 0.2)), Y, 0.06)
    if stripe:
        p.stripes((0, h * 0.42, d / 2 + 0.006), (w - 0.5, h * 0.5, 0.012), int((w - 0.5) / 0.3))


def console(r, body, pos, width=0.9, base=0.2):
    """Slanted operating desk on a pedestal (standing on `base`) with a glowing screen; anchor "Bedienpult"."""
    x, y, z = pos
    bx(body, (x, (y + base) * 0.5, z - 0.12), (width * 0.55, y - base, 0.24), "graphite", keep=True)
    bx(body, (x, y + 0.08, z - 0.05), (width, 0.34, 0.42), "hull", rot=(-28, 0, 0), b=0.03, keep=True)
    bx(body, (x, y + 0.12, z + 0.02), (width * 0.7, 0.2, 0.36), "glow_cyan", rot=(-28, 0, 0), b=0.0, keep=True)
    if body.tool.lod == 0:
        for k in range(4):
            bx(body, (x - width * 0.3 + k * width * 0.2, y - 0.02, z + 0.13), (0.07, 0.05, 0.07),
               ("safety", "hazard", "dial", "glow_amber")[k], rot=(-28, 0, 0))
    r.anchor("Bedienpult", (x, y + 0.1, z + 0.1), body)


def lamp(r, body, pos, post_from=None):
    """Status lamp (white, tinted by the game) on an optional post."""
    x, y, z = pos
    if post_from is not None:
        bar(body, (x, post_from, z), (x, y - 0.16, z), 0.05, "chrome", 8, keep=True)
        cy(body, (x, y - 0.2, z), Y, 0.14, 0.08, "graphite", 10, keep=True)
    p = r.part("Statuslampe", pivot=pos, parent=body)
    lathe(p, (x, y - 0.14, z), Y, [(0, 0), (0.15, 0), (0.17, 0.14), (0.13, 0.27), (0, 0.32)], "lamp", 12, keep=True)
    return p


def level_marks(r, body, pos, count, step=0.3):
    """Stufe1..n: orange chevron plates in a dark holder, side by side along x."""
    x, y, z = pos
    bx(body, (x + (count - 1) * step / 2, y, z - 0.025), (count * step + 0.12, 0.3, 0.05), "graphite_dark", keep=True)
    for i in range(count):
        p = r.part(f"Stufe{i + 1}", pivot=(x + i * step, y, z), parent=body)
        bx(p, (x + i * step, y, z + 0.02), (0.2, 0.2, 0.05), "safety", b=0.01, keep=True)
        bx(p, (x + i * step, y, z + 0.05), (0.1, 0.1, 0.03), "hazard", rot=(0, 0, 45), b=0.0, keep=True)


def ladder(p, foot, height, width=0.42, axis=Z, color="chrome"):
    """Ladder standing at `foot`, rungs facing `axis`."""
    a = Vector(axis).normalized()
    side = a.cross(Vector(Y)).normalized()
    f = Vector(foot)
    for s in (-1, 1):
        bar(p, tuple(f + side * s * width / 2), tuple(f + side * s * width / 2 + Vector((0, height, 0))), 0.028, color, 6)
    if p.tool.lod < 2:
        n = max(2, int(height / 0.32))
        for k in range(1, n + 1):
            q = f + Vector((0, height * k / (n + 1), 0))
            bar(p, tuple(q - side * width / 2), tuple(q + side * width / 2), 0.02, color, 6)


def railing(p, points, height=0.95, color="safety"):
    """Hand rail along a polyline of floor points: posts, top rail and knee rail."""
    pts = [Vector(q) for q in points]
    up = Vector((0, height, 0))
    for a, b in zip(pts, pts[1:]):
        bar(p, tuple(a + up), tuple(b + up), 0.032, color, 8, keep=True)
        if p.tool.lod == 0:
            bar(p, tuple(a + up * 0.5), tuple(b + up * 0.5), 0.022, color, 6)
        length = (b - a).length
        n = max(1, int(round(length / 1.1)))
        for k in range(n + 1):
            q = a + (b - a) * k / n
            if p.tool.lod < 2 or k in (0, n):
                bar(p, tuple(q), tuple(q + up), 0.028, color, 6)


def crank_set(r, body, shaft_y, shaft_z, xs, crank, rod, bore=0.17, frame="graphite", head="aqua"):
    """
    Open pump engine: for every x in `xs` an A-frame with a cylinder on top, a crosshead (Kolben{i}) in its guides and
    a connecting rod (Pleuel{i}) down to the crank web on the shaft along x. Returns the height of the cylinder heads.
    Rest pose = crank angle 0: even pistons at the top, odd ones at the bottom, rods vertical.
    """
    top = shaft_y + crank + rod            # crosshead pin of an even piston in the rest pose
    head_y = top + 0.34 + crank
    for i, x in enumerate(xs):
        sign = 1 if i % 2 == 0 else -1
        pin_y = shaft_y + sign * crank + rod
        # frame: two legs, guides, cylinder with head
        for sz in (-1, 1):
            beam(body, (x, shaft_y - 0.28, shaft_z + sz * 0.42), (x, top + 0.2, shaft_z + sz * 0.2), 0.09, 0.07, frame, keep=True)
            bar(body, (x, shaft_y + crank + 0.12, shaft_z + sz * 0.2), (x, head_y - 0.2, shaft_z + sz * 0.2), 0.035, "chrome", 8)
        bx(body, (x, shaft_y - 0.3, shaft_z), (0.26, 0.12, 1.0), frame, keep=True)
        cy(body, (x, top + 0.2, shaft_z), Y, bore * 1.05, head_y - top - 0.2, head, 18, b=0.01, keep=True)
        for k in range(3):
            rg(body, (x, top + 0.26 + k * 0.1, shaft_z), Y, bore * 1.0, bore * 1.22, 0.035, "tank_shade", 18)
        cy(body, (x, head_y, shaft_z), Y, bore * 1.25, 0.07, "graphite", 18, keep=True)
        if body.tool.lod == 0:
            body.bolts((x, head_y + 0.07, shaft_z), Y, bore * 1.0, 6, 0.028)
        # crank web on the shaft (static look: a round disc hides the turning pin)
        cy(body, (x - 0.13, shaft_y, shaft_z), X, crank + 0.1, 0.05, "iron", 18, keep=True)
        cy(body, (x + 0.08, shaft_y, shaft_z), X, crank + 0.1, 0.05, "iron", 18, keep=True)
        # crosshead
        k = r.part(f"Kolben{i}", pivot=(x, pin_y, shaft_z), parent=body)
        bx(k, (x, pin_y, shaft_z), (0.16, 0.16, 0.46), "safety", b=0.02, keep=True)
        cy(k, (x, pin_y + 0.06, shaft_z), Y, bore * 0.42, top + 0.3 - pin_y + crank, "chrome", 12, keep=True)
        cy(k, (x - 0.1, pin_y, shaft_z), X, 0.05, 0.2, "chrome", 8)
        # connecting rod
        c = r.part(f"Pleuel{i}", pivot=(x, pin_y, shaft_z), parent=k)
        beam(c, (x, pin_y - 0.06, shaft_z), (x, pin_y - rod + 0.06, shaft_z), 0.06, 0.09, "chrome", keep=True)
        cy(c, (x - 0.04, pin_y, shaft_z), X, 0.075, 0.08, "iron", 12, keep=True)
        cy(c, (x - 0.04, pin_y - rod, shaft_z), X, 0.095, 0.08, "iron", 12, keep=True)
    cy(body, (min(xs) - 0.5, shaft_y, shaft_z), X, 0.07, max(xs) - min(xs) + 1.0, "chrome", 12, keep=True)
    return head_y + 0.07
