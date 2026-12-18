"""g02 Vermessungsstation (Building_Survey): 4 x 4 m survey station with a turning sensor mast, a drill probe and a map hologram.

Unity space, metres, +z = front (console). Drop-in replacement of the old model (Tools/Blender/buildings/models_buildings.py):
plinth 3.6 x 0.3 m, cabin 2.7 x 2.3 x 2.3 m at z -0.4, mast column at (0, -0.5) from the roof to 4.9 m, console at z 1.45 with
the anchor "Bedienpult" (0, 0.3, 1.45), level marks Stufe1..3 on its front, status lamp at (1.35, 2.55, 0.9); the four old
collider boxes stay exactly as they were. Top of the dish below 5.7 m (Buildings/BuildingModels.BodyHeight) in every pose.

Outside: chamfered plinth with deck tiles, hazard rim and step; cabin with corner pilasters, orange collars, a small control room
behind the front window, maintenance hatch on the right, fans and a ladder at the back, a drill niche on the left with the
telescopic probe, its winch and a core sample carousel. Roof: turning mast with lidar and a large dish on an elevation axle,
radar bar, small satellite dish, wind cups and vane, direction finder loop. Console with a terrain hologram under a canopy.

Rest pose = probe drawn up, hatch shut, dish at its middle elevation. Every moving part is declared with moving(...).
"""
import math

from mathutils import Matrix, Vector

import pump_kit as P
from gebaeude_kit import Pen, X, Y, Z, axis_frame, bone_frame, cut_rect, gear_outline, trs, wall_pen
from g_hilfe_vtd import (arc_tube, ball, beacon, fan_unit, glow_strip, level_marks, moving, plan, plaque, screen_bars,  # noqa: F401
                         side, status_lamp, torus)

NAME = "Building_Survey"
DESCRIPTION = ("Vermessungsstation 4 x 4 m: Sockel, Kabine mit Leitstand, drehender Sensormast mit Parabolschuessel und Lidar, "
               "Bohrsonde mit Teleskoprohr und Probenkarussell, Radar, Wetterstation, Pult mit Kartenhologramm. Bewegte Teile siehe moving.")
SIZE = 5.7
FOOTPRINT = (4.0, 4.0)
HEIGHT = 5.7
LEVELS = 3
PARTS = ()
NO_PORT = True
ANCHORS = ()
AO_REACH = 0.32

PL = 0.3                                   # top of the plinth
CX, CZ0, CZ1, CY = 1.3, -1.5, 0.7, 2.2     # cabin half width, back and front face, roof slab bottom
SKIN = 0.12                                # panel layer in front of the core
NICHE = (-1.22, 0.04, 2.08, -0.3)          # drill niche in the left side: z from, z to, ceiling, back wall x
PROBE = (-1.0, -0.6)                       # x, z of the drill probe
CAROUSEL = (-0.6, -0.22)                   # x, z of the sample carousel
ROOM = (-0.86, 0.86, 1.0, 2.04, 0.1)       # control room behind the front window: x, x, floor, ceiling, back wall z
MAST = (0.0, -0.5)
MAST_Y, ELEV_Y = 2.58, 4.3                 # foot of the turning collar, elevation axle of the dish
TILT = 38.0                                # elevation of the dish in the rest pose (degrees above the horizon)

CLEAR = (
    ("walkway right", (1.44, PL + 0.03, -1.5), (1.8, 2.0, 0.72), ("Klappe",)),
    ("walkway left", (-1.8, PL + 0.03, -1.5), (-1.44, 2.0, 0.72), ()),
    ("walkway back", (-1.8, PL + 0.03, -1.8), (1.8, 2.0, -1.69), ()),
    ("beside the console", (-1.8, PL + 0.03, 0.86), (-0.78, 2.0, 1.8), ()),
    ("beside the console ", (0.78, PL + 0.03, 0.86), (1.8, 2.0, 1.8), ()),
    ("player at the console", (-0.6, 0.2, 1.8), (0.6, 2.0, 2.1), ()),
)
# The hatch swings out into the walkway (no collider, like a door); the hologram is light, not a body.
UNCOVERED_OK = ("Klappe", "Hologramm", "Hologrammring")

VIEWS = (
    ("vorne", (5.6, 3.3, 7.4), (0.0, 2.3, 0.0), 40, (1.0, 0, 2.6, 200)),
    ("hinten", (-6.0, 4.0, -6.6), (0.0, 2.4, -0.3), 40, (-1.4, 0, -2.6, 20)),
    ("links", (-7.8, 2.4, 1.8), (0.0, 2.2, -0.3), 40, (-2.4, 0, 1.0, 270)),
    ("dach", (3.6, 8.8, 5.2), (0.0, 3.0, -0.4), 42, None),
    ("nische", (-3.6, 1.6, 0.4), (-0.9, 1.1, -0.4), 46, None),
    ("pult", (1.3, 2.0, 3.6), (0.0, 1.5, 0.9), 50, None),
    ("schuessel", (2.6, 5.6, 2.6), (0.0, 4.4, -0.3), 46, None),
)
WORK_VIEWS = (
    ("vorne", (5.6, 3.3, 7.4), (0.0, 2.3, 0.0), 40, (1.0, 0, 2.6, 200)),
    ("links", (-6.4, 2.2, 2.6), (-0.6, 1.6, -0.4), 44, None),
)


def front(part, inside=False):
    return wall_pen(part, "front", CZ1, inside)


def back(part, inside=False):
    return Pen(part, bone_frame((0, 0, CZ0), X, Y, (0, 0, -1)), inside)


def right(part, inside=False):
    return Pen(part, bone_frame((CX, 0, 0), Z, Y, X), inside)


def left(part, inside=False):
    return Pen(part, bone_frame((-CX, 0, 0), Z, Y, (-1, 0, 0)), inside)


# ------------------------------------------------------------------ plinth
def plinth(r):
    p = r.part("Sockel")
    b, top = Pen(p), plan(p)
    top.plate(cut_rect(-1.8, 1.8, -1.8, 1.8, 0.32), 0.0, 0.2, "graphite", 0.03, lv=2)
    top.plate(cut_rect(-1.76, 1.76, -1.76, 1.76, 0.3), 0.18, 0.235, "graphite_dark", 0.0, lv=1)
    if r.lod == 2:
        top.plate(cut_rect(-1.72, 1.72, -1.72, 1.72, 0.28), 0.2, PL, "floor", 0, lv=2)
    else:
        # deck tiles around the cabin (the cabin and the niche floor are drawn separately)
        xs = (-1.72, -1.3, -0.65, 0.0, 0.65, 1.3, 1.72)
        zs = (-1.72, -1.5, -0.8, 0.0, 0.7, 1.2, 1.72)
        for i, (x0, x1) in enumerate(zip(xs, xs[1:])):
            for k, (z0, z1) in enumerate(zip(zs, zs[1:])):
                x, z = (x0 + x1) / 2, (z0 + z1) / 2
                if -CX < x < CX and CZ0 < z < CZ1:
                    continue
                colour = "floor_light" if z > CZ1 else "floor"
                if abs(x) > 1.4 and abs(z) > 1.4:          # the cut corners: a clipped plate instead of a tile
                    sx, sz = (1 if x > 0 else -1), (1 if z > 0 else -1)
                    poly = [(x0 + 0.015, z0 + 0.015), (x1 - 0.015, z0 + 0.015), (x1 - 0.015, z1 - 0.015), (x0 + 0.015, z1 - 0.015)]
                    top.plate(clip(poly, sx, sz, 3.13), 0.235, PL, colour, 0, lv=1)
                    continue
                verts, faces = P.K.geo_frustum((x1 - x0, z1 - z0), (x1 - x0 - 0.03, z1 - z0 - 0.03), 0.065)
                b.put((verts, faces), trs((x, 0.235, z)), colour, 0, lv=1)
    # niche floor with the probe hole
    n0, n1, ceil, nx = NICHE
    px, pz = PROBE
    top.holed((-CX, nx), (n0, n1), (0.2, PL), (px, pz), 0.13, "floor_dark", 32, lv=1)
    # glow line and bolts around the rim, hazard edge at the front
    for s in range(4):
        m = Matrix.Rotation(math.radians(90 * s), 4, 'Y')
        f = Pen(p, m @ bone_frame((0, 0, 1.8), X, Y, Z))
        f.span((-1.2, 1.2), (0.07, 0.13), (-0.01, 0.012), "graphite_dark", 0, lv=1)
        f.span((-1.15, 1.15), (0.085, 0.115), (0.0, 0.02), "glow_cyan", 0, lv=1)
        for u in (-1.35, -0.7, 0.7, 1.35):
            f.screw((u, 0.1, 0.0), Z, 0.026)
    for sx in (-1, 1):
        for sz in (-1, 1):
            c = (sx * 1.47, 0, sz * 1.47)
            b.lathe(c, Y, [(0.16, 0), (0.16, 0.04), (0.12, 0.06), (0.12, 0.18), (0, 0.18)], "safety", 16, lv=1)
            b.lathe((c[0], PL, c[2]), Y, [(0.09, -0.004), (0.09, 0.008), (0.05, 0.02), (0, 0.022)], "hull_dark", 12, lv=0)
            b.screws((c[0], PL + 0.008, c[2]), Y, 0.075, 6, 0.012)
    for i in range(12):
        x = -1.46 + i * 0.265
        top.plate([(x - 0.1, 1.6), (x + 0.04, 1.6), (x + 0.12, 1.7), (x - 0.02, 1.7)], PL, PL + 0.007, "hazard", 0, lv=1)
    top.span((-1.62, 1.62), (1.56, 1.585), (PL, PL + 0.006), "safety", 0, lv=1)
    # step in front of the console
    b.box((0, 0.075, 1.89), (1.5, 0.15, 0.18), "graphite", bevel=0.02, lv=1)
    b.box((0, 0.153, 1.89), (1.42, 0.012, 0.14), "floor_light", bevel=0, lv=0)
    for i in range(7):
        b.box((-0.6 + i * 0.2, 0.16, 1.95), (0.12, 0.008, 0.04), "hazard", bevel=0, lv=0)
    # cable duct from the console into the cabin
    b.box((0.42, PL + 0.02, 0.93), (0.16, 0.05, 0.48), "graphite", bevel=0.01, lv=0)
    for k in range(4):
        b.box((0.42, PL + 0.047, 0.76 + k * 0.11), (0.17, 0.008, 0.03), "hazard", bevel=0, lv=0)
    # probe hole in the niche floor
    b.ring((px, PL, pz), Y, 0.13, 0.25, -0.004, 0.012, "hazard", 24, lv=1)
    b.lathe((px, 0.205, pz), Y, [(0.135, 0), (0, 0.002)], "graphite_dark", 20, lv=1)
    b.screws((px, PL + 0.012, pz), Y, 0.205, 8, 0.016)
    for k in range(6):
        a = math.radians(k * 60 + 30)
        b.box((px + 0.32 * math.cos(a), PL + 0.004, pz + 0.32 * math.sin(a)), (0.1, 0.008, 0.04), "safety", rot=(0, -k * 60 - 30, 0), bevel=0, lv=0)
    return p


