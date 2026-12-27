"""Stand-in planet: control pictures (Cycles on the CPU; EEVEE has no GPU context headless on macOS).

The meshes are only for looking: the whole planet from every STEP-th sample, close-ups at full resolution around the place with a
coarse rest up to the horizon. Colours per biome, steep faces as banded rock, water at its level.
"""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector

import ep_noise as Z
from ep_grid import F4, F8, smoothstep

SAMPLES = int(os.environ.get("PH_RENDER_SAMPLES", "24"))
CLAY = os.environ.get("PH_RENDER_CLAY") == "1"                # ground without colours: shows the relief alone
KIND = "_lehm" if CLAY else ""
SIZE = (1920, 1080)
SUN = (0.43, 0.74, -0.51)
SKY = (0.62, 0.72, 0.95)
PALETTE = [((.40, .60, .17), (.66, .80, .25)), ((.38, .62, .22), (.62, .80, .30)), ((.14, .38, .28), (.52, .62, .36)), ((.50, .44, .40), (.64, .56, .49)),
           ((.93, .81, .57), (.99, .90, .69)), ((.60, .50, .82), (.86, .70, .96)), ((.05, .31, .34), (.16, .58, .52)), ((.33, .12, .33), (.62, .27, .52)),
           ((.31, .47, .14), (.58, .71, .25)), ((.10, .29, .16), (.31, .52, .21))]


def linear(c):
    c = np.asarray(c, F4)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def to_blender(v):
    """Unity (x, y, z) -> Blender (-x, -z, y)."""
    v = np.asarray(v)
    return np.stack([-v[..., 0], -v[..., 2], v[..., 1]], -1)


def B(v):
    return Vector([float(x) for x in to_blender(np.asarray(v, F8))])


# ------------------------------------------------------------------ meshes
def quads(index):
    """Two triangles per grid cell of an index array, front side outward (counter-clockwise in Blender)."""
    a, b, c, d = index[:-1, :-1], index[1:, :-1], index[1:, 1:], index[:-1, 1:]
    return a, b, c, d


