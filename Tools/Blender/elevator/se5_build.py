"""Planet Harvest · Space Elevator v5: assembly, LODs, colliders, surface bake, export, manifest, .blend.

    blender --background --factory-startup --python Tools/Blender/elevator/se5_build.py -- [build] [export] [unity]

  build   builds LOD0..LOD2 (+ the v4 reference collection, excluded from export and hidden)
  export  writes BlenderExports/SpaceElevator/v5/PlanetHarvest_SpaceElevator_v5{.fbx,_LOD1.fbx,_LOD2.fbx,_manifest.json,.blend}
  unity   copies the three FBX files over Assets/_Game/Art/Models/Base/SpaceElevator_v4*.fbx (GUIDs stay in the .meta)
"""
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
import se5_kit as K  # noqa: E402
import se5_layout as Lo  # noqa: E402
import se5_tower as T  # noqa: E402
import se5_deck as Dk  # noqa: E402
import se5_teleporter as Tp  # noqa: E402

NAME = "PlanetHarvest_SpaceElevator_v5"
COLL_KEYS = {
    "PLAT": "PH_Elevator_Platform", "TOWER": "PH_Elevator_Tower", "CABIN": "PH_Elevator_Cabin",
    "SUP": "PH_Elevator_Supports", "BRIDGE": "PH_Elevator_Bridges", "PORT": "PH_Elevator_Ports",
    "DOCK": "PH_Elevator_Intake", "DETAIL": "PH_Elevator_Details", "TELE": "PH_Elevator_Teleporter",
    "COL": "PH_Elevator_Colliders",
}
polar = K.polar


