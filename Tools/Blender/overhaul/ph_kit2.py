"""Planet Harvest · modelling kit v3 (visual overhaul, 01.12.2026).

Adds real modelling operations on top of ph_lib (which stays the mesh/export core):

  * stone_geo / stone(): an individually chiselled stone block. The convex hull of the three chamfer points of every
    box corner, each corner chipped by a different amount and jittered, so edges are irregular and faceted (low poly
    with visible facets, clean silhouette). Used for masonry, steps, paving, voussoirs and boulders.
  * ashlar(): a wall face covered course by course with such stones (staggered joints, protruding blocks, real
    shadowed joints instead of painted lines), with a skip predicate for openings.
  * outline_stones(): stones following a polyline (gate voussoirs, reveal rings, frames).
  * bake_surface(): run automatically before every FBX export once this module is imported:
      - per-vertex ambient occlusion (BVH hemisphere rays over the whole model) into the alpha of "Col",
      - material class + edge mask into a second UV set "Surface" (u = class + 1, v = convex edge mask),
    read by the game's Field Finish shader (matte stone, painted metal, joints, brass, glass, crystal, wood, foliage).

Collider groups (COL_*) are never baked and keep their geometry: the game's collision stays identical.
"""
import math
import random

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import ph_lib
from ph_lib import trs

# ------------------------------------------------------------------ material classes (FieldFinish.shader)
MATTE_STONE, LAYERED_ROCK, PAINTED_METAL, JOINT, BRASS, GLASS, CRYSTAL, WOOD, FOLIAGE, WET_STONE = range(10)

CLASS_OF = {
    "bronze": BRASS, "bronze_dark": BRASS, "gold": BRASS, "copper": BRASS, "brass": BRASS, "brass_dark": BRASS,
    "wood": WOOD, "hull_wood": WOOD, "bark": WOOD,
    "glass": GLASS, "water": GLASS,
    "quartz": CRYSTAL,
    "moss": FOLIAGE, "grass": FOLIAGE, "leaf": FOLIAGE, "leaf_dark": FOLIAGE, "biomass": FOLIAGE, "skin": FOLIAGE,
    "skin_dark": FOLIAGE, "cap_pink": FOLIAGE, "cap_orange": FOLIAGE, "cap_violet": FOLIAGE, "stem": FOLIAGE,
    "dots": FOLIAGE, "leaf_teal": FOLIAGE, "leaf_lime": FOLIAGE, "petal_pink": FOLIAGE,
    "steel": PAINTED_METAL, "titanium": PAINTED_METAL, "white": PAINTED_METAL, "beige": PAINTED_METAL,
    "orange": PAINTED_METAL, "yellow": PAINTED_METAL, "mint": PAINTED_METAL, "teal": PAINTED_METAL,
    "turquoise": PAINTED_METAL, "red": PAINTED_METAL, "suit": PAINTED_METAL, "frame": PAINTED_METAL,
    "purple": PAINTED_METAL, "iron": PAINTED_METAL, "paint_white": PAINTED_METAL, "paint_orange": PAINTED_METAL,
    "paint_grey": PAINTED_METAL,
    "dark": JOINT, "graphite": JOINT, "purple_dark": JOINT, "eye": JOINT, "rubber": JOINT, "joint": JOINT,
    "coast_stone_wet": WET_STONE,
}


def surface_class(color):
    if color.startswith("glow_"):
        return CRYSTAL
    return CLASS_OF.get(color, MATTE_STONE)


# Extra palette entries of the overhaul (sRGB).
ph_lib.PALETTE.update({
    "brass": (0.93, 0.68, 0.26), "brass_dark": (0.66, 0.45, 0.17),
    "coast_stone_wet": (0.40, 0.36, 0.50),
    "leaf_teal": (0.16, 0.66, 0.62), "leaf_lime": (0.50, 0.80, 0.24), "petal_pink": (0.95, 0.52, 0.74),
    "paint_white": (0.93, 0.92, 0.89), "paint_orange": (0.98, 0.52, 0.12), "paint_grey": (0.56, 0.58, 0.62),
    "rubber": (0.17, 0.18, 0.24), "joint": (0.22, 0.23, 0.30),
})


# ------------------------------------------------------------------ chiselled stones