# ------------------------------------------------------------------ cabin
def clip(poly, a, b, c):
    """Part of a polygon with a*u + b*v <= c (Sutherland-Hodgman)."""
    out = []
    for i, p in enumerate(poly):
        q = poly[(i + 1) % len(poly)]
        fp, fq = a * p[0] + b * p[1] - c, a * q[0] + b * q[1] - c
        if fp <= 0:
            out.append(p)
        if fp * fq < 0:
            t = fp / (fp - fq)
            out.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
    return out


def cabin(r):
    p = r.part("Kabine")
    lod2 = r.lod == 2
    n0, n1, ceil, nx = NICHE
    core = "hull" if lod2 else "graphite_dark"
    e = 0.0 if lod2 else SKIN
    b = Pen(p)
    # core with the niche on the left and the control room behind the front window
    rx0, rx1, ry0, ry1, rz = ROOM
    b.span((nx, CX - e), (PL, CY), (CZ0 + e, CZ1 - e if lod2 else rz), core, 0, lv=2)
    b.span((-CX + e, nx), (PL, CY), (CZ0 + e, n0), core, 0, lv=2)
    b.span((-CX + e, nx), (ceil, CY), (n0, n1), core, 0, lv=2)
    if lod2:
        b.span((-CX + e, nx), (PL, CY), (n1, CZ1 - e), core, 0, lv=2)
    else:
        b.span((-CX + e, nx), (PL, CY), (n1, rz), core, 0, lv=1)
        b.span((rx0, rx1), (PL, ry0), (rz, CZ1 - e), core, 0, lv=1)
        b.span((rx0, rx1), (ry1, CY), (rz, CZ1 - e), core, 0, lv=1)
        for s in (-1, 1):
            b.span(sorted((s * 0.86, s * (CX - e))), (PL, CY), (rz, CZ1 - e), core, 0, lv=1)
    skirt = "graphite_dark"
    # ---- front: window into the control room, emblem below, light strip above
    f = front(p)
    win = (-0.86, 0.86, 1.0, 2.04)
    if not lod2:
        f.core((-CX + 0.1, CX - 0.1), (PL, CY), (-SKIN, -SKIN + 0.04), [(win[0] - 0.01, win[1] + 0.01, win[2] - 0.01, win[3] + 0.01)], "graphite_dark", lv=1)
    f.panel((-1.18, 1.18), (PL, 0.56), (-SKIN, -0.005), skirt, bevel=0.02, lv=1)
    f.panel((-1.18, 1.18), (0.56, 1.0), (-SKIN, -0.02), "hull", 0.09, "ab", rivets=True, lv=1)
    f.panel((-1.18, win[0]), (1.0, 2.04), (-SKIN, -0.035), "hull_shade", lv=1)
    f.panel((win[1], 1.18), (1.0, 2.04), (-SKIN, -0.035), "hull_shade", lv=1)
    f.panel((-1.18, 1.18), (2.04, CY), (-SKIN, -0.02), "hull", lv=1)
    for s in (-1, 1):
        f.louvre(sorted((s * 0.92, s * 1.14)), (1.2, 1.85), (-0.03, 0.005), 6)
        f.screw((s * 1.03, 1.1, -0.03), Z, 0.018)
        f.screw((s * 1.03, 1.95, -0.03), Z, 0.018)
    f.window((win[0], win[1]), (win[2], win[3]), (-SKIN - 0.03, -0.01), 3, bar=0.08, cut=0.16)
    plaque(f, (-0.75, -0.15), (0.66, 0.9), -0.02, "petrol", lv=0)
    # radar emblem: ring, sweep wedge and blips
    g = f.sub(Matrix.Translation((0.42, 0.78, -0.02)))
    g.ring((0, 0, 0), Z, 0.15, 0.18, 0.0, 0.022, "safety", 24, lv=0)
    g.plate([(0, 0)] + [(0.14 * math.cos(math.radians(a)), 0.14 * math.sin(math.radians(a))) for a in range(30, 91, 15)], 0.0, 0.016, "glow_cyan", 0, lv=0)
    for u, v in ((-0.07, -0.05), (0.06, -0.08), (-0.03, 0.08)):
        g.lathe((u, v, 0), Z, [(0.018, 0), (0.018, 0.02), (0, 0.024)], "glow_amber", 8, lv=0)
    f.span((-0.75, 0.75), (2.09, 2.13), (-0.01, 0.012), "glow_cyan", 0, lv=0)
    for s in (-1, 1):
        f.screw((s * 1.06, 0.7, -0.02), Z, 0.022)
    # ---- control room behind the window
    if not lod2:
        cr = Pen(p, None, True)
        cr.span((-0.86, 0.86), (1.0, 1.02), (0.1, 0.58), "floor_dark", 0, lv=1)
        cr.span((-0.86, 0.86), (2.0, 2.04), (0.1, 0.58), "lining_shade", 0, lv=1)
        cr.span((-0.86, 0.86), (1.02, 2.0), (0.1, 0.13), "lining", 0, lv=1)
        cr.span((-0.86, -0.83), (1.02, 2.0), (0.1, 0.58), "lining_shade", 0, lv=1)
        cr.span((0.83, 0.86), (1.02, 2.0), (0.1, 0.58), "lining_shade", 0, lv=1)
        cr.span((-0.8, 0.8), (1.02, 1.32), (0.13, 0.42), "petrol", 0.01, lv=1)
        cr.box((0, 1.34, 0.3), (1.62, 0.04, 0.36), "graphite", bevel=0.008, lv=1)
        for k, u in enumerate((-0.52, 0.0, 0.52)):
            m = cr.sub(trs((u, 1.62, 0.16), (-12, 0, 0)))
            m.box((0, 0, 0), (0.46, 0.3, 0.03), "graphite", bevel=0.006, lv=0)
            m.box((0, 0, 0.017), (0.4, 0.24, 0.006), "screen", bevel=0, lv=0)
            screen_bars(m, -0.17, -0.1, 0.02, 5, (("glow_cyan", "glow_mint"), ("glow_amber",), ("glow_cyan", "glow_green"))[k], 0.04, 0.03, 0.15)
        for k in range(6):
            cr.box((-0.3 + k * 0.12, 1.37, 0.4), (0.08, 0.018, 0.06), ("safety", "hull", "glow_cyan", "hull", "red", "hull")[k], bevel=0, lv=0)
        cr.box((0, 1.98, 0.35), (1.2, 0.03, 0.08), "glow_warm", bevel=0, lv=0)
        cr.box((0.55, 1.12, 0.42), (0.3, 0.2, 0.25), "safety", bevel=0.02, lv=0)                 # chair
        cr.box((0.55, 1.35, 0.52), (0.3, 0.3, 0.06), "safety", bevel=0.02, lv=0)
    # ---- right side: hatch recess, porthole, louvre
    s = right(p)
    hatch = (-0.95, -0.35, 0.62, 1.95)
    s.panel((-1.42, 0.62), (PL, 0.56), (-SKIN, -0.005), skirt, bevel=0.02, lv=1)
    s.panel((-1.42, hatch[0] - 0.03), (0.56, 2.08), (-SKIN, -0.025), "hull", lv=1)
    s.panel((hatch[1] + 0.03, 0.62), (0.56, 1.15), (-SKIN, -0.025), "hull", 0.08, "b", rivets=True, lv=1)
    s.panel((hatch[1] + 0.03, 0.62), (1.15, 2.08), (-SKIN, -0.03), "hull_shade", lv=1)
    s.panel((hatch[0] - 0.03, hatch[1] + 0.03), (0.56, hatch[2] - 0.02), (-SKIN, -0.025), "hull", lv=1)
    s.panel((hatch[0] - 0.03, hatch[1] + 0.03), (hatch[3] + 0.02, 2.08), (-SKIN, -0.025), "hull", lv=1)
    s.panel((-1.42, 0.62), (2.08, CY), (-SKIN, -0.015), "petrol", lv=1)
    s.span(hatch[:2], hatch[2:], (-SKIN, -0.1), "graphite_dark", 0, lv=1)                     # recess behind the hatch
    for k in range(4):
        v = hatch[2] + 0.12 + k * 0.31
        s.span((hatch[0] + 0.06, hatch[1] - 0.06), (v, v + 0.24), (-0.1, -0.07), "graphite", 0.006, lv=0)
        for j in range(5):
            s.box((hatch[0] + 0.12 + j * 0.08, v + 0.17, -0.07), (0.03, 0.03, 0.012), ("glow_cyan", "glow_green", "glow_amber", "glow_cyan", "glow_green")[(j + k) % 5], bevel=0, lv=0)
        s.span((hatch[0] + 0.1, hatch[1] - 0.1), (v + 0.04, v + 0.1), (-0.07, -0.064), "iron", 0, lv=0)
    # porthole with glass and glints
    pu, pv = 0.22, 1.62
    s.ring((pu, pv, 0), Z, 0.2, 0.27, -0.04, 0.02, "safety", 24, lv=1)
    s.lathe((pu, pv, -0.022), Z, [(0.205, 0), (0, 0.001)], "glass", 20, lv=1)
    for du, half in ((-0.05, 0.022), (0.04, 0.01)):
        s.plate([(pu + du - half - 0.05, pv - 0.1), (pu + du + half - 0.05, pv - 0.1), (pu + du + half + 0.05, pv + 0.1), (pu + du - half + 0.05, pv + 0.1)],
                -0.02, -0.016, "glint", 0, lv=0)
    s.screws((pu, pv, 0.02), Z, 0.235, 8, 0.016)
    s.louvre((0.0, 0.48), (0.68, 0.98), (-0.03, 0.01), 5)
    # junction box and conduit to the roof
    s.box((0.36, 1.2, -0.0), (0.22, 0.28, 0.1), "graphite", bevel=0.02, lv=0)
    s.box((0.36, 1.24, 0.052), (0.12, 0.05, 0.01), "glow_amber", bevel=0, lv=0)
    s.hose([(0.36, 1.34, 0.0), (0.36, 2.0, 0.0), (0.36, 2.2, -0.05)], 0.028, "graphite", 0.06, 8, lv=0)
    for v in (1.55, 1.85):
        s.box((0.36, v, -0.01), (0.08, 0.03, 0.06), "safety", bevel=0, lv=0)
    # ---- back: fans, ladder, pipes
    k = back(p)
    fans = [(-0.22, 1.42), (0.6, 1.42)]
    k.panel((-1.18, 1.18), (PL, 0.56), (-SKIN, -0.005), skirt, bevel=0.02, lv=1)
    for u0, u1 in ((-1.18, -0.58), (0.14, 0.24), (0.96, 1.18)):
        k.panel((u0, u1), (0.56, 2.04), (-SKIN, -0.025), "hull", lv=1)
    for i, (u, v) in enumerate(fans):
        if r.lod < 2:
            k.holed((u - 0.36, u + 0.36), (v - 0.36, v + 0.36), (-SKIN, -0.025), (u, v), 0.3, "hull_shade", 32, lv=1)
        k.panel((u - 0.36, u + 0.36), (0.56, v - 0.36), (-SKIN, -0.025), "hull", 0.06, "ab", lv=1)
        k.panel((u - 0.36, u + 0.36), (v + 0.36, 2.04), (-SKIN, -0.02), "petrol", lv=1)
        k.span((u - 0.2, u + 0.2), (1.9, 1.94), (-0.02, 0.0), "glow_cyan", 0, lv=0)
        fan_unit(r, p, f"Luefter{i}", (u, v, CZ0), (0, 0, -1), 0.27, 6, "power", 300 - i * 60, 0.12, "cooling fan of the electronics")
    k.panel((-1.18, 1.18), (2.04, CY), (-SKIN, -0.015), "hull", lv=1)
    # ladder up to the roof (rails continue as hand holds)
    lu = (-1.08, -0.76)
    for u in lu:
        k.tube((u, PL, 0.07), (u, 2.86, 0.07), 0.024, "safety", 8, lv=1)
        k.hose([(u, 2.62, 0.07), (u, 2.86, 0.07), (u, 2.86, -0.12), (u, 2.5, -0.12)], 0.024, "safety", 0.08, 8, lv=1)
        for v in (0.7, 1.6, 2.1):
            k.box((u, v, 0.02), (0.05, 0.05, 0.1), "graphite", bevel=0, lv=0)
    for i in range(8):
        k.tube((lu[0], 0.55 + i * 0.27, 0.07), (lu[1], 0.55 + i * 0.27, 0.07), 0.016, "chrome", 6, chamfer=0, lv=0)
    # pipes from the fans to the roof
    for u, c in ((0.98, "sky"), (1.08, "safety")):
        k.hose([(u, PL + 0.25, 0.04), (u, 2.15, 0.04), (u, 2.24, -0.06)], 0.026, c, 0.06, 8, lv=0)
        for v in (0.8, 1.6):
            k.box((u, v, 0.0), (0.06, 0.03, 0.08), "graphite", bevel=0, lv=0)
    P.gauge(p, tuple(k.at((-0.22, 0.82, 0.0))), 0.07, (0, 0, -1))
    # ---- left side: frame around the drill niche
    l = left(p)
    l.panel((-1.42, n0 - 0.02), (PL, CY - 0.02), (-SKIN, -0.02), "hull", lv=1)
    l.panel((n1 + 0.02, 0.62), (PL, CY - 0.02), (-SKIN, -0.02), "hull_shade", lv=1)
    l.panel((n0 - 0.02, n1 + 0.02), (ceil + 0.01, CY), (-SKIN, -0.02), "petrol", lv=1)
    lip = [(n0 - 0.09, PL), (n0, PL), (n0, ceil), (n1, ceil), (n1, PL), (n1 + 0.09, PL), (n1 + 0.09, ceil + 0.03), (n1 - 0.02, ceil + 0.1),
           (n0 + 0.02, ceil + 0.1), (n0 - 0.09, ceil + 0.03)]
    l.plate(lip, -0.06, 0.012, "safety", 0.012, lv=1)
    l.hazard(((n0 + n1) / 2, PL + 0.06, 0.0), (n1 - n0 - 0.04, 0.08, 0.015), 10, lv=0)
    for v in (0.9, 1.6):
        l.screw((-1.32, v, -0.02), Z, 0.022)
        l.screw((0.53, v, -0.02), Z, 0.022)
    # corner pilasters (plan view): chamfered posts with collars
    for sx in (-1, 1):
        for sz in (-1, 1):
            x, z = sx * CX, (CZ1 if sz > 0 else CZ0)
            poly = [(x - sx * 0.2, z - sz * 0.03), (x - sx * 0.2, z + sz * 0.03), (x - sx * 0.02, z + sz * 0.03), (x + sx * 0.03, z - sz * 0.02),
                    (x + sx * 0.03, z - sz * 0.2), (x - sx * 0.03, z - sz * 0.2), (x - sx * 0.03, z - sz * 0.03)]
            q = plan(p)
            q.plate(poly, PL, CY + 0.02, "graphite", 0.012, lv=1)
            for v0, v1, c in ((PL, PL + 0.28, "graphite_dark"), (1.06, 1.16, "safety"), (CY - 0.14, CY + 0.03, "safety")):
                big = [(px + sx * 0.012 * (1 if (px - x) * sx >= 0 else -1), pz + sz * 0.012 * (1 if (pz - z) * sz >= 0 else -1)) for px, pz in poly]
                q.plate(big, v0, v1, c, 0.01, lv=1)
            c = Vector((x + sx * 0.0, 0, z + sz * 0.0))
            n = Vector((sx, 0, sz)).normalized()
            g = Pen(p, axis_frame(c + n * 0.022, n))
            g.box((0, 1.6, 0.0), (0.05, 0.62, 0.012), "glow_cyan", bevel=0, lv=0)
    return p


