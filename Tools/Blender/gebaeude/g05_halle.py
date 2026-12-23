"""g05 Drohnenhangar · plinth, armoured walls, corner pylons, service door with lock room, flywheel stores, back wall, desk."""
import math

from mathutils import Matrix, Vector

import g05_formen as F
from g05_formen import Form, X, Y, Z, at, bone_frame, cut_rect, moving, plan, radial, wall

FL, TOP = 0.30, 2.42
CORE = 2.38                    # outer face of the wall core; cladding stands up to 6 cm proud of it
DOOR = (-0.60, 0.60, 2.02)
RIBS = (-1.72, -0.86, 0.86, 1.72)


def plinth(r):
    p = r.part("Sockel")
    q = plan(p)
    q.plate(F.square(2.92, 0.42), -0.01, 0.17, "graphite", 0.03, lv=2)
    q.plate(F.square(2.86, 0.40), 0.12, FL, "steel_dark", 0.02, lv=2)
    # tread plates between the foot of the wall and the rim
    for a in range(4):
        g = q.sub(Matrix.Rotation(math.pi / 2 * a, 4, 'Z'))
        for k in (-1, 1):
            g.span((2.67, 2.82), sorted((k * 0.80, k * 2.28)), (FL - 0.01, FL + 0.006), "graphite", lv=0)
        for v in (-2.17, -1.55, -0.95, 0.95, 1.55, 2.17):
            g.screw((2.86, v, 0.225), X, 0.02)
    # step and hazard edge before the door
    q.plate(cut_rect(-0.82, 0.82, 2.80, 3.05, 0.07, "cd"), -0.012, 0.155, "graphite", 0.015, lv=1)
    q.span((-0.70, 0.70), (2.93, 3.0), (0.14, 0.163), "steel_dark")
    f = wall(p, "front", 0)
    f.stripes((-0.74, 0.74), (0.19, 0.27), (2.84, 2.872), 8, lv=1)
    b = Form(p)
    for x, z in ((-2.62, 2.42), (-2.62, -2.42), (2.62, -2.42)):
        F.bollard(b, x, FL, z)
    return p


def rib(f, u, lv=2):
    """Buttress: deep foot on the plinth, slender shaft, bracket under the roof."""
    g = f.sub(bone_frame((u, 0, 0), Z, Y, (-1, 0, 0)))
    g.plate([(CORE - 0.03, FL - 0.02), (2.70, FL - 0.02), (2.70, 0.42), (2.555, 0.66), (2.525, 1.98), (2.60, 2.22), (2.60, 2.36), (CORE - 0.03, 2.36)], -0.065, 0.065, "graphite", lv=lv)
    g.span((2.45, 2.565), (0.74, 0.86), (-0.078, 0.078), "safety", lv=1)
    f.box((u, 1.42, 2.538), (0.035, 0.72, 0.032), "glow_cyan", lv=lv)
    for y in (0.95, 1.89):
        f.screw((u, y, 2.555 - 0.03 * (y - 0.66) / 1.32), Z, 0.02)


def bay(f, u0, u1, kind):
    """Cladding between two ribs. kind: louvre, hatch, plain."""
    mid, w = (u0 + u1) / 2, u1 - u0
    f.armour((u0, u1), (0.70, 1.52), (CORE - 0.02, CORE + 0.05), "steel", 0.0, bolts=True, lv=2)
    f.armour((u0, u1), (1.56, 2.28), (CORE - 0.02, CORE + 0.044), "steel_dark", 0.0, bolts=False)
    if kind == "louvre":
        f.vent((mid - w * 0.36, mid + w * 0.36), (1.66, 2.16), (CORE + 0.03, CORE + 0.075), 6)
        f.span((mid - w * 0.3, mid + w * 0.3), (1.05, 1.10), (CORE + 0.04, CORE + 0.062), "safety", lv=0)
    elif kind == "hatch":
        f.plate(cut_rect(mid - w * 0.34, mid + w * 0.34, 0.82, 1.42, 0.05), CORE + 0.03, CORE + 0.068, "safety", lv=1)
        f.plate(cut_rect(mid - w * 0.29, mid + w * 0.29, 0.86, 1.38, 0.04), CORE + 0.05, CORE + 0.076, "steel_dark")
        f.box((mid + w * 0.2, 1.12, CORE + 0.085), (0.03, 0.12, 0.03), "chrome")
        for v in (0.95, 1.29):
            f.box((mid - w * 0.33, v, CORE + 0.07), (0.05, 0.07, 0.03), "iron")
        f.span((mid - w * 0.3, mid + w * 0.3), (1.86, 1.96), (CORE + 0.03, CORE + 0.058), "graphite", lv=1)
        f.span((mid - w * 0.24, mid + w * 0.24), (1.895, 1.925), (CORE + 0.05, CORE + 0.068), "glow_cyan")


