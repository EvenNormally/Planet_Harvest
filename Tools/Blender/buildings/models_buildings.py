"""Planet Harvest · field buildings, area sweeper and construction kit (Auftrag Baupanel/Werkstatt/Konstruktion).

Scripted, editable models built with the shared toolkit (E:\\Planet_Miner\\BlenderExports\\Scripts\\ph_lib.py, set
PH_BLENDER_LIB to use another copy). Coordinates are UNITY space: metres, x right, y up, z forward.

    blender --background --factory-startup --python Tools/Blender/buildings/models_buildings.py
    blender --background --factory-startup --python Tools/Blender/buildings/models_buildings.py -- Building_Workshop
    blender --background --factory-startup --python Tools/Blender/buildings/models_buildings.py -- unity

Output: BlenderExports/FBX/{Buildings,Construction}/<Name>.fbx, Blend/..., Previews/<Name>.png and
manifest_Buildings.json (visual bounds, parts, sockets, colliders). "unity" copies the FBX files to
Assets/_Game/Art/Models/{Buildings,Construction} (existing .meta files keep their GUIDs); then run
Planet Harvest > Modelle > Gebäudemodelle importieren in Unity.

Conventions (read by Editor/BuildingModelImport.cs):
  * Buildings: origin = footprint centre at the foot, +z = operating side, footprint = catalogue cells x 2 m.
  * COL_Box_* = axis-aligned box collider proxy, COL_Hull_* = convex mesh collider proxy (never rendered).
  * Empties are named points: Bedienpult (console), Ausgabe (workshop exit), Bucht (workshop bay), Port_In,
    Port_Out, Ankunft (teleporter arrival), Start (hangar launch). Only their position is used.
  * "Statuslampe" is a white part the game tints; "Stufe1".."Stufe3" are the level marks (shown up to the level).
  * Kit parts: plates have their top at y = 0 (0.3 m thick), stairs and ramps rise 4 m from -z to +z, edge parts
    run along x with the origin in the middle of the edge at floor height, the corner post stands on the origin.
Colours follow Docs/Art/Referenzen/Referenz_Bergbau.png: light grey-white hulls, orange accents, turquoise light.
"""
import json
import math
import os
import shutil
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
LIB = os.environ.get("PH_BLENDER_LIB", r"E:\Planet_Miner\BlenderExports\Scripts")
if LIB not in sys.path:
    sys.path.insert(0, LIB)

import ph_lib  # noqa: E402
from ph_lib import B, Model, geo_box, trs  # noqa: E402

BUILDINGS, KIT, MACHINES = "Buildings", "Construction", "Buildings"
INFO = {}


# ------------------------------------------------------------------ helpers

def socket(m, name, pos):
    """Named point (empty) below the model root."""
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = 'ARROWS'
    e.empty_display_size = 0.5
    m.collection.objects.link(e)
    e.parent = m.root
    e.location = B(pos)
    INFO.setdefault(m.name, {}).setdefault("sockets", {})[name] = [round(c, 3) for c in pos]


def col_box(m, name, pos, size):
    """Axis-aligned box collider proxy; the object origin is the box centre."""
    g = m.group("COL_Box_" + name, pivot=pos)
    g.add(geo_box(), trs(pos, (0, 0, 0), size), "dark", 0)
    INFO.setdefault(m.name, {}).setdefault("colliders", []).append("COL_Box_" + name)


def side_poly(points_zy):
    """Polygon in the z/y plane for Group.prism(..., rot=(0, 90, 0)) (extrusion along x)."""
    return [(-z, y) for z, y in points_zy]


def col_hull(m, name, points_zy, x, width):
    """Convex collider proxy: a z/y profile extruded along x."""
    g = m.group("COL_Hull_" + name)
    g.prism(side_poly(points_zy), (x, 0, 0), width, "dark", rot=(0, 90, 0))
    INFO.setdefault(m.name, {}).setdefault("colliders", []).append("COL_Hull_" + name)


def lamp(m, pos, post_from=None):
    """Status lamp (white, tinted by the game) with an optional post up to it."""
    if post_from is not None:
        g = m.group("Lampenmast")
        h = pos[1] - post_from
        g.cyl((pos[0], post_from + h / 2, pos[2]), (0.12, h, 0.12), "steel", n=6)
        g.cyl((pos[0], pos[1] - 0.2, pos[2]), (0.3, 0.1, 0.3), "graphite", n=8)
    part = m.group("Statuslampe", pivot=pos)
    part.sphere(pos, (0.42, 0.42, 0.42), "white", n=8, rings=4)


def console(m, g, pos, width=1.2, facing=0):
    """Operating console at floor position pos (desk, glowing screen) and its socket."""
    x, y, z = pos
    g.box((x, y + 0.5, z), (width, 1.0, 0.45), "graphite", rot=(0, facing, 0), bevel=0.04)
    g.box((x, y + 1.05, z), (width + 0.1, 0.12, 0.6), "orange", rot=(0, facing, 0), bevel=0.03)
    g.box((x, y + 1.38, z - 0.12), (width * 0.85, 0.5, 0.08), "dark", rot=(-18, facing, 0), bevel=0.02)
    g.box((x, y + 1.38, z - 0.07), (width * 0.75, 0.4, 0.04), "glow_cyan", rot=(-18, facing, 0), bevel=0.01)
    socket(m, "Bedienpult", (x, y, z))


def marks(m, pos, step=0.3):
    """Level marks Stufe1..Stufe3 (small yellow bars facing +z), centred on pos."""
    for i in range(3):
        p = (pos[0] + (i - 1) * step, pos[1], pos[2])
        g = m.group("Stufe%d" % (i + 1), pivot=p)
        g.box(p, (0.22, 0.12, 0.08), "yellow", bevel=0.02)


def done(m):
    m.build()
    bpy.context.view_layer.update()
    lo, hi = Vector((1e9, 1e9, 1e9)), Vector((-1e9, -1e9, -1e9))
    tris = 0
    for g in m.groups:
        if g.name.startswith("COL_"):
            g.obj.hide_render = True
            g.obj.display_type = 'WIRE'
            continue
        tris += sum(len(p.vertices) - 2 for p in g.obj.data.polygons)
        for c in g.obj.bound_box:
            w = g.obj.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
    info = INFO.setdefault(m.name, {})
    info["category"] = m.category
    info["description"] = m.description
    info["parts"] = [g.name for g in m.groups if not g.name.startswith("COL_")]
    info["triangles"] = tris
    # Blender (x, y, z) = Unity (-x, -z, y)
    info["bounds_unity_min"] = [round(-hi.x, 3), round(lo.z, 3), round(-hi.y, 3)]
    info["bounds_unity_max"] = [round(-lo.x, 3), round(hi.z, 3), round(-lo.y, 3)]
    # frame the preview on the visible parts only
    m.preview_focus = (tuple(info["bounds_unity_min"]), tuple(info["bounds_unity_max"]))
    return m


