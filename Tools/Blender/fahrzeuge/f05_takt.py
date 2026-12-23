"""Plays the drift collector like the game does and looks for trouble (Blender, headless):

    blender --background --factory-startup --python Tools/Blender/fahrzeuge/f05_takt.py -- [--only state,state] [--frames N]
            [--count] [--strip DIR --states state,state]

For every state of f05_driftcollector.STATES it steps through ten seconds of f05_driftcollector.play (= Art/PartMotion.cs with settled
signals), counts touching face pairs between parts and compares them with the rest pose (more than rest * 1.5 + 2 = collision).
Between the states it also runs the way from parked to every state in quarters. --count lists the triangles per family of parts,
--strip renders six pictures per state.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from mathutils import Vector  # noqa: E402

import fahrzeug_kit as V  # noqa: E402
import f05_driftcollector as M  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


def count(v):
    table = {}
    for level, parts in enumerate(v.levels):
        for p in parts:
            try:
                n = sum(len(f.vertices) - 2 for f in p.obj.data.polygons)
            except ReferenceError:
                continue
            table.setdefault(p.name.rstrip("0123456789").removesuffix("_L").removesuffix("_R"), [0, 0, 0])[level] += n
    for name, row in sorted(table.items(), key=lambda kv: -kv[1][0]):
        print(f"[takt] {name:18s} {row[0]:7d} {row[1]:7d} {row[2]:6d}")


def main():
    v = V.Vehicle(M)
    v.bake = False
    v.build_levels(M.build)
    if "--count" in argv:
        count(v)
        return
    strip = option("--strip")
    if strip:
        for state in option("--states", "sammeln").split(","):
            for f in range(6):
                v.pose(**M.play(0.35 * f, **M.STATES[state]))
                v.show_stage(4)
                V.shoot(v, os.path.join(strip, f"{state}_{f}.png"), target=M.MID, yaw=214, pitch=18, distance=6.2, size=(640, 360))
        return
    names = [p.name for p in v.parts if len(p.obj.data.polygons)]
    parts = {p.name: p for p in v.parts}
    near = {n: [Vector(c) for c in parts[n].obj.bound_box] for n in names}

    def contacts():
        box, tree, out = {}, {}, {}
        for n in names:
            pts = [parts[n].obj.matrix_world @ c for c in near[n]]
            box[n] = [(min(p[i] for p in pts), max(p[i] for p in pts)) for i in range(3)]
        for i, a in enumerate(names):
            for b in names[i + 1:]:
                if any(box[a][k][0] > box[b][k][1] or box[b][k][0] > box[a][k][1] for k in range(3)):
                    continue
                for n in (a, b):
                    if n not in tree:
                        tree[n] = v.tree(n)
                n = len(tree[a].overlap(tree[b]))
                if n:
                    out[a, b] = n
        return out

    v.pose()
    rest = contacts()
    print("[takt] touching at rest", {f"{a} x {b}": n for (a, b), n in sorted(rest.items())})
    only, frames = option("--only"), int(option("--frames", "14"))
    total = 0
    parked = M.STATES["geparkt"]
    for state, signals in M.STATES.items():
        if only and state not in only.split(","):
            continue
        hits = {}
        steps = [(10.0 * f / frames, signals) for f in range(frames)]
        for q in (0.25, 0.5, 0.75):                       # on the way there every signal stands somewhere in between
            steps += [(0.7 + q, {k: parked.get(k, 0) * (1 - q) + signals.get(k, 0) * q for k in {**parked, **signals}})]
        for f, (time, on) in enumerate(steps):
            v.pose(**M.play(time, **on))
            for pair, n in contacts().items():
                if n > rest.get(pair, 0) * 1.5 + 2:
                    hits.setdefault(pair, []).append((round(time, 2) if f < frames else f"way {time - 0.7:.2f}", n))
        low = min((p.obj.matrix_world @ Vector(c)).z for p in v.parts for c in near.get(p.name, ()))
        total += len(hits)
        print(f"[takt] {state}: {len(hits)} collisions, lowest box corner {low:.3f} m")
        for (a, b), seen in sorted(hits.items(), key=lambda h: -max(n for _, n in h[1])):
            print(f"[takt]    {a} x {b}: at {[t for t, _ in seen][:6]}, up to {max(n for _, n in seen)} face pairs (rest {rest.get((a, b), 0)})")
    print("[takt] collisions in all states:", total)


main()
