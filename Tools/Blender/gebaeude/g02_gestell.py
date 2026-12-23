"""g02 survey station · ground floor: plinth with jacks, steel frame, probe shaft with its endless winch, core store, power unit,
instrument cabinet with hatch and strip chart recorder. Measures of the whole station stand here."""
import math

from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import K, X, Y, Z, bone_frame, cut_rect
from g02_formen import Form, across, clip, fan, front, inset, leftward, moving, plan, rear

PL, CY = 0.30, 2.30                         # top of the plinth, top of the instrument deck
AX = (0.0, -0.5)                            # x, z of the probe shaft and of the mast above it
FX, FZ0, FZ1 = 1.35, -1.55, 0.75            # outline of the steel frame (= COL_Box_Kabine)
HOLE = 0.52                                 # radius of the shaft in the plinth
OCT = cut_rect(-1.8, 1.8, -1.8, 1.8, 0.5)
JACK = 1.70                                 # x and z of the stabiliser jacks
STAGE = 0.25                                # half stroke of each of the two probe stages
WINCH = (-0.60, 1.93, 0.45, 0.082)          # x, y of the drum, y of the return sheave, radius the cable runs on
CORES = (-0.95, 0.08)                       # x, z of the sample carousel
HATCH = (-0.95, -0.35, 0.62, 1.94)          # z from, z to, y from, y to


def bolts(pen, points, axis, r=0.018, color="iron"):
    for q in points:
        pen.screw(q, axis, r, color)


# ------------------------------------------------------------------ plinth
def plinth(r):
    p = r.part("Sockel")
    f, b = plan(p), Form(p)
    f.pierced(OCT, AX, HOLE, 0.0, 0.2, "graphite", 40, 0.03, lv=2)
    f.pierced(inset(OCT, 0.04), AX, HOLE + 0.015, 0.17, 0.262, "graphite_dark", 40, 0.0, lv=1)
    if r.lod == 2:
        f.pierced(inset(OCT, 0.08), AX, HOLE + 0.03, 0.18, PL, "floor", 16, 0.0, lv=2)
    else:
        rim = inset(OCT, 0.075)
        xs = (-1.725, -1.36, -0.66, 0.0, 0.66, 1.36, 1.725)
        zs = (-1.725, -1.16, 0.16, 0.76, 1.24, 1.725)
        for i, (x0, x1) in enumerate(zip(xs, xs[1:])):
            for z0, z1 in zip(zs, zs[1:]):
                x, z = (x0 + x1) / 2, (z0 + z1) / 2
                if abs(x) < 0.66 and -1.16 < z < 0.16:
                    continue
                poly = cut_rect(x0 + 0.008, x1 - 0.008, z0 + 0.008, z1 - 0.008)
                for sx in (-1, 1):
                    for sz in (-1, 1):
                        poly = clip(poly, sx, sz, 2 * 1.725 - 0.45)
                walk = abs(x) > 1.36 or z > 0.76 or z < -1.55
                f.plate(poly, 0.25, PL, "floor_light" if walk and i % 2 == 0 else "floor" if walk else "floor_dark", 0.01, lv=1)
        del rim
        f.pierced(cut_rect(-0.652, 0.652, -1.152, 0.152), AX, HOLE + 0.03, 0.25, PL, "floor", 40, 0.0, lv=1)
    # lip of the shaft with warning blocks, light ring below it
    c = (AX[0], 0, AX[1])
    b.hoop(c, Y, [(0.50, 0.215), (0.605, 0.215), (0.605, 0.325), (0.595, 0.335), (0.51, 0.335), (0.50, 0.325)], "graphite_dark", 40, lv=1)
    for k in range(12):
        f.sector(AX, 0.522, 0.583, k * 30 + 4, k * 30 + 26, 0.321, 0.343, "hazard" if k % 2 else "safety", 11)
    b.ring(c, Y, 0.503, 0.532, 0.10, 0.135, "glow_cyan", 40, lv=0)
    # sides: running light, flaps, vents, cable sockets
    for s in range(4):
        g = Form(p, Matrix.Rotation(math.radians(90 * s), 4, 'Y') @ bone_frame((0, 0, 1.8), X, Y, Z))
        for u in ((-1.24, -0.84), (0.84, 1.24)) if s == 0 else ((-0.8, 0.8),):
            g.glow(u, (0.088, 0.112), (-0.02, 0.012), lv=1)
        if s in (1, 3):
            g.vent((0.9, 1.22), (0.045, 0.155), (-0.015, 0.018), 4)
            g.span((-1.22, -0.9), (0.045, 0.155), (-0.015, 0.012), "hull_dark")
            bolts(g, [(u, v, 0.012) for u in (-1.19, -0.93) for v in (0.065, 0.135)], Z, 0.012)
        if s == 2:
            for u, col in ((-1.08, "safety"), (0.94, "iron"), (1.12, "iron")):
                g.lathe((u, 0.11, -0.01), Z, [(0.055, 0), (0.055, 0.03), (0.042, 0.045), (0.042, 0.09)], col, 10)
                g.line([(u, 0.11, 0.07), (u, 0.11, 0.125), (u, 0.02, 0.15)], 0.02, "hose", 0.05, 6)
    # tread in front of the console
    b.span((-0.75, 0.75), (0.0, 0.142), (1.79, 1.985), "graphite", 0.015, lv=1)
    b.span((-0.71, 0.71), (0.13, 0.156), (1.812, 1.935), "floor_light", lv=1)
    for i in range(8):
        f.plate([(-0.69 + i * 0.175, 1.942), (-0.60 + i * 0.175, 1.942), (-0.575 + i * 0.175, 1.968), (-0.665 + i * 0.175, 1.968)], 0.13, 0.149, "hazard")
    # stabiliser jacks: housings on brackets at the cut corners
    for i, (sx, sz) in enumerate(((-1, -1), (1, -1), (-1, 1), (1, 1))):
        x, z = sx * JACK, sz * JACK
        b.strut((sx * 1.46, 0.314, sz * 1.46), (x, 0.314, z), 0.11, 0.072, "safety", Y, 0.012, lv=1)
        b.lathe((x, 0.2, z), Y, [(0.085, 0), (0.1, 0.018), (0.1, 0.17), (0.075, 0.2)], "hull_dark", 14, lv=1)
        b.ring((x, 0.23, z), Y, 0.09, 0.112, 0.0, 0.025, "hazard", 14)
        b.lathe((x, 0.39, z), Y, [(0.045, 0), (0.045, 0.028), (0.03, 0.035)], "iron", 6)
        j = moving(r, f"Stuetzfuss{i}", (x, 0.22, z), p, "Slide", Y, -0.065, "power", "stabiliser jack presses its foot onto the ground while the station runs", ease=1.5)
        q = Form(j)
        q.lathe((x, 0.075, z), Y, [(0.155, 0), (0.168, 0.012), (0.168, 0.022), (0.085, 0.042)], "iron", 14, lv=1)
        q.tube((x, 0.10, z), (x, 0.33, z), 0.05, "chrome", 10, lv=0)
    return p


