"""Builds one or more hand tools (Blender 5.x, headless).

    blender --background --factory-startup --python build_tool.py -- t05_doppelrotor [--out DIR] [--no-export] [--force]
            [--audit DIR] [--audit-shots] [--render DIR] [--only tag,tag] [--frame N] [--level N] [--shots] [--lods]
    python3 build_tool.py -- t06_resonanzgabel --out DIR --install

--out DIR     writes DIR/<Name>.fbx, DIR/blend/<Name>.blend and DIR/manifest/<Name>.json instead of the project's files
--install     builds nothing: copies the checked state of the named modules from --out DIR into the project (the FBX over
              Assets/_Game/Art/Models/<CATEGORY>/<Name>.fbx, its .meta stays; manifest and .blend into this folder). Works
              without Blender. Refuses a state that did not pass contract and audit or whose FBX changed since.
--audit DIR   geometry audit (werkzeug_audit.py): DIR/<Name>_audit.txt and .json and a table on the console; --audit-shots adds
              close-ups of the largest findings. Every export is audited (without --audit the report goes to OUT/audit, or
              out/audit next to this file): open findings block it, the exit code is 1.
--render DIR  the module's VIEWS; --only limits them to some tags, --frame picks a frame of the take, --level a level of detail
--shots       with --render: also the module's SHOTS (poses, details)
--lods        with --render: the three levels side by side
--force       exports in spite of contract violations or audit findings (never installable)

Without --out the FBX goes straight into the Unity project (the .meta stays, GUIDs and references are kept), the editable
.blend next to this script (blend/) and the manifest to manifest/<Name>.json (clip ranges, review views and the in-game
motion rig for Editor/ToolModelImport and Player/ToolRig). A tool module provides:

    NAME, CATEGORY        FBX name and folder below Assets/_Game/Art/Models ("" = directly in Models)
    build() -> Tool       geometry, parts and the preview take with its sections
    GAME_MODEL            PlanetHarvest.Art.GameModel value (default NAME)
    VIEWS (optional)      ((tag, yaw, pitch), ...) camera angles matching its three reference images
    PROFILE, HAND, RIG    envelope timing, pose in the hand and part motions for the game (Player/ToolRig.cs);
                          gen_tool_rigs.py turns the manifests into Assets/_Game/Player/ToolRigs.cs

Tools with levels of detail (see KIT_READY.md) also provide OLD_SIZE, SLOTS_MAX, BUDGET and optionally PIVOTS, PARTS, GRIP and
AUDIT_ALLOW, AUDIT_GROUPS (werkzeug_audit.py) and
SHOTS ((tag, dict(yaw, pitch, frame, level, hide, fill, focus)), ...). A module with SLOTS_MAX is held to the contract before it is exported.
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "common")))

import kit_install  # noqa: E402

PROJECT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
MODELS = os.path.join(PROJECT, "Assets", "_Game", "Art", "Models")

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


def run():
    out, render_dir, only = option("--out"), option("--render"), option("--only")
    frame, level, audit_dir = option("--frame"), option("--level"), option("--audit")
    taken = {i + 1 for i, a in enumerate(argv) if a in ("--out", "--render", "--only", "--frame", "--level", "--audit")}
    modules = [a for i, a in enumerate(argv) if not a.startswith("--") and i not in taken]
    out = os.path.abspath(out) if out else None
    if "--install" in argv:
        if not out:
            sys.exit("[werkzeuge] --install needs --out DIR with a finished build")
        errors = [e for e in (kit_install.install("werkzeuge", m, out, os.path.join(HERE, "manifest"), os.path.join(HERE, "blend")) for m in modules) if e]
        if errors:
            sys.exit("\n".join("[werkzeuge] not installed: " + e for e in errors))
        return

    import werkzeug_kit as K
    failed, export = False, "--no-export" not in argv
    for module in modules:
        mod = importlib.import_module(module)
        K.SRC.clear()
        tool = mod.build()
        lo, hi = tool.bounds()
        views = getattr(mod, "VIEWS", None)
        print(f"[werkzeuge] {tool.name}: size {[round(hi[i] - lo[i], 3) for i in range(3)]} "
              f"lo {[round(v, 3) for v in lo]} hi {[round(v, 3) for v in hi]} "
              f"triangles {tool.level_triangles() if tool.leveled else tool.triangles()}")
        problems = []
        if hasattr(mod, "SLOTS_MAX"):
            problems = K.check(tool, mod)
            for lod in (1, 2):
                if tool.leveled and tool.shares[lod] < 1:
                    print(f"[werkzeuge] LOD{lod} was decimated to {tool.shares[lod]:.0%}"
                          + (" (thin out shape() itself, this much costs form)" if tool.shares[lod] < 0.5 else ""))
            for p in problems:
                print("[werkzeuge] CONTRACT", p)
            if not problems:
                print("[werkzeuge] contract ok")
        report = None
        if audit_dir or export:
            import werkzeug_audit
            report = werkzeug_audit.run(tool, mod, audit_dir or os.path.join(out or os.path.join(HERE, "out"), "audit"), shots="--audit-shots" in argv)
        if render_dir:
            wanted = only.split(",") if only else None
            chosen = [v for v in (views or K.VIEWS) if not wanted or v[0] in wanted]
            paths = K.render_views(tool, render_dir, views=chosen, frame=int(frame or 0), level=int(level or 0),
                                   suffix=f"_L{level}" if level else "") if chosen else []
            if "--shots" in argv:
                for tag, shot in getattr(mod, "SHOTS", ()):
                    if not wanted or tag in wanted:
                        paths += K.render_views(tool, render_dir, views=((tag, shot["yaw"], shot["pitch"]),), frame=shot.get("frame", 0),
                                                level=shot.get("level", 0), hide=shot.get("hide", ()),
                                                fill=shot.get("fill", 0.86), focus=shot.get("focus"))
            if "--lods" in argv and tool.leveled:
                first = (views or K.VIEWS)[0]
                tiles = [K.render_views(tool, render_dir, views=(first,), size=(640, 640), level=i, suffix=f"_tile{i}")[0] for i in range(3)]
                paths.append(K.join_images(tiles, os.path.join(render_dir, f"{tool.name}_lods.png")))
            for path in paths:
                print(f"[werkzeuge] render {path}")
            tool.scene.frame_set(0)
        if not export:
            continue
        if problems or report["defects"]:
            failed = True
            stop = "" if "--force" in argv else "not exported: "
            if problems:
                print(f"[werkzeuge] {stop}{len(problems)} contract violations, fix them first")
            if report["defects"]:
                print(f"[werkzeuge] {stop}{report['defects']} open audit findings, fix them or document an exception in AUDIT_ALLOW")
            if stop:
                continue
        vs = views or K.VIEWS
        extra = {"game_model": getattr(mod, "GAME_MODEL", mod.NAME),
                 "view_tags": [v[0] for v in vs], "view_yaw": [v[1] for v in vs], "view_pitch": [v[2] for v in vs],
                 "profile": getattr(mod, "PROFILE", {}), "hand": getattr(mod, "HAND", {}),
                 "rig": getattr(mod, "RIG", [])}
        if hasattr(mod, "SLOTS_MAX"):
            extra.update(module=module)
        base = out or HERE
        fbx = os.path.join(out, mod.NAME + ".fbx") if out else os.path.join(MODELS, mod.CATEGORY, mod.NAME + ".fbx")
        asset = "/".join(["Assets/_Game/Art/Models"] + ([mod.CATEGORY] if mod.CATEGORY else []) + [mod.NAME + ".fbx"])
        manifest = os.path.join(base, "manifest", mod.NAME + ".json")
        tool.export(fbx, os.path.join(base, "blend", mod.NAME + ".blend"), manifest, extra, asset)
        if hasattr(mod, "SLOTS_MAX"):
            kit_install.stamp(manifest, fbx, problems, report)
        print(f"[werkzeuge] exported {fbx}")
    if failed:
        sys.exit(1)


run()
