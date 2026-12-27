"""Planet Harvest · building kit (Blender 5.x, headless): detailed grid buildings with many moving parts.

A layer on Tools/Blender/pumpen/pump_kit.py (and through it robot_kit / werkzeug_kit). Everything those kits fix stays:
Unity coordinates (metres, x right, y up, z forward), origin = footprint centre at the foot, +z = operating side, three levels
of detail in ONE FBX ("<Part>__L1", "<Part>__L2" below the part), baked occlusion in the alpha of "Col", material class and
edge mask in the UV set "Surface", at most two slots (PH_finish, PH_glow_light), "COL_Box_*" collider proxies on level 0,
named points as empties, every moving part an object with rest rotation identity and its origin on the joint.

What it adds
  * Pen         chamfered drawing helper of the precision robot (r01) with detail limits for 4..14 m buildings, plus wall frames
                and shapes halls share: core with openings, panels with cut corners, windows, pilasters, louvres, hazard plates;
  * moving(...) one declaration per moving part for the game's motion table: move kind, axis, amount and the signal that
                drives it (see MOTION TABLE below). It goes into the manifest;
  * audits      clear_volume() keeps volumes free of geometry (bay, door, footpath), uncovered() lists solid looking shapes at
                walking height that no collider covers;
  * shots()     review pictures with free cameras, a 1.8 m figure for scale and the baked occlusion visible;
  * clean mesh  every shape is drawn into a bmesh of its own, welded, freed of faces without area and turned the right way
                round before it joins its part (Tools/Blender/common/mesh_clean.py); every face remembers where it was drawn,
                gebaeude_audit.py reads that.

------------------------------------------------------------------ MOTION TABLE
Every moving part rests with identity rotation in a parent that rests with identity rotation too, so its axis is the same in
the part's, the parent's and the model's frame (Unity: x right, y up, z forward; positive angle = Quaternion.AngleAxis(+a)).
    Spin    turns about the axis by `amount` degrees per second, scaled by the signal
    Turn    angle = `amount` degrees x signal
    Slide   offset = `amount` metres along the axis x signal
Signals: always (1), power (1 while the building has power), working (1 while an order is built), door (0..1 somebody at
the pedestrian door), gate (0..1 somebody or a vehicle at the gate), progress (order progress 0..1), swing (to and fro
-1..1 while working, 0 otherwise). The signal named in the manifest is a suggestion; amounts are the tested limits.

Glass: the Field Finish of the game is opaque. Windows and skylights are therefore real openings (daylight falls in) with
frames, mullions and a few narrow glints that read as glass.
"""
import json
import math
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "pumpen")))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "common")))

import bpy  # noqa: E402
from mathutils import Matrix, Quaternion, Vector  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

import mesh_audit  # noqa: E402
import mesh_clean  # noqa: E402
import pump_kit as P  # noqa: E402
from pump_kit import K, R, axis_frame, hexc, rounded_path, trs  # noqa: E402,F401
from r01_praezision import PLAN, Pen as RobotPen, bone_frame, outline, turned  # noqa: E402,F401

X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
WOOD, DECK = 7, 12                      # further Field Finish classes (uv1.x = class + 1)

K.PALETTE.update({
    "petrol": (hexc("#1F8F93"), K.PAINTED),
    "petrol_dark": (hexc("#176064"), K.PAINTED),
    "lining": (hexc("#DCD3BF"), K.PAINTED),
    "lining_shade": (hexc("#BFB59F"), K.PAINTED),
    "floor": (hexc("#8C9299"), DECK),
    "floor_light": (hexc("#B3B7B8"), DECK),
    "floor_dark": (hexc("#575D66"), DECK),
    "roofing": (hexc("#7C828A"), K.PAINTED),
    "red": (hexc("#CF4330"), K.PAINTED),
    "violet": (hexc("#7B5CC4"), K.PAINTED),
    "leaf": (hexc("#7FB83F"), K.PAINTED),
    "sky": (hexc("#3E9CC4"), K.PAINTED),
    "solar": (hexc("#1D3D85"), K.GLASS),
    "solar_line": (hexc("#8FA6CF"), K.METAL),
    "glint": (hexc("#D9F3FA"), K.GLASS),
    "wood": (hexc("#B0763F"), WOOD),
    "glow_warm": (hexc("#FFE9C2"), K.CRYSTAL),
    "glow_red": (hexc("#FF5A3C"), K.CRYSTAL),
})

# ------------------------------------------------------------------ drawing
# Smallest (largest extent, middle extent) that a shape without an explicit level keeps on level 1 and 2.
KEEP = {1: (0.5, 0.07), 2: (1.6, 0.3)}
SOFT, THIN = 0.42, 0.125                  # level 0: shapes smaller or thinner than this get no chamfer


