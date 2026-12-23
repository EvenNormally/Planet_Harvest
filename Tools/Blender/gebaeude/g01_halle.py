"""g01 workshop · shell: floor with turntable surround and lift channel, steel walls between H columns, sectional gate, sliding door."""
import math

from mathutils import Matrix, Vector

from gebaeude_kit import K, X, Y, Z, axis_frame, bone_frame, cut_rect, gear_outline
from g01_formen import (BACK_FRAMES, BAY, DOOR, FL, FRAMES, GATE, H, HX, HZ, SIDE_FRAMES, Form, across, moving, plan, polar, wall)

SKIN = (-0.205, -0.17)                       # outer sheet of the walls
LINING = (-0.30, -0.262)                     # inner sheet
LIFT = (1.445, 2.955, -1.71, 0.91)           # clear opening of the parts lift x0, x1, z0, z1
CHANNEL = (1.28, 3.12, -1.86, 1.06)          # floor channel its frame rests in
SLATS, SLAT_RISE = 5, 0.72
SLAT = (GATE[2] - FL) / SLATS


# ------------------------------------------------------------------ floor
def tiles(b, x0, x1, z0, z1, nx, nz, color):
    """Floor plates with a chamfered edge; their foot sits in the slab."""
    dx, dz = (x1 - x0) / nx, (z1 - z0) / nz
    for i in range(nx):
        for k in range(nz):
            verts, faces = K.geo_frustum((dx - 0.012, dz - 0.012), (dx - 0.03, dz - 0.03), 0.05)
            c = color if isinstance(color, str) else color[(i + k) % len(color)]
            b.put((verts, faces), b.m @ Matrix.Translation((x0 + dx * (i + 0.5), FL - 0.05, z0 + dz * (k + 0.5))), c, lv=1)


def floor(r):
    p = r.part("Boden")
    b, top = Form(p), plan(p)
    cx, cz = BAY
    c0, c1, c2, c3 = CHANNEL
    if r.lod < 2:
        top.sheet((-6.955, 6.955), (-5.955, 5.955), (-0.02, 0.04), [CHANNEL], "graphite_dark", lv=1)
        top.span((c0 - 0.05, c1 + 0.05), (c2 - 0.05, c3 + 0.05), (-0.03, -0.012), "graphite_dark", lv=1)
    else:
        b.span((-6.955, 6.955), (-0.02, FL), (-5.955, 5.955), "floor", lv=2)
        b.ring((cx, 0, cz), Y, 2.02, 2.15, 0.03, FL + 0.010, "safety", 40, lv=2)
    bay, work, path = ("floor_dark", "graphite"), "floor", "floor_light"
    tiles(b, -6.68, -4.9, -4.0, 2.0, 2, 4, bay)
    tiles(b, -0.5, c0, -4.0, 2.0, 2, 4, bay)
    tiles(b, -4.9, -0.5, 1.2, 2.0, 4, 1, bay)
    tiles(b, -4.9, -0.5, -4.0, -3.2, 4, 1, bay)
    tiles(b, -6.68, 6.68, -5.68, -4.0, 10, 1, work)
    tiles(b, c0, c1, -4.0, c2, 2, 2, work)
    tiles(b, c0, c1, c3, 2.0, 2, 1, work)
    tiles(b, c1, 6.68, -4.0, 2.0, 3, 5, work)
    tiles(b, -6.68, 6.68, 2.0, 3.6, 10, 1, work)
    tiles(b, -6.68, 6.68, 3.6, 5.68, 10, 1, path)
    # turntable surround: square plate with the round pit, orange rim, corner marks
    top.holed((cx - 2.19, cx + 2.19), (cz - 2.19, cz + 2.19), (0.03, FL), (cx, cz), 2.08, "graphite", 48, lv=1)
    b.ring((cx, 0, cz), Y, 2.065, 2.15, 0.024, FL + 0.010, "safety", 48, lv=1)
    for sx in (-1, 1):
        for sz in (-1, 1):
            top.plate([(cx + sx * 2.12, cz + sz * 2.12), (cx + sx * 2.12, cz + sz * 1.45), (cx + sx * 1.45, cz + sz * 2.12)], FL - 0.01, FL + 0.007, "hazard", lv=1)
            b.screw((cx + sx * 1.96, FL + 0.007, cz + sz * 1.96), Y, 0.035)
    # bay outline, chevrons out of the gate, guide lines of the footpath, stop bar in front of the lift
    for z in (-3.86, 1.86):
        for i in range(13):
            x = -6.38 + i * 0.6
            top.plate([(x - 0.2, z - 0.07), (x + 0.08, z - 0.07), (x + 0.2, z + 0.07), (x - 0.08, z + 0.07)], FL - 0.01, FL + 0.007, "hazard")
    if r.lod == 1:
        for z in (-3.86, 1.86):
            top.span((-6.5, 1.0), (z - 0.04, z + 0.04), (FL - 0.01, FL + 0.007), "hazard", lv=1)
    for i in range(3):
        x = -6.35 + i * 0.36
        for s in (-1, 1):
            top.plate([(x, cz + s * 0.02), (x + 0.18, cz + s * 0.02), (x + 0.68, cz + s * 0.52), (x + 0.5, cz + s * 0.52)], FL - 0.01, FL + 0.007, "safety")
    for z, w in ((3.68, 0.035), (5.60, 0.02)):
        top.span((-6.5, 6.5) if z < 5 else (-6.5, 3.6), (z - w, z + w), (FL - 0.02, FL + 0.010), "glow_cyan", lv=1)
        top.span((-6.54, 6.54) if z < 5 else (-6.54, 3.64), (z - w - 0.04, z + w + 0.04), (FL - 0.025, FL + 0.004), "graphite_dark")
    for k in range(6):
        x = 3.0 - k * 1.7
        top.plate([(x, 4.55), (x + 0.12, 4.55), (x - 0.08, 4.75), (x + 0.12, 4.95), (x, 4.95), (x - 0.2, 4.75)], FL - 0.01, FL + 0.006, "graphite")
    # drains, door mat, thresholds
    for x, z in ((-2.7, 2.72), (0.9, -4.45), (4.9, -3.42)):
        top.frame((x - 0.4, x + 0.4), (z - 0.15, z + 0.15), (FL - 0.02, FL + 0.012), 0.03, "iron")
        for i in range(7):
            top.span((x - 0.33 + i * 0.1, x - 0.27 + i * 0.1), (z - 0.13, z + 0.13), (FL - 0.02, FL + 0.007), "graphite_dark")
    top.span((3.85, 5.15), (4.75, 5.5), (FL - 0.01, FL + 0.008), "hose", lv=1)
    for i in range(8):
        top.span((3.9, 5.1), (4.81 + i * 0.086, 4.84 + i * 0.086), (FL - 0.005, FL + 0.016), "graphite")
    b.span((3.79, 5.21), (-0.01, FL + 0.004), (5.66, 5.99), "hull_dark", lv=1)
    b.span((-6.99, -6.685), (-0.01, FL - 0.001), (-4.09, 2.09), "hull_dark", lv=1)
    for i in range(11):
        z = -3.8 + i * 0.52
        top.plate([(-6.70, z), (-6.70, z + 0.22), (-6.96, z + 0.38), (-6.96, z + 0.16)], FL - 0.01, FL + 0.0025, "hazard")
    # island in the lift: the flat field the parts rise out of
    i0, i1, i2, i3 = LIFT[0] + 0.02, LIFT[1] - 0.02, LIFT[2] + 0.02, LIFT[3] - 0.02
    top.span((i0, i1), (i2, i3), (-0.02, FL - 0.006), "hull_dark", lv=1)
    top.frame((i0 + 0.03, i1 - 0.03), (i2 + 0.03, i3 - 0.03), (FL - 0.03, FL), 0.03, "glow_cyan", lv=1)
    for k in range(1, 5):
        x = i0 + (i1 - i0) * k / 5
        top.span((x - 0.006, x + 0.006), (i2 + 0.05, i3 - 0.05), (FL - 0.03, FL - 0.001), "glow_cyan")
    for k in range(1, 8):
        z = i2 + (i3 - i2) * k / 8
        top.span((i0 + 0.05, i1 - 0.05), (z - 0.006, z + 0.006), (FL - 0.03, FL - 0.0035), "glow_cyan")
    for sx in (0, 1):                                           # warning border of the lift
        x = (c0 - 0.0, c1 + 0.0)[sx]
        for k in range(8):
            z = c2 + 0.06 + k * 0.36
            u = (x - 0.10, x - 0.02) if sx == 0 else (x + 0.02, x + 0.10)
            top.plate([(u[0], z), (u[1], z + 0.08), (u[1], z + 0.24), (u[0], z + 0.16)], FL - 0.01, FL + 0.007, "hazard")
    r.anchor("Bucht", (cx, FL, cz), p)
    r.anchor("Ausgabe", (-HX - 3.0, 0, cz), p)
    r.anchor("Bedienpult", (4.5, FL, 0.5), p)
    turntable(r, p)
    return p


