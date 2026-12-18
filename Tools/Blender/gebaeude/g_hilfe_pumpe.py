"""Shared pieces of the rebuilt water buildings g07 Uferpumpe, g08 Schwimmpumpe and g09 Saugturm (gebaeude kit).

The water buildings carry TWO sets of moving parts:
  * the parts of Assets/_Game/Buildings/PumpRig.cs (pump_kit.py, MOTION CONTRACT): Schwungrad{i}, Kolben{i}, Pleuel{i},
    Turbine{i}, Kuehlluefter{i}, Warnleuchte, Regler/Reglerarm{i}, Schlauchtrommel, Ventilrad{i}, Zeiger{i}, Fuellstand,
    Stelze{i}, Saugrohr{i}, Saugkopf, Saugarm, Ausleger. They are plain parts here (r.part) and never enter the motion
    table, so PumpRig and BuildingRig never move the same transform;
  * everything else moves through the kit's motion table (r.moving) and BuildingRig signals.

The crankshaft (webs, pins, counterweights) is drawn into Schwungrad0: PumpRig turns the flywheel by the crank angle about
x, so the pins run exactly under the big ends of the rods (Pleuel) it swings.

Runtime additions to the kit, made here so the kit files stay untouched (only for the Blender process that imports this):
  * the signal "fill" (BuildingRig.Fill) is allowed in r.moving;
  * G.shots draws a simple water plane for buildings that registered one and poses the PumpRig parts for the working
    pictures ("arbeit_");
  * Building.write_to adds the PumpRig numbers ("rig") and the list of PumpRig parts ("pump_rig") to the manifest.
"""
import json
import math

import bpy
from mathutils import Matrix, Quaternion, Vector

import gebaeude_kit as G
from gebaeude_kit import K, PLAN, Pen, X, Y, Z, axis_frame, bone_frame, outline, rounded_path, trs  # noqa: F401

# ------------------------------------------------------------------ kit additions (runtime only)
if "fill" not in G.SIGNALS:
    G.SIGNALS = G.SIGNALS + ("fill",)

K.PALETTE.update({
    "glow_water": (G.hexc("#5CD6FF"), K.CRYSTAL),
    "water_dark": (G.hexc("#1D6E9E"), K.GLASS),
    "pontoon": (G.hexc("#F2C230"), K.PAINTED),
    "pontoon_dark": (G.hexc("#C99A1E"), K.PAINTED),
    "mint": (G.hexc("#5FC9A0"), K.PAINTED),
    "dial_green": (G.hexc("#57B95A"), K.PAINTED),
    "dial_red": (G.hexc("#D9452B"), K.PAINTED),
})

PUMP_PREFIXES = ("Schwungrad", "Kolben", "Pleuel", "Turbine", "Kuehlluefter", "Ventilrad", "Zeiger", "Stelze", "Saugrohr", "Reglerarm")
PUMP_NAMES = ("Warnleuchte", "Regler", "Schlauchtrommel", "Fuellstand", "Schwimmer", "Ausleger", "Saugkopf", "Saugarm")
EXTRAS = {}       # building name -> {"water": [(x0, x1, z0, z1, y)], "pose": callable(r), "rig": {...}}


def register(name, rig, water=(), pose=None):
    EXTRAS[name] = {"rig": rig, "water": list(water), "pose": pose}


def pump_parts(r):
    out = []
    for p in r.parts:
        n = p.name
        if n in PUMP_NAMES or any(n.startswith(k) and n[len(k):].isdigit() for k in PUMP_PREFIXES):
            out.append(n)
    return out


_shots = G.shots


def _water_plane(x0, x1, z0, z1, y):
    mesh = bpy.data.meshes.new("PreviewWater")
    mesh.from_pydata([K.B((x0, y, z0)), K.B((x1, y, z0)), K.B((x1, y, z1)), K.B((x0, y, z1))], [], [(0, 1, 2, 3)])
    o = bpy.data.objects.new("PreviewWater", mesh)
    bpy.context.scene.collection.objects.link(o)
    mat = bpy.data.materials.get("PreviewWater") or bpy.data.materials.new("PreviewWater")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.03, 0.22, 0.42, 1)
    bsdf.inputs["Roughness"].default_value = 0.3
    bsdf.inputs["Alpha"].default_value = 0.82
    bsdf.inputs["Specular IOR Level"].default_value = 0.15
    try:
        mat.surface_render_method = 'BLENDED'
    except AttributeError:
        pass
    mesh.materials.append(mat)
    return o


def shots(r, folder, views, size=(1280, 720), tag=""):
    ex = EXTRAS.get(r.name, {})
    made = [_water_plane(*w) for w in ex.get("water", ())]
    if tag == "arbeit_" and ex.get("pose"):
        ex["pose"](r)
    try:
        return _shots(r, folder, views, size, tag)
    finally:
        for o in made:
            bpy.data.objects.remove(o)
        if tag == "arbeit_":
            for p in r.parts:
                p.obj.scale = (1, 1, 1)
            bpy.context.view_layer.update()


G.shots = shots

_write_to = G.Building.write_to


def write_to(self, module, out=None):
    fbx, path = _write_to(self, module, out)
    ex = EXTRAS.get(self.name)
    if ex:
        with open(path, encoding="utf-8") as fh:
            entry = json.load(fh)
        entry["rig"] = ex["rig"]
        entry["pump_rig"] = pump_parts(self)
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(entry, fh, indent=1, ensure_ascii=False)
            fh.write("\n")
    return fbx, path


G.Building.write_to = write_to


