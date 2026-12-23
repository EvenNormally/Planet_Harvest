"""Planet Harvest · geometry audit of a built grid building or beam device: hands it to Tools/Blender/common/mesh_audit.py,
which describes all checks, thresholds and the form of AUDIT_ALLOW.

    blender ... build_gebaeude.py -- g01_werkstatt --no-export --no-bake --audit DIR [--audit-shots]

Read from the module (all optional):

    AUDIT_ALLOW    ((kind, part, other, where, radius, "reason"), ...)                       documented exceptions
    AUDIT_MOVES    (("Kolben0", "slide", (0, 1, 0), -0.32, 0.0), ...)                        parts the game moves by code (PumpRig,
                   LogisticsRig): part, turn | spin | slide | scale | stretch, axis, least, most. Everything declared with
                   r.moving(...) / move(...) is checked without it, together with the other parts of its signal
    AUDIT_GROUPS   (("Tor_L", "Tor_R"),                                                      go through their ranges in step
                    {"name": "Arbeit", "poses": (dict(signals={"working": 1, "progress": 0.5}, seconds=0.4),)},
                    {"name": "Kurbel", "parts": ("Kolben0", "Pleuel0"),
                     "poses": (dict(turns={"Pleuel0": ((1, 0, 0), 12)}, slides={"Kolben0": (0, -0.16, 0)}),)}, ...)
                   "signals" poses the model like the game does for these values of the MOTION TABLE; a pose may also be a
                   function(building) that poses it (e.g. the working pose of the code-driven pump parts)

The collider proxies are left out. The ground is y = 0: what reaches down to it stands.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "common")))

import gebaeude_kit as G  # noqa: E402
import mesh_audit as A  # noqa: E402
from mathutils import Matrix  # noqa: E402

K = G.K
SWEEP = {"Turn": "turn", "Sway": "turn", "Spin": "spin", "Slide": "slide", "Bob": "slide", "Swell": "scale", "Stretch": "stretch"}


def _alive(o):
    try:
        return o is not None and bool(o.name)
    except ReferenceError:
        return False


def glass(mesh):
    """One bool per material slot: does it show what lies behind it?"""
    return [m.name[3:] in K.PALETTE and K.PALETTE[m.name[3:]][1] == K.GLASS for m in mesh.materials]


def sweep(name, m):
    """Motion table row -> (part, kind, axis, least, most)."""
    move, amount = m["move"], m["amount"]
    if move == "Spin":
        lo, hi = 0, 360
    elif move == "Swell":
        lo, hi = 1 - abs(amount), 1 + abs(amount)
    elif move == "Stretch":
        lo, hi = 0.02, 1.0
    elif move in ("Sway", "Bob") or m["signal"] == "swing":
        lo, hi = -abs(amount), abs(amount)
    else:
        lo, hi = sorted((0.0, amount))
    return name, SWEEP[move], tuple(m["axis"]), lo, hi


class Building(A.Subject):
    ground = 0.0

    def __init__(self, b, mod):
        self.b, self.mod = b, mod
        self.name, self.size = b.name, mod.SIZE
        self.allow = tuple(getattr(mod, "AUDIT_ALLOW", ()))
        self.groups = tuple(getattr(mod, "AUDIT_GROUPS", ()))
        self.anchors = {n: tuple(p) for n, p, _ in b.anchors}
        self.parent = {p.name: p.parent.name if p.parent else None for p in b.parts}
        self.moves = [sweep(n, m) for n, m in b.motion.items()] + [tuple(m) for m in getattr(mod, "AUDIT_MOVES", ())]

    def pieces(self):
        return [[A.Piece(p.name, p.obj.data, p.obj.matrix_world.copy(), glass(p.obj.data))
                 for p in level if _alive(p.obj) and not self.b._proxy(p.name)] for level in self.b.levels]

    def line(self, i):
        return G.SRC.line(i)

    def drawn_by(self, i):
        return G.SRC.text(i)

    def pose(self, turns=None, slides=None, scales=None):
        self.b.pose(turns or {})
        for p in self.b.parts:
            p.obj.scale = (1, 1, 1)
        for n, s in (scales or {}).items():
            self.b.obj(n).scale = K.B(s)
        self.b.slide(slides or {})                      # sets every place and updates the scene

    def apply(self, pose):
        if isinstance(pose, str):
            pose = self.mod.POSES[pose]
        if callable(pose):
            pose(self.b)
            G.bpy.context.view_layer.update()
            return pose.__name__
        if "signals" in pose:
            self.b.signals(pose["signals"], pose.get("seconds", 1.0))
            return pose.get("name") or " ".join(f"{k}={v}" for k, v in pose["signals"].items())
        turns = {n: a if isinstance(a, tuple) else (self.b.motion[n]["axis"], a) for n, a in pose.get("turns", {}).items()}
        self.pose(turns, pose.get("slides"), pose.get("scales"))
        return pose.get("name", "pose")

    def along(self, part, value):
        """All parts of one signal move at once: the other ones at the same share of their way, wheels at the same moment."""
        m = self.b.motion.get(part)
        if m is None or m["signal"] == "always" and m["move"] != "Spin" or not m["amount"] or m["move"] in ("Swell", "Sway", "Bob"):
            return []
        spin = m["move"] == "Spin"
        share = (value if m["move"] != "Stretch" else value - 1) / m["amount"]
        out = []
        for n, o in self.b.motion.items():
            if n == part or o["signal"] != m["signal"] or (o["move"] == "Spin") != spin or o["move"] in ("Swell", "Sway", "Bob", "Stretch"):
                continue
            out.append((n, SWEEP[o["move"]], tuple(o["axis"]), o["amount"] * share))
        return out

    def matrix(self, part):
        return self.b.obj(part).matrix_world if part in self.parent else Matrix.Identity(4)

    def shoot(self, path, eye, target, fov):
        folder, file = os.path.split(path)
        made = G.shots(self.b, folder, (("audit", eye, target, fov, None),), (960, 720))[0]
        os.replace(made, path)


def run(b, mod, folder, shots=False):
    return A.run(Building(b, mod), folder, shots)
