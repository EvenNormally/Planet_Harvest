"""Planet Harvest · geometry audit of a built hand tool: hands it to Tools/Blender/common/mesh_audit.py, which describes all
checks, thresholds and the form of AUDIT_ALLOW.

    blender ... build_tool.py -- t06_resonanzgabel --no-export --audit DIR [--audit-shots]

Read from the tool module (all optional):

    AUDIT_ALLOW    ((kind, part, other, where, radius, "reason"), ...)           documented exceptions. A shell or crystal that
                   hovers on purpose needs one too: ("float", "Gehaeuse", "*", (0, 0.05, 0.1), 0.03, "hovering back shell")
    AUDIT_GROUPS   (("Zinke_L", "Zinke_R"),                                      go through their ranges in step
                    {"name": "Abbau", "poses": ({"frame": 50}, {"frame": 62})},  frames of the preview take
                    {"name": "offen", "parts": ("Arm_1",), "poses": (dict(turns={"Arm_1": ((1, 0, 0), 30)}),)}, ...)

The motions come from RIG (spin, swing, slide, scale between idle and work, plus the pulse), so what is checked is what the
game does (Player/ToolRig.cs), not the preview take. Effects that grow out of the tool (a wave with idle 0 and work 60) run
into its body on purpose: ("motion", "Wellenimpuls", "*", None, 0, "energy wave, leaves the fork through its field").
Poses do not touch the objects or the take: the places are calculated.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "common")))

import mesh_audit as A  # noqa: E402
import werkzeug_kit as K  # noqa: E402
from mathutils import Matrix, Quaternion, Vector  # noqa: E402


def glass(mesh):
    """One bool per material slot. The game draws PH_glass of the tools opaque, but it is meant to be looked into."""
    return [m.name[3:] in K.PALETTE and K.PALETTE[m.name[3:]][1] == K.GLASS for m in mesh.materials]


def sweeps(rig):
    """RIG channels -> (part, kind, axis, least, most)."""
    out = []
    for c in rig:
        kind = c["kind"].lower()
        if kind == "glow":
            continue
        axis = tuple(c.get("axis") or ((1, 1, 1) if kind == "scale" else (0, 0, 1)))
        if kind == "spin":
            out.append((c["part"], "spin", axis, 0, 360))
            continue
        rest = 1.0 if kind == "scale" else 0.0
        idle = c.get("idle", rest)
        work = c.get("work", idle)
        a, b = abs(c.get("pulse_idle", 0)), abs(c.get("pulse_work", 0))
        lo, hi = min(idle - a, work - b), max(idle + a, work + b)
        if kind == "scale":
            lo = max(0.0, lo)
            kind = "scale" if all(abs(v) > 0.5 for v in axis) else "stretch"
        out.append((c["part"], "turn" if kind == "swing" else kind, axis, min(lo, rest), max(hi, rest)))
    return out


class Hand(A.Subject):
    def __init__(self, tool, mod):
        self.tool, self.mod = tool, mod
        old = getattr(mod, "OLD_SIZE", None)
        lo, hi = tool.bounds()
        self.name, self.size = tool.name, max(old) if old else max(hi[i] - lo[i] for i in range(3))
        self.allow = tuple(getattr(mod, "AUDIT_ALLOW", ()))
        self.groups = tuple(getattr(mod, "AUDIT_GROUPS", ()))
        self.parent = {p.name: p.parent.name if p.parent else None for p in tool.parts}
        self.moves = sweeps(getattr(mod, "RIG", ()))
        tool.scene.frame_set(0)
        K.bpy.context.view_layer.update()
        self.home = {p.name: p.obj.matrix_world.copy() for p in tool.parts}
        self.now = dict(self.home)

    def pieces(self):
        levels = [[(p.name, p.obj) for p in self.tool.parts]]
        if self.tool.leveled:
            levels += [[(o.name[:-len(K.SUFFIX[i])], o) for o in self.tool.level_objects(i)] for i in (1, 2)]
        return [[A.Piece(n, o.data, o.matrix_world.copy(), glass(o.data)) for n, o in level] for level in levels]

    def line(self, i):
        return K.SRC.line(i)

    def drawn_by(self, i):
        return K.SRC.text(i)

    def pose(self, turns=None, slides=None, scales=None):
        """The angles are Unity's (RIG); Blender's mirrored space turns the other way (K.B)."""
        turns, slides, scales = turns or {}, slides or {}, scales or {}
        self.now = {}
        for p in self.tool.parts:                       # parents come first
            up = p.parent.name if p.parent else None
            local = (self.home[up].inverted() @ self.home[p.name]) if up else self.home[p.name]
            m = Matrix.Translation(K.B(slides.get(p.name, (0, 0, 0)))) @ local
            if p.name in turns:
                axis, degrees = turns[p.name]
                m = m @ Quaternion(K.B_axis(axis), math.radians(-degrees)).to_matrix().to_4x4()
            if p.name in scales:
                m = m @ Matrix.Diagonal((*K.B(scales[p.name]), 1.0))
            self.now[p.name] = (self.now[up] @ m) if up else m

    def apply(self, pose):
        if "frame" in pose:
            self.tool.scene.frame_set(pose["frame"])
            K.bpy.context.view_layer.update()
            self.now = {p.name: p.obj.matrix_world.copy() for p in self.tool.parts}
            self.tool.scene.frame_set(0)
            K.bpy.context.view_layer.update()
            return pose.get("name") or f"frame {pose['frame']}"
        self.pose(pose.get("turns"), pose.get("slides"), pose.get("scales"))
        return pose.get("name", "pose")

    def matrix(self, part):
        return self.now[part]

    def shoot(self, path, eye, target, fov):
        """Close-up from `eye` to `target` (Unity space) with the light of the tool pictures."""
        bpy, scene = K.bpy, self.tool.scene
        K.setup_lighting(scene)
        cam = bpy.data.objects.new("AuditCamera", bpy.data.cameras.new("AuditCamera"))
        scene.collection.objects.link(cam)
        cam.location = K.B(eye)
        cam.rotation_euler = (K.B(target) - cam.location).to_track_quat('-Z', 'Y').to_euler()
        cam.data.angle, cam.data.clip_start = math.radians(fov), 0.001
        scene.camera = cam
        scene.render.engine = K.ENGINE
        if K.ENGINE == 'CYCLES':
            scene.cycles.device, scene.cycles.use_denoising, scene.cycles.max_bounces = 'CPU', True, 3
            scene.cycles.samples = int(os.environ.get("PH_RENDER_SAMPLES", "24"))
        scene.render.resolution_x, scene.render.resolution_y = 960, 720
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        bpy.data.objects.remove(cam)


def run(tool, mod, folder, shots=False):
    subject = Hand(tool, mod)
    if shots:
        tool.show_level(0)
    report = A.run(subject, folder, shots)
    tool.scene.frame_set(0)
    return report