# ------------------------------------------------------------------ PumpRig pose for the working pictures
def rig_pose(r, rig, crank=70.0, fill=0.6, legs=0.0, telescope=0.0, yaw=0.0, effort=1.0, speed=1.0):
    """Poses the PumpRig parts as PumpRig.Step would (crank angle in degrees). Call after r.signals(...)."""
    names = {p.name: p for p in r.parts}
    c, l = rig.get("crank", 0.0), rig.get("rod", 0.0)
    spin = crank * 3.2

    def turn(name, axis, deg):
        if name in names:
            names[name].obj.rotation_quaternion = Quaternion(K.B_axis(axis), math.radians(-deg))

    def lift(name, dy):
        if name in names:
            o = names[name].obj
            o.location = o.location + K.B((0, dy, 0))

    def row(prefix):
        i = 0
        while f"{prefix}{i}" in names:
            yield i, f"{prefix}{i}"
            i += 1

    for i, n in row("Schwungrad"):
        turn(n, X, crank)
    for i, n in row("Kolben"):
        a = math.radians(crank + (180 if i % 2 else 0))
        side = c * math.sin(a)
        rod_deg = -math.degrees(math.asin(max(-1, min(1, side / l)))) if l else 0
        h = c * math.cos(a) + math.sqrt(max(0, l * l - side * side))
        lift(n, h - ((-c if i % 2 else c) + l))
        turn(f"Pleuel{i}", X, rod_deg)
    for i, n in row("Turbine"):
        turn(n, Y, spin)
    for i, n in row("Kuehlluefter"):
        turn(n, Y, -spin * 1.7)
    turn("Saugkopf", Y, spin * 0.25)
    turn("Warnleuchte", Y, spin * 0.5)
    turn("Regler", Y, spin * 0.6)
    swing = 6 + 40 * min(1, effort * max(0.2, speed) / 2.5 + effort * 0.45)
    for i, n in row("Reglerarm"):
        turn(n, Z, -swing if i % 2 == 0 else swing)
    for i, n in row("Ventilrad"):
        turn(n, Z, (1 if i % 2 == 0 else -1) * 300)
    for i, n in row("Zeiger"):
        v = fill if i == 1 else min(1, speed / 2.5) * effort if i == 2 else effort * 0.82
        turn(n, Z, 120 - 240 * v)
    if "Fuellstand" in names:
        names["Fuellstand"].obj.scale = (1, 1, max(0.02, fill))
    s = legs * legs * (3 - 2 * legs)
    for i, n in row("Stelze"):
        turn(n, X, (180 if names[n].pivot[2] > 0 else -180) * s)
    turn("Schlauchtrommel", X, legs * -220 + math.sin(math.radians(crank)) * 3 * effort)
    for i, n in row("Saugrohr"):
        lift(n, -rig.get("telescope", 0.0) * telescope)
    turn("Ausleger", Y, yaw)
    turn("Saugarm", X, 24)
    bpy.context.view_layer.update()


# ------------------------------------------------------------------ small helpers
def side_pen(part, x=0.0, inside=False):
    """Pen with (u, v, w) = (z, y, x): outlines drawn in the z-y plane, extruded along x."""
    return Pen(part, bone_frame((x, 0, 0), Z, Y, X), inside)


def plan_pen(part, y=0.0, inside=False):
    """Pen with (u, v, w) = (x, z, y): outlines drawn in the x-z plane, extruded along y."""
    return Pen(part, Matrix.Translation((0, y, 0)) @ PLAN, inside)


def front_pen(part, z=0.0, inside=False):
    """Pen with (u, v, w) = (x, y, z)."""
    return Pen(part, Matrix.Translation((0, 0, z)), inside)


def arc(c, r, a0, a1, steps):
    return [(c[0] + r * math.cos(math.radians(a0 + (a1 - a0) * k / steps)), c[1] + r * math.sin(math.radians(a0 + (a1 - a0) * k / steps)))
            for k in range(steps + 1)]