# ------------------------------------------------------------------ steel frame
def frame(r):
    p = r.part("Kabine")
    f, b = plan(p), Form(p)
    for sx in (-1, 1):
        for z in (FZ0 + 0.11, FZ1 - 0.11):
            x = sx * (FX - 0.11)

            def square(h, cut):
                return cut_rect(x - h, x + h, z - h, z + h, cut)
            f.plate(square(0.1, 0.03), 0.285, 2.15, "graphite", lv=2)
            f.plate(square(0.135, 0.03), 0.292, 0.46, "safety", 0.012, lv=2)
            f.plate(square(0.112, 0.03), 1.03, 1.075, "iron", lv=0)
            f.plate(square(0.128, 0.03), 1.93, 2.075, "safety", 0.012, lv=2)
            out = 1 if z > 0 else -1
            o = across(p, FX - 0.01) if sx > 0 else leftward(p, -FX + 0.01)
            o.plate(cut_rect(z - 0.062, z + 0.062, 0.52, 0.98, 0.025), -0.01, 0.014, "hull_dark", lv=0)
            o.plate(cut_rect(z - 0.062, z + 0.062, 1.13, 1.87, 0.025), -0.01, 0.014, "hull_dark", lv=0)
            bolts(o, [(z, v, 0.014) for v in (0.57, 0.93, 1.18, 1.82)], Z, 0.013)
            for v in (1.36, 1.46, 1.56):
                o.span((z - 0.035, z + 0.035), (v, v + 0.03), (0.0, 0.019), "graphite_dark")
            e = Form(p, bone_frame((x, 0, z + out * 0.1), X, Y, (0, 0, out)))
            if z > 0:
                e.glow((-0.02, 0.02), (1.16, 1.80), (-0.012, 0.014), lv=1)
            bolts(e, [(u, v, 0.035) for u in (-0.08, 0.08) for v in (0.33, 0.42)], Z, 0.017)
            bolts(e, [(u, v, 0.028) for u in (-0.08, 0.08) for v in (1.965, 2.04)], Z, 0.015)
    f.frame((-1.33, 1.33), (-1.53, 0.73), (2.09, 2.232), 0.13, "graphite", lv=2)
    for z in (AX[1] - 0.24, AX[1] + 0.24):
        b.span((-1.25, 1.25), (2.105, 2.229), (z - 0.045, z + 0.045), "iron", lv=0)
        b.span((-1.05, 0.55), (2.092, 2.12), (z - 0.02, z + 0.02), "glow_warm")
    # knee braces of the open sides
    for a, c in (((-1.2, 1.62, 0.655), (-0.74, 2.12, 0.655)), ((1.2, 1.70, 0.655), (0.80, 2.12, 0.655)),
                 ((-1.255, 1.62, 0.60), (-1.255, 2.12, 0.14)), ((-1.255, 1.62, -1.40), (-1.255, 2.12, -0.94))):
        b.strut(a, c, 0.05, 0.075, "hull_dark", Y, lv=0)
    # guard rail of the open left side, kick plate at the front
    for y, rad in ((1.0, 0.024), (0.66, 0.018)):
        b.tube((-1.262, y, FZ0 + 0.15), (-1.262, y, FZ1 - 0.15), rad, "safety", 8, lv=0)
    b.tube((-1.262, 0.29, -0.4), (-1.262, 1.0, -0.4), 0.02, "graphite", 8)
    b.span((-1.14, 0.62), (0.292, 0.50), (0.60, 0.655), "graphite_dark", lv=1)
    coil(b)
    front(p).hazard((-0.26, 0.40, 0.655), (1.7, 0.15, 0.02), 11, base="graphite")
    return p


