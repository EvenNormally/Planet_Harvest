"""Planet Harvest · Orbital cannon: review renders (Cycles on the CPU; EEVEE has no GPU context headless on macOS).

    blender -b Tools/Blender/kanone/out/OrbitalCannon_v1.blend --python Tools/Blender/kanone/k_render.py -- [--out DIR] [--backfaces] [names...]

Names: overview deck breech barrel muzzle arm console top (default: all). PH_RENDER_SAMPLES sets the samples (24).
--backfaces paints every visible back face magenta. Nothing is saved; the muzzle view moves the carriage and bends the arm over the bore.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import k_kit as K  # noqa: E402
import k_layout as Lo  # noqa: E402

SAMPLES = int(os.environ.get("PH_RENDER_SAMPLES", "24"))
polar = K.polar
_base = {}


def flat(name, rgb, rough=0.9):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    return m


def setup():
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = SAMPLES
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 4
    sc.view_settings.view_transform = 'Standard'
    sc.view_settings.exposure = 0.0
    w = bpy.data.worlds.new("K_World")
    sc.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.42, 0.45, 0.78, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.75
    sun = bpy.data.objects.new("K_Sun", bpy.data.lights.new("K_Sun", 'SUN'))
    sun.data.energy = 4.2
    sun.data.angle = math.radians(1.5)
    sc.collection.objects.link(sun)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=160, ring_count=80, radius=120, location=K.B((0, -120.35, 0)))
    g = bpy.context.active_object
    g.data.materials.append(flat("K_Grass", (0.13, 0.33, 0.06)))
    for poly in g.data.polygons:
        poly.use_smooth = True
    for o in bpy.data.objects:
        if o.get("ph_collider"):
            o.hide_render = True
    return sun


def light(sun, from_pos):
    """Sun shining from a Unity-space direction."""
    sun.rotation_euler = K.B(from_pos).to_track_quat('Z', 'Y').to_euler()


def figure(pos):
    """1.8 m capsule as scale."""
    bpy.ops.mesh.primitive_cylinder_add(radius=0.28, depth=1.8, location=K.B(Vector(pos) + Vector((0, 0.9, 0))))
    o = bpy.context.active_object
    o.data.materials.append(flat("K_Figure", (0.9, 0.35, 0.05)))
    return o


def pose(lift=0.0, turret=0.0, up=0.0, fore=0.0, capsule=None):
    """Forward kinematics in Unity space over the flat hierarchy; angles in degrees, + tilts up towards the rest direction."""
    obs = bpy.data.objects
    tree = {"SE_Cabin": None, "SE_Cabin_Pinion": "SE_Cabin", "SE_Arm_Turret": "SE_Cabin", "SE_Arm_Upper": "SE_Arm_Turret", "SE_Arm_Fore": "SE_Arm_Upper",
            "SE_Arm_Wrist": "SE_Arm_Fore", "SE_Arm_Tip": "SE_Arm_Wrist", "SE_Arm_Claw_01": "SE_Arm_Wrist", "SE_Arm_Claw_02": "SE_Arm_Wrist",
            "SE_Arm_Claw_03": "SE_Arm_Wrist"}
    C = Matrix((K.B((1, 0, 0)), K.B((0, 1, 0)), K.B((0, 0, 1)))).transposed().to_4x4()
    axis = Vector((0, 0, 1))
    rot = {"SE_Arm_Turret": Matrix.Rotation(math.radians(turret), 4, 'Y'), "SE_Arm_Upper": Matrix.Rotation(math.radians(up), 4, axis),
           "SE_Arm_Fore": Matrix.Rotation(math.radians(fore), 4, axis), "SE_Arm_Wrist": Matrix.Rotation(math.radians(-up - fore), 4, axis)}
    done = {}
    for n, parent in tree.items():
        rest = _base.setdefault(n, K.U(obs[n].location))
        if parent is None:
            M = Matrix.Translation(rest + Vector((0, lift, 0)))
        else:
            M = done[parent] @ Matrix.Translation(rest - _base[parent]) @ rot.get(n, Matrix.Identity(4))
        done[n] = M
        obs[n].matrix_world = C @ M @ C.inverted()
    tip = done["SE_Arm_Tip"].translation
    if capsule:
        foot = K.U(obs["SE_Capsule"].location) if "cap" not in _base else _base["cap"]
        _base["cap"] = foot
        for n in ("SE_Capsule", "SE_Capsule_Glass", "SE_Capsule_Fill"):
            r = _base.setdefault(n, K.U(obs[n].location))
            obs[n].location = K.B(tip + (r - foot - Vector((0, 3.0, 0))) * capsule)
            obs[n].scale = (capsule,) * 3
    return tip


def solve(radius, height):
    """Upper / fore angles (deg from rest) that put the wrist at (radius from the shoulder outward, height)."""
    L = 5.5
    d = math.hypot(radius, height)
    a = math.acos(min(1, d / (2 * L)))
    base = math.atan2(radius, height)             # from up towards outward
    q1 = base - a                                 # elbow above
    q2 = base + a
    r1 = math.atan2(1.4, 5.32)
    r2 = math.atan2(4.2, -3.55)
    return math.degrees(q1 - r1), math.degrees((q2 - r2) - (q1 - r1))


def backface_view():
    """Check mode: front faces grey, visible back faces magenta."""
    m = bpy.data.materials.new("K_Backfaces")
    m.use_nodes = True
    nt = m.node_tree
    geo, mix = nt.nodes.new("ShaderNodeNewGeometry"), nt.nodes.new("ShaderNodeMixShader")
    red = nt.nodes.new("ShaderNodeEmission")
    red.inputs[0].default_value = (1, 0, 1, 1)
    red.inputs[1].default_value = 3
    nt.links.new(geo.outputs["Backfacing"], mix.inputs[0])
    nt.links.new(nt.nodes["Principled BSDF"].outputs[0], mix.inputs[1])
    nt.links.new(red.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], nt.nodes["Material Output"].inputs[0])
    bpy.context.view_layer.material_override = m


def shot(name, eye, target, lens=30.0, size=(1280, 900)):
    sc = bpy.context.scene
    cam = bpy.data.objects.new("K_Cam", bpy.data.cameras.new("K_Cam"))
    sc.collection.objects.link(cam)
    cam.location = K.B(eye)
    cam.rotation_euler = (K.B(target) - K.B(eye)).to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = lens
    cam.data.clip_end = 1000
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("[kanone] render", sc.render.filepath, flush=True)


def main(names):
    sun = setup()
    if BACKFACES:
        backface_view()
    W = Lo.WALK
    figure(polar(11.4, 330, W))
    figure(polar(10.2, 4, W))
    light(sun, (-0.55, 0.75, 0.7))
    fill = bpy.data.objects.get("SE_Capsule_Fill")
    if fill:
        m = flat("K_Fill", (0.75, 0.22, 0.04), 0.7)
        fill.data = fill.data.copy()
        fill.data.materials.clear()
        fill.data.materials.append(m)

    def muzzle(name, eye, target, lens):
        q = solve(8.2, 6.9)
        pose(Lo.TRAVEL, 180, *q, capsule=1.4)
        shot(name, eye, target, lens)
        pose(capsule=1.0)
        cap = bpy.data.objects
        for n in ("SE_Capsule", "SE_Capsule_Glass", "SE_Capsule_Fill"):
            cap[n].location = K.B(_base[n])

    def top():
        hidden = [o for o in bpy.data.objects if o.name.startswith(("SE_Tower_Seg", "SE_Tower_Crown", "SE_Rail_0", "SE_Rail_Crown", "SE_Beacons", "SE_WaterRiser"))]
        for o in hidden:
            o.hide_render = True
        shot("13_deck_oben", (0.0, 62, -0.02), (0, 0, 0), 40)
        for o in hidden:
            o.hide_render = False
    jobs = {
        "overview": lambda: shot("01_gesamt", (-52, 26, 66), (0, 41, 0), 26, (900, 1300)),
        "overview_low": lambda: shot("02_gesamt_boden", (16, 4, 56), (-1, 36, 0), 20, (900, 1300)),
        "deck": lambda: shot("03_deck_bucht_pult", (-27, 17, 19), (-7, 5, 1), 30),
        "breech": lambda: shot("04_verschluss", (3.5, W + 2.0, 19.5), (0, 7.0, 4), 24),
        "breech_right": lambda: (light(sun, (0.8, 0.75, 0.3)), shot("05_verschluss_luke", (21, 9, -9), (4, 8.5, -1), 28), light(sun, (-0.55, 0.75, 0.7))),
        "barrel": lambda: shot("06_rohr_mitte", (-13, 35, 14), (-1, 37.5, 0), 26),
        "barrel_front": lambda: shot("07_rohr_front", (7, 44, 13), (0, 44, 2), 30),
        "barrel_back": lambda: (light(sun, (0.2, 0.75, -0.9)), shot("08_rohr_hinten", (-9, 28, -16), (0, 31, 0), 26), light(sun, (-0.55, 0.75, 0.7))),
        "muzzle": lambda: muzzle("09_muendung", (-15, 97, 19), (-2.5, 84.5, 0), 26),
        "muzzle_low": lambda: muzzle("10_muendung_unten", (-11, 73, 20), (-2, 81, 0), 24),
        "arm": lambda: shot("11_arm_ruhe", (-15.5, 8.0, 17), (-9.6, 7.6, 0), 32),
        "console": lambda: shot("12_pult", tuple(polar(13.2, 338, W + 2.0)), tuple(polar(9.6, 329, W + 0.95)), 32),
        "top": top,
        "capsule": lambda: shot("14_kapsel", (-18.5, 6.5, -8.5), (-11.6, 4.9, -4.4), 38),
    }
    for n in names or list(jobs):
        jobs[n]()


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    OUT = os.path.join(K.OUT, "renders")
    if "--out" in argv:
        i = argv.index("--out")
        OUT = argv[i + 1]
        del argv[i:i + 2]
    BACKFACES = "--backfaces" in argv
    main([a for a in argv if a != "--backfaces"])
