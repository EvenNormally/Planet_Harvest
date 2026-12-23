"""Planet Harvest · geometry audit of every modelling kit (Blender 5.x). Reads meshes, changes nothing that is exported.

The kits call run(Subject) (fahrzeug_audit.py, gebaeude_audit.py, werkzeug_audit.py). Finished files are audited directly:

    blender --background --factory-startup --python Tools/Blender/common/mesh_audit.py -- --fbx FILE [FILE ...] --report DIR
            [--allow FILE.json] [--axes auto|kit|coast] [--ground auto|Y|none] [--size M] [--each] [--no-fail]

Every level of detail is checked in the rest pose with every upgrade part shown:

  hygiene   per part: double points inside one body (closer than 1e-5 m), faces without area, edges without length,
            sliver triangles, edges with more than two faces, loose points and edges, faces wound against their
            neighbour, closed bodies that are inside out, faces drawn twice, faces folded onto their neighbour
  zfight    triangles of two different bodies that face the same way and lie on each other (closer than 0.2 mm):
            they flicker. Tested at the middle of every triangle and, on large triangles, on a grid of points
            (those only count where the place can be seen from outside)
  near      the same, closer than max(1 mm, size * 0.00015): too close to say which one is in front (models below 1.25 m:
            size * 0.0008, a 0.5 m tool 0.4 mm)
  graze     triangles of two bodies that cut each other at less than 15 degrees while facing the same way: one shape
            seeps through the other
  open      open edges that can be seen: from the middle of the edge some direction reaches the outside without passing
            a surface that faces outwards (the game does not draw back faces; glass hides nothing)
  float     bodies that hang in the air: two bodies hold each other when they cut each other or come closer than
            max(4 mm, size * 0.0016); everything not joined to the largest group that way floats, also a group that
            only holds itself. A group that holds a whole part is left alone (a rotor runs clear of its duct), and
            upgrade parts do not count for the base model. What stands on the ground (Subject.ground) is held by it.
            Counted in bodies, not triangles
  motion    (level 0) every moving part at the ends and at half of its range (spin: every 30 degrees), everything else
            at rest (in buildings the parts of the same signal move along, as in the game): more touching face pairs with another part than at rest * 1.5 + 2 is a collision
  group     (level 0) the same rule for poses of several parts at once (AUDIT_GROUPS of the module)
  rider     (level 0) a vehicle surface inside the seated figure (RIDER_CLEAR of the module, see rider.py)

Where Subject.ground is given (buildings, ruins), whatever lies on or below the ground is not judged: nobody sees it.

A body is a connected set of faces. Every finding names the two parts, the lines that drew the two shapes (face layer
"src", mesh_clean.Sources), the number of triangles and the place in Unity coordinates.

Exceptions stand in the model module, each with its reason (an entry without one does not count):

    AUDIT_ALLOW = (
        (kind, part, other, where, radius, "reason"),
    )

An entry that names neither a part nor a place would switch the check off and is refused.
kind = hygiene | zfight | near | graze | open | float | motion | group | rider; part and other are names with * and ?
(either order; "*" = any); where = (x, y, z) in Unity coordinates with a radius in metres, or None for everywhere. A place
also covers its mirror image on the other side (x -> -x). For motion `part` is the moving part and `other` what it runs
into; for hygiene `other` is the text of the finding ("sliver triangles"); for rider `part` is the model part, `other` the limb.
"""
import fnmatch
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

COINCIDENT = 0.0002
FACING = 0.98
GRAZE = math.cos(math.radians(15))
KINDS = ("zfight", "near", "graze", "open", "float")
RANK = {k: i for i, k in enumerate(KINDS)}
ALLOWED_KINDS = ("hygiene",) + KINDS + ("motion", "group", "rider")
LOD_SHARE = (1.0, 0.35, 0.08)


def near_band(size):
    """A tenth of a pixel when the model fills a 1080p picture: layers closer than that cannot be told apart. At least 1 mm;
    models below 1.25 m are looked at from closer by (hand tools: 1 mm is more than a pixel there), the floor shrinks along."""
    return max(min(0.001, size * 0.0008), size * 0.00015)


def from_kit(p):
    """Blender -> Unity for the kits that map (x, y, z) to (x, z, y): tools, robots, vehicles, buildings."""
    return Vector((p[0], p[2], p[1]))


def from_coast(p):
    """Blender -> Unity for the older mapping (-x, -z, y): coast ruins, cannon, station."""
    return Vector((-p[0], p[2], -p[1]))


def rounded(p):
    return [round(c, 4) for c in p]