def build_colliders(m):
    """v4 collider set (same names and volumes) plus the portal jambs and the teleporter balcony."""
    D = Lo.DECK
    m.col_cyl("COL_Platform_Deck", (0, D - 1.2, 0), Lo.PR, 2.4, 32)
    for i in range(48):
        a = i * 7.5 + 3.75
        if Lo.in_ramp(a, 0.3) or Lo.in_balcony_neck(a, 0.3):
            continue
        m.col_box("COL_Railing_%02d" % i, tuple(polar(Lo.RAIL_R, a, D + 0.6)),
                  (2 * Lo.RAIL_R * math.sin(math.radians(3.75)) + 0.05, 1.2, 0.2), rot=(0, a, 0))
    for i, (a0, a1) in enumerate(((32, 150), (150, 210), (210, 328))):
        a = (a0 + a1) / 2
        m.col_box("COL_Tower_Base_%d" % i, tuple(polar(5.0, a, (D + Lo.BASE_TOP) / 2)),
                  (2 * 6.0 * math.sin(math.radians((a1 - a0) / 2)), Lo.BASE_TOP - D, 2.2), rot=(0, a, 0))
    # portal jambs: close the gap between the v4 boxes and the reveal (clear width +-PORTAL_X)
    for k, s in enumerate((-1, 1)):
        m.col_box("COL_Tower_Base_%d" % (3 + k), (s * (T.PORTAL_X + 0.5), (D + T.PORTAL_TOP) / 2 + 0.2, 5.0),
                  (1.0, T.PORTAL_TOP - D + 0.4, 3.6))
    m.col_box("COL_Tower_Base_5", (0, (T.PORTAL_TOP + Lo.BASE_TOP) / 2, 5.0), (2 * T.PORTAL_X + 2.0, Lo.BASE_TOP - T.PORTAL_TOP, 3.6))
    m.col_cyl("COL_Tower_Shaft", (0, (Lo.BASE_TOP + Lo.CROWN_Y + Lo.CROWN_H) / 2, 0), 5.3, Lo.CROWN_Y + Lo.CROWN_H - Lo.BASE_TOP, 12)
    m.col_cyl("COL_Cabin_Floor", (0, D - 0.28, 0), Lo.CAB_R, 0.56, 12, {"ph_follows": "SE_Cabin"})
    m.col_box("COL_Cabin_Gate", tuple(polar(3.33, 0, D + 1.15)), (3.4, 1.2, 0.3), props={"ph_follows": "SE_Cabin_Gate"})
    for i, (a0, a1) in enumerate(((30, 150), (150, 210), (210, 330))):
        a = (a0 + a1) / 2
        m.col_box("COL_Cabin_Wall_%d" % i, tuple(polar(3.1, a, D + 1.9)), (2 * 3.3 * math.sin(math.radians((a1 - a0) / 2)), 3.6, 0.3),
                  rot=(0, a, 0), props={"ph_follows": "SE_Cabin"})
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
        for s in (-1, 1):
            m.col_box("COL_Bridge%s_Rail_%s" % (tag, "L" if s < 0 else "R"), at((3.12 * s, D + 0.6, PR + 7.8)), (0.2, 1.2, 12.0),
                      rot=(0, o, 0), props={"ph_follows": prefix + "_Straight"})
    slots, intake = Lo.all_slots()
    m.col_box("COL_ResourceHopper", tuple(polar(Lo.RING_C, intake, D + 1.8)), (3.0, 3.6, 3.0), rot=(0, intake, 0))
    for i, a in enumerate(slots):
        m.col_box("COL_Port_%02d" % (i + 1), tuple(polar(Lo.PORT_R, a, Lo.PORT_Y + 0.4)), (1.8, 2.6, 1.0), rot=(0, a, 0),
                  props={"ph_follows": "SE_Port_%02d" % (i + 1), "ph_port": i + 1})
    m.col_box("COL_WaterPort", tuple(polar(Lo.PORT_R, Lo.WATER_PORT_ANGLE, Lo.PORT_Y + 0.4)), (1.8, 2.6, 1.0),
              rot=(0, Lo.WATER_PORT_ANGLE, 0), props={"ph_follows": "SE_WaterPort"})
    m.col_box("COL_WaterRiser", tuple(polar(6.62, Lo.WATER_RISER_ANGLE, (Lo.DECK + Lo.BASE_TOP) / 2)), (0.5, Lo.BASE_TOP - Lo.DECK, 0.5),
              rot=(0, Lo.WATER_RISER_ANGLE, 0))
    m.col_cyl("COL_CoreAnchor_Keepout", (0, (Lo.UNDER + Lo.ANCHOR_TIP) / 2, 0), Lo.KEEP_R, Lo.UNDER - Lo.ANCHOR_TIP, 16,
              {"ph_keepout": True, "ph_note": "narrow anchor pillar: terrain inside stays; sinks with the platform"})
    Tp.build_colliders(m)


