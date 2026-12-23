"""Planet Harvest · builds the ruins of the coast planet (headless):

    blender --background --factory-startup --python Tools/Blender/staedte/build_staedte.py -- [Model ...] [options]

    no names          every model of all modules that exist; a module name (hafen, schleuse, hochstadt, wildnis) = its models
    --render          review image per model: out/<Model>.png (left: dug free, right: buried line and reveal played)
    --overview        one image per city: out/_<module>.png
    --no-export       neither FBX nor manifest (contract violations are only printed)
    --draft           fewer samples, smaller images
    --lods            out/<Model>_lods.png: the three LODs side by side
    --backfaces       with --render / --view: visible back faces turn magenta (the game does not draw them)
    --view=ex,ey,ez,tx,ty,tz   free view (eye, target) as out/<Model>_view.png
    --awake           with --view (without --render): the reveal has played, to check its end pose from the front
    --list            only lists the models
"""
import importlib
import os
import sys
import time
import traceback

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import st_kit as K  # noqa: E402
import st_export as X  # noqa: E402
import st_render as R  # noqa: E402

MODULES = ("hafen", "schleuse", "hochstadt", "wildnis")


def build(spec):
    lods = []
    for lod in range(3):
        K.set_lod(lod)
        m = K.Model(spec)
        spec.fn(m)
        lods.append(m)
    K.set_lod(0)
    return lods


def main(argv):
    opts, names = {a for a in argv if a.startswith("--")}, [a for a in argv if not a.startswith("--")]
    failed = {}
    for mod in MODULES:
        if not os.path.exists(os.path.join(HERE, mod + ".py")):
            print("[staedte] module %s.py does not exist yet, skipped" % mod)
            continue
        try:
            importlib.import_module(mod)
        except Exception:
            failed[mod] = traceback.format_exc()
            print("[staedte] module %s.py does not load:\n%s" % (mod, failed[mod]))
    for n in [n for n in names if n not in MODULES and n not in K.REGISTRY]:
        print("[staedte] unknown model %s" % n)
        failed[n] = "unknown"
    specs = [s for s in K.REGISTRY.values() if not names or s.name in names or s.module in names]
    if "--list" in opts:
        for s in specs:
            print("  %-22s %-10s %s x %s x %s" % (s.name, s.module, s.size[0], s.size[1], s.height))
        return failed
    draft, t0 = "--draft" in opts, time.time()
    for spec in specs:
        try:
            K.clear_all()
            info, errors, objs = X.finish(spec, build(spec), export="--no-export" not in opts)
            bpy.ops.wm.save_as_mainfile(filepath=os.path.join(K.OUT, spec.name + ".blend"), compress=True, copy=True)  # copy: overview loads from these files
            if "--backfaces" in opts:
                R.backfaces()
            if "--lods" in opts:
                R.lods(spec, info, objs)
            for o in opts:
                if o.startswith("--view="):
                    v = [float(x) for x in o[7:].split(",")]
                    if "--awake" in opts:
                        R.play_reveal(info, bpy.data.objects.get(spec.name + "_Reveal"))
                    R.close_up(spec, v[:3], v[3:6], draft=draft)
            if "--render" in opts:
                R.review(spec, info, objs, draft)
        except X.ContractError as e:
            failed[spec.name] = str(e)
        except Exception:
            failed[spec.name] = traceback.format_exc()
            print(failed[spec.name], flush=True)
    if "--overview" in opts:
        for mod in sorted({s.module for s in specs}):
            R.overview(mod, [s for s in K.REGISTRY.values() if s.module == mod], draft)
    print("[staedte] %d models in %.0f s, failed: %s" % (len(specs), time.time() - t0, list(failed) or "none"))
    return failed


if __name__ == "__main__":
    bad = main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    if bad:
        sys.exit(1)