def budget_problems(tris, budget, shares=LOD_SHARE):
    """Contract texts for BUDGET = (lod0, lod1, lod2) triangles; level 1 and 2 also have to stay below a share of level 0."""
    bad = []
    if len(budget) != 3:
        return [f"BUDGET {budget} needs three numbers (lod0, lod1, lod2)"]
    for i, (count, most) in enumerate(zip(tris, budget)):
        if count > most:
            bad.append(f"LOD{i}: {count} triangles, budget {most}")
        if i and count > tris[0] * shares[i]:
            bad.append(f"LOD{i}: {count} triangles are {count / max(1, tris[0]):.1%} of LOD0, at most {shares[i]:.0%}")
    return bad


def _sphere(n):
    g = math.pi * (3 - math.sqrt(5))
    out = []
    for i in range(n):
        z = 1 - 2 * (i + 0.5) / n
        r = math.sqrt(max(0.0, 1 - z * z))
        out.append(Vector((math.cos(i * g) * r, math.sin(i * g) * r, z)))
    return out


# ------------------------------------------------------------------ what a kit hands over
class Piece:
    """One part on one level of detail. glass = one bool per material slot, or a function(bmesh) -> function(face) -> bool.
    decal = flat strips without a back laid over a surface: not judged for open edges, floating and grazing each other."""

    def __init__(self, name, mesh, matrix=None, glass=(), stage=0, decal=False):
        self.name, self.mesh, self.matrix, self.glass, self.stage = name, mesh, matrix or Matrix.Identity(4), glass, stage
        self.decal = decal


class Subject:
    """What run() needs to know about a model. A kit derives from it and fills in what it has."""
    name, size = "Model", 1.0
    allow = ()                  # AUDIT_ALLOW
    ground = None               # Blender z of the ground that carries standing bodies, None = nothing stands on it
    parent = {}                 # part -> parent part or None
    moves = ()                  # (part, kind turn|spin|slide|scale|stretch, axis, lo, hi) in Unity axes, rest 0 (scale: 1)
    groups = ()                 # AUDIT_GROUPS
    rider = None                # RIDER_CLEAR
    anchors = {}                # name -> Unity point (rider)
    cell = 0.0                  # metres: findings without a source line are gathered per cube of this size (0 = per side)
    to_unity = staticmethod(from_kit)

    def pieces(self):
        """[[Piece, ...] per level of detail]"""
        raise NotImplementedError

    def line(self, i):
        return i

    def drawn_by(self, i):
        return "?"

    def pose(self, turns=None, slides=None, scales=None):
        """turns {part: (axis, degrees)}, slides {part: offset}, scales {part: (x, y, z)}, all Unity; nothing = rest."""

    def apply(self, pose):
        """One entry of "poses" in AUDIT_GROUPS: a name the kit knows or a dict; returns its label."""
        self.pose(pose.get("turns"), pose.get("slides"), pose.get("scales"))
        return pose.get("name", "pose")

    def along(self, part, value):
        """[(part, kind, axis, value)] the game always moves together with `part` when that stands at `value`."""
        return []

    def matrix(self, part):
        """World matrix in the current pose."""
        return Matrix.Identity(4)

    shoot = None                # function(path, eye, target, fov) in Unity space, for close-ups


