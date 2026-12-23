"""Review images of the ruin kit (Cycles on the CPU; EEVEE has no context headless on macOS)."""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector

import st_kit as K


def _flat(name, rgb, alpha=1.0, rough=0.9):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*(K_lin(c) for c in rgb), 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Alpha"].default_value = alpha
    return m


def K_lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def _device(sc):
    """CPU; PH_RENDER_GPU=1 uses Metal (aborts in some headless sessions)."""
    sc.cycles.device = 'CPU'
    if os.environ.get("PH_RENDER_GPU") != "1":
        return
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        prefs.compute_device_type = 'METAL'
        prefs.get_devices()
        on = [d for d in prefs.devices if d.type == 'METAL']
        for d in prefs.devices:
            d.use = d.type == 'METAL'
        if on:
            sc.cycles.device = 'GPU'
    except Exception as e:
        print("[staedte] CPU render:", e)


def stage(draft=False):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    _device(sc)
    sc.cycles.samples = 12 if draft else 32
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 4
    sc.cycles.transparent_max_bounces = 6
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("S_World")
    sc.world = w
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.36, 0.38, 0.80, 1)
    bg.inputs[1].default_value = 0.85
    sun = bpy.data.objects.new("S_Sun", bpy.data.lights.new("S_Sun", 'SUN'))
    sun.data.energy, sun.data.angle, sun.data.color = 4.0, math.radians(1.5), (1.0, 0.93, 0.82)
    sc.collection.objects.link(sun)
    return sun


def _light(sun, direction):
    sun.rotation_euler = K.B(direction).to_track_quat('Z', 'Y').to_euler()


def _plane(name, y, half, rgb, alpha=1.0):
    me = bpy.data.meshes.new(name)
    a, b = half
    me.from_pydata([K.B(p) for p in ((-a, y, -b), (a, y, -b), (a, y, b), (-a, y, b))], [], [(0, 1, 2, 3)])
    o = bpy.data.objects.new(name, me)
    me.materials.append(_flat(name, rgb, alpha))
    bpy.context.scene.collection.objects.link(o)
    return o


def _figure(pos):
    """Player capsule, 2.2 m high."""
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, radius=0.3, location=K.B((pos[0], pos[1] + 1.1, pos[2])))
    o = bpy.context.active_object
    for v in o.data.vertices:
        v.co.z += 0.8 if v.co.z > 0 else -0.8
    o.data.materials.append(_flat("S_Figure", (0.98, 0.45, 0.10)))
    return o


def shoot(path, eye, target, lens, size):
    sc = bpy.context.scene
    cam = bpy.data.objects.new("S_Cam", bpy.data.cameras.new("S_Cam"))
    sc.collection.objects.link(cam)
    cam.location = K.B(eye)
    cam.rotation_euler = (K.B(target) - K.B(eye)).to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens, cam.data.clip_end = lens, 2000
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.render.filepath = path
    sc.render.image_settings.file_format = 'PNG'
    bpy.ops.render.render(write_still=True)
    return path


def _join(paths, out):
    ims = []
    for p in paths:
        im = bpy.data.images.load(p)
        a = np.empty(im.size[0] * im.size[1] * 4, dtype=np.float32)
        im.pixels.foreach_get(a)
        ims.append(a.reshape(im.size[1], im.size[0], 4))
        bpy.data.images.remove(im)
    full = np.concatenate(ims, axis=1)
    im = bpy.data.images.new("S_Join", full.shape[1], full.shape[0])
    im.pixels.foreach_set(full.ravel())
    im.filepath_raw, im.file_format = out, 'PNG'
    im.save()
    bpy.data.images.remove(im)
    for p in paths:
        os.remove(p)


def play_reveal(info, obj):
    """End pose of the reveal animation, exactly as the manifest describes it."""
    rv = info.get("reveal")
    if not rv or obj is None:
        return
    if rv["kind"] == "rise":
        obj.location = K.B(Vector(rv["pivot"]) + Vector((0, rv["amount"], 0)))
        return
    R = Matrix.Rotation(math.radians(rv["amount"]), 3, Vector(rv["axis"]))
    C = Matrix((K.B((1, 0, 0)), K.B((0, 1, 0)), K.B((0, 0, 1)))).transposed()
    obj.rotation_mode = 'QUATERNION'
    obj.rotation_quaternion = (C @ R @ C.inverted()).to_quaternion()


def _grid(spec, info):
    hx, hz, h = info["half"][0], info["half"][1], info["height"]
    r = max(math.hypot(hx, hz) * 0.72, h * 0.43)
    return hx, hz, h, r


