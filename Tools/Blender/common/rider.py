"""Planet Harvest · room for the rider: a seated (kneeling, standing) miner at the seat anchor that no body may enter.

A vehicle module asks for the check with

    RIDER_CLEAR = True                                       # sits on the anchor "Sitzpunkt"
    RIDER_CLEAR = {"at": "Sitzpunkt",                        # anchor name or (x, y, z), Unity metres
                   "pose": "sit",                            # sit | kneel (the game's clip "Ride") | stand
                   "figure": "Yellow",                       # row of charaktere/char_specs.SPECS; Yellow is the broadest
                   "lean": 10,                               # degrees the upper body leans forward
                   "hands": {"R": (x, y, z), "L": ...},      # what they hold; default: anchors Hand_L / Hand_R, else in the lap
                   "feet": {"R": (x, y, z), "L": ...},       # ankles; default: 0.10 m above the anchors Fuss_L / Fuss_R
                   "joints": RIDER,                          # or the joints of the preview dummy instead of all of the above
                   "poses": ("offen", "gegen"),              # further poses of POSES in which the room must stay free
                   "slack": 0.02,                            # metres a surface may press into the suit
                   "pack": True,                             # with the backpack
                   "ignore": ("Lenker*",)}                   # parts that are not checked

The figure is made of capsules INSIDE the limbs of the character (the thigh is an oval, the capsule takes its narrow half),
so a finding is always a real overlap. Hands and boots hold and stand on something and are therefore left out.
Numbers: joints and proportions come from char_specs.joints() / SPECS, radii are read off its build_* functions.
"""
import fnmatch
import math
import os
import sys

from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
V = Vector
GRIP = 0.12                     # wrist to the middle of the fist


def _specs():
    folder = os.path.normpath(os.path.join(HERE, "..", "charaktere"))
    if folder not in sys.path:
        sys.path.append(folder)
    import char_specs
    return char_specs


def _bend(a, target, l1, l2, pole):
    """Middle joint and reachable end of a two-bone limb from `a` towards `target`, bent towards `pole`."""
    d = target - a
    reach = min(max(d.length, abs(l1 - l2) + 1e-3), (l1 + l2) * 0.999)
    d = d.normalized() if d.length > 1e-6 else V((0, -1, 0))
    along = (l1 * l1 - l2 * l2 + reach * reach) / (2 * reach)
    side = pole - d * pole.dot(d)
    side = side.normalized() if side.length > 1e-6 else d.orthogonal().normalized()
    return a + d * along + side * math.sqrt(max(0.0, l1 * l1 - along * along)), a + d * reach