# ------------------------------------------------------------------ one level of detail
class Level:
    """All triangles of one level of detail in world space (Blender axes), rest pose."""

    def __init__(self, pieces, size, ground=None):
        self.size, self.ground = size, ground
        self.points, self.tris = [], []
        self.part, self.body, self.normal, self.src, self.stage, self.solid = [], [], [], [], [], []
        self.rims = []                  # (middle of an open edge, a triangle of its face)
        self.hygiene, self.lines = {}, {}
        self.ranges, self.trees = {}, {}
        self.bodies = 0
        self.open_bodies = set()
        self.decals = {p.name for p in pieces if p.decal}
        for p in pieces:
            if len(p.mesh.polygons):
                self._read(p)
        self.tree = BVHTree.FromPolygons(self.points, self.tris, all_triangles=True, epsilon=0.0)
        self.eps = max(2e-6, self.size * 2e-6)

    def _read(self, piece):
        name = piece.name
        bm = bmesh.new()
        bm.from_mesh(piece.mesh)
        mw = piece.matrix
        turn = mw.to_3x3()
        if max(abs(v.length - 1) for v in turn.col) > 1e-4 or turn.determinant() < 0:
            bm.transform(mw)                    # a scaled object (imported files): judge it in metres
            if turn.determinant() < 0:
                bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
            mw, turn = Matrix.Identity(4), Matrix.Identity(3)
        bm.normal_update()
        bm.verts.ensure_lookup_table()
        bm.faces.ensure_lookup_table()
        src = bm.faces.layers.int.get("src")
        if callable(piece.glass):
            clear = piece.glass(bm)
        else:
            slots = piece.glass

            def clear(f):
                return f.material_index < len(slots) and slots[f.material_index]
        found, lines = {}, {}

        def note(what, face=None):
            found[what] = found.get(what, 0) + 1
            if face is not None and src is not None:
                d = lines.setdefault(what, {})
                d[face[src]] = d.get(face[src], 0) + 1

        # bodies
        root = list(range(len(bm.verts)))

        def find(a):
            while root[a] != a:
                root[a] = root[root[a]]
                a = root[a]
            return a
        for e in bm.edges:
            a, b = find(e.verts[0].index), find(e.verts[1].index)
            if a != b:
                root[a] = b
        ids, open_body, volume, first = {}, {}, {}, {}
        body_of = []
        for f in bm.faces:
            b = ids.setdefault(find(f.verts[0].index), self.bodies + len(ids))
            body_of.append(b)
            first.setdefault(b, f)
            vs = [x.co for x in f.verts]
            volume[b] = volume.get(b, 0.0) + sum(vs[0].dot(vs[i].cross(vs[i + 1])) for i in range(1, len(vs) - 1)) / 6
        self.bodies += len(ids)

        # hygiene
        for a, b in bmesh.ops.find_doubles(bm, verts=bm.verts[:], dist=1e-5)["targetmap"].items():
            if find(a.index) == find(b.index):
                note("double points", a.link_faces[0] if a.link_faces else None)
        drawn = set()
        for f in bm.faces:
            area = f.calc_area()
            if area < 1e-10:
                note("faces without area", f)
            elif len(f.verts) == 3:
                longest = max(e.calc_length() for e in f.edges)
                height = 2 * area / longest
                if height < 2e-5 or height < longest * 5e-4:
                    note("sliver triangles", f)
            key = frozenset(x.index for x in f.verts)
            if key in drawn:
                note("faces drawn twice", f)
            drawn.add(key)
        base = len(self.tris)
        tri_of = {}
        for f in bm.faces:
            tri_of[f.index] = len(self.tris)
            n = (turn @ f.normal).normalized()
            ids_f = [len(self.points) + x.index for x in f.verts]
            solid = not clear(f)
            for i in range(1, len(ids_f) - 1):
                self.tris.append((ids_f[0], ids_f[i], ids_f[i + 1]))
                self.part.append(name)
                self.body.append(body_of[f.index])
                self.normal.append(n)
                self.src.append(f[src] if src is not None else 0)
                self.stage.append(piece.stage)
                self.solid.append(solid)
        for e in bm.edges:
            n = len(e.link_faces)
            if e.calc_length() < 1e-6:
                note("edges without length", e.link_faces[0] if n else None)
            if n > 2:
                note("edges with more than two faces", e.link_faces[0])
            elif n == 0:
                note("loose edges")
            elif n == 2 and e.link_loops[0].vert == e.link_loops[1].vert:
                note("faces wound against their neighbour", e.link_faces[0])
            elif n == 2 and e.link_faces[0].normal.dot(e.link_faces[1].normal) < -0.999 and min(f.calc_area() for f in e.link_faces) > 1e-9:
                note("faces folded onto their neighbour", e.link_faces[0])
            elif n == 1:
                f = e.link_faces[0]
                open_body[body_of[f.index]] = True
                self.rims.append((mw @ ((e.verts[0].co + e.verts[1].co) / 2), tri_of[f.index]))
        for x in bm.verts:
            if not x.link_edges:
                note("loose points")
        for b, vol in volume.items():
            if b not in open_body and vol < -1e-12:
                note("closed bodies inside out", first[b])
        self.open_bodies.update(open_body)
        self.points.extend(mw @ x.co for x in bm.verts)
        self.ranges[name] = (base, len(self.tris))
        if found:
            self.hygiene[name], self.lines[name] = found, lines
        bm.free()

    def centre(self, i):
        a, b, c = self.tris[i]
        return (self.points[a] + self.points[b] + self.points[c]) / 3

    def part_tree(self, name):
        if name not in self.trees:
            a, b = self.ranges[name]
            self.trees[name] = (BVHTree.FromPolygons(self.points, self.tris[a:b], all_triangles=True, epsilon=0.0),
                                *_box([self.points[i] for t in self.tris[a:b] for i in t]))
        return self.trees[name]

    def buried(self, p):
        """On or below the ground the model stands on: nobody sees it."""
        return self.ground is not None and p.z <= self.ground + 0.002

    # -- the checks: every one returns {triangle: (kind, other triangle, place)}
    def seen(self, p, n, stage, dirs, lift):
        """Can the place p (surface normal n) be seen from outside? Two free directions of the half space count."""
        free = 0
        for d in dirs:
            if d.dot(n) < 0.15:
                continue
            o = p + n * lift
            for _ in range(12):
                loc, _, j, _ = self.tree.ray_cast(o, d)
                if loc is None:
                    free += 1
                    break
                if self.solid[j] and self.stage[j] <= stage:
                    break
                o = loc + d * self.eps
            if free >= 2:
                return True
        return False

    def layers(self, band, flags):
        step = max(0.03, self.size * 0.004)         # large triangles: one probe about every `step`
        dirs = _sphere(32)
        for i in range(len(self.tris)):
            c, n, b = self.centre(i), self.normal[i], self.body[i]
            if self.buried(c):
                continue
            best = None
            for _, _, j, dist in self.tree.find_nearest_range(c, band):
                if self.body[j] != b and n.dot(self.normal[j]) >= FACING and (best is None or dist < best[0]):
                    best = (dist, j)
            if best:
                flags[i] = ("zfight" if best[0] < COINCIDENT else "near", best[1], c)
                continue
            p0, p1, p2 = (self.points[k] for k in self.tris[i])
            m = min(12, int(max((p1 - p0).length, (p2 - p0).length, (p2 - p1).length) / step))
            tries = 0
            for x in range(m if m > 1 else 0):
                for y in range(m - x):
                    p = p0 + (p1 - p0) * ((x + 1 / 3) / m) + (p2 - p0) * ((y + 1 / 3) / m)
                    if self.buried(p):
                        continue
                    best = None
                    for _, _, j, dist in self.tree.find_nearest_range(p, band):
                        if self.body[j] != b and n.dot(self.normal[j]) >= FACING and (best is None or dist < best[0]):
                            best = (dist, j)
                    if best and tries < 4:
                        tries += 1
                        if self.seen(p, n, max(self.stage[i], self.stage[best[1]]), dirs, band * 2.2):
                            flags[i] = ("zfight" if best[0] < COINCIDENT else "near", best[1], p)
                            break
                if i in flags or tries >= 4:
                    break

    def floats(self, found, ground=None):
        """Bodies that are not held by the model: two bodies hold each other when they cut each other or come closer than
        `reach`; whatever is not joined to the largest group that way hangs in the air. Every body is judged with the
        upgrade parts of its own stage and below, so a base part cannot lean on an upgrade. A group that holds a whole
        part is left alone: a moving part may run clear of the rest (rotor in its duct, track round its wheels). With a
        `ground` every group that reaches down to it stands there."""
        reach = max(0.004, self.size * 0.0016)
        tris_of = {}
        for i, b in enumerate(self.body):
            tris_of.setdefault(b, []).append(i)
        if len(tris_of) < 2:
            return
        links, middle, stands = set(), {}, set()
        for b, ts in tris_of.items():
            index = {}
            tris = [tuple(index.setdefault(k, len(index)) for k in self.tris[i]) for i in ts]
            pts = [None] * len(index)
            for k, at in index.items():
                pts[at] = self.points[k]
            middle[b] = sum(pts, Vector()) / len(pts)
            if ground is not None and min(p.z for p in pts) <= ground + reach:
                stands.add(b)
            tree = BVHTree.FromPolygons(pts, tris, all_triangles=True, epsilon=0.0)
            near = {self.body[j] for _, j in tree.overlap(self.tree)}
            for p in pts + [self.centre(i) for i in ts]:
                near.update(self.body[j] for _, _, j, _ in self.tree.find_nearest_range(p, reach))
            links.update((min(b, c), max(b, c)) for c in near if c != b)
        stage_of = {b: self.stage[ts[0]] for b, ts in tris_of.items()}
        for stage in sorted(set(stage_of.values())):
            root = {b: b for b in tris_of if stage_of[b] <= stage}

            def find(x):
                while root[x] != x:
                    root[x] = root[root[x]]
                    x = root[x]
                return x
            for x, y in links:
                if x in root and y in root:
                    x, y = find(x), find(y)
                    if x != y:
                        root[x] = y
            weight = {}
            for b in root:
                weight[find(b)] = weight.get(find(b), 0) + len(tris_of[b])
            whole = {}                              # part -> the groups its bodies are in
            for b in root:
                whole.setdefault(self.part[tris_of[b][0]], set()).add(find(b))
            free = {next(iter(groups)) for groups in whole.values() if len(groups) == 1}
            free.add(max(weight, key=weight.get))
            free.update(find(b) for b in stands if b in root)
            for b in root:
                if stage_of[b] == stage and find(b) not in free and self.part[tris_of[b][0]] not in self.decals:
                    found.append(("float", tris_of[b][0], tris_of[b][0], middle[b]))

    def grazes(self, flags):
        names = list(self.ranges)
        for ia, a in enumerate(names):
            ta, lo_a, hi_a = self.part_tree(a)
            fa = self.ranges[a][0]
            for b in names[ia:]:
                tb, lo_b, hi_b = self.part_tree(b)
                if _apart(lo_a, hi_a, lo_b, hi_b):
                    continue
                fb = self.ranges[b][0]
                for i, j in ta.overlap(tb):
                    i, j = fa + i, fb + j
                    if self.body[i] == self.body[j] or self.normal[i].dot(self.normal[j]) < GRAZE:
                        continue
                    for x, y in ((i, j), (j, i)):
                        if self.part[i] in self.decals and self.part[j] in self.decals:
                            continue
                        if x not in flags and not self.buried(self.centre(x)):
                            flags[x] = ("graze", y, self.centre(x))

    def open_rims(self, found):
        dirs = _sphere(48)
        eps = self.eps
        for point, tri in self.rims:
            stage, free = self.stage[tri], 0
            if self.part[tri] in self.decals or self.buried(point):
                continue
            for d in dirs:
                if self.ground is not None and d.z < 0:
                    continue                            # that way lies the ground
                o = point + d * eps
                for _ in range(24):
                    loc, _, j, _ = self.tree.ray_cast(o, d)
                    if loc is None:
                        free += 1
                        break
                    if self.solid[j] and self.stage[j] <= stage and self.normal[j].dot(d) > 1e-4:
                        break
                    o = loc + d * eps
            if free >= 2:
                found.append(("open", tri, tri, point))


