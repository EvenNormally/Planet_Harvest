"""Planet Harvest · Küstenplanet: shared kit of the vanished coastal civilisation (01.12.2026).

Used by models_coast_harbor.py, models_coast_locks.py and models_coast_hightown.py so that all three cities share
the same stone profile, chamfered gate openings, three carved water-level lines and the same material set.

Conventions (in addition to ph_lib):
  * Unity space: metres, +Y up, +Z forward (seaward / lakeward side of a module), +X right.
  * Pivot = the walkable standing surface of the module at y = 0 (quay top, chamber floor, terrace floor, ...).
    Modules that join others have their joints on a 2-m grid; the joint positions are listed in the description.
  * Player (RadialPlayer): capsule 2.2 m tall, 0.3 m radius, walks 4 m/s, jumps ~1.5 m, steps <= 0.3 m without a ramp.
    -> doors/gates >= 2.8 m clear height and >= 1.6 m clear width, walkways >= 1.6 m, stair risers 0.25 m,
       treads >= 0.4 m, railings ~1.0 m.
  * Collision: every walkable or blocking surface gets a simple proxy in a group whose name starts with "COL_"
    (boxes, ramps over stairs). The Unity importer turns COL_* meshes into MeshColliders and hides their renderers;
    render meshes get no collider. Stairs must have a COL_ ramp so the player glides over them.
  * Optional LOD: a group named "<Part>_LOD1" is used for distant views (not required).
"""
import json
import math
import os
import sys
import time
import traceback

import ph_lib
import ph_kit2 as kit

# Shared material set: violet-grey stone, weathered bronze, few coloured accents.
COAST_PALETTE = {
    "coast_stone": (0.60, 0.53, 0.68),        # violet-grey basalt masonry (main)
    "coast_stone_light": (0.72, 0.65, 0.79),  # worn top faces, steps
    "coast_stone_dark": (0.42, 0.37, 0.50),   # recesses, joints, inner gate profile
    "coast_stone_deep": (0.28, 0.24, 0.36),   # dark interior of openings
    "bronze": (0.90, 0.69, 0.30),             # weathered bronze (rings, caps, gates)
    "bronze_dark": (0.64, 0.44, 0.16),
    "verdigris": (0.33, 0.74, 0.64),          # green patina accent (copper veins, ring patina)
    "moss": (0.68, 0.80, 0.22),               # moss on ledges
    "sediment": (0.85, 0.47, 0.18),           # orange dry sediment
    "sediment_dark": (0.62, 0.32, 0.14),
    "hull_wood": (0.55, 0.38, 0.26),
    "tile_red": (0.80, 0.40, 0.30),           # accent: roof tiles of the high town
    "glow_cyan": (0.30, 0.90, 1.00),          # rare lamp accents (already in ph_lib)
}
ph_lib.PALETTE.update(COAST_PALETTE)

STONE, STONE_L, STONE_D, STONE_DEEP = "coast_stone", "coast_stone_light", "coast_stone_dark", "coast_stone_deep"
BRONZE, BRONZE_D, PATINA = "bronze", "bronze_dark", "verdigris"


def chamfered_outline(width, height, chamfer):
    """Gate opening outline (x, y) with chamfered upper corners: the octagon-like profile of all three cities."""
    w, h, c = width / 2, height, chamfer
    return [(-w, 0), (w, 0), (w, h - c), (w - c, h), (-w + c, h), (-w, h - c)]


def gate_frame(g, pos, width, height, depth, chamfer=None, frame=0.7, steps=2, color=STONE, inner=STONE_D, rot=(0, 0, 0)):
    """Chamfered gate (opening faces +Z/-Z, centred on pos at its floor). Built as stepped rings of individually
    chiselled voussoirs (ph_kit2.outline_stones); the opening itself stays free. Clear opening = width x height."""
    chamfer = chamfer if chamfer is not None else min(width, height) * 0.28
    m = ph_lib.trs(pos, rot)
    for s in range(steps + 1):
        grow = s * frame / max(steps, 1)
        w, h, c = width + 2 * grow, height + grow, chamfer + grow * 0.7
        d = depth - s * depth * 0.18
        col = inner if s == 0 else color
        t = 0.32 if s == 0 else frame / max(steps, 1)
        outline = kit.chamfer_outline(w + t, h + t / 2, c + t * 0.3)
        kit.outline_stones(g, m, outline, t, d, col, length=0.85, seed=s * 13 + int(width * 7), chip=0.06)
    return g


def wave_lines(g, pos, width, rot=(0, 0, 0), color=STONE_D, count=3, amplitude=0.12, spacing=0.38, waves=3, depth=0.08):
    """The three carved water-level lines: wavy grooves (as slightly sunken dark tubes) on a wall facing +Z."""
    m = ph_lib.trs(pos, rot)
    for row in range(count):
        y = row * spacing
        pts = []
        steps = waves * 8
        for i in range(steps + 1):
            t = i / steps
            x = -width / 2 + t * width
            pts.append(tuple(m @ ph_lib.Vector((x, y + math.sin(t * waves * 2 * math.pi) * amplitude, depth * 0.2))))
        g.tube(pts, depth, color, sides=6)
    return g


def _alt(color):
    return {STONE: STONE_L, STONE_D: STONE, STONE_L: STONE, STONE_DEEP: STONE_D}.get(color)


