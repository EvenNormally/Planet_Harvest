"""Planet Harvest · visual overhaul hero models (01.12.2026, reference "Bergbau").

Fully modelled replacements whose silhouette reads at a glance: tracks, joints, booms and cladding are geometry.
Same file names, part names and clips as before, so the game code and prefabs keep working (the heavy vehicles are
fitted to their spec size by MachineModels.SpawnFitted).
Build:  blender --background --factory-startup --python build_coast.py -- Machines models_overhaul
"""
import math
import random

import ph_lib
import ph_kit2 as kit
from ph_lib import Model, model, trs, geo_box, geo_torus
from mathutils import Vector

WHITE, ORANGE, GREY, JOINT, RUBBER, STEEL = "paint_white", "paint_orange", "paint_grey", "joint", "rubber", "steel"


def beam(g, p0, p1, w, h, color, bevel=0.03, roll=0.0):
    d = [b - a for a, b in zip(p0, p1)]
    length = math.sqrt(sum(c * c for c in d))
    dx, dy, dz = (c / length for c in d)
    pitch = -math.degrees(math.asin(max(-1, min(1, dy))))
    yaw = math.degrees(math.atan2(dx, dz))
    mid = tuple((a + b) / 2 for a, b in zip(p0, p1))
    g.box(mid, (w, h, length), color, rot=(pitch, yaw, roll), bevel=bevel)


def rod(g, p0, p1, r, color, sides=8):
    g.tube([p0, p1], r, color, sides=sides)