def pipe(pen, pts, r, color="aqua", bend=None, flanges=True, lv=2, n=16, flange_color="graphite"):
    """Round pipe through the points with rounded bends and (optionally) bolted flanges at both ends."""
    lod = pen.lod
    if lod > lv:
        return
    seg = G.segments(n, r)
    seg = seg if lod == 0 else max(6, seg * 2 // 3) if lod == 1 else max(5, seg // 2)
    path = rounded_path([tuple(pen.at(p)) for p in pts], bend if bend is not None else r * 2.4, 6 if lod == 0 else 3 if lod == 1 else 1)
    pen.p.add(K.geo_sweep(path, K.circle(r, seg)), None, color, keep=True)
    if flanges:
        for end, nxt in ((pts[0], pts[1]), (pts[-1], pts[-2])):
            flange(pen, end, Vector(nxt) - Vector(end), r, flange_color, lv=min(lv, 1))


def flange(pen, pos, axis, r, color="graphite", lv=1, bolts=6):
    a = Vector(axis).normalized()
    t = max(0.03, r * 0.32)
    pen.tube(tuple(Vector(pos) - a * 0.004), tuple(Vector(pos) + a * t), r * 1.42, color, 16, lv=lv)
    pen.screws(tuple(Vector(pos) + a * t), tuple(a), r * 1.15, bolts, max(0.012, r * 0.13))


def collar(pen, c, axis, r, w, color="safety", lv=1):
    """Raised band around a pipe or column of radius r."""
    a = Vector(axis).normalized()
    pen.lathe(tuple(Vector(c) - a * w / 2), axis, [(r * 0.98, 0), (r + 0.025, 0.006), (r + 0.025, w - 0.006), (r * 0.98, w)], color, 20, lv=lv)


# ------------------------------------------------------------------ crank engine (PumpRig: Schwungrad0, Kolben{i}, Pleuel{i})
def crank_engine(r, body, shaft, xs, crank, rod, fly, bore=0.17, cyl_color="aqua", frame="graphite", spokes=6, rockers=True,
                 pan=True, ends=None, floor=None):
    """
    Open vertical engine. Crankshaft along x at (y, z) = shaft, one cylinder per x in xs, flywheel fly = (x, radius, width).
    Rest pose = crank angle 0: even pistons at the top, odd ones at the bottom, rods vertical. The crankshaft is part of
    Schwungrad0 so its pins follow the big ends exactly. Returns (head top y, cylinder top y).
    `ends` = (x0, x1) of the bed plate (default: around the cylinders).
    """
    sy, sz = shaft
    fx, fr, fw = fly
    pen = Pen(body)
    top = sy + crank + rod
    low = sy - crank + rod
    cyl0 = top + 0.18
    cyl1 = cyl0 + 2 * crank + 0.3
    head = cyl1 + 0.09
    x0, x1 = ends if ends else (min(xs) - 0.36, max(xs) + 0.36)
    xm = (x0 + x1) / 2
    shaft_r = 0.06
    # ---- bed plate and open oil pan below the crank
    bed = sy - crank - 0.16
    if pan:
        f0 = bed - 0.18 if floor is None else floor
        pen.box((xm, (bed + f0) / 2, sz), (x1 - x0, bed - f0, 0.84), frame, bevel=0.035, lv=2)
        pen.box((xm, bed + 0.005, sz), (x1 - x0 - 0.08, 0.02, 0.6), "graphite_dark", bevel=0.0, lv=1)
        for s in (-1, 1):
            pen.box((xm, bed - 0.06, sz + s * 0.415), (x1 - x0 - 0.1, 0.05, 0.02), "safety", bevel=0.0, lv=1)
            pen.box((xm, (bed + f0) / 2 - 0.02, sz + s * 0.413), (x1 - x0 - 0.3, max(0.02, bed - f0 - 0.16), 0.02), "graphite_dark", bevel=0.0, lv=0)
        pen.bolts([(x, bed, sz + s * 0.36) for x in (x0 + 0.08, x1 - 0.08) for s in (-1, 1)], Y, 0.022)
    # ---- main bearings: pedestals between the throws and at both ends
    peds = [x0 + 0.1, x1 - 0.1] + [(a + b) / 2 for a, b in zip(xs, xs[1:])]
    for x in peds:
        pen.box((x, (bed + sy - 0.07) / 2, sz), (0.1, sy - 0.07 - bed, 0.26), frame, bevel=0.015, lv=1)
        pen.ring((x - 0.055, sy, sz), X, shaft_r * 1.18, 0.115, 0, 0.11, "safety", 20, lv=1)
        pen.screws((x + 0.055, sy, sz), X, 0.09, 4, 0.016)
    # ---- A-frames, guides, cylinders
    for i, x in enumerate(xs):
        for s in (-1, 1):
            a, b = (x, bed, sz + s * 0.36), (x, cyl0, sz + s * 0.22)
            _beam(pen, a, b, 0.08, 0.07, frame)
            pen.tube((x, low - 0.06, sz + s * 0.15), (x, cyl0 + 0.01, sz + s * 0.15), 0.022, "chrome", 8, lv=1)
            pen.box((x, low - 0.06, sz + s * 0.22), (0.07, 0.04, 0.12), frame, bevel=0.0, lv=1)
        pen.box((x, cyl0 + 0.0, sz), (0.34, 0.04, 0.5), frame, bevel=0.01, lv=2)
        # cylinder with ribs, head and bolts
        pen.lathe((x, cyl0, sz), Y, [(bore * 1.1, 0), (bore * 1.1, 0.04), (bore, 0.05), (bore, cyl1 - cyl0 - 0.03), (bore * 1.12, cyl1 - cyl0 - 0.02),
                                    (bore * 1.12, cyl1 - cyl0)], cyl_color, 22, lv=2)
        for k in range(3):
            y = cyl0 + 0.12 + k * (cyl1 - cyl0 - 0.2) / 2
            pen.ring((x, y, sz), Y, bore * 0.99, bore * 1.18, 0, 0.035, "hull_shade", 22, lv=1)
        pen.lathe((x, cyl1, sz), Y, [(bore * 1.25, 0), (bore * 1.25, 0.06), (bore * 1.1, 0.09), (0, 0.09)], "graphite", 22, lv=2)
        pen.screws((x, cyl1 + 0.06, sz), Y, bore * 1.13, 8, 0.016)
        pen.ring((x, cyl0 - 0.002, sz), Y, bore * 0.38, bore * 0.6, -0.028, 0.0, "iron", 14, lv=0)    # gland
        if rockers:
            # rocker pedestal, valve springs; the lever itself moves (Kipphebel{i})
            pen.box((x, head + 0.035, sz), (0.08, 0.07, 0.06), "graphite_dark", bevel=0.0, lv=1)
            for s in (-1, 1):
                pen.box((x + s * 0.045, head + 0.085, sz), (0.02, 0.07, 0.05), "graphite_dark", bevel=0.0, lv=0)
            for s in (-1, 1):
                pen.tube((x, head, sz + s * 0.15), (x, head + 0.025, sz + s * 0.15), 0.032, "iron", 10, lv=0)
                pen.tube((x, head + 0.025, sz + s * 0.15), (x, head + 0.035, sz + s * 0.15), 0.024, "chrome", 8, lv=0)
            py = head + 0.105
            k = r.moving(f"Kipphebel{i}", (x, py, sz), body, "Turn", X, 9 if i % 2 == 0 else -9, "swing",
                         "rocker arm on the cylinder head nods with the stroke")
            q = Pen(k)
            q.box((x, py, sz), (0.05, 0.04, 0.34), "safety", bevel=0.0, lv=1)
            q.tube((x - 0.045, py, sz), (x + 0.045, py, sz), 0.024, "chrome", 8, lv=0)
            for s in (-1, 1):
                q.tube((x, py - 0.02, sz + s * 0.15), (x, py - 0.036, sz + s * 0.15), 0.018, "iron", 6, lv=0)
    # ---- crossheads, rods
    for i, x in enumerate(xs):
        pin = top if i % 2 == 0 else low
        k = r.part(f"Kolben{i}", pivot=(x, pin, sz), parent=body)
        q = Pen(k)
        for s in (-1, 1):
            q.box((x + s * 0.07, pin, sz), (0.04, 0.16, 0.22), "safety", bevel=0.0, lv=1)
        q.box((x, pin + 0.085, sz), (0.18, 0.05, 0.22), "safety", bevel=0.01, lv=1)
        q.box((x, pin + 0.085, sz), (0.06, 0.055, 0.25), "chrome", bevel=0.0, lv=1)       # guide shoes
        q.tube((x - 0.095, pin, sz), (x + 0.095, pin, sz), 0.03, "chrome", 10, lv=1)
        q.tube((x, pin + 0.1, sz), (x, pin + 2 * crank + 0.28, sz), bore * 0.33, "chrome", 12, lv=2)
        q.ring((x, pin + 0.105, sz), Y, bore * 0.32, bore * 0.5, 0, 0.018, "graphite", 12, lv=0)
        c = r.part(f"Pleuel{i}", pivot=(x, pin, sz), parent=k)
        q = Pen(c)
        q.ring((x - 0.035, pin, sz), X, 0.0345, 0.058, 0, 0.07, "iron", 14, lv=1)
        q.ring((x - 0.04, pin - rod, sz), X, 0.058, 0.098, 0, 0.08, "iron", 16, lv=1)
        _beam(q, (x, pin - 0.05, sz), (x, pin - rod + 0.09, sz), 0.05, 0.075, "chrome")
        q.box((x, pin - rod - 0.112, sz), (0.08, 0.028, 0.12), "graphite", bevel=0.0, lv=0)     # cap of the big end
        q.screws((x, pin - rod - 0.126, sz), Y, 0.04, 2, 0.012, phase=0.0)
    # ---- crankshaft and flywheel: Schwungrad0 (pivot on the shaft at the flywheel)
    fw_part = r.part("Schwungrad0", pivot=(fx, sy, sz), parent=body)
    q = Pen(fw_part)
    lo_x, hi_x = min(x0 + 0.02, fx - fw * 0.8), max(x1 - 0.02, fx + fw * 0.8)
    # the main shaft is interrupted at every crank throw so the big ends pass freely
    cuts = sorted(xs)
    edges = [lo_x] + [v for x in cuts for v in (x - 0.09, x + 0.09)] + [hi_x]
    for k in range(0, len(edges), 2):
        if edges[k + 1] > edges[k] + 0.005:
            q.tube((edges[k], sy, sz), (edges[k + 1], sy, sz), shaft_r, "chrome", 12, lv=2)
    web = side_pen(fw_part)
    for i, x in enumerate(xs):
        s = 1 if i % 2 == 0 else -1
        shape = outline((0, 0, 0.1), (0, s * crank, 0.082), step=(20, 40, 60)[q.lod])
        cw = [(0.2 * math.sin(math.radians(a)), -s * 0.2 * math.cos(math.radians(a))) for a in range(-55, 56, (11, 22, 55)[q.lod])]
        shape = outline(*([(u, v + sy) for u, v in shape] + [(u, v + sy) for u, v in cw]), step=30)
        shape = [(u + sz, v) for u, v in shape]
        for a, b in ((x - 0.125, x - 0.07), (x + 0.07, x + 0.125)):
            web.plate(shape, a, b, "graphite" if i % 2 == 0 else "iron", 0.01, lv=1)
        q.tube((x - 0.07, sy + s * crank, sz), (x + 0.07, sy + s * crank, sz), 0.05, "chrome", 12, lv=1)
        q.screws((x + 0.125, sy - s * 0.12, sz), X, 0.05, 2, 0.016)
    flywheel(q, (fx, sy, sz), fr, fw, spokes)
    return head, cyl1


def _beam(pen, a, b, w, h, color, lv=2):
    d = Vector(b) - Vector(a)
    m = axis_frame(Vector(a), d) @ trs((0, 0, d.length / 2), (0, 0, 0), (w, h, d.length))
    pen.put(K.geo_box(), pen.m @ m, color, min(w, h) * 0.12, lv=lv)


beam = _beam


def flywheel(q, c, R, w, spokes=6, rim="safety", axis=X):
    """Spoked flywheel on `axis` centred on c, with a glowing inset ring and tick marks that show the turning."""
    a = Vector(axis).normalized()
    c = Vector(c)
    q.ring(tuple(c - a * w / 2), axis, R * 0.8, R, 0, w, rim, 48, 0.01, lv=2)
    q.ring(tuple(c - a * w * 0.32), axis, R * 0.72, R * 0.81, 0, w * 0.64, "graphite", 40, lv=2)
    for s in (-1, 1):
        q.ring(tuple(c + a * s * (w / 2 - 0.004) - a * 0.004), axis, R * 0.86, R * 0.92, 0, 0.012, "glow_cyan", 40, 0.0, lv=1)
    q.lathe(tuple(c - a * w * 0.7), axis, [(R * 0.2, 0), (R * 0.2, w * 1.4), (R * 0.12, w * 1.55), (0, w * 1.55)], "graphite", 18, lv=2)
    q.tube(tuple(c - a * w * 0.72), tuple(c - a * w * 0.85), R * 0.13, "chrome", 12, lv=1)
    m = axis_frame(c, a).to_3x3()
    for k in range(spokes):
        ang = 2 * math.pi * (k + 0.5) / spokes
        d = m @ Vector((math.cos(ang), math.sin(ang), 0))
        _beam(q, tuple(c + d * R * 0.18), tuple(c + d * R * 0.76), w * 0.42, R * 0.11, "graphite", lv=1)
    for k in range(12):
        ang = 2 * math.pi * k / 12
        d = m @ Vector((math.cos(ang), math.sin(ang), 0))
        side = a.cross(d)
        for s in (-1, 1):
            p = c + d * R * 0.9 + a * s * (w / 2 + 0.002)
            q.put(K.geo_box(), Matrix.Translation(p) @ Matrix((side, d, a)).transposed().to_4x4() @ Matrix.Diagonal((0.035, R * 0.14, 0.008, 1)),
                  "hazard" if k % 3 == 0 else "graphite_dark", 0.0, lv=0)
    q.screws(tuple(c + a * w * 0.85), tuple(a), R * 0.15, 6, 0.018)


# ------------------------------------------------------------------ instruments
def dial(pen, c, R, axis=Z, bezel="graphite", ring="brass"):
    """Round gauge facing `axis`: case, face with coloured sectors and ticks. The needle is a part of its own (needle())."""
    a = Vector(axis).normalized()
    c = Vector(c)
    pen.lathe(tuple(c - a * R * 0.45), axis, [(R * 1.12, 0), (R * 1.12, R * 0.4), (R * 1.0, R * 0.45), (0, R * 0.45)], bezel, 24, lv=2)
    pen.lathe(tuple(c - a * 0.004), axis, [(R * 0.98, 0), (R * 0.98, 0.006), (0, 0.006)], "dial", 24, lv=1)
    pen.ring(tuple(c), axis, R * 0.96, R * 1.12, -0.004, 0.03, ring, 24, lv=1)
    m = axis_frame(c, a)
    if pen.lod == 0:
        f = Pen(pen.p, m)
        for col, a0, a1 in (("dial_green", 210, 120), ("hazard", 120, 0), ("dial_red", 0, -30)):
            outer = arc((0, 0), R * 0.86, a0, a1, 6)
            inner = arc((0, 0), R * 0.74, a1, a0, 6)
            f.plate(outer + inner, 0.004, 0.009, col, 0.0, lv=0)
        for k in range(9):
            ang = math.radians(210 - k * 30)
            u, v = math.cos(ang), math.sin(ang)
            f.box((u * R * 0.66, v * R * 0.66, 0.008), (R * 0.035, R * 0.12, 0.006), "graphite_dark", rot=(0, 0, math.degrees(ang) - 90), bevel=0, lv=0)


def needle(r, name, c, R, parent, axis=Z):
    """Needle part pointing up (local y) in the rest pose; pivot = centre of the dial."""
    a = Vector(axis).normalized()
    p = r.part(name, pivot=tuple(c), parent=parent)
    q = Pen(p, axis_frame(Vector(c), a))
    q.plate([(-R * 0.045, -R * 0.18), (R * 0.045, -R * 0.18), (R * 0.02, R * 0.82), (-R * 0.02, R * 0.82)], 0.012, 0.02, "dial_red", 0.0, lv=1)
    q.tube((0, 0, 0.006), (0, 0, 0.03), R * 0.1, "graphite_dark", 10, lv=1)
    return p


def handwheel(r, name, c, R, parent, axis=Z, color="safety"):
    """Hand wheel part facing `axis`, pivot = centre."""
    a = Vector(axis).normalized()
    c = Vector(c)
    p = r.part(name, pivot=tuple(c), parent=parent)
    q = Pen(p)
    q.ring(tuple(c - a * R * 0.09), axis, R * 0.8, R, 0, R * 0.18, color, 24, lv=2)
    q.lathe(tuple(c - a * R * 0.16), axis, [(R * 0.22, 0), (R * 0.22, R * 0.3), (R * 0.14, R * 0.36), (0, R * 0.36)], "graphite", 12, lv=1)
    m = axis_frame(c, a).to_3x3()
    for k in range(5):
        ang = 2 * math.pi * k / 5 + 0.3
        d = m @ Vector((math.cos(ang), math.sin(ang), 0))
        q.tube(tuple(c + d * R * 0.16), tuple(c + d * R * 0.84), R * 0.065, color, 8, lv=1)
    d = m @ Vector((math.cos(0.3 + math.pi / 5), math.sin(0.3 + math.pi / 5), 0))
    q.tube(tuple(c + d * R * 0.9), tuple(c + d * R * 0.9 + a * R * 0.4), R * 0.08, "graphite", 8, lv=0)
    return p


def sight_glass(r, body, foot, height, R, axis=Z):
    """Sight glass in front of a tank: brackets and frame on `body`, the water column Fuellstand (pivot = its foot)."""
    a = Vector(axis).normalized()
    f = Vector(foot)
    top = f + Vector((0, height, 0))
    pen = Pen(body)
    side = a.cross(Vector(Y)).normalized()
    def size(along, across, up):
        v = a * along + side * across
        return (abs(v.x) + 1e-3, up, abs(v.z) + 1e-3)

    pen.lathe(tuple(f - Vector((0, 0.075, 0))), Y, [(R * 1.9, 0), (R * 1.9, 0.06), (R * 1.4, 0.075), (0, 0.075)], "graphite", 12, lv=1)
    pen.lathe(tuple(top), Y, [(R * 1.9, 0), (R * 1.9, 0.06), (R * 1.4, 0.075), (0, 0.075)], "graphite", 12, lv=1)
    for q in (f - Vector((0, 0.04, 0)), top + Vector((0, 0.04, 0))):
        pen.box(tuple(q - a * R * 2.2), size(R * 2.6, R * 2.4, 0.07), "graphite", bevel=0.0, lv=1)
    for s in (-1, 1):
        pen.tube(tuple(f + side * s * R * 1.3), tuple(top + side * s * R * 1.3), R * 0.24, "chrome", 6, lv=1)
    pen.tube(tuple(f - a * R * 1.6), tuple(top - a * R * 1.6), R * 0.45, "graphite_dark", 8, lv=1)
    if pen.lod == 0:
        for k in range(1, 8):
            q = f + Vector((0, height * k / 8, 0)) + side * R * 1.3
            pen.box(tuple(q + side * R * 0.55), tuple(abs(v) for v in (side * R * 0.9 + Vector((0, R * 0.14, 0)) + a * R * 0.3)),
                    "safety" if k in (2, 6) else "dial", bevel=0, lv=0)
    lv = r.part("Fuellstand", pivot=tuple(f + Vector((0, 0.02, 0))), parent=body)
    Pen(lv).tube(tuple(f + Vector((0, 0.02, 0))), tuple(top - Vector((0, 0.02, 0))), R, "glow_water", 12, lv=2)
    return lv


def status_lamp(r, body, pos, post_from=None, post_r=0.045):
    """Status lamp (white, tinted by the game) on an optional post."""
    x, y, z = pos
    pen = Pen(body)
    if post_from is not None:
        pen.tube((x, post_from, z), (x, y - 0.16, z), post_r, "chrome", 10, lv=2)
        pen.lathe((x, y - 0.22, z), Y, [(0.14, 0), (0.14, 0.06), (0.11, 0.08), (0, 0.08)], "graphite", 14, lv=2)
    p = r.part("Statuslampe", pivot=pos, parent=body)
    Pen(p).lathe((x, y - 0.14, z), Y, [(0, 0), (0.15, 0), (0.17, 0.14), (0.13, 0.27), (0, 0.32)], "lamp", 16, lv=2)
    return p


def level_marks(r, body, pos, count, step=0.3, axis=Z):
    """Stufe1..n: orange chevron plates in a dark holder, side by side along x (facing +z)."""
    x, y, z = pos
    Pen(body).box((x + (count - 1) * step / 2, y, z - 0.025), (count * step + 0.12, 0.3, 0.05), "graphite_dark", bevel=0.01, lv=1)
    for i in range(count):
        p = r.part(f"Stufe{i + 1}", pivot=(x + i * step, y, z), parent=body)
        q = Pen(p)
        q.box((x + i * step, y, z + 0.02), (0.2, 0.2, 0.05), "safety", bevel=0.01, lv=2)
        q.box((x + i * step, y, z + 0.05), (0.1, 0.1, 0.03), "hazard", rot=(0, 0, 45), bevel=0.0, lv=1)


def console(r, body, pos, base, width=0.9, screen_name="Schirm", label=True, lever_name="Fahrhebel"):
    """Slanted operating desk on a pedestal with a screen that tilts up when the building has power; anchor Bedienpult
    (old position: pos + (0, 0.1, 0.1))."""
    x, y, z = pos
    pen = Pen(body)
    pen.box((x, (y + base) / 2 - 0.05, z - 0.12), (width * 0.55, y - base - 0.1, 0.26), "graphite", bevel=0.03, lv=2)
    pen.box((x, base + 0.04, z - 0.1), (width * 0.75, 0.08, 0.42), "graphite_dark", bevel=0.02, lv=1)
    d = Pen(body, Matrix.Translation((x, y + 0.08, z - 0.05)) @ Matrix.Rotation(math.radians(-28), 4, 'X'))
    d.box((0, 0, 0), (width, 0.32, 0.42), "hull", bevel=0.03, lv=2)
    d.box((0, 0.17, 0.0), (width - 0.06, 0.02, 0.36), "graphite_dark", bevel=0.0, lv=1)
    d.box((-width * 0.18, 0.18, 0.02), (width * 0.5, 0.012, 0.26), "screen", bevel=0.0, lv=1)
    # front apron of the desk: stripe, vent slots and a name plate
    d.box((0, -0.09, 0.212), (width - 0.1, 0.04, 0.008), "safety", bevel=0.0, lv=1)
    d.box((-width * 0.25, 0.04, 0.212), (width * 0.3, 0.12, 0.008), "graphite_dark", bevel=0.0, lv=0)
    for k in range(4):
        d.box((width * 0.12 + k * 0.06, 0.03, 0.214), (0.025, 0.1, 0.008), "graphite_dark", bevel=0.0, lv=0)
    if d.lod == 0:
        for k in range(5):
            h = (0.08, 0.15, 0.11, 0.2, 0.09)[k]
            d.box((-width * 0.36 + k * 0.06, 0.188, 0.1 - h / 2), (0.035, 0.006, h), "glow_cyan", bevel=0, lv=0)
        for k in range(6):
            d.box((width * 0.17 + (k % 3) * 0.09, 0.19, -0.07 + (k // 3) * 0.1), (0.06, 0.03, 0.06),
                  ("safety", "hazard", "mint", "red", "hull", "glow_amber")[k], bevel=0.008, lv=0)
    # throttle lever in a slotted quadrant on the desk: leans forward while the pump works
    d.box((width * 0.38, 0.19, 0.06), (0.05, 0.02, 0.2), "graphite_dark", bevel=0.0, lv=0)
    for s_ in (-1, 1):
        d.box((width * 0.38 + s_ * 0.04, 0.2, 0.06), (0.012, 0.04, 0.2), "chrome", bevel=0.0, lv=0)
    lever = r.moving(lever_name, tuple(d.m @ Vector((width * 0.38, 0.2, 0.1))), body, "Turn", X, 26, "working",
                     "throttle lever on the desk leans forward while the pump runs")
    lq = Pen(lever, d.m)
    lq.tube((width * 0.38 - 0.03, 0.2, 0.1), (width * 0.38 + 0.03, 0.2, 0.1), 0.014, "chrome", 8, lv=0)
    lq.tube((width * 0.38, 0.2, 0.1), (width * 0.38, 0.3, 0.1), 0.011, "chrome", 6, lv=0)
    lq.lathe((width * 0.38, 0.3, 0.1), Y, [(0.03, 0), (0.035, 0.03), (0, 0.05)], "red", 10, lv=0)
    r.anchor("Bedienpult", (x, y + 0.1, z + 0.1), body)
    # tilting screen behind the desk
    sx, sy, sz = x, y + 0.42, z - 0.3
    pen.tube((sx, y + 0.1, sz - 0.02), (sx, sy - 0.045, sz - 0.02), 0.03, "graphite", 8, lv=1)
    s = r.moving(screen_name, (sx, sy, sz), body, "Turn", X, -14, "power", "screen over the desk folds up when the pump has power")
    q = Pen(s, Matrix.Translation((sx, sy + 0.17, sz)))
    q.box((0, 0, 0), (width * 0.86, 0.34, 0.05), "graphite", bevel=0.015, lv=2)
    q.box((0, 0, 0.027), (width * 0.78, 0.27, 0.006), "screen", bevel=0, lv=1)
    if q.lod == 0:
        pts = [(-0.3, -0.08), (-0.2, 0.02), (-0.1, -0.03), (0.0, 0.07), (0.1, 0.01), (0.2, 0.08), (0.3, 0.04)]
        for (u0, v0), (u1, v1) in zip(pts, pts[1:]):
            d_ = Vector((u1 - u0, v1 - v0))
            q.box(((u0 + u1) / 2 * width / 0.8, (v0 + v1) / 2, 0.031), (d_.length * width / 0.8, 0.012, 0.004), "glow_water",
                  rot=(0, 0, math.degrees(math.atan2(d_.y, d_.x * width / 0.8))), bevel=0, lv=0)
        q.box((-width * 0.25, -0.1, 0.031), (width * 0.2, 0.025, 0.004), "glow_amber", bevel=0, lv=0)
        q.box((width * 0.2, -0.1, 0.031), (width * 0.3, 0.025, 0.004), "glow_cyan", bevel=0, lv=0)
    q.tube((0, -0.17, -0.02), (0, -0.17, 0.0), 0.04, "safety", 10, lv=0)
    return s


def beacon(r, body, pos, cage=True):
    """Rotating warning beacon (PumpRig: Warnleuchte spins about y while the pump works)."""
    x, y, z = pos
    pen = Pen(body)
    pen.lathe((x, y - 0.12, z), Y, [(0.15, 0), (0.15, 0.06), (0.12, 0.08), (0, 0.08)], "graphite", 14, lv=2)
    pen.lathe((x, y + 0.2, z), Y, [(0.13, 0), (0.13, 0.03), (0.06, 0.07), (0, 0.08)], "graphite", 14, lv=1)
    if cage:
        for k in range(4):
            a = math.radians(45 + k * 90)
            pen.tube((x + math.cos(a) * 0.12, y - 0.05, z + math.sin(a) * 0.12), (x + math.cos(a) * 0.12, y + 0.21, z + math.sin(a) * 0.12), 0.012, "graphite", 5, lv=0)
    w = r.part("Warnleuchte", pivot=(x, y, z), parent=body)
    q = Pen(w)
    q.tube((x, y - 0.035, z), (x, y + 0.18, z), 0.075, "glow_amber", 12, lv=2)
    q.box((x, y + 0.07, z - 0.078), (0.13, 0.2, 0.012), "chrome", bevel=0, lv=1)
    return w


def governor(r, body, foot, height=0.5, arm=0.26):
    """Flyball governor (PumpRig: Regler spins about y, Reglerarm0 (-x) and Reglerarm1 (+x) swing out about z)."""
    gx, gy, gz = foot
    pen = Pen(body)
    pen.lathe((gx, gy, gz), Y, [(0.09, 0), (0.09, 0.05), (0.05, 0.08), (0.05, 0.12), (0, 0.12)], "graphite", 14, lv=1)
    g = r.part("Regler", pivot=(gx, gy + 0.12, gz), parent=body)
    q = Pen(g)
    q.tube((gx, gy + 0.1, gz), (gx, gy + height, gz), 0.025, "chrome", 8, lv=1)
    q.lathe((gx, gy + height - 0.04, gz), Y, [(0.07, 0), (0.07, 0.05), (0.04, 0.08), (0, 0.09)], "safety", 12, lv=1)
    q.lathe((gx, gy + height + 0.08, gz), Y, [(0, -0.04), (0.04, -0.02), (0.045, 0.0), (0.03, 0.03), (0, 0.04)], "brass", 10, lv=0)
    q.ring((gx, gy + 0.2, gz), Y, 0.024, 0.06, 0, 0.05, "graphite", 12, lv=0)
    for i, s in enumerate((-1, 1)):
        hinge = (gx + s * 0.092, gy + height - 0.02, gz)
        for dz in (-1, 1):      # clevis lugs on the collar
            q.box((gx + s * 0.088, gy + height - 0.02, gz + dz * 0.026), (0.05, 0.04, 0.012), "safety", bevel=0.0, lv=0)
        a = r.part(f"Reglerarm{i}", pivot=hinge, parent=g)
        qa = Pen(a)
        end = (hinge[0] + s * 0.04, hinge[1] - arm, gz)
        qa.tube(hinge, end, 0.014, "chrome", 6, lv=1)
        qa.lathe((end[0], end[1] - 0.075, gz), Y, [(0, 0), (0.05, 0.015), (0.075, 0.075), (0.05, 0.135), (0, 0.15)], "brass", 14, lv=1)
    return g


def whirly(r, name, base, parent, R=0.18, h=0.24, signal="power", amount=200, hint="roof ventilator turns in the breeze"):
    """Turbine ventilator: twisted vanes between two rings, spins about y."""
    x, y, z = base
    p = r.moving(name, (x, y, z), parent, "Spin", Y, amount, signal, hint)
    q = Pen(p)
    q.ring((x, y, z), Y, R * 0.75, R, 0, 0.03, "graphite", 20, lv=1)
    q.lathe((x, y + h - 0.02, z), Y, [(R * 0.8, 0), (R * 0.85, 0.02), (R * 0.5, 0.07), (0, 0.09)], "hull", 20, lv=2)
    for k in range(10):
        a = 360 * k / 10
        m = Matrix.Translation((x, y + h / 2, z)) @ Matrix.Rotation(math.radians(-a), 4, 'Y') @ Matrix.Translation((R * 0.88, 0, 0)) @ Matrix.Rotation(math.radians(30), 4, 'X')
        q.put(K.geo_box(), m @ Matrix.Diagonal((0.012, h * 0.92, R * 0.55, 1)), "safety" if k % 2 else "hull_shade", 0.0, lv=1)
    return p


def flow_window(r, name, body, c, axis, R=0.11, signal="working", amount=540, hint="sight flow indicator: the paddle wheel turns with the water",
                proud=None):
    """Sight flow indicator on a pipe: housing with a round window `proud` in front of the pipe axis c, a paddle wheel
    turning about `axis` just in front of the window."""
    a = Vector(axis).normalized()
    c = Vector(c)
    f = R * 0.5 if proud is None else proud
    pen = Pen(body)
    pen.lathe(tuple(c - a * R * 0.55), axis, [(R * 1.2, 0), (R * 1.2, f + R * 0.55), (0, f + R * 0.55)], "graphite", 18, lv=2)
    pen.ring(tuple(c + a * f), axis, R * 0.82, R * 1.22, 0, R * 0.18, "brass", 18, lv=1)
    pen.lathe(tuple(c + a * f), axis, [(R * 0.84, 0), (R * 0.84, 0.004), (0, 0.004)], "water_dark", 18, lv=1)
    pen.screws(tuple(c + a * (f + R * 0.18)), tuple(a), R * 1.02, 6, 0.012)
    hub = c + a * (f + R * 0.1)
    p = r.moving(name, tuple(hub), body, "Spin", axis, amount, signal, hint)
    q = Pen(p)
    m = axis_frame(hub, a).to_3x3()
    for k in range(6):
        ang = 2 * math.pi * k / 6
        d = m @ Vector((math.cos(ang), math.sin(ang), 0))
        _beam(q, tuple(hub + d * R * 0.1), tuple(hub + d * R * 0.72), R * 0.1, 0.012, "glow_water" if k % 2 else "hull", lv=0)
    q.tube(tuple(hub - a * R * 0.05), tuple(hub + a * R * 0.05), R * 0.14, "safety", 8, lv=0)
    return p


def railing(pen, pts, height=1.0, color="safety", posts=1.2, lv=2):
    """Hand rail along a polyline of floor points: posts, top rail, knee rail."""
    P_ = [Vector(q) for q in pts]
    up = Vector((0, height, 0))
    pipe(pen, [tuple(q + up) for q in P_], 0.03, color, bend=0.12, flanges=False, lv=lv, n=8)
    pipe(pen, [tuple(q + up * 0.52) for q in P_], 0.022, color, bend=0.12, flanges=False, lv=min(lv, 1), n=6)
    for a, b in zip(P_, P_[1:]):
        n = max(1, int(round((b - a).length / posts)))
        for k in range(n + (1 if b is P_[-1] else 0)):
            q = a + (b - a) * k / n
            pen.tube(tuple(q), tuple(q + up), 0.028, color, 8, lv=lv if k == 0 else min(lv, 1))
            pen.tube(tuple(q), tuple(q + Vector((0, 0.03, 0))), 0.05, "graphite", 8, lv=0)


def ladder(pen, foot, height, width=0.42, axis=Z, color="chrome", hoops=False):
    """Ladder standing at `foot`, rungs facing `axis`."""
    a = Vector(axis).normalized()
    side = a.cross(Vector(Y)).normalized()
    f = Vector(foot)
    for s in (-1, 1):
        pen.tube(tuple(f + side * s * width / 2), tuple(f + side * s * width / 2 + Vector((0, height, 0))), 0.028, color, 8, lv=2)
    n = max(2, int(height / 0.3))
    for k in range(1, n + 1):
        q = f + Vector((0, height * k / (n + 1), 0))
        pen.tube(tuple(q - side * width / 2), tuple(q + side * width / 2), 0.018, color, 6, lv=1)
    if hoops:
        for k in range(int((height - 2.2) / 0.9) + 1):
            y = 2.2 + k * 0.9
            if y > height - 0.2:
                break
            pts = [tuple(f + Vector((0, y, 0)) + side * (width / 2 + 0.02) * math.cos(math.pi * i / 8) + a * 0.38 * math.sin(math.pi * i / 8)) for i in range(9)]
            pen.hose(pts, 0.016, color, 0.0, 6, lv=1)


def plinth(r, part, w, d, h=0.24, cut=0.22, tiles=(4, 4), stripe_front=True, color="graphite", top="deck"):
    """Foundation slab with cut corners, tiled deck, anchor bolts and a hazard band on the operating side (+z)."""
    pen = plan_pen(part)
    hw, hd = w / 2, d / 2
    pen.plate(G.cut_rect(-hw, hw, -hd, hd, cut), 0, h - 0.03, color, 0.03, lv=2)
    pen.plate(G.cut_rect(-hw + 0.06, hw - 0.06, -hd + 0.06, hd - 0.06, cut * 0.8), h - 0.04, h - 0.005, "graphite_dark", 0.0, lv=1)
    nx, nz = tiles
    gap = 0.025
    tw, td = (w - 0.2) / nx, (d - 0.2) / nz
    for i in range(nx):
        for k in range(nz):
            u0, v0 = -hw + 0.1 + i * tw + gap, -hd + 0.1 + k * td + gap
            corners = ("a" if i == 0 and k == 0 else "") + ("b" if i == nx - 1 and k == 0 else "") + \
                      ("c" if i == nx - 1 and k == nz - 1 else "") + ("d" if i == 0 and k == nz - 1 else "")
            pen.plate(G.cut_rect(u0, u0 + tw - 2 * gap, v0, v0 + td - 2 * gap, cut * 0.55, corners), h - 0.01, h, top, 0.0,
                      lv=1 if (i + k) % 2 == 0 else 0)
    if pen.lod == 2:
        pen.plate(G.cut_rect(-hw + 0.1, hw - 0.1, -hd + 0.1, hd - 0.1, cut * 0.6), h - 0.01, h, top, 0.0, lv=2)
    q = Pen(part)
    for sx in (-1, 1):
        for sz in (-1, 1):
            q.lathe((sx * (hw - 0.13), h - 0.005, sz * (hd - 0.13)), Y, [(0.05, 0), (0.05, 0.02), (0.03, 0.035), (0, 0.035)], "iron", 6, lv=0)
    if stripe_front:
        q.hazard((0, h * 0.45, hd + 0.004), (w - 2 * cut - 0.1, h * 0.5, 0.012), int((w - 2 * cut) / 0.3), lv=1)