def block_wall(g, pos, size, color=STONE, joint=STONE_D, course=0.9, block=1.6, rot=(0, 0, 0), seed=0):
    """Ashlar wall: a solid core (joint colour, visible in the joints) faced with individually chiselled, slightly
    protruding stones in staggered courses on the +Z face."""
    m = ph_lib.trs(pos, rot)
    w, h, d = size
    g.add(ph_lib.geo_box(), m @ ph_lib.trs((0, h / 2, 0), (0, 0, 0), (w, h, d)), joint, 0.05)
    kit.ashlar(g, m @ ph_lib.trs((0, 0, d / 2), (0, 0, 0)), -w / 2, w / 2, 0, h, color, alt=_alt(color), course=course,
               block=block, depth=0.3, protrude=0.08, seed=seed + 1)
    return g


def stairs(g, start, rise, run, width, color=STONE_L, rot=(0, 0, 0), riser=0.25):
    """Straight stair from start (bottom front edge, centre) going up along +Z by `rise` over `run`. Every step is a
    filled core with one to three chiselled tread slabs on top, the front edge worn round."""
    import random as _random
    n = max(1, int(round(rise / riser)))
    m = ph_lib.trs(start, rot)
    tread = run / n
    rnd = _random.Random(int(rise * 100 + run * 10 + width))
    for i in range(n):
        h = (i + 1) * rise / n
        slab = min(0.24, h * 0.9)
        if h - slab > 0.02:
            g.add(ph_lib.geo_box(), m @ ph_lib.trs((0, (h - slab) / 2, i * tread + tread / 2), (0, 0, 0),
                                                   (width - 0.06, h - slab, tread)), STONE_D if color != STONE_D else STONE_DEEP, 0.02)
        k = max(1, int(round(width / 1.5)))
        cuts = sorted(rnd.uniform(0.25, 0.75) * width / k + j * width / k for j in range(1, k)) if k > 1 else []
        edges = [-width / 2] + [c - width / 2 for c in cuts] + [width / 2]
        for a, b in zip(edges, edges[1:]):
            wear = {(-1, 1, -1): rnd.uniform(0.03, 0.08), (1, 1, -1): rnd.uniform(0.03, 0.08)}
            kit.stone(g, ((a + b) / 2, h - slab / 2, i * tread + tread / 2 + 0.02), (b - a - 0.04, slab, tread + 0.06),
                      color, rot=(0, rnd.uniform(-0.6, 0.6), 0), chip=0.05, seed=i * 31 + int(a * 13), wear=wear, matrix=m)
    return g


def ramp_collider(model, name, start, rise, run, width, rot=(0, 0, 0), thickness=0.4):
    """COL_ ramp over a stair (same parameters as stairs())."""
    g = model.group("COL_" + name)
    length = math.hypot(rise, run)
    angle = math.degrees(math.atan2(rise, run))
    centre = (0, rise / 2 - thickness / 2 * math.cos(math.radians(angle)), run / 2 + thickness / 2 * math.sin(math.radians(angle)))
    m = ph_lib.trs(start, rot)
    g.add(ph_lib.geo_box(), m @ ph_lib.trs(centre, (-angle, 0, 0), (width, thickness, length)), "dark", 0)
    return g


def box_collider(model, name, pos, size, rot=(0, 0, 0)):
    g = model.group("COL_" + name)
    g.add(ph_lib.geo_box(), ph_lib.trs(pos, rot, size), "dark", 0)
    return g


def build(category, module_name):
    """Builds every model of one module and writes FBX/Blend/Preview plus manifest_<category>.json (never the shared
    manifest.json, so several builders can run in parallel). Usage inside Blender:
        blender --background --factory-startup --python build_coast.py -- <category> <module> [ModelName ...]"""
    import importlib
    ph_lib.REGISTRY.clear()
    importlib.import_module(module_name)
    only = set(sys.argv[sys.argv.index("--") + 3:]) if "--" in sys.argv else set()
    path = os.path.join(ph_lib.ROOT, "manifest_%s.json" % category)
    manifest = json.load(open(path, encoding="utf-8")) if os.path.exists(path) else {}
    report = {"ok": [], "failed": {}}
    t0 = time.time()
    for fname, cat, fn in ph_lib.REGISTRY:
        if cat != category or (only and fname not in only):
            continue
        try:
            m = fn()
            m.export()
            lo, hi = m.bounds()
            manifest[m.name] = {
                "category": cat, "description": m.description,
                "fbx": "FBX/%s/%s.fbx" % (cat, m.name), "blend": "Blend/%s/%s.blend" % (cat, m.name),
                "preview": "Previews/%s.png" % m.name,
                "parts": [gr.name for gr in m.groups],
                "follows": {}, "clips": [], "clip_frames": {},
                "anchors": getattr(m, "anchors", {}),
                "bounds_unity_min": [round(-hi.x, 3), round(lo.z, 3), round(-hi.y, 3)],
                "bounds_unity_max": [round(-lo.x, 3), round(hi.z, 3), round(-lo.y, 3)],
            }
            report["ok"].append(m.name)
        except Exception:
            report["failed"][fname] = traceback.format_exc()[-2000:]
    with open(path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=1, ensure_ascii=False)
    report["seconds"] = round(time.time() - t0, 1)
    print("COAST_BUILD_REPORT " + json.dumps(report, indent=1))
    return report