def pylon(b, sx, sz):
    """Corner pylon on the chamfer: carries the head on the roof."""
    d = radial(b.p, (sx, 0, sz))
    d.plate([(2.55, FL - 0.02), (3.36, FL - 0.02), (3.36, 0.44), (3.12, 0.72), (3.06, 1.96), (3.24, 2.30), (3.24, 2.44), (2.55, 2.44)], -0.44, 0.44, "steel_dark", lv=2)
    f = b.sub(bone_frame((0, 0, 0), Vector(Y).cross(Vector((sx, 0, sz)).normalized()), Y, Vector((sx, 0, sz)).normalized()))
    face = lambda v: 3.12 - 0.06 * (v - 0.72) / 1.24                                   # the shaft leans back a little
    lean = f.sub(bone_frame((0, 0.72, 3.12), X, Vector((0, 1.24, -0.06)).normalized(), Vector((0, 0.06, 1.24)).normalized()))
    lean.span((-0.36, 0.36), (0.06, 1.18), (-0.02, 0.022), "graphite", lv=1)
    lean.span((-0.30, 0.30), (0.12, 0.44), (0.01, 0.042), "steel", 0.008)
    lean.span((-0.30, 0.30), (0.98, 1.13), (0.01, 0.042), "safety", lv=1)
    for u in (-0.21, 0.0, 0.21):
        lean.span((u - 0.028, u + 0.028), (0.50, 0.92), (0.012, 0.047), "steel_dark")
    for u in (-0.26, 0.26):
        for v in (0.16, 0.40):
            lean.screw((u, v, 0.042), Z, 0.017)
    foot = f.sub(bone_frame((0, 0.44, 3.36), X, Vector((0, 0.28, -0.24)).normalized(), Vector((0, 0.24, 0.28)).normalized()))
    foot.stripes((-0.38, 0.38), (0.07, 0.29), (-0.02, 0.012), 5)


def walls(r):
    p = r.part("Halle")
    b = Form(p)
    # cores; the chamfered corners are closed by the pylons
    for k, side in enumerate(("front", "back", "left", "right")):
        f = wall(p, side, 0)
        holes = [(DOOR[0], DOOR[1], 0.0, DOOR[2])] if side == "front" else []
        f.sheet((-1.93, 1.93), (FL - 0.02, TOP - 0.004 * k), (CORE - 0.07, CORE), holes, "steel_dark", lv=2)
        # foot skirt with a kick plate
        for s in (-1, 1):
            if side == "front" or side == "back":
                f.span(sorted((s * (0.80 if side == "front" else 0.0), s * 1.80)), (FL - 0.015, 0.64), (CORE - 0.02, CORE + 0.10), "graphite", 0.015, lv=1) if side == "front" or s > 0 else None
            elif s > 0:
                f.span((-1.80, 1.80), (FL - 0.015, 0.64), (CORE - 0.02, CORE + 0.10), "graphite", 0.015, lv=1)
    b_back = wall(p, "back", 0)
    b_back.span((-1.79, 0.02), (FL - 0.018, 0.636), (CORE - 0.02, CORE + 0.097), "graphite", lv=1)
    for sx in (-1, 1):
        for sz in (-1, 1):
            pylon(b, sx, sz)
    front(r, p)
    sides(r, p)
    back(r, p)
    return p


