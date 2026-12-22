"""Planet Harvest · geometry audit of a built vehicle (reads the scene; nothing that is exported changes).

    blender ... build_fahrzeug.py -- f01_hoverbike --no-export --no-bake --audit DIR [--audit-shots]

Checks every level of detail in the rest pose with every upgrade part shown:

  hygiene   per part: double points inside one body (closer than 1e-5 m), faces without area, edges without length,
            sliver triangles, edges with more than two faces, loose points and edges, faces wound against their
            neighbour, closed bodies that are inside out, faces drawn twice, faces folded onto their neighbour
  zfight    triangles of two different bodies that face the same way and lie on each other (closer than 0.2 mm):
            they flicker. Tested at the middle of every triangle and, on large triangles, on a grid of points
            (those only count where the place can be seen from outside)
  near      the same, closer than max(1 mm, size * 0.00015): too close to say which one is in front
  graze     triangles of two bodies that cut each other at less than 15 degrees while facing the same way: one shape
            seeps through the other
  open      open edges that can be seen: from the middle of the edge some direction reaches the outside without passing
            a surface that faces outwards (the game does not draw back faces; glass hides nothing)
  float     bodies that hang in the air: two bodies hold each other when they cut each other or come closer than
            max(4 mm, size * 0.0016); everything not joined to the largest group that way floats, also a group that
            only holds itself. A group that holds a whole part is left alone (a rotor runs clear of its duct), and
            upgrade parts do not count for the base vehicle. Counted in bodies, not triangles
  motion    (level 0) every moving part at the ends and at half of its range (spin: every 30 degrees), everything else
            at rest: more touching face pairs with another part than at rest * 1.5 + 2 is a collision

A body is a connected set of faces. Every finding names the two parts, the lines of the vehicle module that drew the
two shapes (face layer "src" of fahrzeug_kit.py), the number of triangles and the place in Unity coordinates.

Exceptions go into the vehicle module:

    AUDIT_ALLOW = (
        (kind, part, other, where, radius, "reason"),
    )

kind = zfight | near | graze | open | float | motion; part and other are part names with * and ? (either order; "*" = any);
where = (x, y, z) in Unity coordinates with a radius in metres, or None for everywhere. A place also covers its mirror
image on the other side (x -> -x). For motion `part` is the moving part of the manifest and `other` what it runs into.
"""
import fnmatch
import json
import math
import os

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

import fahrzeug_kit as V

K = V.K
COINCIDENT = 0.0002
FACING = 0.98
GRAZE = math.cos(math.radians(15))
KINDS = ("zfight", "near", "graze", "open", "float")
RANK = {k: i for i, k in enumerate(KINDS)}


def near_band(size):
    """A tenth of a pixel when the vehicle fills a 1080p picture: layers closer than that cannot be told apart."""
    return max(0.001, size * 0.00015)


def unity(p):
    return [round(p[0], 4), round(p[2], 4), round(p[1], 4)]


def _alive(o):
    try:
        return o is not None and bool(o.name)
    except ReferenceError:
        return False


def _sphere(n):
    g = math.pi * (3 - math.sqrt(5))
    out = []
    for i in range(n):
        z = 1 - 2 * (i + 0.5) / n
        r = math.sqrt(max(0.0, 1 - z * z))
        out.append(Vector((math.cos(i * g) * r, math.sin(i * g) * r, z)))
    return out


