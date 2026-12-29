"""Planet Harvest · Orbital cannon: assembly, LODs, colliders, surface bake, export, measure dump, .blend.

    blender --background --factory-startup --python Tools/Blender/kanone/k_build.py -- build export [unity]

  build   builds LOD0..LOD2 and bakes occlusion, classes and wear masks
  export  writes Tools/Blender/kanone/out/OrbitalCannon_v1{.fbx,_LOD1.fbx,_LOD2.fbx,.blend} and measure.json,
          then runs the checks (k_contract: measures unchanged, k_check, k_audit: mesh audit); a finding ends with exit code 1
  known   records the present number of findings of the mesh audit as the known one (after a clean-up)
  unity   copies the three FBX files to Assets/_Game/Art/Models/Base/ (Unity writes the .meta files on import);
          refuses files that did not pass the checks
"""
import hashlib
import json
import math
import os
import shutil
import sys
import time

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import k_kit as K  # noqa: E402
import k_layout as Lo  # noqa: E402
import k_barrel as Br  # noqa: E402
import k_rail as Ra  # noqa: E402
import k_arm as Ar  # noqa: E402
import k_capsule as Ca  # noqa: E402
import k_containers as Co  # noqa: E402
import k_pose as Ps  # noqa: E402
import k_deck as Dk  # noqa: E402
import k_shaft as Sh  # noqa: E402
import k_teleporter as Tp  # noqa: E402

NAME = K.UNITY_NAME
ROOT = "PH_SpaceElevator"      # root name kept: the importer and the rig know it
STAMP = os.path.join(K.OUT, "checked.json")
COLL_KEYS = {
    "PLAT": "PH_Cannon_Platform", "TOWER": "PH_Cannon_Barrel", "RAIL": "PH_Cannon_Rail", "CABIN": "PH_Cannon_Carriage",
    "ARM": "PH_Cannon_Arm", "CAPS": "PH_Cannon_Loading", "SUP": "PH_Cannon_Supports", "BRIDGE": "PH_Cannon_Bridges",
    "PORT": "PH_Cannon_Ports", "DOCK": "PH_Cannon_Intake", "DETAIL": "PH_Cannon_Details", "TELE": "PH_Cannon_Teleporter",
    "COL": "PH_Cannon_Colliders",
}
polar = K.polar


