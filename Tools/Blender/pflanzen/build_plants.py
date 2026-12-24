"""Planet Harvest · builds plant species.

    /Applications/Blender.app/Contents/MacOS/Blender --background --factory-startup \
        --python Tools/Blender/pflanzen/build_plants.py -- <species...|all> [--render] [--compare] [--no-export]
        [--forest] [--backfaces] [--quick]

Species live in baeume.py and unterwuchs.py (dict SPECIES). --render writes out/<species>.png (one row per LOD, six variants each, 1.8 m
figure), --compare adds the reference pictures, --forest renders all species with a .blend in out/ mixed on a hill
(works without species names), --backfaces paints visible back faces magenta, --quick uses fewer samples.
"""
import importlib
import os
import sys
import time
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

import p_kit as K  # noqa: E402
import p_export as E  # noqa: E402
import p_render as R  # noqa: E402

MODULES = ("baeume", "unterwuchs", "meeresgrund_klein", "meeresgrund_gross")


def catalogue():
    out = {}
    for m in MODULES:
        if os.path.exists(os.path.join(HERE, m + ".py")):
            try:
                out.update(importlib.import_module(m).SPECIES)
            except Exception:                                  # one broken module must not stop the other
                traceback.print_exc()
        else:
            print("[pflanzen] %s.py does not exist yet" % m)
    return out


def build(species, spec):
    """All 18 meshes of a species."""
    K.clear()
    objs, plants = [], []
    for lod in range(3):
        for v in range(1, K.VARIANTS + 1):
            p = K.Plant(species, v, lod, spec["heights"][v - 1], spec.get("size") == "small")
            spec["build"](p)
            objs.append(p.finish())
            plants.append(p)
    return objs, plants


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    flags = {a for a in args if a.startswith("--")}
    names = [a for a in args if not a.startswith("--")]
    known = catalogue()
    if names == ["all"]:
        names = list(known)
    failed = []
    for n in names:
        if n not in known:
            print("[pflanzen] unknown species %s; known: %s" % (n, ", ".join(known)))
            failed.append(n)
            continue
        t = time.time()
        objs, plants = build(n, known[n])
        if not E.save(n, known[n], objs, plants, "--no-export" not in flags):
            failed.append(n)
        print("[pflanzen] %s built in %.1f s" % (n, time.time() - t))
        if flags & {"--render", "--compare"}:
            R.sheet(n, objs, "--compare" in flags, "--backfaces" in flags, "--quick" in flags)
    if "--forest" in flags:
        R.forest(list(known), "--quick" in flags)
    if failed:
        print("[pflanzen] FAILED: " + ", ".join(failed))
        sys.exit(1)


main()