def niche(r, body):
    """Drill derrick in the left niche: guides, sheave, winch, telescopic probe, sample carousel, analyser wall."""
    n0, n1, ceil, nx = NICHE
    px, pz = PROBE
    b = Pen(body, None, True)
    # back wall of the niche: lining, pipes, analyser screen
    w = side(body, nx, True)
    w.span((n0, n1), (PL, 0.5), (-0.03, 0.0), "graphite", 0, lv=1)
    w.span((n0, n1), (0.5, ceil), (-0.03, 0.0), "lining", 0, lv=1)
    w.span((n0, n1), (1.1, 1.16), (-0.04, 0.0), "safety", 0, lv=1)
    w.span((-1.17, -0.88), (1.25, 1.62), (-0.05, -0.01), "graphite", 0.01, lv=0)
    w.span((-1.14, -0.91), (1.28, 1.59), (-0.06, -0.045), "screen", 0, lv=0)
    for k, c in enumerate(("glow_cyan", "glow_amber", "glow_violet", "glow_mint")):
        w.span((-1.11 + k * 0.05, -1.08 + k * 0.05), (1.32, 1.36 + 0.06 * (k + 1)), (-0.065, -0.055), c, 0, lv=0)
    for k, c in enumerate(("sky", "safety", "hull_shade")):
        u = n0 + 0.12 + k * 0.08
        w.hose([(u, PL, -0.07), (u, 1.7, -0.07), (u + 0.3, ceil - 0.05, -0.07)], 0.022, c, 0.1, 8, lv=0)
    b.span((nx - 0.02, -CX + SKIN), (ceil - 0.02, ceil), (n0, n1), "lining_shade", 0, lv=1)
    # side walls: lining, sample shelves on the back one, control panel and first aid box on the front one
    for z, s in ((n0, 1), (n1, -1)):
        b.span((-CX + 0.06, nx), (PL, 0.5), sorted((z, z + s * 0.02)), "graphite", 0, lv=1)
        b.span((-CX + 0.06, nx), (0.5, ceil - 0.02), sorted((z, z + s * 0.015)), "lining", 0, lv=1)
        b.span((-CX + 0.06, nx), (1.1, 1.16), sorted((z, z + s * 0.025)), "safety", 0, lv=0)
    for y in (0.78, 1.28):
        b.box((-0.68, y, n0 + 0.12), (0.7, 0.03, 0.22), "safety", bevel=0.005, lv=0)
        b.box((-0.68, y - 0.04, n0 + 0.03), (0.7, 0.05, 0.04), "graphite", bevel=0, lv=0)
        for k, c in enumerate(("sky", "hull", "leaf", "hazard", "violet")):
            b.box((-0.95 + k * 0.135, y + 0.075, n0 + 0.12), (0.1, 0.12, 0.17), c, bevel=0.01, lv=0)
            b.box((-0.95 + k * 0.135, y + 0.075, n0 + 0.208), (0.05, 0.03, 0.008), "graphite_dark", bevel=0, lv=0)
    for k in range(4):
        b.tube((-0.88 + k * 0.12, 1.65, n0 + 0.1), (-0.88 + k * 0.12, 1.92, n0 + 0.1), 0.035, ("glass", "glass", "graphite", "glass")[k], 8, lv=0)
        b.tube((-0.88 + k * 0.12, 1.68, n0 + 0.1), (-0.88 + k * 0.12, 1.78 + 0.03 * k, n0 + 0.1), 0.037, ("glow_cyan", "safety", "glow_violet", "glow_amber")[k], 8, lv=0)
    b.box((-0.7, 1.62, n0 + 0.1), (0.6, 0.03, 0.18), "graphite", bevel=0, lv=0)
    g = Pen(body, bone_frame((0, 0, n1), (-1, 0, 0), Y, (0, 0, -1)), True)
    g.span((0.62, 1.18), (1.38, 1.92), (0.0, 0.05), "graphite", 0.01, lv=0)
    g.span((0.66, 1.14), (1.6, 1.88), (0.05, 0.06), "screen", 0, lv=0)
    screen_bars(g, 0.7, 1.63, 0.06, 6, ("glow_cyan", "glow_amber"), 0.04, 0.025, 0.2)
    for k in range(4):
        g.lathe((0.72 + k * 0.12, 1.47, 0.05), Z, [(0.03, 0), (0.03, 0.02), (0, 0.025)], ("glow_green", "glow_amber", "red", "safety")[k], 10, lv=0)
    P.gauge(body, tuple(g.at((0.9, 1.05, 0.03))), 0.07, (0, 0, -1))
    g.box((1.05, 0.75, 0.05), (0.26, 0.26, 0.1), "hull", bevel=0.015, lv=0)
    g.box((1.05, 0.75, 0.102), (0.14, 0.04, 0.008), "leaf", bevel=0, lv=0)
    g.box((1.05, 0.75, 0.102), (0.04, 0.14, 0.008), "leaf", bevel=0, lv=0)
    b.box((-0.85, ceil - 0.03, (n0 + n1) / 2), (0.5, 0.02, 1.1), "glow_warm", bevel=0, lv=0)
    # derrick: two guides, head with the sheave, winch on the back wall
    for s in (-1, 1):
        z = pz + s * 0.27
        b.box((px, (PL + ceil) / 2, z), (0.08, ceil - PL, 0.06), "graphite", bevel=0.01, lv=1)
        b.box((px - 0.045, (PL + ceil) / 2, z), (0.012, ceil - PL - 0.1, 0.03), "safety", bevel=0, lv=0)
        b.box((px, PL + 0.06, z), (0.16, 0.12, 0.12), "graphite_dark", bevel=0.01, lv=0)
        if s < 0:
            for v in (0.6, 1.0, 1.4):
                b.box((px + 0.12, v, z), (0.2, 0.04, 0.04), "graphite", bevel=0, lv=0)
    b.box((px, ceil - 0.045, pz), (0.24, 0.09, 0.66), "safety", bevel=0.02, lv=1)
    for s in (-1, 1):                                                                      # sheave between two cheeks
        b.box((px, 1.93, pz + s * 0.07), (0.2, 0.16, 0.02), "graphite", bevel=0, lv=0)
    b.tube((px, 1.92, pz - 0.05), (px, 1.92, pz + 0.05), 0.065, "hull", 16, lv=0)
    b.ring((px, 1.92, pz), Z, 0.04, 0.07, -0.055, 0.055, "graphite", 16, lv=0)
    b.hose([(px + 0.065, 1.92, pz), (px + 0.065, 1.83, pz), (px, 1.81, pz)], 0.008, "hose", 0.03, 5, lv=0)
    wx = nx - 0.12
    b.box((wx + 0.06, 1.45, pz), (0.09, 0.3, 0.42), "graphite", bevel=0.01, lv=0)
    wx -= 0.05
    b.tube((wx - 0.08, 1.45, pz - 0.21), (wx - 0.08, 1.45, pz + 0.21), 0.025, "chrome", 8, lv=0)
    for s in (-1, 1):                                                                      # bearing cheeks hold the axle
        b.span((wx - 0.13, wx + 0.075), (1.39, 1.51), sorted((pz + s * 0.19, pz + s * 0.21)), "graphite", 0.005, lv=0)
    drum = moving(r, "Sondenwinde", (wx - 0.08, 1.45, pz), body, "Spin", Z, 160, "work", "winch pays the probe cable out while the probe lowers")
    q = Pen(drum, None, True)
    q.tube((wx - 0.08, 1.45, pz - 0.17), (wx - 0.08, 1.45, pz + 0.17), 0.07, "iron", 14, lv=1)
    for s in (-1, 1):
        q.ring((wx - 0.08, 1.45, pz + s * 0.15), Z, 0.06, 0.13, -0.018, 0.018, "safety", 18, lv=1)
    for k in range(6):
        q.ring((wx - 0.08, 1.45, pz - 0.11 + k * 0.044), Z, 0.068, 0.085, -0.02, 0.02, "hose", 12, 0, lv=0)
    for k in range(3):
        a = math.radians(k * 120)
        q.box((wx - 0.08 + 0.1 * math.cos(a), 1.45 + 0.1 * math.sin(a), pz + 0.17), (0.05, 0.05, 0.02), "graphite", rot=(0, 0, k * 120), bevel=0, lv=0)
    b.hose([(wx - 0.08, 1.58, pz), (px - 0.065, 1.95, pz)], 0.008, "hose", 0.01, 5, lv=0)
    # telescopic probe: outer tube, inner tube, drill head
    s0 = moving(r, "Sonde0", (px, 1.78, pz), body, "Slide", Y, -0.75, "work", "outer probe tube runs down through the plinth while the station surveys")
    q = Pen(s0, None, True)
    q.tube((px, 0.58, pz), (px, 1.78, pz), 0.085, "hull", 18, lv=1)
    for v, c in ((0.58, "safety"), (1.0, "graphite"), (1.38, "graphite"), (1.66, "safety")):
        q.ring((px, v, pz), Y, 0.08, 0.105, 0.0, 0.08, c, 18, lv=0)
    for s in (-1, 1):
        q.box((px, 1.72, pz + s * 0.19), (0.07, 0.07, 0.1), "graphite", bevel=0, lv=0)      # guide shoes
    q.lathe((px, 1.78, pz), Y, [(0.085, 0), (0.05, 0.025), (0.02, 0.03), (0, 0.03)], "graphite", 14, lv=0)
    s1 = moving(r, "Sonde1", (px, 1.62, pz), s0, "Slide", Y, -0.75, "work", "inner probe tube telescopes out of the outer one", bright=True)
    q = Pen(s1, None, True)
    q.tube((px, 0.49, pz), (px, 1.62, pz), 0.062, "chrome", 16, lv=1)
    q.ring((px, 0.5, pz), Y, 0.058, 0.075, 0.0, 0.05, "hazard", 16, lv=0)
    for k in range(4):
        q.ring((px, 0.62 + k * 0.25, pz), Y, 0.06, 0.068, 0.0, 0.025, "iron", 14, 0, lv=0)
    head = moving(r, "Sondenkopf", (px, 0.49, pz), s1, "Spin", Y, 360, "work", "drill bit at the tip of the probe")
    q = Pen(head, None, True)
    q.lathe((px, 0.49, pz), (0, -1, 0), [(0.065, 0), (0.07, 0.04), (0.05, 0.1), (0.02, 0.14), (0, 0.15)], "tooth", 14, lv=1)
    for k in range(4):
        g = q.sub(Matrix.Translation((px, 0.43, pz)) @ Matrix.Rotation(math.radians(k * 90), 4, 'Y'))
        g.box((0.045, 0, 0), (0.04, 0.09, 0.016), "safety", rot=(0, 0, -20), bevel=0, lv=0)
    # sample carousel beside the probe
    cx, cz = CAROUSEL
    b.lathe((cx, PL, cz), Y, [(0.22, 0), (0.22, 0.05), (0.14, 0.12), (0.08, 0.14), (0, 0.14)], "graphite", 18, lv=1)
    car = moving(r, "Probenkarussell", (cx, PL + 0.14, cz), body, "Spin", Y, 30, "work", "core sample carousel steps on while samples come up")
    q = Pen(car, None, True)
    for y, rad, c in ((PL + 0.16, 0.235, "safety"), (PL + 0.62, 0.225, "hull")):
        plan(car, y, True).plate([(cx + rad * math.cos(math.radians(a)), cz + rad * math.sin(math.radians(a))) for a in range(0, 360, 45)], 0, 0.04, c, 0.008, lv=1)
    q.tube((cx, PL + 0.14, cz), (cx, PL + 0.86, cz), 0.035, "chrome", 10, lv=1)
    q.lathe((cx, PL + 0.86, cz), Y, [(0.09, 0), (0.09, 0.04), (0.05, 0.07), (0, 0.075)], "petrol", 14, lv=0)
    q.ring((cx, PL + 0.88, cz), Y, 0.085, 0.095, 0, 0.02, "glow_cyan", 14, 0, lv=0)
    ores = ("glow_cyan", "safety", "glow_violet", "tooth", "glow_amber", "hull_dark", "glow_mint", "red")
    for k in range(8):
        a = math.radians(22.5 + k * 45)
        x, z = cx + 0.19 * math.cos(a), cz + 0.19 * math.sin(a)
        q.tube((x, PL + 0.2, z), (x, PL + 0.6, z), 0.035, "glass" if k % 2 else "graphite", 8, lv=0)
        q.tube((x, PL + 0.24, z), (x, PL + 0.24 + 0.08 + 0.04 * (k % 3), z), 0.038, ores[k], 8, lv=0)
        q.tube((x, PL + 0.6, z), (x, PL + 0.63, z), 0.04, "safety", 8, lv=0)