def _hull(points):
    bm = bmesh.new()
    verts = [bm.verts.new(p) for p in points]
    result = bmesh.ops.convex_hull(bm, input=verts, use_existing_faces=False)
    drop = list({v for v in result.get("geom_interior", []) + result.get("geom_unused", []) if isinstance(v, bmesh.types.BMVert)})
    # Loose points (not on any face) are dropped as well.
    drop += [v for v in bm.verts if not v.link_faces and v not in drop]
    if drop:
        bmesh.ops.delete(bm, geom=drop, context='VERTS')
    bm.verts.index_update()
    out_v = [tuple(v.co) for v in bm.verts]
    out_f = [tuple(v.index for v in f.verts) for f in bm.faces]
    bm.free()
    return out_v, out_f


def stone_geo(size, chip=0.08, jitter=0.025, seed=0, wear=None):
    """Chiselled block of full extent `size` centred on the origin. chip = mean corner cut (m), jitter = random offset
    of the cut points, wear = optional dict {(sx, sy, sz): extra} to round single corners (worn step noses)."""
    hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
    lim = 0.42 * min(hx, hy, hz)
    rnd = random.Random(seed)
    pts = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                c = min(lim, chip * (0.55 + 0.9 * rnd.random()))
                if wear:
                    c = min(lim * 1.6, c + wear.get((sx, sy, sz), 0))
                corner = (sx * hx, sy * hy, sz * hz)
                for axis in range(3):
                    p = list(corner)
                    p[axis] -= (sx, sy, sz)[axis] * c
                    for k in range(3):
                        if k != axis:
                            p[k] -= (sx, sy, sz)[k] * rnd.uniform(0, jitter)
                    pts.append(Vector(p))
    return _hull(pts)


def stone(g, pos, size, color, rot=(0, 0, 0), chip=0.08, jitter=0.025, seed=0, wear=None, matrix=None):
    M = (matrix if matrix is not None else Matrix.Identity(4)) @ trs(pos, rot)
    g.add(stone_geo(size, chip, jitter, seed, wear), M, color, 0)
    return g


def ashlar(g, M, x0, x1, y0, y1, color, alt=None, course=0.9, block=1.5, depth=0.32, protrude=0.08, gap=0.05,
           seed=0, skip=None, span=None, chip=0.08, alt_share=0.35):
    """Covers the local face rectangle (x0..x1, y0..y1, face normal +Z at z=0 of matrix M) with chiselled stones.
    skip(x_centre, y_centre, half_w) -> True leaves a stone out (openings); span(y) -> (xa, xb) narrows a course
    (tapering faces)."""
    rnd = random.Random(seed)
    rows = max(1, int(round((y1 - y0) / course)))
    ch = (y1 - y0) / rows
    for r in range(rows):
        yb, yt = y0 + r * ch, y0 + (r + 1) * ch
        xa, xb = (x0, x1) if span is None else span(yt)
        x = xa - (rnd.uniform(0.25, 0.75) * block if r % 2 else 0)
        while x < xb - 0.05:
            w = block * rnd.uniform(0.7, 1.3)
            a, b = max(x, xa), min(x + w, xb)
            x += w
            if b - a < 0.25:
                continue
            xc, yc = (a + b) / 2, (yb + yt) / 2
            if skip and skip(xc, yc, (b - a) / 2):
                continue
            d = depth + rnd.uniform(-0.03, 0.05)
            col = alt if (alt and rnd.random() < alt_share) else color
            stone(g, (xc, yc, protrude - d / 2 + rnd.uniform(-0.02, 0.02)), (b - a - gap, ch - gap, d), col,
                  rot=(rnd.uniform(-0.8, 0.8), rnd.uniform(-0.8, 0.8), rnd.uniform(-0.6, 0.6)), chip=chip,
                  seed=seed * 7919 + r * 131 + int(xc * 17), matrix=M)
    return g


def outline_stones(g, M, points, thickness, depth, color, length=0.9, z=0.0, seed=0, chip=0.07, gap=0.05, closed=False):
    """Stones along a polyline in the local XY plane of M (gate rings, voussoirs). thickness = radial size (outwards,
    to the left of the walking direction is not assumed: stones are centred on the line), depth along local Z."""
    rnd = random.Random(seed)
    pts = list(points) + ([points[0]] if closed else [])
    for (ax, ay), (bx, by) in zip(pts, pts[1:]):
        seg = math.hypot(bx - ax, by - ay)
        if seg < 1e-3:
            continue
        n = max(1, int(round(seg / length)))
        angle = math.degrees(math.atan2(by - ay, bx - ax))
        for k in range(n):
            t0, t1 = k / n, (k + 1) / n
            cx, cy = ax + (bx - ax) * (t0 + t1) / 2, ay + (by - ay) * (t0 + t1) / 2
            stone(g, (cx, cy, z), (seg / n - gap, thickness, depth * rnd.uniform(0.94, 1.06)), color,
                  rot=(0, 0, angle), chip=chip, seed=seed * 104729 + int(cx * 31 + cy * 17), matrix=M)
    return g