def coil(b):
    """Geophone line hung up on the guard rail."""
    for k in range(3):
        b.torus((-1.262 + (k - 1) * 0.026, 0.875, -0.95), X, 0.135 - 0.004 * k, 0.0135, ("safety", "safety", "hose")[k], 18, 5)
    b.span((-1.30, -1.224), (0.985, 1.045), (-0.975, -0.925), "graphite")
    b.line([(-1.236, 0.745, -0.95), (-1.236, 0.55, -0.99), (-1.236, 0.42, -1.10), (-1.236, 0.42, -1.30)], 0.0125, "safety", 0.07, 5)
    for k, z in enumerate((-0.70, -0.60)):
        b.tube((-1.262, 0.98, z), (-1.262, 0.90, z), 0.012, "iron", 6)
        b.lathe((-1.262, 0.80, z), Y, [(0.0, 0), (0.026, 0.04), (0.026, 0.09), (0.012, 0.11)], "hull", 8)


# ------------------------------------------------------------------ probe
def probe(r, body):
    """Ground penetrating emitter: a carriage on four guide rods, a telescopic stem and the emitter bell with its spinning crown."""
    ax, az = AX
    b = Form(body)
    for sx in (-1, 1):
        for sz in (-1, 1):
            x, z = ax + sx * 0.389, az + sz * 0.389
            b.tube((x, 0.32, z), (x, 2.228, z), 0.02, "chrome", 8, lv=1)
            b.lathe((x, 0.330, z), Y, [(0.045, 0), (0.045, 0.03), (0.03, 0.045)], "iron", 8)
    b.hoop((ax, 0, az), Y, [(0.50, 2.04), (0.60, 2.04), (0.60, 2.08), (0.50, 2.08)], "graphite", 28, lv=0)
    # carriage
    s0 = moving(r, "Sonde0", (ax, 1.39, az), body, "Slide", Y, STAGE, "reach", "probe carriage rides down and up its guide rods, once per sweep", ease=3)
    q, f = Form(s0), plan(s0)
    f.plate(cut_rect(ax - 0.44, ax + 0.44, az - 0.44, az + 0.44, 0.09), 1.355, 1.415, "safety", 0.01, lv=1)
    f.plate(cut_rect(ax - 0.27, ax + 0.27, az - 0.27, az + 0.27, 0.08), 1.40, 1.455, "graphite", 0.0, lv=0)
    for sx in (-1, 1):
        for sz in (-1, 1):
            q.lathe((ax + sx * 0.389, 1.30, az + sz * 0.389), Y, [(0.036, 0), (0.046, 0.012), (0.046, 0.188), (0.036, 0.2)], "graphite", 10)
    q.lathe((ax, 1.10, az), Y, [(0.085, 0), (0.098, 0.015), (0.098, 0.05), (0.09, 0.06), (0.09, 0.56), (0.075, 0.62)], "hull", 16, lv=1)
    for y in (1.20, 1.54):
        q.ring((ax, y, az), Y, 0.08, 0.106, 0.0, 0.03, "safety", 16)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        q.strut((ax + 0.09 * math.cos(a), 1.62, az + 0.09 * math.sin(a)), (ax + 0.24 * math.cos(a), 1.44, az + 0.24 * math.sin(a)), 0.02, 0.05, "iron")
    q.span((ax + 0.10, ax + 0.25), (1.44, 1.56), (az - 0.2, az - 0.06), "hull_dark")
    q.span((ax + 0.13, ax + 0.22), (1.47, 1.53), (az - 0.21, az - 0.055), "glow_amber")
    q.line([(ax + 0.17, 1.55, az - 0.13), (ax + 0.17, 1.64, az - 0.13), (ax + 0.05, 1.68, az - 0.04)], 0.014, "hose", 0.05, 5)
    wx, wy, sy, wr = WINCH
    q.span((wx + wr - 0.03, ax - 0.41), (1.345, 1.425), (az - 0.04, az + 0.04), "iron")                     # rope clamp
    bolts(q, [(wx + wr + dx, 1.425, az + dz) for dx in (0.03, 0.06) for dz in (-0.024, 0.024)], Y, 0.009)
    # stem with the emitter bell
    s1 = moving(r, "Sonde1", (ax, 1.10, az), s0, "Slide", Y, STAGE, "reach", "inner stem telescopes and sets the emitter bell down on the soil", ease=3)
    q = Form(s1)
    q.tube((ax, 0.79, az), (ax, 1.42, az), 0.06, "chrome", 12, lv=1)
    q.lathe((ax, 0.60, az), Y, [(0.40, 0), (0.44, 0.012), (0.44, 0.07), (0.41, 0.09), (0.155, 0.205), (0.11, 0.21), (0.11, 0.236)], "hull", 28, lv=2)
    q.ring((ax, 0.625, az), Y, 0.42, 0.456, 0.0, 0.028, "safety", 28, lv=0)
    for k in range(6):
        a = math.radians(60 * k + 30)
        c, s = math.cos(a), math.sin(a)
        q.strut((ax + 0.10 * c, 0.80, az + 0.10 * s), (ax + 0.418 * c, 0.682, az + 0.418 * s), 0.022, 0.05, "graphite")
    for i, (rad, y) in enumerate(((0.335, 0.7215), (0.262, 0.7544), (0.19, 0.7869))):
        ring = moving(r, f"Impulsring{i}", (ax, y, az), s1, "Bob", Y, 0.013, "work", "pulse ring on the bell: the wave runs outwards into the ground", rate=1.6, delay=0.3)
        Form(ring).ring((ax, y, az), Y, rad - 0.014, rad + 0.014, -0.03, 0.024, "glow_cyan", 24, lv=0)
    head = moving(r, "Sondenkopf", (ax, 0.58, az), s1, "Spin", Y, 200, "work", "emitter crown under the bell spins while it radiates into the ground")
    q, f = Form(head), plan(head)
    q.lathe((ax, 0.572, az), Y, [(0.41, 0), (0.41, 0.022)], "graphite_dark", 28, lv=1)
    q.tube((ax, 0.58, az), (ax, 0.66, az), 0.05, "iron", 8)
    for k in range(12):
        f.sector(AX, 0.27, 0.425, k * 30 + 2, k * 30 + 28, 0.55, 0.585, "iron" if k % 2 else "glow_cyan", 13, lv=1 if k % 2 == 0 else 0)
    q.lathe((ax, 0.545, az), Y, [(0.10, 0), (0.17, 0.03)], "glow_cyan", 14)
    # endless rope over the drum and the return sheave
    cx = wx
    loop = [(cx + wr, sy, az), (cx + wr, wy, az)] + [(cx + wr * math.cos(math.radians(a)), wy + wr * math.sin(math.radians(a)), az) for a in range(30, 180, 30)]
    loop += [(cx - wr, wy, az), (cx - wr, sy, az)] + [(cx + wr * math.cos(math.radians(a)), sy + wr * math.sin(math.radians(a)), az) for a in range(210, 360, 30)]
    if r.lod == 0:
        body.add(K.geo_sweep(loop, K.circle(0.0075, 5), caps=False, closed=True), None, "hose", keep=True)
    for y, foot in ((wy, 2.23), (sy, 0.29)):
        for s in (-1, 1):
            w = Form(body, bone_frame((0, 0, az + s * 0.088), X, Y, (0, 0, s)))
            lo, hi = (y - 0.05, foot) if foot > y else (foot, y + 0.05)
            w.plate(cut_rect(cx - 0.055, cx + 0.055, lo, hi, 0.03, "ab" if foot > y else "cd"), 0.0, 0.014, "graphite")
            w.lathe((cx, y, 0.008), Z, [(0.03, 0), (0.03, 0.016), (0.015, 0.026)], "iron", 8)
    b.lathe((cx, wy, az + 0.098), Z, [(0.052, 0), (0.062, 0.02), (0.062, 0.16), (0.05, 0.18)], "safety", 12)
    b.box((cx, wy - 0.065, az + 0.17), (0.07, 0.05, 0.09), "graphite")
    drum = moving(r, "Sondenwinde", (cx, wy, az), body, "Turn", Z, math.degrees(STAGE / wr), "reach", "winch drum turns exactly as far as the rope carries the probe carriage", ease=3)
    q = Form(drum)
    q.lathe((cx, wy, az - 0.07), Z, [(0.096, 0), (0.096, 0.012), (0.066, 0.016), (0.066, 0.124), (0.096, 0.128), (0.096, 0.14)], "hull_dark", 16)
    for w in (-0.045, -0.028, 0.028, 0.045):
        q.torus((cx, wy, az + w), Z, 0.069, 0.0075, "hose", 16, 5)
    for k in range(3):
        a = math.radians(120 * k + 90)
        q.box((cx + 0.074 * math.cos(a), wy + 0.074 * math.sin(a), az - 0.071), (0.02, 0.02, 0.014), "safety")
    sheave = moving(r, "Umlenkrolle", (cx, sy, az), body, "Turn", Z, math.degrees(STAGE / wr), "reach", "return sheave of the endless probe rope", ease=3)
    q = Form(sheave)
    q.lathe((cx, sy, az - 0.03), Z, [(0.096, 0), (0.096, 0.012), (0.07, 0.022), (0.07, 0.038), (0.096, 0.048), (0.096, 0.06)], "safety", 16)
    q.tube((cx, sy, az - 0.075), (cx, sy, az + 0.075), 0.02, "iron", 8)
    for k in range(4):
        a = math.radians(90 * k)
        q.box((cx + 0.055 * math.cos(a), sy + 0.055 * math.sin(a), az + 0.0305), (0.024, 0.024, 0.012), "graphite_dark")


