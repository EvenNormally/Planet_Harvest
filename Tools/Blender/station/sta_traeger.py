"""Orbital station, the 96 m truss: lattice girder, eight solar wings, radiators, cable trays, boxes, robot crane, dish."""
import math

from mathutils import Matrix, Vector

import station_layout as L
from sta_huelle import beacon, quad
from sta_innen import corners, label, quilt
from station_kit import Pen, X, Y, Z, bone_frame, dice, trs

BAY = 3.0
C = Vector((0, L.TRUSS_Y, L.TRUSS_Z))
H = L.TRUSS_HALF
DRUM_R, COLLAR_IN, COLLAR_OUT = 1.90, 1.95, 2.20


def at(x, y=0.0, z=0.0):
    return (x, L.TRUSS_Y + y, L.TRUSS_Z + z)


def girder(p):
    q = Pen(p)
    ends = L.TRUSS_LONG
    for sy in (-1, 1):
        for sz in (-1, 1):
            q.box(at(0, sy * H, sz * H), (2 * ends, 0.17, 0.17), "st_white", bevel=0.02, lv=2)
    n = int(round(2 * ends / BAY))
    for i in range(n + 1):
        x = -ends + BAY * i
        if q.lod == 2 and i % 4:
            continue
        x = min(max(x, -ends + 0.14), ends - 0.14)
        for s in (-1, 1):
            q.tube(at(x, s * H, -H + 0.05), at(x, s * H, H - 0.05), 0.055, "st_shell", 8, chamfer=0, lv=2)
            q.tube(at(x, -H + 0.05, s * H), at(x, H - 0.05, s * H), 0.055, "st_shell", 8, chamfer=0, lv=2)
        if q.lod == 0:
            for sy in (-1, 1):
                for sz in (-1, 1):
                    q.box(at(x, sy * H, sz * H), (0.34, 0.25, 0.25), "st_shade", bevel=0.02)
    if q.lod < 2:
        gussets(q, n)
    for i in range(n):
        x0, x1 = -ends + BAY * i + 0.1, -ends + BAY * (i + 1) - 0.1
        if i % 2:
            x0, x1 = x1, x0
        if q.lod == 2:
            continue
        for s in (-1, 1):
            q.tube(at(x0, s * H, -H + 0.06), at(x1, s * H, H - 0.06), 0.042, "st_metal", 6, chamfer=0, lv=1)
            q.tube(at(x0, -H + 0.06, s * H), at(x1, H - 0.06, s * H), 0.042, "st_metal", 6, chamfer=0, lv=1)
            if q.lod == 0 and abs(x0 + x1) < 60:        # thin wire across the other way, passes inside of the brace
                w = s * (H - 0.07)
                q.beam_box(at(x1, w, -H + 0.09), at(x0, w, H - 0.09), 0.020, "st_seam", 0)
                q.beam_box(at(x1, -H + 0.09, w), at(x0, H - 0.09, w), 0.020, "st_seam", 0)
    for s in (-1, 1):                           # end plates
        q.box(at(s * (ends + 0.02), 0, 0), (0.12, 2 * H + 0.3, 2 * H + 0.3), "st_shell", bevel=0.03, lv=2)
        q.box(at(s * (ends + 0.10), 0, 0), (0.10, 1.3, 1.3), "st_foil", bevel=0.03, lv=1)
        f = q.sub(bone_frame(at(s * (ends + 0.08), 0, 0), (0, 0, -s), Y, (s, 0, 0)))            # z away from the end
        for e in (-1, 1):
            quad(f.move(0, e * 1.0, 0))
            for k in (-1, 1):
                beacon(f.move(k * 1.18, e * 1.18, 0), "glow_orange" if s < 0 else "glow_mint", 0.06)
        if f.lod == 0:
            quilt(f, (-0.60, 0.60), (-0.60, 0.60), (0.05, 0.095), 3, 3, "st_foil", 0.014, 0.035)
            for e in (-1, 1):
                f.handle((e * 1.05, -0.5, 0), (e * 1.05, 0.5, 0), (0, 0, 0.09), 0.02, "st_metal")
    # drums the wings turn on
    for x in L.WINGS:
        q.tube(at(x - 0.78), at(x + 0.78), DRUM_R, "st_shade", 40, chamfer=0.04, lv=2)
        for e in (-0.72, 0, 0.72):
            q.ring(at(x + e), X, DRUM_R - 0.03, DRUM_R + 0.028, -0.03, 0.03, "st_metal", 40, 0.0, lv=0)
        for s in (-1, 1):
            q.tube(at(x + s * 0.77), at(x + s * 0.92), 1.35, "st_foil_dark", 28, lv=1)
            if q.lod == 0:                              # bearing with its bolts, slip ring in the middle
                f = q.sub(bone_frame(at(x + s * 0.92), (0, 0, -s), Y, (s, 0, 0)))
                f.hoop((0, 0, 0), Z, 1.02, 1.20, -0.02, 0.035, "st_metal", 32)
                for k in range(16):
                    a = math.radians(22.5 * k)
                    f.screw((math.cos(a) * 1.11, math.sin(a) * 1.11, 0.035), Z, 0.030, "st_seam")
                f.tube((0, 0, -0.02), (0, 0, 0.10), 0.34, "st_dark", 16, chamfer=0)


