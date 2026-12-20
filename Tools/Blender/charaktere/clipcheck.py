"""Interpenetration check over every clip: samples each animation, splits the deformed LOD0 mesh by the bone that drives
each triangle and reports triangle pairs of parts that must never meet (forearm or glove in body, helmet or pack;
glove in glove; leg in leg). Parts that are built to overlap at a joint (shoulder in chest, thigh in hip) are not compared."""
import bpy
from mathutils.bvhtree import BVHTree

ARM = ("LowerArm_L", "Hand_L", "LowerArm_R", "Hand_R")
CORE = ("Hips", "Spine", "Chest", "Neck", "Head", "BackpackSocket")
PAIRS = [((a,), CORE) for a in ARM] + [
    (("Hand_L", "LowerArm_L"), ("Hand_R", "LowerArm_R")),
    (("Hand_L", "LowerArm_L"), ("UpperLeg_L", "LowerLeg_L", "Foot_L", "Toe_L")),
    (("Hand_R", "LowerArm_R"), ("UpperLeg_R", "LowerLeg_R", "Foot_R", "Toe_R")),
    (("UpperLeg_L", "LowerLeg_L", "Foot_L", "Toe_L"), ("UpperLeg_R", "LowerLeg_R", "Foot_R", "Toe_R")),
    (("LowerLeg_L", "Foot_L", "Toe_L"), ("UpperLeg_R",)), (("LowerLeg_R", "Foot_R", "Toe_R"), ("UpperLeg_L",)),
]


def regions(obj):
    deps = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(deps)
    mesh = ev.to_mesh()
    names = {g.index: g.name for g in obj.vertex_groups}
    owner = []
    for v in obj.data.vertices:
        best = max(v.groups, key=lambda g: g.weight, default=None)
        owner.append(names.get(best.group) if best else None)
    verts = [obj.matrix_world @ v.co for v in mesh.vertices]
    tris = {}
    mesh.calc_loop_triangles()
    for t in mesh.loop_triangles:
        tris.setdefault(owner[t.vertices[0]], []).append(tuple(t.vertices))
    ev.to_mesh_clear()
    return verts, tris


def tree(verts, tris, bones):
    polys = [t for b in bones for t in tris.get(b, [])]
    return BVHTree.FromPolygons(verts, polys, all_triangles=True) if polys else None


def check(rig, body, clip_fns, apply_pose, samples=8):
    """clip_fns: {name: fn(t) -> pose}. Returns [(clip, t, part a, part b, triangle pairs)]."""
    found = []
    for name, fn in clip_fns.items():
        for k in range(samples):
            t = k / samples
            apply_pose(rig, fn(t))
            bpy.context.view_layer.update()
            verts, tris = regions(body)
            for a, b in PAIRS:
                ta, tb = tree(verts, tris, a), tree(verts, tris, b)
                if not ta or not tb:
                    continue
                hits = len(ta.overlap(tb))
                if hits:
                    found.append((name, round(t, 2), "+".join(a), "+".join(b), hits))
    return found
