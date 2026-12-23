"""g05 Drohnenhangar · launch well: lined shaft, four turning lift spindles, the platform with its hook trough and foot clamps."""
import math

from mathutils import Matrix, Vector

import g05_formen as F
from g05_formen import Form, X, Y, Z, at, bone_frame, cut_rect, moving, plan, radial, wall

FL = 0.30
WELL = 1.665                   # inner face of the shaft lining
PAD, PAD_CUT = 1.58, 0.30      # lift platform
PAD_REST, LIFT = 0.62, 1.88
SPINDLE = 2.175                # spindle axis on the diagonal
PITCH = 0.20                   # metres the platform rises per turn
HOOK_R = 0.30                  # trough the hook of the drone hangs into
CORNERS = ((-1, 1), (1, 1), (1, -1), (-1, -1))


def well(r, hall):
    p = r.part("Schacht", parent=hall)
    # lining: front wall with the window towards the service door, then the three closed ones
    for k, side in enumerate(("front", "back", "left", "right")):
        f = wall(p, side, 0, inside=True)
        half = WELL + 0.06 if k < 2 else WELL + 0.012
        holes = [(-0.72, 0.72, 1.02, 2.06)] if side == "front" else []
        f.sheet((-half, half), (FL - 0.012 - 0.004 * k, 2.43 + 0.004 * k), (WELL, WELL + 0.055), holes, "steel_dark", lv=1)
        g = Form(p, bone_frame((0, 0, 0), -(f.turn @ Vector(X)), Y, -(f.turn @ Vector(Z))), True)      # towards the well: w = -distance
        for u in (-1.15, -0.95, 0.95, 1.15) if side == "front" else (-1.15, -0.4, 0.4, 1.15):
            g.span((u - 0.03, u + 0.03), (0.36, 2.36), (-WELL - 0.01, -WELL + 0.028), "graphite", lv=0)
        for u in (-0.76, 0.76) if side == "front" else (-0.76, 0, 0.76):
            if side != "front":
                g.glow((u - 0.02, u + 0.02), (0.80, 2.10), (-WELL - 0.008, -WELL + 0.022), "glow_cyan", 0.02)
        g.stripes((-1.02, 1.02), (2.20, 2.30), (-WELL - 0.008, -WELL + 0.031), 9)
        if side == "front":
            f.frame((-0.79, 0.79), (0.95, 2.13), (WELL + 0.045, WELL + 0.085), 0.075, "safety", lv=0)
            f.tube((-0.75, 1.30, WELL + 0.03), (0.75, 1.30, WELL + 0.03), 0.018, "chrome", 8, lv=0)
    q = plan(p, inside=True)
    # buffers under the platform and the drain in the middle
    for sx, sz in CORNERS:
        q.sub(Matrix.Translation((sx * 0.95, sz * 0.95, 0))).drum((0, 0, FL), Z, [(0.09, 0), (0.09, 0.03), (0.055, 0.045), (0.055, 0.09), (0, 0.09)], "rubber", 12)
        d = radial(p, (sx, 0, sz), True)
        # bearing blocks of the spindles, top one tucked into the corner under the slab
        for y0, y1 in ((FL - 0.015, 0.352), (2.372, 2.425)):
            d.sub(bone_frame((0, 0, 0), X, Z, (0, -1, 0))).plate([(2.055, -0.27), (2.33, -0.02), (2.33, 0.02), (2.055, 0.27)], -y1, -y0, "graphite", lv=1)
    for i, (sx, sz) in enumerate(CORNERS):
        spindle(r, p, i, sx, sz)
    return p


def spindle(r, well_part, i, sx, sz):
    x, z = sx * SPINDLE / math.sqrt(2), sz * SPINDLE / math.sqrt(2)
    p = moving(r, f"Hubspindel{i}", (x, 0.36, z), well_part, "Turn", Y, 360 * LIFT / PITCH, "gate", "lift spindle turns once per 0.2 m the platform rises", 1.2, bright=True)
    f = at(p, (x, 0.36, z), True)
    top = 2.364 - 0.36
    if r.lod:
        f.tube((0, 0, 0), (0, top, 0), 0.036, "steel", 6, lv=1)
        return
    f.lathe((0, 0, 0), Y, [(0, 0), (0.05, 0), (0.05, 0.03), (0, 0.03)], "graphite", 10)
    f.lathe((0, 0, 0), Y, [(0, top - 0.03), (0.05, top - 0.03), (0.05, top), (0, top)], "graphite", 10)
    # double threaded screw: a twisted flat bar
    n = 58
    secs = []
    for k in range(n + 1):
        h = 0.02 + (top - 0.036) * k / n
        a = 2 * math.pi * h / PITCH
        c, s = math.cos(a), math.sin(a)
        secs.append([(u * c - v * s, h, u * s + v * c) for u, v in ((-0.043, -0.016), (0.043, -0.016), (0.043, 0.016), (-0.043, 0.016))])
    f.loft(secs, "steel", 0.0, lv=0)