# ------------------------------------------------------------------ core samples
def cores(r, body):
    x, z = CORES
    b = Form(body)
    b.lathe((x, 0.29, z), Y, [(0.16, 0), (0.16, 0.04), (0.09, 0.07), (0.09, 0.14)], "graphite", 16, lv=0)
    drum = moving(r, "Probenkarussell", (x, 0.44, z), body, "Spin", Y, 30, "work", "core samples pass under the analysing head")
    q = Form(drum)
    q.lathe((x, 0.425, z), Y, [(0.235, 0), (0.25, 0.012), (0.25, 0.034), (0.24, 0.04)], "safety", 20, lv=1)
    q.lathe((x, 0.455, z), Y, [(0.04, 0), (0.04, 0.25), (0.06, 0.26), (0.06, 0.30), (0.03, 0.32)], "iron", 10)
    q.ring((x, 0.688, z), Y, 0.135, 0.245, 0.0, 0.018, "hull_dark", 20, lv=0)
    for k in range(3):
        a = math.radians(120 * k + 22.5)
        q.strut((x + 0.03 * math.cos(a), 0.697, z + 0.03 * math.sin(a)), (x + 0.15 * math.cos(a), 0.697, z + 0.15 * math.sin(a)), 0.03, 0.012, "hull_dark")
    layers = (("clay", "stone", "glow_amber"), ("stone_dark", "clay_light", "stone"), ("stone", "glow_cyan", "clay"), ("clay_light", "stone_dark", "glow_magenta"))
    for k in range(8):
        a = math.radians(45 * k)
        cx, cz = x + 0.19 * math.cos(a), z + 0.19 * math.sin(a)
        for i, c in enumerate(layers[k % 4]):
            q.tube((cx, 0.455 + i * 0.128, cz), (cx, 0.455 + i * 0.128 + 0.134 + 0.002 * i, cz), 0.034 - 0.0025 * i, c, 7)
    # analysing head on its stand
    b.tube((x, 0.29, z - 0.40), (x, 1.17, z - 0.40), 0.026, "graphite", 8)
    b.lathe((x, 0.292, z - 0.40), Y, [(0.07, 0), (0.07, 0.03), (0.04, 0.045)], "graphite", 10)
    b.span((x - 0.035, x + 0.035), (1.10, 1.165), (z - 0.43, z - 0.145), "safety")
    head = moving(r, "Pruefkopf", (x, 1.02, z - 0.19), body, "Bob", Y, 0.035, "work", "analysing head dips towards every core that passes", rate=0.6667)
    q = Form(head)
    q.tube((x, 0.98, z - 0.19), (x, 1.24, z - 0.19), 0.018, "chrome", 8)
    q.lathe((x, 0.925, z - 0.19), Y, [(0.022, 0), (0.042, 0.02), (0.042, 0.10), (0.026, 0.12)], "hull", 10)
    q.lathe((x, 0.915, z - 0.19), Y, [(0.014, 0), (0.020, 0.02)], "glow_magenta", 8)
    q.lathe((x, 1.225, z - 0.19), Y, [(0.03, 0), (0.03, 0.02)], "graphite", 8)
    # shelf with labelled core boxes in front of the power unit
    for y in (0.66, 1.02, 1.38):
        b.span((-1.108, -0.66), (y - 0.022, y), (-1.18, -0.93), "hull_dark", lv=0)
    for sx in (-1.105, -0.675):
        b.span((sx - 0.012, sx + 0.012), (0.292, 1.60), (-0.955, -0.925), "graphite")
    cols = ("safety", "hull", "petrol", "hazard", "hull_shade")
    for n, y in enumerate((0.66, 1.02, 1.38)):
        for k in range(4):
            u = -1.04 + k * 0.1
            h = 0.12 + 0.04 * ((k + n) % 3)
            b.span((u - 0.042, u + 0.042), (y - 0.006, y + h), (-1.135, -0.96), cols[(k * 2 + n) % 5])
            b.span((u - 0.026, u + 0.026), (y + 0.03, y + 0.07), (-0.97, -0.954), "dial")