def hatch(r, body):
    """Maintenance hatch on the right side, hinge at its back edge; opens outwards (door)."""
    h0, h1, v0, v1 = -0.95, -0.35, 0.62, 1.95
    part = moving(r, "Klappe", (CX + 0.01, (v0 + v1) / 2, h0), body, "Turn", Y, 95, "door", "maintenance hatch swings open when somebody comes near")
    s = Pen(part, bone_frame((CX, 0, 0), Z, Y, X))
    s.span((h0 + 0.005, h1 - 0.005), (v0, v1), (-0.04, -0.005), "hull", 0.01, lv=2)
    s.span((h0 + 0.06, h1 - 0.06), (v0 + 0.08, v0 + 0.5), (-0.006, 0.006), "petrol", 0.004, lv=0)
    s.louvre((h0 + 0.08, h1 - 0.08), (v0 + 0.62, v0 + 0.98), (-0.01, 0.012), 5)
    s.span((h0 + 0.06, h1 - 0.06), (v1 - 0.2, v1 - 0.08), (-0.006, 0.006), "safety", 0.004, lv=0)
    s.span((h1 - 0.1, h1 - 0.06), (1.12, 1.42), (-0.004, 0.03), "chrome", 0.005, lv=0)
    s.span((h0 + 0.1, h1 - 0.14), (v0 + 0.22, v0 + 0.26), (0.004, 0.012), "glow_cyan", 0, lv=0)
    for v in (v0 + 0.15, v1 - 0.15):
        s.tube((h0 + 0.01, v - 0.06, 0.005), (h0 + 0.01, v + 0.06, 0.005), 0.018, "graphite", 8, lv=0)
    s.plate([(h0 + 0.2, v0 + 0.3), (h0 + 0.32, v0 + 0.3), (h0 + 0.26, v0 + 0.42)], 0.004, 0.012, "hazard", 0, lv=0)