def front(r, p):
    f = wall(p, "front", 0)
    rib(f, -0.90)
    rib(f, 0.90)
    rib(f, -1.72, 1)
    bay(f, -1.63, -0.99, "hatch")
    bay(f, 0.99, 1.62, "louvre")
    # door portal: frame round the opening, lintel with lamp, rail housing over the leaves
    f.annulus([(-0.80, 0.29), (0.80, 0.29), (0.80, 2.26), (-0.80, 2.26)], [(-0.585, 0.312), (0.585, 0.312), (0.585, DOOR[2] - 0.015), (-0.585, DOOR[2] - 0.015)], CORE - 0.05, CORE + 0.055, "graphite", lv=1)
    f.span((-0.80, 0.80), (2.10, 2.23), (CORE + 0.04, CORE + 0.19), "graphite", 0.012, lv=1)
    f.span((-0.44, 0.44), (2.12, 2.155), (CORE + 0.17, CORE + 0.203), "glow_cyan", lv=1)
    f.stripes((-0.74, 0.74), (2.165, 2.215), (CORE + 0.17, CORE + 0.195), 12)
    # call panel beside the door
    f.box((0.70, 1.28, CORE + 0.07), (0.12, 0.24, 0.06), "steel_dark", bevel=0.0)
    f.box((0.70, 1.33, CORE + 0.10), (0.08, 0.09, 0.012), "glow_cyan")
    f.box((0.70, 1.22, CORE + 0.10), (0.05, 0.05, 0.02), "safety")
    # bracket of the status lamp at the corner pylon
    b = Form(p)
    x, y, z = -2.1, 1.9, 2.5
    b.beam((x, y - 0.235, z + 0.02), (x + 0.24, y - 0.235, z - 0.36), 0.12, 0.05, "graphite", Y, 2)
    b.beam((x + 0.01, y - 0.25, z - 0.02), (x + 0.20, y - 0.52, z - 0.32), 0.05, 0.05, "graphite", Y, 1)
    b.lathe((x, y - 0.223, z), Y, [(0, 0), (0.17, 0), (0.17, 0.03), (0, 0.03)], "steel_dark", 14)
    F.status_lamp(r, p, (x, y, z))
    # lock room behind the door: bulkheads, light, locker and tool wall
    q = Form(p, None, True)
    for s in (-1, 1):
        q.span(sorted((s * 0.92, s * 0.97)), (FL - 0.01, 2.41), (1.70, 2.215), "steel_dark", lv=0)
        g = q.sub(bone_frame((s * 0.92, 0, 0), (0, 0, s), Y, (-s, 0, 0)))
        g.glow(sorted((s * 1.84, s * 1.88)) if s > 0 else (-1.88, -1.84), (0.70, 1.95), (-0.012, 0.024), light=0)
        g.span(sorted((s * 1.94, s * 2.18)), (0.62, 1.70), (-0.012, 0.09), "safety" if s < 0 else "petrol", lv=0)
        g.box((s * 1.98, 1.15, 0.10), (0.02, 0.14, 0.03), "chrome")
    q.span((-0.62, 0.62), (FL - 0.008, FL + 0.007), (1.80, 2.30), "graphite", lv=0)
    # leaves
    for s, tag in ((-1, "L"), (1, "R")):
        d = moving(r, f"Tuer_{tag}", (s * 0.3, FL, 2.26), p, "Slide", X, s * 0.6, "door", "service door slides open for a player", 6)
        g = Form(d)
        w0, w1 = 2.236, 2.284                                # behind the wall core: they slide into a pocket
        u = tuple(sorted((s * 0.006, s * 0.612)))
        g.sheet(u, (FL + 0.012, 2.09), (w0, w1), [tuple(sorted((s * 0.16, s * 0.48))) + (1.38, 1.76)], "steel", lv=2)
        g.span(sorted((s * 0.15, s * 0.49)), (1.37, 1.77), (w0 + 0.012, w0 + 0.024), "screen", lv=1)
        g.frame(sorted((s * 0.14, s * 0.50)), (1.36, 1.78), (w1 - 0.012, w1 + 0.013), 0.03, "graphite", lv=1)
        g.span(sorted((s * 0.05, s * 0.57)), (0.42, 0.70), (w1 - 0.012, w1 + 0.013), "graphite")
        g.span(sorted((s * 0.05, s * 0.57)), (0.80, 1.24), (w1 - 0.012, w1 + 0.009), "steel_dark", lv=0)
        g.plate([(s * 0.10, 0.90), (s * 0.34, 1.02), (s * 0.10, 1.14), (s * 0.10, 1.07), (s * 0.20, 1.02), (s * 0.10, 0.97)], w1 - 0.006, w1 + 0.0135, "safety", lv=1)
        g.box((s * 0.08, 1.55, w1 + 0.004), (0.03, 0.30, 0.024), "chrome")


