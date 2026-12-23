"""Planet Harvest · plant kit: review renders (Cycles on the CPU, headless). Called from build_plants.py."""
import math
import os
import random

import bpy
from mathutils import Matrix, Vector, noise

import p_kit as K

REFERENCES = ("Docs/Art/Kuestenplanet/02-Hafenstadt.png", "Docs/Art/Referenzen/Referenz_Bergbau.png")


def flat(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*(((c + 0.055) / 1.055) ** 2.4 if c > 0.04 else c / 12.92 for c in rgb), 1)
    b.inputs["Roughness"].default_value = 0.95
    return m


def setup(size, samples):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 3
    sc.view_settings.view_transform = 'Standard'
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.render.resolution_percentage = 60 if samples < 20 else 100
    sc.render.image_settings.file_format = 'PNG'
    w = bpy.data.worlds.get("P_World") or bpy.data.worlds.new("P_World")
    sc.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.40, 0.40, 0.80, 1)     # violet shade, never grey
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.95
    if "P_Sun" not in bpy.data.objects:
        sun = bpy.data.objects.new("P_Sun", bpy.data.lights.new("P_Sun", 'SUN'))
        sun.data.energy = 4.6
        sun.data.color = (1.0, 0.94, 0.8)
        sun.data.angle = math.radians(2)
        sc.collection.objects.link(sun)
        sun.rotation_euler = K.B((-0.55, 0.9, 0.75)).to_track_quat('Z', 'Y').to_euler()


def camera(eye, target, lens=50.0, ortho=0.0):
    cam = bpy.data.objects.get("P_Cam")
    if not cam:
        cam = bpy.data.objects.new("P_Cam", bpy.data.cameras.new("P_Cam"))
        bpy.context.scene.collection.objects.link(cam)
    cam.location = K.B(eye)
    cam.rotation_euler = (K.B(target) - K.B(eye)).to_track_quat('-Z', 'Y').to_euler()
    cam.data.type = 'ORTHO' if ortho else 'PERSP'
    if ortho:
        cam.data.ortho_scale = ortho
    cam.data.lens = lens
    cam.data.clip_end = 2000
    bpy.context.scene.camera = cam


def shoot(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def figure(pos):
    """1.8 m astronaut stand-in: body and helmet."""
    p = Vector(pos)
    for r, z, h, c in ((0.26, 0.72, 1.44, (0.93, 0.93, 0.95)), (0.24, 1.56, 0.0, (1.0, 0.55, 0.15))):
        if h:
            bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=h, location=K.B(p + Vector((0, z, 0))))
        else:
            bpy.ops.mesh.primitive_uv_sphere_add(radius=r, segments=16, ring_count=8, location=K.B(p + Vector((0, z, 0))))
        o = bpy.context.active_object
        o.name = "P_Figure"
        o.data.materials.append(flat("P_Fig%d" % bool(h), c))


def backfaces():
    m = bpy.data.materials.new("P_Backfaces")
    m.use_nodes = True
    nt = m.node_tree
    geo, mx = nt.nodes.new("ShaderNodeNewGeometry"), nt.nodes.new("ShaderNodeMixShader")
    red = nt.nodes.new("ShaderNodeEmission")
    red.inputs[0].default_value = (1, 0, 1, 1)
    nt.links.new(geo.outputs["Backfacing"], mx.inputs[0])
    nt.links.new(nt.nodes["Principled BSDF"].outputs[0], mx.inputs[1])
    nt.links.new(red.outputs[0], mx.inputs[2])
    nt.links.new(mx.outputs[0], nt.nodes["Material Output"].inputs[0])
    bpy.context.view_layer.material_override = m