# ------------------------------------------------------------------ roof
def roof(r, body):
    p = r.part("Dach", parent=None)
    b, top = Pen(p), plan(p)
    # slab with the canopy over the console, rim band
    slab = cut_rect(-CX - 0.03, CX + 0.03, CZ0 - 0.03, CZ1 + 0.03, 0.18)
    top.plate(slab, CY, CY + 0.08, "hull", 0.02, lv=2)
    top.plate(cut_rect(-CX - 0.045, CX + 0.045, CZ0 - 0.045, CZ1 + 0.045, 0.19), CY - 0.07, CY + 0.005, "safety", 0.015, lv=1)
    canopy = [(-0.82, CZ1), (0.82, CZ1), (0.82, 1.18), (0.62, 1.32), (-0.62, 1.32), (-0.82, 1.18)]
    top.plate(canopy, CY + 0.01, CY + 0.08, "hull", 0.015, lv=1)
    b.box((0, CY + 0.0, 1.0), (1.3, 0.03, 0.42), "graphite_dark", bevel=0, lv=1)
    b.box((0, CY - 0.018, 1.0), (1.1, 0.012, 0.3), "glow_warm", bevel=0, lv=0)
    top.span((-0.6, 0.6), (1.27, 1.3), (CY + 0.02, CY + 0.07), "glow_cyan", 0, lv=0)
    # camera under the canopy corner, looking at the console
    b.box((0.66, CY - 0.02, 1.2), (0.06, 0.06, 0.06), "graphite", bevel=0, lv=0)
    cam = moving(r, "Kamera", (0.66, CY - 0.05, 1.2), p, "Turn", Y, 35, "reach", "camera pans over the place in front of the console")
    q = Pen(cam)
    q.tube((0.66, CY - 0.05, 1.2), (0.66, CY - 0.1, 1.2), 0.02, "chrome", 6, lv=0)
    q.box((0.66, CY - 0.14, 1.22), (0.08, 0.08, 0.18), "hull", rot=(12, 0, 0), bevel=0.01, lv=0)
    q.box((0.66, CY - 0.12, 1.27), (0.1, 0.012, 0.16), "safety", rot=(12, 0, 0), bevel=0, lv=0)
    q.tube((0.66, CY - 0.155, 1.3), (0.66, CY - 0.165, 1.33), 0.028, "graphite_dark", 10, lv=0)
    q.lathe((0.66, CY - 0.165, 1.33), (0, -0.2, 1), [(0.02, 0), (0, 0.004)], "glow_red", 8, lv=0)
    # deck: rim, grating, hatch
    deck = CY + 0.08
    top.plate(cut_rect(-CX + 0.06, CX - 0.06, CZ0 + 0.06, CZ1 - 0.06, 0.14), deck, deck + 0.02, "roofing", 0, lv=1)
    for sx in (-1, 1):
        top.span(sorted((sx * (CX - 0.02), sx * (CX - 0.1))), (CZ0 + 0.1, CZ1 - 0.1), (deck, deck + 0.07), "graphite", 0.01, lv=1)
    for sz in (CZ0, CZ1):
        top.span((-CX + 0.1, CX - 0.1), sorted((sz - (0.02 if sz > 0 else -0.02), sz - (0.1 if sz > 0 else -0.1))), (deck, deck + 0.07), "graphite", 0.01, lv=1)
    if r.lod == 0:
        for k in range(5):
            x = -0.4 + k * 0.2
            b.box((x, deck + 0.027, 0.32), (0.14, 0.012, 0.5), "graphite", bevel=0, lv=0)
    # mast foot
    mx, mz = MAST
    b.lathe((mx, deck, mz), Y, [(0.44, 0), (0.44, 0.12), (0.4, 0.17), (0.33, 0.2), (0.33, MAST_Y - deck), (0, MAST_Y - deck)], "hull", 32, lv=2)
    b.ring((mx, deck + 0.06, mz), Y, 0.44, 0.46, 0, 0.06, "safety", 32, lv=1)
    b.screws((mx, deck + 0.17, mz), Y, 0.37, 10, 0.018)
    for k in range(4):
        a = math.radians(45 + k * 90)
        b.box((mx + 0.47 * math.cos(a), deck + 0.07, mz + 0.47 * math.sin(a)), (0.16, 0.14, 0.08), "graphite", rot=(0, -45 - k * 90, 0), bevel=0.01, lv=0)
    for x, c, end in ((0.98, "sky", (0.42, -0.8)), (1.08, "safety", (0.48, -0.68))):
        b.hose([(x, CY + 0.03, CZ0 - 0.03), (x, deck + 0.05, -1.32), (x, deck + 0.05, -1.22), (end[0], deck + 0.05, end[1])], 0.026, c, 0.1, 8, lv=0)
        b.box((end[0], deck + 0.05, end[1]), (0.09, 0.09, 0.09), "graphite", bevel=0, lv=0)
    # lamp bracket at the front right corner
    lx, ly, lz = 1.35, 2.55, 0.9
    top.plate([(1.0, 0.55), (CX + 0.04, 0.55), (lx + 0.17, lz - 0.1), (lx + 0.12, lz + 0.14), (lx - 0.1, lz + 0.14), (1.0, 0.75)], deck - 0.02, deck + 0.02, "graphite", 0.01, lv=1)
    status_lamp(r, p, (lx, ly, lz), None, cage=True)
    roof_units(r, p, deck)
    return p