def sides(r, p):
    for i, side in enumerate(("left", "right")):
        s = -1 if i == 0 else 1
        f = wall(p, side, 0)
        for u in RIBS:
            rib(f, u, 2 if abs(u) < 1 else 1)
        for a, c, kind in ((-1.64, -0.94, "louvre"), (0.94, 1.64, "hatch")):
            bay(f, a, c, kind)
        # flywheel store: round housing in a square frame between the inner ribs
        f.pierced(cut_rect(-0.78, 0.78, 0.68, 2.28, 0.16), 0.56, CORE - 0.02, CORE + 0.055, "steel", 32, (0, 1.37), 0.012, lv=2)
        g = f.shift(0, 1.37, 0)
        g.lathe((0, 0, 0), Z, [(0.60, CORE - 0.03), (0.60, CORE + 0.012), (0, CORE + 0.012)], "graphite_dark", 28, lv=2)
        g.ring((0, 0, 0), Z, 0.545, 0.625, CORE + 0.04, CORE + 0.12, "graphite", 32, 0.01, lv=1)
        g.ring((0, 0, 0), Z, 0.60 if r.lod < 2 else 0.50, 0.655, CORE + 0.045, CORE + 0.078, "safety", 32, lv=2)
        for k in range(8):
            a = math.radians(22.5 + 45 * k)
            g.screw((0.585 * math.cos(a), 0.585 * math.sin(a), CORE + 0.12), Z, 0.017)
        for k in range(3):
            # stator shoes that hug the wheel
            h = g.sub(Matrix.Rotation(math.radians(90 + 120 * k), 4, 'Z'))
            h.span((0.505, 0.60), (-0.10, 0.10), (CORE + 0.10, CORE + 0.155), "safety", lv=1)
            h.span((0.52, 0.585), (-0.05, 0.05), (CORE + 0.14, CORE + 0.168), "glow_cyan")
        part = moving(r, f"Ladespule{i}", (s * CORE, 1.37, 0), p, "Spin", X, 45 * s, "power", "flywheel store that feeds the charging arms turns while the hangar has power", 1)
        w = Form(part, bone_frame((0, 1.37, 0), f.turn @ Vector(X), Y, f.turn @ Vector(Z)))
        w.ring((0, 0, 0), Z, 0.40, 0.495, CORE + 0.026, CORE + 0.092, "steel", 32, 0.01, lv=2)
        w.lathe((0, 0, 0), Z, [(0, CORE + 0.022), (0.15, CORE + 0.022), (0.15, CORE + 0.10), (0.11, CORE + 0.128), (0, CORE + 0.128)], "graphite", 18, lv=1)
        w.ring((0, 0, 0), Z, 0.06, 0.085, CORE + 0.12, CORE + 0.138, "glow_cyan", 16)
        for k in range(6):
            h = w.sub(Matrix.Rotation(math.radians(60 * k), 4, 'Z'))
            h.plate([(0.13, -0.05), (0.42, -0.028), (0.42, 0.028), (0.13, 0.05)], CORE + 0.035, CORE + 0.078, "steel_dark", lv=1)
            c = w.sub(Matrix.Rotation(math.radians(60 * k + 30), 4, 'Z'))
            c.arc(0.43, 0.482, -13, 13, CORE + 0.08, CORE + 0.105, "brass" if k % 2 else "safety", 13)
            c.plate([(0.20, -0.06), (0.37, -0.12), (0.37, 0.12), (0.20, 0.06)], CORE + 0.045, CORE + 0.062, "brass")
        # cables from the store up under the roof
        for u in (-0.70, 0.70):
            f.line([(u, 2.08, CORE + 0.075), (u, 2.20, CORE + 0.10), (u * 1.06, 2.36, CORE + 0.10)], 0.022, "hose", 0.05)
        f.span((-0.52, 0.52), (2.10, 2.22), (CORE + 0.04, CORE + 0.09), "graphite", lv=0)
        for k in range(4):
            f.box((-0.36 + 0.24 * k, 2.16, CORE + 0.09), (0.13, 0.035, 0.014), "glow_cyan" if k < 3 else "glow_amber")