class Level:
    """All triangles of one level of detail in world space (Blender axes), rest pose."""

    def __init__(self, v, level):
        self.size = v.size
        self.points, self.tris = [], []
        self.part, self.body, self.normal, self.src, self.stage, self.solid = [], [], [], [], [], []
        self.rims = []                  # (middle of an open edge, a triangle of its face)
        self.hygiene, self.lines = {}, {}
        self.ranges, self.objects, self.trees = {}, {}, {}
        self.bodies = 0
        for p in v.levels[level]:
            if _alive(p.obj) and len(p.obj.data.polygons):
                self.objects[p.name] = p.obj
                self._read(p.name, p.obj, v.stages.get(p.name, 0))
        self.tree = BVHTree.FromPolygons(self.points, self.tris, all_triangles=True, epsilon=0.0)
        self.eps = max(2e-6, self.size * 2e-6)

    def _read(self, name, o, stage):
        me = o.data
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.verts.ensure_lookup_table()
        bm.faces.ensure_lookup_table()
        src = bm.faces.layers.int.get("src")
        mw, turn = o.matrix_world, o.matrix_world.to_3x3()
        clear = [m.name[3:] in K.PALETTE and K.PALETTE[m.name[3:]][1] == K.GLASS for m in me.materials]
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
            tri_of[f.index] = len(self.tris) + 0
            n = (turn @ f.normal).normalized()
            ids_f = [len(self.points) + x.index for x in f.verts]
            for i in range(1, len(ids_f) - 1):
                self.tris.append((ids_f[0], ids_f[i], ids_f[i + 1]))
                self.part.append(name)
                self.body.append(body_of[f.index])
                self.normal.append(n)
                self.src.append(f[src] if src is not None else 0)
                self.stage.append(stage)
                self.solid.append(not clear[f.material_index] if f.material_index < len(clear) else True)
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
            pts = [p for t in self.tris[a:b] for p in t]
            lo = Vector([min(self.points[i][k] for i in pts) for k in range(3)])
            hi = Vector([max(self.points[i][k] for i in pts) for k in range(3)])
            self.trees[name] = (BVHTree.FromPolygons(self.points, self.tris[a:b], all_triangles=True, epsilon=0.0), lo, hi)
        return self.trees[name]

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

    def floats(self, found):
        """Bodies that are not held by the vehicle: two bodies hold each other when they cut each other or come closer
        than `reach`; whatever is not joined to the largest group that way hangs in the air. Every body is judged with
        the upgrade parts of its own stage and below, so a base part cannot lean on an upgrade. A group that holds a
        whole part is left alone: a moving part may run clear of the rest (rotor in its duct, track round its wheels)."""
        reach = max(0.004, self.size * 0.0016)
        tris_of = {}
        for i, b in enumerate(self.body):
            tris_of.setdefault(b, []).append(i)
        if len(tris_of) < 2:
            return
        links, middle = set(), {}
        for b, ts in tris_of.items():
            index = {}
            tris = [tuple(index.setdefault(k, len(index)) for k in self.tris[i]) for i in ts]
            pts = [None] * len(index)
            for k, at in index.items():
                pts[at] = self.points[k]
            middle[b] = sum(pts, Vector()) / len(pts)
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
            main = max(weight, key=weight.get)
            whole = {}                              # part -> the groups its bodies are in
            for b in root:
                whole.setdefault(self.part[tris_of[b][0]], set()).add(find(b))
            free = {next(iter(groups)) for groups in whole.values() if len(groups) == 1}
            for b in root:
                if stage_of[b] == stage and find(b) != main and find(b) not in free:
                    found.append(("float", tris_of[b][0], tris_of[b][0], middle[b]))

    def grazes(self, flags):
        names = list(self.ranges)
        for ia, a in enumerate(names):
            ta, lo_a, hi_a = self.part_tree(a)
            fa = self.ranges[a][0]
            for b in names[ia:]:
                tb, lo_b, hi_b = self.part_tree(b)
                if any(hi_a[k] < lo_b[k] or lo_a[k] > hi_b[k] for k in range(3)):
                    continue
                fb = self.ranges[b][0]
                for i, j in ta.overlap(tb):
                    i, j = fa + i, fb + j
                    if self.body[i] == self.body[j] or self.normal[i].dot(self.normal[j]) < GRAZE:
                        continue
                    for x, y in ((i, j), (j, i)):
                        if x not in flags:
                            flags[x] = ("graze", y, self.centre(x))

    def open_rims(self, found):
        dirs = _sphere(48)
        eps = self.eps
        for point, tri in self.rims:
            stage, free = self.stage[tri], 0
            for d in dirs:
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


def _allowed(allow, kind, a, b, place):
    u = Vector(unity(place))
    for entry in allow:
        k, pa, pb, where, radius = entry[:5]
        if k != kind:
            continue
        if not ((fnmatch.fnmatchcase(a, pa) and fnmatch.fnmatchcase(b, pb)) or (fnmatch.fnmatchcase(b, pa) and fnmatch.fnmatchcase(a, pb))):
            continue
        if where is None:
            return True
        w = Vector(where)
        if (u - w).length <= radius or (Vector((-u.x, u.y, u.z)) - w).length <= radius:
            return True
    return False