def build_colliders(m):
    """Collider set of the elevator (same names) around the new breech, plus carriage, ring rail, cradles, console, buyer."""
    D = Lo.DECK
    m.col_cyl("COL_Platform_Deck", (0, D - 1.2, 0), Lo.PR, 2.4, 32)
    # railing: the arcs of Dk.build_railing in chords of at most 7.5 deg (3.7 cm sag), out to the faces of the end posts
    number = 0
    for a0, a1 in Dk.arcs_without(Lo.rail_gap, Lo.RAIL_R):
        count = math.ceil((a1 - a0) / 7.5)
        for k in range(count):
            p, q = (polar(Lo.RAIL_R, a0 + (a1 - a0) * j / count, D) for j in (k, k + 1))
            m.col_rail("COL_Railing_%02d" % number, p, q, 1.2, 0.1 if k == 0 else 0.025, 0.1 if k == count - 1 else 0.025)
            number += 1
    # breech: front casting with the charge desk (0 deg) and the round body
    h, mid = Lo.BASE_TOP - D, (D + Lo.BASE_TOP) / 2
    m.col_box("COL_Tower_Base_0", (0, mid, 5.45), (5.9, h, 2.6))
    m.col_cyl("COL_Tower_Base_1", (0, mid, 0), 6.1, h, 20)
    m.col_box("COL_Tower_Base_2", (0, mid, -5.3), (2.4, h, 1.9))
    m.col_cyl("COL_Tower_Shaft", (0, (Lo.BASE_TOP + Lo.MUZZLE_Y) / 2, 0), 5.3, Lo.MUZZLE_Y - Lo.BASE_TOP, 12)
    for i, a in enumerate(Br.FEET):
        m.col_box("COL_Tower_Foot_%02d" % (i + 1), tuple(polar(7.0, a, D + 1.0)), (0.8, 2.0, 1.9), rot=(0, a, 0))
    # carriage (name kept from the cabin floor: follows SE_Cabin)
    m.col_box("COL_Cabin_Floor", tuple(Lo.plane(8.1, 10.65)), (2.0, 3.8, 2.6), rot=(0, Lo.RAIL_A, 0), props={"ph_follows": "SE_Cabin"})
    # box girder of the ring rail (roof over the deck around the breech)
    ry0, ry1 = Lo.GIRDER_Y0 - 0.05, Lo.CRANE_Y
    for i in range(16):
        a = 22.5 * i
        m.col_box("COL_Ring_Rail_%02d" % (i + 1), tuple(polar(6.9, a, (ry0 + ry1) / 2)), (2 * Lo.GEAR_R * math.tan(math.radians(11.25)), ry1 - ry0, 1.36), rot=(0, a, 0))
    for i in range(len(Lo.SLOT_ANGLES)):
        c = Lo.bay_point(i)
        m.col_cyl("COL_Bay_%02d" % (i + 1), (c.x, D + 0.2, c.z), 1.5, 0.4, 16, {"ph_follows": "SE_Bay_%02d" % (i + 1)})
    c = Ca.console_matrix() @ Vector((0, 0.62, 0.02))
    m.col_box("COL_FireConsole", tuple(c), (2.0, 1.3, 1.05), rot=(0, Lo.CONSOLE_A, 0), props={"ph_follows": "SE_FireConsole"})
    m.col_box("COL_Buyer", tuple(polar(6.1, Lo.BUYER_A, Lo.BUYER_Y)), (2.2, 2.2, 1.3), rot=(0, Lo.BUYER_A, 0), props={"ph_follows": "SE_Buyer"})
    ang = math.degrees(math.atan2(3.0, 10.0))
    for prefix, o in (("SE_Bridge", 0.0), ("SE_BridgeB", 180.0)):
        tag = "" if o == 0 else "B"
        R = Matrix.Rotation(math.radians(o), 4, 'Y')

        def at(p):
            return tuple(R @ Vector(p))
        PR = Lo.PR
        m.col_box("COL_Bridge%s_Connector" % tag, at((0, D - 0.3, PR - 0.2 + 2.0)), (6.4, 0.6, 4.0), rot=(0, o, 0),
                  props={"ph_follows": prefix + "_Connector"})
        m.col_box("COL_Bridge%s_Straight" % tag, at((0, D - 0.3, PR + 3.8 + 4.0)), (6.4, 0.6, 8.0), rot=(0, o, 0),
                  props={"ph_follows": prefix + "_Straight"})
        m.col_box("COL_Bridge%s_Ramp" % tag, at((0, D - 1.5 - 0.3, PR + 11.8 + 5.0)), (6.4, 0.6, math.hypot(10, 3)),
                  rot=(ang, o, 0), props={"ph_follows": prefix + "_Ramp"})
        # railings of the three modules as k_deck._deck draws them, each on its own module; the one of the ramp falls with it
        for s in (-1, 1):
            hand = "L" if s < 0 else "R"
            for kind, name, drop in (("connector", "Connector_Rail", 0.0), ("straight", "Rail", 0.0), ("ramp", "Ramp_Rail", Lo.RAMP_DROP)):
                z0, z1 = Lo.BRIDGE_STARTS[kind], Lo.BRIDGE_STARTS[kind] + Lo.BRIDGE_LEN[kind]
                m.col_rail("COL_Bridge%s_%s_%s" % (tag, name, hand), at((3.0 * s, D, z0)), at((3.0 * s, D - drop, z1)), 1.135,
                           props={"ph_follows": prefix + "_" + kind.capitalize()})
            m.col_box("COL_Bridge%s_Post_%s" % (tag, hand), at((3.22 * s, D + 0.945, PR - 0.08)), (0.26, 1.89, 0.26), rot=(0, o, 0),
                      props={"ph_follows": prefix + "_Connector"})
    slots, intake = Lo.all_slots()
    m.col_box("COL_ResourceHopper", tuple(polar(Lo.RING_C, intake, D + 1.8)), (3.0, 3.6, 3.0), rot=(0, intake, 0))
    for i, a in enumerate(slots):
        m.col_box("COL_Port_%02d" % (i + 1), tuple(polar(Lo.PORT_R, a, Lo.PORT_Y + 0.4)), (1.8, 2.6, 1.0), rot=(0, a, 0),
                  props={"ph_follows": "SE_Port_%02d" % (i + 1), "ph_port": i + 1})
    m.col_box("COL_WaterPort", tuple(polar(Lo.PORT_R, Lo.WATER_PORT_ANGLE, Lo.PORT_Y + 0.4)), (1.8, 2.6, 1.0),
              rot=(0, Lo.WATER_PORT_ANGLE, 0), props={"ph_follows": "SE_WaterPort"})
    m.col_box("COL_WaterRiser", tuple(polar(6.62, Lo.WATER_RISER_ANGLE, mid)), (0.5, h, 0.5), rot=(0, Lo.WATER_RISER_ANGLE, 0))
    m.col_cyl("COL_CoreAnchor_Keepout", (0, (Lo.UNDER + Lo.ANCHOR_TIP) / 2, 0), Lo.KEEP_R, Lo.UNDER - Lo.ANCHOR_TIP, 16,
              {"ph_keepout": True, "ph_note": "region around the shaft that the sinking slab clears; its ground is minable"})
    Tp.build_colliders(m)