def roof_units(r, p, deck):
    b = Pen(p)
    # ---- radar bar on the front left
    x, z = -0.82, 0.2
    plan(p, deck).plate(cut_rect(x - 0.24, x + 0.24, z - 0.24, z + 0.24, 0.08), 0.0, 0.06, "graphite", 0.01, lv=1)
    b.lathe((x, deck + 0.06, z), Y, [(0.16, 0), (0.12, 0.08), (0.08, 0.1), (0.07, 0.4), (0, 0.4)], "hull", 18, lv=1)
    for y in (0.16, 0.3):
        b.ring((x, deck + y, z), Y, 0.07, 0.09, 0, 0.04, "graphite", 14, lv=0)
    part = moving(r, "Radar", (x, deck + 0.46, z), p, "Spin", Y, 60, "always", "search radar")
    q = Pen(part)
    q.tube((x, deck + 0.45, z), (x, deck + 0.53, z), 0.07, "safety", 14, lv=1)
    m = q.sub(Matrix.Translation((x, deck + 0.6, z)))
    m.plate([(-0.44, -0.06), (0.44, -0.06), (0.48, 0.0), (0.44, 0.06), (-0.44, 0.06), (-0.48, 0.0)], -0.04, 0.05, "hull", 0.01, lv=1)
    m.box((0, 0, 0.055), (0.8, 0.07, 0.016), "graphite_dark", bevel=0, lv=0)
    m.box((0, 0, 0.066), (0.66, 0.022, 0.008), "glow_cyan", bevel=0, lv=0)
    m.box((0, 0, -0.07), (0.24, 0.09, 0.09), "safety", bevel=0.01, lv=0)
    # ---- small satellite dish on the front right
    x, z = 0.72, 0.18
    plan(p, deck).plate(cut_rect(x - 0.2, x + 0.2, z - 0.2, z + 0.2, 0.07), 0.0, 0.05, "graphite", 0.01, lv=1)
    b.tube((x, deck + 0.05, z), (x, deck + 0.2, z), 0.05, "hull_dark", 12, lv=1)
    fork = moving(r, "Satschuessel", (x, deck + 0.2, z), p, "Turn", Y, 50, "reach", "small dish looks to and fro while the station surveys")
    q = Pen(fork)
    q.tube((x, deck + 0.19, z), (x, deck + 0.24, z), 0.1, "safety", 16, lv=1)
    for s in (-1, 1):
        q.box((x + s * 0.12, deck + 0.32, z), (0.03, 0.18, 0.08), "graphite", bevel=0, lv=0)
    d = Vector((0, math.sin(math.radians(30)), math.cos(math.radians(30))))
    g = Pen(fork, axis_frame(Vector((x, deck + 0.38, z)) + d * 0.02, d))
    g.lathe((0, 0, 0), Z, [(0, -0.03), (0.08, -0.025), (0.2, 0.02), (0.25, 0.07), (0.26, 0.08), (0.25, 0.085), (0.2, 0.035), (0.08, 0.0), (0, -0.005)], "hull", 24, lv=1)
    g.ring((0, 0, 0), Z, 0.245, 0.27, 0.065, 0.09, "safety", 24, 0.003, lv=0)
    g.tube((0, 0, 0.0), (0, 0, 0.17), 0.01, "chrome", 6, lv=0)
    g.lathe((0, 0, 0.17), Z, [(0, 0), (0.025, 0.005), (0.025, 0.04), (0, 0.05)], "glow_cyan", 8, lv=0)
    g.tube((-0.13, 0, -0.01), (0.13, 0, -0.01), 0.016, "iron", 6, lv=0)
    # ---- weather station on the back right: pole, vane, cups
    x, z = 0.62, -1.2
    b.lathe((x, deck, z), Y, [(0.12, 0), (0.12, 0.05), (0.06, 0.08), (0, 0.08)], "graphite", 14, lv=1)
    b.tube((x, deck + 0.05, z), (x, 3.28, z), 0.03, "chrome", 10, lv=1)
    for y in (2.75, 3.18):
        b.ring((x, y, z), Y, 0.028, 0.045, 0, 0.04, "safety", 10, lv=0)
    b.box((x, 2.62, z + 0.06), (0.12, 0.16, 0.08), "hull", bevel=0.015, lv=0)          # logger box
    b.box((x, 2.66, z + 0.103), (0.07, 0.03, 0.008), "glow_green", bevel=0, lv=0)
    vane = moving(r, "Windfahne", (x, 2.96, z), p, "Turn", Y, 40, "reach", "wind vane swings with the gusts")
    q = Pen(vane)
    q.tube((x, 2.93, z), (x, 3.0, z), 0.035, "graphite", 10, lv=1)
    q.tube((x - 0.2, 2.965, z), (x + 0.3, 2.965, z), 0.012, "chrome", 6, lv=0)
    Pen(vane, bone_frame((x, 2.965, z), X, Y, Z)).plate([(0.12, -0.02), (0.3, -0.11), (0.33, -0.11), (0.33, 0.11), (0.3, 0.11), (0.12, 0.02)], -0.006, 0.006, "safety", 0, lv=0)
    Pen(vane, bone_frame((x, 2.965, z), X, Y, Z)).plate([(-0.26, 0), (-0.18, -0.05), (-0.18, 0.05)], -0.01, 0.01, "hull", 0, lv=0)
    cups = moving(r, "Windmesser", (x, 3.28, z), p, "Spin", Y, 240, "always", "cup anemometer")
    q = Pen(cups)
    q.lathe((x, 3.27, z), Y, [(0.045, 0), (0.045, 0.06), (0.025, 0.08), (0, 0.085)], "hull", 12, lv=1)
    for k in range(3):
        a = math.radians(k * 120)
        c, s = math.cos(a), math.sin(a)
        q.tube((x + 0.03 * c, 3.31, z + 0.03 * s), (x + 0.2 * c, 3.31, z + 0.2 * s), 0.01, "chrome", 6, lv=0)
        cup = Vector((x + 0.22 * c, 3.31, z + 0.22 * s))
        tangent = Vector((-s, 0, c))
        q.lathe(tuple(cup - tangent * 0.03), tuple(tangent), [(0, -0.02), (0.045, 0.0), (0.06, 0.04), (0.055, 0.045), (0.04, 0.01), (0, 0.0)], "safety", 12, lv=0)
    # ---- railing along the sides and the back (gap for the ladder), whip aerials that sway in the wind
    e = 1.2
    runs = (((e, 0.6), (e, -1.4), (-0.66, -1.4)), ((-1.16, -1.4), (-e, -1.4), (-e, 0.6)))
    for run in runs:
        pts = [Vector((u, deck, v)) for u, v in run]
        for a, c in zip(pts, pts[1:]):
            for hgt, rad in ((0.44, 0.024), (0.24, 0.017)):
                b.tube(tuple(a + Vector((0, hgt, 0))), tuple(c + Vector((0, hgt, 0))), rad, "safety", 8, lv=1 if hgt > 0.3 else 0)
            n = max(1, int(round((c - a).length / 0.62)))
            for k in range(n + 1):
                q0 = a + (c - a) * k / n
                b.tube(tuple(q0), tuple(q0 + Vector((0, 0.45, 0))), 0.02, "graphite", 6, lv=1 if k in (0, n) else 0)
                b.box(tuple(q0 + Vector((0, 0.015, 0))), (0.07, 0.03, 0.07), "graphite_dark", bevel=0, lv=0)
        for q0 in (pts[0], pts[-1]):
            ball(b, tuple(q0 + Vector((0, 0.45, 0))), 0.03, "safety", 10, lv=0)
    for i, (x, z) in enumerate(((1.12, -1.32), (-1.12, 0.52))):
        b.lathe((x, deck, z), Y, [(0.06, 0), (0.06, 0.05), (0.035, 0.08), (0, 0.08)], "graphite", 10, lv=0)
        whip = moving(r, f"Peitschenantenne{i}", (x, deck + 0.08, z), p, "Sway", X if i else Z, 4, "always", "whip aerial sways in the wind")
        q = Pen(whip)
        q.tube((x, deck + 0.08, z), (x, deck + 0.2, z), 0.022, "safety", 8, lv=0)
        q.tube((x, deck + 0.2, z), (x, deck + 1.05 + 0.2 * i, z), 0.008, "chrome", 5, lv=0)
        ball(q, (x, deck + 1.06 + 0.2 * i, z), 0.018, "glow_red" if i else "glow_cyan", 8, lv=0)
    # ---- direction finder loop on the back left
    x, z = -0.95, -0.95
    b.lathe((x, deck, z), Y, [(0.14, 0), (0.14, 0.06), (0.1, 0.1), (0.05, 0.12), (0, 0.12)], "graphite", 16, lv=1)
    b.ring((x, deck + 0.04, z), Y, 0.14, 0.155, 0, 0.03, "safety", 16, lv=0)
    loop = moving(r, "Peilantenne", (x, deck + 0.12, z), p, "Spin", Y, 45, "work", "direction finder loop turns while the station searches for deposits")
    q = Pen(loop)
    q.tube((x, deck + 0.12, z), (x, deck + 0.42, z), 0.025, "hull_dark", 10, lv=1)
    torus(q, (x, deck + 0.62, z), X, 0.19, 0.022, "safety", 32, 8, lv=1)
    torus(q, (x, deck + 0.62, z), Z, 0.13, 0.014, "glow_violet", 24, 6, lv=0)
    q.lathe((x, deck + 0.42, z), Y, [(0.05, 0), (0.05, 0.03), (0.03, 0.04), (0, 0.04)], "graphite", 10, lv=0)
    ball(q, (x, deck + 0.83, z), 0.025, "glow_cyan", 10, lv=0)