def _level(v, level, band, allow):
    lv = Level(v, level)
    flags, found = {}, []
    lv.layers(band, flags)
    lv.grazes(flags)
    found = [(kind, i, j, place) for i, (kind, j, place) in flags.items()]
    lv.open_rims(found)
    lv.floats(found)
    totals = {k: 0 for k in KINDS}
    passed = {k: 0 for k in KINDS}
    groups = {}
    for kind, i, j, place in found:
        a, b = (lv.part[i], lv.src[i]), (lv.part[j], lv.src[j])
        if _allowed(allow, kind, a[0], b[0], place):
            passed[kind] += 1
            continue
        totals[kind] += 1
        if b < a:
            a, b = b, a
        side = "R" if place.x > 1e-3 else "L" if place.x < -1e-3 else "M"
        g = groups.setdefault((kind, a, b, side), {"n": 0, "sum": Vector(), "lo": Vector((1e9,) * 3), "hi": Vector((-1e9,) * 3), "tris": []})
        g["n"] += 1
        g["sum"] += place
        g["tris"].append(i)
        for k in range(3):
            g["lo"][k], g["hi"][k] = min(g["lo"][k], place[k]), max(g["hi"][k], place[k])
    rows = []
    for (kind, a, b, side), g in groups.items():
        rows.append({"kind": kind, "parts": [a[0], b[0]], "lines": [a[1], b[1]], "drawn_by": [V.SRC.get(a[1], "?"), V.SRC.get(b[1], "?")],
                     "count": g["n"], "side": side, "at": unity(g["sum"] / g["n"]), "lo": unity(g["lo"]), "hi": unity(g["hi"]),
                     "_tris": g["tris"], "_normal": sum((lv.normal[i] for i in g["tris"]), Vector())})
    rows.sort(key=lambda r: (RANK[r["kind"]], -r["count"]))
    hygiene = sum(n for part in lv.hygiene.values() for n in part.values())
    return lv, {"level": level, "triangles": len(lv.tris), "bodies": lv.bodies, "hygiene": hygiene,
                "hygiene_parts": {p: {w: {"count": n, "lines": lv.lines[p].get(w, {})} for w, n in d.items()} for p, d in lv.hygiene.items()},
                **totals, "allowed": passed, "findings": rows}


def _motion(v, lv, allow):
    """Every moving part through its range against everything that does not move with it."""
    names = [p.name for p in v.parts if p.name in lv.objects]
    parent = {p.name: p.parent.name if p.parent else None for p in v.parts}

    def rides(n, top):
        while n is not None:
            if n == top:
                return True
            n = parent[n]
        return False

    local = {}
    for n in names:
        a, b = lv.ranges[n]
        index, pts, tris = {}, [], []
        back = lv.objects[n].matrix_world.inverted()
        for t in lv.tris[a:b]:
            tris.append(tuple(index.setdefault(i, len(index)) for i in t))
        pts = [None] * len(index)
        for i, k in index.items():
            pts[k] = back @ lv.points[i]
        local[n] = (pts, tris)
    rest = {}

    def at_rest(a, b):
        if (a, b) not in rest:
            rest[(a, b)] = len(lv.part_tree(a)[0].overlap(lv.part_tree(b)[0]))
        return rest[(a, b)]

    worst, passed = {}, 0
    for name, m in v.motions.items():
        if name not in lv.objects:
            continue
        axis, kind, lo, hi = Vector(m["axis"]), m["kind"], m["min"], m["max"]
        if kind == "spin":
            values = list(range(30, 360, 30))
        elif kind == "scale":
            values = sorted({lo, (lo + 1) / 2, (hi + 1) / 2, hi} - {1})
        else:
            values = sorted({lo, lo / 2, hi / 2, hi} - {0})
        moved = [n for n in names if rides(n, name)]
        still = [n for n in names if n not in moved]
        for value in values:
            if kind in ("turn", "spin"):
                v.pose({name: (tuple(axis), value)})
            elif kind == "slide":
                v.pose({}, {name: tuple(axis * value)})
            else:
                v.pose({}, None, {name: (value,) * 3})
            for a in moved:
                pts, tris = local[a]
                mw = lv.objects[a].matrix_world
                world = [mw @ p for p in pts]
                lo_a = [min(p[k] for p in world) for k in range(3)]
                hi_a = [max(p[k] for p in world) for k in range(3)]
                tree = None
                for b in still:
                    tb, lo_b, hi_b = lv.part_tree(b)
                    if any(hi_a[k] < lo_b[k] or lo_a[k] > hi_b[k] for k in range(3)):
                        continue
                    tree = tree or BVHTree.FromPolygons(world, tris, all_triangles=True, epsilon=0.0)
                    n = len(tree.overlap(tb))
                    if n and n > at_rest(a, b) * 1.5 + 2:
                        if any(e[0] == "motion" and fnmatch.fnmatchcase(name, e[1]) and fnmatch.fnmatchcase(b, e[2]) for e in allow):
                            passed += 1
                            continue
                        key = (name, a, b)
                        if key not in worst or n > worst[key]["pairs"]:
                            worst[key] = {"part": name, "kind": kind, "value": round(value, 4), "moved": a, "other": b, "pairs": n, "rest": at_rest(a, b)}
    v.pose()
    return sorted(worst.values(), key=lambda r: -r["pairs"]), passed


