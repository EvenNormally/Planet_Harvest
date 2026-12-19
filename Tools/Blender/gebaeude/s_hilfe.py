"""Planet Harvest · beam devices (s01..s05) on the building kit: shared drawing helpers, palette and the device rules.

The tractor mast, beam hopper (also the water "Saugmast"), hover node, hover hopper and robot box are small devices placed in
large numbers, not grid buildings. They use gebaeude_kit unchanged (Pen, levels of detail, baked occlusion, material classes,
moving parts with identity rest rotation, manifest) and add here what the kit has no words for:

  * DEVICE CONTRACT  a module with DEVICE = True is checked by device_check() instead of the grid building rules: no
                     level marks, no console, no "COL_Box_*" proxies (only Art/Models/Buildings turns them into colliders;
                     anywhere else they would be drawn), its own bounds, the code-facing pivots in PIVOTS, a triangle budget;
  * FOLDER           CATEGORY is the folder under Assets/_Game/Art/Models ("" = the folder itself); the manifest's "fbx"
                     points there, so Editor/RobotModelImport recognises the model (Z-up export, LODGroup from __L1/__L2);
  * MOTION           move() declares a moving part like Building.moving() with every move of Art/PartMotion (Spin, Turn,
                     Slide, Sway, Bob, Swell) plus Stretch (scale along the axis = signal, the existing fill gauges) and the
                     signal "fill". Each entry carries its BuildingMotions row ("drive") for the C# table;
  * PREVIEW          the working pictures pose Sway/Bob/Swell/Stretch too.

Signals (gebaeude_kit name -> Buildings/BuildingRig index) and what they mean for a beam device:
    always   R.Always   1
    power    R.Power    the device is part of a chain that is linked and in range (robot box: its robot is placed)
    working  R.Work     the beam carries cargo right now (a packet in the segment / a chain draws from the box)
    fill     R.Fill     store fill 0..1 (hopper store, robot hopper amount / capacity)
    swing    R.Reach    -1..1 to and fro while working

The kit is patched at import, for this Blender process only (gebaeude_kit.check, Building.signals, Building.write_to); grid
buildings (DEVICE missing) keep the original behaviour.
"""
import json
import math
import os

import bpy
from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import K, R, X, Y, Z, axis_frame, bone_frame, cut_rect, trs  # noqa: F401
from r01_praezision import Pen as RobotPen

hexc = R.hexc

K.PALETTE.update({
    "glow_violet": (hexc("#A56CFF"), K.CRYSTAL),
    "glow_white": (hexc("#F4ECFF"), K.CRYSTAL),
    "glow_mint": (hexc("#7DF7CF"), K.CRYSTAL),
    "violet_dark": (hexc("#4B3A86"), K.PAINTED),
    "lilac": (hexc("#A68DE3"), K.PAINTED),
    "pearl": (hexc("#EDEEF5"), K.PAINTED),
    "pearl_shade": (hexc("#C8CAD9"), K.PAINTED),
    "mint": (hexc("#4FC9A0"), K.PAINTED),
    "mint_dark": (hexc("#2E8F73"), K.PAINTED),
    "window": (hexc("#1C2B3A"), K.GLASS),
})

MOVES = ("Spin", "Turn", "Slide", "Sway", "Bob", "Swell", "Stretch")
RIG = {"always": "R.Always", "power": "R.Power", "working": "R.Work", "door": "R.Door", "gate": "R.Gate",
       "progress": "R.Progress", "fill": "R.Fill", "swing": "R.Reach"}
UNIT = {"Spin": "deg/s", "Turn": "deg", "Slide": "m", "Sway": "deg", "Bob": "m", "Swell": "share", "Stretch": "share"}
ROOT = "Assets/_Game/Art/Models"


# ------------------------------------------------------------------ drawing
def segments(n, radius):
    """Round segments for parts of a 1..4 m device: round must stay round close up, a bolt needs few."""
    return min(n, 8 if radius < 0.03 else 12 if radius < 0.07 else 16 if radius < 0.14 else 24 if radius < 0.3 else 32 if radius < 0.6 else 48)


