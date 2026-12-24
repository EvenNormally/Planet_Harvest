"""Planet Harvest · geometry audit of a built vehicle: hands the vehicle to Tools/Blender/common/mesh_audit.py, which
describes all checks, thresholds and the form of AUDIT_ALLOW.

    blender ... build_fahrzeug.py -- f01_hoverbike --no-export --no-bake --audit DIR [--audit-shots]

Read from the vehicle module (all optional):

    AUDIT_ALLOW    ((kind, part, other, where, radius, "reason"), ...)                       documented exceptions
    AUDIT_GROUPS   (("Schere_L", "Scherenfinger_L"),                                         go through their ranges in step
                    {"name": "Greifen", "parts": ("Schere_L",), "poses": ("greifen", dict(turns={"Schere_L": 20}))}, ...)
                   poses = names of POSES, dicts like the ones in POSES or functions(vehicle) that pose it; parts = limits the check to pairs with one of them
    RIDER_CLEAR    True or a dict, see Tools/Blender/common/rider.py
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "common")))

import fahrzeug_kit as V  # noqa: E402
import mesh_audit as A  # noqa: E402

K = V.K


def _alive(o):
    try:
        return o is not None and bool(o.name)
    except ReferenceError:
        return False


def glass(mesh):
    """One bool per material slot: does it show what lies behind it?"""
    return [m.name[3:] in K.PALETTE and K.PALETTE[m.name[3:]][1] == K.GLASS for m in mesh.materials]


class Vehicle(A.Subject):
    def __init__(self, v, mod):
        self.v, self.mod = v, mod
        self.name, self.size = v.name, mod.SIZE
        self.allow = tuple(getattr(mod, "AUDIT_ALLOW", ()))
        self.groups = tuple(getattr(mod, "AUDIT_GROUPS", ()))
        self.rider = getattr(mod, "RIDER_CLEAR", None)
        self.anchors = {n: tuple(p) for n, p, _ in v.anchors}
        self.parent = {p.name: p.parent.name if p.parent else None for p in v.parts}
        self.moves = [(n, m["kind"], m["axis"], m["min"], m["max"]) for n, m in v.motions.items()]

    def pieces(self):
        return [[A.Piece(p.name, p.obj.data, p.obj.matrix_world.copy(), glass(p.obj.data), self.v.stages.get(p.name, 0))
                 for p in level if _alive(p.obj)] for level in self.v.levels]

    def line(self, i):
        return V.SRC.line(i)

    def drawn_by(self, i):
        return V.SRC.text(i)

    def pose(self, turns=None, slides=None, scales=None):
        self.v.pose(turns or {}, slides, scales)

    def apply(self, pose):
        spec = self.mod.POSES[pose] if isinstance(pose, str) else pose
        if callable(spec):
            spec(self.v)
            V.bpy.context.view_layer.update()
            return spec.__name__
        turns = {n: a if isinstance(a, tuple) else (self.v.motions[n]["axis"], a) for n, a in spec.get("turns", {}).items()}
        self.v.pose(turns, spec.get("slides"), spec.get("scales"))
        return pose if isinstance(pose, str) else spec.get("name", "pose")

    def along(self, part, value):
        """A strut with one end on the moving part follows it (Vehicle.aim): its halves count as moved."""
        rides = lambda n: n is not None and (n == part or rides(self.parent.get(n)))
        out = []
        for n, s in self.v.struts.items():
            if rides(s["mover"]) != rides(s["body"]):
                out += [(f"Federbein{n}_{half}", "turn", (1, 0, 0), 0.0) for half in ("Zylinder", "Stange")]
        return out

    def matrix(self, part):
        return self.v.obj(part).matrix_world

    def shoot(self, path, eye, target, fov):
        V.shoot(self.v, path, eye=eye, target=target, fov=fov, size=(960, 720))


def run(v, mod, folder, shots=False):
    if shots:
        v.show_stage(max(list(v.stages.values()) + [0]), 0)
    report = A.run(Vehicle(v, mod), folder, shots)
    v.show_level(0)
    return report