# ------------------------------------------------------------------ power unit at the back
def power_unit(r, body):
    b, k = Form(body), rear(body, 0.0)
    b.span((-1.12, 1.12), (0.288, 1.90), (-1.38, -1.15), "graphite_dark", lv=2)
    fans = ((-0.22, 1.42), (0.60, 1.42))
    k.sheet((-1.13, 1.13), (0.31, 1.915), (1.365, 1.485), [(u - 0.35, u + 0.35, v - 0.35, v + 0.35) for u, v in fans], "graphite", lv=1)
    for i, (u, v) in enumerate(fans):
        k.pierced(cut_rect(u - 0.355, u + 0.355, v - 0.355, v + 0.355), (u, v), 0.30, 1.43, 1.468, "hull_dark", 24, lv=0)
        fan(r, body, f"Luefter{i}", (u, v, -1.485), (0, 0, -1), 0.27, 300 - i * 60, "cooling fan of the emitter's power unit", 0.1)
        bolts(k, [(u + du * 0.305, v + dv * 0.305, 1.468) for du in (-1, 1) for dv in (-1, 1)], Z, 0.016)
    k.plate(cut_rect(-0.56, 0.13, 0.36, 0.98, 0.06), 1.47, 1.507, "hull", 0.008, lv=1)
    k.plate(cut_rect(0.25, 0.94, 0.36, 0.98, 0.06), 1.47, 1.507, "hull_shade", 0.008, lv=1)
    for u0 in (-0.56, 0.25):
        bolts(k, [(u0 + du, v, 1.507) for du in (0.07, 0.62) for v in (0.43, 0.91)], Z, 0.016)
    k.vent((0.36, 0.83), (0.48, 0.72), (1.49, 1.527), 6)
    k.plate(cut_rect(-0.46, 0.03, 0.72, 0.88, 0.04), 1.49, 1.519, "petrol")
    k.span((-0.41, -0.02), (0.79, 0.81), (1.50, 1.526), "glow_cyan")
    k.box((-0.10, 0.52, 1.52), (0.16, 0.05, 0.05), "graphite")
    k.span((-1.12, 1.12), (1.80, 1.87), (1.47, 1.499), "safety", lv=1)
    # inside: cooling ribs and a light line behind the probe
    for j in range(13):
        b.span((-0.52 + j * 0.088, -0.496 + j * 0.088), (0.46, 1.70), (-1.16, -1.105), "hull_dark")
    b.span((-0.56, 0.60), (1.74, 1.80), (-1.16, -1.095), "safety", lv=0)
    b.span((-0.56, 0.60), (0.36, 0.42), (-1.16, -1.095), "graphite", lv=0)
    b.span((-0.50, 0.54), (1.835, 1.86), (-1.16, -1.138), "glow_cyan", lv=0)
    # pipes up to the deck
    for u, c in ((1.01, "safety"), (1.075, "iron")):
        k.line([(u, 0.27, 1.52), (u, 2.06, 1.52), (u, 2.14, 1.48)], 0.02, c, 0.05, 6)
        for v in (0.7, 1.3, 1.75):
            k.span((u - 0.026, u + 0.026), (v, v + 0.03), (1.47, 1.548), "graphite")
    # ladder to the instrument deck: its rails bend over the edge and end in the deck
    lu = (-1.02, -0.70)
    for u in lu:
        k.line([(u, 0.28, 1.605), (u, 3.0, 1.605), (u, 3.0, 1.40), (u, 2.28, 1.40)], 0.021, "safety", 0.09, 7, lv=1)
        for v in (0.55, 1.2, 1.86):
            k.span((u - 0.012, u + 0.012), (v - 0.02, v + 0.02), (1.46, 1.605), "graphite")
    for i in range(7):
        k.tube((lu[0], 0.52 + i * 0.28, 1.605), (lu[1], 0.52 + i * 0.28, 1.605), 0.015, "iron", 6)