def segments(n, radius):
    """Round segments a shape of this radius needs at most (a 3 cm bolt does not need the 24 sides of a 1 m drum)."""
    return min(n, 6 if radius < 0.05 else 8 if radius < 0.12 else 12 if radius < 0.25 else 16 if radius < 0.5 else 28 if radius < 1.0 else 48)
SIGNALS = ("always", "power", "working", "door", "gate", "progress", "swing")


def cut_rect(u0, u1, v0, v1, cut=0.0, corners="abcd"):
    """Rectangle with cut corners: a = low left, b = low right, c = top right, d = top left."""
    pts = []
    for name, u, v, du, dv in (("a", u0, v0, 1, 1), ("b", u1, v0, -1, 1), ("c", u1, v1, -1, -1), ("d", u0, v1, 1, -1)):
        if cut > 0 and name in corners:
            first, second = (u, v + dv * cut), (u + du * cut, v)
            pts += [first, second] if name in "ac" else [second, first]
        else:
            pts.append((u, v))
    return pts


def gear_outline(root, tip, teeth, phase=0.0):
    """Closed outline of a toothed wheel; phase in teeth."""
    pts = []
    for i in range(teeth):
        for f, r in ((-0.30, root), (-0.17, tip), (0.17, tip), (0.30, root)):
            a = 2 * math.pi * (i + phase + f) / teeth
            pts.append((r * math.cos(a), r * math.sin(a)))
    return pts