def turntable(r, p):
    cx, cz = BAY
    ring = moving(r, "Drehring", (cx, FL, cz), p, "Spin", Y, -30, "power", "light ring in the floor circles slowly round the turntable", 1)
    q = Form(ring)
    q.ring((cx, 0, cz), Y, 1.74, 2.05, 0.048, FL, "hull_dark", 48, lv=1)
    q.ring((cx, 0, cz), Y, 1.99, 2.02, 0.055, FL + 0.005, "iron", 48)
    for k in range(12):
        a = k * 30
        m = q.sub(axis_turn(cx, cz, a))
        m.span((1.79, 1.95), (0.055, FL + 0.004), (-0.33, 0.33), "graphite_dark")
        m.span((1.84, 1.90), (0.058, FL + 0.010), (-0.27, 0.27), "glow_cyan" if k % 3 else "glow_amber", lv=1)
    disc = moving(r, "Drehteller", (cx, FL, cz), p, "Turn", Y, 90, "turn", "turns the vehicle under the arms (rig contract: -90..+90 degrees)", 14)
    q = Form(disc)
    q.lathe((cx, 0, cz), Y, [(0, 0.046), (1.715, 0.046), (1.715, FL - 0.008), (1.70, FL), (1.24, FL), (1.225, FL - 0.012), (1.185, FL - 0.012), (1.17, FL),
                             (0.44, FL), (0.43, FL - 0.012), (0.40, FL - 0.012), (0.39, FL), (0, FL)], "hull_shade", 48, lv=2 if r.lod < 2 else 1)
    for k in range(8):
        m = q.sub(axis_turn(cx, cz, 22.5 + k * 45))
        for j in range(3):                                      # tread bars
            m.span((0.55, 1.08), (0.05, FL + 0.007), (-0.075 + j * 0.06, -0.045 + j * 0.06), "graphite")
        m.span((1.30, 1.64), (0.05, FL + 0.006), (-0.14, 0.14), "graphite", lv=1)
        m.span((1.36, 1.58), (0.055, FL + 0.012), (-0.015, 0.015), "iron")
    d = plan(disc)
    for k in range(4):                                          # wheel and skid pockets with clamps
        a0 = 90 * k - 12
        arc = [polar(cx, cz, 1.62, a) for a in range(a0, a0 + 25, 6)] + [polar(cx, cz, 1.52, a) for a in range(a0 + 24, a0 - 1, -6)]
        d.plate(arc, 0.05, FL + 0.008, "safety", lv=1)
    d.plate([(cx - 0.33, cz), (cx + 0.12, cz + 0.27), (cx + 0.02, cz), (cx + 0.12, cz - 0.27)], 0.05, FL + 0.008, "safety", lv=1)
    q.screws((cx, FL, cz), Y, 0.35, 8, 0.024)


def axis_turn(cx, cz, degrees):
    """Local x points away from the vertical axis at (cx, cz)."""
    return Matrix.Translation((cx, 0, cz)) @ Matrix.Rotation(math.radians(degrees), 4, 'Y')


# ------------------------------------------------------------------ wall furniture
def column(b, u, top=4.72):
    """Rolled H column with base plate, gussets, orange crash sleeve and a haunch under the roof beam."""
    g = b.sub(Matrix.Translation((u, 0, -0.075)))
    g.girder((0, 0.02, 0), (0, top, 0), Z, 0.25, 0.26, "hull_shade", 0.034, 0.05, lv=2)
    b.span((u - 0.20, u + 0.20), (0, 0.10), (-0.22, 0.068), "graphite", lv=1)
    if b.lod == 0:
        for y0, y1, c in ((0.10, 0.62, "graphite_dark"), (0.66, 0.80, "safety"), (3.42, 3.52, "safety")):
            b.span((u - 0.148, u + 0.148), (y0, y1), (-0.21, 0.062 if c != "safety" else 0.066), c)
        for s in (-1, 1):
            b.plate([(u + s * 0.02, 3.62), (u + s * 0.02, 4.40), (u + s * 0.32, 4.40)], -0.115, -0.08, "graphite")       # haunch
            for y in (1.2, 1.9, 2.6, 3.2):
                b.screw((u + s * 0.085, y, 0.05), Z, 0.017)
            b.screw((u + s * 0.165, 0.10, 0.02), Y, 0.024)
            b.screw((u + s * 0.165, 0.10, -0.12), Y, 0.024)
        b.span((u - 0.11, u + 0.11), (4.18, 4.40), (0.02, 0.066), "graphite")
        for s in (-1, 1):
            for y in (4.23, 4.35):
                b.screw((u + s * 0.07, y, 0.066), Z, 0.018)
    elif b.lod == 1:
        b.span((u - 0.148, u + 0.148), (0.10, 0.62), (-0.21, 0.060), "graphite_dark", lv=1)
        for y0, y1 in ((0.66, 0.80), (3.42, 3.52)):
            b.span((u - 0.148, u + 0.148), (y0, y1), (-0.21, 0.066), "safety", lv=1)
    else:
        b.span((u - 0.148, u + 0.148), (0.60, 0.80), (-0.21, 0.066), "safety", lv=2)


def inner_frame(b, u):
    """What shows of a column inside: flat pilaster with an orange foot, bolts and a warm wall light."""
    b.span((u - 0.12, u + 0.12), (FL - 0.041, 4.49), (-0.335, -0.284), "graphite", lv=1)
    b.span((u - 0.135, u + 0.135), (FL - 0.046, 0.55), (-0.348, -0.292), "safety", lv=1)
    b.span((u - 0.135, u + 0.135), (3.62, 3.72), (-0.345, -0.28), "graphite_dark")
    for y in (0.72, 2.3, 3.5):
        for s in (-1, 1):
            b.screw((u + s * 0.08, y, -0.335), (0, 0, -1), 0.016)


