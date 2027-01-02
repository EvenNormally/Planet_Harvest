"""Planet Harvest · one skin per part (Blender 5.x): joins all bodies of a part that reach into each other.

    left = fuse(bm)         # bm of ONE part, every shape already tidied (mesh_clean); returns the number of open bodies left alone

The kits draw a part from many closed shapes that are sunk into each other. That holds and looks closed, but every shape keeps its
hidden half, and surfaces pierce each other. fuse() unites them with Blender's Manifold solver: what lies inside another body is gone,
where two bodies met there is now one edge both faces share. Every face keeps its colour (material index) and the line that drew it
(face layer "src").

The solver cuts faces into triangles, some of them hair thin; mesh_skin.py tidies them.
"""
import bmesh
import bpy

from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt

from mesh_clean import closed, islands, volume
from mesh_skin import Skin


GRID = 2e-5                     # points go onto this grid first (metres): what is drawn flush is then exactly flush


def lid(bm):
    """Closes shapes drawn without the end that is sunk into a neighbour: a flat rim gets a lid, two rims round one middle a ring."""
    for g in islands(bm):
        rim = {e for f in g for e in f.edges if len(e.link_faces) == 1}
        if not rim or any(len(e.link_faces) > 2 for f in g for e in f.edges):
            continue
        loops, left = [], set(rim)
        while left:
            e = left.pop()
            loop, v = [e], e.verts[1]
            while True:
                e = next((d for d in v.link_edges if d in left), None)
                if e is None:
                    break
                left.discard(e)
                loop.append(e)
                v = e.other_vert(v)
            loops.append(loop)
        made = []
        middle = [sum((v.co for e in l for v in e.verts), Vector()) / (2 * len(l)) for l in loops]
        if len(loops) == 2 and (middle[0] - middle[1]).length < 1e-3 and len(loops[0]) == len(loops[1]):
            made = bmesh.ops.bridge_loops(bm, edges=loops[0] + loops[1])["faces"]
        else:
            for l in loops:
                made += bmesh.ops.holes_fill(bm, edges=l, sides=0)["faces"]
        src = bm.faces.layers.int.get("src")
        for f in made:
            f.material_index, f.smooth = g[0].material_index, True
            if src is not None:
                f[src] = g[0][src]
        whole = g + made
        if closed(whole):
            bmesh.ops.recalc_face_normals(bm, faces=whole)
            if volume(whole) < 0:
                bmesh.ops.reverse_faces(bm, faces=whole)


def _mesh(bm, faces, count):
    """Mesh of its own from some faces of bm, with colour and source."""
    me, b = bpy.data.meshes.new("fuse"), bmesh.new()
    src, mine = bm.faces.layers.int.get("src"), b.faces.layers.int.new("src")
    new = {}
    for f in faces:
        vs = []
        for v in f.verts:
            if v not in new:
                new[v] = b.verts.new([round(c / GRID) * GRID for c in v.co])
            vs.append(new[v])
        g = b.faces.new(vs)
        g.material_index, g[mine] = f.material_index, f[src] if src is not None else 0
    b.to_mesh(me)
    b.free()
    for i in range(count):                                  # the solver forgets the slot of a face whose slot is empty
        me.materials.append(bpy.data.materials.get(f"fuse {i}") or bpy.data.materials.new(f"fuse {i}"))
    return me