class Pen(G.Pen):
    """Building pen with device sized limits: level 1 keeps shapes from 16 cm, level 2 from 50 cm (or by `lv`)."""
    KEEP = {1: (0.16, 0.03), 2: (0.5, 0.1)}
    SOFT, THIN = 0.1, 0.03

    def sub(self, m):
        return Pen(self.p, self.m @ m, self.inside)

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        pts = [m @ Vector(v) for v in geo[0]] if m is not None else [Vector(v) for v in geo[0]]
        ext = sorted((max(q[i] for q in pts) - min(q[i] for q in pts) for i in range(3)), reverse=True)
        if not self.lod and (ext[0] < self.SOFT or ext[1] < self.THIN):
            bevel = 0.0
        if self.lod:
            if lv is None:
                keep = self.KEEP[self.lod]
                show = ext[0] >= keep[0] and ext[1] >= keep[1] and not (self.lod == 2 and self.inside)
            else:
                show = self.lod <= lv
            if not show:
                return
            if self.lod == 2 or ext[0] < 0.3:
                bevel = 0.0
        self.p.add(geo, m, color, bevel, angle, seg, keep=True)

    def tube(self, a, b, r, color, n=16, r1=None, chamfer=0.008, open=0, lv=None):
        RobotPen.tube(self, a, b, r, color, segments(n, max(r, r1 or 0)), r1, chamfer if r >= 0.025 else 0.0, open, lv)

    def ring(self, c, axis, r_in, r_out, z0, z1, color, n=24, chamfer=0.005, lv=None):
        RobotPen.ring(self, c, axis, r_in, r_out, z0, z1, color, segments(n, r_out), chamfer if r_out >= 0.08 else 0.0, lv)

    def lathe(self, c, axis, profile, color, n=24, lv=None):
        RobotPen.lathe(self, c, axis, profile, color, segments(n, max(q[0] for q in profile)), lv)

    def ball(self, c, r, color, n=16, squash=1.0, axis=Y, lv=None):
        steps = 8 if self.lod == 0 else 5 if self.lod == 1 else 3
        prof = [(r * math.sin(math.pi * i / steps), -r * squash * math.cos(math.pi * i / steps)) for i in range(steps + 1)]
        prof[0], prof[-1] = (0, -r * squash), (0, r * squash)
        self.lathe(c, axis, prof, color, n, lv)

    def bead(self, c, r, color, lv=0):
        """Tiny six sided double cone (12 triangles): glints, light beads."""
        self.put(K.geo_lathe_z([(0, -r), (r, 0), (0, r)], 6), axis_frame(self.at(c), self.turn @ Vector(Y)), color, lv=lv)

    def gem(self, c, r, color, n=10, height=1.3, lv=2):
        """Cut crystal: two cones on a short belt."""
        self.lathe(c, Y, [(0, -r * height), (r * 0.62, -r * 0.62), (r, -r * 0.12), (r, r * 0.12), (r * 0.62, r * 0.62), (0, r * height)], color, n, lv)

    def torus(self, c, axis, radius, thick, color, n=24, sides=8, lv=None):
        """Round ring (tube bent into a circle) around `axis`."""
        sides = sides if self.lod == 0 else max(4, sides // 2)
        prof = [(radius + thick * math.cos(2 * math.pi * k / sides), thick * math.sin(2 * math.pi * k / sides)) for k in range(sides)]
        self.put(K.geo_lathe_z(prof, self.p._n(segments(n, radius + thick)), closed=True), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def leaf(self, hinge, radial, length, width, lean, color, tip=None, glow=None, thick=0.022, bow=0.03, curl=0.06, lv=1):
        """Curved petal standing on `hinge`, leaning `lean` degrees outward towards `radial` (horizontal unit vector):
        concave towards the axis, tapering to a rounded tip, optional coloured tip cap and a glow line on the inner face."""
        rad = Vector(radial).normalized()
        tan = Vector((0, 1, 0)).cross(rad)
        a = math.radians(lean)
        up, out = Vector((0, math.cos(a), 0)) + rad * math.sin(a), rad * math.cos(a) - Vector((0, math.sin(a), 0))
        h = Vector(hinge)
        across = 5 if self.lod == 0 else 3
        steps = (0.0, 0.3, 0.6, 0.8, 0.92, 1.0) if self.lod == 0 else (0.0, 0.5, 1.0)

        def width_at(s):
            base = 0.72 + 0.75 * s - 1.2 * s * s
            return width * (base if s < 0.8 else base * math.sqrt(max(0.0, 1 - ((s - 0.8) / 0.2) ** 2)) * 0.6 + 0.09)

        def section(s, grow, o_out, o_in, share=1.0):
            """Closed cross-section at s: outer row at offset o_out, inner row at o_in (along `out`), edges bent inwards."""
            w = width_at(s) * share + grow
            centre = h + up * (length * s) - out * (curl * s * s)
            rows = []
            for off in (o_out, o_in):
                row = []
                for k in range(across):
                    f = -1 + 2 * k / (across - 1)
                    sag = bow * (1 - (f * share) ** 2) * (1 - s) ** 0.7
                    row.append(tuple(centre + tan * (f * w / 2) + out * (off + sag)))
                rows.append(row)
            return rows[0] + rows[1][::-1]
        t = thick / 2
        self.loft([section(s, 0.0, t, -t) for s in steps], color, 0.0, lv=lv)
        if tip and self.lod < 2:
            self.loft([section(s, 0.008, t + 0.004, -t - 0.004) for s in ((0.74, 0.8, 0.92, 1.0) if self.lod == 0 else (0.74, 1.0))], tip, 0.0, lv=lv)
        if glow and self.lod == 0:
            self.loft([section(s, 0.0, -t + 0.003, -t - 0.006, 0.22) for s in (0.12, 0.4, 0.66)], glow, 0.0, lv=0)

    def fin(self, root, radial, poly, thick, color, edge=None, lv=1):
        """Flat fin in the plane of `radial` and up: poly = [(distance along radial, height)] relative to root."""
        rad = Vector(radial).normalized()
        f = self.sub(bone_frame(root, tuple(rad), Y, tuple(Vector((0, 1, 0)).cross(rad))))
        f.plate(poly, -thick / 2, thick / 2, color, min(0.012, thick * 0.3), lv=lv)
        if edge:
            u0 = max(q[0] for q in poly)
            outer = [q for q in poly if q[0] > u0 - 0.06]
            if len(outer) >= 2:
                lo, hi = min(q[1] for q in outer), max(q[1] for q in outer)
                f.box((u0 - 0.012, (lo + hi) / 2, 0), (0.03, max(0.02, hi - lo - 0.02), thick + 0.012), edge, bevel=0.0, lv=lv)

    def claw(self, base, radial, rise, inward, r, color, tip, lv=1):
        """Curved arm rising from `base` and bending towards the axis, with a ball tip."""
        rad = Vector(radial).normalized()
        b = Vector(base)
        pts = [b, b + Vector((0, rise * 0.45, 0)) + rad * 0.03, b + Vector((0, rise * 0.85, 0)) - rad * (inward * 0.35), b + Vector((0, rise, 0)) - rad * inward]
        self.hose([tuple(q) for q in pts], r, color, rise * 0.3, 10, lv=lv)
        self.ball(tuple(pts[-1]), r * 1.45, tip, 12, lv=lv)


def around(count, phase=0.0):
    """(index, angle, radial unit vector, tangent axis) for `count` places around y; tangent = cross(y, radial), so a positive
    Turn about it tilts a part standing on the place outwards."""
    out = []
    for i in range(count):
        a = math.radians(phase + 360.0 * i / count)
        rad = Vector((math.cos(a), 0, math.sin(a)))
        out.append((i, a, rad, tuple(round(c, 5) + 0.0 for c in Vector((0, 1, 0)).cross(rad))))
    return out


def at(radial, distance, y):
    return tuple(Vector(radial) * distance + Vector((0, y, 0)))


# ------------------------------------------------------------------ moving parts
def _axis_code(axis):
    names = {(1, 0, 0): "X", (0, 1, 0): "Y", (0, 0, 1): "Z", (-1, 0, 0): "-X", (0, -1, 0): "-Y", (0, 0, -1): "-Z"}
    key = tuple(int(round(c)) if abs(c - round(c)) < 1e-6 else None for c in axis)
    if key in names:
        return names[key]
    return "new Vector3({}f, {}f, {}f)".format(*(f"{round(c, 4) + 0.0:.4f}".rstrip("0").rstrip(".") for c in axis))


def move(r, name, pivot, parent, kind, axis, amount, signal, hint, ease=None, rate=None, delay=None):
    """Declares a moving part (see the docstring) and returns its part. Pivot = joint, rest rotation identity."""
    if kind not in MOVES or signal not in RIG:
        raise ValueError(f"{name}: {kind} / {signal}")
    if r.lod == 0:
        ranged = kind in ("Turn", "Slide")
        span = sorted((-amount if signal == "swing" else 0.0, amount)) if ranged else [-abs(amount), abs(amount)] if kind in ("Sway", "Bob") else None
        args = [f'"{name}"', f"Move.{kind if kind != 'Stretch' else 'Stretch /* new */'}", _axis_code(axis), f"{amount:g}f", RIG[signal]]
        extra = [f"ease: {ease:g}f"] if ease else []
        extra += [f"rate: {rate:g}f"] if rate else []
        extra += [f"delay: {delay:g}f"] if delay else []
        entry = {"move": kind, "axis": [round(c, 5) + 0.0 for c in axis], "amount": amount, "unit": UNIT[kind], "signal": signal,
                 "rig_signal": RIG[signal], "rest": 0.0 if kind != "Stretch" else 1.0, "range": span, "animation": hint,
                 "drive": f"new MoveSpec({', '.join(args + extra)})"}
        for key, value in (("ease", ease), ("rate", rate), ("delay", delay)):
            if value:
                entry[key] = value
        r.motion[name] = entry
    return r.part(name, pivot, parent)


# ------------------------------------------------------------------ kit patches (this process only)
def device_check(r, mod):
    """Contract of a beam device (empty = fine)."""
    bad = []
    parts = {p.name: p for p in r.parts}
    anchors = {n: pt for n, pt, _ in r.anchors}
    for name in mod.PARTS:
        if name not in parts:
            bad.append(f"part {name} missing")
    for name in getattr(mod, "ANCHORS", ()):
        if name not in anchors:
            bad.append(f"anchor {name} missing")
    for name, want in getattr(mod, "PIVOTS", {}).items():
        have = parts[name].pivot if name in parts else anchors.get(name)
        if have is None or (Vector(have) - Vector(want)).length > 1e-3:
            bad.append(f"{name} at {have}, the game expects {want}")
    for name in r.motion:
        if name not in parts:
            bad.append(f"moving part {name} missing")
    for p in r.parts:
        if p.obj.rotation_quaternion.angle > 1e-6 or tuple(p.obj.scale) != (1, 1, 1):
            bad.append(f"{p.name} does not rest with identity rotation and scale")
        if r._proxy(p.name):
            bad.append(f"{p.name}: collider proxies are only converted in Art/Models/Buildings")
    lo, hi = r.visible_bounds()
    want_lo, want_hi = mod.BOUNDS
    for i, axis in enumerate("xyz"):
        if lo[i] < want_lo[i] - 0.02 or hi[i] > want_hi[i] + 0.02:
            bad.append(f"{axis} {lo[i]:.3f}..{hi[i]:.3f} leaves {want_lo[i]}..{want_hi[i]}")
    for title, c_lo, c_hi, ignore in getattr(mod, "CLEAR", ()):
        for name, where in r.clear_volume(c_lo, c_hi, ignore):
            bad.append(f"{title}: {name} reaches into it at {where}")
    tris = r.level_triangles()
    low, high = mod.BUDGET
    if not low <= tris[0] <= high:
        bad.append(f"level 0 has {tris[0]} triangles, budget {low}..{high}")
    if tris[1] > tris[0] * 0.6 or tris[2] > tris[0] * 0.2:
        bad.append(f"levels {tris} thin out too little (level 1 <= 60 %, level 2 <= 20 % of level 0)")
    return bad


_check = G.check


def check(r, mod):
    return device_check(r, mod) if getattr(mod, "DEVICE", False) else _check(r, mod)


_signals = G.Building.signals


def signals(self, values, seconds=1.0):
    """Building.signals with Sway, Bob, Swell and Stretch (preview at their full swing)."""
    if not any(m["move"] not in ("Spin", "Turn", "Slide") for m in self.motion.values()):
        return _signals(self, values, seconds)
    turn, shift, scale = {}, {}, {}
    for name, m in (self.motion.items() if values else ()):
        v = values.get(m["signal"], 1.0 if m["signal"] == "always" else 0.0)
        kind, axis, amount = m["move"], m["axis"], m["amount"]
        if kind in ("Slide", "Bob"):
            shift[name] = tuple(c * amount * v for c in axis)
        elif kind == "Swell":
            scale[name] = (1 + amount * v,) * 3
        elif kind == "Stretch":
            scale[name] = tuple(max(0.001, v) if abs(c) > 0.5 else 1.0 for c in axis)
        else:
            turn[name] = (tuple(axis), amount * v * (seconds if kind == "Spin" else 1.0))
    self.pose(turn)
    self.slide(shift)
    for p in self.parts:
        s = scale.get(p.name, (1.0, 1.0, 1.0))
        p.obj.scale = K.B(s)
    bpy.context.view_layer.update()


_write_to = G.Building.write_to


def write_to(self, module, out=None):
    """Building.write_to, then the manifest points at the device's folder and carries the device notes."""
    fbx, path = _write_to(self, module, out)
    mod = __import__(module)
    if getattr(mod, "DEVICE", False):
        with open(path, encoding="utf-8") as fh:
            entry = json.load(fh)
        folder = mod.CATEGORY
        entry["fbx"] = f"{ROOT}/{folder + '/' if folder else ''}{self.name}.fbx"
        entry["device"] = {
            "kind": "beam device (no grid building): placed by code, no level marks, no collider proxies",
            "signals": {k: v for k, v in RIG.items() if k in ("always", "power", "working", "fill", "swing")},
            "code_names": getattr(mod, "CODE_NAMES", {}),
            "replaces": getattr(mod, "REPLACES", ""),
        }
        entry["drive"] = [m["drive"] for m in self.motion.values()]
        if not entry.get("colliders"):
            entry.pop("colliders", None)
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(entry, fh, indent=1, ensure_ascii=False)
            fh.write("\n")
    return fbx, path


def setup(r, mod):
    """Call first in build(r): the device's folder (the builder only knows Buildings)."""
    r.category = mod.CATEGORY


G.check = check
G.Building.signals = signals
G.Building.write_to = write_to


def bolts_round(pen, c, axis, circle_r, count, r=0.014, color="iron", phase=0.0):
    pen.screws(c, axis, circle_r, count, r, color, phase)


def lamp_pod(r, body, name, centre, radius, base_axis, color="graphite"):
    """Status light (white, tinted by the game): a dome on a dark socket. Returns the lamp part."""
    c = Vector(centre)
    ax = Vector(base_axis).normalized()
    b = Pen(body)
    b.tube(tuple(c - ax * radius * 1.25), tuple(c - ax * radius * 0.35), radius * 1.25, color, 20, lv=2)
    b.ring(tuple(c - ax * radius * 0.45), tuple(ax), radius * 1.02, radius * 1.32, 0, radius * 0.22, "safety", 20, lv=1)
    lamp = r.part(name, pivot=tuple(c), parent=body)
    Pen(lamp).lathe(tuple(c - ax * radius * 0.4), tuple(ax), [(0, 0), (radius, 0), (radius, radius * 0.5), (radius * 0.72, radius * 1.05), (0, radius * 1.25)], "lamp", 20, lv=2)
    return lamp