def gussets(q, n):
    """Plates with bolts over the nodes on both outer faces, two rails for the crane on the planet side, on brackets."""
    ends = L.TRUSS_LONG
    shape = [(-0.30, -0.07), (0.30, -0.07), (0.30, 0.05), (0.12, 0.30), (-0.12, 0.30), (-0.30, 0.05)]
    for i in range(1, n):
        x = -ends + BAY * i
        drum = min(abs(x - w) for w in L.WINGS) < 1.35
        for sy in (-1, 1):
            if not drum:
                q.box(at(x, sy * H, -(H + 0.155)), (0.14, 0.10, 0.07), "st_seam", bevel=0, lv=1)
            for sz in (-1, 1):
                if drum:
                    continue
                top = q.sub(bone_frame(at(x, sy * H, sz * H), X, (0, 0, -sz), (0, sy, 0)))
                side = q.sub(bone_frame(at(x, sy * H, sz * H), X, (0, -sy, 0), (0, 0, sz)))
                for f, there in ((top, not (sy < 0 and abs(x) < 2) and not (sy > 0 and x == -9)), (side, True)):
                    if there:
                        f.plate(shape, 0.075, 0.142, "st_white", 0, lv=1)
                        if f.lod == 0 and abs(x) < 16:
                            for u, v in ((-0.21, 0.0), (0.21, 0.0)):
                                f.screw((u, v, 0.142), Z, 0.026, "st_seam")
    for sy in (-1, 1):
        q.box(at(0, sy * H, -(H + 0.205)), (2 * ends - 0.5, 0.06, 0.06), "st_metal", bevel=0, lv=1)


