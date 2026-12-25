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
import k_shaft_pose as Sp  # noqa: E402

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


_stack = []


def climb(travel=0.0, release=0.0, count=5):
    """Climbing gear in a pose of k_shaft_pose: `count` stacked segments, cut at the top as in the game, foot on the heart;
    count 0 = the bare model as it is exported."""
    for o in _stack:
        bpy.data.objects.remove(o)
    _stack.clear()
    obj = lambda n: bpy.data.objects[n]                      # noqa: E731
    rest = {n: _base.setdefault(n, obj(n).matrix_world.copy()) for n in Sp.PINIONS + Sp.CLAMPS + (Sp.SEGMENT, Sp.FOOT)}
    for n, M in Sp.poses({n: K.U(rest[n].translation) for n in Sp.PINIONS + Sp.CLAMPS}, travel, release).items():
        obj(n).matrix_world = Ps.blender(M) @ rest[n]
    obj(Sp.FOOT).matrix_world = Ps.blender(Sp.foot(travel)) @ rest[Sp.FOOT] if count else rest[Sp.FOOT]
    seg = obj(Sp.SEGMENT)
    seg.hide_render = count > 0
    for i in range(count):
        M = Ps.blender(Sp.shaft(travel, i)) @ rest[Sp.SEGMENT]
        c = bpy.data.objects.new("K_Shaft_%d" % i, seg.data.copy())
        bpy.context.scene.collection.objects.link(c)
        c.matrix_world = M
        for v in c.data.vertices:
            q = M @ v.co
            v.co = M.inverted() @ Vector((q.x, q.y, Sp.cut(q.z)))      # Blender z = Unity y
        _stack.append(c)


def lathe_ground(name, prof, rgb, a0=0.0, a1=360.0, glow=0.0, n=96):
    verts, faces = K.geo_lathe(prof, n, a0=a0, a1=a1, caps=False)
    me = bpy.data.meshes.new(name)
    me.from_pydata([K.B(v) for v in verts], [], faces)
    o = bpy.data.objects.new(name, me)
    m = flat(name, rgb)
    if glow:
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Emission Color"].default_value = (*rgb, 1)
        b.inputs["Emission Strength"].default_value = glow
    me.materials.append(m)
    bpy.context.scene.collection.objects.link(o)
    return o


def lamp(pos, power, size=3.0, rgb=(1, 0.95, 0.88)):
    o = bpy.data.objects.new("K_Lamp", bpy.data.lights.new("K_Lamp", 'POINT'))
    o.data.energy, o.data.shadow_soft_size, o.data.color = power, size, rgb
    o.location = K.B(pos)
    bpy.context.scene.collection.objects.link(o)
    return o