def clad(b, u, v, color="hull_shade", pitch=0.29, lv=1):
    b.ribbed(u, v, -0.195, -0.158, -0.118, color, pitch, lv=lv)


def band(b, u, y, color="graphite"):
    """Horizontal girt that parts two fields of sheet."""
    b.span((u[0] + 0.008, u[1] - 0.008), (y - 0.05, y + 0.05), (-0.186, -0.095), color, lv=1)


def wall_lamp(b, u, v):
    """Barn lamp: arm, hood and lens, all inside the wall's relief."""
    b.span((u - 0.07, u + 0.07), (v - 0.09, v + 0.09), (-0.19, -0.09), "graphite", lv=1)
    b.plate([(u - 0.16, v - 0.10), (u + 0.16, v - 0.10), (u + 0.09, v + 0.05), (u - 0.09, v + 0.05)], -0.12, 0.045, "safety", lv=1)
    b.span((u - 0.12, u + 0.12), (v - 0.125, v - 0.08), (-0.09, 0.02), "glow_warm")


def tower(p, sx, sz):
    """Corner mast: three square tubes with lattice on both outer faces, in front of a dark corner plate."""
    f = plan(p)

    def at(x, z):
        return sx * x, sz * z
    # corner plate closes the joint of the two wall skins
    pts = [(6.40, 5.86), (6.86, 5.86), (6.86, 5.40), (6.79, 5.40), (6.79, 5.79), (6.40, 5.79)]
    f.plate([at(*q) for q in pts], 0.0, 4.54, "graphite_dark", lv=2)
    a, c, d = (6.965, 5.965), (6.44, 5.965), (6.965, 5.44)
    for (x, z), w in ((a, 0.075), (c, 0.055), (d, 0.055)):
        x, z = at(x, z)
        f.plate(cut_rect(x - w, x + w, z - w, z + w), 0.02, 4.60, "hull_shade" if w > 0.06 else "hull_dark", lv=2 if w > 0.06 else 1)
    b = Form(p)
    for (x, z) in (c, d):
        flat = (x, z) == c
        n = 6
        for k in range(n):
            y0, y1 = 0.62 + k * 0.62, 0.62 + (k + 1) * 0.62
            q0, q1 = ((x, z), a) if k % 2 else (a, (x, z))
            e0, e1 = at(*q0), at(*q1)
            b.strut((e0[0], y0, e0[1]), (e1[0], y1, e1[1]), 0.05, 0.03, "hull_dark", up=(0, 0, 1) if flat else (1, 0, 0))
        for y in (0.60, 2.48, 4.36):
            e0, e1 = at(x, z), at(*a)
            b.strut((e0[0], y, e0[1]), (e1[0], y, e1[1]), 0.07, 0.05, "safety" if y > 1 else "graphite", up=(0, 0, 1) if flat else (1, 0, 0), lv=1)
    # foot block, light line in the corner
    foot = [(6.34, 5.78), (6.80, 5.78), (6.80, 5.34), (7.045, 5.34), (7.045, 5.94), (6.94, 6.045), (6.34, 6.045)]
    f.plate([at(*q) for q in foot], 0.0, 0.50, "graphite", 0.025, lv=2)
    foot = [(6.33, 5.765), (6.782, 5.765), (6.782, 5.33), (7.056, 5.33), (7.056, 5.95), (6.95, 6.056), (6.33, 6.056)]
    f.plate([at(*q) for q in foot], 0.36, 0.43, "safety", lv=1)
    n = Vector((sx, 0, sz)).normalized()
    g = Form(p, axis_frame((sx * 6.80, 0, sz * 5.80), n))
    g.plate(cut_rect(-0.09, 0.09, 0.9, 3.9), 0.0, 0.10, "graphite", lv=1)
    g.plate(cut_rect(-0.03, 0.03, 1.0, 3.8), 0.02, 0.112, "glow_cyan", lv=1)


def pictogram(g, s=1.0):
    """Hover truck takes its load from the crane, no text (centred, about 1.6 x 1.0 m at s = 1)."""
    def q(pts):
        return [(u * s, v * s) for u, v in pts]
    g.plate(q([(-0.74, -0.16), (0.70, -0.16), (0.80, -0.04), (0.76, 0.08), (0.56, 0.13), (0.42, 0.33), (0.02, 0.33), (0.00, 0.05), (-0.74, 0.05)]), -0.02, 0.014, "hull", lv=1)
    g.plate(q([(0.10, 0.12), (0.46, 0.12), (0.36, 0.27), (0.10, 0.27)]), 0.0, 0.020, "graphite_dark")
    g.plate(q(cut_rect(-0.64, -0.16, 0.09, 0.30)), -0.02, 0.014, "safety", lv=1)
    for c in (-0.46, 0.44):
        g.plate(q(cut_rect(c - 0.20, c + 0.20, -0.27, -0.20)), -0.02, 0.014, "safety", lv=1)
        g.plate(q(cut_rect(c - 0.13, c + 0.13, -0.35, -0.31)), -0.02, 0.014, "glow_cyan")
    g.plate(q(cut_rect(-0.43, -0.37, 0.28, 0.50)), -0.016, 0.010, "hull")
    g.plate(q(cut_rect(-0.72, 0.64, 0.47, 0.54)), -0.02, 0.018, "hull")


def bore(radius, teeth, phase=0.0):
    """Round hole with the points of gear_outline, for a gear as one annulus."""
    return gear_outline(radius, radius, teeth, phase)


def wrench(length, w=0.16):
    """Double open-ended spanner as one outline along u, centred."""
    h, j = length / 2, w * 1.25
    return [(-h, j * 0.95), (-h + w * 1.1, j * 0.42), (-h + w * 1.1, -j * 0.42), (-h, -j * 0.95), (-h + w * 1.5, -j * 1.1), (-h + w * 2.6, -w * 0.45),
            (h - w * 2.6, -w * 0.45), (h - w * 1.5, -j * 1.1), (h, -j * 0.95), (h - w * 1.1, -j * 0.42), (h - w * 1.1, j * 0.42), (h, j * 0.95),
            (h - w * 1.5, j * 1.1), (h - w * 2.6, w * 0.45), (-h + w * 2.6, w * 0.45), (-h + w * 1.5, j * 1.1)]


def lining(b, u, holes, rail=True):
    """Inner sheet: steel above, dark dado with an orange rail, skirting."""
    if b.lod > 1:
        return
    def wider(d):                                               # every layer leaves its openings a little wider: no shared edges
        return [grown(h, d) for h in holes]
    b.sheet(u, (FL - 0.03, 4.52), LINING, holes, "hull", lv=1)
    b.sheet((u[0] + 0.02, u[1] - 0.02), (FL - 0.02, 1.10), (-0.312, -0.27), wider(0.006), "graphite", lv=1)
    if rail:
        b.sheet((u[0] + 0.01, u[1] - 0.01), (1.08, 1.15), (-0.326, -0.276), wider(0.012), "safety", lv=1)
    b.sheet((u[0] + 0.014, u[1] - 0.014), (FL - 0.036, 0.24), (-0.322, -0.280), wider(0.024), "graphite_dark")
    b.sheet((u[0] + 0.01, u[1] - 0.01), (4.05, 4.13), (-0.318, -0.27), holes, "hull_dark")