def trays(p):
    """Cable trays, hand rails, boxes and lamps on the truss."""
    q = Pen(p)
    free = lambda x, reach: all(abs(x - w) > reach for w in L.WINGS)
    n = int(2 * L.TRUSS_LONG / BAY)
    rnd = dice("truss")
    for i in range(n):
        x = -L.TRUSS_LONG + BAY * (i + 0.5)
        if not free(x, 2.45):
            continue
        # trays inside the girder: visible through the lattice
        q.span((x - 1.505, x + 1.505), (L.TRUSS_Y - H + 0.035, L.TRUSS_Y - H + 0.235), (L.TRUSS_Z - 0.35, L.TRUSS_Z + 0.35), "st_shade", 0.0, lv=1)
        if q.lod == 0:
            for k, c in enumerate(("st_black", "st_orange", "st_dark", "st_mint", "st_black")):
                y = L.TRUSS_Y - H + 0.265
                q.tube((x - 1.5, y, L.TRUSS_Z - 0.24 + k * 0.12), (x + 1.5, y, L.TRUSS_Z - 0.24 + k * 0.12), 0.042, c, 6, chamfer=0)
            q.box(at(x, -H + 0.27, 0), (0.08, 0.16, 0.74), "st_seam", bevel=0)
            for k in range(5):                              # plugs in the cables
                e = (-0.95, 0.55, -0.45, 1.05, -0.75)[(k + i) % 5]
                q.box((x + e, L.TRUSS_Y - H + 0.265, L.TRUSS_Z - 0.24 + k * 0.12), (0.16, 0.098, 0.098), ("st_metal", "st_foil", "st_seam")[(k + i) % 3], bevel=0)
            for s in (-1, 1)[i % 2:][:1]:
                q.handle(at(x - 0.9, H + 0.08, s * H), at(x + 0.9, H + 0.08, s * H), (0, 0.10, 0), 0.02, "st_metal" if i % 3 else "st_orange")
        near = abs(x) < 19 and abs(x) > 3
        kind = rnd.randrange(5)
        side = rnd.choice((-1, 1))
        c = rnd.choice(("st_white", "st_white", "st_shell", "st_foil"))
        if kind < 3 or near:
            wide, high = rnd.uniform(1.3, 2.3), rnd.uniform(0.9, 1.5)
            f = q.sub(trs(at(x, 0, side * (H + 0.24)), (0, 0 if side > 0 else 180, 0)))
            f.box((0, 0, 0), (wide, high, 0.42), c, bevel=0.03, lv=1)
            for sx in (-1, 1):
                f.box((sx * wide * 0.32, 0, -0.18), (0.12, 2 * H + 0.12, 0.20), "st_seam", bevel=0, lv=0)
            if q.lod == 0:
                corners(f, (-wide / 2, wide / 2), (-high / 2, high / 2), 0.21, 0.022, inset=0.055)
                for e in (-1, 1):
                    f.box((e * (wide / 2 + 0.005), 0, 0.02), (0.05, high * 0.5, 0.12), "st_seam", bevel=0)
                f.handle((-0.22, high / 2, 0.06), (0.22, high / 2, 0.06), (0, 0.075, 0), 0.016, "st_orange")
                if c == "st_foil":
                    quilt(f, (-wide * 0.36, wide * 0.36), (-high * 0.32, high * 0.32), (0.19, 0.238), 4, 2, "st_foil_dark", 0.016, 0.035)
                elif kind == 0:
                    f.louvre((-wide * 0.36, wide * 0.36), (-high * 0.32, high * 0.32), (0.205, 0.27), 8, "st_shade", "st_seam", "st_dark")
                else:
                    f.panel((-wide * 0.42, -0.02), (-high * 0.4, high * 0.4), (0.19, 0.235), "st_shell", bevel=0.01, rivets=True)
                    f.panel((0.02, wide * 0.42), (-high * 0.4, high * 0.4), (0.19, 0.235), "st_shell", bevel=0.01, rivets=True)
                    f.box((wide * 0.21, -high * 0.22, 0.238), (0.3, 0.07, 0.02), "st_orange", bevel=0)
        if q.lod == 0 and kind == 4:
            b = at(x, H + 0.05, 0)
            q.span((x - 0.5, x + 0.5), (L.TRUSS_Y + H - 0.02, L.TRUSS_Y + H + 0.16), (L.TRUSS_Z - H - 0.06, L.TRUSS_Z + H + 0.06), "st_shell", 0.02)
            q.tube((b[0], b[1] + 0.1, b[2]), (b[0], b[1] + 1.7, b[2]), 0.022, "st_metal", 6, chamfer=0)
            q.tube((b[0], b[1] + 1.65, b[2]), (b[0], b[1] + 1.8, b[2]), 0.05, "st_orange", 8, chamfer=0)