# ------------------------------------------------------------------ mast and dish
def mast(r, roof_part):
    mx, mz = MAST
    rot = moving(r, "Mastkranz", (mx, MAST_Y, mz), roof_part, "Spin", Y, 12, "power", "the whole sensor mast turns slowly while the station has power")
    q = Pen(rot)
    top_col = 4.04
    # turning collar with its gear rim
    plan(rot, MAST_Y).plate([(mx + u, mz + v) for u, v in gear_outline(0.3, 0.355, 28)], 0.0, 0.08, "safety", 0.006, lv=1)
    q.lathe((mx, MAST_Y + 0.08, mz), Y, [(0.29, 0), (0.29, 0.04), (0.22, 0.1), (0.17, 0.12), (0, 0.12)], "graphite", 28, lv=1)
    q.screws((mx, MAST_Y + 0.08, mz), Y, 0.25, 12, 0.014)
    # column with sleeves, cable sheaths and lights
    q.tube((mx, MAST_Y + 0.005, mz), (mx, top_col, mz), 0.15, "graphite", 24, lv=2)
    for y0, y1, rad, c in ((2.9, 3.05, 0.17, "safety"), (3.3, 3.75, 0.165, "hull"), (3.86, 3.94, 0.17, "safety")):
        q.ring((mx, y0, mz), Y, 0.149, rad, 0.0, y1 - y0, c, 24, lv=1)
    for k in range(3):
        a = math.radians(60 + k * 120)
        c, s = math.cos(a), math.sin(a)
        q.hose([(mx + 0.17 * c, 2.75, mz + 0.17 * s), (mx + 0.17 * c, 3.98, mz + 0.17 * s)], 0.018, ("hose", "safety", "sky")[k], 0.05, 6, lv=0)
        for y in (2.85, 3.2, 3.8):
            q.box((mx + 0.168 * c, y, mz + 0.168 * s), (0.05, 0.03, 0.05), "graphite_dark", rot=(0, -60 - k * 120, 0), bevel=0, lv=0)
    for k in range(4):
        a = math.radians(k * 90 + 45)
        q.box((mx + 0.15 * math.cos(a), 3.52, mz + 0.15 * math.sin(a)), (0.03, 0.3, 0.03), "glow_cyan", rot=(0, -k * 90 - 45, 0), bevel=0, lv=0)
    # climbing rungs on the back of the column
    for k in range(10):
        y = 2.85 + k * 0.11
        q.hose([(mx - 0.08, y, mz - 0.15), (mx - 0.08, y, mz - 0.22), (mx + 0.08, y, mz - 0.22), (mx + 0.08, y, mz - 0.15)], 0.011, "chrome", 0.02, 5, lv=0)
    # lidar arm
    q.box((mx + 0.3, 3.4, mz), (0.32, 0.08, 0.12), "hull", bevel=0.02, lv=1)
    q.box((mx + 0.3, 3.35, mz), (0.24, 0.03, 0.08), "safety", bevel=0, lv=0)
    q.lathe((mx + 0.48, 3.44, mz), Y, [(0.08, 0), (0.08, 0.03), (0.06, 0.05), (0, 0.05)], "graphite", 14, lv=0)
    lidar = moving(r, "Laserkopf", (mx + 0.48, 3.49, mz), rot, "Spin", Y, 120, "always", "lidar drum scans the surroundings")
    g = Pen(lidar)
    g.lathe((mx + 0.48, 3.49, mz), Y, [(0.075, 0), (0.08, 0.02), (0.08, 0.15), (0.06, 0.18), (0, 0.185)], "hull_dark", 16, lv=1)
    g.band((mx + 0.48, 3.49, mz), Y, 0.08, 0.086, 0.06, 0.11, "graphite_dark", 16, lv=0)
    g.sub(Matrix.Translation((mx + 0.48, 3.575, mz))).box((0, 0, 0.083), (0.07, 0.035, 0.012), "glow_red", bevel=0, lv=0)
    g.sub(Matrix.Translation((mx + 0.48, 3.575, mz))).box((0, 0, -0.083), (0.05, 0.02, 0.012), "glow_cyan", bevel=0, lv=0)
    g.ring((mx + 0.48, 3.66, mz), Y, 0.04, 0.065, 0, 0.02, "safety", 14, lv=0)
    # head with the elevation axle
    hy = ELEV_Y
    f = side(rot, mx)
    head = [(mz - 0.26, top_col - 0.04), (mz + 0.2, top_col - 0.04), (mz + 0.26, top_col + 0.04), (mz + 0.26, hy + 0.06), (mz + 0.14, hy + 0.17),
            (mz - 0.14, hy + 0.17), (mz - 0.26, hy + 0.06)]
    f.plate(head, -0.2, 0.2, "hull", 0.03, lv=2)
    f.plate([(u, v) for u, v in head], -0.215, -0.19, "safety", 0.01, lv=1)
    f.plate([(u, v) for u, v in head], 0.19, 0.215, "safety", 0.01, lv=1)
    q.box((mx, top_col + 0.12, mz + 0.262), (0.24, 0.12, 0.02), "graphite_dark", bevel=0, lv=0)
    q.box((mx, top_col + 0.12, mz + 0.273), (0.18, 0.04, 0.008), "glow_cyan", bevel=0, lv=0)
    for s in (-1, 1):
        q.tube((mx + s * 0.2, hy, mz), (mx + s * 0.34, hy, mz), 0.09, "graphite", 18, lv=1)
        q.cap((mx + s * 0.34, hy, mz), (s, 0, 0), 0.07, "safety", 0.02, 14, 5, 0)
    return rot


def dish(r, rot):
    mx, mz = MAST
    pv = Vector((mx, ELEV_Y, mz))
    part = moving(r, "Schuessel", tuple(pv), rot, "Turn", X, 12, "reach", "dish nods over its elevation axle while the station surveys")
    d = Vector((0, math.sin(math.radians(TILT)), math.cos(math.radians(TILT))))
    c0 = pv + d * 0.4
    F = axis_frame(c0, d)
    g = Pen(part, F)
    f, rad = 0.56, 1.0

    def depth(x):
        return x * x / (4 * f)
    rs = (0.08, 0.25, 0.45, 0.62, 0.78, 0.9, rad)
    g.lathe((0, 0, 0), Z, [(0, -0.05)] + [(x, depth(x) - 0.05) for x in rs] + [(rad + 0.005, depth(rad) - 0.02)], "hull_shade", 64, lv=2)
    g.lathe((0, 0, 0), Z, [(rad + 0.005, depth(rad) - 0.015)] + [(x, depth(x)) for x in reversed(rs)] + [(0, 0.0)], "hull", 64, lv=2)
    torus(g, (0, 0, depth(rad) - 0.012), Z, rad + 0.01, 0.032, "safety", 64, 8, lv=1)
    for x in (0.45, 0.78):                                                # panel seams on the front
        torus(g, (0, 0, depth(x) + 0.002), Z, x, 0.006, "hull_dark", 40, 4, lv=0)
    for k in range(12):                                                   # radial seams and ribs on the back
        a = 2 * math.pi * k / 12
        c, s = math.cos(a), math.sin(a)
        g.hose([(c * x, s * x, depth(x) + 0.004) for x in (0.12, 0.45, 0.78, 0.97)], 0.005, "hull_dark", 0.05, 4, lv=0)
        pts = [(c * x, s * x, depth(x) - 0.06) for x in (0.2, 0.5, 0.8, 0.98)]
        g.hose(pts, 0.016, "graphite", 0.1, 6, lv=0)
    torus(g, (0, 0, depth(0.6) - 0.07), Z, 0.6, 0.02, "graphite", 32, 6, lv=0)
    # hub behind the dish, arms to the axle
    g.lathe((0, 0, -0.05), Z, [(0.2, 0.0), (0.24, -0.05), (0.24, -0.16), (0.16, -0.22), (0, -0.22)], "graphite", 24, lv=1)
    g.ring((0, 0, -0.05), Z, 0.2, 0.25, -0.1, -0.05, "safety", 24, lv=0)
    for s in (-1, 1):
        a = pv + Vector((s * 0.32, 0, 0))
        b = F @ Vector((s * 0.2, 0, -0.12))
        Pen(part).tube(tuple(a), tuple(b), 0.045, "safety", 12, lv=1)
        Pen(part).cap(tuple(a + Vector((s * 0.04, 0, 0))), (s, 0, 0), 0.05, "graphite", 0.012, 12, 4, 0)
    # counterweights behind the axle, outside the head
    for s in (-1, 1):
        cw = pv + Vector((s * 0.43, -0.1, -0.24))
        Pen(part).tube(tuple(pv + Vector((s * 0.43, 0, 0))), tuple(cw), 0.03, "graphite", 8, lv=0)
        Pen(part).box(tuple(cw), (0.1, 0.24, 0.2), "graphite", rot=(-TILT, 0, 0), bevel=0.02, lv=1)
        Pen(part).box(tuple(cw + Vector((s * 0.052, 0, 0))), (0.01, 0.16, 0.12), "hazard", rot=(-TILT, 0, 0), bevel=0, lv=0)
    # feed: three struts, horn with its glow, sub reflector
    fz = f + 0.02
    for k in range(3):
        a = math.radians(90 + k * 120)
        g.tube((0.94 * math.cos(a), 0.94 * math.sin(a), depth(0.94) + 0.01), (0.09 * math.cos(a), 0.09 * math.sin(a), fz - 0.06), 0.017, "chrome", 8, lv=1)
    g.lathe((0, 0, fz - 0.12), Z, [(0.05, 0), (0.07, 0.02), (0.07, 0.1), (0.1, 0.18), (0.11, 0.19), (0.04, 0.19), (0, 0.17)], "safety", 16, lv=1)
    g.ring((0, 0, fz - 0.07), Z, 0.06, 0.08, 0, 0.03, "graphite", 14, lv=0)
    g.lathe((0, 0, fz + 0.04), Z, [(0.035, 0), (0.05, 0.03), (0, 0.05)], "glow_cyan", 12, lv=0)
    g.lathe((0, 0, fz + 0.12), Z, [(0, -0.01), (0.13, 0.0), (0.14, 0.015), (0.0, 0.02)], "hull", 20, lv=0)
    g.ring((0, 0, depth(0.3) + 0.004), Z, 0.28, 0.3, 0, 0.006, "glow_cyan", 32, 0, lv=0)