def _joints(spec, anchors, P, J):
    """{name: Vector} of the posed figure and the matrix that carries the upper body."""
    at = spec.get("at", "Sitzpunkt")
    seat = V(anchors[at]) if isinstance(at, str) else V(at)
    pose = spec.get("pose", "sit")
    hip_y = J["Hips"][0].y
    legs = {s: [(J["UpperLeg_" + s][0] - V((0, hip_y, 0))), (J["UpperLeg_" + s][1] - J["UpperLeg_" + s][0]).length,
                (J["LowerLeg_" + s][1] - J["LowerLeg_" + s][0]).length] for s in "LR"}
    # sit: the bottom rests on the anchor; kneel: the game puts the feet 0.2 m below the anchor, clip "Ride" has the hips
    # 0.5 m above them (VehicleBay / HeavyVehicleDriver.PlaceRider, char_anims.ride)
    hip = seat + V((0, {"sit": 0.10 * max(1.0, P["L"]), "kneel": 0.30, "stand": hip_y}[pose], 0))
    lean = math.radians(spec.get("lean", {"sit": 10, "kneel": 11, "stand": 0}[pose]))
    body = Matrix.Translation(hip) @ Matrix.Rotation(lean, 4, 'X') @ Matrix.Translation(-V((0, hip_y, 0)))
    out = {"hip": hip}
    for s, sign in (("L", -1), ("R", 1)):
        root, thigh, shin = legs[s]
        a = hip + root
        foot = (spec.get("feet") or {}).get(s)
        if foot is None and "Fuss_" + s in anchors and pose == "sit":
            foot = V(anchors["Fuss_" + s]) + V((0, 0.10, 0))
        if foot is None:
            foot = {"sit": hip + V((sign * 0.20 * P["W"], -0.36, 0.26)), "kneel": hip + V((sign * 0.18 * P["W"], -0.32, -0.28)),
                    "stand": seat + V((sign * 0.178 * P["W"], 0.17, -0.022))}[pose]
        knee, ankle = _bend(a, V(foot), thigh, shin, V((sign * 0.35, 0.6, 1.0)) if pose != "kneel" else V((0, -0.4, 1)))
        shoulder, elbow, wrist = body @ J["UpperArm_" + s][0], J["UpperArm_" + s][1], J["LowerArm_" + s][1]
        l1, l2 = (elbow - J["UpperArm_" + s][0]).length, (wrist - elbow).length
        hand = (spec.get("hands") or {}).get(s)
        if hand is None:
            hand = anchors.get("Hand_" + s)
        if hand is None:
            hand = hip + V((sign * 0.20 * P["W"], 0.16, 0.26)) if pose != "stand" else body @ wrist
        else:
            hand = V(hand) + (shoulder - V(hand)).normalized() * GRIP       # the wrist stays behind what the hand holds
        elbow, wrist = _bend(shoulder, V(hand), l1, l2, V((sign * 0.8, -1.0, -0.2)))
        out.update({"thigh_" + s: a, "knee_" + s: knee, "ankle_" + s: ankle, "shoulder_" + s: shoulder, "elbow_" + s: elbow, "wrist_" + s: wrist})
    return out, body


def figure(spec, anchors):
    """[(limb, a, b, radius at a, radius at b)] in Unity space."""
    C = _specs()
    P = C.SPECS[spec.get("figure", "Yellow")]
    J = C.joints(P)
    W, D, L, PW = P["W"], P["D"], P["L"], P["PW"]
    if spec.get("joints"):
        r = {k: V(v) for k, v in spec["joints"].items()}
        j = {"hip": r["hip"]}
        for s, sign in (("L", -1), ("R", 1)):
            for ours, theirs in (("thigh", "thigh"), ("knee", "knee"), ("ankle", "ankle"), ("shoulder", "shoulder"), ("elbow", "elbow"), ("wrist", "hand")):
                j[f"{ours}_{s}"] = V((r[theirs].x * sign, r[theirs].y, r[theirs].z))
        for s in "LR":
            j["wrist_" + s] += (j["elbow_" + s] - j["wrist_" + s]).normalized() * GRIP
        up = (r["chest"] - r["hip"]).normalized()
        body = Matrix.Translation(r["hip"]) @ Matrix.Rotation(math.atan2(up.z, up.y), 4, 'X') @ Matrix.Translation(-V((0, J["Hips"][0].y, 0)))
    else:
        j, body = _joints(spec, anchors, P, J)

    def up(x, y, z):
        return body @ V((x, y, z))
    helmet, (hw, hh, _) = C.helmet_frame(P)
    chest = 0.15 * D
    out = [("Becken", j["hip"] - V((0.10 * W, 0, 0)), j["hip"] + V((0.10 * W, 0, 0)), 0.10, 0.10),
           ("Helm", up(-0.02, helmet.y, helmet.z), up(0.02, helmet.y, helmet.z), min(hw, hh), min(hw, hh))]
    for s, sign in (("L", -1), ("R", 1)):
        x = sign * (0.21 * W - chest)
        out += [("Rumpf", up(x, 0.98, 0.03), up(x, 1.29, 0.03), chest * 0.95, chest),
                ("Oberschenkel_" + s, j["thigh_" + s], j["knee_" + s], 0.10 * L, 0.084 * L),
                ("Unterschenkel_" + s, j["knee_" + s], j["ankle_" + s], 0.084 * L, 0.07 * L),
                ("Oberarm_" + s, j["shoulder_" + s], j["elbow_" + s], 0.09 * L, 0.066 * L),
                ("Unterarm_" + s, j["elbow_" + s], j["wrist_" + s], 0.066 * L, 0.058 * L)]
        if spec.get("pack", True):
            x = sign * (0.231 * PW - 0.13)
            out.append(("Rucksack", up(x, 1.06, -0.132 * D - 0.15), up(x, 1.41, -0.132 * D - 0.15), 0.13, 0.13))
    return out