def wing(r, p, index, x, s):
    """One wing: collar on the drum, yoke, mast, two blankets with a grid of cells. Joint = middle of the truss."""
    q = Pen(p)
    o = -0.36 * s                           # the two collars of a station sit side by side
    f = q.sub(Matrix.Translation(Vector(at(x))) @ (Matrix.Identity(4) if s > 0 else trs((0, 0, 0), (180, 0, 0))))   # local y = away from the truss
    f.ring((o, 0, 0), X, COLLAR_IN, COLLAR_OUT, -0.27, 0.27, "st_white", 44, 0.03, lv=2)
    f.ring((o, 0, 0), X, COLLAR_OUT - 0.02, COLLAR_OUT + 0.06, -0.08, 0.08, "st_metal", 44, 0.0, lv=0)
    if f.lod == 0:
        for k in range(20):
            a = math.radians(18 * k)
            for e in ((-0.18, 0.18)[k % 2],):
                f.screw((o + e, math.cos(a) * COLLAR_OUT, math.sin(a) * COLLAR_OUT), (0, math.cos(a), math.sin(a)), 0.032, "st_seam")
    f.loft([[(o - 0.25, 2.08, -0.80), (o + 0.25, 2.08, -0.80), (o + 0.25, 2.08, 0.80), (o - 0.25, 2.08, 0.80)],
            [(-0.36, 3.15, -0.42), (0.36, 3.15, -0.42), (0.36, 3.15, 0.42), (-0.36, 3.15, 0.42)]], "st_shell", 0.03, lv=2)
    f.tube((0, 3.10, 0), (0, L.WING_IN - 0.05, 0), 0.34, "st_foil", 20, lv=2)
    f.tube((0, 3.35, 0), (0, 3.50, 0), 0.40, "st_metal", 20, lv=0)
    y0, y1, wide = L.WING_IN, L.WING_OUT, L.WING_WIDE
    inner = 0.42
    # deployment boxes at both ends
    f.box((0, y0 + 0.05, 0), (2 * wide + 0.1, 0.30, 0.42), "st_white", bevel=0.03, lv=2)
    f.box((0, y1 + 0.02, 0), (2 * wide + 0.1, 0.22, 0.30), "st_white", bevel=0.03, lv=2)
    for e in (-1, 1):
        f.beam_box((e * 0.3, 3.3, 0), (e * (wide - 0.6), y0 - 0.06, 0), 0.10, "st_metal", 0)
    if f.lod == 0:                              # latches and lids of the boxes, lead along the yoke
        for y, deep, high in ((y0 + 0.05, 0.21, 0.30), (y1 + 0.02, 0.15, 0.22)):
            for z in (-1, 1):
                f.box((0, y, z * deep), (2 * wide - 0.5, high * 0.46, 0.024), "st_shell", bevel=0)
                for k in range(6):
                    f.box((-4.6 + 1.84 * k, y + high * 0.33, z * deep), (0.24, high * 0.30, 0.064), "st_seam", bevel=0)
        for e in (-1, 1):
            f.rail([(e * 0.10, 2.9, 0.44), (e * 0.10, 3.2, 0.46), (e * 0.10, 3.42, 0.44), (e * 0.10, y0 - 0.02, 0.17)], 0.028, ("st_dark", "st_orange")[e > 0], 0.10, 5)
    # mast
    if f.lod < 2:
        for k in range(3):
            a = math.radians(120 * k)
            f.tube((math.cos(a) * 0.19, y0, math.sin(a) * 0.19), (math.cos(a) * 0.19, y1, math.sin(a) * 0.19), 0.028, "st_metal", 6, chamfer=0, lv=1)
        if f.lod == 0:
            n = 36
            for i in range(1, n):
                y = y0 + (y1 - y0) * i / n
                f.tube((0, y - 0.018, 0), (0, y + 0.018, 0), 0.235 if i % 2 == 0 else 0.170, "st_shade" if i % 2 == 0 else "st_seam", 6, chamfer=0, lv=0)
    else:
        f.box((0, (y0 + y1) / 2, 0), (0.26, y1 - y0, 0.26), "st_shade", lv=2)
    cols, rows = 5, 24
    for e in (-1, 1):
        a, b = sorted((e * inner, e * wide))
        lo, hi = y0 + 0.17, y1 - 0.07
        if f.lod == 2:
            f.span((a, b), (lo, hi), (-0.025, 0.025), "st_solar", 0.0, lv=2)
            continue
        if f.lod == 1:
            f.span((a, b), (lo, hi), (-0.025, 0.025), "st_solar", 0.0, lv=1)
            for i in range(1, 7):
                y = lo + (hi - lo) * i / 7
                f.span((a + 0.01, b - 0.01), (y - 0.03, y + 0.03), (-0.035, 0.035), "st_solar_line", 0.0, lv=1)
            for i in (0, 1, 2):
                u = a + (b - a) * i / 2
                f.span((u - 0.03, u + 0.03), (lo - 0.012, hi + 0.012), (-0.045, 0.045), "st_solar_line", 0.0, lv=1)
            continue
        f.span((a, b), (lo, hi), (-0.012, 0.012), "st_solar_line", 0.0, lv=0)
        dx, dy = (b - a) / cols, (hi - lo) / rows
        for i in range(cols):
            for j in range(rows):
                dark = (i * 7 + j * 3) % 11 == 0
                f.span((a + dx * i + 0.022, a + dx * (i + 1) - 0.022), (lo + dy * j + 0.022, lo + dy * (j + 1) - 0.022), (-0.022, 0.022), "st_solar_dark" if dark else "st_solar", 0.0, lv=0)
            for k in (1, 2):                # conductors on the cells
                u = a + dx * (i + k / 3)
                f.span((u - 0.007, u + 0.007), (lo + 0.03, hi - 0.03), (-0.0275, 0.0275), "st_solar_line", 0.0, lv=0)
        for j in range(rows):
            y = lo + dy * (j + 0.5)
            f.span((a + 0.032, b - 0.032), (y - 0.006, y + 0.006), (-0.0246, 0.0246), "st_solar_line", 0.0, lv=0)
        for j in range(4, rows, 4):         # hinges of the folding blanket
            y = lo + dy * j
            f.tube((a + 0.012, y, 0), (b - 0.012, y, 0), 0.036, "st_metal", 6, chamfer=0, lv=0)
            for u in (a + dx, a + dx * 2.5, a + dx * 4):
                f.box((u, y, 0), (0.12, 0.085, 0.092), "st_shade", bevel=0, lv=0)
        for u in (a, b):                    # edge cables
            f.span((u - 0.025, u + 0.025), (lo - 0.05, hi + 0.05), (-0.042, 0.042), "st_metal", 0.0, lv=0)


