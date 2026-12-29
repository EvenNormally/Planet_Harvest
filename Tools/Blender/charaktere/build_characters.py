"""Builds the playable miners (Blender 5.x, headless):

    Blender --background --factory-startup --python Tools/Blender/charaktere/build_characters.py -- Orange [Blue ...]
            [--no-export] [--render DIR] [--no-anims] [--poses DIR [--pose-list CLIP:T,...]] [--clipcheck [--only CLIP,CLIP]] [--quick]

Per character: Assets/_Game/Art/Models/Characters/CH_Player_<Name>.fbx (rig "Rig", meshes Body_LOD0..2, clips),
Assets/_Game/Art/Textures/Characters/TX_Character_<Name>_Color|Normal.png,
Tools/Blender/charaktere/blend/CH_Player_<Name>.blend and manifest/CH_Player_<Name>.json (triangles, face rect, clips).
--clipcheck tests every clip (parts through each other, soles below the ground, sliding feet, sitting clips on
their seat, climbing hands and boots on the rock); a failure ends with exit code 1.
The shapes come from Tools/Blender/figur_neu (spiel.py reduces and bakes them); --quick builds them coarser for work on clips.
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(1, os.path.join(HERE, "..", "figur_neu"))

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import char_kit as C  # noqa: E402
import spiel as S  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


render_dir = option("--render")
pose_dir = option("--poses")
taken = {render_dir, pose_dir, option("--pose-list"), option("--only")}
export = "--no-export" not in argv
names = [a for a in argv if not a.startswith("--") and a not in taken] or list(S.GERMAN)
with_anims = "--no-anims" not in argv
only = option("--only")  # with --clipcheck: test just these clips (comma list), for work on one clip


def build_character(name, anims=True):
    P = S.spec(name)
    rig = C.build_rig(S.joints(name))
    meshes = S.build(name, rig, os.path.join(C.PROJECT, "Assets", "_Game", "Art", "Textures", "Characters") if export
                     else os.path.join(HERE, "out", "textures"), 2.2 if "--quick" in argv else 1.15)
    for obj in meshes:
        C.bake_ao([obj])
    clips = []
    if anims:
        import char_anims as A
        C.place_tool_socket(rig, A.HOLD_POSE(P))
        clips = C.bake_clips(rig, A.clips(P))
    return rig, meshes, [C.triangles_of(o) for o in meshes], (0.0, 0.0, 1.0, 1.0), clips


failures = 0
for name in names:
    C.reset()
    rig, meshes, tris, rect, clips = build_character(name, anims=with_anims)
    print(f"[charaktere] {name}: triangles LOD {tris} face rect {rect} clips {[c['name'] for c in clips]}")
    if render_dir:
        os.makedirs(render_dir, exist_ok=True)
        for o in meshes[1:]:
            o.hide_render = True
        rig.hide_render = True
        C.setup_render((700, 820))
        c = Vector((0, 1.0, 0))
        for tag, pos in (("vorne", (0, 1.1, 4.3)), ("seite", (-4.3, 1.1, 0)), ("hinten", (0, 1.2, -4.3)),
                         ("schraeg", (2.6, 1.7, 3.4))):
            C.render(os.path.join(render_dir, f"{name}_{tag}.png"), pos, c, lens=50)
        C.setup_render((800, 600))
        C.render(os.path.join(render_dir, f"{name}_helm.png"), (0.6, 1.8, 1.7), (0, 1.72, 0), lens=60)
        C.render(os.path.join(render_dir, f"{name}_rucksack.png"), (-1.1, 1.55, -1.9), (0, 1.22, -0.3), lens=55)
        C.render(os.path.join(render_dir, f"{name}_arm.png"), (-1.3, 1.3, -0.9), (-0.3, 1.12, -0.05), lens=60)
        C.render(os.path.join(render_dir, f"{name}_beine.png"), (0.9, 0.7, 1.6), (0, 0.4, 0.05), lens=55)
        for i, o in enumerate(meshes):
            o.hide_render = i != 1
        C.setup_render((420, 490))
        C.render(os.path.join(render_dir, f"{name}_lod1.png"), (0, 1.15, 6.2), c, lens=50)
        for i, o in enumerate(meshes):
            o.hide_render = i != 2
        C.render(os.path.join(render_dir, f"{name}_lod2.png"), (0, 1.15, 6.2), c, lens=50)
        for i, o in enumerate(meshes):
            o.hide_render = i != 0
    if "--clipcheck" in argv and with_anims:
        import char_anims as A
        import clipcheck
        made = [c for c in A.clips(S.spec(name)) if not only or c[0] in only.split(",")]
        fns = {c[0]: c[3] for c in made}
        fns["Rest"] = lambda t: {}
        hits = clipcheck.check(rig, meshes[0], fns, C.apply_pose, samples=16)
        C.clear_pose(rig)
        print(f"[clipcheck] {name}: {len(hits)} overlapping samples")
        worst = {}
        for clip, t, a, b, n in hits:
            key = (clip, a, b)
            if n > worst.get(key, (0, 0))[0]:
                worst[key] = (n, t)
        for (clip, a, b), (n, t) in sorted(worst.items()):
            print(f"[clipcheck] {name} {clip:12s} {a:22s} x {b[:30]:30s} max {n:4d} at t={t}")
        feet = clipcheck.ground(rig, meshes[0], made, C.apply_pose, A.GROUND, C.FPS)
        C.clear_pose(rig)
        for r in feet:
            print(f"[clipcheck] {name} {r['clip']:12s} sole {r['lowest'] * 100:6.2f} cm at frame {r['frame']:6.2f}, slip "
                  f"{r['slip'] * 100:5.2f} cm, float {r['float'] * 100:5.2f} cm  {'ok' if r['ok'] else 'FAILED'}")
        seats = clipcheck.seat(rig, meshes[0], made, C.apply_pose, A.SEATS)
        C.clear_pose(rig)
        for r in seats:
            print(f"[clipcheck] {name} {r['clip']:12s} seat {r['rest'] * 100:6.2f} cm, trunk {r['above'] * 100:6.2f} cm above it, "
                  f"soles {r['sole'] * 100:5.2f} cm, lowest {r['lowest'] * 100:5.2f} cm ({r['part']})  {'ok' if r['ok'] else 'FAILED'}")
        rocks = clipcheck.rock(rig, meshes[0], made, C.apply_pose, A.ROCK)
        C.clear_pose(rig)
        for r in rocks:
            print(f"[clipcheck] {name} {r['clip']:12s} in the rock {r['deep'] * 100:5.2f} cm ({r['part']}), hold off it "
                  f"{r['off'] * 100:5.2f} cm, slip {r['slip'] * 100:5.2f} cm  {'ok' if r['ok'] else 'FAILED'}")
        # the bind pose is listed for the modeller, the game never shows it
        failures += sum(h[0] != "Rest" for h in hits) + sum(not r["ok"] for r in feet + seats + rocks)
    if pose_dir and with_anims:
        import char_anims as A
        os.makedirs(pose_dir, exist_ok=True)
        for o in meshes[1:]:
            o.hide_render = True
        rig.hide_render = True
        C.setup_render((700, 800))
        fns = {c[0]: c[3] for c in A.clips(S.spec(name))}
        chosen = option("--pose-list")
        poses = [(c.split(":")[0], float(c.split(":")[1])) for c in chosen.split(",")] if chosen else [
            ("Walk", 0.25), ("Run", 0.25), ("Hold", 0.0), ("Drill", 0.2), ("JumpUp", 0.0), ("JumpUp", 1.0), ("Fall", 0.3),
            ("Land", 0.0), ("Cheer", 0.25), ("Deliver", 0.45), ("Interact", 0.5), ("StrafeRight", 0.25), ("Switch", 0.5),
            ("Swim", 0.0), ("Swim", 0.5), ("SwimTread", 0.25), ("Ride", 0.0), ("Wave", 0.4), ("Idle", 0.21), ("Idle", 0.64)]
        for clip, t in poses:
            C.apply_pose(rig, fns[clip](t))
            bpy.context.view_layer.update()
            C.render(os.path.join(pose_dir, f"{name}_{clip}_{int(t * 100)}.png"), (1.3, 1.4, 4.2), Vector((0, 1.0, 0.1)), lens=40)
            if clip in ("Swim", "Ride", "Climb", "ClimbHang"):
                C.render(os.path.join(pose_dir, f"{name}_{clip}_{int(t * 100)}_seite.png"), (-4.2, 1.2, 0.4), Vector((0, 0.9, 0.1)), lens=40)
            if clip == "Hold":
                C.render(os.path.join(pose_dir, f"{name}_Hold_oben.png"), (-0.9, 2.6, 1.2), Vector((0, 1.1, 0.15)), lens=45)
        C.clear_pose(rig)
        for o in meshes:
            o.hide_render = False
    if "--no-export" not in argv:
        fbx = os.path.join(C.MODEL_DIR, f"CH_Player_{name}.fbx")
        blend = os.path.join(HERE, "blend", f"CH_Player_{name}.blend")
        for o in meshes:
            o.hide_render = False
        C.export_fbx(rig, meshes, fbx, blend)
        C.write_manifest(os.path.join(HERE, "manifest", f"CH_Player_{name}.json"), {
            "name": f"CH_Player_{name}",
            "fbx": fbx[fbx.find("Assets/"):].replace("\\", "/"),
            "blend": f"blend/CH_Player_{name}.blend",
            "triangles": {"LOD0": tris[0], "LOD1": tris[1], "LOD2": tris[2]},
            "faceRect": list(rect),
            "fps": C.FPS,
            "clips": clips,
        })
        print("[charaktere] exported", fbx)

if "--clipcheck" in argv:
    print(f"[clipcheck] {'FAILED: ' + str(failures) + ' findings' if failures else 'all clips passed'}")
    sys.stdout.flush()
    if failures:
        sys.exit(1)
