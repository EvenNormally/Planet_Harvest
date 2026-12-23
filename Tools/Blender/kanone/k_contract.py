"""Planet Harvest · Orbital cannon: compares the fresh measure.json with the recorded contract (k_contract.json).

    python3 Tools/Blender/kanone/k_contract.py            compares, exit code 1 on any difference
    python3 Tools/Blender/kanone/k_contract.py --record   records out/measure.json as the new contract

The game reads names, pivots, sizes, props and the arm from the model (SpaceElevatorRig) and tests pin them, so a clean-up of the
mesh may change triangle counts and nothing else. Record a new contract only for an intended change of the measures.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
FRESH = os.path.join(HERE, "out", "measure.json")
CONTRACT = os.path.join(HERE, "k_contract.json")


def strip(x):
    """The measures without the triangle counts."""
    if isinstance(x, dict):
        return {k: strip(v) for k, v in x.items() if k not in ("triangles", "tris")}
    return [strip(v) for v in x] if isinstance(x, list) else x


def differences(a, b, at=""):
    if isinstance(a, dict) and isinstance(b, dict):
        return [d for k in sorted({*a, *b}) for d in (differences(a[k], b[k], at + "/" + k) if k in a and k in b
                else ["%s/%s only in the %s" % (at, k, "contract" if k in a else "fresh model")])]
    if isinstance(a, list) and isinstance(b, list) and len(a) == len(b):
        return [d for i, (x, y) in enumerate(zip(a, b)) for d in differences(x, y, "%s[%d]" % (at, i))]
    return [] if a == b else ["%s %s -> %s" % (at, a, b)]


def load(path):
    with open(path, encoding="utf-8") as f:
        return strip(json.load(f))


def main():
    found = differences(load(CONTRACT), load(FRESH))
    for d in found:
        print("[contract]", d)
    print("[contract] differences to the recorded measures %d" % len(found), flush=True)
    return len(found)


if __name__ == "__main__":
    if "--record" in sys.argv:
        with open(CONTRACT, "w", encoding="utf-8") as f:
            json.dump(load(FRESH), f, indent=1, ensure_ascii=False)
            f.write("\n")
        print("[contract] recorded")
    else:
        sys.exit(1 if main() else 0)