def build(lod, scene):
    K.set_lod(lod)
    master = K.get_coll(ROOT if lod == 0 else "PH_Cannon_LOD%d" % lod, scene.collection)
    colls = {k: K.get_coll(v, master) for k, v in COLL_KEYS.items()} if lod == 0 else {k: master for k in COLL_KEYS}
    root = bpy.data.objects.new(ROOT + K.SUFFIX, None)
    root.empty_display_type = 'ARROWS'
    root.empty_display_size = 4.0
    root["ph_origin"] = "original planet surface on the barrel axis; align local +Y to the surface normal"
    root["ph_version"] = 6
    master.objects.link(root)
    m = K.Model(colls, root)
    t0 = time.time()
    Br.build(m)
    Ra.build_ring_rail(m)
    Ra.build_rail(m)
    Ra.build_carriage(m)
    Ar.build_arm(m)
    Ca.build_bay(m)
    Co.build_containers(m)
    Ca.build_console(m)
    K.BEVEL = False
    Dk.build_platform(m)
    Dk.build_slot_markings(m)
    Dk.build_railing(m)
    Dk.build_ports(m)
    Dk.build_water_port(m)
    Dk.build_resource_dock(m)
    Sh.build(m)
    Dk.build_details(m)
    for prefix, yaw in (("SE_Bridge", 0.0), ("SE_BridgeB", 180.0)):
        for kind in ("connector", "straight", "ramp", "support"):
            Dk.build_bridge_module(m, kind, prefix, yaw)
    Tp.build(m)
    K.BEVEL = True
    if lod == 0:
        build_colliders(m)
    objs = [o for o in (p.finish(root) for p in m.parts) if o]
    m.finish_empties()
    bpy.context.view_layer.update()
    print("[kanone] LOD%d geometry %.1fs, %d parts" % (lod, time.time() - t0, len(objs)), flush=True)
    t0 = time.time()
    K.bake_surface(objs, reach=1.2, rays=(12, 6, 3)[lod])
    print("[kanone] LOD%d bake %.1fs" % (lod, time.time() - t0), flush=True)
    return root


def root_of(lod):
    return bpy.data.objects[ROOT + ("" if lod == 0 else "_LOD%d" % lod)]


