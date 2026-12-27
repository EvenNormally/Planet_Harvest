"""Stand-in planet for the trailer's orbit shots: refined relief of the baked world and a stylized cloud layer.

    Blender --background --factory-startup --python Tools/Blender/trailer/build_ersatzplanet.py -- \
        --basis Builds/Trailer2/ersatzplanet/basis --out Builds/Trailer2/ersatzplanet/relief \
        [--render DIR [--views a,b]] [--clouds] [--no-relief]

--no-relief keeps the relief already in --out (for new pictures or clouds only). Exit code 1 when a hard constraint fails;
nothing is written then. See KIT_READY.md.
"""
import argparse
import json
import os
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ep_checks as Ck  # noqa: E402
import ep_relief as Rl  # noqa: E402
from ep_grid import Grid  # noqa: E402


def plain(x):
    if isinstance(x, dict):
        return {k: plain(v) for k, v in x.items()}
    if isinstance(x, float):
        return round(x, 5)
    return x


def main():
    ap = argparse.ArgumentParser(prog="build_ersatzplanet")
    ap.add_argument("--basis", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--render")
    ap.add_argument("--views", help="comma-separated beginnings of picture names")
    ap.add_argument("--clouds", action="store_true")
    ap.add_argument("--no-relief", action="store_true")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    t0 = time.time()
    g = Grid(a.basis)
    Rl.log("basis loaded")
    face = lambda f: os.path.join(a.out, "face%d.radius.f32" % f)  # noqa: E731
    if a.no_relief:
        refined = np.stack([np.fromfile(face(f), "<f4").reshape(g.side, g.side) for f in range(6)])
        g.places = Rl.ground_distance(g, [s["position"] for s in g.meta["structures"]] + [s["position"] for s in g.meta["sites"]])
        g.home = Rl.ground_distance(g, [g.meta["spawn"], g.meta["cannon"]])
        info = dict(slope=g.gradient(g.base, 2)[0], broad=g.gradient(g.blur(g.base, 4.5), 3)[0])
    else:
        refined, info = Rl.refine(g)
        checks = Ck.run(g, refined, info)
        seconds = time.time() - t0
        report = dict(world=g.meta["world"], n=g.n, side=g.side, format="face{f}.radius.f32: little-endian float32, index = i * side + j (as basis.json)",
                      sampleSpacing=list(g.step), seconds=seconds, failed=Ck.failed(checks), checks=checks)
        print(json.dumps(plain(report), indent=1), flush=True)
        if report["failed"]:
            print("[ersatzplanet] FAILED, nothing written:", report["failed"], flush=True)
            sys.exit(1)
        os.makedirs(a.out, exist_ok=True)
        for f in range(6):
            refined[f].astype("<f4").tofile(face(f))
        with open(os.path.join(a.out, "relief.json"), "w", encoding="utf-8") as fh:
            json.dump(plain(report), fh, indent=1)
        Rl.log("relief written")
    views = a.views.split(",") if a.views else None
    if a.render:
        import ep_render as Rn
        Rn.pictures(g, refined, info, a.render, views)
    if a.clouds:
        import ep_clouds as Cl
        Cl.build(g, refined, os.path.join(os.path.dirname(os.path.normpath(a.out)), "wolken"), a.render, views)
    Rl.log("done")


if __name__ == "__main__":
    try:
        main()
    except SystemExit:
        raise
    except BaseException:                                # Blender would end with 0
        import traceback
        traceback.print_exc()
        sys.exit(1)
