"""Planet Harvest · Orbital cannon: review renders (Cycles on the CPU; EEVEE has no GPU context headless on macOS).

    blender -b Tools/Blender/kanone/out/OrbitalCannon_v1.blend --python Tools/Blender/kanone/k_render.py -- [--out DIR] [--backfaces] [names...]

Names: see `jobs` below; every container kind (PressTub, Barrel, ...) has a view of its own (default: all). PH_RENDER_SAMPLES sets the samples (24).
--backfaces paints every visible back face magenta. Nothing is saved.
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
import k_pose as Ps  # noqa: E402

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


COLOURS = {"PressTub": (0.46, 0.28, 0.13), "Barrel": (0.58, 0.61, 0.65), "MagneticBin": (0.67, 0.28, 0.18), "OreHopper": (0.88, 0.52, 0.25), "PrismBox": (0.65, 0.53, 0.84),
           "GlassSphere": (0.33, 0.62, 0.95), "OrganicTank": (0.42, 0.74, 0.3), "GlowPrism": (0.55, 0.92, 1), "GoldVault": (1, 0.8, 0.22), "HeavyDuty": (0.8, 0.86, 0.95),
           "StasisRing": (0.45, 1, 0.8), "CoreField": (1, 0.45, 0.12)}          # MaterialSpec.ContainerColor


def pose(**kw):
    """Puts carriage and arm into a pose of k_pose."""
    for n, M in Ps.pose(**kw).items():
        if n in bpy.data.objects:
            o = bpy.data.objects[n]
            rest = _base.setdefault(n, o.matrix_world.copy())
            o.matrix_world = Ps.blender(M) @ rest


def container(k, scale=1.0, foot=None, turn=None):
    """Sets template k on its cradle (or on `foot`) with its front turned away from the barrel."""
    a = Lo.all_slots()[0][k] if turn is None else turn
    rest = Lo.bay_point(k)
    T = Matrix.Translation(foot if foot is not None else rest) @ Matrix.Rotation(math.radians(a), 4, 'Y') @ Matrix.Scale(scale, 4) @ Matrix.Translation(-rest)
    for o in bpy.data.objects:
        if o.name.startswith("SE_Capsule_" + Lo.KINDS[k]):
            r = _base.setdefault(o.name, o.matrix_world.copy())
            o.matrix_world = Ps.blender(T) @ r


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
    figure(polar(10.3, 330, W))
    figure(polar(10.2, 4, W))
    figure(polar(16.4, 258, W))
    light(sun, (-0.55, 0.75, 0.7))
    slots = Lo.all_slots()[0]
    for k, kind in enumerate(Lo.KINDS):
        fill = bpy.data.objects["SE_Capsule_%s_Fill" % kind]
        fill.data = fill.data.copy()
        fill.data.materials.clear()
        fill.data.materials.append(flat("K_Fill_" + kind, tuple(K.srgb_to_linear(c) for c in COLOURS[kind]), 0.7))
        container(k)

    def muzzle(name, eye, target, lens):
        s = 1.4
        y = Lo.MUZZLE_Y + 0.8 + Lo.CAP_H * s + Lo.HEAD_L - Lo.TRAVEL
        pose(ride=Lo.TRAVEL, slew=180, wrist=(2 * Lo.TURRET_R, y), claws=Ps.hold_angle(s))
        container(5, s, Vector((0, Lo.MUZZLE_Y + 0.8, 0)))
        shot(name, eye, target, lens)
        pose()
        container(5)

    def top():
        hidden = [o for o in bpy.data.objects if o.name.startswith(("SE_Tower_Seg", "SE_Tower_Crown", "SE_Rail_0", "SE_Rail_Crown", "SE_Beacons"))]
        for o in hidden:
            o.hide_render = True
        shot("13_deck_oben", (0.0, 62, -0.02), (0, 0, 0), 40)
        for o in hidden:
            o.hide_render = False

    def grab(name, k, s, eye, target, lens=30):
        """The arm holds container k on its cradle."""
        pose(azimuth=slots[k], wrist=Ps.bay_wrist(s), claws=Ps.hold_angle(s))
        container(k, s)
        shot(name, eye, target, lens)
        pose()
        container(k)

    def carry():
        """Underway on the ring with a large container above the others."""
        s, k = 1.5, 3
        y = 9.4 + Lo.CAP_H * s
        pose(azimuth=236.0, wrist=(Lo.RING_C, y + Lo.HEAD_L), claws=Ps.hold_angle(s))
        container(k, s, polar(Lo.RING_C, 236.0, 9.4), 236.0)
        shot("16_umlauf", (-30, 13, 6), (-7, 9, -5), 28)
        pose()
        container(k)

    def single(k):
        c = Lo.bay_point(k)
        others = [o for o in bpy.data.objects if o.type == 'MESH' and not o.name.startswith(("SE_Capsule_" + Lo.KINDS[k], "SE_Bay_%02d" % (k + 1), "SE_Platform", "SE_Slot", "K_"))
                  and not o.hide_render]
        for o in others:
            o.hide_render = True
        light(sun, polar(1, slots[k] + 40, 0.9))
        shot("20_%02d_%s" % (k + 1, Lo.KINDS[k]), c + polar(5.2, slots[k] + 24, 2.5), c + Vector((0, 1.5, 0)), 50, (760, 900))
        for o in others:
            o.hide_render = False
        light(sun, (-0.55, 0.75, 0.7))

    jobs = {
        "overview": lambda: shot("01_gesamt", (-52, 26, 66), (0, 41, 0), 26, (900, 1300)),
        "overview_low": lambda: shot("02_gesamt_boden", (16, 4, 56), (-1, 36, 0), 20, (900, 1300)),
        "deck": lambda: shot("03_deck_ring", (-33, 24, 25), (-1, 5, 0), 30),
        "eye": lambda: shot("04_deck_augenhoehe", polar(16.6, 354, W + 1.7), (-5.5, 7.6, 1), 22),
        "eye_side": lambda: shot("04b_augenhoehe_schiene", polar(16.9, 260, W + 1.7), polar(2, 300, 7.8), 20),
        "breech": lambda: shot("05_verschluss", (3.5, W + 2.0, 19.5), (0, 7.0, 4), 24),
        "breech_right": lambda: (light(sun, (0.8, 0.75, 0.3)), shot("06_verschluss_luke", (21, 9, -9), (4, 8.5, -1), 28), light(sun, (-0.55, 0.75, 0.7))),
        "ring": lambda: shot("07_ringschiene", (-15.5, 15.5, 11), (-5, 10.6, 0), 30),
        "ring_under": lambda: shot("08_ring_unten", polar(11.0, 300, W + 1.5), polar(6.5, 268, 9.6), 24),
        "barrel": lambda: shot("09_rohr_mitte", (-13, 35, 14), (-1, 37.5, 0), 26),
        "muzzle": lambda: muzzle("10_muendung", (-15, 99, 19), (-2.5, 86.5, 0), 26),
        "arm": lambda: shot("11_arm_ruhe", (-20, 11.0, 19), (-9.6, 11.6, 0), 30),
        "console": lambda: shot("12_pult", tuple(polar(12.4, 338, W + 2.0)), tuple(polar(8.6, 329, W + 0.95)), 32),
        "top": top,
        "grab": lambda: grab("15_greifen", 10, 1.75, (-31, 11, -3), (-8, 8, -6), 28),
        "grab_small": lambda: grab("15b_greifen_klein", 4, 1.0, (-31, 12, 17), (-8, 8, 4), 28),
        "carry": carry,
    }
    for k, kind in enumerate(Lo.KINDS):
        jobs[kind] = lambda k=k: single(k)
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