def review(spec, info, objs, draft=False, views=("a", "b")):
    """out/<Model>.png: left front view dug free (rest pose), right the other side with the bury level as a blue-orange
    sheet and the reveal played."""
    sun = stage(draft)
    hx, hz, h, r = _grid(spec, info)
    ground = _plane("S_Ground", -0.01, (70, 70), (0.56, 0.62, 0.22))
    size = (640, 640) if draft else (900, 900)
    d = r * 3.3
    _light(sun, (-0.55, 0.85, 0.75))
    fig = _figure((hx * 0.55, 0, hz + 1.3))
    tmp = [os.path.join(K.OUT, "%s_%s.png" % (spec.name, v)) for v in "ab"]
    shoot(tmp[0], (d * 0.52, h * 0.42 + d * 0.22, d * 0.86), (0, h * 0.44, 0), 36, size)
    reveal = next((o for o in objs if o.name == spec.name + "_Reveal"), None)
    play_reveal(info, reveal)
    _light(sun, (0.75, 0.85, -0.45))
    sheet = _plane("S_Bury", spec.bury, (hx + 1.2, hz + 1.2), (1.0, 0.55, 0.2), 0.22)
    shoot(tmp[1], (d * 0.66, h * 0.55 + d * 0.30, -d * 0.74), (0, h * 0.46, 0), 36, size)
    out = os.path.join(K.OUT, spec.name + ".png")
    _join(tmp, out)
    print("[staedte] render", out, flush=True)
    for o in (ground, fig, sheet):
        bpy.data.objects.remove(o)


def backfaces():
    """Check mode: visible back faces turn magenta (the game culls them)."""
    m = bpy.data.materials.new("S_Backfaces")
    m.use_nodes = True
    nt = m.node_tree
    geo, mix, red = (nt.nodes.new(n) for n in ("ShaderNodeNewGeometry", "ShaderNodeMixShader", "ShaderNodeEmission"))
    red.inputs[0].default_value = (1, 0, 1, 1)
    nt.links.new(geo.outputs["Backfacing"], mix.inputs[0])
    nt.links.new(nt.nodes["Principled BSDF"].outputs[0], mix.inputs[1])
    nt.links.new(red.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], nt.nodes["Material Output"].inputs[0])
    bpy.context.view_layer.material_override = m


def lods(spec, info, objs):
    """out/<Model>_lods.png: LOD0, LOD1, LOD2 from the same place."""
    sun = stage(True)
    hx, hz, h, r = _grid(spec, info)
    ground = _plane("S_Ground", -0.01, (70, 70), (0.56, 0.62, 0.22))
    _light(sun, (-0.55, 0.85, 0.75))
    names, tmp = [spec.name, spec.name + "__L1", spec.name + "__L2"], []
    for i, n in enumerate(names):
        for o in objs:
            if o.name in names:
                o.hide_render = o.name != n
        tmp.append(os.path.join(K.OUT, "%s_%d.png" % (spec.name, i)))
        shoot(tmp[-1], (r * 1.7, h * 0.42 + r * 0.72, r * 2.8), (0, h * 0.44, 0), 36, (520, 520))
    for o in objs:
        if o.name in names:
            o.hide_render = o.name != spec.name
    bpy.data.objects.remove(ground)
    bpy.data.objects.remove(sun)
    _join(tmp, os.path.join(K.OUT, spec.name + "_lods.png"))
    print("[staedte] render", os.path.join(K.OUT, spec.name + "_lods.png"), flush=True)


def close_up(spec, eye, target, lens=24, size=(1000, 750), draft=True):
    """Free view of the model just built (development aid): out/<Model>_view.png."""
    sun = stage(draft)
    _light(sun, (-0.55, 0.85, 0.75))
    ground = _plane("S_Ground", -0.01, (70, 70), (0.56, 0.62, 0.22))
    out = os.path.join(K.OUT, spec.name + "_view.png")
    shoot(out, eye, target, lens, size)
    bpy.data.objects.remove(ground)
    bpy.data.objects.remove(sun)
    print("[staedte] render", out, flush=True)


def overview(module, specs, draft=False):
    """All models of a city in rows, from their saved .blend files: out/_<module>.png."""
    K.clear_all()
    sun = stage(draft)
    _light(sun, (-0.55, 0.85, 0.75))
    items = []
    for s in specs:
        path = os.path.join(K.OUT, s.name + ".blend")
        if not os.path.exists(path):
            print("[staedte] overview without", s.name)
            continue
        with bpy.data.libraries.load(path) as (src, dst):
            dst.objects = [n for n in src.objects if n in (s.name, s.name + "_Reveal", s.name + "_Lines")]
        items.append((s, [o for o in dst.objects if o]))
    items.sort(key=lambda t: -t[0].height)
    rows = max(1, int(round(math.sqrt(len(items) / 2.2))))
    per, z, width = int(math.ceil(len(items) / rows)), 0.0, 0.0
    for i in range(rows):
        row = items[i * per:(i + 1) * per]
        if not row:
            continue
        total = sum(s.size[0] + 3 for s, _ in row)
        depth = max(s.size[1] for s, _ in row)
        width, x = max(width, total), -total / 2
        z += depth / 2
        for s, obs in row:
            for o in obs:
                bpy.context.scene.collection.objects.link(o)
                if o.parent is None:
                    o.location = K.B((x + s.size[0] / 2 + 1.5, 0, z))
            _figure((x + s.size[0] + 1.2, 0, z + s.size[1] / 2 + 1))
            x += s.size[0] + 3
        z += depth / 2 + 5
    _plane("S_Ground", -0.01, (300, 300), (0.56, 0.62, 0.22))
    d = width * 1.12
    top = max(s.height for s, _ in items)
    out = os.path.join(K.OUT, "_%s.png" % module)
    shoot(out, (width * 0.12, d * 0.42 + top * 0.5, z * 0.5 + d), (0, top * 0.22, z * 0.42), 36, (1100, 700) if draft else (1800, 1100))
    print("[staedte] render", out, flush=True)