def _box(pts):
    return Vector([min(p[k] for p in pts) for k in range(3)]), Vector([max(p[k] for p in pts) for k in range(3)])


def _apart(lo_a, hi_a, lo_b, hi_b):
    return any(hi_a[k] < lo_b[k] or lo_a[k] > hi_b[k] for k in range(3))


# ------------------------------------------------------------------ exceptions
class Allow:
    """AUDIT_ALLOW of a module; counts what every entry covers and lists the ones that are not filled in properly."""

    def __init__(self, entries):
        self.entries, self.used, self.wrong = [], {}, []
        for e in entries:
            text = str(e[:3]) if isinstance(e, (tuple, list)) else str(e)
            if not isinstance(e, (tuple, list)) or len(e) != 6:
                self.wrong.append(f"{text}: needs (kind, part, other, where, radius, reason)")
            elif e[0] not in ALLOWED_KINDS:
                self.wrong.append(f"{text}: unknown kind, one of {', '.join(ALLOWED_KINDS)}")
            elif not isinstance(e[5], str) or len(e[5].strip()) < 12:
                self.wrong.append(f"{text}: no reason given")
            elif e[3] is None and not str(e[1]).strip("*?") and not str(e[2]).strip("*?"):
                self.wrong.append(f"{text}: would silence the whole model, name a part or a place")
            else:
                self.entries.append(tuple(e))

    def covers(self, kind, a, b, place=None, both=True):
        """place = Unity coordinates; both = part and other may come in either order."""
        for i, (k, pa, pb, where, radius, _) in enumerate(self.entries):
            if k != kind:
                continue
            if not (fnmatch.fnmatchcase(a, pa) and fnmatch.fnmatchcase(b, pb)) and \
                    not (both and fnmatch.fnmatchcase(b, pa) and fnmatch.fnmatchcase(a, pb)):
                continue
            if where is not None and place is not None:
                w = Vector(where)
                if (place - w).length > radius and (Vector((-place.x, place.y, place.z)) - w).length > radius:
                    continue
            self.used[i] = self.used.get(i, 0) + 1
            return True
        return False

    def unused(self):
        return [e for i, e in enumerate(self.entries) if i not in self.used]


