#!/usr/bin/env python3
"""Planet Harvest · guards the frozen manifests of the coast models (plain Python, no Blender):

    python3 Tools/Blender/staedte/manifest_frozen.py [Model ...] [--dir DIR] [--ref HEAD]

The coast planet is baked from these measurements (manifest -> Planets/StructureSpecs.cs -> world). Any change means a new
bake, a new world id and rejected save games. Every field of manifest/<Model>.json is therefore compared with the committed
file; only the triangle counts ("tris", "extra_tris") and fields that are derived from the mesh file (hash, time) may differ.
Without names every committed manifest is checked. --dir compares the manifests of another folder (trial builds).
Exit code 1 on any other difference, a missing file or a model that is not committed."""
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
FREE = {"tris", "extra_tris", "vertices", "sha256", "sha1", "md5", "hash", "fbx_sha256", "built", "time", "timestamp"}


def committed(ref, name=None):
    """Text of one committed manifest, or the names of all of them."""
    if name is None:
        out = subprocess.run(["git", "ls-tree", "--name-only", ref, "manifest/"], cwd=HERE, capture_output=True, text=True, check=True).stdout
        return [os.path.basename(p)[:-5] for p in out.split() if p.endswith(".json")]
    run = subprocess.run(["git", "show", "%s:./manifest/%s.json" % (ref, name)], cwd=HERE, capture_output=True, text=True, encoding="utf-8")
    return run.stdout if run.returncode == 0 else None


def differences(old, new, path=""):
    """[(path, old value, new value)], strict: 3 and 3.0, a missing key and another order in a list are differences."""
    if isinstance(old, dict) and isinstance(new, dict):
        out = []
        for k in list(old) + [k for k in new if k not in old]:
            if not path and k in FREE:
                continue
            here = path + "." + k if path else k
            if k not in new or k not in old:
                out.append((here, old.get(k, "(missing)"), new.get(k, "(missing)")))
            else:
                out += differences(old[k], new[k], here)
        return out
    if isinstance(old, list) and isinstance(new, list) and len(old) == len(new):
        return [d for i, (a, b) in enumerate(zip(old, new)) for d in differences(a, b, "%s[%d]" % (path, i))]
    return [] if type(old) is type(new) and old == new else [(path, old, new)]


def main(argv):
    folder, ref, names = os.path.join(HERE, "manifest"), "HEAD", []
    it = iter(argv)
    for a in it:
        if a == "--dir":
            folder = next(it)
        elif a == "--ref":
            ref = next(it)
        else:
            names.append(a)
    bad = 0
    for name in names or committed(ref):
        text, path = committed(ref, name), os.path.join(folder, name + ".json")
        if text is None or not os.path.isfile(path):
            print("MISSING %s: %s" % (name, "not committed" if text is None else path))
            bad += 1
            continue
        with open(path, encoding="utf-8") as f:
            old, new = json.loads(text), json.load(f)
        found = differences(old, new)
        bad += bool(found)
        print("%s %-22s LOD %s -> %s" % ("CHANGED" if found else "frozen ", name, old.get("tris"), new.get("tris")))
        for where, a, b in found:
            print("        %s: %s -> %s" % (where, json.dumps(a), json.dumps(b)))
    print("%d models, %d differ from %s" % (len(names or committed(ref)), bad, ref))
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