def hoop(g, y, diameter, color="orange", thickness=0.12, centre=(0, 0)):
    g.torus((centre[0], y, centre[1]), diameter, thickness, color, n=12, m=4)


# ------------------------------------------------------------------ buildings

def workshop():
    """Walk-in vehicle workshop: hall 14 x 12 m, gate in the -x wall, door in the front wall, bay inside."""
    m = Model("Building_Workshop", BUILDINGS,
              "Fahrzeugwerkstatt 14 x 12 m: Tor 6,0 x 3,6 m in der -x-Wand, Tür 1,4 x 2,6 m vorn, Innenbucht 8 x 6 m.")
    W, D, T, H = 14.0, 12.0, 0.3, 4.5
    hx, hz = W / 2, D / 2
    gate_z0, gate_z1, gate_h = -4.0, 2.0, 3.6
    door_x, door_w, door_h = 4.5, 1.4, 2.6
    gate_mid = (gate_z0 + gate_z1) / 2

    floor = m.group("Boden")
    floor.box((0, 0.04, 0), (W - 0.04, 0.08, D - 0.04), "graphite", bevel=0.02)
    for z in (gate_z0 + 0.1, gate_z1 - 0.1):          # bay outline
        floor.box((-2.7, 0.085, z), (8.0, 0.02, 0.14), "yellow")
    floor.box((1.3, 0.085, gate_mid), (0.14, 0.02, 6.0), "yellow")
    floor.cyl((-2.7, 0.085, gate_mid), (3.4, 0.02, 3.4), "teal", n=12)
    floor.torus((-2.7, 0.1, gate_mid), 3.7, 0.1, "glow_cyan", n=14, m=4)
    floor.box((-0.3, 0.085, 3.7), (12.8, 0.02, 0.1), "turquoise")           # footpath edge
    for i in range(6):                                                      # chevrons pointing out of the gate
        floor.box((-5.9 + i * 0.5, 0.086, gate_mid), (0.12, 0.02, 1.6 - i * 0.2), "orange")

    walls = [  # centre x, y, z, size x, y, z
        ("Rueck", 0, H / 2, -hz + T / 2, W, H, T),
        ("Rechts", hx - T / 2, H / 2, 0, T, H, D - 2 * T),
        ("VornL", (-hx + door_x - door_w / 2) / 2, H / 2, hz - T / 2, door_x - door_w / 2 + hx, H, T),
        ("VornR", (hx + door_x + door_w / 2) / 2, H / 2, hz - T / 2, hx - door_x - door_w / 2, H, T),
        ("Tuersturz", door_x, (door_h + H) / 2, hz - T / 2, door_w, H - door_h, T),
        ("LinksA", -hx + T / 2, H / 2, (-hz + T + gate_z0) / 2, T, H, gate_z0 + hz - T),
        ("LinksB", -hx + T / 2, H / 2, (hz - T + gate_z1) / 2, T, H, hz - T - gate_z1),
        ("Torsturz", -hx + T / 2, (gate_h + H) / 2, gate_mid, T, H - gate_h, gate_z1 - gate_z0),
    ]
    hall = m.group("Halle")
    trim = m.group("Zierband")
    for name, x, y, z, sx, sy, sz in walls:
        hall.box((x, y, z), (sx, sy, sz), "white", bevel=0.03)
        col_box(m, "Wand_" + name, (x, y, z), (sx, sy, sz))
        along_x = sx > sz
        # orange band below the roof, dark plinth, turquoise light line
        if y + sy / 2 > H - 0.01:
            trim.box((x, H - 0.3, z), (sx + (0 if along_x else 0.06), 0.24, sz + (0.06 if along_x else 0)), "orange", bevel=0.02)
            trim.box((x, H - 0.52, z), (sx + (0 if along_x else 0.08), 0.06, sz + (0.08 if along_x else 0)), "glow_cyan", bevel=0.01)
        if y - sy / 2 < 0.01:
            trim.box((x, 0.3, z), (sx + (0 if along_x else 0.06), 0.6, sz + (0.06 if along_x else 0)), "graphite", bevel=0.02)
    for i in range(5):                                                      # front windows left of the door
        hall.box((-5.4 + i * 1.9, 2.7, hz - T / 2), (1.4, 0.9, T + 0.04), "glass", bevel=0.02)
        hall.box((-5.4 + i * 1.9, 2.2, hz - T / 2), (1.5, 0.08, T + 0.08), "steel", bevel=0.01)
    for i in range(4):                                                      # back wall light slots
        hall.box((-4.5 + i * 3.0, 3.3, -hz + T / 2), (1.8, 0.3, T + 0.04), "glow_cyan", bevel=0.01)

    gate = m.group("Tor")
    gate.box((-hx + T / 2, gate_h + 0.15, gate_mid), (T + 0.1, 0.3, gate_z1 - gate_z0 + 0.4), "orange", bevel=0.03)
    gate.cyl((-hx + 0.55, gate_h + 0.3, gate_mid), (0.5, gate_z1 - gate_z0, 0.5), "steel", rot=(90, 0, 0), n=10)
    for z in (gate_z0 - 0.5, gate_z1 + 0.5):
        gate.hazard((-hx - 0.005, gate_h / 2, z), 0.9, gate_h, rot=(0, -90, 0), stripes=3)
        gate.box((-hx + T / 2, gate_h - 0.3, z), (T + 0.1, 0.4, 0.3), "glow_orange", bevel=0.02)
    door = m.group("Tuer")
    door.box((door_x, door_h + 0.2, hz - T / 2), (door_w + 0.5, 0.3, T + 0.1), "orange", bevel=0.03)
    for s in (-1, 1):
        door.box((door_x + s * (door_w / 2 + 0.1), door_h / 2, hz - T / 2), (0.12, door_h, T + 0.08), "steel", bevel=0.02)
    door.box((door_x, door_h + 0.2, hz + 0.03), (0.8, 0.12, 0.04), "glow_cyan", bevel=0.01)

    roof = m.group("Dach")
    roof.box((0, H + 0.2, 0), (W, 0.4, D), "steel", bevel=0.05)
    roof.box((0, H + 0.53, 0), (W - 3.0, 0.3, 4.4), "white", bevel=0.05)
    for i in range(4):
        roof.box((-3.9 + i * 2.6, H + 0.685, 0), (1.8, 0.03, 3.4), "glow_cyan")
    for x in (-5.8, 5.8):
        roof.box((x, H + 0.5, -4.2), (1.2, 0.24, 1.2), "graphite", bevel=0.04)
    col_box(m, "Dach", (0, H + 0.2, 0), (W, 0.4, D))
    col_box(m, "Boden", (0, -0.46, 0), (W, 1.08, D))

    inside = m.group("Einrichtung")
    # gantry crane over the bay
    for z in (gate_z0 + 0.25, gate_z1 - 0.25):
        inside.box((-2.7, 4.2, z), (8.0, 0.22, 0.22), "steel", bevel=0.03)
    inside.box((-2.7, 4.05, gate_mid), (0.4, 0.3, gate_z1 - gate_z0 - 0.3), "yellow", bevel=0.04)
    inside.box((-2.7, 3.8, gate_mid + 0.6), (0.5, 0.3, 0.5), "graphite", bevel=0.04)
    inside.cyl((-2.7, 3.55, gate_mid + 0.6), (0.08, 0.3, 0.08), "steel", n=6)
    # shelves with spare parts at the back wall of the console area
    for level in range(3):
        inside.box((4.6, 0.5 + level * 0.8, -5.3), (3.8, 0.08, 0.7), "steel", bevel=0.01)
    for x in (2.75, 4.6, 6.45):
        inside.box((x, 1.2, -5.3), (0.1, 2.4, 0.7), "graphite", bevel=0.01)
    for i, color in enumerate(("orange", "teal", "beige", "purple", "yellow", "turquoise")):
        inside.box((3.2 + (i % 3) * 1.1, 0.78 + (i // 3) * 0.8, -5.3), (0.7, 0.45, 0.5), color, bevel=0.05)
    inside.torus((6.3, 0.45, -4.2), 0.9, 0.3, "dark", rot=(90, 20, 0), n=10, m=4)
    inside.torus((6.35, 0.45, -3.6), 0.9, 0.3, "dark", rot=(90, -10, 0), n=10, m=4)
    col_box(m, "Regal", (4.6, 1.2, -5.3), (3.8, 2.4, 0.7))
    # work bench beside the console
    inside.box((6.1, 0.85, 1.6), (1.0, 0.1, 2.2), "wood", bevel=0.02)
    for z in (0.7, 2.5):
        inside.box((6.1, 0.4, z), (0.9, 0.8, 0.1), "graphite", bevel=0.02)
    inside.box((6.2, 1.05, 1.9), (0.4, 0.3, 0.5), "red", bevel=0.05)
    col_box(m, "Werkbank", (6.1, 0.45, 1.6), (1.0, 0.9, 2.2))
    desk = m.group("Pult")
    console(m, desk, (4.5, 0.08, 0.5), width=1.9)
    desk.box((4.5, 2.3, -0.1), (2.4, 1.1, 0.1), "dark", bevel=0.03)
    desk.box((4.5, 2.3, -0.04), (2.2, 0.9, 0.04), "glow_cyan", bevel=0.01)
    for s in (-1, 1):
        desk.cyl((4.5 + s * 1.0, 1.0, -0.1), (0.1, 2.0, 0.1), "steel", n=6)
    col_box(m, "Pult", (4.5, 0.65, 0.5), (1.9, 1.3, 0.6))

    lamp(m, (6.3, H + 0.62, 5.3), post_from=H + 0.4)
    socket(m, "Bucht", (-2.7, 0.08, -1.0))
    socket(m, "Ausgabe", (-hx - 3.0, 0, gate_mid))
    return done(m)


def survey():
    m = Model("Building_Survey", BUILDINGS, "Vermessungsstation 4 x 4 m: Kabine, Mast mit drehbarer Schüssel (Teil Schuessel, Achse y).")
    g = m.group("Sockel")
    g.cyl((0, 0.15, 0), (3.7, 0.3, 3.7), "graphite", n=8)
    g.box((0, 1.25, -0.4), (2.6, 1.9, 2.2), "white", bevel=0.12)
    g.box((0, 2.24, -0.4), (2.7, 0.14, 2.3), "orange", bevel=0.04)
    g.box((0, 0.5, -0.4), (2.68, 0.4, 2.28), "graphite", bevel=0.04)
    for s in (-1, 1):
        g.box((s * 1.31, 1.45, -0.4), (0.04, 0.5, 1.4), "glow_cyan", bevel=0.01)
        g.box((s * 1.5, 0.7, 1.2), (0.25, 0.8, 0.25), "steel", rot=(0, 0, s * -14), bevel=0.03)
    g.box((0, 1.5, -1.51), (1.6, 0.6, 0.04), "glass", bevel=0.01)
    g.cyl((0, 3.3, -0.5), (0.28, 2.0, 0.28), "steel", n=8)
    g.cyl((0, 2.45, -0.5), (0.7, 0.3, 0.7), "graphite", n=8)
    for a in (45, 165, 285):
        r = math.radians(a)
        g.tube([(math.cos(r) * 1.0, 2.3, -0.5 + math.sin(r) * 0.9), (0, 3.6, -0.5)], 0.04, "steel", sides=5)
    dish = m.group("Schuessel", pivot=(0, 4.4, -0.5))
    dish.cyl((0, 4.35, -0.5), (0.5, 0.3, 0.5), "orange", n=8)
    dish.lathe([(0, 0), (0.5, 0.06), (0.95, 0.28), (1.2, 0.6), (1.14, 0.62), (0.9, 0.34), (0.48, 0.14), (0, 0.1)],
               (0, 4.45, -0.42), "white", rot=(38, 0, 0), n=12)
    dish.tube([(0, 4.55, -0.38), (0, 5.02, 0.24)], 0.035, "steel", sides=5)
    dish.sphere((0, 5.04, 0.26), (0.22, 0.22, 0.22), "glow_cyan", n=8, rings=4)
    dish.torus((0, 4.84, 0.0), 2.3, 0.07, "glow_cyan", rot=(38, 0, 0), n=14, m=4)
    desk = m.group("Pult")
    console(m, desk, (0, 0.3, 1.45), width=1.3)
    marks(m, (0, 0.95, 1.7))
    lamp(m, (1.35, 2.55, 0.9), post_from=0.3)
    col_box(m, "Kabine", (0, 1.15, -0.4), (2.7, 2.3, 2.3))
    col_box(m, "Sockel", (0, 0.15, 0), (3.6, 0.3, 3.6))
    col_box(m, "Mast", (0, 3.6, -0.5), (0.5, 2.6, 0.5))
    col_box(m, "Pult", (0, 0.95, 1.45), (1.3, 1.3, 0.6))
    return done(m)


def buffer_store():
    m = Model("Building_Buffer", BUILDINGS, "Pufferlager 4 x 4 m: Silo, Einlauftrichter oben (Port_In), Auslass an +x (Port_Out).")
    g = m.group("Silo")
    g.cyl((0, 0.15, 0), (3.8, 0.3, 3.8), "graphite", n=12)
    g.lathe([(0, 0.3), (1.66, 0.3), (1.66, 3.0), (1.42, 3.5), (0.85, 3.76), (0, 3.76)], (0, 0, 0), "white", n=12, bevel=0.04)
    for y in (0.9, 1.95, 3.0):
        hoop(g, y, 3.5)
    g.box((0, 1.75, 1.64), (0.34, 1.9, 0.1), "dark", bevel=0.02)
    g.box((0, 1.75, 1.67), (0.22, 1.75, 0.06), "glow_cyan", bevel=0.01)
    for s in (-1, 1):                                                       # ladder at the back
        g.box((s * 0.25, 1.9, -1.72), (0.06, 3.0, 0.06), "steel")
    for i in range(8):
        g.box((0, 0.6 + i * 0.38, -1.72), (0.5, 0.05, 0.05), "steel")
    funnel = m.group("Trichter")
    funnel.lathe([(0.34, 3.6), (0.34, 3.95), (0.82, 4.4), (0.82, 4.48), (0.72, 4.48), (0.28, 4.02), (0, 4.02)],
                 (0, 0, -0.6), "orange", n=10, bevel=0.02)
    funnel.torus((0, 4.47, -0.6), 1.7, 0.07, "glow_cyan", n=12, m=4)
    out = m.group("Auslass")
    out.box((1.72, 1.0, 0), (0.56, 0.7, 1.0), "steel", bevel=0.05)
    out.box((1.98, 1.0, 0), (0.04, 0.42, 0.7), "glow_orange", bevel=0.01)
    out.box((1.72, 1.4, 0), (0.6, 0.12, 1.1), "orange", bevel=0.03)
    desk = m.group("Pult")
    console(m, desk, (1.15, 0.3, 1.55), width=0.9)
    marks(m, (1.15, 0.95, 1.8), step=0.26)
    lamp(m, (-1.4, 2.5, 1.4), post_from=0.3)
    socket(m, "Port_In", (0, 4.8, -0.6))
    socket(m, "Port_Out", (2.3, 1.0, 0))
    col_box(m, "Silo", (0, 1.9, 0), (3.3, 3.8, 3.3))
    col_box(m, "Sockel", (0, 0.15, 0), (3.7, 0.3, 3.7))
    col_box(m, "Trichter", (0, 4.1, -0.6), (1.4, 0.8, 1.4))
    col_box(m, "Auslass", (1.72, 1.0, 0), (0.56, 0.9, 1.0))
    col_box(m, "Pult", (1.15, 0.95, 1.55), (0.9, 1.3, 0.6))
    return done(m)


def teleporter():
    m = Model("Building_Teleporter", BUILDINGS, "Feldteleporter 4 x 4 m: zwei gebogene Arme um eine runde Plattform (Ankunft in der Mitte).")
    g = m.group("Plattform")
    g.lathe([(0, 0), (1.9, 0), (1.9, 0.16), (1.62, 0.3), (0, 0.3)], (0, 0, 0), "graphite", n=16, bevel=0.02)
    g.torus((0, 0.24, 0), 3.5, 0.12, "orange", n=16, m=4)
    for i in range(8):
        a = math.radians(i * 45 + 22.5)
        g.box((math.cos(a) * 1.45, 0.305, math.sin(a) * 1.45), (0.3, 0.02, 0.1), "white", rot=(0, -math.degrees(a), 0))
    field = m.group("Feld", pivot=(0, 0.31, 0))
    field.cyl((0, 0.31, 0), (2.5, 0.02, 2.5), "glow_cyan", n=16)
    field.torus((0, 0.33, 0), 2.9, 0.07, "glow_mint", n=16, m=4)
    for i, s in enumerate((-1, 1)):
        arm = m.group("Arm%d" % i)
        path = [(s * 1.62, 0.25, -0.45), (s * 1.8, 1.1, -0.55), (s * 1.74, 2.05, -0.4), (s * 1.38, 2.85, -0.12), (s * 0.78, 3.3, 0.12)]
        arm.tube(path, 0.17, "white", sides=8)
        inner = [(p[0] - s * 0.15, p[1], p[2] + 0.08) for p in path[1:]]
        arm.tube(inner, 0.05, "glow_cyan", sides=5)
        arm.box((s * 1.6, 0.5, -0.45), (0.5, 0.7, 0.75), "orange", bevel=0.08)
        arm.box((s * 1.6, 0.9, -0.45), (0.56, 0.1, 0.8), "graphite", bevel=0.03)
        arm.sphere((s * 0.7, 3.34, 0.14), (0.36, 0.36, 0.36), "glow_cyan", n=8, rings=4)
        arm.torus((s * 0.92, 3.22, 0.07), 0.5, 0.08, "orange", rot=(0, 0, s * 55), n=10, m=4)
        col_box(m, "Arm%d" % i, (s * 1.65, 1.2, -0.45), (0.5, 2.4, 0.75))
    desk = m.group("Pult")
    console(m, desk, (1.3, 0.0, 1.5), width=0.8)
    lamp(m, (-1.5, 1.7, 1.5), post_from=0.0)
    socket(m, "Ankunft", (0, 0.3, 0))
    col_box(m, "Plattform", (0, 0.15, 0), (3.5, 0.3, 3.5))
    col_box(m, "Pult", (1.3, 0.65, 1.5), (0.8, 1.3, 0.6))
    return done(m)


def depot():
    m = Model("Building_Depot", BUILDINGS, "Roboterdepot 6 x 6 m: drei offene Wartungsbuchten nach vorn, Warnstreifen, Ladearme.")
    W, D, H = 6.0, 6.0, 3.8
    g = m.group("Halle")
    g.box((0, 0.05, 0), (W - 0.04, 0.1, D - 0.04), "graphite", bevel=0.02)
    g.box((0, H / 2, -2.75), (W - 0.1, H, 0.4), "white", bevel=0.05)
    posts_x = (-2.85, -0.95, 0.95, 2.85)
    for i, x in enumerate(posts_x):
        outer = i in (0, 3)
        g.box((x, H / 2, -0.55), (0.24 if outer else 0.2, H, 4.0), "white", bevel=0.04)
        g.box((x, 0.6, 1.6), (0.34, 1.2, 0.34), "orange", bevel=0.05)
        col_box(m, "Wand%d" % i, (x, H / 2, -0.55), (0.3, H, 4.0))
    g.box((0, H + 0.12, -0.5), (W, 0.36, 5.0), "steel", bevel=0.06)
    g.box((0, H + 0.36, -1.2), (W - 1.0, 0.2, 2.6), "white", bevel=0.05)
    g.hazard((0, H - 0.2, 2.01), W - 0.2, 0.36, stripes=10)
    g.box((0, H - 0.5, 1.9), (W - 0.3, 0.06, 0.1), "glow_cyan", bevel=0.01)
    for i in range(3):
        x = -1.9 + i * 1.9
        g.cyl((x, 0.11, -0.4), (1.5, 0.03, 1.5), "teal", n=10)
        g.torus((x, 0.12, -0.4), 1.6, 0.07, "glow_cyan", n=12, m=4)
        g.hazard((x, 0.105, 1.75), 1.6, 0.4, rot=(-90, 0, 0), stripes=4, depth=0.02)
        g.box((x, 2.3, -2.5), (1.2, 0.5, 0.12), "dark", bevel=0.02)
        g.box((x, 2.3, -2.44), (1.0, 0.36, 0.04), "glow_mint", bevel=0.01)
        arm = m.group("Ladearm%d" % i, pivot=(x, 3.2, -2.3))
        arm.sphere((x, 3.2, -2.3), (0.34, 0.34, 0.34), "orange", n=8, rings=4)
        arm.tube([(x, 3.2, -2.3), (x, 3.0, -1.4), (x, 2.3, -0.9)], 0.08, "steel", sides=6)
        arm.sphere((x, 2.3, -0.9), (0.22, 0.22, 0.22), "glow_orange", n=8, rings=4)
    desk = m.group("Pult")
    console(m, desk, (2.35, 0.1, 2.5), width=0.9)
    marks(m, (2.35, 0.75, 2.75), step=0.26)
    lamp(m, (-2.6, H + 0.75, 1.7), post_from=H + 0.3)
    col_box(m, "Rueckwand", (0, H / 2, -2.75), (W - 0.1, H, 0.4))
    col_box(m, "Dach", (0, H + 0.12, -0.5), (W, 0.36, 5.0))
    col_box(m, "Boden", (0, -0.2, 0), (W, 0.6, D))
    col_box(m, "Pult", (2.35, 0.75, 2.5), (0.9, 1.3, 0.6))
    return done(m)


def pump_hub():
    m = Model("Building_PumpHub", BUILDINGS, "Pumpwerk 4 x 4 m: Kessel, geflanschte Leitung vorn, Ventilrad (Teil Ventilrad, Achse z).")
    cz = -0.5
    g = m.group("Kessel")
    g.box((0, 0.12, 0), (3.8, 0.24, 3.8), "graphite", bevel=0.05)
    g.lathe([(0, 0.24), (1.2, 0.24), (1.34, 0.6), (1.34, 2.4), (1.08, 2.95), (0.5, 3.24), (0, 3.24)], (0, 0, cz), "white", n=12, bevel=0.04)
    for y in (0.85, 2.2):
        hoop(g, y, 2.86, centre=(0, cz))
    g.cyl((0, 3.34, cz), (0.6, 0.24, 0.6), "steel", n=8)
    g.cyl((0, 3.5, cz), (0.9, 0.08, 0.9), "orange", n=8)
    g.cyl((0, 2.0, cz + 1.33), (0.56, 0.08, 0.56), "dark", rot=(90, 0, 0), n=10)
    g.cyl((0, 2.0, cz + 1.36), (0.44, 0.04, 0.44), "glow_cyan", rot=(90, 0, 0), n=10)
    for s in (-1, 1):
        g.tube([(s * 1.0, 3.0, cz), (s * 1.55, 2.9, cz), (s * 1.6, 0.6, cz), (s * 1.6, 0.4, cz + 0.6)], 0.11, "turquoise", sides=6)
    pipe = m.group("Leitung")
    pipe.tube([(-1.9, 1.0, 1.0), (1.9, 1.0, 1.0)], 0.22, "steel", sides=8)
    for x in (-1.84, -0.6, 0.6, 1.84):
        pipe.cyl((x, 1.0, 1.0), (0.66, 0.12, 0.66), "orange", rot=(0, 0, 90), n=8)
    pipe.tube([(0, 1.0, 1.0), (0, 1.0, 0.75)], 0.18, "steel", sides=8)
    for x in (-1.3, 1.3):
        pipe.box((x, 0.5, 1.0), (0.3, 0.56, 0.5), "graphite", bevel=0.04)
    wheel = m.group("Ventilrad", pivot=(0, 1.0, 1.32))
    wheel.torus((0, 1.0, 1.32), 0.72, 0.08, "red", rot=(90, 0, 0), n=12, m=4)
    for a in (0, 60, 120):
        wheel.box((0, 1.0, 1.32), (0.62, 0.05, 0.05), "red", rot=(0, 0, a))
    wheel.cyl((0, 1.0, 1.28), (0.14, 0.16, 0.14), "steel", rot=(90, 0, 0), n=6)
    desk = m.group("Pult")
    console(m, desk, (1.3, 0.24, 1.6), width=0.9)
    marks(m, (1.3, 0.9, 1.85), step=0.26)
    lamp(m, (-1.5, 2.5, 1.6), post_from=0.24)
    col_box(m, "Kessel", (0, 1.75, cz), (2.7, 3.5, 2.7))
    col_box(m, "Sockel", (0, 0.12, 0), (3.8, 0.24, 3.8))
    col_box(m, "Leitung", (0, 0.8, 1.0), (3.8, 0.9, 0.6))
    col_box(m, "Pult", (1.3, 0.9, 1.6), (0.9, 1.3, 0.5))
    return done(m)


def sorter():
    m = Model("Building_Sorter", BUILDINGS, "Sortierer 4 x 4 m: Sortiertrommel (Teil Trommel, Achse x) auf Sockel, Einlass oben (Port_In), zwei Ausgänge.")
    g = m.group("Sockel")
    g.box((0, 0.1, 0), (3.8, 0.2, 3.5), "graphite", bevel=0.05)
    g.box((0, 0.65, -0.15), (3.3, 0.9, 2.7), "white", bevel=0.1)
    g.box((0, 1.14, -0.15), (3.4, 0.12, 2.8), "orange", bevel=0.03)
    for s in (-1, 1):
        g.box((s * 1.3, 1.65, -0.15), (0.34, 1.0, 1.7), "graphite", bevel=0.06)
        g.box((s * 1.48, 1.0, -0.15), (0.04, 0.3, 1.6), "glow_cyan", bevel=0.01)
    drum = m.group("Trommel", pivot=(0, 2.05, -0.15))
    drum.cyl((0, 2.05, -0.15), (1.8, 2.2, 1.8), "white", rot=(0, 0, 90), n=12)
    for x in (-0.8, 0.8):
        drum.cyl((x, 2.05, -0.15), (1.92, 0.16, 1.92), "orange", rot=(0, 0, 90), n=12)
    drum.cyl((0, 2.05, -0.15), (1.86, 0.34, 1.86), "glow_cyan", rot=(0, 0, 90), n=12)
    for a in range(0, 360, 60):
        r = math.radians(a)
        drum.box((0.42, 2.05 + math.cos(r) * 0.9, -0.15 + math.sin(r) * 0.9), (0.5, 0.1, 0.24), "graphite", rot=(a, 0, 0), bevel=0.02)
    funnel = m.group("Einlass")
    funnel.lathe([(0.3, 2.9), (0.3, 3.12), (0.78, 3.62), (0.78, 3.7), (0.68, 3.7), (0.24, 3.22), (0, 3.22)], (0, 0, -0.15), "orange", n=10, bevel=0.02)
    funnel.torus((0, 3.69, -0.15), 1.62, 0.07, "glow_cyan", n=12, m=4)
    funnel.box((0, 2.95, -0.15), (0.9, 0.2, 0.9), "graphite", bevel=0.05)
    for i, (s, tip) in enumerate(((-1, "copper"), (1, "titanium"))):
        chute = m.group("Ausgang%d" % i)
        chute.box((s * 1.45, 1.0, 1.25), (1.0, 0.1, 0.8), "steel", rot=(0, 0, -s * 30), bevel=0.02)
        for dz in (-0.4, 0.4):
            chute.box((s * 1.45, 1.1, 1.25 + dz), (1.0, 0.24, 0.06), "steel", rot=(0, 0, -s * 30), bevel=0.01)
        chute.box((s * 1.78, 0.5, 1.25), (0.36, 0.6, 0.9), tip, bevel=0.06)
        chute.box((s * 1.78, 0.84, 1.25), (0.4, 0.08, 0.94), "glow_orange" if s < 0 else "glow_cyan", bevel=0.01)
        col_box(m, "Ausgang%d" % i, (s * 1.6, 0.7, 1.25), (0.7, 1.2, 0.9))
    desk = m.group("Pult")
    console(m, desk, (0, 0.2, 1.5), width=1.1)
    lamp(m, (1.5, 2.9, -1.3), post_from=1.2)
    socket(m, "Port_In", (0, 4.0, -0.15))
    col_box(m, "Sockel", (0, 0.6, -0.15), (3.4, 1.2, 2.8))
    col_box(m, "Trommel", (0, 2.1, -0.15), (2.9, 1.9, 1.9))
    col_box(m, "Einlass", (0, 3.35, -0.15), (1.4, 0.7, 1.4))
    col_box(m, "Pult", (0, 0.85, 1.5), (1.1, 1.3, 0.5))
    return done(m)


def hangar():
    m = Model("Building_Hangar", BUILDINGS, "Drohnenhangar 6 x 6 m: Kuppel mit beleuchteter Flugöffnung oben (Start), Landelichter am Rand.")
    g = m.group("Kuppel")
    g.lathe([(0, 0), (2.85, 0), (2.85, 0.45), (2.55, 1.75), (1.8, 2.4), (1.5, 2.4), (1.5, 1.25), (0, 1.25)], (0, 0, 0), "white", n=12, bevel=0.03)
    g.cyl((0, 1.27, 0), (2.9, 0.04, 2.9), "dark", n=12)
    g.torus((0, 0.45, 0), 5.8, 0.16, "orange", n=16, m=4)
    g.torus((0, 1.76, 0), 5.16, 0.1, "graphite", n=16, m=4)
    for i in range(6):
        a = math.radians(i * 60 + 30)
        g.box((math.cos(a) * 2.72, 1.1, math.sin(a) * 2.72), (0.16, 1.2, 0.5), "graphite", rot=(0, 90 - math.degrees(a), 0), bevel=0.04)
    opening = m.group("Flugoeffnung", pivot=(0, 2.42, 0))
    opening.torus((0, 2.42, 0), 3.5, 0.2, "glow_cyan", n=16, m=4)
    opening.torus((0, 1.5, 0), 2.9, 0.1, "glow_mint", n=16, m=4)
    lights = m.group("Landelicht", pivot=(0, 2.2, 0))
    for i in range(6):
        a = math.radians(i * 60)
        lights.sphere((math.cos(a) * 2.2, 2.14, math.sin(a) * 2.2), (0.26, 0.26, 0.26), "glow_orange", n=8, rings=4)
        lights.cyl((math.cos(a) * 2.2, 2.02, math.sin(a) * 2.2), (0.34, 0.12, 0.34), "graphite", n=8)
    door = m.group("Tor")
    door.box((0, 0.85, 2.72), (1.5, 1.7, 0.3), "graphite", bevel=0.06)
    door.box((0, 0.8, 2.88), (1.1, 1.4, 0.04), "steel", bevel=0.02)
    door.box((0, 1.62, 2.88), (1.2, 0.08, 0.05), "glow_cyan", bevel=0.01)
    door.hazard((0, 0.15, 2.9), 1.5, 0.24, stripes=5)
    mast = m.group("Antenne")
    mast.cyl((-2.0, 2.3, -1.9), (0.1, 1.4, 0.1), "steel", n=6)
    mast.sphere((-2.0, 2.98, -1.9), (0.2, 0.2, 0.2), "glow_red", n=8, rings=4)
    desk = m.group("Pult")
    console(m, desk, (2.1, 0.0, 2.55), width=0.9)
    marks(m, (2.1, 0.65, 2.8), step=0.26)
    lamp(m, (-2.1, 1.9, 2.5), post_from=0.0)
    socket(m, "Start", (0, 2.7, 0))
    col_box(m, "Kuppel", (0, 1.2, 0), (5.0, 2.4, 5.0))
    col_box(m, "Sockel", (0, 0.25, 0), (5.7, 0.5, 5.7))
    col_box(m, "Pult", (2.1, 0.65, 2.55), (0.9, 1.3, 0.6))
    return done(m)


def sweeper():
    """Area sweeper: low and wide with a broad clearing blade (own silhouette instead of the mining mech)."""
    m = Model("Machine_AreaSweeper", MACHINES, "Flächenräumer 3 x 3 m: flacher Kettenträger mit breitem Räumschild (Teil Schild, Gelenk x) vorn (+z).")
    g = m.group("Rumpf")
    for s in (-1, 1):
        g.box((s * 1.1, 0.35, -0.2), (0.5, 0.5, 2.3), "dark", bevel=0.12)
        g.box((s * 1.1, 0.62, -0.2), (0.56, 0.1, 2.0), "graphite", bevel=0.03)
        for z in (-1.15, -0.2, 0.75):
            g.cyl((s * 1.1, 0.35, z), (0.56, 0.58, 0.56), "orange", rot=(0, 0, 90), n=8)
    g.box((0, 0.72, -0.25), (1.9, 0.6, 2.2), "white", bevel=0.12)
    g.box((0, 1.06, -0.25), (2.0, 0.1, 2.3), "orange", bevel=0.03)
    g.box((0, 1.3, -0.6), (1.3, 0.42, 1.1), "white", bevel=0.14)
    g.box((0, 1.34, -0.03), (1.0, 0.24, 0.06), "dark", bevel=0.02)
    for s in (-1, 1):
        g.sphere((s * 0.26, 1.34, 0.0), (0.2, 0.2, 0.08), "glow_mint", n=8, rings=4)
        g.box((s * 0.96, 0.8, -0.25), (0.04, 0.16, 1.7), "glow_cyan", bevel=0.01)
    g.box((0, 0.85, -1.4), (1.4, 0.5, 0.3), "graphite", bevel=0.06)
    for s in (-0.4, 0.4):
        g.cyl((s, 1.2, -1.4), (0.2, 0.3, 0.2), "steel", n=6)
    blade = m.group("Schild", pivot=(0, 0.6, 0.95))
    blade.prism(side_poly([(1.5, 0.02), (1.42, 0.5), (1.3, 0.95), (1.2, 0.95), (1.28, 0.5), (1.22, 0.1), (1.05, 0.02)]),
                (0, 0, 0), 3.0, "orange", rot=(0, 90, 0), bevel=0.02)
    blade.hazard((0, 0.55, 1.455), 2.9, 0.3, rot=(-10, 0, 0), stripes=8)
    blade.box((0, 0.04, 1.3), (3.0, 0.08, 0.44), "steel", bevel=0.02)
    for s in (-1, 1):
        blade.box((s * 1.47, 0.5, 1.2), (0.06, 0.94, 0.6), "graphite", bevel=0.02)
        blade.tube([(s * 0.75, 0.75, 0.75), (s * 0.75, 0.5, 1.24)], 0.08, "steel", sides=6)
    status = m.group("Statusleuchte", pivot=(0.45, 1.72, -0.85))
    status.cyl((0.45, 1.58, -0.85), (0.06, 0.2, 0.06), "steel", n=5)
    status.ico((0.45, 1.72, -0.85), (0.18, 0.18, 0.18), "glow_mint")
    return done(m)


# ------------------------------------------------------------------ construction kit

PLATE = 0.3


def plate(m, name, w, d):
    g = m.group(name)
    g.box((0, -PLATE / 2, 0), (w, PLATE, d), "graphite", bevel=0.02)
    g.box((0, -0.024, 0), (w - 0.24, 0.045, d - 0.24), "white", bevel=0.01)
    n = int(round(w / 4))
    k = int(round(d / 4))
    for i in range(n):                                          # panel joints every 4 m and anti-slip bars
        for j in range(k):
            cx, cz = -w / 2 + 2 + i * 4, -d / 2 + 2 + j * 4
            for r in range(5):
                g.box((cx, -0.004, cz - 1.2 + r * 0.6), (2.6, 0.008, 0.08), "steel")
            for sx in (-1, 1):
                for sz in (-1, 1):
                    g.cyl((cx + sx * 1.6, -PLATE + 0.02, cz + sz * 1.6), (0.5, 0.04, 0.5), "glow_cyan", n=8)
    for i in range(1, n):
        g.box((-w / 2 + i * 4, -0.004, 0), (0.06, 0.008, d - 0.3), "graphite")
    for j in range(1, k):
        g.box((0, -0.004, -d / 2 + j * 4), (w - 0.3, 0.008, 0.06), "graphite")
    for s in (-1, 1):
        g.box((s * (w / 2 - 0.02), -PLATE / 2, 0), (0.05, 0.1, d - 0.4), "orange", bevel=0.01)
        g.box((0, -PLATE / 2, s * (d / 2 - 0.02)), (w - 0.4, 0.1, 0.05), "orange", bevel=0.01)
    col_box(m, "Platte", (0, -PLATE / 2, 0), (w, PLATE, d))


def kit_floor():
    m = Model("Kit_Floor", KIT, "Bodenplatte 4 x 4 m, 0,3 m stark, Oberseite bei y = 0.")
    plate(m, "Platte", 4, 4)
    return done(m)


def kit_platform():
    m = Model("Kit_Platform", KIT, "Plattform 8 x 8 m, 0,3 m stark, Oberseite bei y = 0.")
    plate(m, "Platte", 8, 8)
    return done(m)


def kit_stairs():
    m = Model("Kit_Stairs", KIT, "Treppe 2 x 6 m, 4 m Höhengewinn von -z (y = 0) nach +z (y = 4), 16 Stufen.")
    g = m.group("Treppe")
    steps, run, rise, w = 16, 6.0, 4.0, 2.0
    dz, dy = run / steps, rise / steps
    for i in range(steps):
        z = -run / 2 + (i + 0.5) * dz
        y = (i + 1) * dy
        g.box((0, y - 0.04, z), (w - 0.3, 0.08, dz + 0.02), "white", bevel=0.01)
        g.box((0, y - 0.005, z - dz / 2 + 0.05), (w - 0.3, 0.012, 0.06), "orange")
    for s in (-1, 1):
        x = s * (w / 2 - 0.08)
        g.prism(side_poly([(-3, 0), (3, 4), (3, 3.55), (-3, -PLATE)]), (x, 0, 0), 0.16, "graphite", rot=(0, 90, 0), bevel=0.01)
        for i in range(4):                                       # rail posts
            z = -2.6 + i * 1.75
            y = (z + 3) / run * rise
            g.box((x, y + 0.55, z), (0.07, 1.1, 0.07), "steel", bevel=0.01)
        g.prism(side_poly([(-2.75, 1.2), (2.9, 4.96), (2.9, 4.88), (-2.75, 1.12)]), (x, 0, 0), 0.08, "orange", rot=(0, 90, 0))
        g.prism(side_poly([(-2.75, 0.7), (2.9, 4.46), (2.9, 4.41), (-2.75, 0.65)]), (x, 0, 0), 0.05, "steel", rot=(0, 90, 0))
    g.box((0, 3.985, 2.9), (w - 0.3, 0.03, 0.16), "glow_cyan")
    col_hull(m, "Lauf", [(-3, 0), (3, 4), (3, 3.7), (-3, -PLATE)], 0, w)
    for s in (-1, 1):
        col_hull(m, "Wange%d" % (0 if s < 0 else 1), [(-3, 0), (3, 4), (3, 5.0), (-3, 1.2)], s * (w / 2 - 0.05), 0.1)
    return done(m)


def kit_ramp():
    m = Model("Kit_Ramp", KIT, "Rampe 4 x 8 m, 4 m Höhengewinn von -z (y = 0) nach +z (y = 4).")
    g = m.group("Rampe")
    w, run, rise = 4.0, 8.0, 4.0
    g.prism(side_poly([(-4, 0), (4, 4), (4, 4 - PLATE), (-4, -PLATE)]), (0, 0, 0), w, "graphite", rot=(0, 90, 0), bevel=0.02)
    slope = math.degrees(math.atan2(rise, run))
    length = math.hypot(run, rise)
    g.box((0, 2.012, 0), (w - 0.5, 0.03, length - 0.2), "white", rot=(-slope, 0, 0), bevel=0.01)
    for i in range(7):
        t = (i + 1) / 8
        g.box((0, t * rise + 0.03, -run / 2 + t * run), (w - 0.9, 0.03, 0.1), "steel", rot=(-slope, 0, 0))
    for i in range(3):                                           # chevrons
        t = 0.25 + i * 0.25
        for s in (-1, 1):
            g.box((s * 0.45, t * rise + 0.035, -run / 2 + t * run), (1.0, 0.03, 0.12), "glow_cyan", rot=(-slope, s * 35, 0))
    for s in (-1, 1):
        x = s * (w / 2 - 0.08)
        g.prism(side_poly([(-4, 0), (4, 4), (4, 4.25), (-4, 0.25)]), (x, 0, 0), 0.16, "orange", rot=(0, 90, 0), bevel=0.01)
    col_hull(m, "Lauf", [(-4, 0), (4, 4), (4, 4 - PLATE), (-4, -PLATE)], 0, w)
    return done(m)


def wall_panel(g, x0, x1, y0, y1, window=False):
    cx, cy, sx, sy = (x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0
    g.box((cx, cy, 0), (sx, sy, 0.22), "white", bevel=0.02)
    g.box((cx, y0 + min(0.25, sy / 2), 0), (sx, min(0.5, sy), 0.28), "graphite", bevel=0.02)
    if y1 > 3.9:
        g.box((cx, y1 - 0.15, 0), (sx, 0.3, 0.28), "orange", bevel=0.02)
    if window:
        g.box((cx, 2.3, 0), (sx - 1.2, 1.1, 0.26), "glass", bevel=0.02)
        g.box((cx, 1.68, 0), (sx - 1.0, 0.08, 0.3), "steel", bevel=0.01)
        g.box((cx, 2.92, 0), (sx - 1.0, 0.08, 0.3), "steel", bevel=0.01)


def kit_wall():
    m = Model("Kit_Wall", KIT, "Wand 4 x 4 m an einer Kante: Ursprung Kantenmitte am Boden, Länge entlang x.")
    g = m.group("Wand")
    wall_panel(g, -2, 2, 0, 4, window=True)
    for s in (-1, 1):
        g.box((s * 1.94, 2.0, 0), (0.12, 4.0, 0.3), "steel", bevel=0.02)
    g.box((0, 3.62, 0), (3.4, 0.06, 0.3), "glow_cyan", bevel=0.01)
    col_box(m, "Wand", (0, 2.0, 0), (4.0, 4.0, 0.3))
    return done(m)


def kit_doorframe():
    m = Model("Kit_DoorFrame", KIT, "Türrahmen 4 x 4 m an einer Kante, Öffnung 1,4 x 2,6 m in der Mitte.")
    g = m.group("Tuerrahmen")
    wall_panel(g, -2, -0.7, 0, 4)
    wall_panel(g, 0.7, 2, 0, 4)
    wall_panel(g, -0.7, 0.7, 2.6, 4)
    for s in (-1, 1):
        g.box((s * 1.94, 2.0, 0), (0.12, 4.0, 0.3), "steel", bevel=0.02)
        g.box((s * 0.76, 1.3, 0), (0.12, 2.6, 0.3), "orange", bevel=0.02)
    g.box((0, 2.66, 0), (1.64, 0.12, 0.3), "orange", bevel=0.02)
    g.box((0, 2.9, 0), (0.9, 0.1, 0.3), "glow_cyan", bevel=0.01)
    col_box(m, "Links", (-1.35, 2.0, 0), (1.3, 4.0, 0.3))
    col_box(m, "Rechts", (1.35, 2.0, 0), (1.3, 4.0, 0.3))
    col_box(m, "Sturz", (0, 3.3, 0), (1.4, 1.4, 0.3))
    return done(m)


def kit_railing():
    m = Model("Kit_Railing", KIT, "Geländer 4 x 1,1 m an einer Kante.")
    g = m.group("Gelaender")
    for x in (-1.9, -0.63, 0.63, 1.9):
        g.box((x, 0.55, 0), (0.09, 1.1, 0.09), "steel", bevel=0.01)
    g.box((0, 1.06, 0), (4.0, 0.09, 0.13), "orange", bevel=0.02)
    g.box((0, 0.6, 0), (3.9, 0.05, 0.06), "steel", bevel=0.01)
    g.box((0, 0.06, 0), (3.9, 0.12, 0.08), "graphite", bevel=0.01)
    for x in (-1.27, 0, 1.27):
        g.box((x, 0.35, 0), (1.05, 0.4, 0.03), "glass")
    col_box(m, "Gelaender", (0, 0.55, 0), (4.0, 1.1, 0.2))
    return done(m)


def kit_corner():
    m = Model("Kit_Corner", KIT, "Eckpfosten 0,3 x 0,3 x 1,1 m auf einer Rasterecke.")
    g = m.group("Eckpfosten")
    g.box((0, 0.5, 0), (0.22, 1.0, 0.22), "steel", bevel=0.03)
    g.box((0, 0.08, 0), (0.3, 0.16, 0.3), "graphite", bevel=0.02)
    g.box((0, 1.03, 0), (0.3, 0.1, 0.3), "orange", bevel=0.02)
    g.box((0, 1.085, 0), (0.16, 0.03, 0.16), "glow_cyan")
    col_box(m, "Pfosten", (0, 0.55, 0), (0.3, 1.1, 0.3))
    return done(m)


# The sorter (Building_Sorter) now comes from Tools/Blender/logistics/l02_sortierer.py (outlets A/B/C, ENTSCHEIDUNGEN.md #238);
# sorter() above stays for reference but is no longer exported here, so this kit never overwrites it.
MODELS = [workshop, survey, buffer_store, teleporter, depot, pump_hub, hangar, sweeper,
          kit_floor, kit_platform, kit_stairs, kit_ramp, kit_wall, kit_doorframe, kit_railing, kit_corner]


def copy_to_unity(names):
    """Copies the exported FBX files into the project (a .meta that is already there keeps its GUID)."""
    copied = []
    for name, info in sorted(names.items()):
        source = os.path.join(ph_lib.ROOT, "FBX", info["category"], name + ".fbx")
        target_dir = os.path.join(REPO, "Assets", "_Game", "Art", "Models", info["category"])
        if not os.path.exists(source):
            continue
        os.makedirs(target_dir, exist_ok=True)
        shutil.copyfile(source, os.path.join(target_dir, name + ".fbx"))
        copied.append(name)
    return copied


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    manifest_path = os.path.join(ph_lib.ROOT, "manifest_Buildings.json")
    manifest = {}
    if os.path.exists(manifest_path):
        with open(manifest_path, encoding="utf-8") as f:
            manifest = json.load(f)
    only = [a for a in args if a != "unity"]
    report = {"ok": [], "failed": {}}
    if only or "unity" not in args:
        for build in MODELS:
            try:
                INFO.clear()
                m = build()
                if only and m.name not in only:
                    continue
                m.export()
                manifest[m.name] = dict(INFO[m.name])
                report["ok"].append(m.name)
            except Exception:
                import traceback
                report["failed"][build.__name__] = traceback.format_exc()[-1800:]
        with open(manifest_path, "w", encoding="utf-8") as f:
            json.dump(manifest, f, indent=1, ensure_ascii=False, sort_keys=True)
    if "unity" in args:
        report["copied"] = copy_to_unity(manifest)
    print("PH_BUILDINGS_REPORT " + json.dumps(report, ensure_ascii=False))


main()