def radiators(p):
    """White folding radiators behind the truss, three panels side by side."""
    q = Pen(p)
    for x in L.RADIATORS:
        z0 = L.TRUSS_Z + H + 0.95
        q.box((x, L.TRUSS_Y - 0.2, z0 - 0.40), (7.6, 0.5, 0.91), "st_shell", bevel=0.03, lv=2)
        for sx in (-2.6, 0, 2.6):
            q.box((x + sx, L.TRUSS_Y - 0.2, z0 - 0.72), (0.3, 1.9, 0.30), "st_seam", bevel=0, lv=2)
        for k in (-1, 0, 1):
            u = x + k * 2.55
            n, long = 7, 1.62
            tilt = 7.0
            if q.lod == 2:
                q.box((u, L.TRUSS_Y - 0.2, z0 + n * long / 2 - 0.05), (2.35, 0.08, n * long), "st_white", lv=2)
                continue
            z, y = z0 - 0.02, L.TRUSS_Y - 0.2
            for i in range(n):                          # the panels stay slightly folded
                a = math.radians(tilt if i % 2 == 0 else -tilt)
                dz, dy = math.cos(a) * long, math.sin(a) * long
                f = q.sub(trs((u, y + dy / 2, z + dz / 2), (-tilt if i % 2 == 0 else tilt, 0, 0)))
                f.box((0, 0, 0), (2.35, 0.05, long - 0.07), "st_white", bevel=0.012, lv=1)
                if q.lod == 0:
                    for e in range(6):                  # coolant tubes under a thin sheet
                        f.box((-0.95 + e * 0.38, 0, 0), (0.05, 0.068, long - 0.22), "st_shell", bevel=0)
                    for e in (-1, 1):
                        f.box((e * 1.14, 0, 0), (0.06, 0.09, long - 0.05), "st_shade", bevel=0)
                if q.lod == 0:
                    for e in (-1, 1):                   # valve block on every panel
                        f.box((e * 1.02, 0.03, 0.0), (0.09, 0.05, 0.16), "st_seam", bevel=0)
                    if i < n - 1:                       # flexible lines over the fold, knuckles
                        d, g, o = Vector((0, dy, dz)) / long, Vector((0, -dy, dz)) / long, Vector((u, y + dy, z + dz))
                        for e in (-1, 1):
                            side, up = Vector((e * 1.03, 0, 0)), Vector((0, 0.10, 0))
                            q.rail([o + side - d * 0.19, o + side - d * 0.17 + up, o + side + g * 0.17 + up, o + side + g * 0.19], 0.020, "st_dark", 0.05, 5)
                        for e in (-0.62, 0.0, 0.62):
                            q.box(o + Vector((e, 0, 0)), (0.14, 0.12, 0.12), "st_shade", bevel=0)
                z, y = z + dz, y + dy
                q.tube((u - 1.2, y, z), (u + 1.2, y, z), 0.045, "st_metal", 8, chamfer=0, lv=1)
            q.rail([(u, L.TRUSS_Y - 0.2, z0 - 0.3), (u, L.TRUSS_Y - 0.2, z0 + 0.05)], 0.09, "st_metal", 0, 8)
        for e in (-0.18, 0.18):
            q.rail([(x + e - 3.4, L.TRUSS_Y - 0.2 + 0.28, z0 - 0.45 + e), (x + e + 3.4, L.TRUSS_Y - 0.2 + 0.28, z0 - 0.45 + e)], 0.05, "st_metal", 0, 8)


