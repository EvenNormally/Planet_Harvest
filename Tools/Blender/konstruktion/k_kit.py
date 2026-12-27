"""Planet Harvest · construction kit (Blender 5.x, headless): the player's building parts on the building kit.

A layer on ../gebaeude/gebaeude_kit.py, which stays untouched: Pen, levels of detail, baked occlusion, clean shapes, FBX and
manifest are the same. Other rules hold for a part that is put together with others hundreds of times:

  CONSTRUCTION CONTRACT   a module with CONSTRUCTION = True is checked by check() below instead of the grid building rules: no
                          status lamp, no console, no port, no level marks, no least height. Instead: one drawn object, exact
                          module lengths on EVERY level of detail, nothing outside the module volume, the colliders of COLLIDERS;
  TILTED COLLIDERS        slope() adds a "COL_Box_*" proxy whose object is turned (runs of stairs and ramp). The mesh stays an
                          upright box in its own frame, so a BoxCollider made from its bounds lies exactly on the slope;
  SHADE                   shapes are let into each other to save faces, so many of their points lie inside a neighbour and would
                          bake black. Such a point takes the light of the place where its edge comes out (lift_buried);
                          EVEN_CELL = 4 gives equal modules inside one part the same shade (platform = four floor plates).

A module provides
    CONSTRUCTION = True
    NAME, DESCRIPTION, SIZE         FBX name, text, extent that sets the thresholds of the audit
    LO, HI                          module volume in metres; no visible point may leave it (0.1 mm)
    EXACT                           {"x": (lo, hi), ...} axes on which every level of detail must reach both limits (0.1 mm)
    COLLIDERS                       names without "COL_Box_"
    BUDGET                          (lod0, lod1, lod2) most triangles; level 1 <= 35 %, level 2 <= 8 % of level 0
    CLEAR (optional)                (title, lo, hi): volumes no visible geometry may enter (door opening)
    GROUND (optional)               ground of the mesh audit, default None: plates hang below y = 0 and walls reach into them, so
                                    every side counts as visible
    AUDIT_ALLOW, JOINT_ALLOW        exceptions with reason (../common/README.md, k_fugen.py)
    INSERT (optional)               a leaf that the game hangs into a frame and moves as a whole (k_einsatz.py): its own volume in LO/HI,
                                    no joint check, EXACT is free. Everything else holds for it like for the parts of the grid
    VIEWS, LIFT                     review pictures; LIFT raises the part above the picture's ground
    build(r)                        draws the part and declares the colliders (runs once per level of detail)
"""
import json
import math
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
KITS = os.path.dirname(HERE)
for folder in ("common", "pumpen", "gebaeude"):
    sys.path.insert(0, os.path.join(KITS, folder))

import bpy  # noqa: E402
from mathutils import Quaternion, Vector  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

import gebaeude_audit  # noqa: E402
import gebaeude_kit as G  # noqa: E402
import mesh_audit as A  # noqa: E402

K, P = G.K, G.P
CATEGORY = "Construction"
TOLERANCE = 1e-4

# findings name the k-files (this Blender process only)
G.SRC.modules = re.compile(r"^k\d\d_\w+\.py$")
G.SRC.helpers = re.compile(r"^(k_formen|g16_formen|pump_kit)\.py$")


# ------------------------------------------------------------------ shade
DIRS = K._hemisphere()
BALL = A._sphere(14)


def _light(bvh, p, n, reach, strength=0.8):
    """The occlusion of werkzeug_kit.bake_surface for one place."""
    t = n.orthogonal().normalized()
    b = n.cross(t)
    hit = 0.0
    for d in DIRS:
        loc, _, _, dist = bvh.ray_cast(p + n * 0.0015, t * d.x + b * d.y + n * d.z, reach)
        if loc is not None:
            hit += 1 - (dist / reach) * 0.6
    return max(0.0, 1 - strength * hit / len(DIRS))


def _buried(bvh, p):
    """Inside a neighbour: most directions leave through the back of a face."""
    back = 0
    for d in BALL:
        loc, normal, _, _ = bvh.ray_cast(p, d)
        back += loc is not None and normal.dot(d) > 0
    return back >= len(BALL) * 0.6