def build(lod, scene):
    K.set_lod(lod)
    master = K.get_coll("PH_SpaceElevator" if lod == 0 else "PH_Elevator_LOD%d" % lod, scene.collection)
    colls = {k: K.get_coll(v, master) for k, v in COLL_KEYS.items()} if lod == 0 else {k: master for k in COLL_KEYS}
    root = bpy.data.objects.new("PH_SpaceElevator" + K.SUFFIX, None)
    root.empty_display_type = 'ARROWS'
    root.empty_display_size = 4.0
    root["ph_origin"] = "original planet surface on the main axis; align local +Y to the surface normal"
    root["ph_version"] = 5
    master.objects.link(root)
    m = K.Model(colls, root)
    t0 = time.time()
    T.build_base(m)
    T.build_status_display(m)
    segs = T.build_tower(m)
    T.build_crown(m)
    T.build_crown_ring(m)
    T.build_tether(m)
    T.build_cabin(m)
    Dk.build_platform(m)
    Dk.build_slot_markings(m)
    Dk.build_railing(m)
    Dk.build_ports(m)
    Dk.build_water_port(m)
    Dk.build_resource_dock(m)
    Dk.build_legs(m)
    Dk.build_core(m)
    Dk.build_details(m)
    for prefix, yaw in (("SE_Bridge", 0.0), ("SE_BridgeB", 180.0)):
        for kind in ("connector", "straight", "ramp", "support"):
            Dk.build_bridge_module(m, kind, prefix, yaw)
    Tp.build(m)
    if lod == 0:
        build_colliders(m)
    print("[se5] LOD%d geometry %.1fs, %d parts" % (lod, time.time() - t0, len(m.parts)))
    objs = [p.finish(root) for p in m.parts]
    objs = [o for o in objs if o]
    t0 = time.time()
    K.bake_surface(objs, reach=1.2, rays=(12, 6, 3)[lod])
    print("[se5] LOD%d bake %.1fs" % (lod, time.time() - t0))
    # segment instances: one mesh copy per instance (each can be shown or hidden on its own)
    first = {}
    for var, p in segs.items():
        idx = Lo.SEG_PATTERN.index(var)
        p.obj.name = "SE_Tower_Segment%s_%02d%s" % (var, idx + 1, K.SUFFIX)
        p.obj.data.name = p.obj.name
        p.obj["ph_segment_index"] = idx + 1
        first[var] = idx
    for i, var in enumerate(Lo.SEG_PATTERN):
        if i == first[var]:
            continue
        src = segs[var].obj
        o = bpy.data.objects.new("SE_Tower_Segment%s_%02d%s" % (var, i + 1, K.SUFFIX), src.data.copy())
        o.data.name = o.name
        src.users_collection[0].objects.link(o)
        o.parent = root
        o.location = K.B((0, Lo.BASE_TOP + i * Lo.SEG_H, 0))
        for k, v in src.items():
            o[k] = v
        o["ph_segment_index"] = i + 1
    bpy.context.view_layer.update()
    return root


def build_all():
    K.clear_all()
    scene = bpy.context.scene
    ref = K.import_reference(scene)
    for lod in (0, 1, 2):
        build(lod, scene)
    lc = bpy.context.view_layer.layer_collection.children
    for n in ("PH_Elevator_LOD1", "PH_Elevator_LOD2", ref.name):
        lc[n].exclude = True
    stats = {}
    for lod, rn in ((0, "PH_SpaceElevator"), (1, "PH_SpaceElevator_LOD1"), (2, "PH_SpaceElevator_LOD2")):
        r = bpy.data.objects[rn]
        stats["LOD%d" % lod] = sum(K.tris(o) for o in r.children if not o.get("ph_collider"))
    return stats


# ------------------------------------------------------------------ export
def select(objs, active):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = active


def fbx(path, objs, active):
    select(objs, active)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
        bake_space_transform=True, mesh_smooth_type='OFF', use_mesh_modifiers=True, colors_type='SRGB',
        add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False, use_custom_props=True)