class Pen(RobotPen):
    """Robot pen with building sized limits. `inside` shapes vanish on level 2 unless they carry lv=2."""

    def __init__(self, part, m=None, inside=False):
        super().__init__(part, m)
        self.inside = inside

    def sub(self, m):
        return Pen(self.p, self.m @ m, self.inside)

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        pts = [m @ Vector(v) for v in geo[0]] if m is not None else [Vector(v) for v in geo[0]]
        ext = sorted((max(q[i] for q in pts) - min(q[i] for q in pts) for i in range(3)), reverse=True)
        if not self.lod and (ext[0] < SOFT or ext[1] < THIN):
            bevel = 0.0                     # a chamfer on a shape this small is never seen, but costs 32 triangles per box
        if self.lod:
            if lv is None:
                show = ext[0] >= KEEP[self.lod][0] and ext[1] >= KEEP[self.lod][1] and not (self.lod == 2 and self.inside)
            else:
                show = self.lod <= lv
            if not show:
                return
            if self.lod == 2 or ext[0] < 1.2 or ext[2] < 0.1:
                bevel = 0.0
        self.p.add(geo, m, color, bevel, angle, seg, keep=True)

    # defaults of the robot pen are made for centimetres
    def box(self, pos, size, color, rot=(0, 0, 0), bevel=0.02, seg=1, lv=None):
        super().box(pos, size, color, rot, bevel, seg, lv)

    def span(self, u, v, w, color, bevel=0.02, seg=1, lv=None):
        """Box from (u0, u1), (v0, v1), (w0, w1)."""
        self.box(((u[0] + u[1]) / 2, (v[0] + v[1]) / 2, (w[0] + w[1]) / 2), (abs(u[1] - u[0]), abs(v[1] - v[0]), abs(w[1] - w[0])), color,
                 (0, 0, 0), bevel, seg, lv)

    def plate(self, poly, w0, w1, color, bevel=0.02, seg=1, lv=None):
        super().plate(poly, w0, w1, color, bevel, seg, lv)

    def tube(self, a, b, r, color, n=14, r1=None, chamfer=0.012, open=0, lv=None):
        n = segments(n, r)
        if r < 0.035:
            chamfer = 0.0
        super().tube(a, b, r, color, n, r1, chamfer, open, lv)

    def ring(self, c, axis, r_in, r_out, z0, z1, color, n=24, chamfer=0.008, lv=None):
        n = segments(n, r_out)
        if r_out < 0.2:
            chamfer = 0.0
        super().ring(c, axis, r_in, r_out, z0, z1, color, n, chamfer, lv)

    def lathe(self, c, axis, profile, color, n=20, lv=None):
        super().lathe(c, axis, profile, color, segments(n, max(q[0] for q in profile)), lv)

    def hose(self, points, r=0.022, color="hose", bend=0.15, n=7, lv=0):
        n = min(n, 6 if r < 0.03 else 8 if r < 0.08 else 12)
        super().hose(points, r, color, bend, n, lv)

    bar = hose

    def screw(self, pos, axis, r=0.022, color="iron"):
        """Five sided head, 15 triangles; its open foot reaches half a radius (3 mm at least) into what it sits on, along the
        same cone (like the vehicles, #319)."""
        if self.lod == 0:
            d = max(0.003, r * 0.5)
            foot = r * (1 + 0.2 * (d - 0.001) / (r * 0.6 + 0.001))
            self.p.add(turned([(foot, -d), (r * 0.8, r * 0.6), (0, r * 0.6)], 5), axis_frame(self.at(pos), self.turn @ Vector(axis)), color, keep=True)

    def screws(self, c, axis, circle_r, count, r=0.02, color="iron", phase=0.0):
        m = axis_frame(Vector(c), Vector(axis))
        for i in range(count):
            a = phase + 2 * math.pi * i / count
            self.screw(m @ Vector((math.cos(a) * circle_r, math.sin(a) * circle_r, 0)), axis, r, color)

    def hazard(self, pos, size, count, rot=(0, 0, 0), base="graphite_dark", color="hazard", lv=1):
        """Slanted warning stripes on a dark plate (local x-y plane, thickness along z, stripes 6 mm proud)."""
        w, h, t = size
        f = self.sub(trs(pos, rot))
        f.box((0, 0, 0), (w, h, t), base, bevel=0.0, lv=lv)
        step = (w - h * 0.5) / count
        for i in range(count):
            x = -w / 2 + step * (i + 0.25)
            f.plate([(x, -h * 0.46), (x + step * 0.5, -h * 0.46), (x + step * 0.5 + h * 0.5, h * 0.46), (x + h * 0.5, h * 0.46)],
                    t * 0.2, t * 0.5 + 0.006, color, 0, lv=lv)

    # ---- hall shapes
    def core(self, u, v, w, holes, color, lv=2):
        """Wall slab with rectangular openings (u0, u1, v0, v1)."""
        us = sorted({u[0], u[1], *[min(max(h[0], u[0]), u[1]) for h in holes], *[min(max(h[1], u[0]), u[1]) for h in holes]})
        for a, b in zip(us, us[1:]):
            mid, low = (a + b) / 2, v[0]
            for c0, c1 in sorted((h[2], h[3]) for h in holes if h[0] < mid < h[1]) + [(v[1], v[1])]:
                top = min(c0, v[1])
                if top > low + 1e-4:
                    self.span((a, b), (low, top), w, color, 0.0, lv=lv)
                low = max(low, c1)

    def panel(self, u, v, w, color, cut=0.0, corners="abcd", bevel=0.02, seg=1, lv=None, gap=0.012, rivets=False):
        """Cladding panel with a seam around it."""
        u, v = (u[0] + gap, u[1] - gap), (v[0] + gap, v[1] - gap)
        if cut > 0:
            self.plate(cut_rect(u[0], u[1], v[0], v[1], cut, corners), w[0], w[1], color, bevel, seg, lv)
        else:
            self.span(u, v, w, color, bevel, seg, lv)
        if rivets:
            e = max(0.07, cut * 0.75 + 0.05)
            for a in (u[0] + e, u[1] - e):
                for b in (v[0] + e, v[1] - e):
                    self.screw((a, b, w[1]), Z, 0.02)

    def window(self, u, v, w, cols=2, frame="graphite", lip="safety", bar=0.1, cut=0.24, glint=True, rail=None):
        """Opening with a deep frame, cut corners, mullions and glints; w = (inner, outer) face of the frame."""
        (u0, u1), (v0, v1), (w0, w1) = u, v, w
        self.span((u0, u1), (v1 - bar, v1), w, frame, 0.015, lv=1)
        self.span((u0, u1), (v0, v0 + bar), w, frame, 0.015, lv=1)
        self.span((u0, u0 + bar), (v0 + bar, v1 - bar), w, frame, 0.0, lv=1)
        self.span((u1 - bar, u1), (v0 + bar, v1 - bar), w, frame, 0.0, lv=1)
        a0, a1, b0, b1 = u0 + bar, u1 - bar, v0 + bar, v1 - bar
        for pu, pv, su, sv in ((a0, b0, 1, 1), (a1, b0, -1, 1), (a1, b1, -1, -1), (a0, b1, 1, -1)):
            self.plate([(pu - su * 0.01, pv - sv * 0.01), (pu + su * cut, pv - sv * 0.01), (pu - su * 0.01, pv + sv * cut)], w0 + 0.004, w1 - 0.004, frame, 0.0, lv=0)
        # coloured lip on the outer face
        t = 0.035
        for q in (((u0, u1), (v1 - t, v1 + 0.02)), ((u0, u1), (v0 - 0.02, v0 + t)), ((u0 - 0.02, u0 + t), (v0 + t, v1 - t)), ((u1 - t, u1 + 0.02), (v0 + t, v1 - t))):
            self.span(q[0], q[1], (w1 - 0.03, w1 + 0.018), lip, 0.006, lv=0)
        mid = (w0 + w1) / 2
        step = (a1 - a0) / cols
        for k in range(1, cols):
            self.span((a0 + step * k - 0.03, a0 + step * k + 0.03), (b0, b1), (mid - 0.04, mid + 0.04), frame, 0.0, lv=1)
        if rail is not None:
            self.span((a0, a1), (rail - 0.025, rail + 0.025), (mid - 0.03, mid + 0.03), frame, 0.0, lv=0)
        if glint:
            h = b1 - b0
            for k in range(cols):
                c = a0 + step * (k + 0.5)
                for du, half, lo, hi in ((-0.10, 0.030, 0.52, 0.86), (0.02, 0.012, 0.46, 0.80)):
                    s0, s1 = b0 + h * lo, b0 + h * hi
                    lean = (s1 - s0) * 0.45
                    x = c + step * du - lean / 2
                    self.plate([(x - half, s0), (x + half, s0), (x + half + lean, s1), (x - half + lean, s1)], mid - 0.004, mid + 0.004, "glint", 0.0, lv=0)

    def louvre(self, u, v, w, count, color="graphite", frame="hull_dark", back="graphite_dark", lv=0):
        """Framed vent with slanted blades."""
        self.span(u, v, (w[0], w[0] + 0.02), back, 0.0, lv=lv)
        t = 0.05
        self.span(u, (v[1] - t, v[1]), w, frame, 0.008, lv=lv)
        self.span(u, (v[0], v[0] + t), w, frame, 0.008, lv=lv)
        self.span((u[0], u[0] + t), (v[0] + t, v[1] - t), w, frame, 0.0, lv=lv)
        self.span((u[1] - t, u[1]), (v[0] + t, v[1] - t), w, frame, 0.0, lv=lv)
        step = (v[1] - v[0] - 2 * t) / count
        depth = w[1] - w[0]
        for i in range(count):
            y = v[0] + t + step * (i + 0.5)
            self.box(((u[0] + u[1]) / 2, y, (w[0] + w[1]) / 2 + 0.005), (u[1] - u[0] - 2 * t, 0.014, depth * 0.95), color, (32, 0, 0), 0.0, lv=lv)

    def holed(self, u, v, w, centre, radius, color, n=32, lv=None):
        """Rectangular plate with a round hole (closed body)."""
        n = max(8, {0: n, 1: n // 2, 2: n // 2}[self.lod] // 4 * 4)
        cu, cv = centre
        inner, outer = [], []
        for k in range(n):
            a = 2 * math.pi * (k + 0.5) / n
            c, s = math.cos(a), math.sin(a)
            inner.append((cu + radius * c, cv + radius * s))
            t = min(((u[1] - cu) / c if c > 0 else (u[0] - cu) / c) if abs(c) > 1e-6 else 1e9, ((v[1] - cv) / s if s > 0 else (v[0] - cv) / s) if abs(s) > 1e-6 else 1e9)
            outer.append((cu + t * c, cv + t * s))
        # the rim points next to a corner meet in it
        for pu in u:
            for pv in v:
                k = min(range(n), key=lambda i: (outer[i][0] - pu) ** 2 + (outer[i][1] - pv) ** 2)
                outer[k] = (pu, pv)
        verts = [(a, b, w[0]) for a, b in inner + outer] + [(a, b, w[1]) for a, b in inner + outer]
        m = 2 * n
        faces = []
        for k in range(n):
            j = (k + 1) % n
            faces += [(k, j, n + j, n + k), (m + k, m + n + k, m + n + j, m + j), (k, m + k, m + j, j), (n + k, n + j, m + n + j, m + n + k)]
        self.put((verts, faces), self.m, color, 0.0, lv=lv)

    def fan(self, c, axis, radius, blades, color="graphite", tip="safety", depth=0.12, lv=1):
        """Rotor with twisted blades around `axis`; draw it into its own part (pivot = c)."""
        ax = Vector(axis).normalized()
        m = axis_frame(Vector(c), ax)
        self.lathe(c, ax, [(0, -depth * 0.7), (radius * 0.2, -depth * 0.7), (radius * 0.2, depth * 0.35), (radius * 0.12, depth * 0.75), (0, depth * 0.85)], tip, 16, lv=lv)
        for i in range(blades):
            f = self.sub(m @ Matrix.Rotation(2 * math.pi * i / blades, 4, 'Z'))
            secs = []
            for r, half, turn in ((radius * 0.17, radius * 0.13, 42), (radius * 0.55, radius * 0.2, 30), (radius * 0.98, radius * 0.22, 20)):
                t = math.radians(turn)
                du, dw = math.cos(t) * half, math.sin(t) * half
                n_u, n_w = -math.sin(t) * 0.012, math.cos(t) * 0.012
                secs.append([(r, -du - n_u, dw - n_w), (r, du - n_u, -dw - n_w), (r, du + n_u, -dw + n_w), (r, -du + n_u, dw + n_w)])
            f.loft(secs, color, 0.0, lv=lv)

    def bolts(self, points, axis, r=0.022, color="iron"):
        for q in points:
            self.screw(q, axis, r, color)


# ------------------------------------------------------------------ wall frames: u along the wall, v up, w outward (0 = footprint edge)
def wall_pen(part, side, half, inside=False):
    """side: front (+z), back (-z), right (+x), left (-x); half = distance of the footprint edge from the centre."""
    frame = {"front": ((0, 0, half), X, Z), "back": ((0, 0, -half), X, (0, 0, -1)),
             "right": ((half, 0, 0), Z, X), "left": ((-half, 0, 0), Z, (-1, 0, 0))}[side]
    return Pen(part, bone_frame(frame[0], frame[1], Y, frame[2]), inside)


# ------------------------------------------------------------------ the building
SRC = mesh_clean.Sources(re.compile(r"^[gs]\d\d_\w+\.py$"), re.compile(r"^(g_hilfe_\w+|s_hilfe|pump_kit)\.py$"), (RobotPen,))


class BuildingPart(R.RobotPart):
    """Part whose shapes are tidied one by one before they join it."""

    def add(self, geo, matrix, color, bevel=0.0, angle=45.0, segments=2, keep=False):
        with mesh_clean.Scratch(self, SRC):
            super().add(geo, matrix, color, bevel, angle, segments, keep)
        return self


class Building(P.Pump):
    """One grid building. The module's build(r) declares parts, anchors, colliders and the motion list."""

    def __init__(self, mod):
        super().__init__(mod)
        self.reach = getattr(mod, "AO_REACH", min(0.9, mod.SIZE * 0.06))
        self.motion = {}
        self.boxes = {}
        self.bright = set()
        self.apart = tuple(getattr(mod, "BAKE_APART", ()))    # parts that wander: baked alone, they leave no shade on the others
        self.facing = {}                      # anchor -> yaw in degrees (only anchors that do not look along +z)
        self.bake = True                      # False: no occlusion bake (quick audit runs, never for an export)
        self.shade = getattr(mod, "SHADE", None)    # optional function(parts, reach) that corrects the baked occlusion of a level

    def part(self, name, pivot=(0, 0, 0), parent=None):
        if isinstance(parent, str):
            parent = next(p for p in self.parts if p.name == parent)
        p = BuildingPart(self, name, pivot, parent)
        self.parts.append(p)
        return p

    def collider(self, name, pos, size):
        if self.lod == 0:
            self.boxes[P.COLLIDER + name] = (tuple(p - s / 2 for p, s in zip(pos, size)), tuple(p + s / 2 for p, s in zip(pos, size)))
        super().collider(name, pos, size)

    def anchor(self, name, point, parent, yaw=0.0):
        """yaw: the anchor's own +z turned about y (Unity: Quaternion.AngleAxis(yaw, up)); 0 = as the model."""
        super().anchor(name, point, parent)
        if self.lod == 0 and yaw:
            self.facing[name] = yaw

    def moving(self, name, pivot, parent, move, axis, amount, signal, hint, bright=False):
        """Declares a moving part (MOTION TABLE at the top). `bright` parts are hidden in the rest pose (telescopes): they
        keep full brightness instead of the occlusion baked there."""
        if move not in ("Spin", "Turn", "Slide") or signal not in SIGNALS:
            raise ValueError(f"{name}: {move} / {signal}")
        if self.lod == 0:
            both = signal == "swing"
            span = None if move == "Spin" else sorted((-amount if both else 0.0, amount))
            self.motion[name] = {"move": move, "axis": list(axis), "amount": amount, "unit": {"Spin": "deg/s", "Turn": "deg", "Slide": "m"}[move],
                                 "signal": signal, "rest": 0.0, "range": span, "animation": hint}
            if bright:
                self.bright.add(name)
        return self.part(name, pivot, parent)

    def level_triangles(self):
        """Drawn triangles per level (the collider proxies are never drawn)."""
        out = [0, 0, 0]
        for o in self.collection.objects:
            if o.type == 'MESH' and not self._proxy(o.name):
                out[1 if o.name.endswith("__L1") else 2 if o.name.endswith("__L2") else 0] += sum(len(p.vertices) - 2 for p in o.data.polygons)
        return out

    def signals(self, values, seconds=1.0):
        """Poses the model as the game would for these signal values ({} = rest pose); Spin parts turn for `seconds`."""
        turn, shift = {}, {}
        for name, m in (self.motion.items() if values else ()):
            v = values.get(m["signal"], 1.0 if m["signal"] == "always" else 0.0)
            if m["move"] == "Slide":
                shift[name] = tuple(c * m["amount"] * v for c in m["axis"])
            else:
                turn[name] = (tuple(m["axis"]), m["amount"] * v * (seconds if m["move"] == "Spin" else 1.0))
        self.pose(turn)
        self.slide(shift)

    def build_levels(self, build):
        plain = K.bake_surface
        if not self.bake:
            K.bake_surface = lambda tool, reach=0.0: None
        elif self.shade:
            K.bake_surface = lambda tool, reach=0.0: (plain(tool, reach), self.shade(tool.parts, reach))
        elif self.apart:
            def bake(tool, reach=0.0):
                plain(P.SimpleNamespace(parts=[p for p in tool.parts if p.name not in self.apart]), reach)
                for p in tool.parts:
                    if p.name in self.apart:
                        plain(P.SimpleNamespace(parts=[p]), reach)
            K.bake_surface = bake
        try:
            super().build_levels(build)
        finally:
            K.bake_surface = plain
        for name, yaw in self.facing.items():
            o = self.collection.objects[name]
            o.rotation_mode = 'QUATERNION'
            o.rotation_quaternion = Quaternion((0, 0, 1), math.radians(-yaw))
        for o in self.collection.objects:
            if o.type == 'MESH' and o.name.split("__")[0] in self.bright:
                col = o.data.color_attributes["Col"]
                data = [0.0] * (len(col.data) * 4)
                col.data.foreach_get("color_srgb", data)
                data[3::4] = [1.0] * len(col.data)
                col.data.foreach_set("color_srgb", data)
        show_occlusion()
        return self

    def write_to(self, module, out=None):
        """FBX, .blend and manifest: into `out`, or (default) to their places in the repository. build_gebaeude.py always
        names a folder and copies from there with --install (audited builds only)."""
        saved = (R.MODELS, R.HERE, P.HERE)
        category = self.category
        if out:
            R.MODELS, R.HERE, P.HERE, self.category = out, out, out, ""
        else:
            R.HERE = P.HERE = HERE
        home = R.HERE
        try:
            os.makedirs(os.path.join(R.MODELS, self.category), exist_ok=True)
            fbx = R.Robot.write(self, module)
        finally:
            R.MODELS, R.HERE, P.HERE = saved
            self.category = category
        path = os.path.join(home, "manifest", self.name + ".json")
        with open(path, encoding="utf-8") as fh:
            entry = json.load(fh)
        # the import rules find the model by this path, wherever the file was written
        entry["fbx"] = f"Assets/_Game/Art/Models/{category}/{self.name}.fbx"
        entry["footprint"] = list(self.footprint)
        entry["height"] = self.height
        pivots = {p.name: [round(c, 4) for c in p.pivot] for p in self.parts}
        parents = {p.name: p.parent.name if p.parent else None for p in self.parts}
        entry["moving"] = [{"name": n, "parent": parents[n], "pivot": pivots[n], **m} for n, m in self.motion.items()]
        entry["parts"] = {k: v for k, v in entry["parts"].items() if not self._proxy(k)}
        for name, yaw in self.facing.items():
            entry["anchors"][name]["yaw"] = yaw
        entry["colliders"] = {n: {"centre": [round((a + b) / 2, 4) for a, b in zip(lo, hi)], "size": [round(b - a, 4) for a, b in zip(lo, hi)]}
                              for n, (lo, hi) in self.boxes.items()}
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(entry, fh, indent=1, ensure_ascii=False)
            fh.write("\n")
        return fbx, path

    # ---- audits (rest pose, level 0)
    def _world(self, p):
        o = p.obj
        pts = [o.matrix_world @ v.co for v in o.data.vertices]
        return [Vector((q.x, q.z, q.y)) for q in pts], [tuple(f.vertices) for f in o.data.polygons]

    def clear_volume(self, lo, hi, ignore=()):
        """Names of the visible parts that reach into the box lo..hi."""
        bad = []
        c = [((lo[0], hi[0])[i & 1], (lo[1], hi[1])[i >> 1 & 1], (lo[2], hi[2])[i >> 2 & 1]) for i in range(8)]
        faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        tree = BVHTree.FromPolygons([Vector(q) for q in c], faces)
        for p in self.parts:
            if self._proxy(p.name) or p.name in ignore or not p.obj.data.polygons:
                continue
            pts, polys = self._world(p)
            inside = [q for q in pts if all(lo[i] < q[i] < hi[i] for i in range(3))]
            if inside or BVHTree.FromPolygons(pts, polys).overlap(tree):
                bad.append((p.name, tuple(round(v, 2) for v in inside[0]) if inside else "crosses"))
        return bad

    def uncovered(self, lo=0.25, hi=2.0, slack=0.13, ignore=()):
        """Shapes between lo and hi metres height that no collider box covers: {part: [points]}."""
        out = {}
        for p in self.parts:
            if self._proxy(p.name) or p.name in ignore:
                continue
            pts, polys = self._world(p)
            probes = pts + [sum((pts[i] for i in f), Vector()) / len(f) for f in polys]
            for q in probes:
                if lo < q.y < hi and not any(all(a[i] - slack <= q[i] <= b[i] + slack for i in range(3)) for a, b in self.boxes.values()):
                    out.setdefault(p.name, set()).add((round(q.x, 1), round(q.y, 1), round(q.z, 1)))
        return out


def furniture_rules(r, mod):
    """Rules of a module with FURNITURE = True, in place of the pump kit's building rules: a piece of furniture on a grid cell has
    no status lamp, console, port or least height. PARTS and ANCHORS have to be there, a collider too, and every point stays
    5 cm inside the footprint, so two pieces on neighbouring cells never touch."""
    parts, anchors = {p.name for p in r.parts}, {n for n, _, _ in r.anchors}
    bad = [f"part {n} missing" for n in mod.PARTS if n not in parts]
    bad += [f"anchor {n} missing" for n in getattr(mod, "ANCHORS", ()) if n not in anchors]
    if not any(r._proxy(n) for n in parts):
        bad.append("no collider proxy")
    lo, hi = r.visible_bounds()
    for i, axis, side in ((0, "x", r.footprint[0]), (2, "z", r.footprint[1])):
        if lo[i] < 0.05 - side / 2 or hi[i] > side / 2 - 0.05:
            bad.append(f"{axis} {lo[i]:.3f}..{hi[i]:.3f} is not 5 cm inside the footprint of {side} m")
    if lo[1] < -0.04:
        bad.append(f"reaches {lo[1]:.3f} m below the foot")
    if abs(hi[1] - r.height) > 0.08:
        bad.append(f"top at {hi[1]:.3f} m, the rules assume {r.height} m")
    return bad


def check(r, mod):
    """Contract violations (empty = fine): the pump kit's building rules (furniture: its own) plus the module's clear volumes and
    motion list."""
    bad = furniture_rules(r, mod) if getattr(mod, "FURNITURE", False) else P.check(r, mod)
    names = {p.name for p in r.parts}
    for n in r.motion:
        if n not in names:
            bad.append(f"moving part {n} missing")
    for p in r.parts:
        if p.obj.rotation_quaternion.angle > 1e-6 or tuple(p.obj.scale) != (1, 1, 1):
            bad.append(f"{p.name} does not rest with identity rotation and scale")
    for title, lo, hi, ignore in getattr(mod, "CLEAR", ()):
        for name, where in r.clear_volume(lo, hi, ignore):
            bad.append(f"{title}: {name} reaches into it at {where}")
    for name, where in r.uncovered(ignore=getattr(mod, "UNCOVERED_OK", ())).items():
        bad.append(f"{name}: no collider at {sorted(where)[:6]} ({len(where)} points)")
    if getattr(mod, "BUDGET", None):
        bad += mesh_audit.budget_problems(r.level_triangles(), mod.BUDGET)
    return bad


# ------------------------------------------------------------------ review pictures
# EEVEE needs a GPU context, which a headless Blender on macOS does not get (it ends in the Metal driver); there the
# pictures come from Cycles on the CPU. PH_RENDER_ENGINE = BLENDER_EEVEE | CYCLES overrides the choice.
ENGINE = os.environ.get("PH_RENDER_ENGINE") or ("CYCLES" if sys.platform == "darwin" else "BLENDER_EEVEE")
CYCLES_SAMPLES = int(os.environ.get("PH_RENDER_SAMPLES", "24"))


def set_engine(scene):
    scene.render.engine = ENGINE
    if ENGINE == 'CYCLES':
        scene.cycles.device = 'CPU'
        scene.cycles.samples = CYCLES_SAMPLES
        scene.cycles.use_denoising = True
        scene.cycles.max_bounces = 3


def show_occlusion():
    """Multiplies the baked occlusion into the preview materials, as the Field Finish does (85 %)."""
    for mat in bpy.data.materials:
        if not mat.name.startswith("PH_") or not mat.use_nodes or mat.node_tree.nodes.get("AO"):
            continue
        nodes, links = mat.node_tree.nodes, mat.node_tree.links
        bsdf = nodes.get("Principled BSDF")
        if not bsdf or mat.name.startswith("PH_glow"):
            continue
        attr = nodes.new("ShaderNodeVertexColor")
        attr.name, attr.layer_name = "AO", "Col"
        ramp = nodes.new("ShaderNodeMapRange")
        ramp.inputs["To Min"].default_value = 0.15
        mix = nodes.new("ShaderNodeVectorMath")
        mix.operation = 'SCALE'
        mix.inputs[0].default_value = bsdf.inputs["Base Color"].default_value[:3]
        links.new(attr.outputs["Alpha"], ramp.inputs["Value"])
        links.new(ramp.outputs["Result"], mix.inputs["Scale"])
        links.new(mix.outputs[0], bsdf.inputs["Base Color"])


def _figure(scene, at, yaw):
    """1.8 m astronaut silhouette for scale (preview only)."""
    objs = []
    mats = {}
    for n, c in (("w", (0.8, 0.8, 0.8)), ("o", (0.9, 0.25, 0.03)), ("d", (0.03, 0.05, 0.07))):
        mats[n] = bpy.data.materials.new("Fig_" + n)
        mats[n].use_nodes = True
        mats[n].node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*c, 1)
    base = Matrix.Translation(K.B(at)) @ Matrix.Rotation(math.radians(-yaw), 4, 'Z')
    for pos, size, m in (((0, 0, 1.6), (0.17, 0.18, 0.2), "w"), ((0, 0.09, 1.6), (0.13, 0.12, 0.12), "d"), ((0, 0, 1.12), (0.22, 0.15, 0.32), "w"),
                         ((0, -0.2, 1.18), (0.17, 0.1, 0.24), "o"), ((0.29, 0, 1.1), (0.07, 0.08, 0.3), "o"), ((-0.29, 0, 1.1), (0.07, 0.08, 0.3), "o"),
                         ((0.11, 0, 0.42), (0.1, 0.11, 0.42), "w"), ((-0.11, 0, 0.42), (0.1, 0.11, 0.42), "w")):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=12)
        o = bpy.context.active_object
        o.matrix_world = base @ Matrix.Translation(pos) @ Matrix.Diagonal((*size, 1))
        o.data.materials.append(mats[m])
        for f in o.data.polygons:
            f.use_smooth = True
        objs.append(o)
    return objs