def _alpha(mesh, change):
    """change(list of one value per point) on the occlusion in the alpha of "Col"."""
    loops = [0] * len(mesh.loops)
    mesh.loops.foreach_get("vertex_index", loops)
    col = mesh.color_attributes["Col"]
    data = [0.0] * (len(loops) * 4)
    col.data.foreach_get("color_srgb", data)
    ao = [1.0] * len(mesh.vertices)
    for i, v in enumerate(loops):
        ao[v] = data[i * 4 + 3]
    change(ao)
    for i, v in enumerate(loops):
        data[i * 4 + 3] = ao[v]
    col.data.foreach_set("color_srgb", data)


def lift_buried(parts, reach):
    verts, polys = [], []
    for p in parts:
        base = len(verts)
        verts += [p.obj.matrix_world @ v.co for v in p.obj.data.vertices]
        polys += [[base + i for i in f.vertices] for f in p.obj.data.polygons]
    bvh = BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=0.0)
    for p in parts:
        me, mw = p.obj.data, p.obj.matrix_world
        links = {}
        for e in me.edges:
            a, b = e.vertices
            links.setdefault(a, []).append(b)
            links.setdefault(b, []).append(a)

        def change(ao):
            waiting = []
            for v in me.vertices:
                at, n = mw @ v.co, v.normal.normalized()
                if not _buried(bvh, at + n * 0.0005):
                    continue
                found = []
                for other in links.get(v.index, ()):
                    way = mw @ me.vertices[other].co - at
                    length = way.length
                    steps = min(24, int(length / 0.02))
                    for k in range(1, steps):
                        q = at + way * (k * 0.02 / length)
                        if not _buried(bvh, q + n * 0.0005):
                            found.append(_light(bvh, at + way * min(0.5, (k * 0.02 + 0.05) / length), n, reach))
                            break
                if found:
                    ao[v.index] = sum(found) / len(found)
                else:
                    waiting.append(v.index)
            for i in waiting:
                near = [ao[j] for j in links.get(i, ()) if j not in waiting]
                ao[i] = sum(near) / len(near) if near else 0.8
        _alpha(me, change)


def even(parts, cell):
    """Modules of `cell` metres inside one part get the same shade: the lightest of the equal points (an edge that is an outer
    edge somewhere stays as light as the edge of a single plate)."""
    for p in parts:
        me = p.obj.data

        def change(ao):
            groups = {}
            for v in me.vertices:
                x, z = v.co.x / cell, v.co.y / cell                     # Blender y = Unity z
                nx, nz = v.normal.x, v.normal.y
                # a point on the seam belongs to the module its normal points away from
                cx, cz = math.floor(x - nx * 1e-3), math.floor(z - nz * 1e-3)
                key = (round((x - cx) * cell, 3), round((z - cz) * cell, 3), round(v.co.z, 4), round(nx, 1) + 0.0, round(nz, 1) + 0.0)
                groups.setdefault(key, []).append(v.index)
            for g in groups.values():
                best = max(ao[i] for i in g)
                for i in g:
                    ao[i] = best
        _alpha(me, change)


# ------------------------------------------------------------------ one part
class Construction(G.Building):
    def __init__(self, mod):
        # the building class wants these three; the contract of this kit does not use them
        mod.FOOTPRINT = (mod.HI[0] - mod.LO[0], mod.HI[2] - mod.LO[2])
        mod.HEIGHT = mod.HI[1]
        super().__init__(mod)
        self.mod = mod
        self.category = CATEGORY
        self.reach = getattr(mod, "AO_REACH", 0.3)
        self.tilt = {}

    def slope(self, name, centre, size, degrees):
        """Box collider turned about x: positive = +z goes up (Unity: Quaternion.AngleAxis(-degrees, right))."""
        if self.lod:
            return
        self.collider(name, centre, size)
        self.tilt[P.COLLIDER + name] = degrees

    def _lean(self):
        for name, degrees in self.tilt.items():
            self.obj(name).rotation_quaternion = Quaternion((1, 0, 0), math.radians(degrees))
        bpy.context.view_layer.update()

    def pose(self, joints):
        super().pose(joints)
        self._lean()

    def build_levels(self, build):
        plain = K.bake_surface

        def bake(tool, reach=0.0):
            plain(tool, reach)
            lift_buried(tool.parts, reach)
            if getattr(self.mod, "EVEN_CELL", 0):
                even(tool.parts, self.mod.EVEN_CELL)
        K.bake_surface = bake
        try:
            super().build_levels(build)
        finally:
            K.bake_surface = plain
        self._lean()
        return self

    def level_bounds(self, level):
        lo, hi = [1e9] * 3, [-1e9] * 3
        for p in self.levels[level]:
            try:
                o = p.obj
                if self._proxy(o.name):
                    continue
            except ReferenceError:              # an empty object of a lower level was removed
                continue
            for v in o.data.vertices:
                q = o.matrix_world @ v.co
                for i, c in enumerate((q.x, q.z, q.y)):
                    lo[i], hi[i] = min(lo[i], c), max(hi[i], c)
        return lo, hi

    def write_to(self, module, out=None):
        fbx, path = super().write_to(module, out)
        with open(path, encoding="utf-8") as fh:
            entry = json.load(fh)
        for key in ("footprint", "height", "moving"):
            entry.pop(key, None)
        entry["volume"] = {"lo": list(self.mod.LO), "hi": list(self.mod.HI)}
        if getattr(self.mod, "INSERT", None):
            entry["insert"] = self.mod.INSERT
        for name, degrees in self.tilt.items():
            entry["colliders"][name]["unity_euler"] = [round(-degrees, 4), 0, 0]
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(entry, fh, indent=1, ensure_ascii=False)
            fh.write("\n")
        return fbx, path