# ------------------------------------------------------------------ the audit
def _level(s, level, pieces, band, allow):
    lv = Level(pieces, s.size, s.ground)
    flags = {}
    lv.layers(band, flags)
    lv.grazes(flags)
    found = [(kind, i, j, place) for i, (kind, j, place) in flags.items()]
    lv.open_rims(found)
    lv.floats(found, s.ground)
    totals = {k: 0 for k in KINDS}
    passed = {k: 0 for k in KINDS}
    groups = {}
    for kind, i, j, place in found:
        place = s.to_unity(place)
        a, b = (lv.part[i], lv.src[i]), (lv.part[j], lv.src[j])
        if allow.covers(kind, a[0], b[0], place):
            passed[kind] += 1
            continue
        totals[kind] += 1
        if b < a:
            a, b = b, a
        side = "R" if place.x > 1e-3 else "L" if place.x < -1e-3 else "M"
        spot = tuple(math.floor(c / s.cell) for c in place) if s.cell and not (a[1] or b[1]) else None
        g = groups.setdefault((kind, a, b, side, spot), {"n": 0, "sum": Vector(), "lo": Vector((1e9,) * 3), "hi": Vector((-1e9,) * 3), "tris": []})
        g["n"] += 1
        g["sum"] += place
        g["tris"].append(i)
        for k in range(3):
            g["lo"][k], g["hi"][k] = min(g["lo"][k], place[k]), max(g["hi"][k], place[k])
    rows = []
    for (kind, a, b, side, _), g in groups.items():
        rows.append({"kind": kind, "parts": [a[0], b[0]], "lines": [s.line(a[1]), s.line(b[1])], "drawn_by": [s.drawn_by(a[1]), s.drawn_by(b[1])],
                     "count": g["n"], "side": side, "at": rounded(g["sum"] / g["n"]), "lo": rounded(g["lo"]), "hi": rounded(g["hi"]),
                     "_tris": g["tris"], "_normal": s.to_unity(sum((lv.normal[i] for i in g["tris"]), Vector()))})
    rows.sort(key=lambda r: (RANK[r["kind"]], -r["count"]))
    parts, hygiene, spared = {}, 0, 0
    for p, d in lv.hygiene.items():
        for what, n in d.items():
            if allow.covers("hygiene", p, what, both=False):
                spared += n
                continue
            hygiene += n
            lines = {}
            for i, k in lv.lines[p].get(what, {}).items():
                lines[s.line(i)] = lines.get(s.line(i), 0) + k
            parts.setdefault(p, {})[what] = {"count": n, "lines": lines}
    if spared:
        passed["hygiene"] = spared
    return lv, {"level": level, "triangles": len(lv.tris), "bodies": lv.bodies, "hygiene": hygiene, "hygiene_parts": parts,
                **totals, "allowed": passed, "findings": rows}