def mesh(name, verts, tris, colour=None, material=None, normals=None):
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(verts))
    me.vertices.foreach_set("co", np.ascontiguousarray(verts, F4).ravel())
    me.loops.add(tris.size)
    me.loops.foreach_set("vertex_index", np.ascontiguousarray(tris, np.int32).ravel())
    me.polygons.add(len(tris))
    me.polygons.foreach_set("loop_start", np.arange(0, tris.size, 3, dtype=np.int32))
    me.update(calc_edges=True)
    me.shade_smooth()
    if colour is not None:
        a = me.attributes.new("Col", 'FLOAT_COLOR', 'POINT')
        a.data.foreach_set("color", np.concatenate([colour, np.ones((len(colour), 1), F4)], 1).astype(F4).ravel())
    if material:
        me.materials.append(material)
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def vertex_material(name, alpha=1.0, rough=0.9):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    c = nt.nodes.new("ShaderNodeAttribute")
    c.attribute_name = "Col"
    nt.links.new(c.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rough
    if alpha < 1:
        b.inputs["Alpha"].default_value = alpha
    return m


def slope_dot(g, radius):
    """Cosine between the surface normal and the local up at every sample."""
    mag, _ = g.gradient(radius, 1)
    return 1 / np.sqrt(1 + mag * mag)


def paint(g, radius, dot, f, sel):
    """Linear colours of the samples `sel` (flat indices) of face f."""
    p = (g.dirs[f].reshape(-1, 3)[sel] * g.R0).astype(F4)
    r = radius[f].reshape(-1)[sel]
    b = g.biome[f].reshape(-1)[sel]
    patch = smoothstep(-0.25, 0.25, Z.noise(p, 9, 40) * 0.65 + Z.noise(p, 3.4, 41) * 0.35)[:, None]
    lo, hi = (np.array([c[k] for c in PALETTE], F4)[b] for k in (0, 1))
    c = lo * (1 - patch) + hi * patch
    lev = g.level[f].reshape(-1)[sel]
    below = np.where(lev > 0, lev - r, 0)[:, None]
    silt, mud = np.array((.47, .50, .45), F4), np.array((.26, .31, .33), F4)
    w = smoothstep(3.5, 10, below)
    c = c * (1 - w) + silt * w
    w = smoothstep(11, 19, below)
    c = c * (1 - w) + mud * w
    band = 1 + 0.10 * np.sin((r / 2.8 + patch[:, 0] * 0.3) * 2 * np.pi)      # wide enough for the vertex grid; the game's bands are 1.4 m
    rock = (np.array((.50, .44, .40), F4) * (1 - patch) + np.array((.64, .56, .49), F4) * patch) * band[:, None]
    flat = smoothstep(0.62, 0.80, dot[f].reshape(-1)[sel])[:, None]
    c = rock * (1 - flat) + c * flat
    return linear(np.full_like(c, 0.72) if CLAY else np.clip(c, 0, 1))


def terrain(g, radius, centre=None, full=125.0, reach=330.0, step=4, name="EP_Ground"):
    """Mesh of the planet. With a centre: every sample within `full` metres, every STEP-th up to `reach`; else every STEP-th."""
    dot = slope_dot(g, radius)
    mat = vertex_material("EP_Ground")
    s, blk = g.side, 16
    out = []
    for f in range(6):
        idx = np.arange(s * s).reshape(s, s)
        tris = []
        if centre is None:
            fine = np.zeros((g.n // blk,) * 2, bool)
            coarse = ~fine
        else:
            mid = g.dirs[f][blk // 2::blk, blk // 2::blk]
            arc = np.arccos(np.clip(mid @ centre, -1, 1)) * g.R0
            fine, coarse = arc < full, (arc >= full) & (arc < reach)
        for on, st in ((fine, 1), (coarse, step)):
            if not on.any():
                continue
            a, b, c, d = (x.ravel() for x in quads(idx[::st, ::st]))
            keep = np.repeat(np.repeat(on, blk // st, 0), blk // st, 1).ravel()
            a, b, c, d = a[keep], b[keep], c[keep], d[keep]
            # n = U x V in the left-handed Unity frame points inward or outward per face: orient below
            tris.append(np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)]))
        if not tris:
            continue
        t = np.concatenate(tris)
        sel, inv = np.unique(t, return_inverse=True)
        t = inv.reshape(t.shape)
        pos = to_blender(g.dirs[f].reshape(-1, 3)[sel] * radius[f].reshape(-1)[sel][:, None])
        k = len(t) // 2
        nrm = np.cross(pos[t[k, 1]] - pos[t[k, 0]], pos[t[k, 2]] - pos[t[k, 0]])
        if nrm @ pos[t[k, 0]] < 0:
            t = t[:, ::-1]
        out.append(mesh("%s_%d" % (name, f), pos, t, paint(g, radius, dot, f, sel), mat))
    return out


def water(g, radius, step=2):
    """Translucent surface over every wet sample, coloured by depth."""
    shallow, deep = linear((.30, .90, .84)), linear((.04, .30, .86))
    mat = vertex_material("EP_Water", 0.72, 0.35)
    out = []
    for f in range(6):
        r, lev = radius[f][::step, ::step], g.level[f][::step, ::step]
        wet = r < lev
        cell = wet[:-1, :-1] | wet[1:, :-1] | wet[1:, 1:] | wet[:-1, 1:]
        if not cell.any():
            continue
        # one more ring under the shore, so the terrain cuts the water line and not the cell pattern
        lev = np.where(wet, lev, 0)
        for _ in range(2):
            m = np.pad(lev, 1, mode="edge")
            lev = np.maximum.reduce([m[1:-1, 1:-1], m[:-2, 1:-1], m[2:, 1:-1], m[1:-1, :-2], m[1:-1, 2:]])
        near = lev > 0
        cell = near[:-1, :-1] & near[1:, :-1] & near[1:, 1:] & near[:-1, 1:]
        lv = lev
        idx = np.arange(r.size).reshape(r.shape)
        a, b, c, d = (x[cell] for x in quads(idx))
        t = np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)])
        sel, inv = np.unique(t, return_inverse=True)
        t = inv.reshape(t.shape)
        pos = to_blender(g.dirs[f][::step, ::step].reshape(-1, 3)[sel] * lv.reshape(-1)[sel][:, None])
        nrm = np.cross(pos[t[0, 1]] - pos[t[0, 0]], pos[t[0, 2]] - pos[t[0, 0]])
        if nrm @ pos[t[0, 0]] < 0:
            t = t[:, ::-1]
        w = smoothstep(0, 9, (lv - r).reshape(-1)[sel])[:, None]
        out.append(mesh("EP_Water_%d" % f, pos, t, shallow * (1 - w) + deep * w, mat))
    return out