def crane(p):
    """Long white robot crane parked on the planet side of the truss."""
    q = Pen(p)
    z = L.TRUSS_Z - H
    q.box((-6.0, L.TRUSS_Y - 0.5, z - 0.14), (1.5, 1.7, 0.42), "st_shade", bevel=0.04, lv=2)
    q.tube((-6.0, L.TRUSS_Y - 0.4, z - 0.32), (-6.0, L.TRUSS_Y - 0.4, z - 1.0), 0.33, "st_white", 20, lv=2)
    a, b, c = Vector((-6.0, L.TRUSS_Y - 0.4, z - 1.15)), Vector((-12.0, L.TRUSS_Y + 1.9, z - 1.5)), Vector((-17.0, L.TRUSS_Y - 0.9, z - 1.9))
    for m, n in ((a, b), (b, c)):
        d = (n - m).normalized()
        q.tube(m + d * 0.1, n - d * 0.1, 0.17, "st_white", 16, lv=2)
        if q.lod == 0:
            for t in (0.12, 0.5, 0.88):
                w = m + (n - m) * t
                q.ring(w, d, 0.15, 0.195, -0.09, 0.09, "st_orange" if t == 0.5 else "st_shade", 16)
            side = d.cross(Vector(Z)).normalized()
            q.rail([m + d * 0.4 + side * 0.20, n - d * 0.4 + side * 0.20], 0.025, "st_dark", 0, 6)
    for k, w in enumerate((a, b, c)):
        q.tube(w - Vector((0, 0, 0.34)), w + Vector((0, 0, 0.34)), 0.27, "st_shell", 20, chamfer=0.03, lv=2)
        q.tube(w - Vector((0, 0, 0.36)), w + Vector((0, 0, 0.36)), 0.15, "st_dark", 14, chamfer=0, lv=0)
    q.tube(c, c + Vector((0, -1.0, 0)), 0.20, "st_white", 16, lv=1)
    q.tube(c + Vector((0, -0.98, 0)), c + Vector((0, -1.35, 0)), 0.25, "st_dark", 16, lv=1)
    q.tube(c + Vector((0, -1.3, 0)), c + Vector((0, -1.42, 0)), 0.18, "st_metal", 12, lv=0)
    if q.lod == 0:
        for t in (0.30, 0.55):                          # rings, camera with lamp, plate of the cart
            q.ring(c - Vector((0, t, 0)), Y, 0.18, 0.225, -0.04, 0.04, ("st_orange", "st_shade")[t > 0.4], 16)
        q.box(c + Vector((0, -0.75, -0.27)), (0.18, 0.24, 0.20), "st_white", bevel=0)
        q.tube(c + Vector((0, -0.80, -0.36)), c + Vector((0, -0.80, -0.41)), 0.06, "st_black", 10, chamfer=0)
        q.tube(c + Vector((0, -0.70, -0.36)), c + Vector((0, -0.70, -0.385)), 0.030, "glow_panel", 8, chamfer=0)
        for k in range(3):
            g = math.radians(120 * k)
            q.box(c + Vector((math.cos(g) * 0.13, -1.45, math.sin(g) * 0.13)), (0.05, 0.10, 0.05), "st_seam", bevel=0)
        f = q.sub(trs((-6.0, L.TRUSS_Y - 0.5, z - 0.35), (0, 180, 0)))
        corners(f, (-0.75, 0.75), (-0.85, 0.85), 0.0, 0.03, inset=0.12)
        label(f, 0.45, -0.62, 0.0, "st_orange", 0.36, 0.13)
        for e in (-1, 1):
            f.handle((e * 0.58, -0.45, 0), (e * 0.58, 0.45, 0), (0, 0, 0.08), 0.018, "st_orange")