class _Posed:
    """The parts of level 0 in the current pose of the subject, with what they touch at rest."""

    def __init__(self, s, lv):
        self.s, self.lv = s, lv
        self.names = list(lv.ranges)
        self.home = {n: s.matrix(n).copy() for n in self.names}
        self.local, self.rest = {}, {}

    def geometry(self, n):
        if n not in self.local:
            lv, back = self.lv, self.home[n].inverted()
            a, b = lv.ranges[n]
            index, tris = {}, []
            for t in lv.tris[a:b]:
                tris.append(tuple(index.setdefault(i, len(index)) for i in t))
            pts = [None] * len(index)
            for i, k in index.items():
                pts[k] = back @ lv.points[i]
            self.local[n] = (pts, tris)
        return self.local[n]

    def at_rest(self, a, b):
        if (a, b) not in self.rest:
            self.rest[(a, b)] = len(self.lv.part_tree(a)[0].overlap(self.lv.part_tree(b)[0]))
        return self.rest[(a, b)]

    def tree(self, n):
        pts, tris = self.geometry(n)
        mw = self.s.matrix(n)
        world = [mw @ p for p in pts]
        return BVHTree.FromPolygons(world, tris, all_triangles=True, epsilon=0.0), *_box(world)


def _rides(parent, n, top):
    while n is not None:
        if n == top:
            return True
        n = parent.get(n)
    return False


def _values(kind, lo, hi):
    if kind == "spin":
        return list(range(30, 360, 30))
    if kind == "scale":
        return sorted({lo, (lo + 1) / 2, (hi + 1) / 2, hi} - {1})
    return sorted({lo, lo / 2, hi / 2, hi} - {0})


def _pose_args(moves):
    """[(part, kind, axis, value)] -> arguments of Subject.pose; several moves of one part add up."""
    turns, slides, scales = {}, {}, {}
    for part, kind, axis, value in moves:
        axis = Vector(axis)
        if kind in ("turn", "spin"):
            turns[part] = (tuple(axis), value)
        elif kind == "slide":
            slides[part] = tuple(Vector(slides.get(part, (0, 0, 0))) + axis * value)
        else:                                       # scale = the whole part, stretch = only along the axis
            scales[part] = tuple(max(1e-4, value) if kind == "scale" or abs(c) > 0.5 else 1.0 for c in axis)
    return turns, slides, scales


def _motion(s, posed, allow):
    """Every moving part through its range against everything that does not move with it."""
    lv, names = posed.lv, posed.names
    worst, passed = {}, 0
    for name, kind, axis, lo, hi in s.moves:
        if name not in lv.ranges:
            continue
        moved = [n for n in names if _rides(s.parent, n, name)]
        still = [n for n in names if n not in moved]
        for value in _values("scale" if kind == "stretch" else kind, lo, hi):
            along = [m for m in s.along(name, value) if m[0] in lv.ranges]
            s.pose(*_pose_args([(name, kind, axis, value)] + along))
            drift = {b: posed.tree(b) for b in still if any(_rides(s.parent, b, m[0]) for m in along)}
            for a in moved:
                ta, lo_a, hi_a = posed.tree(a)
                for b in still:
                    tb, lo_b, hi_b = drift.get(b) or lv.part_tree(b)
                    if _apart(lo_a, hi_a, lo_b, hi_b):
                        continue
                    n = len(ta.overlap(tb))
                    if n and n > posed.at_rest(a, b) * 1.5 + 2:
                        if allow.covers("motion", name, b, both=False):
                            passed += 1
                            continue
                        key = (name, a, b)
                        if key not in worst or n > worst[key]["pairs"]:
                            worst[key] = {"part": name, "kind": kind, "value": round(value, 4), "moved": a, "other": b, "pairs": n, "rest": posed.at_rest(a, b)}
    s.pose()
    return sorted(worst.values(), key=lambda r: -r["pairs"]), passed