def platform(r, well_part):
    p = moving(r, "Hebebuehne", (0, PAD_REST, 0), well_part, "Slide", Y, LIFT, "gate", "lift platform raises the drone through the open roof", 1.2)
    f = plan(p)
    T = PAD_REST
    pad = F.square(PAD, PAD_CUT)
    f.pierced(pad, HOOK_R, T - 0.085, T, "steel_dark", 32, bevel=0.0, lv=2)
    f.annulus(F.square(PAD - 0.03, PAD_CUT), F.square(PAD - 0.17, PAD_CUT - 0.06), T - 0.20, T - 0.07, "graphite", lv=1)
    for a in range(4):
        g = f.sub(Matrix.Rotation(math.pi / 2 * a, 4, 'Z'))
        for v in (-0.22, 0.22):
            g.span((0.30, PAD - 0.10), (v - 0.03, v + 0.03), (T - 0.185, T - 0.078), "graphite", lv=0)
        # kerb with hazard marks, tread plates and light bars along the rim
        g.span((PAD - 0.055, PAD - 0.012), (-1.12, 1.12), (T - 0.012, T + 0.022), "safety", lv=1)
        for k in range(6):
            v = -0.95 + k * 0.38
            g.box((PAD - 0.033, v, T + 0.022), (0.03, 0.16, 0.012), "graphite_dark")
        g.span((1.33, 1.37), (-0.62, 0.62), (T - 0.008, T + 0.006), "glow_cyan", lv=1)
        g.plate([(0.52, -0.05), (0.76, -0.17), (0.76, -0.07), (0.62, 0), (0.76, 0.07), (0.76, 0.17), (0.52, 0.05)], T - 0.008, T + 0.005, "safety", lv=1)
    # landing ring for the feet, trough for the hook
    f.ring((0, 0, 0), Z, 0.90, 1.17, T - 0.008, T + 0.0045, "graphite", 40, lv=1)
    f.ring((0, 0, 0), Z, 1.205, 1.245, T - 0.008, T + 0.006, "hull", 40, lv=1)
    for k in range(12):
        g = f.sub(Matrix.Rotation(math.pi / 6 * (k + 0.5), 4, 'Z'))
        g.box((1.035, 0, T + 0.001), (0.18, 0.035, 0.012), "steel")
    f.lathe((0, 0, 0), Z, [(HOOK_R + 0.03, T - 0.04), (HOOK_R + 0.03, T - 0.20), (0, T - 0.20)], "graphite_dark", 24, lv=1)
    f.lathe((0, 0, 0), Z, [(0, T - 0.16), (0.29, T - 0.16), (0.29, T - 0.205)], "graphite_dark", 24, lv=1)
    f.ring((0, 0, 0), Z, HOOK_R - 0.012, HOOK_R + 0.06, T - 0.03, T + 0.008, "safety", 32, lv=1)
    f.ring((0, 0, 0), Z, 0.15, 0.20, T - 0.17, T - 0.15, "glow_cyan", 24, lv=0)
    for sx, sz in CORNERS:
        # carriage with the nut that rides on the spindle
        d = radial(p, (sx, 0, sz))
        d.box((2.045, T - 0.205, 0), (0.12, 0.10, 0.2), "graphite", lv=0)
        d.ring((SPINDLE, 0, 0), Y, 0.058, 0.10, T - 0.252, T - 0.162, "brass", 16, lv=0)
    r.anchor("Landeplatz", (0, T, 0), p)
    for i, (sx, sz) in enumerate(CORNERS):
        clamp(r, p, i, sx, sz)
    return p


def clamp(r, pad, i, sx, sz):
    """Foot clamp: stands upright, tips 65 degrees inwards over the runner of the docked drone."""
    d = Vector((sx, 0, sz)).normalized()
    pivot = (sx * 1.06, PAD_REST + 0.035, sz * 1.06)
    m = bone_frame(pivot, -d, Y, (-d).cross(Vector(Y)))                 # u inwards, v up, w sideways
    b = Form(pad, m)
    b.span((-0.11, 0.09), (-0.05, -0.022), (-0.11, 0.11), "graphite", lv=1)
    for s in (-1, 1):
        b.plate([(-0.07, -0.03), (0.06, -0.03), (0.035, 0.035), (-0.035, 0.035)], *sorted((s * 0.062, s * 0.09)), "steel_dark", lv=0)
        b.screw((-0.09, -0.022, s * 0.085), Y, 0.011)
    b.tube((0, 0, 0.055), (0, 0, 0.098), 0.017, "chrome", 8)
    b.tube((0, 0, -0.098), (0, 0, -0.055), 0.017, "chrome", 8)
    axis = ((0.707107, 0, 0.707107), (0.707107, 0, -0.707107), (-0.707107, 0, -0.707107), (-0.707107, 0, 0.707107))[i]
    p = moving(r, f"Klammer{i}", pivot, pad, "Turn", axis, -65, "working", "foot clamp tips over the runner of the docked drone", 3)
    f = Form(p, m)
    f.plate([(-0.018, -0.006), (0.014, -0.012), (0.02, 0.012), (0.02, 0.12), (0.035, 0.26), (0.095, 0.325), (0.085, 0.375), (0.02, 0.36), (-0.045, 0.27), (-0.055, 0.12)],
            -0.045, 0.045, "safety", lv=1)
    f.plate([(0.038, 0.225), (0.115, 0.31), (0.092, 0.33), (0.02, 0.25)], -0.055, 0.055, "rubber", lv=0)
    f.box((-0.05, 0.19, 0), (0.024, 0.11, 0.03), "glow_cyan", (0, 0, 2))