def stack(paths, out, width):
    """Stacks pictures of any size below each other, scaled to one width."""
    import numpy as np
    rows = []
    for p in paths:
        im = bpy.data.images.load(p)
        im.scale(width, round(im.size[1] * width / im.size[0]))
        a = np.empty(im.size[0] * im.size[1] * 4, dtype=np.float32)
        im.pixels.foreach_get(a)
        rows.append(a.reshape(im.size[1], im.size[0], 4))
        bpy.data.images.remove(im)
    a = np.concatenate(list(reversed(rows)), axis=0)
    im = bpy.data.images.new("stack", width, a.shape[0])
    im.pixels.foreach_set(a.ravel())
    im.filepath_raw = out
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


def sheet(species, objs, compare=False, magenta=False, quick=False):
    """Three rows, LOD0, LOD1, LOD2, each V1..V6 with the figure; a variant keeps its column, so a level that looks different
    from the one above it shows at once."""
    setup((2000, 900), 10 if quick else 20)
    bpy.ops.mesh.primitive_plane_add(size=800, location=(0, 0, 0))
    ground = bpy.context.active_object
    ground.data.materials.append(flat("P_Grass", K.PALETTE["moss"]))
    if magenta:
        backfaces()
    by = {o.name: o for o in objs}

    def width(o):
        xs = [K.U(v.co).x for v in o.data.vertices]
        return min(xs), max(xs)
    tmp = []
    rows = [[by["%s_V%d__L%d" % (species, v, lod)] for v in range(1, K.VARIANTS + 1)] for lod in range(3)]
    high = max(K.U(v.co).y for o in objs for v in o.data.vertices)
    spans = [[f(e) for f, e in zip((min, max), zip(*(width(row[v]) for row in rows)))] for v in range(K.VARIANTS)]
    for i, row in enumerate(rows):
        for o in by.values():
            o.hide_render = o not in row
        x = 0.0
        gap = high * 0.06
        for o, (lo, hi) in zip(row, spans):
            o.location = K.B((x - lo, 0, 0))
            x += hi - lo + gap
        for f in [o for o in bpy.data.objects if o.name.startswith("P_Figure")]:
            bpy.data.objects.remove(f)
        figure((-0.8, 0, 0))
        x0, x1 = -1.5, x
        span = x1 - x0
        sc = bpy.context.scene
        sc.render.resolution_x = 2000
        sc.render.resolution_y = int(min(1500, max(500, 2000 * (high * 1.22) / span)))
        mid = Vector(((x0 + x1) / 2, high * 0.5, 0))
        # Unity x runs to the right for a camera that looks along +z
        dist = span * 2.4
        camera(mid + Vector((0, dist * 0.10, -dist)), mid, 36 * 2.4 / 1.03)
        path = os.path.join(K.OUT, "%s_row%d.png" % (species, i))
        shoot(path)
        tmp.append(path)
    out = os.path.join(K.OUT, species + ".png")
    stack(tmp, out, 2000)
    # the player's view: three variants close together, eye height
    for o in objs:
        o.hide_render = o.name not in ("%s_V%d__L0" % (species, i) for i in (1, 3, 4))
    tall = max(K.U(v.co).y for v in by[species + "_V1__L0"].data.vertices)
    for v, at in ((1, (0, 0, 0)), (3, (-0.62, 0, 0.7)), (4, (0.75, 0, 0.9))):
        by["%s_V%d__L0" % (species, v)].location = K.B(Vector(at) * max(2.0, tall))
    for f in [o for o in bpy.data.objects if o.name.startswith("P_Figure")]:
        f.location += K.B(Vector((-1.0, 0, 1.6)) * max(0.35, tall * 0.12)) - K.B((-0.8, 0, 0))
    sc.render.resolution_x, sc.render.resolution_y = 1400, 1000
    d = max(2.6, tall * 0.8)
    camera((0, 1.7, -d), (0, max(0.7, tall * 0.46), 0), 21)
    shoot(os.path.join(K.OUT, species + "_nah.png"))
    if compare:
        stack([tmp[0]] + [os.path.join(K.PROJECT, r) for r in REFERENCES], os.path.join(K.OUT, species + "_vergleich.png"), 1600)
    for p in tmp:
        os.remove(p)
    for o in objs:
        o.location = (0, 0, 0)
    print("[pflanzen] render " + out)