def battens(b, us, v=(1.17, 4.03)):
    """Joints of the lining: flat strips with their screws."""
    for u in us:
        b.span((u - 0.022, u + 0.022), v, (-0.309, -0.29), "hull_shade", lv=0)
        for y in (v[0] + 0.12, (v[0] + v[1]) / 2, v[1] - 0.12):
            b.screw((u, y, -0.309), (0, 0, -1), 0.010)


def heater(b, u, width=1.3):
    """Flat ribbed radiator under a window (stays behind the footpath's edge)."""
    b.span((u - width / 2, u + width / 2), (0.34, 0.90), (-0.340, -0.30), "graphite_dark", lv=1)
    n = round(width / 0.10)
    for k in range(n):
        c = u - width / 2 + width * (k + 0.5) / n
        b.span((c - 0.030, c + 0.030), (0.31, 0.93), (-0.364, -0.33), "hull_shade", lv=0)
    for y in (0.40, 0.80):
        b.span((u - width / 2 - 0.04, u + width / 2 + 0.04), (y, y + 0.04), (-0.355, -0.32), "graphite")
    b.lathe((u + width / 2 + 0.10, 0.82, -0.30), (0, 0, -1), [(0, -0.01), (0.035, -0.01), (0.035, 0.05), (0, 0.05)], "safety", 10)


def grown(q, d):
    return (q[0] - d, q[1] + d, q[2] - d, q[3] + d)


def plinth(b, u0, u1):
    b.span((u0, u1), (0.0, 0.44), (-0.190, -0.02), "graphite", 0.03, lv=2)
    b.span((u0 + 0.01, u1 - 0.01), (0.44 - 0.09, 0.44 - 0.05), (-0.06, -0.010), "safety")


# ------------------------------------------------------------------ walls
PANES = ((0, 0), (1, 2), (2, 1), (3, 0), (3, 3), (0, 3), (2, 3))


def walls(r):
    p = r.part("Halle")
    front(r, p)
    back(r, p)
    right(r, p)
    left(r, p)
    for sx in (-1, 1):
        for sz in (-1, 1):
            tower(p, sx, sz)
    return p