def struts(p):
    """Feet of the truss on the tool room."""
    q = Pen(p)
    R, cy = L.TOOLS.radius, L.TOOLS.axis_y
    for sx in (-1, 1):
        for sz in (-1, 1):
            foot = Vector((sx * 1.25, cy + math.sqrt(R * R - 1.25 ** 2) - 0.05, L.TRUSS_Z + sz * H))
            top = Vector(at(sx * 1.5, -H, sz * H))
            q.tube(foot + Vector((0, 0.16, 0)), top, 0.12, "st_white", 12, lv=2)
            cross = Vector((-sx * 1.25, foot.y, foot.z))                 # the two pass each other
            q.tube(cross + Vector((0, 0.12, sx * 0.03)), top - Vector((0, 0.12, -sx * 0.03)), 0.05, "st_metal", 8, chamfer=0, lv=1)
            q.box(foot + Vector((0, 0.07, 0)), (0.6, 0.30, 0.6), "st_shade", (0, 0, -sx * 24), 0.03, lv=2)
            if q.lod == 0:
                for ex in (-1, 1):
                    for ez in (-1, 1):
                        f = q.sub(trs(foot + Vector((0, 0.07, 0)), (0, 0, -sx * 24)))
                        f.screw((ex * 0.22, 0.15, ez * 0.22), Y, 0.035, "st_seam")
        a, b = Vector((sx * 1.25, 4.45, L.TRUSS_Z - H)), Vector((sx * 1.5, L.TRUSS_Y - H, L.TRUSS_Z + H))
        q.tube(a, b, 0.05, "st_metal", 8, chamfer=0, lv=1)


def dish_foot(p):
    q = Pen(p)
    x, y, z = L.DISH
    q.box((x, L.TRUSS_Y + H + 0.05, z), (1.1, 0.24, 2 * H + 0.2), "st_shade", bevel=0.03, lv=1)
    q.tube((x, L.TRUSS_Y + H + 0.1, z), (x, y - 0.35, z), 0.13, "st_white", 14, lv=1)
    for s in (-1, 1):
        q.tube((x + s * 0.45, L.TRUSS_Y + H + 0.1, z), (x, y - 1.6, z), 0.04, "st_metal", 6, chamfer=0, lv=0)
    q.tube((x, y - 0.42, z), (x, y - 0.22, z), 0.24, "st_dark", 18, lv=0)
    # second, fixed antenna group
    for k, dx in enumerate((-7.6, -8.4)):
        q.tube((dx, L.TRUSS_Y + H - 0.05, z), (dx, L.TRUSS_Y + H + 2.2 + k * 0.7, z), 0.03, "st_metal", 6, chamfer=0, lv=0)
        q.box((dx, L.TRUSS_Y + H + 2.2 + k * 0.7, z), (0.34, 0.34, 0.10), "st_white", bevel=0.01, lv=0)
    q.box((-8.0, L.TRUSS_Y + H + 0.05, z), (1.5, 0.22, 2 * H + 0.2), "st_shell", bevel=0.02, lv=0)