def truss(g, a, b, half_w, half_h, color, lace=JOINT, panels=6, chord=0.16):
    """Lattice boom from a to b with a rectangular cross-section (4 chords, diagonal lacing on all sides)."""
    a, b = Vector(a), Vector(b)
    axis = (b - a).normalized()
    side = axis.cross(Vector((0, 1, 0)))
    if side.length < 1e-3:
        side = Vector((1, 0, 0))
    side.normalize()
    up = side.cross(axis).normalized()
    corners = [side * sx * half_w + up * sy * half_h for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    for c in corners:
        beam(g, tuple(a + c), tuple(b + c), chord, chord, color, bevel=0.02)
    for i in range(panels + 1):
        t = i / panels
        p = a + (b - a) * t
        for k in range(4):
            rod(g, tuple(p + corners[k]), tuple(p + corners[(k + 1) % 4]), chord * 0.32, lace, sides=6)
        if i < panels:
            q = a + (b - a) * (i + 1) / panels
            for k in range(4):
                c0, c1 = corners[k], corners[(k + 1) % 4]
                if i % 2:
                    rod(g, tuple(p + c0), tuple(q + c1), chord * 0.28, lace, sides=6)
                else:
                    rod(g, tuple(p + c1), tuple(q + c0), chord * 0.28, lace, sides=6)


def track(g, x, length, radius, width, seed=0):
    """Crawler track: individual shoes running around a stadium loop, road wheels, sprocket, idler and a skirt."""
    half = length / 2 - radius
    loop = []
    n_straight = int(half * 2 / 0.42)
    for i in range(n_straight):
        z = -half + i * (2 * half) / n_straight
        loop.append(((0, radius * 2, z), 0))         # top run
        loop.append(((0, 0.0, -z), 180))            # ground run
    for end, sgn in ((half, 1), (-half, -1)):
        for k in range(1, 8):
            a = k / 8 * math.pi
            loop.append(((0, radius - math.cos(a) * radius, end + sgn * math.sin(a) * radius), None))
    for (px, py, pz), roll in loop:
        cz = 0 if abs(pz) < half else (half if pz > 0 else -half)
        to_centre = Vector((0, radius - py, cz - pz))
        if to_centre.length > 1e-3:
            ang = math.degrees(math.atan2(to_centre.z, to_centre.y))
        else:
            ang = 0
        g.add(geo_box(), trs((x, py + 0.06, pz), (-ang, 0, 0), (width, 0.14, 0.38)), RUBBER, 0.02)
        g.add(geo_box(), trs((x, py + 0.06, pz), (-ang, 0, 0)) @ trs((0, -0.09, 0), (0, 0, 0), (width * 0.9, 0.06, 0.12)), JOINT, 0.0)
    for z in (half, -half):
        g.cyl((x, radius, z), (radius * 1.7, width * 0.7, radius * 1.7), GREY, rot=(0, 0, 90), n=10)
        g.cyl((x, radius, z), (radius * 0.7, width * 0.85, radius * 0.7), ORANGE, rot=(0, 0, 90), n=8)
    for k in range(5):
        z = -half + (k + 0.5) * 2 * half / 5
        g.cyl((x, radius * 0.75, z), (radius * 0.9, width * 0.6, radius * 0.9), JOINT, rot=(0, 0, 90), n=8)
    # frame and skirt
    g.box((x, radius * 1.15, 0), (width * 0.5, radius * 0.9, 2 * half), GREY, bevel=0.05)
    g.box((x + math.copysign(width * 0.5 + 0.05, x), radius * 1.55, 0), (0.08, radius * 0.75, 2 * half + radius), ORANGE, bevel=0.03)


def bucket(g, M, size=0.9):
    """One excavator bucket: a scoop (chiselled hull, dark steel) with a lip and three teeth, opening along +Z."""
    kit.stone(g, (0, 0, 0), (size, size * 0.8, size * 0.9), JOINT, chip=0.12, jitter=0.02, seed=3, matrix=M)
    g.add(geo_box(), M @ trs((0, size * 0.42, size * 0.38), (12, 0, 0), (size * 1.05, 0.1, size * 0.4)), STEEL, 0.02)
    for k in (-1, 0, 1):
        g.add(ph_lib.geo_cylinder(5, 0), M @ trs((k * size * 0.32, size * 0.46, size * 0.6), (80, 0, 0), (0.12, 0.3, 0.12)), STEEL, 0)


@model("Machines")
def BucketWheelDrill():
    m = Model("BucketWheelDrill", "Machines",
              "Großer Schaufelradbagger (T4/T5), Overhaul 2026-12: Raupenfahrwerk mit Einzelplatten, Drehkranz, verkleidetes "
              "Maschinenhaus mit Kabine, Fachwerkausleger, A-Mast mit Abspannseilen, Gegengewicht, Schaufelrad mit zehn "
              "Schaufeln (dreht um X).")
    rnd = random.Random(5)
    under = m.group("Unterwagen")
    for sx in (-1, 1):
        track(under, sx * 2.0, 6.4, 0.62, 1.0, seed=sx)
    under.box((0, 1.0, 0), (3.0, 0.7, 3.6), GREY, bevel=0.08)
    under.cyl((0, 1.45, 0), (2.8, 0.3, 2.8), JOINT, n=16)
    under.cyl((0, 1.62, 0), (2.5, 0.08, 2.5), ORANGE, n=16)

    body = m.group("Oberbau", (0, 1.7, 0))
    # turntable deck
    body.box((0, 1.9, -0.6), (4.0, 0.35, 5.6), GREY, bevel=0.08)
    body.box((0, 2.12, -0.6), (4.1, 0.1, 5.7), ORANGE, bevel=0.03)
    # machine house: white cladding panels with gaps, chamfered roof, orange edge bands, cyan light strips
    hx0, hx1, hz0, hz1, hy0, hy1 = -1.7, 1.7, -2.8, 1.2, 2.17, 4.3
    body.box((0, (hy0 + hy1) / 2, (hz0 + hz1) / 2), (hx1 - hx0 - 0.1, hy1 - hy0, hz1 - hz0 - 0.1), GREY, bevel=0.08)
    for sx in (-1, 1):
        for k in range(4):
            z = hz0 + 0.5 + k * 0.95
            body.box((sx * (hx1 + 0.02), 3.15, z), (0.08, 1.6, 0.86), WHITE, bevel=0.04)
        body.box((sx * (hx1 + 0.07), 2.3, (hz0 + hz1) / 2), (0.08, 0.16, hz1 - hz0), ORANGE, bevel=0.02)
        body.box((sx * (hx1 + 0.08), 4.0, (hz0 + hz1) / 2 - 0.3), (0.05, 0.08, 2.6), "glow_cyan", bevel=0.0)
        for k in range(3):
            body.box((sx * (hx1 + 0.09), 3.15, hz0 + 0.9 + k * 1.1), (0.05, 0.9, 0.12), JOINT, bevel=0.0)
    body.box((0, 3.2, hz0 - 0.02), (3.2, 1.8, 0.08), WHITE, bevel=0.04)
    body.box((0, hy1 + 0.18, (hz0 + hz1) / 2), (3.2, 0.36, hz1 - hz0 - 0.3), WHITE, bevel=0.12)
    body.box((0, hy1 + 0.4, (hz0 + hz1) / 2 - 0.4), (1.6, 0.3, 1.4), GREY, bevel=0.06)
    for k in range(4):
        body.cyl((-0.5 + k * 0.34, hy1 + 0.62, -1.4), (0.22, 0.2, 0.22), JOINT, n=8)
    # cabin at the front right with slanted glass
    cab = (1.15, 3.4, 1.65)
    body.box((cab[0], cab[1], cab[2] - 0.2), (1.3, 1.7, 1.2), WHITE, bevel=0.1)
    body.add(geo_box(), trs((cab[0], cab[1] + 0.15, cab[2] + 0.42), (-14, 0, 0), (1.1, 1.1, 0.06)), "glass", 0.0)
    body.box((cab[0], cab[1] + 0.85, cab[2] + 0.1), (1.4, 0.12, 1.5), ORANGE, bevel=0.04)
    body.box((cab[0] + 0.67, cab[1] + 0.1, cab[2] - 0.2), (0.04, 0.7, 0.8), "glass", bevel=0.0)
    body.box((cab[0], cab[1] - 0.72, cab[2] + 0.38), (1.2, 0.08, 0.08), "glow_cyan", bevel=0.0)
    # counterweight boom and block at the back
    truss(body, (0, 4.2, -2.6), (0, 3.7, -6.0), 0.55, 0.42, WHITE, panels=4, chord=0.18)
    cw = trs((0, 3.2, -6.4))
    kit.stone(body, (0, 0, 0), (2.6, 1.8, 1.4), GREY, chip=0.18, jitter=0.0, seed=9, matrix=cw)
    for y in (-0.45, 0.45):
        body.add(geo_box(), cw @ trs((0, y, -0.71), (0, 0, 0), (2.2, 0.22, 0.04)), ORANGE, 0.0)
    body.add(geo_box(), cw @ trs((0, 0, -0.73), (0, 0, 0), (0.5, 0.2, 0.04)), "glow_cyan", 0.0)
    # A-frame mast with stay cables to the boom tip and the counterweight
    apex = (0, 7.2, -1.2)
    for sx in (-1, 1):
        beam(body, (sx * 1.3, 4.4, -0.2), apex, 0.26, 0.26, ORANGE, bevel=0.04)
        beam(body, (sx * 1.3, 4.4, -2.4), apex, 0.22, 0.22, WHITE, bevel=0.04)
    body.cyl(apex, (0.5, 0.7, 0.5), JOINT, rot=(0, 0, 90), n=10)
    tip = (0, 3.5, 5.7)
    for sx in (-0.12, 0.12):
        rod(body, (sx, apex[1], apex[2]), (sx, tip[1] + 0.5, tip[2] - 0.6), 0.035, JOINT, sides=5)
        rod(body, (sx, apex[1], apex[2]), (sx, 4.0, -6.2), 0.035, JOINT, sides=5)
    # main boom: lattice from the house front to the wheel hub, joint pin and hydraulic cylinder
    root = (0, 3.3, 1.2)
    truss(body, root, tip, 0.62, 0.5, WHITE, panels=7, chord=0.2)
    body.cyl(root, (0.7, 1.6, 0.7), JOINT, rot=(0, 0, 90), n=10)
    beam(body, (0, 2.4, 0.9), (0, 3.0, 3.2), 0.32, 0.32, JOINT, bevel=0.04)
    rod(body, (0, 2.95, 3.0), (0, 3.15, 3.9), 0.09, STEEL, sides=8)
    body.box((0, 3.15, 3.9), (0.5, 0.4, 0.3), ORANGE, bevel=0.05)
    for k in range(5):
        body.box((0.68, 3.3 + (tip[1] - 3.3) * (k + 0.5) / 5 - 0.18, 1.2 + (tip[2] - 1.2) * (k + 0.5) / 5),
                 (0.06, 0.08, 0.5), "glow_cyan" if k % 2 == 0 else ORANGE, bevel=0.0)
    # chute from the wheel along the boom
    beam(body, (0.0, 2.9, 5.0), (0.0, 2.6, 2.0), 0.7, 0.18, ORANGE, bevel=0.03)

    hub = (0, 2.9, 6.6)
    wheel = m.group("Schaufelrad", hub, parent=body)
    R = 2.1
    wheel.cyl(hub, (1.0, 1.3, 1.0), ORANGE, rot=(0, 0, 90), n=12)
    wheel.cyl(hub, (0.5, 1.5, 0.5), JOINT, rot=(0, 0, 90), n=10)
    wheel.torus(hub, 0.75, 0.12, "glow_cyan", rot=(0, 0, 90), n=16, m=4)
    for sx in (-0.42, 0.42):
        wheel.torus((sx, hub[1], hub[2]), 2 * R * 0.84, 0.22, GREY, rot=(0, 0, 90), n=24, m=4)
    for i in range(10):
        a = math.radians(i * 36)
        p = (0, hub[1] + math.cos(a) * R * 0.42, hub[2] + math.sin(a) * R * 0.42)
        for sx in (-0.42, 0.42):
            beam(wheel, (sx, hub[1], hub[2]), (sx, hub[1] + math.cos(a) * R * 0.82, hub[2] + math.sin(a) * R * 0.82), 0.14, 0.14, ORANGE, bevel=0.02)
        M = trs((0, hub[1] + math.cos(a) * R, hub[2] + math.sin(a) * R), (-math.degrees(a) - 90, 0, 0))
        bucket(wheel, M, 0.95)
    lamp = m.group("Statusleuchte", (apex[0], apex[1] + 0.5, apex[2]), parent=body)
    lamp.ico((apex[0], apex[1] + 0.5, apex[2]), (0.3, 0.3, 0.3), "glow_cyan")
    m.build()
    m.begin_clip("Work", 48)
    m.spin("Schaufelrad", (1, 0, 0), 1)
    m.wave("Oberbau", (0, 1, 0), 12)
    return m


# ====================================================================== vegetation and rocks (reference "Hafenstadt")

def leaf(g, base, yaw, length, width, lift, droop, color, rib, seed=0, segments=7):
    """Broad curved leaf: V-folded blade with a midrib, both sides closed (visible from below), lit like foliage."""
    rnd = random.Random(seed)
    yr = math.radians(yaw)
    fwd = Vector((math.sin(yr), 0, math.cos(yr)))
    side = Vector((math.cos(yr), 0, -math.sin(yr)))
    up = Vector((0, 1, 0))
    rows = []
    for i in range(segments + 1):
        t = i / segments
        # rises, then droops towards the tip
        centre = Vector(base) + fwd * length * t + up * (lift * math.sin(t * math.pi * 0.62) - droop * t * t)
        w = width * math.sin(math.pi * min(1.0, t * 1.08)) ** 0.8 * (1 - 0.15 * t)
        fold = 0.18 * w
        rows.append((centre - side * w + up * (-fold * 0.2), centre + up * fold * 0.4, centre + side * w + up * (-fold * 0.2)))
    verts, faces = [], []
    for l, c, r in rows:
        verts.extend([tuple(l), tuple(c), tuple(r)])
    n = len(rows)
    for i in range(n - 1):
        a = i * 3
        b = a + 3
        faces.append((a, a + 1, b + 1, b))
        faces.append((a + 1, a + 2, b + 2, b + 1))
    off = len(verts)
    for l, c, r in rows:
        verts.extend([tuple(Vector(l) - up * 0.012), tuple(Vector(c) - up * 0.02), tuple(Vector(r) - up * 0.012)])
    for i in range(n - 1):
        a = off + i * 3
        b = a + 3
        faces.append((b, b + 1, a + 1, a))
        faces.append((b + 1, b + 2, a + 2, a + 1))
    g.add((verts, faces), trs(), color, 0, world=False)
    g.tube([tuple(rows[i][1]) for i in range(0, n - 1)], 0.018 * length, rib, sides=4)


@model("Vegetation")
def Fern():
    m = Model("Fern", "Vegetation", "Breite Blattpflanze (ca. 1 m), Overhaul 2026-12: sieben gewölbte Blätter mit Mittelrippe, türkisgrün.")
    g = m.group("Farn")
    rnd = random.Random(4)
    for k in range(7):
        yaw = k * 360 / 7 + rnd.uniform(-12, 12)
        length = rnd.uniform(0.75, 1.05)
        leaf(g, (0, 0.05, 0), yaw, length, length * 0.24, length * 0.55, length * 0.45,
             "leaf_teal" if k % 3 else "leaf", "leaf_dark", seed=k)
    g.ico((0, 0.05, 0), (0.22, 0.14, 0.22), "leaf_dark", seed=2)
    return m.build()


def mushroom(g, height, cap_r, cap_color, tilt=0.0, seed=0, spots=True):
    rnd = random.Random(seed)
    tz = math.radians(tilt)
    top = (math.sin(tz) * height, height, 0)
    # stem: slightly bulging lathe, leaning with the tilt
    prof = [(0, 0), (cap_r * 0.26, 0), (cap_r * 0.30, height * 0.08), (cap_r * 0.2, height * 0.45), (cap_r * 0.17, height * 0.9),
            (cap_r * 0.2, height), (0, height)]
    g.lathe(prof, (0, 0, 0), "stem", rot=(0, 0, -tilt), n=7)
    M = trs(top, (0, 0, -tilt))
    # cap: rounded dome with a turned-down rim (low-poly facets), lighter gill ring underneath
    cap = [(0, cap_r * 0.62), (cap_r * 0.45, cap_r * 0.56), (cap_r * 0.8, cap_r * 0.38), (cap_r * 1.0, cap_r * 0.12),
           (cap_r * 0.98, -cap_r * 0.02), (cap_r * 0.82, 0.0), (0, 0.04)]
    g.add(ph_lib.geo_lathe(cap, 18, True), M, cap_color, 0)
    gills = [(cap_r * 0.2, 0.02), (cap_r * 0.8, 0.02), (cap_r * 0.78, -0.01), (cap_r * 0.2, -0.01)]
    g.add(ph_lib.geo_lathe(gills, 18, True), M, "stem", 0)
    for k in range(14):
        a = k * 2 * math.pi / 14
        g.add(geo_box(), M @ trs((math.sin(a) * cap_r * 0.5, 0.0, math.cos(a) * cap_r * 0.5), (0, math.degrees(a), 0),
                                 (0.015, 0.05, cap_r * 0.55)), "dots", 0)
    if spots:
        for k in range(7):
            a = rnd.uniform(0, 2 * math.pi)
            r = rnd.uniform(0.25, 0.78) * cap_r
            y = cap_r * 0.62 * (1 - (r / cap_r) ** 2 * 0.75)
            s = rnd.uniform(0.09, 0.15) * cap_r
            g.add(ph_lib.geo_ico(1, 0.1, k), M @ trs((math.sin(a) * r, y, math.cos(a) * r), (rnd.uniform(-20, 20), 0, 0),
                                                       (s, s * 0.35, s)), "dots", 0)


@model("Props")
def Mushroom_Tall():
    m = Model("Mushroom_Tall", "Props", "Hoher Pilz (ca. 3 m), Overhaul 2026-12: facettierter rosa Hut mit Lamellenring und Punkten.")
    g = m.group("Pilz")
    mushroom(g, 2.3, 1.0, "cap_pink", tilt=6, seed=1)
    return m.build()


@model("Props")
def Mushroom_Short():
    m = Model("Mushroom_Short", "Props", "Kleiner oranger Pilz (ca. 1 m), Overhaul 2026-12.")
    g = m.group("Pilz")
    mushroom(g, 0.7, 0.55, "cap_orange", tilt=-8, seed=2)
    return m.build()


def boulder(g, size, seed, colors=("coast_stone", "coast_stone_light"), facets=22):
    """Faceted boulder: convex hull of jittered points on a flattened ellipsoid (big planar facets), plus a smaller
    stone leaning against it."""
    rnd = random.Random(seed)
    pts = []
    for i in range(facets):
        z = 1 - 2 * (i + 0.5) / facets
        r = math.sqrt(max(0, 1 - z * z))
        a = i * 2.39996 + rnd.uniform(-0.3, 0.3)
        p = Vector((math.cos(a) * r, z, math.sin(a) * r))
        p *= rnd.uniform(0.82, 1.0)
        pts.append(Vector((p.x * size[0] / 2, max(p.y, -0.6) * size[1] / 2 + size[1] * 0.42, p.z * size[2] / 2)))
    g.add(kit._hull(pts), trs(), colors[0], 0)
    small = [Vector((rnd.uniform(-1, 1) * size[0] * 0.22, rnd.uniform(0, 1) * size[1] * 0.35,
                     rnd.uniform(-1, 1) * size[2] * 0.2)) for _ in range(12)]
    g.add(kit._hull(small), trs((size[0] * 0.5, 0, size[2] * 0.25)), colors[1], 0)


@model("Props")
def Rock_A():
    m = Model("Rock_A", "Props", "Kleiner violetter Stein, facettiert (Overhaul 2026-12).")
    boulder(m.group("Stein"), (0.8, 0.5, 0.7), 11)
    return m.build()


@model("Props")
def Rock_B():
    m = Model("Rock_B", "Props", "Flacher violetter Stein, facettiert (Overhaul 2026-12).")
    boulder(m.group("Stein"), (1.2, 0.45, 0.9), 13)
    return m.build()


@model("Props")
def Rock_Boulder():
    m = Model("Rock_Boulder", "Props", "Großer Felsbrocken (ca. 2.4 m), facettiert, violettgrau mit Moos (Overhaul 2026-12).")
    g = m.group("Stein")
    boulder(g, (2.6, 2.0, 2.2), 17)
    rnd = random.Random(3)
    for k in range(5):
        g.ico((rnd.uniform(-0.6, 0.6), 1.75 + rnd.uniform(-0.1, 0.1), rnd.uniform(-0.5, 0.5)), (0.6, 0.12, 0.5), "moss", jitter=0.3, seed=k)
    return m.build()