def front(r, p):
    b = wall(p, "front")
    door = (DOOR[0], DOOR[1], -1.0, DOOR[2])
    win = [(-4.27, -2.48, 1.10, 3.52), (-1.92, -0.13, 1.10, 3.52), (0.43, 2.22, 1.10, 3.52)]
    pocket = (3.04, 5.96, -1.0, 2.70)
    b.sheet((-6.80, 6.80), (0, 4.55), SKIN, [grown(w, -0.03) for w in win] + [pocket], "hull_dark", lv=2)
    lining(b, (-6.70, 6.70), [grown(w, -0.03) for w in win] + [door])
    plinth(b, -6.42, 3.02)
    plinth(b, 5.98, 6.42)
    for u in FRAMES:
        column(b, u)
        if r.lod < 2:
            inner_frame(b, u)
    # closed bay beside the gate corner: sign with gear and spanner
    clad(b, (-6.40, -4.72), (0.42, 4.46))
    b.plate_sign((-6.20, -4.92), (1.75, 3.05), (-0.17, -0.055), "petrol_dark", lv=2)
    g = b.sub(Matrix.Translation((-5.56, 2.40, -0.055)))
    g.annulus(gear_outline(0.36, 0.45, 12), bore(0.24, 12), -0.02, 0.014, "safety", lv=1)
    g.sub(Matrix.Rotation(math.radians(42), 4, 'Z')).plate(wrench(1.02, 0.09), -0.01, 0.026, "hull", lv=1)
    if r.lod == 2:
        g.plate(cut_rect(-0.40, 0.40, -0.40, 0.40, 0.18), -0.02, 0.014, "safety", lv=2)
    wall_lamp(b, -5.56, 3.45)
    b.vent((-6.15, -4.97), (0.75, 1.35), (-0.17, -0.07), 7, lv=1)
    for i, (a, c, v0, v1) in enumerate(win):
        e0, e1 = a - 0.10, c + 0.10
        clad(b, (e0, e1), (0.42, v0 + 0.02))
        clad(b, (e0, e1), (v1 - 0.02, 4.46))
        b.sash((a - 0.03, c + 0.03), (v0 - 0.03, v1 + 0.03), (-0.331, -0.06), 4, 4, panes=PANES[i % 2::1] if i != 1 else PANES[::2], depth=-0.1855)
        wall_lamp(b, (a + c) / 2, 4.02)
        b.span(((a + c) / 2 - 0.42, (a + c) / 2 + 0.42), (0.62, 0.90), (-0.17, -0.085), "graphite")
        b.span(((a + c) / 2 - 0.36, (a + c) / 2 + 0.36), (0.72, 0.80), (-0.12, -0.075), "safety")
        heater(b, (a + c) / 2) if r.lod < 2 else None
    battens(b, (-5.62, -4.86, 2.95, 5.56, 6.12))
    # ---- door portal: box around the pocket of the two leaves, gear train in its head
    x0, x1, top = DOOR
    x0, x1 = x0 - 0.02, x1 + 0.02
    head = top + 0.02
    outer = [(2.92, 0), (x0, 0), (x0, head), (x1, head), (x1, 0), (6.08, 0), (6.08, 4.10), (5.72, 4.46), (3.28, 4.46), (2.92, 4.10)]
    b.plate(outer, -0.105, 0.0, "hull_shade", 0.02, lv=2)
    a, c, e = x0 + 0.008, x1 - 0.008, head - 0.008             # the trim covers the edge of the plate behind it
    lip = [(x0 - 0.17, 0.004), (a, 0.004), (a, e), (c, e), (c, 0.004), (x1 + 0.17, 0.004), (x1 + 0.17, head + 0.05), (x1 + 0.05, head + 0.17), (x0 - 0.05, head + 0.17), (x0 - 0.17, head + 0.05)]
    b.plate(lip, -0.07, 0.045, "safety", 0.012, lv=2)
    if r.lod < 2:
        b.span((2.98, 6.02), (head + 0.05, head + 0.12), (-0.275, -0.09), "graphite_dark", lv=1)          # lid of the pocket
        for u in (3.0, 5.97):
            b.span((u, u + 0.03), (0, head + 0.08), (-0.275, -0.09), "graphite_dark", lv=1)
        inner = [(x0 - 0.17, FL - 0.012), (x0, FL - 0.012), (x0, head), (x1, head), (x1, FL - 0.012), (x1 + 0.17, FL - 0.012), (x1 + 0.17, head + 0.17), (x0 - 0.17, head + 0.17)]
        b.plate(inner, -0.345, -0.275, "graphite", lv=1)
    for s in (-1, 1):
        c = 4.5 + s * 1.22
        if s < 0:
            b.glow((c - 0.04, c + 0.04), (1.15, 2.35), (-0.03, 0.022), "glow_warm", lv=1)
        b.hazard((c, 0.55, -0.001), (0.72, 0.26, 0.04), 4, rot=(0, 0, 90), lv=0)
        for y in (0.98, 2.52):
            b.screw((c, y, 0.0), Z, 0.022)
    b.span((5.62, 5.92), (1.28, 1.74), (-0.02, 0.030), "graphite")                                         # key pad
    b.span((5.66, 5.88), (1.58, 1.70), (0.0, 0.038), "glow_cyan")
    for i in range(6):
        b.box((5.69 + (i % 3) * 0.08, 1.36 + (i // 3) * 0.10, 0.025), (0.055, 0.065, 0.026), "hull" if i else "safety")
    b.plate(cut_rect(5.50, 5.94, 1.90, 2.46, 0.05), -0.02, 0.020, "graphite", lv=1)                      # holder of the level marks
    for k in range(3):
        v = 1.985 + k * 0.17
        b.plate([(5.56, v), (5.72, v + 0.07), (5.88, v), (5.88, v + 0.035), (5.72, v + 0.105), (5.56, v + 0.035)], 0.010, 0.026, "graphite_dark")
    # recessed gear case above the door
    b.frame((3.42, 5.58), (2.92, 4.30), (-0.02, 0.046), 0.09, "graphite", 0.16, lv=1)
    b.span((3.46, 5.54), (2.96, 4.26), (-0.03, 0.006), "graphite_dark", lv=2)
    b.span((3.56, 5.44), (4.14, 4.17), (0.0, 0.016), "glow_warm")
    b.span((3.56, 5.44), (3.05, 3.08), (0.0, 0.016), "glow_warm")


def level_marks(r, hall):
    """Chevrons beside the door, one more lit with every level (Stufe1..3 are switched by the game)."""
    for k in range(3):
        v = 1.985 + k * 0.17
        part = r.part(f"Stufe{k + 1}", (5.72, v + 0.05, HZ + 0.03), hall)
        wall(part, "front").plate([(5.57, v + 0.0085), (5.72, v + 0.0745), (5.87, v + 0.0085), (5.87, v + 0.0265), (5.72, v + 0.0965), (5.57, v + 0.0265)], 0.018, 0.034,
                                  "glow_cyan", lv=1)


def gears(r, hall):
    """Two meshing gears in the case above the door: the workshop has power."""
    lead = 205 / 22.5 - round(205 / 22.5)
    big = (4.78, 3.66)
    d = 0.60
    small = (big[0] + d * math.cos(math.radians(205)), big[1] + d * math.sin(math.radians(205)))
    for name, (u, v), root, tip, teeth, speed, phase, colour, hint in (
            ("Zahnrad0", big, 0.355, 0.43, 16, 12, 0.0, "safety", "gear above the door turns while the workshop has power"),
            ("Zahnrad1", small, 0.155, 0.23, 8, -24, (205 + 180) / 45 + 0.5 + lead, "hull", "meshes with Zahnrad0: always twice its speed, opposite direction")):
        part = moving(r, name, (u, v, HZ), hall, "Spin", Z, speed, "power", hint, 1)
        g = wall(part, "front").sub(Matrix.Translation((u, v, 0)))
        g.plate(gear_outline(root, tip, teeth, phase), 0.012, 0.044, colour, lv=2)
        g.lathe((0, 0, 0), Z, [(0, 0.016), (root * 0.84, 0.016), (root * 0.84, 0.052), (root * 0.76, 0.056), (0, 0.056)], "graphite", 28, lv=1)
        n = 6 if teeth > 8 else 4
        for k in range(n):
            g.sub(Matrix.Rotation(2 * math.pi * k / n, 4, 'Z')).span((root * 0.2, root * 0.72), (-root * 0.09, root * 0.09), (0.03, 0.064), colour)
        g.lathe((0, 0, 0), Z, [(0, 0.02), (root * 0.34, 0.02), (root * 0.34, 0.066), (root * 0.26, 0.071), (0, 0.071)], "chrome", 16, lv=0)


def back(r, p):
    b = wall(p, "back")
    win = [(-6.22, -4.86, 2.78, 4.02), (-4.22, -2.53, 2.78, 4.02), (-1.87, -0.18, 2.78, 4.02)]
    b.sheet((-6.80, 6.80), (0, 4.55), SKIN, [grown(w, -0.03) for w in win], "hull_dark", lv=2)
    lining(b, (-6.70, 6.70), [grown(w, -0.03) for w in win])
    plinth(b, -6.42, 6.42)
    for u in BACK_FRAMES:
        column(b, u)
        if r.lod < 2:
            inner_frame(b, u)
    for i, (a, c, v0, v1) in enumerate(win):
        e0, e1 = (a - 0.18 if i == 0 else a - 0.10), c + 0.10
        clad(b, (e0, e1), (0.42, 1.68))
        band(b, (e0, e1), 1.72)
        clad(b, (e0, e1), (1.76, v0 + 0.02), "hull_dark")
        clad(b, (e0, e1), (v1 - 0.02, 4.46))
        b.sash((a - 0.03, c + 0.03), (v0 - 0.03, v1 + 0.03), (-0.331, -0.06), 4, 2, panes=((0, 1), (2, 0), (3, 1)) if i % 2 else ((1, 1), (3, 0)), depth=-0.1855)
    battens(b, (1.15, 2.05))
    battens(b, (3.42, 5.55), (2.78, 4.03))
    if r.lod < 2:                                               # boards over the shelf: gear and order lights
        inside = Form(p, bone_frame((3.02, 3.30, -5.70), X, Y, Z))
        inside.plate_sign((-0.30, 0.30), (-0.34, 0.34), (-0.03, 0.040), "petrol_dark")
        inside.annulus(gear_outline(0.16, 0.21, 10), bore(0.10, 10), 0.03, 0.052, "safety", lv=1)
        inside = Form(p, bone_frame((6.05, 3.28, -5.70), X, Y, Z))
        inside.plate(cut_rect(-0.40, 0.40, -0.30, 0.30, 0.05), -0.03, 0.045, "graphite", lv=1)
        inside.plate(cut_rect(-0.35, 0.35, -0.25, 0.25, 0.03), 0.02, 0.053, "screen", lv=1)
        for i in range(4):
            inside.span((-0.29, -0.23), (0.13 - i * 0.11, 0.18 - i * 0.11), (0.03, 0.061), "glow_amber" if i == 2 else "glow_cyan")
            inside.span((-0.18, 0.28 - (i % 3) * 0.13), (0.145 - i * 0.11, 0.165 - i * 0.11), (0.03, 0.060), "glow_cyan")
    b.vent((-6.12, -4.96), (0.72, 1.46), (-0.17, -0.06), 8, lv=1)
    b.plate_sign((-4.02, -2.73), (0.74, 1.44), (-0.17, -0.07), "petrol_dark")
    b.glow((-3.85, -2.90), (1.06, 1.12), (-0.10, -0.05))
    for k in range(3):                                          # gas inlets with caps
        u = -1.52 + k * 0.5
        b.lathe((u, 1.08, -0.18), Z, [(0, 0), (0.17, 0), (0.17, 0.07), (0.12, 0.09), (0.12, 0.17), (0, 0.17)], ("safety", "sky", "red")[k], 14, lv=1)
        b.lathe((u, 1.08, -0.02), Z, [(0, 0), (0.05, 0), (0.05, 0.035), (0, 0.035)], "iron", 8)
    # bay 4: service ladder on dark sheet
    clad(b, (0.43, 2.22), (0.42, 4.46), "hull_dark")
    for s in (-1, 1):
        b.span((1.325 + s * 0.24 - 0.022, 1.325 + s * 0.24 + 0.022), (0.30, 4.98), (-0.02, 0.028), "safety", lv=1)
        for y in (0.7, 2.3, 3.9):
            b.span((1.325 + s * 0.24 - 0.03, 1.325 + s * 0.24 + 0.03), (y - 0.03, y + 0.03), (-0.19, 0.0), "graphite")
    for k in range(15):
        b.span((1.10, 1.55), (0.50 + k * 0.29, 0.53 + k * 0.29), (-0.012, 0.018), "iron")
    for s in (-1, 1):                                           # hoops of the ladder's guide rail
        b.glow((1.325 + s * 0.62 - 0.03, 1.325 + s * 0.62 + 0.03), (1.6, 3.4), (-0.17, -0.07), "glow_cyan", lv=0)
    # bay 5: air intake
    clad(b, (2.78, 4.32), (0.42, 1.25))
    band(b, (2.78, 4.32), 1.28)
    b.vent((2.86, 4.24), (1.38, 3.30), (-0.19, -0.03), 14, lv=2)
    clad(b, (2.78, 4.32), (3.38, 4.46))
    b.spot((3.55, 3.90, -0.13), Z, 0.12)
    # bay 6: riser pipes with valves, gauge and a pressure vessel
    clad(b, (4.88, 6.42), (0.42, 4.46), "hull_dark")
    for k, c in enumerate(("sky", "safety", "hull_shade")):
        u = 5.08 + k * 0.22
        b.line([(u, 4.72, -0.055), (u, 0.91 + k * 0.22, -0.055), (6.30, 0.91 + k * 0.22, -0.055), (6.30, 0.91 + k * 0.22, -0.18)] if k == 0 else
               [(u, 4.72, -0.055), (u, 0.91 + k * 0.22, -0.055), (6.30, 0.91 + k * 0.22, -0.055)], 0.05, c, 0.16, 8, 1)
        for y in (3.4, 2.1):
            b.lathe((u, y, -0.055), Y, [(0, 0), (0.075, 0), (0.075, 0.06), (0, 0.06)], "graphite", 8)
            b.span((u - 0.03, u + 0.03), (y + 0.01, y + 0.05), (-0.19, -0.06), "graphite")
    b.lathe((6.02, 1.95, -0.075), Y, [(0, 0), (0.11, 0.02), (0.145, 0.09), (0.145, 1.32), (0.11, 1.40), (0, 1.42)], "petrol", 16, lv=1)
    for y in (2.2, 3.05):
        b.lathe((6.02, y, -0.075), Y, [(0, 0), (0.153, 0), (0.153, 0.07), (0, 0.07)], "graphite", 16)
        b.span((5.95, 6.09), (y + 0.015, y + 0.055), (-0.19, -0.08), "graphite")
    b.line([(6.02, 3.34, -0.075), (6.02, 3.72, -0.075), (5.52, 3.72, -0.055)], 0.03, "chrome", 0.1, 6)


def right(r, p):
    b = wall(p, "right")
    fan_u, fan_v, fan_r = -3.95, 2.95, 0.72
    win = [(0.58, 2.62, 1.70, 3.52), (3.18, 5.20, 1.10, 3.52)]
    hole = (fan_u - 0.76, fan_u + 0.76, fan_v - 0.76, fan_v + 0.76)
    b.sheet((-5.80, 5.80), (0, 4.55), SKIN, [grown(w, -0.03) for w in win] + [hole], "hull_dark", lv=2)
    lining(b, (-5.70, 5.70), [grown(w, -0.03) for w in win] + [hole])
    plinth(b, -5.42, 5.42)
    for u in SIDE_FRAMES:
        column(b, u)
        if r.lod < 2 and u != 0.3:
            inner_frame(b, u)
    battens(b, (-5.05, -2.75, -1.35, 0.35))
    # wall fan: square plate with a round duct, guard outside
    b.holed((fan_u - 0.92, fan_u + 0.92), (fan_v - 0.92, fan_v + 0.92), (-0.18, -0.06), (fan_u, fan_v), fan_r + 0.03, "graphite", 28, lv=2 if r.lod == 2 else 1)
    b.holed((fan_u - 0.86, fan_u + 0.86), (fan_v - 0.86, fan_v + 0.86), (-0.325, -0.27), (fan_u, fan_v), fan_r + 0.03, "graphite", 28, lv=1)
    b.ring((fan_u, fan_v, 0), Z, fan_r - 0.012, fan_r + 0.075, -0.315, -0.02, "safety", 28, lv=2)
    b.lathe((fan_u, fan_v, 0), Z, [(0, -0.055), (0.16, -0.055), (0.16, -0.01), (0, 0.005)], "graphite", 14)
    for q in (0.34, 0.53):
        b.ring((fan_u, fan_v, 0), Z, q, q + 0.02, -0.048, -0.020, "iron", 20)
    for k in range(3):
        b.box((fan_u, fan_v, -0.034), (2 * fan_r + 0.06, 0.03, 0.020), "iron", rot=(0, 0, 30 + k * 60))
    b.span((fan_u - 0.05, fan_u + 0.05), (fan_v - fan_r - 0.03, fan_v + fan_r + 0.03), (-0.312, -0.285), "graphite", lv=0)
    clad(b, (-5.42, -2.47), (0.42, 2.00))
    band(b, (-5.42, -2.47), 2.02)
    clad(b, (-5.42, fan_u - 0.90), (2.04, 4.46))
    clad(b, (fan_u + 0.90, -2.47), (2.04, 4.46))
    clad(b, (fan_u - 0.89, fan_u + 0.89), (3.85, 4.46))
    b.plate_sign((-4.75, -3.15), (0.85, 1.60), (-0.17, -0.06), "petrol_dark")
    g = b.sub(Matrix.Translation((-3.95, 1.225, -0.06)))
    pictogram(g, 0.57)
    # power niche: switch boxes with a rising cable duct
    clad(b, (-2.12, 0.12), (0.42, 4.46), "hull_dark")
    b.span((-1.98, -1.02), (0.70, 2.55), (-0.18, 0.0), "hull_shade", 0.015, lv=2)
    b.span((-1.515, -1.485), (0.76, 2.49), (-0.05, 0.004), "graphite_dark")
    for s in (-1, 1):
        c = -1.5 + s * 0.25
        b.vent((c - 0.17, c + 0.17), (0.86, 1.22), (-0.03, 0.022), 5)
        b.span((-1.5 + s * 0.06 - 0.014, -1.5 + s * 0.06 + 0.014), (1.50, 1.82), (-0.02, 0.035), "chrome")
        b.span((c - 0.12, c + 0.12), (2.18, 2.34), (-0.02, 0.012), "glow_amber" if s < 0 else "glow_cyan")
    b.plate([(-1.36, 1.86), (-1.14, 1.86), (-1.25, 2.05)], -0.02, 0.012, "hazard")
    b.span((-1.66, -1.34), (2.49, 4.50), (-0.18, -0.065), "graphite", lv=1)
    for y in (2.9, 3.5, 4.1):
        b.span((-1.70, -1.30), (y - 0.03, y + 0.03), (-0.185, -0.05), "safety")
    for k in range(3):                                          # gas bottles in clamps
        u = -0.74 + k * 0.30
        b.lathe((u, 0.40, -0.08), Y, [(0, 0), (0.115, 0), (0.115, 1.55), (0.06, 1.68), (0.05, 1.78), (0, 1.78)], ("safety", "sky", "red")[k], 12, lv=2)
        b.line([(u, 2.15, -0.08), (u, 2.62 + k * 0.10, -0.08), (-1.40, 2.62 + k * 0.10, -0.08)], 0.02, "chrome", 0.08, 6)
    for y in (0.95, 1.65):
        b.span((-0.90, 0.02), (y, y + 0.06), (-0.10, 0.047), "graphite")
    # windows of the console and office strip
    for i, (a, c, v0, v1) in enumerate(win):
        e0, e1 = a - 0.10, c + (0.10 if i == 0 else 0.22)
        clad(b, (e0, e1), (0.42, v0 + 0.02))
        clad(b, (e0, e1), (v1 - 0.02, 4.46))
        b.sash((a - 0.03, c + 0.03), (v0 - 0.03, v1 + 0.03), (-0.331, -0.06), 4, 3 if i == 0 else 4, panes=PANES[i::2], depth=-0.1855)
        wall_lamp(b, (a + c) / 2, 4.02)
    b.span((1.10, 2.10), (0.70, 1.35), (-0.17, -0.06), "graphite")
    b.vent((1.16, 2.04), (0.76, 1.29), (-0.08, -0.04), 6)


def left(r, p):
    """Gate side: the portal is a box around the stack of the raised slats."""
    b = wall(p, "left")
    z0, z1, h = GATE
    win = (3.34, 5.16, 1.10, 3.52)
    slot = (z0 - 0.10, z1 + 0.10, -1.0, 4.44)
    b.sheet((-5.80, 5.80), (0, 4.55), SKIN, [slot, grown(win, -0.03)], "hull_dark", lv=2)
    if r.lod < 2:
        b.sheet((-5.70, 5.70), (FL - 0.03, 4.52), (-0.325, -0.297), [(z0, z1, -1.0, h + 0.012), grown(win, -0.03)], "hull", lv=1)
        for u0, u1, hs in ((-5.68, z0 - 0.13, []), (z1 + 0.13, 5.68, [grown(win, -0.03)])):
            b.sheet((u0, u1), (FL - 0.02, 1.10), (-0.336, -0.29), [grown(q, 0.006) for q in hs], "graphite", lv=1)
            b.sheet((u0 + 0.006, u1 - 0.006), (1.08, 1.15), (-0.346, -0.294), [grown(q, 0.012) for q in hs], "safety", lv=1)
        # inside of the jambs and of the header
        for s, u in ((-1, z0), (1, z1)):
            b.span((u + s * 0.095 - 0.012, u + s * 0.095 + 0.012), (0.0, 4.46), (-0.31, -0.02), "graphite_dark", lv=1)
            b.span(tuple(sorted((u + s * 0.003, u + s * 0.11))), (FL - 0.02, h + 0.10), (-0.342, -0.31), "safety", lv=1)
        b.span((z0 - 0.107, z1 + 0.107), (h + 0.003, h + 0.103), (-0.340, -0.31), "safety", lv=1)
        b.span((z0 - 0.10, z1 + 0.10), (4.425, 4.455), (-0.31, -0.02), "graphite_dark", lv=1)
    plinth(b, 3.06, 5.42)
    mid = (z0 + z1) / 2
    z0, z1, h = z0 - 0.015, z1 + 0.015, h + 0.015                       # nothing of the portal reaches into the clear opening
    arch = [(z0 - 1.00, 0), (z0, 0), (z0, h), (z1, h), (z1, 0), (z1 + 1.00, 0), (z1 + 1.00, 4.45), (z1 + 0.45, 5.0), (mid + 1.9, 5.0), (mid + 1.6, 5.34),
            (mid - 1.6, 5.34), (mid - 1.9, 5.0), (z0 - 0.45, 5.0), (z0 - 1.00, 4.45)]
    b.plate(arch, -0.032, 0.022, "hull_shade", 0.015, lv=2)
    # deep flanks of the portal: they carry the front plate and close it to the wall and the roof
    for s, u in ((-1, z0), (1, z1)):
        b.span(tuple(sorted((u + s * 0.93, u + s * 0.985))), (0, 4.43), (-0.20, 0.0), "graphite", lv=2)
        c = u + s * 0.52
        b.plate(cut_rect(c - 0.27, c + 0.27, 0.0, 4.05, 0.10, "cd"), 0.0, 0.040, "graphite", 0.012, lv=2)
        b.hazard((c, 0.98, 0.044), (1.70, 0.36, 0.024), 6, rot=(0, 0, 90), lv=0)
        b.glow((c - 0.05, c + 0.05), (2.15, 3.55), (0.02, 0.066), "glow_cyan", lv=2)
        for y in (0.06, 1.94, 3.80):
            for e in (-1, 1):
                b.screw((c + e * 0.21, y if y > 0.1 else 0.10, 0.040), Z, 0.022)
        # floodlights on the shoulders
        q = b.sub(Matrix.Translation((mid + s * 2.42, 4.62, 0.0)))
        q.box((0, 0, 0.02), (0.62, 0.32, 0.08), "graphite", bevel=0.02, lv=1)
        for e in (-1, 1):
            q.box((e * 0.145, 0, 0.055), (0.24, 0.22, 0.02), "glow_warm", lv=1)
    a, c, e = z0 + 0.008, z1 - 0.008, h - 0.008
    lip = [(z0 - 0.17, 0.004), (a, 0.004), (a, e), (c, e), (c, 0.004), (z1 + 0.17, 0.004), (z1 + 0.17, h + 0.05), (z1 + 0.05, h + 0.17), (z0 - 0.05, h + 0.17), (z0 - 0.17, h + 0.05)]
    b.plate(lip, -0.010, 0.060, "safety", 0.012, lv=2)
    b.span((mid - 1.55, mid + 1.55), (4.6, 5.30), (-0.42, -0.01), "graphite", lv=1)                     # box behind the crest
    b.plate(cut_rect(mid - 1.42, mid + 1.42, 4.08, 5.22, 0.16), 0.0, 0.040, "petrol_dark", 0.012, lv=2)
    b.glow((mid - 1.20, mid + 1.20), (4.20, 4.25), (0.02, 0.062), "glow_cyan", lv=1)
    if r.lod == 2:
        b.span((mid - 0.70, mid + 0.75), (4.52, 4.90), (0.02, 0.055), "hull", lv=2)
    pictogram(b.sub(Matrix.Translation((mid + 0.02, 4.70, 0.040))), 1.0)
    # window bay beside the gate
    a, c, v0, v1 = win
    clad(b, (3.06, 5.42), (0.42, v0 + 0.02))
    clad(b, (3.06, 5.42), (v1 - 0.02, 4.46))
    clad(b, (3.06, a - 0.01), (v0 + 0.02, v1 - 0.02), pitch=0.2)
    clad(b, (c + 0.01, 5.42), (v0 + 0.02, v1 - 0.02), pitch=0.2)
    b.sash((a - 0.03, c + 0.03), (v0 - 0.03, v1 + 0.03), (-0.352, -0.06), 4, 4, panes=PANES[::2], depth=-0.1855)
    wall_lamp(b, (a + c) / 2, 4.02)
    clad(b, (-5.42, -5.02), (0.42, 4.46), pitch=0.2)
    plinth(b, -5.42, -5.02)


# ------------------------------------------------------------------ gate and door
def gate(r, hall):
    """Five sectional slats, each hung in the one above it, plus the beacons on the shoulders of the portal."""
    z0, z1, h = GATE
    mid = (z0 + z1) / 2
    above = hall
    for i in reversed(range(SLATS)):
        y0, x = FL + i * SLAT, -6.93 + i * 0.048
        part = above = moving(r, f"Tor{i}", (x, y0, mid), above, "Slide", Y, SLAT_RISE, "gate",
                              "gate opens as a telescope: each slat rises 0.72 m in front of the slat above it (Tor4 hangs in the hall)", 3)
        if r.lod == 0:
            r.motion[f"Tor{i}"]["delay"] = 0.2
        s = across(part, x)
        lo, hi = y0 + 0.006, y0 + SLAT + (0.022 if i < SLATS - 1 else 0.03)
        base = "hull_dark" if i % 2 else "hull_shade"
        s.span((z0 - 0.06, z1 + 0.06), (lo, hi), (-0.013, 0.013), base, lv=2)
        n = 6
        for face in (-1, 1):
            def w(d, foot=0.006):
                return tuple(sorted((face * foot, face * d)))
            s.span((z0 + 0.01, z1 - 0.01), (y0 + 0.02, y0 + 0.075), w(0.0195), "safety" if i else "graphite", lv=2 if face < 0 else 0)
            for k in range(n):
                u0 = z0 + (z1 - z0) * k / n + 0.05
                u1 = z0 + (z1 - z0) * (k + 1) / n - 0.05
                if i == 2:                                      # light band
                    s.span((u0, u1), (y0 + 0.17, y0 + SLAT - 0.15), w(0.0175), "graphite_dark", lv=2 if face < 0 else 0)
                    s.span((u0 + 0.05, u1 - 0.05), (y0 + 0.22, y0 + SLAT - 0.20), w(0.0205, 0.0095), "glow_cyan" if k in (0, n - 1) else "glass", lv=0)
                elif i:
                    for j in range(2):                          # pressed ribs
                        v = y0 + 0.17 + j * 0.25
                        s.plate(cut_rect(u0, u1, v, v + 0.17, 0.04), *w(0.0175), "graphite" if j else base, lv=0)
            if i == 0:
                for k in range(12):
                    u = z0 + 0.06 + k * 0.49
                    s.plate([(u, y0 + 0.14), (u + 0.22, y0 + 0.14), (u + 0.44, y0 + 0.60), (u + 0.22, y0 + 0.60)], *w(0.0175), "hazard", lv=(2 if k % 2 else 1) if face < 0 else 0)
    for i, z in enumerate((z0 - 0.42, z1 + 0.42)):
        beacon(r, hall, f"Warnleuchte{i}", (-6.80, 4.98, z))


def beacon(r, body, name, foot, up=1):
    """Rotating reflector under a cage; `up` = -1 hangs it from a ceiling."""
    x, y, z = foot
    b = Form(body)
    axis = (0, up, 0)
    b.lathe((x, y, z), axis, [(0, -0.10), (0.13, -0.10), (0.13, 0.03), (0.10, 0.05), (0, 0.05)], "graphite", 14, lv=1)
    b.lathe((x, y, z), axis, [(0, 0.0), (0.145, 0.0), (0.145, 0.022), (0, 0.022)], "safety", 14)
    for a, top in ((45, 0.335), (135, 0.312)):                  # two hoops cross one above the other
        c, s = 0.122 * math.cos(math.radians(a)), 0.122 * math.sin(math.radians(a))
        b.line([(x + c, y + up * 0.02, z + s), (x + c, y + up * top, z + s), (x - c, y + up * top, z - s), (x - c, y + up * 0.02, z - s)], 0.008, "iron", 0.06, 5)
    part = moving(r, name, (x, y + up * 0.06, z), body, "Spin", Y, 180, "gate", "beacon turns while the gate is wanted open", 3)
    q = Form(part)
    q.lathe((x, y, z), axis, [(0, 0.058), (0.062, 0.058), (0.068, 0.22), (0.04, 0.26), (0, 0.265)], "glow_amber", 10, lv=2)
    arc = [polar(x, z, 0.10, a) for a in range(-70, 71, 28)] + [polar(x, z, 0.088, a) for a in range(70, -71, -28)]
    plan(part, y).plate(arc, *sorted((up * 0.075, up * 0.24)), "chrome", lv=0)
    plan(part, y).plate(cut_rect(x, x + 0.093, z - 0.012, z + 0.012), *sorted((up * 0.081, up * 0.097)), "iron", lv=0)


def door_leaves(r, hall):
    x0, x1, top = DOOR
    mid = (x0 + x1) / 2
    for name, s in (("Tuer_L", -1), ("Tuer_R", 1)):
        part = moving(r, name, (mid + s * 0.35, FL, 5.82), hall, "Slide", X, s * 0.67, "door", "leaf slides into the wall when a player comes near", 6)
        b = Form(part)
        a, c = sorted((mid + s * 0.004, mid + s * 0.735))
        b.span((a, c), (FL + 0.008, top + 0.055), (5.80, 5.84), "hull_dark", lv=2)
        o, e = sorted((mid + s * 0.10, mid + s * 0.61))
        for d in (1, -1):
            def w(t, foot=0.010):
                return tuple(sorted((5.82 + d * foot, 5.82 + d * t)))
            b.span((o, e), (0.22, 1.02), w(0.030), "hull_shade", lv=1 if d > 0 else 0)
            b.span((o + 0.05, e - 0.05), (0.30, 0.50), w(0.036, 0.014), "graphite")
            b.span((o, e), (1.10, 1.18), w(0.034), "safety", lv=1 if d > 0 else 0)
            b.span((o, e), (1.28, 2.42), w(0.028), "graphite_dark", lv=1 if d > 0 else 0)
            b.span((o + 0.05, e - 0.05), (1.34, 2.36), w(0.033, 0.014), "glass")
            b.plate([(o + 0.10, 1.55), (o + 0.15, 1.55), (o + 0.33, 2.10), (o + 0.28, 2.10)], *w(0.039, 0.018), "glint")
            u = mid + s * 0.05
            b.span((u - 0.017, u + 0.017), (0.9, 1.7), w(0.028), "glow_cyan")


def wall_fan(r, hall):
    u, v = -3.95, 2.95
    part = moving(r, "Luefter2", (6.80, v, u), hall, "Spin", X, 240, "working", "wall fan draws the welding fumes out while an order is built", 1)
    Form(part).fan((6.80, v, u), X, 0.69, 7, "hull_shade", "safety", 0.10, lv=1)
    if r.lod == 2:
        Form(part).lathe((6.80, v, u), X, [(0, -0.02), (0.70, -0.02), (0.70, 0.02), (0, 0.02)], "graphite_dark", 12, lv=2)