def dish(p):
    """Dish on its joint; turns about y (and nods about x)."""
    q = Pen(p)
    j = Vector(L.DISH)
    q.tube(j - Vector((0, 0.20, 0)), j + Vector((0, 0.06, 0)), 0.17, "st_metal", 16, lv=1)
    q.box(j + Vector((0, 0.12, 0)), (0.44, 0.34, 0.44), "st_white", bevel=0.03, lv=1)
    look = Vector((0.0, 0.62, -1)).normalized()             # up and towards the planet side
    c = j + Vector((0, 0.16, 0)) + look * 0.30
    q.tube(j + Vector((0, 0.16, 0)), c + look * 0.03, 0.13, "st_dark", 12, lv=1)
    r, deep = 1.45, 0.46
    n = 7 if q.lod == 0 else 3
    front = [(r * i / n, 0.05 + deep * (i / n) ** 2) for i in range(n + 1)]
    back = [(r * i / n * 1.012, deep * (i / n) ** 2 - 0.0) for i in range(n, -1, -1)]
    back[-1] = (0, 0)
    q.lathe(c, look, front + back, "st_white", 36, lv=2)
    if q.lod == 0:
        q.ring(c, look, r - 0.015, r + 0.04, deep - 0.01, deep + 0.075, "st_shade", 36)
        focus = c + look * 1.05
        side = look.cross(Vector(X)).normalized()
        for k in range(3):
            a = math.radians(120 * k + 90)
            d = Vector(X) * math.cos(a) + side * math.sin(a)
            q.tube(c + d * r * 0.80 + look * (deep * 0.64 + 0.03), focus, 0.018, "st_metal", 6, chamfer=0)
        q.tube(focus - look * 0.10, focus + look * 0.10, 0.12, "st_foil", 14)
        q.tube(c, c + look * 0.25, 0.10, "st_foil", 12)
        q.tube(focus + look * 0.09, focus + look * 0.13, 0.17, "st_dark", 14, chamfer=0)
        for t in (0.5, 0.94):                                # rings on the back that carry the ribs, joint drives
            q.ring(c, look, r * t - 0.03, r * t + 0.03, deep * t * t - 0.075, deep * t * t - 0.012, "st_shade", 32, 0.0)
        for e in (-1, 1):
            q.tube(j + Vector((e * 0.20, 0.12, 0)), j + Vector((e * 0.27, 0.12, 0)), 0.11, "st_orange", 12, chamfer=0)
            q.tube(j + Vector((e * 0.26, 0.12, 0)), j + Vector((e * 0.285, 0.12, 0)), 0.05, "st_dark", 8, chamfer=0)
        for k in range(8):                                   # ribs on the back
            a = math.radians(45 * k)
            d = Vector(X) * math.cos(a) + side * math.sin(a)
            q.rail([c + d * 0.10 - look * 0.03, c + d * r * 0.55 + look * (deep * 0.30 - 0.03), c + d * r * 0.95 + look * (deep * 0.90 - 0.03)], 0.026, "st_shade", 0.2, 5)


def build(r):
    t = r.part("ST_Truss")
    girder(t)
    trays(t)
    struts(t)
    crane(t)
    dish_foot(t)
    radiators(r.part("ST_Radiators"))
    for i, x in enumerate(L.WINGS):
        for k, s in enumerate((1, -1)):
            n = i * 2 + k + 1
            w = r.moving(f"ST_SolarWing_{n:02d}", at(x), None, "Turn", X, 60.0, "sun",
                         "follows the sun about the truss; the two wings of a station (odd = up, even = down) keep the same angle", both=True)
            wing(r, w, n, x, s)
    d = r.moving("ST_Dish", L.DISH, None, "Turn", Y, 150.0, "dish", "searches about y; may also nod about x from -5 to +8 degrees", both=True)
    dish(d)