# ------------------------------------------------------------------ console
def console(r):
    p = r.part("Pult")
    f = side(p, 0.0, False)
    z0, z1 = 1.17, 1.72
    body = [(z0 + 0.06, PL), (z1 - 0.06, PL), (z1 - 0.04, 0.42), (z1 - 0.04, 0.98), (z1 - 0.1, 1.06), (z0 + 0.14, 1.32), (z0 + 0.04, 1.32), (z0 + 0.02, 1.2)]
    f.plate(body, -0.58, 0.58, "hull", 0.025, lv=2)
    cheek = [(z0, PL), (z1, PL), (z1, 1.0), (z1 - 0.08, 1.1), (z0 + 0.14, 1.38), (z0, 1.38)]
    for s in (-1, 1):
        f.plate(cheek, *sorted((s * 0.57, s * 0.64)), "safety", 0.02, lv=1)
        f.plate([(z0 + 0.04, PL), (z1 - 0.04, PL), (z1 - 0.04, 0.42), (z0 + 0.04, 0.42)], *sorted((s * 0.56, s * 0.645)), "graphite_dark", 0.01, lv=1)
    fr = Pen(p, bone_frame((0, 0, z1 - 0.04), X, Y, Z))
    fr.panel((-0.55, 0.55), (0.44, 0.98), (-0.01, 0.012), "petrol", 0.07, bevel=0.006, lv=0)
    fr.span((-0.55, 0.55), (PL, 0.42), (-0.06, -0.02), "graphite_dark", 0, lv=0)
    fr.span((-0.42, 0.42), (0.6, 0.63), (0.008, 0.02), "glow_cyan", 0, lv=0)
    level_marks(r, p, (0.0, 0.95, 1.725), 0.3)
    # desk surface
    up = Vector((0, 0.26, -0.47)).normalized()
    n = Vector(X).cross(up)
    n = n if n.y > 0 else -n
    d = Pen(p, bone_frame((0, 1.19, 1.44), X, up, n))
    d.span((-0.56, 0.56), (-0.27, 0.27), (-0.005, 0.012), "graphite", 0.005, lv=1)
    d.span((-0.3, 0.3), (-0.2, 0.2), (0.01, 0.028), "graphite_dark", 0.005, lv=0)
    d.span((-0.27, 0.27), (-0.17, 0.17), (0.026, 0.034), "screen", 0, lv=0)
    # terrain cross section on the screen: layers and an ore vein
    for k, (c, h) in enumerate((("hull_dark", 0.05), ("tooth", 0.07), ("safety_dark", 0.06))):
        d.plate([(-0.25, -0.15 + 0.06 * k), (0.25, -0.15 + 0.06 * k), (0.25, -0.15 + 0.06 * k + h), (0.1, -0.15 + 0.06 * k + h * 0.7),
                 (-0.1, -0.15 + 0.06 * k + h * 1.2), (-0.25, -0.15 + 0.06 * k + h)], 0.033, 0.038, c, 0, lv=0)
    d.plate([(-0.2, -0.1), (-0.12, -0.08), (0.05, 0.0), (0.15, 0.06), (0.14, 0.08), (0.04, 0.03), (-0.13, -0.05)], 0.036, 0.041, "glow_cyan", 0, lv=0)
    d.span((-0.25, 0.25), (0.12, 0.14), (0.034, 0.039), "glow_amber", 0, lv=0)
    for k in range(10):
        d.box((-0.5 + (k % 2) * 0.09, 0.17 - (k // 2) * 0.085, 0.02), (0.06, 0.06, 0.03), ("safety", "hull", "petrol", "hull", "red", "hull", "hazard", "hull", "hull", "petrol")[k], bevel=0.006, lv=0)
    for s in (0, 1):
        d.span((0.36 + s * 0.12 - 0.012, 0.36 + s * 0.12 + 0.012), (-0.16, 0.16), (0.01, 0.016), "hose", 0, lv=0)
        d.box((0.36 + s * 0.12, (0.05, -0.07)[s], 0.035), (0.07, 0.04, 0.05), "safety", bevel=0.008, lv=0)
    d.tube((0.5, -0.17, 0.01), (0.5, -0.17, 0.04), 0.035, "graphite", 12, lv=0)
    d.tube((0.5, -0.17, 0.04), (0.5, -0.17, 0.12), 0.012, "chrome", 6, lv=0)
    ball(d, (0.5, -0.17, 0.135), 0.028, "red", 10, lv=0)
    # projector housing at the back with the hologram above it
    hx, hz = 0.0, 1.235
    pb = Pen(p)
    pb.lathe((hx, 1.3, hz), Y, [(0.2, -0.05), (0.21, 0.02), (0.17, 0.08), (0, 0.08)], "graphite", 24, lv=1)
    pb.ring((hx, 1.3, hz), Y, 0.13, 0.17, 0.06, 0.09, "glow_cyan", 24, 0, lv=0)
    pb.lathe((hx, 1.38, hz), Y, [(0.08, 0), (0.06, 0.02), (0, 0.03)], "glow_mint", 14, lv=0)
    for s in (-1, 1):
        pb.box((s * 0.21, 1.33, hz), (0.05, 0.06, 0.14), "safety", bevel=0.01, lv=0)
    ring = moving(r, "Hologrammring", (hx, 1.52, hz), p, "Spin", Y, -40, "power", "light ring turns against the map hologram")
    q = Pen(ring)
    q.ring((hx, 1.52, hz), Y, 0.25, 0.262, -0.004, 0.004, "glow_cyan", 40, 0, lv=1)
    for k in range(12):
        a = math.radians(k * 30)
        q.sub(trs((hx + 0.28 * math.cos(a), 1.52, hz + 0.28 * math.sin(a)), (0, -k * 30, 0))).box((0, 0, 0), (0.03, 0.008, 0.05 if k % 3 else 0.1), "glow_cyan", bevel=0, lv=0)
    holo = moving(r, "Hologramm", (hx, 1.62, hz), p, "Spin", Y, 18, "power", "terrain hologram with ore veins turns over the console")
    q = Pen(holo)
    # stacked terrain block: three translucent-looking slabs of rock, a lake and two ore veins, all light
    for k, (y0, y1, s) in enumerate(((1.54, 1.58, 0.17), (1.6, 1.63, 0.16), (1.65, 1.67, 0.15))):
        plan(holo, 0, False).plate(cut_rect(hx - s, hx + s, hz - s, hz + s, 0.04), y0, y1, ("glow_cyan", "glow_mint", "glow_cyan")[k], 0, lv=1 if k == 0 else 0)
    for k in range(9):
        x, z = hx - 0.1 + (k % 3) * 0.1, hz - 0.1 + (k // 3) * 0.1
        hgt = 0.04 + 0.06 * abs(math.sin(k * 2.3))
        q.box((x, 1.67 + hgt / 2, z), (0.07, hgt, 0.07), "glow_mint" if k % 2 else "glow_cyan", bevel=0, lv=0)
    q.hose([(hx - 0.15, 1.56, hz - 0.08), (hx - 0.02, 1.6, hz + 0.02), (hx + 0.14, 1.66, hz + 0.1)], 0.012, "glow_amber", 0.03, 5, lv=0)
    q.hose([(hx - 0.12, 1.62, hz + 0.12), (hx + 0.05, 1.59, hz - 0.05), (hx + 0.15, 1.55, hz - 0.12)], 0.01, "glow_violet", 0.03, 5, lv=0)
    ball(q, (hx + 0.06, 1.8, hz + 0.04), 0.022, "glow_amber", 10, lv=0)
    q.tube((hx + 0.06, 1.7, hz + 0.04), (hx + 0.06, 1.78, hz + 0.04), 0.006, "glow_amber", 6, lv=0)
    r.anchor("Bedienpult", (0, PL, 1.45), p)
    return p


def build(r):
    plinth(r)
    body = cabin(r)
    niche(r, body)
    hatch(r, body)
    top = roof(r, body)
    rot = mast(r, top)
    dish(r, rot)
    console(r)
    colliders(r)


def colliders(r):
    # the old proxies, unchanged
    r.collider("Kabine", (0, 1.15, -0.4), (2.7, 2.3, 2.3))
    r.collider("Sockel", (0, 0.15, 0), (3.6, 0.3, 3.6))
    r.collider("Mast", (0, 3.6, -0.5), (0.5, 2.6, 0.5))
    r.collider("Pult", (0, 0.95, 1.45), (1.3, 1.3, 0.6))


# Working picture: probe down, dish and small dish turned, hatch open (gebaeude_kit: MOTION TABLE).
WORK = {"power": 1, "working": 1, "door": 1, "gate": 0, "progress": 0.5, "swing": 0.8}
WORK_SECONDS = 2.0