# ------------------------------------------------------------------ contract
def check(r, mod):
    """Contract violations of a construction part (empty = fine)."""
    bad = []
    if not getattr(mod, "CONSTRUCTION", False):
        return [f"{mod.__name__} has no CONSTRUCTION = True"]
    drawn = [p for p in r.parts if not r._proxy(p.name)]
    if len(drawn) != 1:
        bad.append(f"{len(drawn)} drawn objects {[p.name for p in drawn]}: one part = one object (up to 1000 of them stand in a scene)")
    if r.motion or r.anchors:
        bad.append("moving parts and anchors have no meaning here")
    for p in r.parts:
        if p.name not in r.tilt and p.obj.rotation_quaternion.angle > 1e-6 or tuple(p.obj.scale) != (1, 1, 1):
            bad.append(f"{p.name} does not rest with identity rotation and scale")
    for p in drawn:
        slots = {("PH_glow" if m.name.startswith("PH_glow") else "PH_finish") for m in p.obj.data.materials}
        if len(slots) > (2 if getattr(mod, "GLOW", False) else 1):
            bad.append(f"{p.name} needs {len(slots)} material slots (GLOW = True allows the second)")
    have = sorted(n[len(P.COLLIDER):] for n in r.boxes)
    if have != sorted(mod.COLLIDERS):
        bad.append(f"colliders {have}, expected {sorted(mod.COLLIDERS)}")
    exact = getattr(mod, "EXACT", {}) if getattr(mod, "INSERT", None) else mod.EXACT
    for level in range(3):
        lo, hi = r.level_bounds(level)
        for i, axis in enumerate("xyz"):
            if lo[i] < mod.LO[i] - TOLERANCE or hi[i] > mod.HI[i] + TOLERANCE:
                bad.append(f"LOD{level}: {axis} {lo[i]:.4f}..{hi[i]:.4f} leaves the module volume {mod.LO[i]}..{mod.HI[i]}")
            if axis in exact:
                a, b = exact[axis]
                if abs(lo[i] - a) > TOLERANCE or abs(hi[i] - b) > TOLERANCE:
                    bad.append(f"LOD{level}: {axis} {lo[i]:.4f}..{hi[i]:.4f}, must be exactly {a}..{b}")
    for title, lo, hi in getattr(mod, "CLEAR", ()):
        for name, where in r.clear_volume(lo, hi):
            bad.append(f"{title}: {name} reaches into it at {where}")
    bad += A.budget_problems(r.level_triangles(), mod.BUDGET)
    return bad


def audit(r, mod, folder, shots=False):
    subject = gebaeude_audit.Building(r, mod)
    subject.ground = getattr(mod, "GROUND", None)
    return A.run(subject, folder, shots)


# ------------------------------------------------------------------ pictures
def shots(r, folder, views, size, tag="", lift=0.0):
    """gebaeude_kit.shots with the part raised above the ground of the picture (plates hang below y = 0)."""
    r.root.location.z = lift
    bpy.context.view_layer.update()
    try:
        return G.shots(r, folder, views, size, tag)
    finally:
        r.root.location.z = 0.0
        bpy.context.view_layer.update()