def visible_tris(lod):
    return sum(K.tris(o) for o in root_of(lod).children if not o.get("ph_collider"))


def build_all(lods=(0, 1, 2)):
    K.clear_all()
    for lod in lods:
        build(lod, bpy.context.scene)
    return {"LOD%d" % k: visible_tris(k) for k in lods}


# ------------------------------------------------------------------ export
def fbx(path, objs, active):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = active
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
        bake_space_transform=True, mesh_smooth_type='OFF', use_mesh_modifiers=True, colors_type='SRGB',
        add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False, use_custom_props=True)


def bounds(o):
    """Unity-space bounds of the mesh (world = root space)."""
    pts = [K.U(o.matrix_world @ v.co) for v in o.data.vertices]
    return [round(min(p[i] for p in pts), 3) for i in range(3)], [round(max(p[i] for p in pts), 3) for i in range(3)]


def measure():
    objs = {}
    lods = {k: {o.name.replace("_LOD%d" % k, ""): K.tris(o) for o in root_of(k).children} for k in (1, 2)}
    for o in sorted(root_of(0).children, key=lambda o: o.name):
        e = {"pivot": [round(c, 4) for c in K.U(o.matrix_world.translation)]}
        if o.type == 'MESH':
            e["min"], e["max"] = bounds(o)
            e["tris"] = [K.tris(o)] + ([] if o.get("ph_collider") else [lods[1].get(o.name, 0), lods[2].get(o.name, 0)])
            e["slots"] = sorted({K.export_slot(m.name) for m in o.data.materials})
        else:
            e["empty"] = True
        e["props"] = {k: (v if isinstance(v, (int, float, str, bool)) else str(v)) for k, v in o.items() if k.startswith("ph_")}
        objs[o.name] = e
    pt = lambda v: [round(c, 4) for c in v]   # noqa: E731
    return {
        "asset": NAME, "space": "Unity metres: x right, y up, z forward (main ramp); angle 0 = +z, 90 = +x",
        "triangles": {"LOD%d" % k: visible_tris(k) for k in (0, 1, 2)},
        "arm": {"plane_angle": Lo.RAIL_A, "outward": pt(polar(1, Lo.RAIL_A)), "turret": pt(Lo.plane(Lo.TURRET_R, Lo.TURRET_Y)), "shoulder": pt(Ar.SHOULDER),
                "elbow": pt(Ar.ELBOW), "wrist": pt(Ar.WRIST), "tip": pt(Ar.TIP), "upper_length": round((Ar.ELBOW - Ar.SHOULDER).length, 4),
                "fore_length": round((Ar.WRIST - Ar.ELBOW).length, 4), "head_length": round((Ar.TIP - Ar.WRIST).length, 4)},
        "travel_max": Lo.TRAVEL, "muzzle_y": Lo.MUZZLE_Y, "bore_radius": Lo.BORE_R,
        "ring_rail": {"radius": Lo.CRANE_R, "top": Lo.CRANE_Y, "underside": Lo.GIRDER_Y0, "gear_radius": Lo.GEAR_R, "guide_radius": Lo.RAIL_FACE,
                      "guide_y": [Lo.GUIDE_Y0, Lo.GUIDE_Y1], "switch_angle": Lo.RAIL_A, "wheel_radius": 0.21, "pinion_radius": 0.40},
        "bays": [{"name": "SE_Bay_%02d" % (k + 1), "angle": a, "radius": Lo.RING_C, "y": round(Lo.BAY_Y, 4), "point": pt(Lo.bay_point(k)), "kind": Lo.KINDS[k],
                  "reach": {str(s): round(Ps.reach(Ps.bay_wrist(s)), 3) for s in (1.0, Lo.CAP_SCALE)}} for k, a in enumerate(Lo.all_slots()[0])],
        "capsules": capsules(objs),
        "capsule_contract": {"height": Lo.CAP_H, "max_radius": Lo.CAP_R, "neck_radius": Lo.NECK_R, "largest_scale": Lo.CAP_SCALE},
        "console": {"angle": Lo.CONSOLE_A, "radius": Lo.CONSOLE_R, "lever_axis": pt(polar(1, Lo.CONSOLE_A + 90))},
        "objects": objs,
    }