def export():
    lc = bpy.context.view_layer.layer_collection.children
    for n in ("PH_Elevator_LOD1", "PH_Elevator_LOD2", "PH_SpaceElevator"):
        lc[n].exclude = False
    bpy.context.view_layer.update()
    root = bpy.data.objects["PH_SpaceElevator"]
    lod0 = [root] + list(root.children)
    report = {}
    restore = K.collapse_for_export(lod0[1:])
    report["LOD0_slots"] = sum(len(o.data.materials) for o in lod0[1:] if o.type == 'MESH')
    fbx(os.path.join(K.OUT, NAME + ".fbx"), lod0, root)
    K.restore_after_export(restore)
    for k in (1, 2):
        r = bpy.data.objects["PH_SpaceElevator_LOD%d" % k]
        objs = [r] + list(r.children)
        restore = K.collapse_for_export(objs[1:])
        fbx(os.path.join(K.OUT, "%s_LOD%d.fbx" % (NAME, k)), objs, r)
        K.restore_after_export(restore)
        report["LOD%d_tris" % k] = sum(K.tris(o) for o in r.children)
    objs = {}
    for o in lod0[1:]:
        coll = o.users_collection[0].name if o.users_collection else ""
        objs[o.name] = {"collection": coll, "tris": K.tris(o),
                        "pivot_unity": [round(c, 3) for c in K.U(o.location)],
                        "materials": [s.material.name for s in o.material_slots if s.material],
                        "props": {k: (v if isinstance(v, (int, float, str, bool)) else str(v)) for k, v in o.items()
                                  if k.startswith("ph_")}}
    slots, intake = Lo.all_slots()
    tp = Lo.tp_centre()
    man = {
        "asset": NAME, "unity_asset": K.UNITY_NAME, "version": 5, "units": "metres",
        "unity_space": "x right, y up, z forward (main ramp side)", "import_scale": 1.0,
        "dimensions": {"deck_height": Lo.DECK, "walk_height": Lo.WALK, "platform_diameter": 2 * Lo.PR,
                       "ring_radius": Lo.RING_C, "tower_foot_radius": Lo.TOWER_FOOT, "mast_diameter_over_ribs": 2 * Lo.RIB_R,
                       "segment_height": Lo.SEG_H, "segment_pattern": Lo.SEG_PATTERN, "crown_top": Lo.CROWN_Y + Lo.CROWN_H,
                       "cabin_travel": Lo.CAB_TRAVEL, "portal_clear_width": 2 * T.PORTAL_X, "portal_clear_top": T.PORTAL_TOP,
                       "container_slots": len(slots), "intake_slot_angle": round(intake, 3), "legs": len(Lo.LEG_ANGLES)},
        "teleporter": {"angle": Lo.TP_ANGLE, "pad_centre": [round(c, 3) for c in tp], "pad_radius": Lo.TP_PAD_R,
                       "balcony_radius": Lo.TP_BALCONY_R, "neck_half_width": Lo.TP_NECK_HALF,
                       "trigger_radius_in_game": 1.45, "arch_heights": [Tp.ARCH_L["top"], Tp.ARCH_R["top"]]},
        "slots": [round(a, 3) for a in slots],
        "materials": {k: {"name": v[0], "srgb": "#%02X%02X%02X" % tuple(int(round(c * 255)) for c in v[1]),
                          "field_finish_class": v[2], "roughness": v[3], "metallic": v[4]} for k, v in K.PALETTE.items()},
        "textures": sorted(f for f in os.listdir(K.TEXTURES) if f.endswith(".png")),
        "triangles": {"lod0_visible_total": sum(v["tris"] for v in objs.values() if v["collection"] != COLL_KEYS["COL"]),
                      **report},
        "objects": objs,
    }
    with open(os.path.join(K.OUT, NAME + "_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(man, f, indent=1, ensure_ascii=False)
    for n in ("PH_Elevator_LOD1", "PH_Elevator_LOD2"):
        lc[n].exclude = True
    # textures relative to the .blend (v5/Textures), so the file opens anywhere next to its folder
    blend = os.path.join(K.OUT, NAME + ".blend")
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True, relative_remap=True)
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_mainfile(compress=True)
    return man["triangles"]


def to_unity():
    pairs = [(NAME + ".fbx", K.UNITY_NAME + ".fbx"), (NAME + "_LOD1.fbx", K.UNITY_NAME + "_LOD1.fbx"),
             (NAME + "_LOD2.fbx", K.UNITY_NAME + "_LOD2.fbx")]
    for src, dst in pairs:
        d = os.path.join(K.UNITY_MODELS, dst)
        assert os.path.exists(d + ".meta"), "meta missing: " + d
        shutil.copyfile(os.path.join(K.OUT, src), d)
        print("[se5] unity", d)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    os.makedirs(K.OUT, exist_ok=True)
    if "build" in argv:
        print("[se5] STATS", build_all())
    if "export" in argv:
        print("[se5] EXPORT", export())
    if "unity" in argv:
        to_unity()
