"""Planet Harvest · check of the inserts (leaves of doors and gates) of the construction kit.

An insert is a model of its own that the game hangs into a frame and moves as a whole. It never stands next to another part of the grid, so
it takes no part in the joint check (k_fugen.py). Instead it is moved through its whole way here, on all three levels of detail, inside its
frame and the frame's neighbours. The module says how:

    INSERT = {"frame": "Kit_DoorFrame",                 the part it belongs to
              "places": (((x, y, z), yaw), ...),        where the game puts it in the frame, one entry per leaf (yaw in degrees like Unity)
              "slide": ((1, 0, 0), 1.25)}               way in metres   or
              "turn": 90}                               swing about its upright axis, to both sides; all leaves swing to the same side

Findings, each one blocks the export:
    hit      a face of the insert cuts a face of the frame, of a neighbour or of the other leaf
    line     a sliding leaf leaves the 4 m of its frame
The free width of the open sliding door is printed.
"""
import math

import numpy as np
from mathutils.bvhtree import BVHTree

from k_fugen import Placed

STEPS = 30
# what may stand next to a frame: wall in line, posts, walls over the corner on the inner side, plates on both sides and above
AROUND = [("Kit_Wall", (x, 0, 0), 0) for x in (-4, 4)] + [("Kit_Post_Wall", (x, 0, 0), 0) for x in (-2, 2)] + \
         [("Kit_Wall", (x, 0, -2), 1) for x in (-2, 2)] + [("Kit_Floor", (0, y, z), 0) for y in (0, 4) for z in (-2, 2)]


def tree(t):
    return BVHTree.FromPolygons([tuple(p) for p in t.reshape(-1, 3)], [(i, i + 1, i + 2) for i in range(0, len(t) * 3, 3)], all_triangles=True)


def moved(t, yaw, at):
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    x, y, z = t[..., 0], t[..., 1], t[..., 2]
    return np.stack((x * c + z * s, y, z * c - x * s), -1) + np.array(at, float)


def poses(insert):
    """(text, [(place, yaw) per leaf]) for every step of the way."""
    if "slide" in insert:
        axis, way = insert["slide"]
        for i in range(STEPS + 1):
            d = way * i / STEPS
            yield f"slide {d:.3f} m", [(np.array(at, float) + np.array(axis, float) * d, yaw) for at, yaw in insert["places"]]
    else:
        for i in range(-STEPS, STEPS + 1):
            a = insert["turn"] * i / STEPS
            # the leaf turned by 180 degrees swings against the other one, so both open to the same side
            yield f"turn {a:.1f} deg", [(at, yaw + (a if yaw == 0 else -a)) for at, yaw in insert["places"]]


def run(name, insert, shapes):
    found = []
    for level in range(3):
        around = [(n, Placed(shapes[n], level, at, q)) for n, at, q in [(insert["frame"], (0, 0, 0), 0)] + AROUND]
        own = shapes[name].levels[level][0]
        for text, leaves in poses(insert):
            placed = [moved(own, yaw, at) for at, yaw in leaves]
            trees = [tree(t) for t in placed]
            for i, (t, b) in enumerate(zip(placed, trees)):
                for other, solid in [(n, p.tree) for n, p in around] + [(f"leaf {j}", trees[j]) for j in range(i)]:
                    pairs = b.overlap(solid)
                    if pairs:
                        at = t[pairs[0][0]].mean(0)
                        found.append(f"{name} L{level} {text}: hit, {len(pairs)} pairs of faces with {other} at {tuple(round(float(c), 3) for c in at)}")
                if "slide" in insert and (t[..., 0].min() < -2.0001 or t[..., 0].max() > 2.0001):
                    found.append(f"{name} L{level} {text}: line, x {t[..., 0].min():.4f}..{t[..., 0].max():.4f} leaves the module")
        if level == 0 and "slide" in insert:
            print(f"[einsatz] {name}: open by {insert['slide'][1]:.2f} m it covers x {placed[0][..., 0].min():.3f}..{placed[0][..., 0].max():.3f}, z {placed[0][..., 2].min():.3f}..{placed[0][..., 2].max():.3f}")
    for f in found[:12]:
        print("[einsatz]", f)
    print(f"[einsatz] {name} in {insert['frame']}: {len(found)} open findings")
    return found