# ------------------------------------------------------------------ forest
def hill(x, z):
    return 5.0 * math.exp(-((x - 4) ** 2 + (z - 30) ** 2) / 500) + 0.7 * noise.noise(Vector((x * 0.07, z * 0.07, 0)))


SHARE = {"Tree_Umbrella": 10, "Tree_Bulb": 6, "Tree_Spiral": 5, "Shroom_Giant": 5, "Shroom_Tower": 4, "Shroom_Shelf": 4,
         "Mangrove": 5, "Vine_Arch": 3}


def forest(species, quick=False):
    """All finished species mixed densely on a hill, from eye height and from above."""
    K.clear()
    pool = {}
    for s in species:
        path = os.path.join(K.OUT, s + ".blend")
        if not os.path.exists(path):
            continue
        with bpy.data.libraries.load(path) as (src, dst):
            dst.meshes = [n for n in src.meshes if n.startswith(s) and n.endswith("__L0")]
        pool[s] = [m for m in dst.meshes if m]
    if not pool:
        print("[pflanzen] forest: no .blend in out/ yet")
        return
    n = 90
    v = [K.B((x, hill(x, z), z)) for z in (i * 1.4 - 20 for i in range(n)) for x in (j * 1.4 - 63 for j in range(n))]
    f = [(i * n + j, i * n + j + 1, (i + 1) * n + j + 1, (i + 1) * n + j) for i in range(n - 1) for j in range(n - 1)]
    me = bpy.data.meshes.new("P_Hill")
    me.from_pydata(v, [], f)
    for p in me.polygons:
        p.use_smooth = True
    me.materials.append(flat("P_Grass", K.PALETTE["moss"]))
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("P_Hill", me))
    rng = random.Random(7)
    big = [s for s in pool if s in SHARE]
    small = [s for s in pool if s not in SHARE]
    taken = []

    def scatter(names, weights, count, gap, clear):
        for _ in range(count):
            x, z = rng.uniform(-42, 42), rng.uniform(1, 75)
            if math.hypot(x, z) < clear or any((x - a) ** 2 + (z - b) ** 2 < (gap + c) ** 2 for a, b, c in taken):
                continue
            s = rng.choices(names, weights)[0]
            taken.append((x, z, gap * 0.5))
            o = bpy.data.objects.new("P_Tree", rng.choice(pool[s]))
            k = rng.uniform(0.85, 1.15)
            o.matrix_world = (Matrix.Translation(K.B((x, hill(x, z), z))) @ Matrix.Rotation(rng.uniform(0, 6.28), 4, 'Z')
                              @ Matrix.Diagonal((k, k, k * rng.uniform(0.92, 1.1), 1)))
            bpy.context.scene.collection.objects.link(o)
    if big:
        scatter(big, [SHARE[s] for s in big], 1500, 2.3, 9)
    if small:
        scatter(small, [1] * len(small), 5000, 0.55, 5.5)
    setup((1600, 900), 16 if quick else 40)
    figure((1.6, hill(1.6, 7), 7))
    camera((0, hill(0, 0) + 1.7, 0), (0.6, 4.4, 14), 24)
    back = bpy.context.scene.world.node_tree.nodes["Background"].inputs[1]
    back.default_value = 1.7                                    # the toon light of the game is brighter under trees
    a = os.path.join(K.OUT, "Waldstueck_Boden.png")
    shoot(a)
    back.default_value = 0.95
    camera((-24, 24, -22), (2, 4, 26), 32)
    b = os.path.join(K.OUT, "Waldstueck_Oben.png")
    shoot(b)
    stack([a, b], os.path.join(K.OUT, "Waldstueck.png"), 1600)
    print("[pflanzen] forest of %d plants, %s" % (len(taken), ", ".join(pool)))
