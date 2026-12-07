"""Planet Harvest · robot kit (Blender 5.1, headless), on top of Tools/Blender/werkzeuge/werkzeug_kit.py.

What it adds to the tool kit:
  * three levels of detail in ONE FBX: the module's build(r) runs once per level; level 1 and 2 use fewer segments, thinner
    bevels and drop tiny shapes automatically. Their meshes hang as "<Part>__L1" / "<Part>__L2" below the LOD0 part, so the
    code-driven joints of the game move every level (Editor/RobotModelPostprocessor builds the LODGroup on import);
  * anchors (empties) for points the game needs (tool tip, ejection point);
  * two material slots at most per part: PH_finish (vertex colours) and PH_glow_*;
  * preview poses, so joints can be checked for collisions before the model reaches Unity.

------------------------------------------------------------------ JOINT CONTRACT (Assets/_Game/Machines/RobotRig.cs)
All coordinates are UNITY space: metres, x right, y up, z forward (working direction). Ground = y 0, origin centred below
the body. EVERY part has rest rotation identity; a joint turns about its own pivot. Names are fixed (game code looks them
up); parts marked * are optional.

  Rumpf                      body; child of the root. Everything below rides on it.
  Statusleuchte              status lamp, colour "lamp" (white, tinted by the game). Child of any body part.
  Sensorkopf*                look-around head, turns about y and x.
  Klappe*                    unload hatch, opens about x (negative = up/back). Anchor "Auswurf" = where material leaves.
  Luefter0..n*               fans, spin about y.
  Antenne0..n*               whip antennas, sway about x and z (pivot at the foot).

  legs  i = 0..n-1           order: front left, front right, (middle left, middle right,) rear left, rear right
    Huefte{i}                child of Rumpf; turns about y (swing of the leg)
    Oberschenkel{i}          child of Huefte{i}; pitch at the hip joint
    Unterschenkel{i}         child of Oberschenkel{i}; pivot = knee
    Fuss{i}                  child of Unterschenkel{i}; pivot = ankle. The sole is at y = 0 in the rest pose.
                             Hip joint, knee and ankle of one leg lie in ONE vertical plane through the hip axis. The knee
                             is bent clearly in the rest pose (inner angle 80..130 deg), knees point up and outwards.

  arm
    Drehkranz                child of Rumpf; slews about y
    Arm0                     child of Drehkranz; pivot = shoulder, pitch about x
    Arm1                     child of Arm0; pivot = elbow, pitch about x
    Kopf                     child of Arm1; pivot = wrist, pitch about x
    Bohrkopf                 child of Kopf; spinning tool (axis: precision z, giant x)
    anchor "Spitze"          child of Kopf: the point that touches the rock
                             Shoulder, elbow, wrist and tip have the same x (one vertical plane).
                             Rest pose = folded, compact, above the footprint.

  hydraulics  k = 0..n*      Zylinder{k} (pivot = its lower bolt) and Stange{k} (pivot = its far bolt) are children of two
                             different parts; the game turns both so they always point at each other. Model them along the
                             straight line between the two pivots, the rod long enough to stay inside the cylinder.

  tracks  s = L (x < 0), R   (sweeper)
    Rad_{s}{i}               wheels, spin about x
    KetteUnten_{s}, KetteOben_{s}     straight runs: links repeat every PITCH along z; the game slides them by less than one pitch
    KetteVorn_{s}, KetteHinten_{s}    half rounds, pivot = wheel centre, links repeat every PITCH / radius; turn about x
                             pi * radius must be a whole number of pitches, the straight length as well.
    Schild                   blade, lifts about x (pivot at the hull)
    Walzenarm                carries the drum, pitch about x; Walze = child, milling drum, spins about x
    anchor "Spitze"          child of Walzenarm: lowest front point of the drum
"""
import json
import math
import os
import sys
from types import SimpleNamespace

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "werkzeuge")))

import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Quaternion, Vector  # noqa: E402

import werkzeug_kit as K  # noqa: E402
from werkzeug_kit import (CRYSTAL, GLASS, JOINT, METAL, PAINTED, B, B_axis, Part, Tool, axis_frame, circle,  # noqa: E402,F401
                          rounded_path, rounded_rect, trs)

PROJECT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
MODELS = os.path.join(PROJECT, "Assets", "_Game", "Art", "Models")


def hexc(h):
    return tuple(int(h[i:i + 2], 16) / 255 for i in (1, 3, 5))