# ------------------------------------------------------------------ scene
def setup():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = SAMPLES
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 3
    sc.cycles.transparent_max_bounces = 6
    sc.render.resolution_x, sc.render.resolution_y = SIZE
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("EP_World")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes["Background"]
    bg.inputs[0].default_value = (*linear(SKY), 1)
    bg.inputs[1].default_value = 0.55
    sun = bpy.data.objects.new("EP_Sun", bpy.data.lights.new("EP_Sun", 'SUN'))
    sun.data.energy = 3.4
    sun.data.angle = math.radians(1.0)
    sun.rotation_euler = B(SUN).to_track_quat('Z', 'Y').to_euler()
    sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("EP_Cam", bpy.data.cameras.new("EP_Cam"))
    cam.data.clip_start, cam.data.clip_end = 1, 6000
    cam.data.sensor_fit = 'HORIZONTAL'
    sc.collection.objects.link(cam)
    sc.camera = cam
    return sun, cam


def light(sun, d):
    sun.rotation_euler = B(d).to_track_quat('Z', 'Y').to_euler()


def aim(cam, eye, target, up, fov=50):
    e, t, u = B(eye), B(target), B(up)
    z = (e - t).normalized()
    x = u.cross(z).normalized()
    cam.matrix_world = Matrix.Translation(e) @ Matrix((x, z.cross(x), z)).transposed().to_4x4()
    cam.data.angle = math.radians(fov)