def back(r, p):
    """Back wall, seen from behind: ladder left (x > 0), fans in the middle, battery rack right (x < 0)."""
    f = wall(p, "back", 0)
    F.fan(r, p, "Luefter0", (0, 1.36, -2.48), (0, 0, -1), 0.40, 300, "power", "cooling fan of the lift drive runs while the hangar has power", spin=Z)
    f.pierced(cut_rect(-0.54, 0.54, 0.72, 2.0, 0.12), 0.445, CORE - 0.02, CORE + 0.05, "steel", 28, (0, 1.36), lv=1)
    f.span((-0.54, 0.54), (2.05, 2.28), (CORE - 0.02, CORE + 0.044), "steel_dark", lv=1)
    f.stripes((-0.46, 0.46), (2.10, 2.22), (CORE + 0.03, CORE + 0.056), 6)
    # battery rack: three cells in a frame, bus bar on top, cables to the wall
    g = f.shift(1.22, 0, 0)
    g.span((-0.60, 0.60), (0.70, 2.28), (CORE - 0.02, CORE + 0.03), "graphite_dark", lv=1)
    g.frame((-0.64, 0.64), (FL - 0.02, 1.98), (CORE + 0.09, CORE + 0.40), 0.05, "graphite", lv=2)
    g.span((-0.62, 0.62), (0.60, 0.65), (CORE + 0.0, CORE + 0.39), "graphite", lv=1)
    for k in range(3):
        c = g.shift(-0.40 + 0.40 * k, 0, CORE + 0.215)
        c.drum((0, 0.65, 0), Y, [(0.165, 0), (0.165, 0.05), (0.15, 0.06), (0.15, 0.94), (0.165, 0.95), (0.165, 1.0), (0.09, 1.06), (0, 1.06)], "steel" if k != 1 else "hull", 18, lv=1)
        c.ring((0, 0.65, 0), Y, 0.142, 0.172, 0.14, 0.26, "safety", 18, lv=0)
        c.ring((0, 0.65, 0), Y, 0.142, 0.164, 0.44, 0.50, "graphite", 18)
        for q in range(4):
            c.box((0, 1.24 + 0.07 * q, 0.152), (0.09, 0.04, 0.012), "glow_cyan" if q < (4, 3, 4)[k] else "graphite_dark")
        c.tube((0, 1.69, 0), (0, 1.80, 0), 0.035, "brass", 10)
        c.beam((0, 1.78, 0.01), (0, 1.86, -0.19), 0.06, 0.03, "hose", Y, 0)
    g.box((0, 1.79, CORE + 0.215), (0.92, 0.03, 0.05), "brass")
    g.span((-0.575, 0.575), (0.36, 0.55), (CORE + 0.05, CORE + 0.33), "steel_dark", lv=1)
    g.vent((-0.48, 0.48), (0.38, 0.53), (CORE + 0.31, CORE + 0.36), 2)
    # second fan and junction box between fan and ladder
    h = f.shift(-0.93, 0, 0)
    h.pierced(cut_rect(-0.33, 0.33, 0.72, 2.0, 0.06), 0.25, CORE - 0.02, CORE + 0.05, "steel", 24, (0, 1.62), lv=1)
    h.span((-0.33, 0.33), (2.05, 2.28), (CORE - 0.02, CORE + 0.044), "steel_dark", lv=1)
    F.fan(r, p, "Luefter1", (0.93, 1.62, -2.475), (0, 0, -1), 0.205, -420, "power", "small fan of the charger runs while the hangar has power", depth=0.13, spin=Z)
    h.span((-0.20, 0.20), (0.82, 1.20), (CORE + 0.03, CORE + 0.15), "graphite", lv=1)
    h.span((-0.16, 0.16), (0.86, 1.16), (CORE + 0.13, CORE + 0.163), "safety", lv=0)
    h.plate([(-0.03, 0.93), (0.04, 1.02), (0.0, 1.02), (0.03, 1.10), (-0.04, 1.0), (0.0, 1.0)], CORE + 0.155, CORE + 0.170, "graphite_dark")
    for u in (-0.09, 0.0, 0.09):
        h.line([(u, 0.84, CORE + 0.09), (u, 0.74, CORE + 0.09), (u, 0.60, CORE + 0.11), (u, 0.36, CORE + 0.12), (u, 0.29, CORE + 0.12)], 0.02, "hose", 0.05)
    h.line([(0.12, 1.18, CORE + 0.09), (0.12, 1.27, CORE + 0.09), (0.30, 1.29, CORE + 0.09), (0.38, 1.24, CORE + 0.03)], 0.018, "safety", 0.05)
    # way up to the roof
    k = f.shift(-1.52, 0, 0)
    k.span((-0.24, 0.24), (0.68, 2.30), (CORE - 0.02, CORE + 0.032), "graphite", lv=1)
    F.ladder(f, (-1.52, FL - 0.02, CORE + 0.19), 2.64, 0.36, 0.28, 0.24, 0.17)