def capsules(objs):
    """Name, height, largest radius (about the foot) and triangles of every container template."""
    out = []
    for kind in Lo.KINDS:
        name = "SE_Capsule_" + kind
        parts = [n for n in objs if n == name or n.startswith(name + "_")]
        foot = objs[name]["pivot"]
        far = max(math.hypot(q.x - foot[0], q.z - foot[2]) for n in parts for o in (bpy.data.objects[n],) for q in (K.U(o.matrix_world @ v.co) for v in o.data.vertices))
        out.append({"name": name, "height": round(objs[name]["max"][1] - foot[1], 3), "radius": round(far, 3),
                    "tris": [sum(objs[n]["tris"][k] for n in parts) for k in range(3)], "parts": parts,
                    "fill_floor": round(objs[name + "_Fill"]["pivot"][1] - foot[1], 3), "fill_height": objs[name + "_Fill"]["props"]["ph_length"]})
    return out


def export():
    os.makedirs(K.OUT, exist_ok=True)
    report = {}
    for lod in (0, 1, 2):
        r = root_of(lod)
        objs = [r] + list(r.children)
        restore = K.collapse_for_export(objs[1:])
        path = os.path.join(K.OUT, NAME + ("" if lod == 0 else "_LOD%d" % lod) + ".fbx")
        fbx(path, objs, r)
        K.restore_after_export(restore)
        report[os.path.basename(path)] = os.path.getsize(path)
    data = measure()
    with open(os.path.join(K.OUT, "measure.json"), "w", encoding="utf-8") as f:
        json.dump(data, f, indent=1, ensure_ascii=False)
    lc = bpy.context.view_layer.layer_collection.children
    for n in ("PH_Cannon_LOD1", "PH_Cannon_LOD2"):
        lc[n].exclude = True
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(K.OUT, NAME + ".blend"), compress=True)
    return report, data["triangles"]


def digests():
    out = {}
    for tail in ("", "_LOD1", "_LOD2"):
        with open(os.path.join(K.OUT, NAME + tail + ".fbx"), "rb") as f:
            out[NAME + tail] = hashlib.sha256(f.read()).hexdigest()
    return out


def check(record=False):
    """Checks the exported scene; only a model without findings gets the stamp that to_unity asks for."""
    import k_audit
    import k_check
    import k_contract
    if os.path.exists(STAMP):
        os.remove(STAMP)
    report = k_audit.run(os.path.join(K.OUT, "audit"), [root_of(k) for k in (0, 1, 2)])
    bad = k_contract.main() + k_check.main() + k_audit.worse(report, record)
    if bad:
        print("[kanone] CHECKS FAILED: %d" % bad, flush=True)
        sys.exit(1)
    with open(STAMP, "w", encoding="utf-8") as f:
        json.dump(digests(), f, indent=1)
    print("[kanone] checks passed", flush=True)


def to_unity():
    if not os.path.exists(STAMP) or json.load(open(STAMP, encoding="utf-8")) != digests():
        print("[kanone] NOT COPIED: the files in out/ did not pass the checks, run build export unity", flush=True)
        sys.exit(1)
    for tail in ("", "_LOD1", "_LOD2"):
        dst = os.path.join(K.UNITY_MODELS, K.UNITY_NAME + tail + ".fbx")
        shutil.copyfile(os.path.join(K.OUT, NAME + tail + ".fbx"), dst)
        print("[kanone] unity", dst)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "build" in argv:
        print("[kanone] STATS", build_all(), flush=True)
    if "export" in argv:
        print("[kanone] EXPORT", export(), flush=True)
        check("known" in argv)
    if "unity" in argv:
        to_unity()