# ------------------------------------------------------------------ instrument cabinet on the right
def cabinet(r, body):
    b, s = Form(body), across(body)
    z0, z1, y0, y1 = HATCH
    b.span((0.66, 1.03), (0.29, 1.95), (-1.09, 0.49), "graphite_dark", lv=2)
    s.sheet((-1.10, 0.50), (0.293, 1.965), (1.02, 1.225), [(z0 + 0.01, z1 - 0.01, y0 + 0.01, y1 - 0.01)], "graphite", lv=2)
    # cladding
    s.plate(cut_rect(-0.32, 0.485, 0.32, 0.93, 0.06, "ab"), 1.21, 1.262, "hull_dark", 0.01, lv=1)
    s.plate(cut_rect(-0.32, 0.485, 0.955, 1.945, 0.06, "cd"), 1.21, 1.262, "hull", 0.01, lv=2)
    s.span((-1.085, -0.985), (0.32, 1.945), (1.21, 1.256), "hull_shade", lv=1)
    s.plate(cut_rect(z0 + 0.01, z1 - 0.01, 0.32, 0.595), 1.21, 1.258, "hull_dark", 0.01, lv=1)
    s.vent((-0.24, 0.40), (0.42, 0.80), (1.254, 1.288), 9)
    s.span((-0.31, 0.475), (1.80, 1.87), (1.25, 1.273), "safety", lv=0)
    bolts(s, [(u, v, 1.262) for u in (-0.26, 0.43) for v in (1.03, 1.73)], Z, 0.016)
    # emblem: rings of a sounding with a strike
    e = s.sub(Matrix.Translation((0.085, 1.40, 1.262)))
    e.lathe((0, 0, -0.01), Z, [(0.24, 0), (0.24, 0.02), (0.225, 0.028)], "petrol_dark", 24, lv=0)
    for rad in (0.075, 0.135, 0.195):
        e.ring((0, 0, 0), Z, rad - 0.009, rad + 0.009, 0.01, 0.026, "glow_cyan", 24)
    e.lathe((0.05, -0.12, 0.012), Z, [(0.026, 0), (0.018, 0.018)], "glow_amber", 8)
    # racks behind the hatch
    for k in range(4):
        v = y0 + 0.05 + k * 0.315
        s.span((z0 + 0.05, z1 - 0.05), (v, v + 0.27), (1.02, 1.085), ("hull_dark", "graphite")[k % 2])
        s.span((z0 + 0.09, z0 + 0.13), (v + 0.05, v + 0.22), (1.08, 1.11), "iron")
        s.span((z1 - 0.13, z1 - 0.09), (v + 0.05, v + 0.22), (1.08, 1.11), "iron")
        for j in range(5):
            s.span((-0.77 + j * 0.05, -0.745 + j * 0.05), (v + 0.17, v + 0.195), (1.08, 1.093),
                   ("glow_cyan", "glow_green", "glow_amber", "glow_cyan", "glow_green")[(j + k) % 5])
        s.span((-0.77, -0.53), (v + 0.05, v + 0.13), (1.08, 1.091), "screen")
        s.bars(-0.76, v + 0.058, (1.085, 1.096), 6, ("glow_mint", "glow_cyan"), 0.024, 0.014, 0.06)
    # hatch
    hx = 1.279
    h = moving(r, "Klappe", (hx, (y0 + y1) / 2, z0 - 0.002), body, "Turn", Y, 95, "door", "maintenance hatch of the instrument racks swings open when somebody comes near", ease=3)
    d = across(h)
    d.plate(cut_rect(z0 + 0.012, z1 - 0.012, y0 + 0.012, y1 - 0.012, 0.05, "bc"), 1.236, 1.272, "hull_shade", 0.008, lv=1)
    d.plate(cut_rect(z0 + 0.07, z1 - 0.07, y0 + 0.45, y1 - 0.08, 0.05), 1.262, 1.283, "hull", 0.0, lv=0)
    d.vent((z0 + 0.09, z1 - 0.09), (y0 + 0.08, y0 + 0.38), (1.268, 1.296), 7)
    d.span((z0 + 0.13, z1 - 0.13), (y1 - 0.24, y1 - 0.17), (1.275, 1.291), "safety")
    d.line([(z1 - 0.115, 1.22, 1.275), (z1 - 0.115, 1.22, 1.318), (z1 - 0.115, 1.42, 1.318), (z1 - 0.115, 1.42, 1.275)], 0.012, "iron", 0.03, 6)
    d.span((z0 + 0.06, z1 - 0.06), (y0 + 0.06, y1 - 0.06), (1.228, 1.24), "graphite_dark")
    for v in (0.80, 1.28, 1.76):
        d.tube((z0 - 0.002, v - 0.05, 1.279), (z0 - 0.002, v + 0.05, 1.279), 0.013, "iron", 8)
        d.span((z0 - 0.002, z0 + 0.05), (v - 0.035, v + 0.035), (1.268, 1.284), "iron")
        s.span((-0.995, z0 - 0.021), (v - 0.035, v + 0.035), (1.25, 1.275), "iron")
    recorder(r, body)
    # conduits on the inner side, towards the shaft
    l = leftward(body)
    for k, c in enumerate(("safety", "hose", "hull_dark")):
        l.line([(-0.95 + k * 0.075, 0.27, -0.635), (-0.95 + k * 0.075, 1.86, -0.635), (-0.72 + k * 0.075, 2.02, -0.635), (-0.72 + k * 0.075, 2.12, -0.635)], 0.017, c, 0.07, 6)
    for v in (0.75, 1.3):
        l.span((-1.0, -0.75), (v, v + 0.035), (-0.665, -0.608), "graphite")
    l.span((-0.45, 0.30), (0.95, 1.65), (-0.665, -0.64), "hull_dark")
    l.span((-0.38, 0.23), (1.08, 1.56), (-0.65, -0.632), "screen")
    l.bars(-0.35, 1.13, (-0.64, -0.622), 9, ("glow_cyan", "glow_mint", "glow_cyan", "glow_amber"), 0.035, 0.03, 0.36)