# Colours of Docs/Art/Referenzen/Referenz_Bergbau.png: light grey armour, safety orange joints, graphite frame, cyan light.
# Clean paint (ENTSCHEIDUNGEN #139): no baked dirt. The tool kit's own colours stay available.
K.PALETTE.update({
    "hull": (hexc("#D9D6CF"), PAINTED),
    "hull_shade": (hexc("#B4B2AD"), PAINTED),
    "hull_dark": (hexc("#8B8B8C"), PAINTED),
    "safety": (hexc("#F2761B"), PAINTED),
    "safety_dark": (hexc("#C95A12"), PAINTED),
    "graphite": (hexc("#41464E"), PAINTED),
    "graphite_dark": (hexc("#2B2F35"), PAINTED),
    "hazard": (hexc("#F7C531"), PAINTED),
    "chrome": (hexc("#C3C7CC"), METAL),
    "iron": (hexc("#6E7277"), METAL),
    "tooth": (hexc("#A39B8C"), METAL),
    "hose": (hexc("#1F2125"), JOINT),
    "glass": (hexc("#24495C"), GLASS),
    "lamp": ((0.98, 0.98, 0.98), CRYSTAL),
    "glow_cyan": (hexc("#22DDF0"), CRYSTAL),
    "glow_amber": (hexc("#FFB347"), CRYSTAL),
})

# Per level: share of round segments, bevel segments, smallest shape kept (share of the model size)
LEVELS = ((1.0, 2, 0.0), (0.5, 1, 0.02), (0.3, 0, 0.06))