def _shots(v, mod, lv, rows, folder, band, count=8):
    """Close-ups of the largest findings of level 0, the triangles in question in red."""
    mat = bpy.data.materials.new("PH_audit")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out, glow = nt.nodes.new("ShaderNodeOutputMaterial"), nt.nodes.new("ShaderNodeEmission")
    glow.inputs[0].default_value, glow.inputs[1].default_value = (1, 0.02, 0.02, 1), 4.0
    nt.links.new(glow.outputs[0], out.inputs[0])
    v.show_stage(max(list(v.stages.values()) + [0]), 0)
    middle = (Vector(v.extent[0]) + Vector(v.extent[1])) / 2 if hasattr(v, "extent") else Vector()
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
        v.scene.collection.objects.link(o)
        target = Vector(row["at"])
        normal = Vector((row["_normal"].x, row["_normal"].z, row["_normal"].y))
        if normal.length < 0.2 * row["count"]:
            normal = target - middle
        look = (normal.normalized() + Vector((0.25, 0.35, 0.2))).normalized()
        reach = (Vector(row["hi"]) - Vector(row["lo"])).length
        path = os.path.join(folder, f"{v.name}_audit_{k:02d}_{row['kind']}.png")
        V.shoot(v, path, eye=tuple(target + look * max(reach * 2.6, mod.SIZE * 0.06, 0.18)), target=tuple(target), fov=34.0, size=(960, 720))
        paths.append(path)
        bpy.data.objects.remove(o)
    v.show_level(0)
    return paths


def run(v, mod, folder, shots=False):
    os.makedirs(folder, exist_ok=True)
    v.pose()
    allow = tuple(getattr(mod, "AUDIT_ALLOW", ()))
    band = near_band(mod.SIZE)
    report = {"name": v.name, "size": mod.SIZE, "zfight_below_m": COINCIDENT, "near_below_m": round(band, 5), "levels": []}
    first = None
    for level in range(len(v.levels)):
        lv, row = _level(v, level, band, allow)
        report["levels"].append(row)
        if level == 0:
            first = lv
            report["motion"], report["motion_allowed"] = _motion(v, lv, allow)
    report["defects"] = sum(r["hygiene"] + sum(r[k] for k in KINDS) for r in report["levels"]) + len(report["motion"])
    print(f"[audit] {v.name}: zfight < {COINCIDENT * 1000:.1f} mm, near < {band * 1000:.1f} mm")
    print("[audit] level  triangles  hygiene  zfight   near  graze   open  float   allowed")
    for r in report["levels"]:
        print(f"[audit] L{r['level']}     {r['triangles']:9d}  {r['hygiene']:7d}  {r['zfight']:6d} {r['near']:6d} {r['graze']:6d} {r['open']:6d} {r['float']:6d}   {sum(r['allowed'].values())}")
    print(f"[audit] motion collisions {len(report['motion'])} (allowed {report['motion_allowed']})")
    for r in report["levels"]:
        for part, d in r["hygiene_parts"].items():
            for what, e in d.items():
                print(f"[audit] L{r['level']} hygiene {part}: {e['count']} {what}, lines {dict(sorted(e['lines'].items(), key=lambda kv: -kv[1])[:4])}")
        for kind in KINDS:
            for row in [x for x in r["findings"] if x["kind"] == kind][:6 if r["level"] == 0 else 3]:
                print(f"[audit] L{r['level']} {row['kind']:6s} {row['count']:5d}  {row['parts'][0]}:{row['lines'][0]} ({row['drawn_by'][0]}) x "
                      f"{row['parts'][1]}:{row['lines'][1]} ({row['drawn_by'][1]}) at {tuple(row['at'])} {row['side']}")
    for m in report["motion"][:14]:
        print(f"[audit] motion {m['part']} {m['kind']} {m['value']}: {m['moved']} runs into {m['other']} ({m['pairs']} face pairs, {m['rest']} at rest)")
    if shots and first is not None:
        for path in _shots(v, mod, first, report["levels"][0]["findings"], folder, band):
            print("[audit] shot", path)
    for r in report["levels"]:
        r["findings"] = [{k: x for k, x in row.items() if not k.startswith("_")} for row in r["findings"][:400]]
    path = os.path.join(folder, v.name + "_audit.json")
    with open(path, "w", encoding="utf-8") as fh:
        json.dump(report, fh, indent=1, ensure_ascii=False)
        fh.write("\n")
    print(f"[audit] {v.name}: {report['defects']} open findings -> {path}")
    return report