def recorder(r, body):
    """Strip chart recorder on the front: paper runs over a roll, the pen swings with the sounding."""
    f = front(body, 0.49)
    f.plate(cut_rect(0.675, 1.125, 0.32, 0.92, 0.05), -0.02, 0.035, "hull_dark", 0.008, lv=1)
    f.vent((0.74, 1.06), (0.42, 0.62), (0.02, 0.056), 5)
    f.frame((0.675, 1.125), (0.955, 1.655), (-0.02, 0.105), 0.035, "graphite", 0.04, lv=1)
    f.span((0.70, 1.10), (0.98, 1.63), (-0.018, 0.022), "graphite_dark", lv=1)
    f.span((0.735, 1.065), (1.06, 1.60), (0.012, 0.03), "dial")
    for k in range(6):
        f.span((0.737, 1.063), (1.13 + k * 0.05, 1.133 + k * 0.05), (0.022, 0.0335), "hull_dark")
    trace = [(0.90 + 0.10 * math.sin(k * 0.9) * (0.35 + 0.65 * abs(math.sin(k * 0.37))), 1.10 + k * 0.02) for k in range(17)]
    f.strip([(u - 0.005, v) for u, v in trace] + [(u + 0.005, v) for u, v in reversed(trace)], 0.0352, 0.0390, "red")
    for u in ((0.70, 0.731), (1.069, 1.10)):
        f.tube((u[0], 1.055, 0.078), (u[1], 1.055, 0.078), 0.012, "iron", 6)
    f.tube((0.70, 1.445, 0.062), (1.10, 1.445, 0.062), 0.009, "chrome", 6)
    f.tube((0.70, 1.475, 0.062), (1.10, 1.475, 0.062), 0.006, "iron", 6)
    f.plate(cut_rect(0.675, 1.125, 1.675, 1.93, 0.04), -0.02, 0.04, "hull", 0.008, lv=1)
    f.span((0.73, 1.07), (1.75, 1.85), (0.03, 0.047), "petrol")
    f.span((0.76, 1.04), (1.79, 1.81), (0.036, 0.054), "glow_cyan")
    roll = moving(r, "Papierwalze", (0.90, 1.055, 0.568), body, "Spin", X, 25, "work", "chart paper runs over the roll of the recorder")
    q = Form(roll)
    q.tube((0.738, 1.055, 0.568), (1.062, 1.055, 0.568), 0.034, "dial", 12)
    for x in (0.734, 1.052):
        q.tube((x, 1.055, 0.568), (x + 0.014, 1.055, 0.568), 0.041, "safety", 10)
    for k in range(4):
        a = math.radians(90 * k)
        q.span((0.76, 1.04), (1.055 + 0.032 * math.cos(a) - 0.003, 1.055 + 0.032 * math.cos(a) + 0.003), (0.568 + 0.032 * math.sin(a) - 0.003, 0.568 + 0.032 * math.sin(a) + 0.003), "graphite")
    pen = moving(r, "Schreibstift", (0.90, 1.46, 0.552), body, "Slide", X, 0.115, "reach", "pen of the recorder swings with the sounding", ease=6)
    q = Form(pen)
    q.span((0.872, 0.928), (1.43, 1.492), (0.535, 0.572), "safety")
    q.strut((0.90, 1.44, 0.560), (0.90, 1.385, 0.53), 0.012, 0.012, "iron", X)


def colliders(r):
    # the four boxes of the old model, unchanged, and the tread in front of the console
    r.collider("Kabine", (0.0, 1.15, -0.4), (2.7, 2.3, 2.3))
    r.collider("Sockel", (0.0, 0.15, 0.0), (3.6, 0.3, 3.6))
    r.collider("Mast", (0.0, 3.6, -0.5), (0.5, 2.6, 0.5))
    r.collider("Pult", (0.0, 0.95, 1.45), (1.3, 1.3, 0.6))
    r.collider("Tritt", (0.0, 0.075, 1.89), (1.5, 0.15, 0.2))