def shaft_jobs(sun):
    """Views of the climbing gear: the ground is mined away, the platform stands on its shaft."""
    py, eye = Lo.PINION_Y, polar

    def view(job, travel=0.0, release=0.0, count=5, hide=(), lamps=(), pit=False):
        def run():
            grass = [o for o in bpy.data.objects if o.type == 'MESH' and o.data.materials and o.data.materials[0] and o.data.materials[0].name == "K_Grass"]
            gone = grass + [o for o in bpy.data.objects if o.name.startswith(tuple(hide) or ("-",)) and not o.hide_render]
            for o in gone:
                o.hide_render = True
            extra = [lamp(*q) for q in lamps]
            r = Lo.HEART_R
            top = Lo.ANCHOR_TIP + travel
            if count:
                extra.append(lathe_ground("K_Heart", [(r * math.sin(math.radians(2 * k)), top - r + r * math.cos(math.radians(2 * k)) - 0.02) for k in range(24)], (0.02, 0.10, 0.13), glow=0.12))
            if pit:
                wall = [(26, -0.35), (24.5, -3), (25.2, -6), (22.5, -10), (23.0, -15), (20.2, -19), (20.6, -24), (17.5, -29), (13.6, top - 5.3)]
                extra.append(lathe_ground("K_Turf", [(62, -6.5), (48, -2.6), (36, -0.9), wall[0], (25.9, -1.0)], (0.13, 0.33, 0.06), 95, 285))
                extra.append(lathe_ground("K_Soil", [(25.9, -1.0)] + wall[1:4], (0.24, 0.13, 0.07), 95, 285))
                extra.append(lathe_ground("K_Rock", wall[3:], (0.16, 0.13, 0.13), 95, 285))
            climb(travel, release, count)
            job()
            climb(0, 0, 0)
            for o in extra:
                bpy.data.objects.remove(o)
            for o in gone:
                o.hide_render = False
            light(sun, (-0.55, 0.75, 0.7))
        return run

    under = [(eye(9, 70, -5), 900), (eye(9, 10, -4), 500, 3.0, (0.8, 0.9, 1)), (eye(4.0, 40, -3.0), 160, 0.5)]
    gear = [(eye(5.2, 44, -0.9), 90, 0.5), (eye(4.4, 8, -1.2), 60, 0.4, (0.8, 0.9, 1)), (eye(3.4, 60, -0.6), 25, 0.3)]
    # cut open towards the camera: without the platform the gear shows from outside
    open_ = ("SE_Platform", "SE_Tower", "SE_Water", "SE_Details", "SE_Slot", "SE_Ring", "SE_Rail", "SE_Res", "SE_Shaft_Drive", "SE_Shaft_Clamp", "SE_Shaft_Signal")
    front = [(eye(6, 60, 3), 250, 0.6), (eye(6, 0, 0), 160, 0.6, (0.8, 0.9, 1))]
    c30, c60 = eye(2.75, 30, py), eye(2.75, 60, Lo.CLAMP_Y)
    jobs = {
        "shaft_full": view(lambda: shot("30_schaft_gesamt", (13, -7, 76), (0, 2.5, 0), 27, (1100, 1300)), pit=True, lamps=[(eye(17, 320, -12), 9000, 4.0), (eye(15, 40, -24), 5000, 4.0)]),
        "shaft_whole": view(lambda: shot("30b_schaft_ganze_kanone", (30, 6, 150), (0, 23, 0), 40, (900, 1500)), pit=True, lamps=[(eye(17, 320, -12), 9000, 4.0), (eye(15, 40, -24), 5000, 4.0)]),
        "bare": view(lambda: shot("39_modell_ohne_welt", (50, 14, 135), (0, 38, 0), 40, (900, 1300)), count=0),
        "bare_foot": view(lambda: shot("39b_modell_fuss_am_segment", eye(13, 24, Lo.FOOT_Y - 1.2), (0, Lo.FOOT_Y + 1.6, 0), 28), count=0, lamps=[(eye(10, 60, -9), 900, 1.5), (eye(10, 330, -4), 600, 1.5, (0.8, 0.9, 1))]),
        "shaft_pit": view(lambda: shot("31_grube_blick_nach_oben", eye(10.5, 44, -7.6), (0.2, 0.2, 0.0), 21), lamps=under),
        "shaft_pit_far": view(lambda: shot("31b_unterseite", eye(19, 40, -9), (0, 0.6, 0), 24), lamps=under + [(eye(15, 100, -8), 1500), (eye(15, 330, -8), 1500)]),
        "shaft_pit_low": view(lambda: shot("31c_schacht_senkrecht", eye(4.6, 47, -5.2), eye(2.6, 40, 1.0), 20), lamps=under + gear),
        "shaft_gear": view(lambda: shot("32_antrieb_nah", eye(4.55, 47, -1.7), eye(3.1, 38, 0.95), 24), lamps=gear),
        "clamp_closed": view(lambda: shot("34a_klemme_zu", eye(3.72, 70, -0.75), eye(2.86, 61.5, 0.78), 34, (1000, 900)), lamps=[(eye(4.2, 76, -1.2), 50, 0.3), (eye(3.2, 48, -0.8), 25, 0.3)]),
        "clamp_open": view(lambda: shot("34b_klemme_offen", eye(3.72, 70, -0.75), eye(2.86, 61.5, 0.78), 34, (1000, 900)), release=1.0, lamps=[(eye(4.2, 76, -1.2), 50, 0.3), (eye(3.2, 48, -0.8), 25, 0.3)]),
        "shaft_seam": view(lambda: shot("35_schaft_stoss", eye(6.4, 14, Lo.SHAFT_TOP - Lo.SHAFT_SEG + 1.6), eye(1.2, 20, Lo.SHAFT_TOP - Lo.SHAFT_SEG), 34), lamps=[(eye(7, 45, -4), 500, 1.0), (eye(7, 340, -7), 250, 1.0, (0.8, 0.9, 1))]),
        "shaft_foot": view(lambda: shot("36_fuss_auf_dem_herzen", eye(12.5, 24, Lo.ANCHOR_TIP + 4.6), (0, Lo.ANCHOR_TIP + 0.1, 0), 30), lamps=[(eye(10, 60, Lo.ANCHOR_TIP + 6), 1500, 1.5), (eye(10, 330, Lo.ANCHOR_TIP + 5), 900, 1.5, (0.8, 0.9, 1))]),
    }
    for tag, t in (("a_0m", 0.0), ("b_0m10", 0.1), ("c_1m", 1.0), ("d_3m3", 3.3)):
        jobs["pinion_" + tag] = view(lambda tag=tag: shot("33%s_ritzel" % tag, c30 + eye(2.5, 120, -0.75) + eye(0.5, 30), c30 + eye(0.16, 30), 36, (900, 900)), travel=t, release=1.0 if t else 0.0, hide=open_, lamps=front)
    # whole gear without the hub, from below at an angle: released and travelled
    hub = tuple(n for n in open_ if not n.startswith("SE_Shaft"))
    jobs["gear_open"] = view(lambda: shot("37_antrieb_frei_3m3_offen", eye(7.4, 34, -2.4), (0, 0.8, 0), 30), travel=3.3, release=1.0, hide=hub, lamps=[(eye(7, 60, -3), 500, 1.0), (eye(7, 0, -2), 300, 1.0, (0.8, 0.9, 1)), (eye(7, 30, 5), 300)])
    jobs["gear_top"] = view(lambda: shot("38_antrieb_von_oben", eye(8.0, 20, 7.5), (0, 0.9, 0), 32), hide=hub, lamps=[(eye(8, 60, 7), 700, 1.0), (eye(8, 330, 5), 400, 1.0, (0.8, 0.9, 1))])
    return jobs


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
    jobs.update(shaft_jobs(sun))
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
