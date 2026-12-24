"""Planet Harvest · builds the ruins of the coast planet (headless):

    blender --background --factory-startup --python Tools/Blender/staedte/build_staedte.py -- [Model ...] [options]

    no names          every model of all modules that exist; a module name (hafen, schleuse, hochstadt, wildnis) = its models
    --render          review image per model: out/<Model>.png (left: dug free, right: buried line and reveal played)
    --overview        one image per city: out/_<module>.png
    --no-export       neither FBX nor manifest (contract violations are only printed)
    --audit=DIR       geometry audit of every model (Tools/Blender/common/mesh_audit.py): DIR/<Model>_audit.txt and .json; open
                      findings block the export of the model unless it is listed in AUDIT_OPEN below. Exceptions: AUDIT_ALLOW in
                      the city module, see common/README.md. After every export: python3 manifest_frozen.py
    --draft           fewer samples, smaller images
    --lods            out/<Model>_lods.png: the three LODs side by side
    --backfaces       with --render / --view: visible back faces turn magenta (the game does not draw them)
    --view=ex,ey,ez,tx,ty,tz   free view (eye, target) as out/<Model>_view.png
    --awake           with --view (without --render): the reveal has played, to check its end pose from the front
    --list            only lists the models
"""
import importlib
import math
import os
import re
import sys
import time
import traceback

import bmesh
import bpy
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import st_kit as K  # noqa: E402
import st_export as X  # noqa: E402
import st_render as R  # noqa: E402

LOOSE = {"growth": re.compile(r"\b(roots|vines|_leaf|moss_pad|_tongue|broad_plant|limb|clump)/"), "rubble": re.compile(r"\b(rubble|sand_drift)/")}
# organic shapes, for every model: where they lie on something or grow through each other there is no plane that could flicker
ALLOW = (
    ("graze", "*:growth", "*", None, 0, "roots, leaves and moss creep over the masonry and through each other at flat angles, as drawn"),
    ("near", "*:growth", "*:growth", None, 0, "strands and leaves of one plant grow into each other"),
    ("graze", "*:rubble", "*", None, 0, "fallen blocks and drifts of sediment lie slightly sunk in the floor and in each other"),
)
MODULES = ("hafen", "schleuse", "hochstadt", "wildnis", "meeresgrund_a", "meeresgrund_b")
# Models with findings left from the clean-up of 23.12.2026: the audit reports them, but does not stop their export. Take a name
# out as soon as the model is clean; every model that is not listed here is blocked by a finding. After the second pass only
# Lock_Portal is left (LOD1, one `near` between a root strand and a water line).
AUDIT_OPEN = {
    "Lock_Portal",
}


def audit_gate(folder):
    """gate for st_export.finish: audits the finished meshes of a model and the way of its moving part."""
    import fbx_audit
    import mesh_audit

    class Ruin(fbx_audit.File):
        """Finding = kit line and the line of the city module that called it; the reveal is swept through its whole range."""

        def __init__(self, spec, objects, allow):
            super().__init__(spec.name, objects, allow, "coast", 0.0)
            self.turned = Matrix.Identity(4)
            self.part = spec.name + "_Reveal"
            for o in objects:
                if o.name == self.part and spec.reveal:
                    self.pivot = Matrix.Translation(o.location)
                    kind = "slide" if spec.reveal[0] == "rise" else "turn"
                    self.moves = [(self.part, kind, (0, 1, 0), 0, spec.reveal[1] * f) for f in (1.0, .875, .75, .625, .5, .375, .25, .125)]

        def pieces(self):
            """Growth and rubble become pieces of their own ("Model:growth", "Model:rubble"): exceptions can name them."""
            out = []
            for made in super().pieces():
                out.append([])
                for piece in made:
                    kinds = {}
                    for f in piece.mesh.attributes["src"].data:
                        if f.value not in kinds:
                            kinds[f.value] = next((k for k, w in LOOSE.items() if w.search(K.SOURCES.text(f.value))), "")
                    src = [d.value for d in piece.mesh.attributes["src"].data]
                    for kind in sorted({kinds[s] for s in src}):
                        out[-1].append(self.only(piece, [kinds[s] == kind for s in src], kind) if len(set(kinds.values())) > 1 else piece)
            return out

        @staticmethod
        def only(piece, keep, kind):
            bm = bmesh.new()
            bm.from_mesh(piece.mesh)
            bmesh.ops.delete(bm, geom=[f for f, k in zip(bm.faces[:], keep) if not k], context='FACES')
            mesh = bpy.data.meshes.new("audit")
            for m in piece.mesh.materials:
                mesh.materials.append(m)
            bm.to_mesh(mesh)
            bm.free()
            return mesh_audit.Piece(piece.name + (":" + kind if kind else ""), mesh, piece.matrix, piece.glass, piece.stage, piece.decal)

        def line(self, i):
            return K.SOURCES.line(i)

        def drawn_by(self, i):
            return K.SOURCES.text(i)

        def pose(self, turns=None, slides=None, scales=None):
            self.turned = Matrix.Identity(4)
            if turns and self.part in turns:        # Quaternion.AngleAxis(degrees, up) in Unity = the same angle, other way round, in Blender
                self.turned = self.pivot @ Matrix.Rotation(-math.radians(turns[self.part][1]), 4, 'Z') @ self.pivot.inverted()
            if slides and self.part in slides:
                self.turned = Matrix.Translation(K.B(slides[self.part]))

        def matrix(self, part):
            return self.turned if part == self.part else Matrix.Identity(4)

    def gate(spec, objs):
        entries = getattr(sys.modules[spec.module], "AUDIT_ALLOW", ())       # one list per city: take those of this model
        mine = [e for e in entries if not isinstance(e, (tuple, list)) or len(e) < 3 or str(e[1]).startswith((spec.name, "*"))]
        mine += ALLOW
        shown = [o for o in objs if len(o.data.polygons) and not fbx_audit.SKIP.search(o.name) and "ph_collider" not in o]
        report = mesh_audit.run(Ruin(spec, shown, mine), folder)
        if report["defects"] and spec.name in AUDIT_OPEN:
            print("[staedte]   AUDIT %s: %d open audit findings (known, does not stop the export)" % (spec.name, report["defects"]), flush=True)
            return []
        return ["%d open audit findings" % report["defects"]] if report["defects"] else []
    return gate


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
    gate = next((audit_gate(os.path.abspath(o[8:])) for o in opts if o.startswith("--audit=")), None)
    for spec in specs:
        try:
            K.clear_all()
            K.SOURCES.clear()
            info, errors, objs = X.finish(spec, build(spec), export="--no-export" not in opts, gate=gate)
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