def desk(r):
    p = r.part("Pult")
    x = 2.1
    F.desk(r, p, x, 2.79, 0.78, FL, "steel", 0.98, holo=False, front=False)
    F.level_marks(r, p, (x - 0.26, 0.65, 2.86), 3, 0.26)
    # screen on a bent mast behind the desk: shows the hangar from above
    b = at(p, (x, 0, 0))
    b.beam((0.08, 0.95, 2.52), (0.08, 1.66, 2.60), 0.09, 0.05, "graphite", Z, 2)
    s = b.sub(bone_frame((0.08, 1.62, 2.645), X, Vector((0, 1, -0.12)).normalized(), Vector((0, 0.12, 1)).normalized()))
    s.plate(cut_rect(-0.37, 0.37, -0.28, 0.28, 0.06), -0.035, 0.025, "graphite", 0.01, lv=2)
    s.plate(cut_rect(-0.33, 0.33, -0.24, 0.24, 0.05), 0.01, 0.033, "screen", lv=1)
    s.frame((-0.17, 0.17), (-0.17, 0.17), (0.028, 0.04), 0.02, "glow_cyan")
    s.ring((0, 0, 0), Z, 0.06, 0.085, 0.028, 0.041, "glow_amber", 14)
    for u in (-1, 1):
        for k in range(3):
            s.box((u * 0.25, -0.13 + 0.12 * k, 0.034), (0.09, 0.035, 0.012), "glow_cyan" if (u, k) != (1, 2) else "glow_red")
    r.anchor("Bedienpult", (2.1, 0, 2.55), p)
    return p
