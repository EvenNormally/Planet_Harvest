"""Planet Harvest · Orbital cannon: hands the built scene to Tools/Blender/common/mesh_audit.py (checks, thresholds and the
form of the exceptions are described there). k_build.py runs it before the FBX files go to Unity. The model still has known
findings (k_audit_known.json: number per level and class); more than that stops the build, fewer should be recorded:
`k_build.py -- build export known`.

All three levels of detail in the rest pose, then the parts the game moves (SpaceElevatorRig, LoaderArm, TeleportPad): recoil
of the barrel, brakes and pinions on the shaft, fire lever, light rings and lamp of the teleporter, contents of the containers. The carriage with its arm and the
containers is checked by k_check.clearance in all its poses."""
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "common")))
import k_kit as K  # noqa: E402
import k_layout as Lo  # noqa: E402
import k_pose as Ps  # noqa: E402
import k_shaft_pose as Sp  # noqa: E402
import mesh_audit as A  # noqa: E402

SIZE = 14.0                     # players stand right next to it: the height of 115 m is no measure for a gap
LAMPS = "SE_Beacons_Barrel"     # the lamps of SE_Beacons on the barrel, see split_beacons
KNOWN = os.path.join(HERE, "k_audit_known.json")
FLASH = "translucent light of the jump: TeleportPad swells it for a moment, crossing the frame is the effect"
SHELL = "translucent shell without wall thickness, its rims are set into the solid collars of the container"
AUDIT_ALLOW = (
    ("open", "SE_Teleporter_Ring", "*", None, 0, "translucent light rings without thickness, additive material seen from both sides"),
    ("float", "SE_Teleporter_Ring", "*", None, 0, "light rings and light blocks hover above the pad on purpose"),
    ("motion", "SE_Teleporter_Ring", "SE_Teleporter", None, 0, FLASH),
    ("motion", "SE_Teleporter_Ring", "SE_Teleporter_Balcony", None, 0, FLASH),
    ("motion", "SE_Teleporter_Lamp", "SE_Teleporter", None, 0, "glowing lamp seated in its socket, the light pulse swells it a little"),
    ("group", "SE_Tower_Base", "SE_Tower_Segment_01", None, 0, "the shot drives the barrel into the hollow breech, that is the recoil"),
    ("graze", "SE_Bridge_Ramp", "SE_Bridge_Straight", None, 0, "railing and girder of the pitched ramp reach into the module before it and close the hinge"),
    ("graze", "SE_BridgeB_Ramp", "SE_BridgeB_Straight", None, 0, "railing and girder of the pitched ramp reach into the module before it and close the hinge"),
    ("open", "SE_Shaft_Segment", "*", (0, -6.1, 0), 2.72, "open foot of the one modelled segment: the game stacks the next segment under it, the last one ends in the heart; here the lid of SE_Shaft_Foot closes it"),
    ("open", "SE_Capsule_StasisRing_Glass", "*", None, 0, SHELL),
    ("open", "SE_Capsule_CoreField_Glass", "*", None, 0, SHELL),
    ("open", "SE_Capsule_PrismBox_Glass", "*", None, 0, SHELL),
    ("open", "SE_Capsule_HeavyDuty_Glass", "*", None, 0, SHELL),
    ("open", "SE_Capsule_GlowPrism_Glass", "*", None, 0, SHELL),
)


def split_beacons(o):
    """[(name, object)] of the beacons as the game moves them: one mesh, but SpaceElevatorRig lets the lamps above the foot of
    the barrel ride with its recoil. The copies live only as long as the audit (drop)."""
    out = []
    for name, up in ((o.name.split("_LOD")[0], False), (LAMPS, True)):
        c = o.copy()
        c.data = o.data.copy()
        c.name = "audit_" + name
        bpy.context.scene.collection.objects.link(c)
        bm = bmesh.new()
        bm.from_mesh(c.data)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if (K.U(o.matrix_world @ v.co).y > Lo.BASE_TOP) != up], context='VERTS')
        bm.to_mesh(c.data)
        bm.free()
        out.append((name, c))
    bpy.context.view_layer.update()
    return out