def chamfer_outline(width, height, chamfer):
    """Open gate outline from the left foot over the chamfered top to the right foot (x, y)."""
    w, h, c = width / 2, height, chamfer
    return [(-w, 0), (-w, h - c), (-w + c, h), (w - c, h), (w, h - c), (w, 0)]


# ------------------------------------------------------------------ surface bake (AO, classes, edges)

def _hemisphere(n=16):
    dirs = []
    golden = math.pi * (3 - math.sqrt(5))
    for i in range(n):
        z = 1 - (i + 0.5) / n          # cosine-ish spread towards the normal
        r = math.sqrt(max(0, 1 - z * z))
        a = i * golden
        dirs.append(Vector((math.cos(a) * r, math.sin(a) * r, max(0.08, z))).normalized())
    return dirs


DIRS = _hemisphere(16)


def bake_surface(model, reach=1.6, strength=0.85):
    objs = [o for o in model.root.children_recursive if o.type == 'MESH' and not o.name.startswith("COL_")]
    if not objs:
        return
    verts, polys = [], []
    for o in objs:
        mw = o.matrix_world
        base = len(verts)
        verts.extend(mw @ v.co for v in o.data.vertices)
        polys.extend([base + i for i in p.vertices] for p in o.data.polygons)
    bvh = BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=0.0)
    for o in objs:
        me = o.data
        mw = o.matrix_world
        rot = mw.to_3x3().normalized()
        ao = []
        for v in me.vertices:
            p = mw @ v.co
            n = (rot @ v.normal).normalized()
            t = n.orthogonal().normalized()
            b = n.cross(t)
            hit = 0.0
            origin = p + n * 0.015
            for d in DIRS:
                w = t * d.x + b * d.y + n * d.z
                loc, _, _, dist = bvh.ray_cast(origin, w, reach)
                if loc is not None:
                    hit += 1 - (dist / reach) * 0.6
            ao.append(max(0.0, 1 - strength * hit / len(DIRS)))
        # convex edge mask per vertex (worn, lighter edges in the shader)
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.verts.ensure_lookup_table()
        edge = [0.0] * len(bm.verts)
        for e in bm.edges:
            if len(e.link_faces) != 2 or not e.is_convex:
                continue
            k = min(1.0, max(0.0, (e.calc_face_angle(0) - math.radians(18)) / math.radians(40)))
            for v in e.verts:
                edge[v.index] = max(edge[v.index], k)
        bm.free()
        loops = me.loops
        vidx = [0] * len(loops)
        loops.foreach_get("vertex_index", vidx)
        col = me.color_attributes.get("Col")
        if col is not None:
            data = [0.0] * (len(loops) * 4)
            col.data.foreach_get("color_srgb", data)
            for i, vi in enumerate(vidx):
                data[i * 4 + 3] = ao[vi]
            col.data.foreach_set("color_srgb", data)
        classes = []
        for mat in me.materials:
            name = mat.name[3:] if mat and mat.name.startswith("PH_") else ""
            classes.append(surface_class(name))
        uv = me.uv_layers.get("Surface") or me.uv_layers.new(name="Surface")
        loop_class = [0.0] * len(loops)
        for poly in me.polygons:
            c = classes[poly.material_index] if poly.material_index < len(classes) else MATTE_STONE
            for li in range(poly.loop_start, poly.loop_start + poly.loop_total):
                loop_class[li] = c + 1
        flat = []
        for i, vi in enumerate(vidx):
            flat.extend((loop_class[i], edge[vi]))
        uv.data.foreach_set("uv", flat)
        me.uv_layers.active = me.uv_layers[0]


def _export_with_bake(self):
    bake_surface(self)
    return ph_lib.Model._kit2_original(self)


# Patch once per ph_lib.Model class; reloading this module must never wrap the wrapper.
if not getattr(ph_lib.Model, "_kit2_patched", False):
    ph_lib.Model._kit2_original = ph_lib.Model.export
    ph_lib.Model.export = _export_with_bake
    ph_lib.Model._kit2_patched = True
