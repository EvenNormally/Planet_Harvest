"""Plays the crystal crab like the game does and looks for trouble (Blender, headless):

    blender --background --factory-startup --python Tools/Blender/fahrzeuge/f06_takt.py -- [--strip DIR] [--only state,state]

For every state below it steps through whole cycles (f06_kristallkrabbe.play = PartMotion + WalkerLegs), counts touching face
pairs between parts that do not belong together and compares them with the rest pose (more than rest * 1.5 + 2 = collision).
Claws below the ground and standing claws that slide are reported too. --strip renders six pictures per state.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from mathutils import Vector  # noqa: E402

import fahrzeug_kit as V  # noqa: E402
import f06_kristallkrabbe as M  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name):
    return argv[argv.index(name) + 1] if name in argv else None


STATES = {                                                # signals, metres per second
    "leerlauf": (dict(Ridden=1), 0), "geparkt": (dict(Parked=1), 0), "gehen": (dict(Ridden=1, Speed=1, Walk=1), 5),
    "rueckwaerts": (dict(Ridden=1, Speed=1, Walk=-1), 5), "seitwaerts": (dict(Ridden=1, Speed=1, Shuffle=1, Strafe=1), 5),
    "drehen": (dict(Ridden=1, Pivot=1, Steer=0.6), 2.5), "kurve": (dict(Ridden=1, Speed=1, Walk=0.7, Pivot=-0.3, Steer=-0.8), 5),
    "sprint": (dict(Ridden=1, Speed=1, Boost=1, Walk=1), 7), "bremsen": (dict(Ridden=1, Speed=0.5, Brake=1, Walk=1), 3),
    "graben": (dict(Ridden=1, Dig=1, Speed=0.6, Walk=1, Load=0.5), 3), "graben_seitwaerts": (dict(Ridden=1, Dig=1, Speed=0.6, Shuffle=-1, Strafe=-0.6, Load=1), 3),
    "laden": (dict(Ridden=1, Charge=1), 0), "laden_voll": (dict(Ridden=1, Charge=1, Load=1), 0), "halb_geladen": (dict(Ridden=1, Charge=0.5, Load=0.5), 0),
    "entladen": (dict(Ridden=1, Unload=1, Load=1), 0), "geparkt_voll": (dict(Parked=1, Load=1), 0),
}
FRAMES = 12


def main():
    V.CULL = True
    v = V.Vehicle(M)
    v.bake = False
    v.build_levels(M.build)
    names = [p.name for p in v.parts]
    parent = {p.name: p.parent.name if p.parent else None for p in v.parts}

    def related(a, b):
        return parent[a] == b or parent[b] == a

    boxes = {p.name: p.obj for p in v.parts}

    def contacts():
        trees = {n: v.tree(n) for n in names}
        bounds = {}
        for n, o in boxes.items():
            pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
            bounds[n] = [(min(p[i] for p in pts), max(p[i] for p in pts)) for i in range(3)]
        out = {}
        for i, a in enumerate(names):
            for b in names[i + 1:]:
                if related(a, b) or any(bounds[a][k][0] > bounds[b][k][1] or bounds[b][k][0] > bounds[a][k][1] for k in range(3)):
                    continue
                n = len(trees[a].overlap(trees[b]))
                if n:
                    out[a, b] = n
        return out

    v.pose()
    rest = contacts()
    print("[takt] touching at rest", {f"{a} x {b}": n for (a, b), n in sorted(rest.items())})
    tips = {n: (p, parent_name) for n, p, parent_name in v.anchors if n.startswith("Krallenpunkt")}
    only, strip = option("--only"), option("--strip")
    total = 0
    for state, (signals, speed) in STATES.items():
        if only and state not in only.split(","):
            continue
        hits, low, slip, last = {}, 0.0, 0.0, None
        cycle = 4 * M.STROKE
        for f in range(FRAMES):
            way = cycle * f / FRAMES if speed else 0.0
            time = way / speed if speed else 3.0 * f / FRAMES
            v.pose(**M.play(time * (1 if speed == 0 else 2.7), way, **signals))
            for pair, n in contacts().items():
                if n > rest.get(pair, 0) * 1.5 + 2:
                    hits.setdefault(pair, []).append((f, n))
            for name, (p, owner) in tips.items():
                part = next(q for q in v.parts if q.name == owner)
                w = part.obj.matrix_world @ (V.K.B(p) - V.K.B(part.pivot))
                low = min(low, w.z)
            if strip and f % 2 == 0:
                v.show_stage(3)
                V.shoot(v, os.path.join(strip, f"{state}_{f // 2}.png"), target=(0, 1.9, 0.2), yaw=212, pitch=14, distance=15.0, size=(640, 360))
        total += len(hits)
        print(f"[takt] {state}: {len(hits)} collisions, lowest claw {low:.3f} m")
        for (a, b), seen in sorted(hits.items(), key=lambda h: -max(n for _, n in h[1])):
            print(f"[takt]    {a} x {b}: frames {[f for f, _ in seen]}, up to {max(n for _, n in seen)} face pairs (rest {rest.get((a, b), 0)})")
    print("[takt] collisions in all states:", total)


main()