def shots(r, folder, views, size=(1280, 720), tag=""):
    """views: (name, eye, target, vertical fov[, figure (x, y, z, yaw)]) in Unity space. Everything added here is removed again."""
    os.makedirs(folder, exist_ok=True)
    scene = r.scene
    before = set(bpy.data.objects)
    K.setup_lighting(scene)
    scene.view_settings.view_transform = 'Standard'
    nodes = scene.world.node_tree.nodes
    nodes["Background"].inputs[0].default_value = (0.28, 0.45, 0.85, 1)
    nodes["Ambient"].inputs[0].default_value = (0.42, 0.46, 0.58, 1)
    for n, e, rot in (("Key", 3.4, (48, 0, 215)), ("Fill", 0.5, (65, 0, 20)), ("Rim", 0.4, (70, 0, 110))):
        o = bpy.data.objects[n]
        o.data.energy = e
        o.rotation_euler = tuple(math.radians(a) for a in rot)
    bpy.ops.mesh.primitive_plane_add(size=120, location=(0, 0, -0.03))
    ground = bpy.context.active_object
    g = bpy.data.materials.new("Ground")
    g.use_nodes = True
    g.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.16, 0.30, 0.08, 1)
    g.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1
    ground.data.materials.append(g)
    cam_data = bpy.data.cameras.new("Shot")
    cam_data.sensor_fit = 'VERTICAL'
    cam_data.clip_start = 0.05
    cam = bpy.data.objects.new("Shot", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    set_engine(scene)
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.image_settings.file_format = 'PNG'
    out = []
    for view in views:
        name, eye, target, fov = view[:4]
        figure = _figure(scene, view[4][:3], view[4][3]) if len(view) > 4 and view[4] else []
        cam_data.angle_y = math.radians(fov)
        cam.location = K.B(eye)
        cam.rotation_euler = (K.B(target) - K.B(eye)).to_track_quat('-Z', 'Y').to_euler()
        path = os.path.join(folder, f"{r.name}_{tag}{name}.png")
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        out.append(path)
        for o in figure:
            bpy.data.objects.remove(o)
    for o in list(bpy.data.objects):
        if o not in before:
            bpy.data.objects.remove(o)
    for m in [m for m in bpy.data.materials if m.name.startswith(("Fig_", "Ground"))]:
        bpy.data.materials.remove(m)
    return out