def shoot(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("[ersatzplanet] render", path, flush=True)


def clear(objects):
    for o in objects:
        me = o.data
        bpy.data.objects.remove(o)
        bpy.data.meshes.remove(me)


def side_by_side(left, right, out):
    """Two equal pictures next to each other with a white line between."""
    px = []
    for p in (left, right):
        im = bpy.data.images.load(p)
        im.colorspace_settings.name = 'Non-Color'
        a = np.empty(im.size[0] * im.size[1] * 4, F4)
        im.pixels.foreach_get(a)
        px.append(a.reshape(im.size[1], im.size[0], 4))
        bpy.data.images.remove(im)
    bar = np.ones((px[0].shape[0], 8, 4), F4)
    a = np.concatenate([px[0], bar, px[1]], 1)
    im = bpy.data.images.new("EP_Pair", a.shape[1], a.shape[0], alpha=False)
    im.colorspace_settings.name = 'Non-Color'
    im.pixels.foreach_set(a.ravel())
    im.filepath_raw = out
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


# ------------------------------------------------------------------ places
def unit(v):
    v = np.asarray(v, F8)
    return v / np.linalg.norm(v)


def tangent(at, towards):
    return unit(towards - at * (towards @ at))


def best(g, score, avoid=75.0):
    """Direction of the sample with the highest smoothed score, away from protected places."""
    s = g.blur(score.astype(F4), 13)
    s = s * (g.places > avoid) * (g.home > 95)
    f, i, j = np.unravel_index(int(np.argmax(s)), s.shape)
    return g.dirs[f, i, j]


def places(g, info):
    """name -> (point looked at, compass direction the camera stands in, height over ground, distance, sun or None)."""
    m = g.meta
    b, h, sl, gap = g.biome, g.base - g.R0, info["broad"], g.level - g.base
    group = lambda n: unit(np.mean([s["position"] for s in m["structures"] if s["group"] == n], 0))  # noqa: E731
    wet = g.base < g.level
    lake = g.level > 350
    sea = g.water == g.sea
    peak = best(g, (b == 1) * np.clip(h - 32, 0, 30) * sl)
    cliff = best(g, sea * (~wet) * np.clip(sl - 0.9, 0, 2) * (np.abs(gap) < 14))
    beach = best(g, (b == 4) * sea * (~wet) * (sl < 0.35) * 1.0, 50)
    floor = best(g, (b == 4) * sea * wet * smoothstep(4, 10, gap) * (0.15 + np.clip(sl, 0, 0.6)))
    rocky = best(g, (b == 3) * (sl < 0.35) * 1.0)
    mountain_lake = best(g, lake * (g.base > g.level) * np.clip(sl - 0.5, 0, 2) * (-gap < 16))
    forest = best(g, (b == 9) * np.clip(sl, 0.0, 0.6))
    return {
        "bergflanke": (peak, None, 115, 120), "steilkueste": (cliff, "down", 70, 100), "strand": (beach, "down", 60, 90),
        "hafenstadt": (group("Hafenstadt"), "down", 110, 150), "landeplateau": (unit(m["cannon"]), None, 90, 170),
        "meeresboden": (floor, None, 80, 110), "felsenfeld": (rocky, None, 70, 95), "seeufer": (mountain_lake, "down", 75, 105),
        "waldhang": (forest, None, 65, 90),
    }


def stand(g, info, at, side, height, distance):
    """Camera position for a place; "down" looks at it from the downhill side (from the water), else across the light."""
    f, i, j = (int(np.round(x)) for x in g.locate(at))
    ref = g.sample(g.blur(g.base, 13), at[None])[0]
    if side == "down":
        smooth = g.blur(g.base, 13)
        _, up = g.gradient(smooth, 8)
        way = -tangent(at, up[f, i, j].astype(F8))
    else:
        sun = tangent(at, np.asarray(SUN))
        way = unit(0.55 * sun + 0.85 * np.cross(at, sun))
    ang = distance / g.R0
    d = unit(at * math.cos(ang) + way * math.sin(ang))
    ground = max(g.sample(g.base, d[None])[0], ref)
    return d * (ground + height), at * ref


def sun_for(at, eye):
    """The real sun where it stands high enough over the place, else one turned over the place (the game's sun follows the viewer)."""
    s = unit(SUN)
    if 0.35 < s @ at < 0.8:
        return s
    side = tangent(at, unit(eye))
    return unit(at * 0.5 + 0.8 * np.cross(at, side) + 0.25 * side)


def pictures(g, refined, info, folder, only=None):
    os.makedirs(folder, exist_ok=True)
    sun, cam = setup()
    want = lambda n: not only or any(n.startswith(o) for o in only)  # noqa: E731
    views = {"orbit_landeplateau": (0.25, 0.80, -0.55), "orbit_seen": (-0.35, 0.25, 0.90), "orbit_hafen": (0.10, 0.45, -0.89), "orbit_sued": (0.55, -0.70, 0.45)}
    if any(want(v) for v in views):
        for tag, r in (("basis", g.base), ("relief", refined)):
            obs = terrain(g, r, step=2) + water(g, r, 4)
            for name, d in views.items():
                if want(name):
                    d = unit(d)
                    light(sun, sun_for(d, d * 2 + np.array([0.3, 0.2, 0.1])))
                    aim(cam, d * 1100, (0, 0, 0), (0, 1, 0) if abs(d[1]) < 0.95 else (0, 0, 1), 60 if SIZE[0] < SIZE[1] else 62)
                    shoot(os.path.join(folder, "%s%s_%s.png" % (name, KIND, tag)))
            clear(obs)
        for name in views:
            if want(name):
                side_by_side(*(os.path.join(folder, "%s%s_%s.png" % (name, KIND, t)) for t in ("basis", "relief", "vergleich")))
    for name, (at, side, height, distance) in places(g, info).items():
        if not want(name):
            continue
        eye, target = stand(g, info, at, side, height * 1.25, distance)
        light(sun, sun_for(at, eye))
        aim(cam, eye, target, at, 44)
        for tag, r in (("basis", g.base), ("relief", refined)):
            obs = terrain(g, r, at, full=135) + (water(g, r) if name != "meeresboden" else [])
            shoot(os.path.join(folder, "%s%s_%s.png" % (name, KIND, tag)))
            clear(obs)
        side_by_side(*(os.path.join(folder, "%s%s_%s.png" % (name, KIND, t)) for t in ("basis", "relief", "vergleich")))