def _inside(tree, p, eps):
    """Ray parity in three directions against one closed body."""
    for d in (V((0.41, 0.83, 0.37)), V((-0.79, 0.23, 0.57)), V((0.31, -0.52, -0.79))):
        o, n, d = p, 0, d.normalized()
        for _ in range(64):
            loc = tree.ray_cast(o, d)[0]
            if loc is None:
                break
            n += 1
            o = loc + d * eps
        if n % 2 == 0:
            return False
    return True


def check(s, posed, allow):
    """(rows, number allowed, declaration errors). Works on the Subject and the posed parts of mesh_audit."""
    spec = dict(s.rider) if isinstance(s.rider, dict) else {}
    try:
        limbs = figure(spec, s.anchors)
    except KeyError as e:
        return [], 0, [f"RIDER_CLEAR: {e} is no anchor, figure or joint of this model"]
    slack = spec.get("slack", 0.02)
    lv, worst, passed = posed.lv, {}, 0
    ignored = [n for n in posed.names if any(fnmatch.fnmatchcase(n, p) for p in spec.get("ignore", ()))]
    samples = []
    for limb, a, b, ra, rb in limbs:
        n = max(2, int(math.ceil((b - a).length / 0.012)) + 1)
        # B() is its own inverse for the kit mapping, so to_unity also leads back
        samples.append((limb, [(s.to_unity(a.lerp(b, i / (n - 1))), ra + (rb - ra) * i / (n - 1)) for i in range(n)]))

    def note(pose, limb, part, depth, place):
        nonlocal passed
        at = s.to_unity(place)
        if allow.covers("rider", part, limb, at):
            passed += 1
            return
        key = (limb, part)
        if key not in worst or depth > worst[key]["depth_mm"] / 1000:
            worst[key] = {"pose": pose, "limb": limb, "part": part, "depth_mm": round(depth * 1000, 1), "at": [round(c, 3) for c in at]}

    for pose in (None,) + tuple(spec.get("poses", ())):
        s.pose()
        label = "rest" if pose is None else s.apply(pose) or str(pose)
        for name in posed.names:
            if name in ignored:
                continue
            tree, lo, hi = lv.part_tree(name) if pose is None else posed.tree(name)
            for limb, points in samples:
                deep = None
                for p, r in points:
                    if any(p[k] + r < lo[k] or p[k] - r > hi[k] for k in range(3)):
                        continue
                    loc, _, _, dist = tree.find_nearest(p, r)
                    if loc is not None and r - dist > slack and (deep is None or r - dist > deep[0]):
                        deep = (r - dist, loc)
                if deep:
                    note(label, limb, name, *deep)
    s.pose()
    # a limb can also lie completely inside a closed body without coming near its surface
    bodies = {}
    for i, b in enumerate(lv.body):
        if b not in lv.open_bodies and lv.part[i] not in ignored:
            bodies.setdefault(b, []).append(i)
    for ts in bodies.values():
        lo = [min(lv.points[k][c] for i in ts for k in lv.tris[i]) for c in range(3)]
        hi = [max(lv.points[k][c] for i in ts for k in lv.tris[i]) for c in range(3)]
        tree = None
        for limb, points in samples:
            p, r = points[len(points) // 2]
            if any(p[k] < lo[k] or p[k] > hi[k] for k in range(3)):
                continue
            tree = tree or BVHTree.FromPolygons(lv.points, [lv.tris[i] for i in ts], all_triangles=True, epsilon=0.0)
            if _inside(tree, p, lv.eps):
                note("rest", limb, lv.part[ts[0]], r, p)
    return sorted(worst.values(), key=lambda r: -r["depth_mm"]), passed, []
