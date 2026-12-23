"""Plays the walking geode like the game does and looks for trouble (Blender, headless):

    blender --background --factory-startup --python Tools/Blender/fahrzeuge/f06_takt.py -- [--only name,name] [--strip DIR]

f06_kristallkrabbe.Rig is PartMotion and WalkerLegs in Python: signals ease in and out, spins run on, delays shift the rows of one name.
1. every state of STATES, settled, over whole gait cycles;
2. SCENES: what a crew really does, one signal after the other, with everything in between: getting on, digging that starts and
   stops, a pulse that charges in 2.5 s and is let go at full or half charge, unloading right after it.
In every frame all pairs of parts are tested. More face pairs than at rest * 1.5 + 2 = collision. The claws may not go below the ground, a
standing claw may not slide. --strip renders pictures of the scenes.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from mathutils import Vector  # noqa: E402

import fahrzeug_kit as V  # noqa: E402
import f06_kristallkrabbe as M  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name, other=None):
    return argv[argv.index(name) + 1] if name in argv else other


FRAMES = 16
GROWS = {("Hinterleib", f"Vorrat{j}") for j in range(6)}     # hold crystals grow out of the skin of the abdomen: always half in it
# scene: (seconds, metres per second, signals); a signal given as (a, b) runs from a to b during the step
R = dict(Ridden=1)
SCENES = {
    "aufsteigen": ((0.6, 0, dict(Parked=1, Load=1)), (1.5, 0, dict(R, Load=1)), (1.2, 5, dict(R, Load=1, Speed=1, Walk=1)), (0.8, 0, dict(Parked=1, Load=1))),
    "graben": ((0.4, 0, R), (2.0, 3, dict(R, Dig=1, Walk=1, Speed=0.6, Load=(0, 0.4))), (0.5, 5, dict(R, Walk=1, Speed=1, Load=0.4)), (0.5, 3, dict(R, Dig=1, Shuffle=1, Strafe=0.6, Speed=0.6, Load=0.5)), (1.0, 0, dict(Parked=1, Load=0.5))),
    "puls_voll": ((0.3, 0, dict(R, Load=0.5)), (2.5, 0, dict(R, Charge=(0, 1), Load=0.5)), (0.6, 0, dict(R, Charge=1, Load=0.5)), (1.6, 0, dict(R, Load=1))),
    "puls_halb": ((0.3, 5, dict(R, Speed=1, Walk=1)), (1.2, 0, dict(R, Charge=(0, 0.48))), (0.5, 0, R), (0.8, 0, dict(R, Charge=(0, 0.3))), (0.5, 3, dict(R, Dig=1, Walk=1, Speed=0.6))),
    "graben_puls": ((1.2, 3, dict(R, Dig=1, Shuffle=-1, Strafe=-0.6, Speed=0.6, Load=1)), (2.5, 0, dict(R, Charge=(0, 1), Load=1)), (0.9, 3, dict(R, Dig=1, Walk=1, Speed=0.6, Load=1))),
    "puls_entladen": ((2.5, 0, dict(R, Charge=(0, 1), Load=1)), (1.6, 0, dict(R, Unload=1, Load=(1, 0))), (0.8, 0, R), (0.8, 0, dict(Parked=1))),
}
STEP = 0.1


def main():
    V.CULL = True
    v = V.Vehicle(M)
    v.bake = False
    v.build_levels(M.build)
    names = [p.name for p in v.parts]
    objs = {p.name: v.obj(p.name) for p in v.parts}
    tips = [(p, next(q for q in v.parts if q.name == owner)) for n, p, owner in v.anchors if n.startswith("Krallenpunkt")]

    def contacts():
        trees, box = {}, {}
        for n, o in objs.items():
            pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
            box[n] = [(min(p[i] for p in pts), max(p[i] for p in pts)) for i in range(3)]
        out = {}
        for i, a in enumerate(names):
            for b in names[i + 1:]:
                if any(box[a][k][0] > box[b][k][1] or box[b][k][0] > box[a][k][1] for k in range(3)):
                    continue
                for n in (a, b):
                    if n not in trees:
                        trees[n] = v.tree(n)
                n = len(trees[a].overlap(trees[b]))
                if n:
                    out[a, b] = n
        return out

    v.pose()
    rest = contacts()
    print("[takt] touching at rest", {f"{a} x {b}": n for (a, b), n in sorted(rest.items())})
    strip, only = option("--strip"), option("--only")
    total = [0]

    class Watch:
        def __init__(self):
            self.hits, self.low, self.slip, self.last = {}, 0.0, 0.0, {}

        def look(self, pose, tag, move=None):
            v.pose(**pose)
            for pair, n in contacts().items():
                if n > rest.get(pair, 0) * 1.5 + 2 and pair not in GROWS:
                    self.hits.setdefault(pair, []).append((tag, n))
            for i, (p, part) in enumerate(tips):
                w = part.obj.matrix_world @ (V.K.B(p) - V.K.B(part.pivot))
                w = Vector((w.x, w.z, w.y))                # Unity: y up
                self.low = min(self.low, w.y)
                if move is not None and i in self.last and w.y < 1e-3 and self.last[i].y < 1e-3:
                    self.slip = max(self.slip, (w - self.last[i] + move).length)
                self.last[i] = w

        def report(self, name):
            total[0] += len(self.hits)
            print(f"[takt] {name}: {len(self.hits)} collisions, lowest claw {self.low:.3f} m, standing claw slides {self.slip * 1000:.1f} mm per frame")
            for (a, b), seen in sorted(self.hits.items(), key=lambda h: -max(n for _, n in h[1])):
                print(f"[takt]    {a} x {b}: {len(seen)}x, {seen[0][0]} .. {seen[-1][0]}, up to {max(n for _, n in seen)} face pairs (rest {rest.get((a, b), 0)})")

    cycle = 1 / M.STEPS
    for state, (signals, speed) in M.STATES.items():
        if only and state not in only.split(","):
            continue
        watch = Watch()
        straight = speed and not signals.get("Pivot") and abs(signals.get("Walk", 0)) + abs(signals.get("Shuffle", 0)) == 1
        for f in range(FRAMES):
            way = cycle * f / FRAMES if speed else 0.0
            move = Vector((signals.get("Shuffle", 0), 0, signals.get("Walk", 0))) * (cycle / FRAMES) if straight and signals.get("Speed", 0) else None
            watch.look(M.play(1.37 * f / FRAMES * 3, way, **signals), f, move)
        watch.report(state)
    for scene, steps in SCENES.items():
        if only and scene not in only.split(","):
            continue
        watch, rig, now, shot = Watch(), M.Rig(), 0.0, 0
        first = {k: x[0] if isinstance(x, tuple) else x for k, x in steps[0][2].items()}
        rig.step(0.0, first, settle=True)
        for seconds, speed, signals in steps:
            n = round(seconds / STEP)
            for f in range(1, n + 1):
                on = {k: x[0] + (x[1] - x[0]) * f / n if isinstance(x, tuple) else x for k, x in signals.items()}
                for _ in range(6):
                    rig.step(STEP / 6, on, speed * STEP / 6)
                now += STEP
                watch.look(rig.pose(), f"{now:.1f}s")
                if strip and round(now / STEP) % 4 == 0:
                    V.shoot(v, os.path.join(strip, f"{scene}_{shot:02d}.png"), target=(0, 1.9, 0.6), yaw=222, pitch=16, distance=15.5, size=(640, 360))
                    shot += 1
        watch.report(scene)
    print("[takt] collisions in all states and scenes:", total[0])


main()
