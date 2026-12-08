"""Builds one or more robots (Blender 5.1, headless):

    blender --background --factory-startup --python Tools/Blender/roboter/build_robot.py -- r01_praezision [--no-export]
            [--render DIR] [--size 1024x768] [--lods]

A robot module provides:
    NAME, CATEGORY, DESCRIPTION     FBX name and folder below Assets/_Game/Art/Models (the .meta stays, GUIDs are kept)
    SIZE                            largest extent in metres (detail limits, ambient occlusion reach)
    CHECK                           arguments of robot_kit.check, e.g. dict(legs=6, arm=True)
    build(r)                        declares all parts and anchors (runs once per level of detail)
    POSES                           {tag: {part: (axis, degrees)}} preview poses besides the rest pose
    VIEWS (optional)                ((tag, yaw, pitch), ...)
Renders rest pose and poses; with --lods also the two lower levels.
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import robot_kit as R  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


render_dir = option("--render")
size = tuple(int(v) for v in option("--size", "1024x768").split("x"))
taken = {render_dir, option("--size")}
VIEWS = (("vorne", 215.0, 22.0), ("seite", 90.0, 4.0), ("hinten", 40.0, 38.0))

for name in [a for a in argv if not a.startswith("--") and a not in taken]:
    mod = importlib.import_module(name)
    robot = R.Robot(mod.NAME, mod.CATEGORY, mod.DESCRIPTION, mod.SIZE)
    robot.build_levels(mod.build)
    lo, hi = robot.bounds()
    print(f"[roboter] {robot.name}: size {[round(hi[i] - lo[i], 3) for i in range(3)]} lo {[round(v, 3) for v in lo]} "
          f"hi {[round(v, 3) for v in hi]} triangles {robot.level_triangles()} parts {len(robot.parts)}")
    problems = R.check(robot, **mod.CHECK)
    for p in problems:
        print("[roboter] CONTRACT", p)
    if not problems:
        print("[roboter] contract ok")
    if render_dir:
        views = getattr(mod, "VIEWS", VIEWS)
        for path in R.K.render_views(robot, os.path.join(render_dir, "ruhe"), size=size, views=views):
            print("[roboter] render", path)
        for tag, joints in getattr(mod, "POSES", {}).items():
            robot.pose(joints)
            for path in R.K.render_views(robot, os.path.join(render_dir, tag), size=size, views=views[:2]):
                print("[roboter] render", path)
        robot.pose({})
        if "--lods" in argv:
            for level in (1, 2):
                robot.show_level(level)
                for path in R.K.render_views(robot, os.path.join(render_dir, f"lod{level}"), size=size, views=views[:1]):
                    print("[roboter] render", path)
            robot.show_level(0)
    if "--no-export" not in argv:
        if problems:
            print("[roboter] not exported: fix the contract first")
        else:
            print("[roboter] exported", robot.write(name))