class Cannon(A.Subject):
    size, ground = SIZE, None
    to_unity = staticmethod(A.from_coast)

    def __init__(self, name, roots, allow=AUDIT_ALLOW, only=None):
        self.name, self.allow = name, tuple(allow)
        self.levels = []
        for lod, root in enumerate(roots):
            tail = "_LOD%d" % lod if lod else ""
            self.levels.append([(o.name.replace(tail, "") if lod else o.name, o) for o in sorted(root.children, key=lambda o: o.name)
                                if o.type == 'MESH' and not o.get("ph_collider") and (only is None or only in o.name)])
        self.copies = []
        for level in self.levels:
            for k, (n, o) in enumerate(level):
                if n == "SE_Beacons":
                    level[k:k + 1] = halves = split_beacons(o)
                    self.copies += [c for _, c in halves]
                    break
        self.objects = dict(self.levels[0])
        self.parent = {n: o.get("ph_follows") for n, o in self.objects.items()}
        self.rest = {n: o.matrix_world.copy() for n, o in self.objects.items()}
        self.now = dict(self.rest)
        # the shot, as SpaceElevatorRig.Animate drives it: segments and muzzle sink RecoilTravel into the breech, the rails (their
        # children, ph_follows) and the lamps on the barrel with them, the rods give way by RodShare of it. What stands on deck and
        # breech stays: buyer hatch and water riser with their pipes, ring rail, switch, carriage
        barrel = [n for n in self.objects if n.startswith("SE_Tower_Segment_") or n in ("SE_Tower_Crown", LAMPS)]
        rods = {n: o["ph_length"] for n, o in self.objects.items() if n.startswith("SE_Recoil_")}
        # settled while the breech locks (FiringSequence.SettleShare), on its way back, and at the end of the slam
        poses = tuple(dict(name="%d %%" % (share * 100), slides={n: (0, -Lo.RECOIL * share, 0) for n in barrel}, turns={},
                           scales={n: (1.0, 1 - min(0.4, Lo.RECOIL * share * 1.5 / length), 1.0) for n, length in rods.items()}) for share in (0.1, 0.5, 1.0))
        self.groups = ({"name": "recoil", "parts": (*barrel, *rods), "poses": poses},) if barrel and only is None else ()
        # the ride down the shaft over one pitch of the rack (after that the picture repeats): brakes open, pinions rolling; the
        # platform stays and the shaft rises instead, see k_shaft_pose. Its top stays inside the solid hub over this way
        gear = (Sp.SEGMENT, *Sp.PINIONS, *Sp.CLAMPS)
        if all(n in self.objects for n in gear) and only is None:
            q = {n: K.U(self.rest[n].translation) for n in gear}
            way = {n: tuple(Sp.radial(q[n]) * self.objects[n]["ph_travel_max"]) for n in Sp.CLAMPS}
            ride = tuple(dict(name="%d cm" % round(s * 100), slides={Sp.SEGMENT: (0, s, 0), **way}, scales={},
                              turns={n: (tuple(Sp.UP.cross(Sp.radial(q[n]))), -math.degrees(s / self.objects[n]["ph_length"])) for n in Sp.PINIONS})
                         for s in (0.0, 0.07, 0.13, 0.2, 0.27, 0.33))
            self.groups += ({"name": "climb", "parts": gear, "poses": ride},)
        self.moves = tuple(m for m in self._moves() if m[0] in self.objects)

    def _moves(self):
        lever = tuple(K.polar(1, self.objects["SE_FireConsole"]["ph_slot_angle"] + 90)) if "SE_FireConsole" in self.objects else (1, 0, 0)
        for n in self.objects:
            if n.startswith("SE_Recoil_"):
                yield n, "stretch", (0, 1, 0), 0.6, 1.0
            elif n in Sp.CLAMPS:
                yield n, "slide", tuple(Sp.radial(K.U(self.objects[n].matrix_world.translation))), 0, self.objects[n]["ph_travel_max"]
            elif n.startswith("SE_Capsule_") and n.endswith("_Fill"):
                yield n, "stretch", (0, 1, 0), 0.02, 1.0
        yield "SE_FireLever", "turn", lever, 0, 50
        yield "SE_Teleporter_Ring", "spin", (0, 1, 0), 0, 360
        yield "SE_Teleporter_Ring", "scale", (1, 1, 1), 1.0, 1.25
        yield "SE_Teleporter_Lamp", "scale", (1, 1, 1), 0.7, 1.3

    def pieces(self):
        return [[A.Piece(n, o.data, o.matrix_world.copy(), [m.name.startswith("SE_Field") for m in o.data.materials]) for n, o in level]
                for level in self.levels]

    def drop(self):
        for c in self.copies:
            bpy.data.meshes.remove(c.data)

    def line(self, i):
        return K.SRC.get(i, "?")

    def drawn_by(self, i):
        return "-"

    def pose(self, turns=None, slides=None, scales=None):
        own = {}
        for n in {*(turns or {}), *(slides or {}), *(scales or {})}:
            q = K.U(self.rest[n].translation)
            m = Matrix.Translation(q)
            if slides and n in slides:
                m = Matrix.Translation(Vector(slides[n])) @ m
            if turns and n in turns:
                axis, a = turns[n]
                m = m @ Matrix.Rotation(-a * 3.141592653589793 / 180, 4, Vector(axis))
            if scales and n in scales:
                m = m @ Matrix.Diagonal((*scales[n], 1.0))
            own[n] = m @ Matrix.Translation(-q)

        def world(n):
            up = self.parent.get(n)
            m = world(up) if up in self.objects else Matrix.Identity(4)
            return m @ own[n] if n in own else m
        self.now = {n: Ps.blender(world(n)) @ self.rest[n] for n in self.objects} if own else dict(self.rest)

    def matrix(self, part):
        return self.now[part]


def run(folder, roots, only=None, name=K.UNITY_NAME):
    cannon = Cannon(name, roots, only=only)
    try:
        return A.run(cannon, folder)
    finally:
        cannon.drop()


def counts(report):
    rows = {"LOD%d" % r["level"]: {k: r[k] for k in ("hygiene",) + tuple(A.KINDS)} for r in report["levels"]}
    rows["LOD0"]["motion"] = len(report["motion"]) + len(report["wrong"])
    rows["LOD0"]["recoil"] = len(report.get("groups", ()))
    return rows


def worse(report, record=False):
    """Number of classes with more findings than recorded; hygiene must be 0 at all times."""
    now = counts(report)
    if record:
        with open(KNOWN, "w", encoding="utf-8") as f:
            json.dump(now, f, indent=1)
            f.write("\n")
    with open(KNOWN, encoding="utf-8") as f:
        known = json.load(f)
    bad = [(lod, k, n, known[lod].get(k, 0)) for lod, row in now.items() for k, n in row.items() if n > known[lod].get(k, 0) or (k == "hygiene" and n)]
    for row in bad:
        print("[audit] WORSE %s %s: %d findings, known are %d" % row)
    print("[audit] open findings %d, known %d" % (sum(sum(r.values()) for r in now.values()), sum(sum(r.values()) for r in known.values())), flush=True)
    return len(bad)