def _group_poses(s, group):
    """(label, function that poses the model) for one entry of AUDIT_GROUPS."""
    if group.get("poses"):
        return [(None, lambda p=p: s.apply(p)) for p in group["poses"]]
    moves = [m for m in s.moves if m[0] in group["parts"]]
    out = []
    for f in (-1.0, -0.75, -0.5, -0.25, 0.25, 0.5, 0.75, 1.0):
        at = []
        for part, kind, axis, lo, hi in moves:
            rest = 1.0 if kind in ("scale", "stretch") else 0.0
            value = f * 180 if kind == "spin" else rest + (hi - rest) * f if f > 0 else rest + (lo - rest) * -f
            if value != rest:
                at.append((part, kind, axis, value))
        if at:
            out.append((f"{f:+.0%}", lambda at=at: s.pose(*_pose_args(at))))
    return out


def _groups(s, posed, allow):
    """Poses of several parts at once: every pair of parts whose relative place changed is compared with the rest pose."""
    worst, passed, wrong = {}, 0, []
    for g in s.groups:
        g = g if isinstance(g, dict) else {"parts": tuple(g)}
        title = g.get("name") or " + ".join(g.get("parts", ())) or "pose"
        for n in g.get("parts", ()):
            if n not in posed.lv.ranges:
                wrong.append(f"AUDIT_GROUPS {title}: no part {n}")
        mine = {n for n in posed.names if any(_rides(s.parent, n, top) for top in g["parts"])} if g.get("parts") else set(posed.names)
        steps = _group_poses(s, g)
        if not steps:
            wrong.append(f"AUDIT_GROUPS {title}: neither poses nor declared motions of its parts")
        for label, act in steps:
            s.pose()
            label = act() or label
            shift = {n: s.matrix(n) @ posed.home[n].inverted() for n in posed.names}
            cache = {}

            def tree(n):
                if n not in cache:
                    still = all(abs(shift[n][i][k] - (i == k)) < 1e-6 for i in range(4) for k in range(4))
                    cache[n] = posed.lv.part_tree(n) if still else posed.tree(n)
                return cache[n]
            for ia, a in enumerate(posed.names):
                for b in posed.names[ia + 1:]:
                    if a not in mine and b not in mine:
                        continue
                    if all(abs(shift[a][i][k] - shift[b][i][k]) < 1e-6 for i in range(4) for k in range(4)):
                        continue
                    ta, lo_a, hi_a = tree(a)
                    tb, lo_b, hi_b = tree(b)
                    if _apart(lo_a, hi_a, lo_b, hi_b):
                        continue
                    n = len(ta.overlap(tb))
                    if n and n > posed.at_rest(a, b) * 1.5 + 2:
                        if allow.covers("group", a, b):
                            passed += 1
                            continue
                        key = (title, a, b)
                        if key not in worst or n > worst[key]["pairs"]:
                            worst[key] = {"group": title, "pose": label, "moved": a, "other": b, "pairs": n, "rest": posed.at_rest(a, b)}
    s.pose()
    return sorted(worst.values(), key=lambda r: -r["pairs"]), passed, wrong


def _shots(s, lv, rows, folder, band, count=8):
    """Close-ups of the largest findings of level 0, the triangles in question in red."""
    mat = bpy.data.materials.new("PH_audit")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out, glow = nt.nodes.new("ShaderNodeOutputMaterial"), nt.nodes.new("ShaderNodeEmission")
    glow.inputs[0].default_value, glow.inputs[1].default_value = (1, 0.02, 0.02, 1), 4.0
    nt.links.new(glow.outputs[0], out.inputs[0])
    lo, hi = _box(lv.points)
    middle = s.to_unity((lo + hi) / 2)
    paths = []
    for k, row in enumerate(rows[:count]):
        pts, faces = [], []
        for i in row["_tris"]:
            n = lv.normal[i] * max(band * 0.3, 0.0004)
            faces.append(tuple(range(len(pts), len(pts) + 3)))
            pts += [lv.points[j] + n for j in lv.tris[i]]
        me = bpy.data.meshes.new("Befund")
        me.from_pydata([tuple(p) for p in pts], [], faces)
        me.materials.append(mat)
        o = bpy.data.objects.new("Befund", me)
        bpy.context.scene.collection.objects.link(o)
        target, normal = Vector(row["at"]), row["_normal"]
        if normal.length < 0.2 * row["count"]:
            normal = target - middle
        look = (normal.normalized() + Vector((0.25, 0.35, 0.2))).normalized()
        reach = (Vector(row["hi"]) - Vector(row["lo"])).length
        path = os.path.join(folder, f"{s.name}_audit_{k:02d}_{row['kind']}.png")
        s.shoot(path, tuple(target + look * max(reach * 2.6, s.size * 0.06, 0.18)), tuple(target), 34.0)
        paths.append(path)
        bpy.data.objects.remove(o)
    return paths