def cut(face):
    """Triangles of a flat face with any outline (vertex numbers). Blender's own cutter now and then folds a long outline with many points
    on one line; then the exact Delaunay cut takes over."""
    vs = face.verts
    if len(vs) == 3:
        return [tuple(v.index for v in vs)]
    n = Vector()
    for i, v in enumerate(vs):
        n += (vs[i - 1].co - vs[0].co).cross(v.co - vs[0].co)
    one = bmesh.new()
    f = one.faces.new([one.verts.new(v.co) for v in vs])
    one.verts.index_update()
    f.normal_update()
    bmesh.ops.triangulate(one, faces=[f], quad_method='BEAUTY', ngon_method='BEAUTY')
    plain = [tuple(v.index for v in g.verts) for g in one.faces]
    one.free()

    def folded(tris):
        return sum(max(0.0, -(vs[b].co - vs[a].co).cross(vs[c].co - vs[a].co).dot(n)) for a, b, c in tris) > 1e-7 * n.length_squared
    if folded(plain) and n.length > 1e-12:
        x = n.normalized().orthogonal().normalized()
        y = n.normalized().cross(x)
        flat = [Vector((v.co.dot(x), v.co.dot(y))) for v in vs]
        ring = [(i, (i + 1) % len(vs)) for i in range(len(vs))]
        out, _, tris, origin, _, _ = delaunay_2d_cdt(flat, ring, [], 1, 1e-9)
        if len(out) == len(vs) and len(tris) == len(vs) - 2 and all(len(o) == 1 for o in origin):
            exact = [tuple(origin[i][0] for i in t) for t in tris]
            sides = {(t[i], t[(i + 1) % 3]) for t in exact for i in range(3)}
            if all(e in sides for e in ring) and not folded(exact):
                plain = exact
    return [tuple(vs[i].index for i in t) for t in plain]


def fuse(bm):
    """Unites the closed bodies of bm in place; open ones stay as they are."""
    lid(bm)
    groups = islands(bm)
    solid, rest = [], []
    for g in groups:
        (solid if closed(g) else rest).append(g)
    if len(solid) < 2:
        return len(rest)
    solid.sort(key=len, reverse=True)
    count = max(f.material_index for f in bm.faces) + 1
    home = bpy.data.collections.new("fuse")
    bpy.context.scene.collection.children.link(home)
    made = []
    for g in solid:
        o = bpy.data.objects.new("fuse", _mesh(bm, g, count))
        made.append(o)
    base = made[0]
    bpy.context.scene.collection.objects.link(base)
    for o in made[1:]:
        home.objects.link(o)
    try:
        mod = base.modifiers.new("fuse", 'BOOLEAN')
        mod.operation, mod.operand_type, mod.collection = 'UNION', 'COLLECTION', home
        mod.solver, mod.material_mode = 'MANIFOLD', 'INDEX'
        graph = bpy.context.evaluated_depsgraph_get()
        skin = base.evaluated_get(graph)
        me = bpy.data.meshes.new_from_object(skin)
        work = bmesh.new()
        work.from_mesh(me)
        bpy.data.meshes.remove(me)
        theirs = work.faces.layers.int.get("src")
        work.verts.index_update()
        skin = Skin([v.co for v in work.verts], [(*t, f.material_index, f[theirs] if theirs is not None else 0) for f in work.faces for t in cut(f)])
        work.free()
        skin.tidy()
        if not skin.good():
            raise RuntimeError("the bodies of a part could not be joined")
        points, triangles = skin.result()
        src = bm.faces.layers.int.get("src")
        bmesh.ops.delete(bm, geom=[f for g in solid for f in g], context='FACES')
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
        new = [bm.verts.new(p) for p in points]
        for a, b, c, color, line in triangles:
            f = bm.faces.new((new[a], new[b], new[c]))
            f.material_index, f.smooth = color, True
            if src is not None:
                f[src] = line
    finally:
        for o in made:
            data = o.data
            bpy.data.objects.remove(o)
            bpy.data.meshes.remove(data)
        bpy.data.collections.remove(home)
        for m in [m for m in bpy.data.materials if m.name.startswith("fuse ")]:
            bpy.data.materials.remove(m)
    bm.normal_update()
    return len(rest)


def pierced(bm):
    """Pairs of bodies of one mesh that still reach into each other."""
    from mathutils.bvhtree import BVHTree
    body = {}
    bm.faces.index_update()
    for i, g in enumerate(islands(bm)):
        for f in g:
            body[f.index] = i
    tree = BVHTree.FromBMesh(bm, epsilon=0.0)
    return {(min(body[a], body[b]), max(body[a], body[b])) for a, b in tree.overlap(tree) if body[a] != body[b]}