class RobotPart(Part):
    """Part that thins itself out on the lower levels of detail. `keep=True` on a shape protects it from being dropped."""

    def _n(self, n):
        return max(6, int(round(n * LEVELS[self.tool.lod][0]))) if self.tool.lod else n

    def add(self, geo, matrix, color, bevel=0.0, angle=45.0, segments=2, keep=False):
        share, most, smallest = LEVELS[self.tool.lod]
        if smallest > 0 and not keep:
            m = matrix if matrix is not None else Matrix.Identity(4)
            pts = [m @ Vector(v) for v in geo[0]]
            size = max(max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3))
            if size < smallest * self.tool.size:
                return self
        if most == 0:
            bevel = 0.0
        return super().add(geo, matrix, color, bevel, angle, max(1, min(segments, most)))

    def cyl(self, matrix, radius, z0, z1, color, n=24, r1=None, bevel=0.003):
        return super().cyl(matrix, radius, z0, z1, color, self._n(n), r1, bevel)

    def ring(self, matrix, r_in, r_out, z0, z1, color, n=24, bevel=0.002):
        return super().ring(matrix, r_in, r_out, z0, z1, color, self._n(n), bevel)

    def lathe(self, matrix, profile, color, n=24, closed=False, bevel=0.0):
        return super().lathe(matrix, profile, color, self._n(n), closed, bevel)

    # ---- shapes the robots share
    def tube(self, a, b, radius, color, n=16, r1=None, bevel=0.002):
        """Round bar from point a to point b."""
        d = Vector(b) - Vector(a)
        return self.cyl(axis_frame(a, d), radius, 0, d.length, color, n, r1, bevel)

    def hose(self, points, radius, color="hose", bend=0.1, n=10):
        """Flexible line through the points with rounded corners."""
        return self.sweep(rounded_path(points, bend, 5 if self.tool.lod == 0 else 2), circle(radius, self._n(n)), color)

    def bolt(self, pos, axis, radius, color="iron", height=None):
        """Hexagon bolt head (dropped on lower levels)."""
        return super(RobotPart, self).cyl(axis_frame(pos, axis), radius, 0, height or radius * 0.7, color, 6, None, radius * 0.12) \
            if self.tool.lod == 0 else self

    def bolts(self, centre, axis, circle_radius, count, radius, color="iron", phase=0.0):
        """Ring of bolt heads around an axis."""
        m = axis_frame(centre, axis)
        for i in range(count):
            a = phase + 2 * math.pi * i / count
            self.bolt(tuple(m @ Vector((math.cos(a) * circle_radius, math.sin(a) * circle_radius, 0))), axis, radius, color)
        return self

    def joint(self, centre, radius, width, axis=(1, 0, 0), color="safety", cap="graphite", n=28):
        """Chunky round joint of the reference: coloured drum, dark caps with bolts on both faces, centred on the pivot."""
        axis = Vector(axis).normalized()
        c = Vector(centre)
        self.cyl(axis_frame(c - axis * width * 0.5, axis), radius, 0, width, color, n, None, radius * 0.1)
        for s in (-1, 1):
            face = c + axis * s * width * 0.5
            self.cyl(axis_frame(face, axis * s), radius * 0.72, 0, width * 0.07, cap, n, None, radius * 0.05)
            self.cyl(axis_frame(face + axis * s * width * 0.07, axis * s), radius * 0.3, 0, width * 0.05, "iron", max(8, n // 2), None, radius * 0.03)
            self.bolts(tuple(face + axis * s * width * 0.07), tuple(axis * s), radius * 0.52, 6, radius * 0.07)
        return self

    def stripes(self, pos, size, count, rot=(0, 0, 0), colors=("hazard", "graphite_dark")):
        """Hazard stripe plate in the local x-y plane, thickness along z."""
        w, h, t = size
        frame = trs(pos, rot)
        step = w / count
        for i in range(count):
            x = -w / 2 + step * (i + 0.5)
            self.box((x, 0, 0), (step, h, t), colors[i % 2], bevel=0, matrix=frame)
        return self


class Robot(Tool):
    """One robot model. The module's build(r) declares every part with r.part(...) and r.anchor(...)."""

    def __init__(self, name, category, description, size, ao_reach=None):
        super().__init__(name, category, description)
        self.lod = 0
        self.size = size                      # largest extent in metres, scales the detail limits
        self.reach = ao_reach or size * 0.12  # ambient occlusion reach
        self.levels = []
        self.anchors = []                     # (name, point, parent name)

    def part(self, name, pivot=(0, 0, 0), parent=None):
        if isinstance(parent, str):
            parent = next(p for p in self.parts if p.name == parent)
        p = RobotPart(self, name, pivot, parent)
        self.parts.append(p)
        return p

    def anchor(self, name, point, parent):
        if self.lod == 0:
            self.anchors.append((name, tuple(point), parent if isinstance(parent, str) else parent.name))

    def build_levels(self, build):
        for lod in range(len(LEVELS)):
            self.lod = lod
            self.parts = []
            build(self)
            for p in self.parts:
                p.finish()
            bpy.context.view_layer.update()
            K.bake_surface(SimpleNamespace(parts=[p for p in self.parts if len(p.obj.data.polygons) > 0]), self.reach)
            self.levels.append(self.parts)
        main = {p.name: p for p in self.levels[0]}
        for lod in (1, 2):
            objs = {p.name: p.obj for p in self.levels[lod]}
            for name, obj in objs.items():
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
        for p in self.parts:           # a level-1 object may have claimed the plain name first (Blender adds .001)
            p.obj.name = p.name
            p.obj.data.name = p.name
        for name, point, parent in self.anchors:
            owner = main[parent]
            o = bpy.data.objects.new(name, None)
            o.empty_display_size = self.size * 0.03
            self.collection.objects.link(o)
            o.parent = owner.obj
            o.location = B(point) - B(owner.pivot)
        bpy.context.view_layer.update()
        self.show_level(0)
        return self

    def show_level(self, level):
        for o in self.collection.objects:
            if o.type != 'MESH':
                continue
            l = 1 if o.name.endswith("__L1") else 2 if o.name.endswith("__L2") else 0
            o.hide_render = l != level
            o.hide_viewport = False

    def pose(self, joints):
        """Preview pose {part: (axis, degrees)} in Unity sense (positive = AngleAxis(+degrees) in the game); {} = rest."""
        for p in self.parts:
            p.obj.rotation_quaternion = Quaternion()
        for name, (axis, degrees) in joints.items():
            self.obj(name).rotation_quaternion = Quaternion(B_axis(axis), math.radians(-degrees))
        bpy.context.view_layer.update()

    def level_triangles(self):
        out = [0, 0, 0]
        for o in self.collection.objects:
            if o.type == 'MESH':
                l = 1 if o.name.endswith("__L1") else 2 if o.name.endswith("__L2") else 0
                out[l] += sum(len(p.vertices) - 2 for p in o.data.polygons)
        return out

    def _merge_slots(self):
        finish = bpy.data.materials.new("PH_finish")
        glows = {}
        for o in self.collection.objects:
            if o.type != 'MESH' or not o.data.materials:
                continue
            me = o.data
            names, remap = [], []
            for m in me.materials:
                n = "PH_glow" if m.name.startswith("PH_glow") else "PH_finish"
                if n not in names:
                    names.append(n)
                remap.append(names.index(n))
            idx = [0] * len(me.polygons)
            me.polygons.foreach_get("material_index", idx)
            me.materials.clear()
            for n in names:
                if n == "PH_finish":
                    me.materials.append(finish)
                else:
                    glows.setdefault(n, bpy.data.materials.new("PH_glow_light"))
                    me.materials.append(glows[n])
            me.polygons.foreach_set("material_index", [remap[i] for i in idx])

    def write(self, module):
        """Saves the .blend (full palette), then the FBX with merged slots and the manifest entry."""
        self.pose({})
        tris = self.level_triangles()
        lo, hi = self.bounds()
        blend = os.path.join(HERE, "blend", self.name + ".blend")
        os.makedirs(os.path.dirname(blend), exist_ok=True)
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True)
        self._merge_slots()
        fbx = os.path.join(MODELS, self.category, self.name + ".fbx")
        objs = [self.root] + list(self.root.children_recursive)
        for o in bpy.context.view_layer.objects:
            o.select_set(o in objs)
        bpy.context.view_layer.objects.active = self.root
        bpy.ops.export_scene.fbx(
            filepath=fbx, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
            apply_scale_options='FBX_SCALE_UNITS', axis_forward='Y', axis_up='Z', bake_space_transform=False,
            mesh_smooth_type='OFF', use_mesh_modifiers=True, colors_type='SRGB', add_leaf_bones=False, bake_anim=False,
            path_mode='STRIP', embed_textures=False, use_custom_props=False)
        entry = {
            "name": self.name, "description": self.description,
            "fbx": fbx.replace("\\", "/")[fbx.replace("\\", "/").find("Assets/"):], "module": module,
            "parts": {p.name: {"pivot": [round(c, 4) for c in p.pivot], "parent": p.parent.name if p.parent else None} for p in self.parts},
            "anchors": {n: {"point": [round(c, 4) for c in pt], "parent": pr} for n, pt, pr in self.anchors},
            "size": [round(hi[i] - lo[i], 3) for i in range(3)], "lo": [round(c, 3) for c in lo], "hi": [round(c, 3) for c in hi],
            "triangles": tris,
        }
        path = os.path.join(HERE, "manifest", self.name + ".json")
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(entry, fh, indent=1, ensure_ascii=False)
            fh.write("\n")
        return fbx


# ------------------------------------------------------------------ contract check
def check(r, legs=0, arm=False, tracks=False):
    """Returns a list of contract violations (empty = fine)."""
    bad = []
    parts = {p.name: p for p in r.parts}
    anchors = {n: (pt, pr) for n, pt, pr in r.anchors}

    def need(name, parent=None):
        if name not in parts:
            bad.append(f"part {name} missing")
            return None
        actual = parts[name].parent.name if parts[name].parent else None
        if parent and actual != parent:
            bad.append(f"{name}: parent {actual} instead of {parent}")
        return parts[name]

    need("Rumpf")
    need("Statusleuchte")
    if "Spitze" not in anchors:
        bad.append("anchor Spitze missing")
    if "Auswurf" not in anchors:
        bad.append("anchor Auswurf missing")
    for i in range(legs):
        h, u, l, f = need(f"Huefte{i}", "Rumpf"), need(f"Oberschenkel{i}", f"Huefte{i}"), \
            need(f"Unterschenkel{i}", f"Oberschenkel{i}"), need(f"Fuss{i}", f"Unterschenkel{i}")
        if not (h and u and l and f):
            continue
        axis = Vector(h.pivot)
        flat = Vector((f.pivot[0] - axis.x, 0, f.pivot[2] - axis.z))
        if flat.length < 1e-3:
            bad.append(f"leg {i}: ankle straight below the hip axis")
            continue
        side = flat.normalized().cross(Vector((0, 1, 0)))
        for joint in (u, l):
            off = (Vector(joint.pivot) - axis).dot(side)
            if abs(off) > 0.01:
                bad.append(f"leg {i}: {joint.name} is {off:.3f} m beside the leg plane")
        a, b = Vector(u.pivot) - Vector(l.pivot), Vector(f.pivot) - Vector(l.pivot)
        angle = math.degrees(a.angle(b))
        if not 80 <= angle <= 130:
            bad.append(f"leg {i}: knee angle {angle:.0f} deg")
        low = min((f.obj.matrix_world @ v.co).z for v in f.obj.data.vertices) if len(f.obj.data.vertices) else 9
        if abs(low) > 0.02 * r.size:
            bad.append(f"leg {i}: sole at y {low:.3f}")
    if arm:
        need("Drehkranz", "Rumpf"), need("Arm0", "Drehkranz"), need("Arm1", "Arm0"), need("Kopf", "Arm1"), need("Bohrkopf", "Kopf")
        if all(n in parts for n in ("Arm0", "Arm1", "Kopf")) and "Spitze" in anchors:
            xs = [parts[n].pivot[0] for n in ("Arm0", "Arm1", "Kopf")] + [anchors["Spitze"][0][0]]
            if max(xs) - min(xs) > 0.01:
                bad.append(f"arm joints are not in one plane: x {xs}")
    if tracks:
        for s in "LR":
            for n in ("KetteUnten_", "KetteOben_", "KetteVorn_", "KetteHinten_"):
                need(n + s)
            need(f"Rad_{s}0")
        need("Schild"), need("Walzenarm"), need("Walze", "Walzenarm")
    k = 0
    while f"Zylinder{k}" in parts or f"Stange{k}" in parts:
        if f"Zylinder{k}" not in parts or f"Stange{k}" not in parts:
            bad.append(f"hydraulic {k}: Zylinder or Stange missing")
        k += 1
    return bad