def _text(report, allow, full):
    """The lines of the console (full = False: only the largest findings) and of the text report."""
    out = [f"{report['name']}: zfight < {COINCIDENT * 1000:.1f} mm, near < {report['near_below_m'] * 1000:.1f} mm",
           "level  triangles  hygiene  zfight   near  graze   open  float   allowed"]
    for r in report["levels"]:
        out.append(f"L{r['level']}     {r['triangles']:9d}  {r['hygiene']:7d}  {r['zfight']:6d} {r['near']:6d} {r['graze']:6d} {r['open']:6d} {r['float']:6d}   {sum(r['allowed'].values())}")
    out.append(f"motion collisions {len(report['motion'])} (allowed {report['motion_allowed']})")
    if "groups" in report:
        out.append(f"group collisions {len(report['groups'])} (allowed {report['groups_allowed']})")
    if "rider" in report:
        out.append(f"rider clearance {len(report['rider'])} (allowed {report['rider_allowed']})")
    for r in report["levels"]:
        for part, d in r["hygiene_parts"].items():
            for what, e in d.items():
                lines = dict(sorted(e["lines"].items(), key=lambda kv: -kv[1])[:None if full else 4])
                out.append(f"L{r['level']} hygiene {part}: {e['count']} {what}, lines {lines}")
        for kind in KINDS:
            for row in [x for x in r["findings"] if x["kind"] == kind][:None if full else 6 if r["level"] == 0 else 3]:
                out.append(f"L{r['level']} {row['kind']:6s} {row['count']:5d}  {row['parts'][0]}:{row['lines'][0]} ({row['drawn_by'][0]}) x "
                           f"{row['parts'][1]}:{row['lines'][1]} ({row['drawn_by'][1]}) at {tuple(row['at'])} {row['side']}")
    some = None if full else 14
    for m in report["motion"][:some]:
        out.append(f"motion {m['part']} {m['kind']} {m['value']}: {m['moved']} runs into {m['other']} ({m['pairs']} face pairs, {m['rest']} at rest)")
    for m in report.get("groups", ())[:some]:
        out.append(f"group {m['group']} {m['pose']}: {m['moved']} x {m['other']} ({m['pairs']} face pairs, {m['rest']} at rest)")
    for m in report.get("rider", ())[:some]:
        out.append(f"rider {m['pose']}: {m['limb']} {m['depth_mm']} mm inside {m['part']} at {tuple(m['at'])}")
    for w in report["wrong"]:
        out.append(f"DECLARATION {w}")
    for e in allow.unused():
        out.append(f"note: AUDIT_ALLOW {e[:3]} covers nothing in this run, remove it if it is outdated")
    return out


def run(s, folder, shots=False):
    """Audits a Subject, writes <folder>/<Name>_audit.json and .txt and returns the report; report["defects"] == 0 = clean."""
    os.makedirs(folder, exist_ok=True)
    s.pose()
    allow = Allow(s.allow)
    band = near_band(s.size)
    report = {"name": s.name, "size": s.size, "zfight_below_m": COINCIDENT, "near_below_m": round(band, 5), "levels": []}
    first, rider_wrong, group_wrong = None, [], []
    for level, pieces in enumerate(s.pieces()):
        lv, row = _level(s, level, pieces, band, allow)
        report["levels"].append(row)
        if level == 0:
            first = lv
            posed = _Posed(s, lv)
            report["motion"], report["motion_allowed"] = _motion(s, posed, allow)
            if s.groups:
                report["groups"], report["groups_allowed"], group_wrong = _groups(s, posed, allow)
            if s.rider:
                import rider
                report["rider"], report["rider_allowed"], rider_wrong = rider.check(s, posed, allow)
    report["wrong"] = allow.wrong + group_wrong + rider_wrong
    report["defects"] = sum(r["hygiene"] + sum(r[k] for k in KINDS) for r in report["levels"]) + len(report["motion"]) + \
        len(report.get("groups", ())) + len(report.get("rider", ())) + len(report["wrong"])
    for line in _text(report, allow, False):
        print("[audit]", line)
    if shots and s.shoot and first is not None:
        for path in _shots(s, first, report["levels"][0]["findings"], folder, band):
            print("[audit] shot", path)
    path = os.path.join(folder, s.name + "_audit.json")
    with open(os.path.join(folder, s.name + "_audit.txt"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(_text(report, allow, True)) + f"\n{report['defects']} open findings\n")
    for r in report["levels"]:
        r["findings"] = [{k: x for k, x in row.items() if not k.startswith("_")} for row in r["findings"][:400]]
    with open(path, "w", encoding="utf-8") as fh:
        json.dump(report, fh, indent=1, ensure_ascii=False)
        fh.write("\n")
    print(f"[audit] {s.name}: {report['defects']} open findings -> {path}")
    return report


if __name__ == "__main__":
    import fbx_audit
    fbx_audit.main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
