"""g01 Fahrzeugwerkstatt (Building_Workshop): walk-in hall 14 x 12 m, the pilot of the detailed buildings.

Unity space, metres, +z = front (pedestrian door), gate in the -x wall. Every fixed dimension follows
Assets/_Game/Buildings/WorkshopLayout.cs: walls 0.3 m, clear height 4.5 m, gate z -4..2 x 3.6 m, door x 3.8..5.2 x 2.6 m,
bay x -6.7..1.3 / z -4..2, footpath z 3.7..5.7. Nothing visible enters these volumes in the rest pose (CLEAR).

Outside: grey armour between graphite pilasters, orange collars, a portal around the gate, two meshing gears above the door, a glazed
lantern over the bay, fans, solar panels and aerials on the roof. Inside: bay with a flush turntable, gantry crane, two welding
arms, tool wall and benches along the back, spare part shelves, tool carousel, compressor, console with hologram.

Rest pose = gate and door closed, crane parked at the inner end with its hoist drawn up into the lantern, arms folded up beside
the bay. Every moving part is declared with r.moving(...): move kind, axis, amount and the signal that suits it.
"""
import math

from mathutils import Matrix, Vector

from gebaeude_kit import (PLAN, Pen, X, Y, Z, axis_frame, bone_frame, cut_rect, gear_outline, outline, trs, wall_pen)
import pump_kit as P

NAME = "Building_Workshop"
DESCRIPTION = ("Fahrzeugwerkstatt 14 x 12 m: Segmenttor 6,0 x 3,6 m in der -x-Wand, Schiebetuer 1,4 x 2,6 m vorn, Innenbucht 8 x 6 m mit "
               "Drehteller, Laufkran mit Teleskophub, zwei Schweissarme, Werkzeugkarussell, Pult mit Hologramm. Bewegte Teile siehe moving.")
SIZE = 14.0
FOOTPRINT = (14.0, 12.0)
HEIGHT = 5.4
LEVELS = 0
PARTS = ()
NO_PORT = True
ANCHORS = ("Bucht", "Ausgabe")
AO_REACH = 0.8

HX, HZ, H, FL = 7.0, 6.0, 4.5, 0.08
GATE = (-4.0, 2.0, 3.6)                       # z from, z to, clear height
DOOR = (3.8, 5.2, 2.6)                        # x from, x to, clear height
BAY = (-2.7, -1.0)                            # x, z of the turntable
LANTERN = (-5.9, 0.9, -3.3, 1.3)              # roof opening x0, x1, z0, z1
SLATS = 5
SLAT = (GATE[2] - FL) / SLATS
SLAT_RISE = 0.72                    # each slat inside the one above: the top one clears the opening, the lowest ends 0.06 m higher

CLEAR = (
    ("bay", (-6.69, FL + 0.03, -3.99), (1.29, 3.6, 1.99), ()),
    ("footpath", (-6.6, FL + 0.03, 3.72), (6.6, 3.6, 5.62), ()),
    ("door", (3.81, FL + 0.03, 5.6), (5.19, 2.59, 6.2), ("Tuer_L", "Tuer_R")),
    ("gate", (-7.2, FL + 0.03, -3.99), (-6.6, 3.59, 1.99), tuple(f"Tor{i}" for i in range(SLATS))),
    ("way from the path into the bay", (-4.4, FL + 0.03, 1.9), (1.2, 3.6, 3.8), ()),
    ("place in front of the console", (3.55, FL + 0.03, 0.95), (5.45, 2.2, 3.8), ()),
    ("head room", (-6.5, 3.0, -4.0), (1.3, 3.6, 5.6), ()),
)
# Door and gate have no collider by design; the hologram is light, not a body.
UNCOVERED_OK = ("Tuer_L", "Tuer_R", "Hologramm", "Hologrammring") + tuple(f"Tor{i}" for i in range(SLATS))

VIEWS = (
    ("vorne", (-13.5, 6.4, 16.5), (-0.3, 2.1, 0.3), 36, (2.6, 0, 7.6, 200)),
    ("tor", (-18.5, 3.6, -1.2), (0, 2.3, -0.6), 36, (-8.3, 0, 3.4, 250)),
    ("hinten", (14.5, 7.2, -14.5), (0.2, 2.0, -0.2), 36, (4.0, 0, -8.0, 20)),
    ("innen_tuer", (4.6, 1.75, 5.6), (-2.2, 1.45, -2.6), 72, (-4.6, 0.08, 3.6, 120)),
    ("innen_bucht", (2.3, 1.9, 3.4), (-5.2, 1.5, -2.4), 72, None),
    ("innen_pult", (2.0, 1.8, 4.6), (5.6, 1.35, -1.2), 66, (4.5, 0.08, 1.9, 180)),
    ("innen_hinten", (-5.6, 1.8, 3.9), (1.6, 1.5, -4.8), 70, None),
    ("dach", (-9.5, 14.5, 11.0), (0.2, 4.2, 0), 38, None),
    ("tuer", (1.2, 2.6, 12.5), (4.2, 2.5, 6.0), 40, (2.9, 0, 7.2, 160)),
    ("rechts", (16.5, 4.2, 3.5), (0, 2.2, -0.4), 36, (8.2, 0, 2.0, 60)),
)
WORK_VIEWS = (
    ("tor", (-15.0, 3.2, 5.5), (-1.5, 1.7, -0.9), 38, (-8.6, 0, 3.6, 250)),
    ("innen", (1.0, 2.0, 4.9), (-3.4, 1.35, -1.6), 72, None),
    ("vorne", (-10.5, 5.0, 16.0), (0.2, 2.2, 0.3), 36, (4.5, 0, 7.4, 180)),
)


def plan(part, y=0.0, inside=False):
    """Pen with u = x, v = z, w = height above y."""
    return Pen(part, Matrix.Translation((0, y, 0)) @ PLAN, inside)


def side(part, x=0.0, inside=False):
    """Pen with u = z, v = y, w = x measured from x."""
    return Pen(part, bone_frame((x, 0, 0), Z, Y, X), inside)


# ------------------------------------------------------------------ floor
def floor(r):
    p = r.part("Boden")
    b, top = Pen(p), plan(p)
    b.box((0, 0.012, 0), (13.96, 0.064, 11.96), "graphite_dark", bevel=0, lv=2)
    cx, cz = BAY
    xs = (-6.7, -5.8, cx - 2.2, cx - 1.1, cx, cx + 1.1, cx + 2.2, 0.4, 1.3, 2.38, 3.46, 4.54, 5.62, 6.7)
    zs = (-5.7, -4.85, -4.0, cz - 2.2, cz - 1.1, cz, cz + 1.1, cz + 2.2, 2.0, 2.85, 3.7, 4.7, 5.7)
    if r.lod == 2:
        b.box((0, FL - 0.02, 0), (13.4, 0.04, 11.4), "floor", bevel=0, lv=2)
    else:
        for x0, x1 in zip(xs, xs[1:]):
            for z0, z1 in zip(zs, zs[1:]):
                x, z = (x0 + x1) / 2, (z0 + z1) / 2
                if abs(x - cx) < 2.2 and abs(z - cz) < 2.2:
                    continue
                bay = x < 1.3 and -4 < z < 2
                path = z > 3.7 or (3.46 < x < 5.62 and z > 0.4)
                color = "floor_dark" if bay else "floor_light" if path else "floor"
                verts, faces = P.K.geo_frustum((x1 - x0, z1 - z0), (x1 - x0 - 0.028, z1 - z0 - 0.028), 0.014)
                b.put((verts, faces), trs((x, FL - 0.014, z)), color, 0, lv=1)
        top.holed((cx - 2.2, cx + 2.2), (cz - 2.2, cz + 2.2), (0.045, FL), (cx, cz), 2.06, "graphite", 48, lv=1)
    # turntable surround
    b.ring((cx, 0, cz), Y, 2.055, 2.15, 0.05, FL + 0.010, "safety", 48, 0.004, lv=1)
    for sx in (-1, 1):
        for sz in (-1, 1):
            top.plate([(cx + sx * 2.12, cz + sz * 2.12), (cx + sx * 2.12, cz + sz * 1.45), (cx + sx * 1.45, cz + sz * 2.12)], FL, FL + 0.007, "hazard", 0, lv=1)
            b.screw((cx + sx * 1.98, FL + 0.006, cz + sz * 1.98), Y, 0.035)
    # bay outline: hazard dashes, arrows out of the gate, light line along the footpath
    for z in (-3.88, 1.88):
        for i in range(14):
            x = -6.42 + i * 0.57
            top.plate([(x - 0.2, z - 0.07), (x + 0.08, z - 0.07), (x + 0.2, z + 0.07), (x - 0.08, z + 0.07)], FL, FL + 0.007, "hazard", 0, lv=1)
    for i in range(10):
        z = -3.62 + i * 0.58
        top.plate([(1.12, z - 0.14), (1.26, z - 0.02), (1.26, z + 0.22), (1.12, z + 0.1)], FL, FL + 0.007, "hazard", 0, lv=1)
    for i in range(3):
        x = -6.45 + i * 0.42
        top.plate([(x, cz), (x + 0.5, cz + 0.62), (x + 0.72, cz + 0.62), (x + 0.22, cz), (x + 0.72, cz - 0.62), (x + 0.5, cz - 0.62)], FL, FL + 0.007, "safety", 0, lv=1)
    b.box((-0.3, FL + 0.002, 3.66), (12.5, 0.012, 0.05), "glow_cyan", bevel=0, lv=1)
    for s in (-1, 1):
        b.box((-0.3, FL + 0.001, 3.66 + s * 0.06), (12.5, 0.010, 0.05), "petrol", bevel=0, lv=1)
    # drains beside the bay, door mat, thresholds
    for x, z in ((-1.6, 2.45), (2.0, -1.3)):
        b.box((x, FL, z), (0.7, 0.012, 0.3), "graphite_dark", bevel=0, lv=0)
        for i in range(7):
            b.box((x - 0.27 + i * 0.09, FL + 0.007, z), (0.04, 0.012, 0.26), "iron", bevel=0, lv=0)
    b.box((4.5, FL + 0.002, 5.15), (1.5, 0.016, 0.8), "hose", bevel=0, lv=1)
    for i in range(9):
        b.box((4.5, FL + 0.012, 4.83 + i * 0.08), (1.38, 0.012, 0.035), "petrol_dark", bevel=0, lv=0)
    b.box((4.5, 0.04, 5.86), (1.4, 0.078, 0.32), "hull_dark", bevel=0.01, lv=1)
    b.box((-6.86, 0.04, -1.0), (0.34, 0.078, 6.0), "hull_dark", bevel=0.01, lv=1)
    for i in range(12):
        b.box((-6.86, FL, -3.72 + i * 0.5), (0.2, 0.012, 0.2), "hazard", rot=(0, 45, 0), bevel=0, lv=0)
    r.anchor("Bucht", (cx, FL, cz), p)
    r.anchor("Ausgabe", (-HX - 3.0, 0, cz), p)
    r.anchor("Bedienpult", (4.5, FL, 0.5), p)

    ring = r.moving("Drehring", (cx, FL, cz), p, "Spin", Y, -30, "power", "light ring in the floor circles slowly against the turntable")
    q = Pen(ring)
    q.ring((cx, 0, cz), Y, 1.73, 2.035, 0.048, FL, "hull_dark", 48, 0.006, lv=2)
    for k in range(12):
        a = math.radians(k * 30)
        m = trs((cx + 1.885 * math.cos(a), FL + 0.002, cz + 1.885 * math.sin(a)), (0, -k * 30, 0))
        q.sub(m).box((0, 0, 0), (0.1, 0.012, 0.5), "glow_cyan" if k % 3 else "glow_amber", bevel=0, lv=1)
    disc = r.moving("Drehteller", (cx, FL, cz), p, "Spin", Y, 15, "working", "turns the vehicle under the welding arms; ease back to 0 for the exit")
    q = Pen(disc)
    q.lathe((cx, 0, cz), Y, [(1.705, 0.046), (1.705, FL - 0.008), (1.695, FL), (1.1, FL), (1.08, FL - 0.012), (1.06, FL), (0, FL)], "floor", 48, lv=2)
    for k in range(8):
        m = trs((cx, FL + 0.003, cz), (0, 22.5 + k * 45, 0))
        q.sub(m).box((1.4, 0, 0), (0.5, 0.012, 0.2), "hose", bevel=0, lv=1)
        q.sub(m).box((0.74, 0, 0), (0.4, 0.010, 0.1), "hull_shade", bevel=0, lv=0)
    for k in range(2):
        a0 = 180 * k - 22
        arc = [(cx + rr * math.cos(math.radians(a)), cz + rr * math.sin(math.radians(a))) for rr, rng in
               ((1.02, range(a0, a0 + 45, 9)), (0.9, range(a0 + 36, a0 - 9, -9))) for a in rng]
        plan(disc).plate(arc, FL, FL + 0.008, "safety", 0, lv=0)
    q.lathe((cx, 0, cz), Y, [(0.2, FL), (0.2, FL + 0.006), (0, FL + 0.008)], "safety", 20, lv=1)
    q.screws((cx, FL, cz), Y, 0.29, 8, 0.03)
    return p


# ------------------------------------------------------------------ walls
def pilaster(b, u, top=4.5, strip=True):
    """Graphite column with orange collars and a light strip."""
    b.plate(cut_rect(u - 0.17, u + 0.17, 0, top, 0.0), -0.14, 0.045, "graphite", 0.03, lv=2)
    b.span((u - 0.23, u + 0.23), (0, 0.62), (-0.14, 0.068), "graphite_dark", 0.03, lv=1)
    b.span((u - 0.21, u + 0.21), (0.66, 0.84), (-0.14, 0.066), "safety", 0.025, lv=1)
    b.span((u - 0.21, u + 0.21), (3.62, 3.80), (-0.14, 0.066), "safety", 0.025, lv=1)
    b.span((u - 0.23, u + 0.23), (3.86, top), (-0.14, 0.058), "hull", 0.03, lv=1)
    if strip:
        b.span((u - 0.06, u + 0.06), (1.9, 3.3), (0.03, 0.052), "graphite_dark", 0.005, lv=0)
        b.span((u - 0.03, u + 0.03), (1.95, 3.25), (0.04, 0.062), "glow_cyan", 0.0, lv=1)
    b.bolts([(u + s * 0.12, 1.15, 0.045) for s in (-1, 1)], Z)
    b.bolts([(u + s * 0.13, 4.2, 0.058) for s in (-1, 1)], Z, 0.02)


def skirt(b, u0, u1, hazard=False):
    """Dark foot of a wall bay."""
    b.panel((u0, u1), (0.0, 0.52), (-0.12, -0.005), "graphite", bevel=0.03, lv=1)
    if hazard:
        b.hazard(((u0 + u1) / 2, 0.27, -0.004), (u1 - u0 - 0.3, 0.2, 0.02), int((u1 - u0) / 0.3), lv=0)
    else:
        b.span((u0 + 0.12, u1 - 0.12), (0.4, 0.44), (-0.02, 0.006), "safety", 0.0, lv=0)


def window_bay(b, u0, u1, v0, v1, kind=0):
    """Wall bay with a window: armour below and above."""
    a0, a1 = u0 + 0.14, u1 - 0.14
    skirt(b, u0, u1)
    b.panel((u0, u1), (0.52, v0), (-0.12, -0.03), "hull", 0.1, "ab" if v0 < 1.6 else "", rivets=True, lv=1)
    for e0, e1 in ((u0, a0), (a1, u1)):
        b.panel((e0, e1), (v0, v1), (-0.12, -0.045), "hull_shade", lv=1)
    b.panel((u0, u1), (v1, 4.46), (-0.12, -0.03), "hull", 0.16, "cd", lv=1)
    b.window((a0, a1), (v0, v1), (-0.285, -0.005), 2, rail=None)
    mid, w = (u0 + u1) / 2, u1 - u0
    y = (v1 + 4.46) / 2
    if 4.46 - v1 > 0.8:
        if kind == 0:
            b.louvre((mid - 0.5, mid + 0.5), (y - 0.2, y + 0.2), (-0.05, 0.0), 6)
        elif kind == 1:
            b.panel((mid - 0.62, mid + 0.62), (y - 0.22, y + 0.22), (-0.04, 0.0), "petrol", 0.09, bevel=0.015, rivets=True, lv=1)
            b.span((mid - 0.35, mid + 0.35), (y - 0.025, y + 0.025), (-0.01, 0.008), "glow_cyan", 0, lv=0)
        else:
            for i in range(3):
                b.span((mid - 0.6, mid + 0.6), (y - 0.2 + i * 0.16, y - 0.12 + i * 0.16), (-0.04, -0.008), "safety" if i == 1 else "hull_dark", 0.01, lv=0)
    if v0 < 1.6:
        y = (0.52 + v0) / 2
        b.span((mid - w * 0.36, mid + w * 0.36), (y - 0.14, y + 0.14), (-0.04, -0.012), "hull_shade", 0.012, lv=0)
        b.span((mid - 0.22, mid + 0.22), (y - 0.04, y + 0.04), (-0.02, 0.0), "safety", 0.01, lv=0)


def corner(b, sx, sz):
    """L-shaped corner armour, outside only (nothing reaches into the hall)."""
    def ring(d, e0, e1):
        pts = [(6.32, 5.76), (6.76, 5.76), (6.76, 5.32), (e0, 5.32), (e0, 5.62 - d), (6.62 - d, e1), (6.32, e1)]
        return [(sx * x, sz * z) for x, z in pts]
    b.plate(ring(0.0, 7.03, 6.03), 0.0, 4.5, "hull", 0.03, lv=2)
    b.plate(ring(-0.03, 7.065, 6.065), 0.0, 0.62, "graphite", 0.03, lv=1)
    for y0, y1 in ((0.66, 0.84), (3.62, 3.80)):
        b.plate(ring(-0.02, 7.055, 6.055), y0, y1, "safety", 0.02, lv=1)
    c = Vector((sx * 6.79, 0, sz * 5.79))
    n = Vector((sx, 0, sz)).normalized()
    f = Pen(b.p, axis_frame(c, n))
    f.box((0, 2.2, 0.085), (0.26, 1.9, 0.05), "graphite_dark", bevel=0.01, lv=1)
    f.box((0, 2.2, 0.112), (0.07, 1.75, 0.02), "glow_cyan", bevel=0, lv=1)
    for y in (1.1, 3.3):
        f.screw((0, y, 0.049), Z, 0.024)


def lining(b, cuts, holes, upper="lining"):
    """Inner cladding: petrol wainscot, orange rail, light upper panels."""
    g = 0.008
    for u0, u1 in zip(cuts, cuts[1:]):
        b.core((u0 + g, u1 - g), (FL, 1.12), (-0.302, -0.26), holes, "petrol")
        b.core((u0 + g, u1 - g), (1.20, 2.94), (-0.300, -0.26), holes, upper)
        b.core((u0 + g, u1 - g), (2.96, 4.5), (-0.300, -0.26), holes, "lining_shade")
    b.core((cuts[0], cuts[-1]), (1.12, 1.20), (-0.325, -0.26), holes, "safety", lv=1)
    b.core((cuts[0], cuts[-1]), (FL, 0.22), (-0.32, -0.26), holes, "graphite", lv=1)


def far_foot(b, half, gap=None):
    """Level 2 only: dark foot of a wall (the panels that show it close up are gone); `gap` = opening to leave free."""
    if b.lod == 2:
        for u0, u1 in ((-half, gap[0]), (gap[1], half)) if gap else ((-half, half),):
            b.span((u0, u1), (0, 0.55), (-0.1, -0.01), "graphite", 0, lv=2)


def walls(r):
    p = r.part("Halle")
    slab, skin = ((-0.27, -0.03), "hull") if r.lod == 2 else ((-0.27, -0.11), "graphite_dark")
    # ---- front: four windows, door portal
    b = wall_pen(p, "front", HZ)
    bays = ((-6.32, -4.07), (-3.73, -1.67), (-1.33, 0.73), (1.07, 3.2))
    win = [(a + 0.16, c - 0.16, 1.2, 3.3) for a, c in bays]
    door = (DOOR[0], DOOR[1], -1, DOOR[2])
    b.core((-6.7, 6.7), (0, 4.5), slab, win + [door], skin)
    far_foot(b, 6.3, (3.2, 5.8))
    lining(b, (-6.7, -3.9, -1.5, 0.9, 3.5, 5.5, 6.7), [(a - 0.02, c + 0.02, v0 - 0.02, v1 + 0.02) for a, c, v0, v1 in win] + [door])
    for i, (a, c) in enumerate(bays):
        window_bay(b, a, c, 1.2, 3.3, (1, 0, 2, 1)[i])
    for u in (-3.9, -1.5, 0.9):
        pilaster(b, u)
    b.panel((5.78, 6.34), (0.0, 0.52), (-0.12, -0.005), "graphite", bevel=0.03, lv=1)
    b.panel((5.78, 6.34), (0.52, 3.3), (-0.12, -0.03), "hull", lv=1)
    b.panel((3.2, 6.34), (3.3, 4.5), (-0.12, -0.04), "petrol", lv=1)
    # door portal with cut corners
    x0, x1, top = DOOR
    x0, x1, top = x0 - 0.015, x1 + 0.015, top + 0.015
    arch = [(3.24, 0), (x0, 0), (x0, top), (x1, top), (x1, 0), (5.76, 0), (5.76, 2.86), (5.36, 3.26), (3.64, 3.26), (3.24, 2.86)]
    b.plate(arch, -0.31, 0.03, "hull", 0.03, lv=2)
    lip = [(x0 - 0.16, 0), (x0, 0), (x0, top), (x1, top), (x1, 0), (x1 + 0.16, 0), (x1 + 0.16, top + 0.02), (x1 + 0.02, top + 0.16), (x0 - 0.02, top + 0.16), (x0 - 0.16, top + 0.02)]
    b.plate(lip, -0.33, 0.06, "safety", 0.015, lv=1)
    b.span((4.02, 4.98), (2.86, 3.1), (0.0, 0.05), "graphite_dark", 0.02, lv=1)
    b.span((4.08, 4.92), (2.93, 3.03), (0.03, 0.066), "glow_cyan", 0, lv=1)
    for s in (-1, 1):
        c = 4.5 + s * 1.08
        b.hazard((c, 0.75, 0.036), (1.1, 0.2, 0.02), 6, rot=(0, 0, 90), lv=0)
        b.span((c - 0.05, c + 0.05), (1.55, 2.5), (0.02, 0.048), "graphite_dark", 0.01, lv=0)
        b.span((c - 0.022, c + 0.022), (1.6, 2.45), (0.04, 0.058), "glow_warm", 0, lv=0)
    b.span((5.9, 6.2), (1.25, 1.75), (-0.04, 0.03), "graphite", 0.03, lv=0)            # key pad
    b.span((5.95, 6.15), (1.53, 1.69), (0.02, 0.042), "glow_cyan", 0, lv=0)
    for i in range(6):
        b.box((5.98 + (i % 3) * 0.07, 1.33 + (i // 3) * 0.08, 0.034), (0.045, 0.05, 0.02), "hull_shade" if i else "safety", bevel=0.005, lv=0)

    # ---- gate side
    b = wall_pen(p, "left", HX)
    gz0, gz1, gh = GATE
    gate = (gz0, gz1, -1, gh)
    win = (3.2, 5.16, 1.2, 3.3)
    b.core((-5.7, 5.7), (0, 4.5), slab, [gate, win], skin)
    far_foot(b, 5.3, (gz0 - 1.0, gz1 + 1.0))
    lining(b, (-5.7, gz0 - 0.45, gz1 + 0.45, 5.7), [(gz0 - 0.45, gz1 + 0.45, -1, 5), (win[0] - 0.02, win[1] + 0.02, win[2] - 0.02, win[3] + 0.02)])
    window_bay(b, 3.04, 5.32, 1.2, 3.3, 1)
    b.panel((-5.32, -5.0), (0, 4.46), (-0.12, -0.03), "hull", lv=1)

    # ---- back: three high windows, ladder bay, pipe niche
    b = wall_pen(p, "back", HZ)
    bays = ((-6.32, -3.95), (-3.61, -1.43), (-1.09, 1.09))
    win = [(a + 0.16, c - 0.16, 2.95, 4.05) for a, c in bays]
    b.core((-6.7, 6.7), (0, 4.5), slab, win + [(3.98, 6.3, 0.55, 3.9)], skin)
    far_foot(b, 6.3)
    b.core((3.9, 6.4), (0.5, 4.0), (-0.275, -0.24), [], "graphite", lv=2)
    lining(b, (-6.7, -3.78, -1.26, 1.26, 3.78, 6.7), [(a - 0.02, c + 0.02, v0 - 0.02, v1 + 0.02) for a, c, v0, v1 in win])
    for i, (a, c) in enumerate(bays):
        skirt(b, a, c, i == 1)
        b.panel((a, c), (0.52, 1.7), (-0.12, -0.03), "hull", 0.14, "ab", rivets=True, lv=1)
        b.panel((a, c), (1.7, 2.95), (-0.12, -0.04), "hull_shade", lv=1)
        for e0, e1 in ((a, a + 0.14), (c - 0.14, c)):
            b.panel((e0, e1), (2.95, 4.05), (-0.12, -0.045), "hull_shade", lv=1)
        b.panel((a, c), (4.05, 4.5), (-0.12, -0.03), "hull", lv=1)
        b.window((a + 0.14, c - 0.14), (2.95, 4.05), (-0.285, -0.005), 2, cut=0.18)
        m = (a + c) / 2
        if i == 0:
            b.louvre((m - 0.8, m + 0.8), (1.95, 2.7), (-0.05, 0.02), 9, lv=1)
        elif i == 1:
            b.panel((m - 0.75, m + 0.75), (1.95, 2.7), (-0.05, 0.0), "petrol", 0.14, rivets=True, lv=1)
            b.plate(gear_outline(0.2, 0.27, 10), -0.005, 0.02, "hull", 0, lv=0) if False else None
            g = b.sub(Matrix.Translation((m, 2.325, 0)))
            g.plate(gear_outline(0.19, 0.26, 9), -0.005, 0.015, "hull", 0, lv=0)
            g.lathe((0, 0, 0.0), Z, [(0.1, 0.016), (0, 0.022)], "petrol_dark", 16, lv=0)
        else:
            for k in range(3):
                b.span((m - 0.8, m + 0.8), (2.0 + k * 0.24, 2.14 + k * 0.24), (-0.05, -0.005), "safety" if k == 1 else "hull_dark", 0.015, lv=0)
    for u in (-3.78, -1.26, 1.26, 3.78):
        pilaster(b, u)
    # ladder bay
    skirt(b, 1.43, 3.61)
    b.panel((1.43, 3.61), (0.52, 4.5), (-0.12, -0.06), "hull_shade", lv=1)
    b.panel((2.02, 3.02), (0.62, 4.4), (-0.07, -0.045), "graphite", lv=0)
    for s in (-1, 1):
        b.tube((2.52 + s * 0.26, 0.35, 0.035), (2.52 + s * 0.26, 4.95, 0.035), 0.028, "safety", 8, lv=1)
        for y in (0.6, 2.2, 3.8):
            b.box((2.52 + s * 0.26, y, -0.03), (0.06, 0.06, 0.12), "graphite", bevel=0, lv=0)
    for k in range(15):
        b.tube((2.27, 0.5 + k * 0.3, 0.035), (2.77, 0.5 + k * 0.3, 0.035), 0.018, "chrome", 6, chamfer=0, lv=0)
    # niche: pipes, gauge, valve, tank
    b.panel((3.95, 6.32), (0.0, 0.55), (-0.12, -0.005), "graphite", bevel=0.03, lv=1)
    b.panel((3.95, 6.32), (3.9, 4.5), (-0.12, -0.03), "hull", 0.16, "cd", lv=1)
    for k, (u, c) in enumerate(((4.15, "sky"), (4.35, "safety"), (4.55, "hull_shade"))):
        b.hose([(u, 3.95, -0.13), (u, 1.5 - k * 0.2, -0.13), (6.4, 1.5 - k * 0.2, -0.13)], 0.06, c, 0.22, 10, lv=1)
        for y in (3.3, 2.2):
            b.ring((u, y, -0.13), Y, 0.055, 0.085, 0, 0.07, "graphite", 12, lv=0)
        b.ring((5.95, 1.5 - k * 0.2, -0.13), X, 0.055, 0.085, 0, 0.07, "graphite", 12, lv=0)
    b.lathe((5.5, 1.95, -0.16), Y, [(0, 0), (0.16, 0.0), (0.22, 0.08), (0.22, 1.5), (0.16, 1.64), (0, 1.68)], "petrol", 20, lv=1)
    for y in (2.2, 3.2):
        b.ring((5.5, y, -0.16), Y, 0.215, 0.235, 0, 0.1, "safety", 20, lv=1)
    b.span((5.0, 5.2), (2.2, 3.4), (-0.24, -0.08), "graphite", 0.02, lv=0)
    P.gauge(p, tuple(b.at((5.1, 3.05, -0.06))), 0.1, (0, 0, -1))
    P.gauge(p, tuple(b.at((5.1, 2.7, -0.06))), 0.1, (0, 0, -1))
    b.ring((6.0, 2.6, -0.08), Z, 0.1, 0.13, -0.015, 0.015, "red", 16, lv=0)
    b.tube((6.0, 2.6, -0.24), (6.0, 2.6, -0.06), 0.03, "iron", 8, lv=0)
    for a in (0, 60, 120):
        b.box((6.0, 2.6, -0.08), (0.2, 0.025, 0.02), "red", rot=(0, 0, a), bevel=0, lv=0)
    b.hose([(6.0, 3.95, -0.17), (6.0, 2.0, -0.17), (5.72, 2.0, -0.17)], 0.045, "chrome", 0.15, 8, lv=0)

    # ---- right: wall fan, power niche, windows
    b = wall_pen(p, "right", HX)
    fan_u, fan_v, fan_r = -3.95, 2.95, 0.72
    win = [(0.44, 2.56, 2.05, 3.4), (3.1, 5.14, 1.2, 3.3)]
    fan = (fan_u - 0.85, fan_u + 0.85, fan_v - 0.85, fan_v + 0.85)
    niche = (-2.28, -0.02, 0.55, 3.5)
    b.core((-5.7, 5.7), (0, 4.5), slab, win + [fan, niche], skin)
    far_foot(b, 5.3)
    b.core((-2.3, 0.0), (0.5, 3.55), (-0.275, -0.24), [], "graphite", lv=2)
    lining(b, (-5.7, -2.6, 0.15, 2.85, 5.7), [(a - 0.02, c + 0.02, v0 - 0.02, v1 + 0.02) for a, c, v0, v1 in win] + [fan])
    for w0, w1, c in ((-0.302, -0.262, "lining"), (-0.12, -0.02, "hull")):
        b.holed((fan[0], fan[1]), (fan[2], fan[3]), (w0, w1), (fan_u, fan_v), fan_r, c, 32, lv=1)
    b.ring((fan_u, fan_v, 0), Z, fan_r, fan_r + 0.09, -0.32, 0.03, "safety", 32, lv=1)
    for k in range(3):
        b.ring((fan_u, fan_v, 0), Z, 0.2 + k * 0.17, 0.218 + k * 0.17, 0.0, 0.016, "iron", 14, 0, lv=0)
    for k in range(3):
        b.box((fan_u, fan_v, 0.0), (2 * fan_r + 0.06, 0.03, 0.02), "iron", rot=(0, 0, 30 + k * 60), bevel=0, lv=0)
    b.box((fan_u, fan_v, -0.27), (0.12, 2 * fan_r + 0.06, 0.03), "graphite", bevel=0, lv=0)
    skirt(b, -5.32, -2.62)
    b.panel((-5.32, -2.62), (0.52, 2.1), (-0.12, -0.03), "hull", 0.14, "ab", rivets=True, lv=1)
    b.panel((-5.32, fan[0]), (2.1, 3.8), (-0.12, -0.03), "hull", lv=1)
    b.panel((fan[1], -2.62), (2.1, 3.8), (-0.12, -0.03), "hull", lv=1)
    b.panel((-5.32, -2.62), (3.8, 4.5), (-0.12, -0.03), "hull_shade", lv=1)
    b.span((-4.7, -3.2), (1.05, 1.55), (-0.04, -0.01), "hull_shade", 0.015, lv=0)
    b.span((-4.3, -3.6), (1.26, 1.34), (-0.02, 0.0), "safety", 0.01, lv=0)
    for u in (-2.45, 0.15, 2.85):
        pilaster(b, u)
    b.panel((-2.28, -0.02), (0, 0.55), (-0.12, -0.005), "graphite", bevel=0.03, lv=1)
    b.panel((-2.28, -0.02), (3.5, 4.5), (-0.12, -0.03), "hull", 0.16, "cd", lv=1)
    b.span((-2.2, -1.2), (0.6, 2.5), (-0.24, -0.03), "petrol", 0.03, lv=1)                 # switch box
    b.span((-1.71, -1.69), (0.66, 2.44), (-0.04, -0.024), "graphite_dark", 0, lv=0)
    for s in (-1, 1):
        b.span((-1.7 + s * 0.08 - 0.02, -1.7 + s * 0.08 + 0.02), (1.4, 1.75), (-0.03, 0.0), "chrome", 0.005, lv=0)
        b.louvre((-1.7 + s * 0.28 - 0.16, -1.7 + s * 0.28 + 0.16), (0.75, 1.15), (-0.035, -0.008), 5)
        b.span((-1.7 + s * 0.28 - 0.14, -1.7 + s * 0.28 + 0.14), (2.05, 2.25), (-0.03, -0.015), "glow_amber" if s < 0 else "glow_cyan", 0, lv=0)
    b.plate([(-1.62, 1.82), (-1.42, 1.82), (-1.52, 1.99)], -0.03, -0.018, "hazard", 0, lv=0)
    for k in range(3):
        u = -0.95 + k * 0.3
        b.lathe((u, 0.62, -0.15), Y, [(0, 0), (0.1, 0), (0.115, 0.04), (0.115, 1.5), (0.06, 1.62), (0, 1.64)], ("safety", "sky", "red")[k], 14, lv=1)
        b.hose([(u, 2.2, -0.15), (u, 2.75 + k * 0.12, -0.15), (-2.3, 2.75 + k * 0.12, -0.15)], 0.03, "chrome", 0.12, 8, lv=0)
        b.ring((u, 1.6, -0.15), Y, 0.11, 0.125, 0, 0.07, "graphite", 14, lv=0)
    b.span((-1.1, -0.15), (1.2, 1.28), (-0.08, -0.02), "graphite", 0.01, lv=0)
    window_bay(b, 0.32, 2.68, 2.05, 3.4, 2)
    b.span((0.75, 2.25), (0.85, 1.7), (-0.05, -0.012), "hull_shade", 0.02, lv=0)
    b.span((1.0, 2.0), (1.22, 1.34), (-0.02, 0.0), "safety", 0.01, lv=0)
    window_bay(b, 2.98, 5.28, 1.2, 3.3, 0)
    for sx in (-1, 1):
        for sz in (-1, 1):
            corner(plan(p), sx, sz)
    return p


def gate(r, hall):
    """Portal in the -x wall and the five telescoping slats."""
    b = wall_pen(hall, "left", HX)
    z0, z1, h = GATE
    mid = (z0 + z1) / 2
    z0, z1, h = z0 - 0.015, z1 + 0.015, h + 0.015                       # no chamfer reaches into the clear opening
    arch = [(z0 - 0.98, 0), (z0, 0), (z0, h), (z1, h), (z1, 0), (z1 + 0.98, 0), (z1 + 0.98, 4.35), (z1 + 0.3, 5.0), (mid + 1.75, 5.0), (mid + 1.45, 5.3),
            (mid - 1.45, 5.3), (mid - 1.75, 5.0), (z0 - 0.3, 5.0), (z0 - 0.98, 4.35)]
    b.plate(arch, -0.40, 0.02, "hull", 0.05, 2, lv=2)
    lip = [(z0 - 0.2, 0), (z0, 0), (z0, h), (z1, h), (z1, 0), (z1 + 0.2, 0), (z1 + 0.2, h + 0.02), (z1 + 0.02, h + 0.2), (z0 - 0.02, h + 0.2), (z0 - 0.2, h + 0.02)]
    b.plate(lip, -0.42, 0.06, "safety", 0.02, lv=1)
    for s in (-1, 1):
        c = mid + s * 3.6
        b.hazard((c, 1.25, 0.028), (2.0, 0.34, 0.03), 7, rot=(0, 0, 90), lv=1)
        b.plate(cut_rect(c - 0.24, c + 0.24, 2.5, 4.1, 0.1), 0.0, 0.035, "graphite", 0.015, lv=1)
        b.span((c - 0.05, c + 0.05), (2.65, 3.6), (0.03, 0.055), "glow_cyan", 0, lv=1)
        b.bolts([(c + e * 0.16, 2.62, 0.035) for e in (-1, 1)] + [(c + e * 0.16, 3.98, 0.035) for e in (-1, 1)], Z, 0.025)
        b.span((c - 0.3, c + 0.3), (0, 0.16), (0, 0.05), "graphite", 0.02, lv=0)
        # floodlights on the shoulders of the portal
        u = mid + s * 2.35
        b.box((u, 4.62, 0.02), (0.52, 0.3, 0.1), "graphite", bevel=0.03, lv=1)
        b.box((u, 4.62, 0.058), (0.42, 0.2, 0.02), "glow_warm", bevel=0, lv=1)
        # jamb inside
        b.span((mid + s * 3.25, mid + s * 3.6), (FL, 3.58), (-0.36, -0.3), "graphite", 0.02, lv=0)
    # crest with the light bar
    b.plate([(mid - 1.5, 4.12), (mid + 1.5, 4.12), (mid + 1.5, 4.95), (mid + 1.28, 5.17), (mid - 1.28, 5.17), (mid - 1.5, 4.95)], 0.0, 0.035, "petrol", 0.015, lv=1)
    b.span((mid - 1.3, mid + 1.3), (4.22, 4.34), (0.02, 0.06), "graphite_dark", 0.01, lv=0)
    b.span((mid - 1.24, mid + 1.24), (4.25, 4.31), (0.04, 0.068), "glow_cyan", 0, lv=1)
    g = b.sub(Matrix.Translation((mid, 4.72, 0.03)))
    # hover vehicle sign: hull, cabin, two pads (no text)
    g.plate([(-0.62, -0.1), (0.55, -0.1), (0.78, 0.02), (0.5, 0.12), (0.2, 0.14), (0.02, 0.3), (-0.34, 0.3), (-0.46, 0.14), (-0.66, 0.12)], 0.0, 0.035, "hull", 0.006, lv=1)
    g.plate([(-0.28, 0.14), (0.1, 0.14), (0.0, 0.25), (-0.28, 0.25)], 0.02, 0.042, "petrol_dark", 0, lv=0)
    for s in (-1, 1):
        g.span((s * 0.4 - 0.17, s * 0.4 + 0.17), (-0.2, -0.13), (0, 0.035), "safety", 0.006, lv=0)
        g.span((s * 0.4 - 0.12, s * 0.4 + 0.12), (-0.27, -0.23), (0, 0.035), "glow_cyan", 0, lv=0)
    z0, z1, h = GATE
    # A telescope: every slat hangs in the one above it and rises by the same amount there, so one row "Tor*" with one
    # amount opens the gate (a delay lets the lowest slat start first). Open, all five stand hidden inside the portal.
    above = hall
    for i in reversed(range(SLATS)):
        y0 = FL + i * SLAT
        x = -6.93 + i * 0.05
        part = above = r.moving(f"Tor{i}", (x, y0, mid), above, "Slide", Y, SLAT_RISE, "gate",
                                "gate opens as a telescope: each slat rises 0.72 m inside the slat above it (Tor4 hangs in the hall)")
        s = side(part, x)
        s.span((z0 - 0.05, z1 + 0.05), (y0 + 0.004, y0 + SLAT + 0.02), (-0.019, 0.019), "petrol" if i != 2 else "petrol_dark", 0.006, lv=2)
        n = 8
        for k in range(n):                                              # raised fields between the ribs
            u = z0 + (z1 - z0) * (k + 0.5) / n
            w = (z1 - z0) / n
            for face in (-1, 1):
                w0, w1 = (face * 0.015, face * 0.024)
                if i == 2:
                    s.span((u - w / 2 + 0.07, u + w / 2 - 0.07), (y0 + 0.2, y0 + SLAT - 0.2), (w0, w1), "glow_cyan" if k in (0, n - 1) else "glass", 0, lv=1)
                elif i == 0:
                    continue
                else:
                    s.span((u - w / 2 + 0.05, u + w / 2 - 0.05), (y0 + 0.13, y0 + SLAT - 0.13), (w0, w1), "petrol_dark" if i % 2 else "hull_shade", 0, lv=1)
        for face in (-1, 1):
            s.span((z0 - 0.02, z1 + 0.02), (y0 + 0.02, y0 + 0.07), (face * 0.015, face * 0.024), "safety" if i else "graphite", 0, lv=1)
            if i == 0:
                for k in range(15):
                    u = z0 + 0.03 + k * 0.4
                    s.plate([(u, y0 + 0.14), (u + 0.2, y0 + 0.14), (min(u + 0.42, z1), y0 + 0.5), (u + 0.22, y0 + 0.5)], *sorted((face * 0.015, face * 0.024)), "hazard", 0, lv=1)
    # beacons on the shoulders
    for i, z in enumerate((z0 - 0.45, z1 + 0.45)):
        beacon(r, hall, f"Warnleuchte{i}", (-6.78, 4.86, z))


def beacon(r, body, name, foot):
    x, y, z = foot
    b = Pen(body)
    b.tube((x, y - 0.35, z), (x, y + 0.03, z), 0.13, "graphite", 16, lv=1)
    b.ring((x, y, z), Y, 0.1, 0.15, 0.0, 0.05, "safety", 16, lv=0)
    for a in range(0, 360, 90):
        c, s = math.cos(math.radians(a + 45)), math.sin(math.radians(a + 45))
        b.hose([(x + 0.135 * c, y + 0.03, z + 0.135 * s), (x + 0.135 * c, y + 0.3, z + 0.135 * s), (x, y + 0.33, z)], 0.010, "graphite", 0.08, 5, lv=0)
    part = r.moving(name, (x, y + 0.05, z), body, "Spin", Y, 180, "gate", "beacon reflector turns while somebody is at the gate (or while the gate moves)")
    q = Pen(part)
    q.lathe((x, y + 0.05, z), Y, [(0.07, 0), (0.075, 0.2), (0.04, 0.235), (0, 0.24)], "glow_amber", 12, lv=2)
    arc = [(0.115 * math.cos(math.radians(a)), 0.115 * math.sin(math.radians(a))) for a in range(-75, 76, 25)]
    arc += [(0.1 * math.cos(math.radians(a)), 0.1 * math.sin(math.radians(a))) for a in range(75, -76, -25)]
    Pen(part, Matrix.Translation((x, y + 0.06, z)) @ PLAN).plate(arc, 0.0, 0.2, "chrome", 0, lv=1)


def door_leaves(r, hall):
    x0, x1, top = DOOR
    mid = (x0 + x1) / 2
    for name, s in (("Tuer_L", -1), ("Tuer_R", 1)):
        part = r.moving(name, (mid + s * 0.35, FL, 5.87), hall, "Slide", X, s * 0.67, "door", "leaf slides into the wall when a player comes near")
        b = Pen(part)
        a, c = sorted((mid + s * 0.004, mid + s * 0.715))
        b.span((a, c), (FL, top + 0.02), (5.83, 5.91), "petrol", 0.012, lv=2)
        o, e = mid + s * 0.1, mid + s * 0.6
        o, e = min(o, e), max(o, e)
        for z0, z1 in ((5.905, 5.925), (5.815, 5.835)):
            b.span((o, e), (0.25, 1.0), (z0, z1), "hull", 0.006, lv=0)
            b.span((o, e), (1.12, 1.22), (z0, z1), "safety", 0.004, lv=0)
            b.span((o, e), (1.36, 2.4), (z0, z1), "graphite_dark", 0.006, lv=1)
            b.span((o + 0.05, e - 0.05), (1.42, 2.34), (z0 - 0.004, z1 + 0.004), "glass", 0, lv=0)
            b.plate([(o + 0.1, 1.6), (o + 0.15, 1.6), (o + 0.33, 2.1), (o + 0.28, 2.1)], z0 - 0.007, z1 + 0.007, "glint", 0, lv=0)
            u = mid + s * 0.045
            b.span((u - 0.018, u + 0.018), (0.9, 1.7), (z0, z1), "glow_cyan", 0, lv=0)


def emblem(r, hall, roof):
    """Two meshing gears above the pedestrian door."""
    b = wall_pen(hall, "front", HZ)
    big, small = (4.5, 4.36), (4.5 + 1.14 * math.cos(math.radians(205)), 4.36 + 1.14 * math.sin(math.radians(205)))
    for (u, v), rad in ((big, 0.95), (small, 0.55)):
        b.lathe((u, v, 0), Z, [(0, -0.36), (rad - 0.03, -0.36), (rad, -0.33), (rad, -0.05), (rad - 0.03, -0.02), (0, -0.02)], "graphite_dark", 40, lv=2)
        b.ring((u, v, 0), Z, rad - 0.06, rad + 0.015, -0.2, -0.012, "safety", 40, lv=1)
    for s in (-1, 1):
        Pen(roof).tube((4.5 + s * 0.5, 4.9, 4.9), (4.5 + s * 0.5, 5.12, 5.68), 0.035, "graphite", 8, lv=0)
    # the line of centres leaves the big wheel at 205 degrees; where its nearest tooth stands, in teeth
    lead = 205 / 22.5 - round(205 / 22.5)
    for name, (u, v), root, tip, teeth, speed, phase, colour, hint in (
            ("Zahnrad0", big, 0.70, 0.83, 16, 12, 0.0, "safety", "emblem turns while the workshop has power"),
            # a gap of the small wheel meets that tooth: half a tooth off the line, shifted the other way round
            ("Zahnrad1", small, 0.32, 0.45, 8, -24, (205 + 180) / 45 + 0.5 + lead, "hull",
             "meshes with Zahnrad0: always twice its speed, opposite direction")):
        part = r.moving(name, (u, v, HZ), hall, "Spin", Z, speed, "power", hint)
        g = wall_pen(part, "front", HZ).sub(Matrix.Translation((u, v, 0)))
        g.plate(gear_outline(root, tip, teeth, phase), -0.022, 0.034, colour, 0.008 if r.lod == 0 else 0, lv=1 if r.lod < 2 else 2)
        g.lathe((0, 0, 0), Z, [(root * 0.82, 0.035), (root * 0.8, 0.040), (root * 0.4, 0.040), (root * 0.38, 0.035)], "graphite", 32, lv=1)
        for k in range(6 if teeth > 8 else 4):
            n = 6 if teeth > 8 else 4
            g.sub(Matrix.Rotation(2 * math.pi * k / n, 4, 'Z')).box((root * 0.6, 0, 0.040), (root * 0.5, root * 0.17, 0.016), colour, bevel=0.004, lv=0)
        g.lathe((0, 0, 0), Z, [(root * 0.42, 0.034), (root * 0.4, 0.052), (root * 0.2, 0.054), (root * 0.16, 0.062), (0, 0.062)], "chrome", 24, lv=0)
        g.screws((0, 0, 0.053), Z, root * 0.3, 6, 0.014 * (1.4 if teeth > 8 else 1))


# ------------------------------------------------------------------ roof
def roof(r):
    p = r.part("Dach")
    b = Pen(p)
    x0, x1, z0, z1 = LANTERN
    slabs = ((-6.9, x0, -5.9, 5.9), (x1, 6.9, -5.9, 5.9), (x0, x1, -5.9, z0), (x0, x1, z1, 5.9))
    for a, c, d, e in slabs:
        b.span((a, c), (4.5, 4.80), (d, e), "lining_shade", 0, lv=2)
    # deck plates with seams, two tones
    if r.lod == 2:
        for a, c, d, e in slabs:
            b.span((a, c), (4.80, 4.87), (d, e), "roofing", 0, lv=2)
    else:
        xs, zs = (-6.75, -5.9, -4.2, -2.5, -0.8, 0.9, 2.35, 3.8, 5.25, 6.75), (-5.75, -4.5, -3.3, -1.77, -0.23, 1.3, 2.8, 4.3, 5.75)
        for i, (a, c) in enumerate(zip(xs, xs[1:])):
            for k, (d, e) in enumerate(zip(zs, zs[1:])):
                if x0 < (a + c) / 2 < x1 and z0 < (d + e) / 2 < z1:
                    continue
                verts, faces = P.K.geo_frustum((c - a, e - d), (c - a - 0.05, e - d - 0.05), 0.07)
                b.put((verts, faces), trs(((a + c) / 2, 4.80, (d + e) / 2)), "roofing" if (i + k) % 3 else "hull_dark", 0, lv=1)
    # parapet: armour, orange line, light line under the eave
    def parapet(side_name, half, spans):
        f = wall_pen(p, side_name, half)
        for a, c in spans:
            f.plate(cut_rect(a, c, 4.5, 4.98, 0.0), -0.30, 0.04, "hull", 0.05, 2, lv=2)
            f.span((a + 0.02, c - 0.02), (4.46, 4.54), (-0.1, 0.06), "safety", 0.02, lv=1)
            f.span((a + 0.1, c - 0.1), (4.70, 4.75), (0.02, 0.05), "graphite", 0, lv=0)
            n = max(1, int((c - a) / 2.2))
            for k in range(n):
                u = a + (c - a) * (k + 0.5) / n
                f.box((u, 4.725, 0.035), (0.5, 0.2, 0.05), "graphite", bevel=0.02, lv=0)
                f.box((u, 4.725, 0.058), (0.36, 0.06, 0.018), "glow_amber", bevel=0, lv=0)
    parapet("front", HZ, ((-6.3, 2.95), (5.52, 6.3)))
    parapet("back", HZ, ((-6.3, 6.3),))
    parapet("right", HX, ((-5.3, 5.3),))
    parapet("left", HX, ((-5.3, -4.98), (2.98, 5.3)))
    for sx in (-1, 1):
        for sz in (-1, 1):
            q = plan(p)
            poly = [(sx * u, sz * v) for u, v in ((6.1, 5.1), (7.05, 5.1), (7.05, 5.62), (6.62, 6.05), (6.1, 6.05))]
            q.plate(poly, 4.5, 5.08, "hull", 0.05, 2, lv=2)
            cap = [(sx * u, sz * v) for u, v in ((6.16, 5.16), (6.98, 5.16), (6.98, 5.6), (6.6, 5.98), (6.16, 5.98))]
            q.plate(cap, 5.06, 5.16, "safety", 0.03, lv=1)
            c = Vector((sx * 6.79, 4.78, sz * 5.79))
            Pen(p, axis_frame(c, (sx, 0, sz))).box((0, 0, 0.08), (0.3, 0.26, 0.05), "graphite_dark", bevel=0.02, lv=0)
            Pen(p, axis_frame(c, (sx, 0, sz))).box((0, 0, 0.108), (0.2, 0.12, 0.02), "glow_cyan", bevel=0, lv=0)
    lantern(p)
    roof_machines(r, p)
    return p


def lantern(p):
    """Glazed lantern over the bay: curb, ribs, ridge beams, glints (the panes themselves stay open, see the kit)."""
    b = Pen(p)
    x0, x1, z0, z1 = LANTERN
    for z, s in ((z0, 1), (z1, -1)):
        b.span((x0 - 0.16, x1 + 0.16), (4.48, 5.02), (z - s * 0.16, z + s * 0.04), "graphite", 0.03, lv=2)
        b.span((x0 + 0.1, x1 - 0.1), (4.58, 4.66), (z + s * 0.03, z + s * 0.06), "glow_warm", 0, lv=1)
    for x, s in ((x0, 1), (x1, -1)):
        b.span((x - s * 0.16, x + s * 0.04), (4.48, 5.02), (z0, z1), "graphite", 0.03, lv=2)
    a, c, low, high = z0 + 0.82, z1 - 0.82, 5.0, 5.36
    f = side(p)
    n = 6
    for k in range(n + 1):
        x = x0 + (x1 - x0) * k / n
        w = 0.07 if k in (0, n) else 0.045
        color = "safety" if k in (0, n) else "graphite"
        rib = [(z0 - 0.08, low), (a, high + 0.04), (c, high + 0.04), (z1 + 0.08, low), (z1 - 0.06, low), (c - 0.04, high - 0.06), (a + 0.04, high - 0.06), (z0 + 0.06, low)]
        f.sub(Matrix.Translation((0, 0, x))).plate(rib, -w, w, color, 0.012, lv=2 if k in (0, n) else 1)
    for z in (a, c):
        b.box(((x0 + x1) / 2, high, z), (x1 - x0, 0.09, 0.12), "safety", bevel=0.02, lv=1)
    b.box(((x0 + x1) / 2, high, (z0 + z1) / 2), (x1 - x0, 0.06, 0.07), "graphite", bevel=0, lv=1)
    for x in (x0, x1):                                                   # gables
        for z in (z0 + 1.3, (z0 + z1) / 2, z1 - 1.3):
            b.box((x, 5.18, z), (0.06, 0.34, 0.06), "graphite", bevel=0, lv=0)
    step = (x1 - x0) / n
    for k in range(n):                                                   # glints on the sloped panes
        x = x0 + step * (k + 0.5)
        for (q0, y0), (q1, y1), skip in (((z0, low), (a, high), k % 2), ((z1, low), (c, high), (k + 1) % 2)):
            if skip:
                continue
            d = Vector((0, y1 - y0, q1 - q0))
            m = bone_frame((x, y0, q0), X, d.normalized(), Vector(X).cross(d).normalized())
            for du, half in ((-0.12, 0.05), (0.06, 0.02)):
                Pen(p, m).plate([(du - half - 0.1, 0.2), (du + half - 0.1, 0.2), (du + half + 0.12, 0.7), (du - half + 0.12, 0.7)], -0.004, 0.004, "glint", 0, lv=0)


def roof_machines(r, p):
    b = Pen(p)
    deck = 4.87
    # ---- twin fans at the back right
    for i, x in enumerate((2.75, 4.75)):
        c = (x, 0, -4.1)
        plan(p, deck).plate(cut_rect(x - 0.92, x + 0.92, -5.02, -3.18, 0.3), -0.02, 0.2, "graphite", 0.03, lv=2)
        b.ring(c, Y, 0.74, 0.86, deck + 0.18, deck + 0.46, "hull", 24, 0.02, lv=2)
        b.ring(c, Y, 0.70, 0.89, deck + 0.42, deck + 0.50, "safety", 24, 0.015, lv=1)
        b.lathe((x, deck + 0.2, -4.1), Y, [(0.75, 0), (0, 0.004)], "graphite_dark", 24, lv=1)
        for k in range(4):
            b.box((x, deck + 0.475, -4.1), (1.5, 0.03, 0.04), "iron", rot=(0, k * 45, 0), bevel=0, lv=0)
        for q in (0.3, 0.52):
            b.ring(c, Y, q, q + 0.022, deck + 0.465, deck + 0.487, "iron", 14, 0, lv=0)
        for sx in (-1, 1):
            for sz in (-1, 1):
                b.screw((x + sx * 0.72, deck + 0.2, -4.1 + sz * 0.72), Y, 0.04)
        part = r.moving(f"Luefter{i}", (x, deck + 0.31, -4.1), p, "Spin", Y, 360 - i * 60, "power", "roof fan; let it wind down slowly when the power goes")
        Pen(part).fan((x, deck + 0.31, -4.1), Y, 0.71, 6, "hull_shade", "safety", 0.14)
    b.hose([(3.67, deck + 0.1, -4.1), (3.83, deck + 0.1, -4.1)], 0.09, "chrome", 0.02, 10, lv=0)
    # ---- exhaust stacks with flaps
    b.span((5.72, 6.5), (deck - 0.01, deck + 0.12), (-2.75, -1.35), "graphite", 0.03, lv=1)
    for i, z in enumerate((-2.4, -1.7)):
        b.tube((6.1, deck + 0.1, z), (6.1, 5.30, z), 0.2, "hull_shade", 20, lv=1)
        b.ring((6.1, 0, z), Y, 0.16, 0.235, 5.22, 5.32, "graphite", 20, lv=1)
        b.ring((6.1, 0, z), Y, 0.19, 0.22, 5.04, 5.10, "safety", 20, lv=0)
        b.lathe((6.1, 5.305, z), Y, [(0.17, 0), (0, 0.002)], "graphite_dark", 16, lv=0)
        b.box((6.33, 5.30, z), (0.08, 0.06, 0.2), "graphite", bevel=0.01, lv=0)
        part = r.moving(f"Abgasklappe{i}", (6.33, 5.345, z), p, "Turn", Z, -55 + i * 15, "working", "exhaust flap lifts while the arms weld (a small tremble suits it), falls shut afterwards")
        q = Pen(part)
        q.tube((6.33, 5.345, z - 0.09), (6.33, 5.345, z + 0.09), 0.028, "iron", 8, lv=0)
        q.lathe((6.1, 5.325, z), Y, [(0, 0), (0.22, 0), (0.22, 0.025), (0.12, 0.05), (0, 0.055)], "safety", 20, lv=1)
        q.box((6.25, 5.345, z), (0.16, 0.03, 0.1), "graphite", bevel=0, lv=0)
    # ---- climate unit with duct into the lantern curb, hatch
    b.plate([(1.75, deck - 0.01), (3.45, deck - 0.01), (3.45, deck + 0.36), (3.3, deck + 0.5), (1.9, deck + 0.5), (1.75, deck + 0.36)], -1.9, -0.75, "hull", 0.03, lv=2)
    b.plate([(1.72, deck), (3.48, deck), (3.48, deck + 0.1), (1.72, deck + 0.1)], -1.93, -0.72, "graphite", 0.02, lv=1)
    f = Pen(p, bone_frame((2.6, deck + 0.28, -0.75), X, Y, Z))
    f.louvre((-0.7, 0.1), (-0.14, 0.14), (-0.01, 0.04), 5, lv=1)
    f.span((0.25, 0.7), (-0.12, 0.12), (-0.01, 0.02), "petrol", 0.015, lv=0)
    f.span((0.32, 0.63), (-0.02, 0.03), (0.01, 0.03), "glow_cyan", 0, lv=0)
    b.box((2.6, deck + 0.51, -1.32), (0.9, 0.04, 0.6), "safety", bevel=0.01, lv=1)
    b.hose([(1.8, deck + 0.22, -1.3), (1.0, deck + 0.22, -1.3)], 0.16, "chrome", 0.05, 14, lv=1)
    for x in (1.55, 1.3):
        b.ring((x, deck + 0.22, -1.3), X, 0.155, 0.185, 0, 0.05, "graphite", 14, lv=0)
    b.hose([(3.4, deck + 0.12, -1.6), (4.6, deck + 0.12, -1.6), (4.6, deck + 0.12, -2.1), (5.75, deck + 0.12, -2.1)], 0.06, "safety", 0.2, 10, lv=0)
    b.hose([(3.4, deck + 0.1, -1.1), (6.3, deck + 0.1, -1.1), (6.3, deck + 0.1, 3.6), (5.95, deck + 0.1, 3.6)], 0.045, "chrome", 0.2, 8, lv=0)
    for x in (4.3, 5.4):
        b.box((x, deck + 0.04, -1.1), (0.1, 0.1, 0.16), "graphite", bevel=0, lv=0)
    plan(p, deck).plate(cut_rect(3.6, 4.8, 0.1, 1.3, 0.12), -0.01, 0.12, "graphite", 0.03, lv=1)
    plan(p, deck).plate(cut_rect(3.68, 4.72, 0.18, 1.22, 0.1), 0.1, 0.18, "petrol", 0.03, lv=1)
    b.hose([(3.95, deck + 0.17, 0.5), (3.95, deck + 0.27, 0.5), (3.95, deck + 0.27, 0.9), (3.95, deck + 0.17, 0.9)], 0.022, "safety", 0.05, 8)
    # ---- radar bar
    x, z = 2.4, 3.3
    plan(p, deck).plate(cut_rect(x - 0.4, x + 0.4, z - 0.4, z + 0.4, 0.14), -0.01, 0.1, "graphite", 0.02, lv=1)
    b.lathe((x, deck + 0.08, z), Y, [(0.26, 0), (0.2, 0.1), (0.13, 0.14), (0.13, 0.19), (0, 0.19)], "hull", 18, lv=1)
    part = r.moving("Radar", (x, deck + 0.27, z), p, "Spin", Y, 60, "always", "search radar")
    q = Pen(part)
    q.tube((x, deck + 0.26, z), (x, deck + 0.34, z), 0.1, "safety", 16, lv=1)
    m = q.sub(Matrix.Translation((x, deck + 0.43, z)))
    m.plate([(-0.72, -0.09), (0.72, -0.09), (0.78, 0.0), (0.72, 0.09), (-0.72, 0.09), (-0.78, 0.0)], -0.05, 0.06, "hull", 0.02, lv=2)
    m.box((0, 0, 0.065), (1.3, 0.1, 0.02), "graphite_dark", bevel=0, lv=1)
    m.box((0, 0, 0.078), (1.1, 0.03, 0.01), "glow_cyan", bevel=0, lv=0)
    m.box((0, 0, -0.1), (0.36, 0.12, 0.12), "safety", bevel=0.02, lv=1)
    # ---- dish on a turning fork
    x, z = 5.35, 3.3
    plan(p, deck).plate(cut_rect(x - 0.45, x + 0.45, z - 0.45, z + 0.45, 0.16), -0.01, 0.08, "graphite", 0.02, lv=1)
    b.ring((x, 0, z), Y, 0.2, 0.36, deck + 0.06, deck + 0.10, "safety", 24, lv=0)
    fork = r.moving("Antenne", (x, deck + 0.1, z), p, "Turn", Y, 70, "swing", "dish looks to and fro while the workshop works")
    q = Pen(fork)
    q.tube((x, deck + 0.09, z), (x, deck + 0.15, z), 0.3, "hull_dark", 24, lv=1)
    for s in (-1, 1):
        side(fork, x).plate([(z - 0.12, deck + 0.13), (z + 0.12, deck + 0.13), (z + 0.06, deck + 0.3), (z - 0.06, deck + 0.3)], *sorted((s * 0.46, s * 0.52)), "safety", 0.01, lv=1)
        q.box((x + s * 0.38, deck + 0.14, z), (0.26, 0.05, 0.2), "safety", bevel=0.01, lv=0)
        q.tube((x + s * 0.44, deck + 0.24, z), (x + s * 0.55, deck + 0.24, z), 0.05, "graphite", 10, lv=0)
    dish = r.moving("Antennenschuessel", (x, deck + 0.24, z), fork, "Turn", X, 14, "swing", "dish nods with its swing")
    q = Pen(dish, axis_frame((x, deck + 0.24, z), (0, 0.9, 0.42)))
    q.lathe((0, 0, 0), Z, [(0, -0.06), (0.12, -0.05), (0.3, 0.02), (0.41, 0.12), (0.43, 0.13), (0.42, 0.145), (0.3, 0.06), (0.12, -0.01), (0, -0.02)], "hull", 28, lv=2)
    q.ring((0, 0, 0), Z, 0.405, 0.44, 0.115, 0.15, "safety", 28, 0.005, lv=1)
    q.tube((0, 0, -0.03), (0, 0, 0.17), 0.016, "chrome", 8, lv=0)
    q.lathe((0, 0, 0.17), Z, [(0, 0), (0.035, 0.01), (0.035, 0.05), (0, 0.06)], "glow_cyan", 10, lv=0)
    q.tube((-0.46, 0, 0), (0.46, 0, 0), 0.022, "iron", 8, lv=0)
    # ---- solar field behind the lantern
    for i in range(4):
        x = -5.0 + i * 1.62
        m = b.sub(trs((x, deck + 0.22, -4.62), (14, 0, 0)))
        m.box((0, 0, 0), (1.5, 0.06, 1.6), "hull_shade", bevel=0.015, lv=2)
        m.box((0, 0.032, 0), (1.4, 0.012, 1.5), "solar", bevel=0, lv=2)
        for k in range(1, 4):
            m.box((-0.7 + k * 0.35, 0.04, 0), (0.014, 0.008, 1.5), "solar_line", bevel=0, lv=0)
        for k in range(1, 4):
            m.box((0, 0.04, -0.75 + k * 0.375), (1.4, 0.008, 0.014), "solar_line", bevel=0, lv=0)
        for s in (-1, 1):
            b.box((x + s * 0.6, deck + 0.18, -5.2), (0.06, 0.38, 0.06), "graphite", bevel=0, lv=0)
            b.box((x + s * 0.6, deck + 0.04, -4.0), (0.06, 0.12, 0.06), "graphite", bevel=0, lv=0)
    # ---- painted emblem on the front roof half: gear and wrench
    g = plan(p, deck).sub(Matrix.Translation((-3.1, 3.55, 0)))
    g.plate(gear_outline(1.28, 1.6, 12), -0.005, 0.014, "safety", 0, lv=2)
    g.lathe((0, 0, 0), Z, [(1.0, 0.014), (1.0, 0.024), (0, 0.024)], "graphite", 32, lv=1)
    wr = g.sub(Matrix.Rotation(math.radians(40), 4, 'Z'))
    wr.plate(wrench(1.7), 0.022, 0.040, "hull", 0, lv=1)
    # walkway grating and whip aerials
    for i in range(9):
        b.box((1.35, deck + 0.015, 1.75 + i * 0.44), (0.62, 0.05, 0.36), "graphite", bevel=0.008, lv=1)
    for i, (x, z) in enumerate(((-6.3, 4.6), (6.25, -4.9))):
        b.tube((x, deck, z), (x, deck + 0.14, z), 0.06, "safety", 10, lv=0)
    # status lamp on the same spot as before
    b.tube((6.3, deck + 0.2, 5.3), (6.3, 5.14, 5.3), 0.14, "graphite", 16, lv=1)
    lamp = r.part("Statuslampe", pivot=(6.3, 5.12, 5.3), parent=p)
    Pen(lamp).lathe((6.3, 5.12, 5.3), Y, [(0.115, 0.01), (0.125, 0.04), (0.125, 0.2), (0.09, 0.27), (0, 0.3)], "lamp", 18, lv=2)


def wrench(length, w=0.16):
    """Double open-ended spanner as one outline along u, centred."""
    h, j = length / 2, w * 1.25
    return [(-h, j * 0.95), (-h + w * 1.1, j * 0.42), (-h + w * 1.1, -j * 0.42), (-h, -j * 0.95), (-h + w * 1.5, -j * 1.1), (-h + w * 2.6, -w * 0.45),
            (h - w * 2.6, -w * 0.45), (h - w * 1.5, -j * 1.1), (h, -j * 0.95), (h - w * 1.1, -j * 0.42), (h - w * 1.1, j * 0.42), (h, j * 0.95),
            (h - w * 1.5, j * 1.1), (h - w * 2.6, w * 0.45), (-h + w * 2.6, w * 0.45), (-h + w * 1.5, j * 1.1)]


# ------------------------------------------------------------------ crane
def crane(r, inside):
    b = Pen(inside, None, True)
    rails = (-4.24, 2.24)
    for z in rails:
        b.box((-2.3, 4.36, z), (8.6, 0.045, 0.2), "safety", bevel=0, lv=1)
        b.box((-2.3, 4.22, z), (8.6, 0.26, 0.05), "safety_dark", bevel=0, lv=1)
        b.box((-2.3, 4.10, z), (8.6, 0.045, 0.2), "safety", bevel=0, lv=1)
        for k in range(6):
            x = -6.3 + k * 1.6
            b.box((x, 4.44, z), (0.14, 0.12, 0.16), "graphite", bevel=0, lv=0)
        for x in (-6.55, 1.95):
            b.box((x, 4.2, z), (0.1, 0.34, 0.24), "graphite", bevel=0.02, lv=0)
            b.box((x, 4.0, z), (0.12, 0.1, 0.12), "hose", bevel=0.01, lv=0)
    x0, zc = 0.55, BAY[1]
    br = r.moving("Kranbruecke", (x0, 4.02, zc), inside, "Slide", X, -5.9, "progress", "bridge travels from its parking place over the bay towards the gate as the order advances")
    q = Pen(br, None, True)
    for s in (-1, 1):
        q.box((x0 + s * 0.3, 3.90, zc), (0.13, 0.24, 6.3), "hazard", bevel=0.02, lv=1)
        q.box((x0 + s * 0.3, 4.03, zc), (0.17, 0.03, 6.3), "graphite", bevel=0, lv=0)
        q.hazard((x0 + s * 0.372, 3.90, zc), (1.8, 0.2, 0.012), 8, rot=(0, 90, 0), lv=0)
        z = rails[0] if s < 0 else rails[1]
        q.box((x0, 3.93, z), (1.15, 0.2, 0.26), "graphite", bevel=0.03, lv=1)
        for e in (-1, 1):
            q.box((x0 + e * 0.52, 3.93, z), (0.12, 0.14, 0.2), "safety", bevel=0.02, lv=0)
            for f in (-1, 1):
                q.tube((x0 + e * 0.36, 4.155, z + f * 0.05), (x0 + e * 0.36, 4.155, z + f * 0.1), 0.05, "iron", 12, lv=0)
                q.box((x0 + e * 0.36, 4.09, z + f * 0.125), (0.1, 0.18, 0.03), "graphite", bevel=0, lv=0)
        q.box((x0 + 0.45, 3.98, z - s * 0.34), (0.2, 0.16, 0.34), "petrol", bevel=0.03, lv=0)
        q.box((x0 + s * 0.3, 3.765, zc + s * 2.3), (0.1, 0.03, 0.5), "glow_warm", bevel=0, lv=0)
    ca = r.moving("Krankatze", (x0, 4.06, zc), br, "Slide", Z, 1.2, "swing", "trolley runs to and fro along the bridge (keep within +-1.2 m: its hoist stands in the lantern)")
    q = Pen(ca, None, True)
    q.box((x0, 4.08, zc - 0.2), (0.84, 0.05, 0.2), "graphite", bevel=0.01, lv=1)
    q.box((x0, 4.08, zc + 0.2), (0.84, 0.05, 0.2), "graphite", bevel=0.01, lv=1)
    for s in (-1, 1):
        q.box((x0 + s * 0.25, 4.19, zc), (0.06, 0.24, 0.5), "safety", bevel=0.02, lv=1)
        for e in (-1, 1):
            q.tube((x0 + s * 0.27, 4.075, zc + e * 0.24), (x0 + s * 0.35, 4.075, zc + e * 0.24), 0.045, "iron", 12, lv=0)
    q.box((x0, 4.2, zc - 0.21), (0.3, 0.2, 0.16), "petrol", bevel=0.03, lv=0)
    q.box((x0, 4.2, zc + 0.2), (0.26, 0.16, 0.12), "hull", bevel=0.02, lv=0)
    q.box((x0, 4.2, zc + 0.265), (0.16, 0.06, 0.012), "glow_cyan", bevel=0, lv=0)
    # sleeve of the telescopic hoist: it stands up into the lantern, so the bay below stays free
    q.ring((x0, 0, zc), Y, 0.082, 0.105, 3.97, 5.26, "hull", 18, 0.01, lv=1)
    for y, c in ((3.97, "safety"), (4.3, "graphite"), (5.17, "safety")):
        q.ring((x0, 0, zc), Y, 0.1, 0.125, y, y + 0.09, c, 18, 0.01, lv=0)
    q.lathe((x0, 5.26, zc), Y, [(0.105, 0), (0.06, 0.012), (0, 0.012)], "graphite", 14, lv=1)
    st = r.moving("Kranhub", (x0, 4.02, zc), ca, "Slide", Y, -1.0, "working", "first stage of the telescopic hoist comes down out of its sleeve", bright=True)
    q = Pen(st, None, True)
    q.ring((x0, 0, zc), Y, 0.056, 0.076, 4.02, 5.20, "chrome", 16, 0.006, lv=1)
    q.ring((x0, 0, zc), Y, 0.07, 0.09, 4.02, 4.08, "safety", 16, 0.006, lv=0)
    hk = r.moving("Kranhaken", (x0, 3.95, zc), st, "Slide", Y, -1.0, "working", "second stage with the hook: lowers the part onto the vehicle", bright=True)
    q = Pen(hk, None, True)
    q.tube((x0, 3.9, zc), (x0, 5.12, zc), 0.05, "safety", 14, chamfer=0.006, lv=1)
    q.box((x0, 3.88, zc), (0.24, 0.13, 0.16), "hazard", bevel=0.025, lv=1)
    for s in (-1, 1):
        q.tube((x0 + s * 0.12, 3.88, zc), (x0 + s * 0.14, 3.88, zc), 0.05, "graphite", 12, lv=0)
    q.tube((x0, 3.775, zc), (x0, 3.82, zc), 0.045, "graphite", 12, lv=0)
    pts = [(x0, 3.79, zc)] + [(x0 + 0.055 * math.sin(math.radians(a)), 3.715 + 0.055 * math.cos(math.radians(a)), zc) for a in range(20, 271, 35)]
    if r.lod < 2:
        q.p.add(P.K.geo_sweep(pts, P.K.circle(0.018, 7 if r.lod == 0 else 4)), None, "chrome", keep=True)
    r.anchor("Kranlast", (x0, 3.66, zc), hk)


# ------------------------------------------------------------------ welding arms
def arm(r, inside, i, base, d):
    """Welding arm i at base (x, z); it folds along x towards d. All pitch joints turn about z in the rest pose."""
    x, z = base
    b = Pen(inside, None, True)
    b.lathe((x, FL, z), Y, [(0.46, 0), (0.46, 0.06), (0.38, 0.12), (0.34, 0.14), (0.34, 0.44), (0.3, 0.46), (0, 0.46)], "graphite", 20, lv=1)
    b.ring((x, FL, z), Y, 0.33, 0.365, 0.2, 0.3, "hazard", 20, lv=0)
    b.screws((x, FL + 0.06, z), Y, 0.42, 8, 0.03)
    b.hose([(x - d * 0.3, FL + 0.25, z), (x - d * 0.5, FL + 0.25, z), (x - d * 0.5, FL + 0.03, z)], 0.03, lv=0)
    shoulder, up, fore = Vector((x, 1.0, z)), 1.28, 1.02
    a0, a1 = math.radians(104), math.radians(14)
    elbow = shoulder + Vector((d * math.cos(a0), math.sin(a0), 0)) * up
    wrist = elbow + Vector((d * math.cos(a1), math.sin(a1), 0)) * fore
    base_p = r.moving(f"Schweissarm{i}", (x, FL + 0.46, z), inside, "Turn", Y, 50 if i == 0 else 60, "working", "arm turns from its parking place towards the vehicle")
    q = Pen(base_p, None, True)
    q.lathe((x, FL + 0.46, z), Y, [(0.31, 0), (0.31, 0.1), (0.27, 0.14), (0, 0.14)], "safety", 24, lv=1)
    f = Pen(base_p, Matrix.Translation((x, 0, z)), True)
    for s in (-1, 1):
        f.plate(outline((-0.2, 0.66), (0.2, 0.66), (0, 1.0, 0.15)), *sorted((s * 0.13, s * 0.19)), "hull", 0.012, lv=1)
        f.cap((0, 1.0, s * 0.19), (0, 0, s), 0.1, "graphite", 0.02, 16, 5, 0)
    f.tube((-d * 0.02, 0.8, -0.12), (-d * 0.02, 0.8, 0.12), 0.1, "petrol", 14, lv=0)
    f.box((-d * 0.24, 0.74, 0), (0.18, 0.22, 0.24), "petrol", bevel=0.03, lv=0)
    f.box((-d * 0.335, 0.76, 0), (0.02, 0.06, 0.16), "glow_cyan", bevel=0, lv=0)

    def link(name, at, to, parent, r0, r1, colour, amount, signal, hint, half=0.115):
        part = r.moving(name, tuple(at), parent, "Turn", Z, amount, signal, hint)
        v = to - at
        L, u = v.length, v.normalized()
        g = Pen(part, bone_frame(at, u, (-u.y, u.x, 0), Z), True)
        g.drum((0, 0, 0), Z, r0, 2 * half + 0.02, "safety", 20, 2, 1)
        for s in (-1, 1):
            g.plate(outline((0, 0, r0 * 0.8), (L, 0, r1 * 0.95)), *sorted((s * half * 0.42, s * half * 0.9)), colour, 0.012, lv=1)
        g.box((L * 0.5, 0, 0), (L * 0.62, r1 * 1.1, half * 0.9), "graphite", bevel=0, lv=1)
        # light line and rivets on both cheeks, ram on the back
        for s in (-1, 1):
            g.box((L * 0.52, 0, s * half * 0.91), (L * 0.36, 0.05, 0.012), "graphite_dark", bevel=0, lv=0)
            g.box((L * 0.52, 0, s * half * 0.94), (L * 0.3, 0.022, 0.016), "glow_cyan", bevel=0, lv=0)
            g.screw((L * 0.24, 0, s * half * 0.9), (0, 0, s), 0.02)
            g.screw((L * 0.8, 0, s * half * 0.9), (0, 0, s), 0.02)
        back = d
        g.tube((L * 0.2, back * r0 * 1.0, 0), (L * 0.56, back * r1 * 1.35, 0), 0.042, "graphite", 12, lv=0)
        g.tube((L * 0.56, back * r1 * 1.35, 0), (L * 0.86, back * r1 * 1.1, 0), 0.022, "chrome", 8, lv=0)
        g.hose([(0.1, -back * r0 * 0.8, 0.03), (L * 0.35, -back * (r0 + 0.08), 0.03), (L * 0.75, -back * (r1 + 0.08), 0.03), (L, -back * r1 * 0.7, 0.03)], 0.02, lv=0)
        return part
    upper = link(f"Oberarm{i}", shoulder, elbow, base_p, 0.16, 0.12, "hull", -40 * d, "working", "shoulder: leans the arm over the bay")
    fore_p = link(f"Unterarm{i}", elbow, wrist, upper, 0.14, 0.09, "safety", 22 * d, "swing", "elbow: sweeps the torch along the weld seam", 0.1)
    head = r.moving(f"Werkzeugkopf{i}", tuple(wrist), fore_p, "Turn", Z, 34 * d, "working", "wrist: brings the torch back to pointing down at the vehicle")
    g = Pen(head, Matrix.Translation(wrist), True)
    g.drum((0, 0, 0), Z, 0.1, 0.22, "graphite", 18, 0, 1)
    for s in (-1, 1):
        g.cap((0, 0, s * 0.11), (0, 0, s), 0.065, "safety", 0.014, 14, 4, 0)
    g.box((0, -0.14, 0), (0.15, 0.2, 0.15), "hull", bevel=0.03, lv=1)
    g.ring((0, 0, 0), Y, 0.05, 0.1, -0.27, -0.23, "safety", 16, lv=0)
    g.lathe((0, 0, 0), (0, -1, 0), [(0.075, 0.23), (0.07, 0.3), (0.032, 0.38), (0.026, 0.45), (0, 0.45)], "chrome", 14, lv=1)
    g.lathe((0, 0, 0), (0, -1, 0), [(0.018, 0.44), (0.012, 0.475), (0, 0.48)], "glow_cyan", 8, lv=0)
    g.hose([(0.08 * d, -0.05, 0.05), (0.16 * d, -0.16, 0.05), (0.05 * d, -0.3, 0.02)], 0.014, "red", 0.08, 6)
    g.box((-0.1 * d, -0.16, 0), (0.06, 0.1, 0.08), "petrol", bevel=0.01, lv=0)
    r.anchor(f"Schweissspitze{i}", tuple(wrist + Vector((0, -0.48, 0))), head)


# ------------------------------------------------------------------ interior
def hover_pad(b, c, axis, rad, colour="safety"):
    """Spare hover pad: shell, glowing coil, hub."""
    b.lathe(c, axis, [(0, 0), (rad * 0.8, 0), (rad, 0.05), (rad, 0.1), (rad * 0.92, 0.13), (rad * 0.8, 0.13)], "graphite", 24, lv=1)
    b.ring(c, axis, rad * 0.8, rad * 0.93, 0.1, 0.15, colour, 24, 0.008, lv=0)
    b.ring(c, axis, rad * 0.46, rad * 0.56, 0.08, 0.135, "glow_cyan", 24, 0, lv=0)
    b.lathe(c, axis, [(rad * 0.46, 0.1), (rad * 0.3, 0.14), (rad * 0.12, 0.15), (0, 0.15)], "hull", 18, lv=0)


def crate(b, pos, size, colour, yaw=0):
    """Chamfered spare part box with straps and handle."""
    m = b.sub(trs(pos, (0, yaw, 0)))
    w, h, d = size
    m.box((0, h / 2, 0), (w, h, d), colour, bevel=0.03, lv=1)
    for s in (-1, 1):
        m.box((s * w * 0.32, h / 2, 0), (0.05, h + 0.012, d + 0.012), "graphite", bevel=0, lv=0)
    m.box((0, h * 0.62, d / 2 + 0.004), (w * 0.3, h * 0.22, 0.016), "hull", bevel=0.004, lv=0)


def tool_wall(r, inside):
    """Back wall beside the bay: benches, tool boards, grinder, pads, bottles."""
    b = Pen(inside, None, True)
    # ---- long bench
    b.box((-4.85, 0.92, -5.3), (3.5, 0.08, 0.74), "wood", bevel=0.02, lv=1)
    b.box((-4.85, 0.86, -5.3), (3.54, 0.05, 0.78), "graphite", bevel=0.01, lv=0)
    for x, n, colour in ((-6.1, 4, "red"), (-4.85, 3, "safety"), (-3.6, 4, "red")):
        b.box((x, 0.47, -5.32), (0.9, 0.74, 0.66), colour, bevel=0.03, lv=1)
        for k in range(n):
            h = 0.64 / n
            y = 0.17 + h * (k + 0.5)
            b.box((x, y, -4.985), (0.8, h - 0.03, 0.02), "hull_shade" if colour == "safety" else "red", bevel=0.006, lv=0)
            b.box((x, y + h * 0.2, -4.965), (0.4, 0.024, 0.03), "chrome", bevel=0, lv=0)
    for x in (-5.48, -4.22):
        b.box((x, 0.12, -5.3), (0.34, 0.05, 0.6), "graphite", bevel=0, lv=0)
        crate(b, (x, 0.15, -5.32), (0.28, 0.24, 0.4), "sky" if x < -5 else "leaf")
    # vice, engine on its stand, parts trays, lamp
    b.box((-3.35, 1.0, -5.02), (0.2, 0.1, 0.2), "petrol", bevel=0.02, lv=0)
    for s in (-1, 1):
        b.box((-3.35, 1.09, -5.02 + s * 0.06), (0.24, 0.12, 0.045), "petrol", bevel=0.01, lv=0)
    b.tube((-3.35, 1.02, -4.94), (-3.35, 1.02, -4.84), 0.014, "chrome", 8, lv=0)
    b.tube((-3.45, 1.02, -4.85), (-3.25, 1.02, -4.85), 0.010, "chrome", 6, lv=0)
    e = b.sub(Matrix.Translation((-4.75, 0.96, -5.28)))
    e.box((0, 0.19, 0), (0.56, 0.26, 0.36), "hull_dark", bevel=0.03, lv=1)
    e.box((0, 0.04, 0), (0.66, 0.06, 0.3), "graphite", bevel=0.01, lv=0)
    for k in range(4):
        e.lathe((-0.2 + k * 0.135, 0.3, 0.02), Y, [(0.055, 0), (0.055, 0.12), (0.04, 0.15), (0, 0.15)], "safety" if k % 2 else "chrome", 12, lv=0)
        e.hose([(-0.2 + k * 0.135, 0.24, 0.17), (-0.2 + k * 0.135, 0.22, 0.27), (-0.2 + k * 0.135 + 0.05, 0.08, 0.27)], 0.02, "brass", 0.06, 7)
    e.lathe((0.29, 0.2, 0), X, [(0.13, 0), (0.13, 0.04), (0.04, 0.05), (0, 0.05)], "iron", 16, lv=0)
    for k in range(3):
        b.box((-6.2 + k * 0.28, 0.99, -5.42), (0.24, 0.06, 0.3), ("hazard", "sky", "leaf")[k], bevel=0.01, lv=0)
    b.hose([(-5.45, 0.96, -5.55), (-5.45, 1.35, -5.55), (-5.4, 1.5, -5.25)], 0.014, "chrome", 0.1, 6)
    b.lathe((-5.39, 1.46, -5.22), (0.1, -0.9, 0.3), [(0.02, -0.06), (0.04, -0.04), (0.1, 0.05), (0.09, 0.05), (0.05, 0.02), (0, 0.02)], "safety", 14, lv=0)
    b.lathe((-5.39, 1.46, -5.22), (0.1, -0.9, 0.3), [(0.05, 0.025), (0, 0.035)], "glow_warm", 10, lv=0)
    # bench grinder
    b.box((-5.85, 1.01, -5.05), (0.16, 0.1, 0.16), "graphite", bevel=0.01, lv=0)
    b.tube((-5.95, 1.12, -5.05), (-5.75, 1.12, -5.05), 0.075, "petrol", 14, lv=0)
    wheel = r.moving("Schleifscheibe", (-5.85, 1.12, -5.05), inside, "Spin", X, 720, "working", "bench grinder runs while an order is built")
    for s in (-1, 1):
        Pen(wheel, None, True).lathe((-5.85 + s * 0.14, 1.12, -5.05), (s, 0, 0), [(0.02, -0.04), (0.105, -0.022), (0.11, 0.0), (0.11, 0.035), (0.03, 0.04), (0.02, 0.06), (0, 0.06)], "tooth", 18, lv=1)
    # ---- tool board
    b.box((-4.85, 1.88, -5.66), (3.4, 1.3, 0.05), "petrol_dark", bevel=0.01, lv=1)
    for y in (1.25, 2.51):
        b.box((-4.85, y, -5.645), (3.5, 0.06, 0.08), "safety", bevel=0.01, lv=0)
    t = Pen(inside, bone_frame((0, 0, -5.632), X, Y, Z), True)
    for k in range(6):                                              # spanners by size
        m = t.sub(Matrix.Translation((-6.3 + k * 0.17, 1.95, 0)) @ Matrix.Rotation(math.radians(90), 4, 'Z'))
        m.plate(wrench(0.78 - k * 0.07, 0.065 - k * 0.005), 0.0, 0.025, "chrome", 0, lv=0)
    for k, c in enumerate(("red", "safety", "hazard", "sky", "leaf")):  # screwdrivers
        x = -5.15 + k * 0.11
        t.tube((x, 2.32, 0.03), (x, 2.12, 0.03), 0.024, c, 8, lv=0)
        t.tube((x, 2.12, 0.03), (x, 1.86, 0.03), 0.010, "chrome", 6, chamfer=0, lv=0)
    t.box((-4.35, 2.18, 0.03), (0.34, 0.11, 0.09), "iron", bevel=0.015, lv=0)                          # hammer
    t.box((-4.35, 1.85, 0.03), (0.05, 0.56, 0.04), "wood", bevel=0.01, lv=0)
    t.plate([(-5.2, 1.42), (-4.62, 1.5), (-4.62, 1.64), (-5.2, 1.7)], 0.005, 0.015, "chrome", 0, lv=0)   # saw
    t.box((-4.53, 1.58, 0.015), (0.18, 0.2, 0.035), "red", bevel=0.02, lv=0)
    for s in (-1, 1):                                                 # pliers
        t.hose([(-3.95 + s * 0.02, 2.3, 0.02), (-3.95 - s * 0.03, 2.12, 0.02), (-3.95 + s * 0.06, 1.98, 0.02), (-3.95 + s * 0.04, 1.78, 0.02)], 0.018, "red", 0.06, 6)
    t.ring((-3.6, 2.1, 0), Z, 0.15, 0.19, 0.0, 0.04, "hose", 20, lv=0)                                  # cable coil
    t.ring((-3.6, 2.1, 0), Z, 0.11, 0.15, 0.0, 0.055, "safety", 20, lv=0)
    for k in range(5):                                              # socket rail
        t.lathe((-4.2 + k * 0.12, 1.5, 0.0), Z, [(0.045 - k * 0.004, 0), (0.045 - k * 0.004, 0.08), (0.026, 0.08), (0.02, 0.05), (0, 0.05)], "chrome", 10, lv=0)
    t.box((-3.96, 1.4, 0.02), (0.64, 0.03, 0.04), "graphite", bevel=0, lv=0)
    for x in (-5.9, -3.8):                                            # strip lamps below the windows
        b.box((x, 2.68, -5.58), (1.5, 0.06, 0.16), "graphite", bevel=0.01, lv=0)
        b.box((x, 2.645, -5.56), (1.4, 0.016, 0.1), "glow_warm", bevel=0, lv=0)
    # ---- rack with spare hover pads
    for x in (-2.86, -1.86, -0.86):
        b.box((x, 1.25, -5.5), (0.08, 2.4, 0.1), "graphite", bevel=0.01, lv=1)
        b.box((x, 0.11, -5.3), (0.1, 0.06, 0.66), "graphite", bevel=0.01, lv=0)
    for y in (0.35, 1.42, 2.4):
        b.box((-1.86, y, -5.5), (2.08, 0.07, 0.08), "safety", bevel=0.01, lv=1)
    for i, (x, y) in enumerate(((-2.36, 0.88), (-1.36, 0.88), (-2.36, 1.92), (-1.36, 1.92))):
        b.box((x, y, -5.5), (0.1, 0.9, 0.05), "graphite", bevel=0, lv=0)
        hover_pad(b, (x, y, -5.45), (0, 0.0, 1), 0.42, ("safety", "hazard", "petrol", "safety")[i])
    # ---- gas bottles in their cage
    for k, c in enumerate(("red", "sky", "hazard", "leaf")):
        x = -0.35 + k * 0.33
        b.lathe((x, FL, -5.45), Y, [(0.12, 0), (0.14, 0.03), (0.14, 1.22), (0.1, 1.36), (0.05, 1.42), (0.05, 1.5), (0, 1.5)], c, 16, lv=1)
        b.ring((x, FL, -5.45), Y, 0.135, 0.146, 0.95, 1.05, "hull", 16, lv=0)
        b.tube((x - 0.05, 1.62, -5.45), (x + 0.05, 1.62, -5.45), 0.02, "brass", 8, lv=0)
        b.ring((x, 1.63, -5.45), Y, 0.035, 0.055, 0, 0.018, "red" if c != "red" else "hull", 10, lv=0)
    b.box((0.145, 0.75, -5.27), (1.44, 0.07, 0.04), "graphite", bevel=0, lv=0)
    b.box((0.145, 1.22, -5.27), (1.44, 0.07, 0.04), "graphite", bevel=0, lv=0)
    for x in (-0.58, 0.87):
        b.box((x, 0.9, -5.45), (0.05, 1.64, 0.4), "graphite", bevel=0.01, lv=0)
    b.hose([(0.64, 1.62, -5.45), (0.64, 1.95, -5.5), (1.3, 1.95, -5.5), (1.3, 2.7, -5.6)], 0.018, "red", 0.15, 6)
    # parts washer between bottles and shelf
    b.box((1.75, 0.5, -5.28), (1.0, 0.84, 0.72), "sky", bevel=0.04, lv=1)
    b.box((1.75, 0.94, -5.28), (1.06, 0.06, 0.78), "hull", bevel=0.02, lv=0)
    b.box((1.75, 0.975, -5.24), (0.8, 0.02, 0.5), "glow_cyan", bevel=0, lv=0)
    b.hose([(1.4, 0.95, -5.6), (1.4, 1.5, -5.6), (1.75, 1.6, -5.45), (1.75, 1.35, -5.25)], 0.022, "chrome", 0.15, 8)
    b.box((1.75, 1.75, -5.64), (0.8, 0.5, 0.06), "hull", bevel=0.02, lv=0)
    b.plate([(1.75 - 0.13, 1.62), (1.75 + 0.13, 1.62), (1.75, 1.88)], -5.615, -5.60, "hazard", 0, lv=0)


def shelves(r, inside):
    """Spare part shelf on the old collider (x 2.7..6.5, z -5.65..-4.95, 2.4 m)."""
    b = Pen(inside, None, True)
    for x in (2.75, 4.6, 6.45):
        for z in (-5.6, -5.0):
            b.box((x, 1.22, z), (0.08, 2.32, 0.08), "graphite", bevel=0.01, lv=1 if z > -5.3 else 0)
        for k in range(3):
            b.tube((x, 0.3 + k * 0.75, -5.6), (x, 0.75 + k * 0.75, -5.0), 0.014, "iron", 6, chamfer=0, lv=0)
    for y in (0.22, 0.92, 1.62, 2.32):
        b.box((4.6, y, -5.3), (3.8, 0.05, 0.7), "safety", bevel=0.01, lv=1)
        b.box((4.6, y + 0.03, -5.3), (3.7, 0.02, 0.6), "hull_shade", bevel=0, lv=0)
    y0, y1, y2, y3 = 0.26, 0.96, 1.66, 2.36
    for x, y, s, c in ((3.1, y0, (0.56, 0.46, 0.5), "petrol"), (3.75, y0, (0.56, 0.36, 0.5), "hazard"), (4.3, y0, (0.36, 0.5, 0.5), "violet"),
                       (5.05, y1, (0.66, 0.42, 0.5), "red"), (5.75, y1, (0.5, 0.5, 0.5), "leaf"), (6.2, y1, (0.28, 0.34, 0.5), "sky"),
                       (3.05, y2, (0.46, 0.4, 0.5), "safety"), (3.6, y2, (0.46, 0.3, 0.5), "sky"), (4.2, y2, (0.5, 0.44, 0.5), "hull")):
        crate(b, (x, y, -5.3), s, c)
    for k in range(3):                                                     # rolled cables
        b.ring((5.0 + k * 0.42, y0 + 0.17, -5.3), Z, 0.08, 0.17, -0.2, 0.2, ("hose", "red", "petrol")[k], 18, 0.02, lv=0)
    hover_pad(b, (3.3, y1 + 0.02, -5.3), Y, 0.3, "hazard")
    hover_pad(b, (3.3, y1 + 0.17, -5.3), Y, 0.3, "safety")
    b.lathe((4.1, y1, -5.3), Y, [(0.2, 0), (0.2, 0.02), (0.06, 0.06), (0.06, 0.4), (0.12, 0.42), (0.12, 0.5), (0, 0.5)], "chrome", 16, lv=0)
    for k in range(5):
        b.lathe((4.85 + k * 0.17, y2, -5.15 - (k % 2) * 0.2), Y, [(0.065, 0), (0.065, 0.24), (0.03, 0.29), (0.03, 0.33), (0, 0.33)], ("red", "sky", "leaf", "hazard", "violet")[k], 10, lv=0)
    b.tube((5.85, y2 + 0.2, -5.55), (5.85, y2 + 0.2, -5.05), 0.2, "hull_dark", 18, lv=0)
    b.tube((5.85, y2 + 0.2, -5.06), (5.85, y2 + 0.2, -5.03), 0.13, "safety", 14, lv=0)
    crate(b, (3.4, y3, -5.3), (0.9, 0.34, 0.5), "hull_shade", 4)
    crate(b, (5.5, y3, -5.3), (1.1, 0.3, 0.5), "petrol", -3)


def right_side(r, inside):
    """Compressor, hose reel, cabinet, bench with lamp and screens on the +x wall."""
    b = Pen(inside, None, True)
    # ---- compressor
    b.tube((6.3, 0.62, -4.35), (6.3, 0.62, -2.95), 0.3, "petrol", 24, chamfer=0.06, lv=1)
    for z in (-4.1, -3.2):
        b.ring((6.3, 0.62, z), Z, 0.295, 0.32, -0.04, 0.04, "safety", 24, lv=0)
        b.box((6.3, 0.2, z), (0.44, 0.26, 0.1), "graphite", bevel=0.02, lv=0)
    b.box((6.3, 1.0, -3.9), (0.4, 0.2, 0.5), "graphite", bevel=0.03, lv=1)
    for s in (-1, 1):
        z = -3.9 + s * 0.13
        b.lathe((6.3, 1.08, z), Y, [(0.1, 0), (0.1, 0.3), (0.12, 0.31), (0.12, 0.36), (0, 0.36)], "hull", 14, lv=0)
        for k in range(3):
            b.ring((6.3, 1.13 + k * 0.08, z), Y, 0.095, 0.135, 0, 0.022, "hull_dark", 14, 0, lv=0)
    b.tube((6.2, 1.08, -3.2), (6.5, 1.08, -3.2), 0.13, "hull", 16, lv=0)
    b.hose([(6.3, 1.42, -3.9), (6.3, 1.6, -3.9), (6.3, 1.6, -3.5), (6.3, 0.9, -3.4)], 0.028, "brass", 0.14, 8)
    P.gauge(inside, (5.985, 0.75, -3.65), 0.09, (-1, 0, 0))
    wheel = r.moving("Schwungrad0", (6.02, 1.1, -3.9), inside, "Spin", X, 400, "power", "compressor flywheel")
    q = Pen(wheel, None, True)
    q.ring((6.02, 1.1, -3.9), X, 0.2, 0.26, -0.035, 0.035, "safety", 28, lv=1)
    q.tube((5.97, 1.1, -3.9), (6.1, 1.1, -3.9), 0.06, "graphite", 12, lv=0)
    for k in range(3):
        q.box((6.02, 1.1, -3.9), (0.03, 0.42, 0.05), "graphite", rot=(k * 60, 0, 0), bevel=0, lv=0)
    # belt guard
    b.box((6.02, 1.09, -3.42), (0.05, 0.04, 0.6), "hose", bevel=0, lv=0)
    # ---- control cabinet
    b.box((6.46, 1.1, -2.1), (0.44, 2.0, 1.0), "hull", bevel=0.04, lv=1)
    b.box((6.235, 1.1, -2.1), (0.02, 1.8, 0.02), "graphite_dark", bevel=0, lv=0)
    b.box((6.46, 0.16, -2.1), (0.46, 0.16, 1.02), "graphite", bevel=0.02, lv=0)
    f = Pen(inside, bone_frame((6.24, 0, -2.1), Z, Y, (-1, 0, 0)), True)
    for s in (-1, 1):
        f.span((s * 0.06 - 0.015, s * 0.06 + 0.015), (0.95, 1.25), (0, 0.04), "chrome", 0.005, lv=0)
        f.louvre((s * 0.26 - 0.15, s * 0.26 + 0.15), (0.35, 0.75), (0.0, 0.025), 5)
    f.span((-0.42, -0.1), (1.45, 1.85), (0, 0.02), "screen", 0.005, lv=0)
    for k in range(4):
        f.span((-0.39, -0.36 + 0.06 * (k + 1)), (1.5 + k * 0.085, 1.54 + k * 0.085), (0.015, 0.026), "glow_cyan" if k != 2 else "glow_amber", 0, lv=0)
    for k in range(6):
        f.lathe((0.14 + (k % 3) * 0.11, 1.58 + (k // 3) * 0.14, 0), Z, [(0.03, 0), (0.03, 0.02), (0, 0.026)], ("glow_amber", "glow_cyan", "glow_red", "hazard", "leaf", "red")[k], 10, lv=0)
    for k in range(3):
        b.hose([(6.5, 2.08, -2.4 + k * 0.2), (6.5, 3.5, -2.4 + k * 0.2), (6.58, 4.45, -2.4 + k * 0.2)], 0.026, ("hose", "safety", "hose")[k], 0.2, 7)
    # ---- hose reel
    b.box((6.6, 2.35, -0.75), (0.16, 0.5, 0.3), "graphite", bevel=0.02, lv=0)
    reel = r.moving("Schlauchtrommel", (6.42, 2.35, -0.75), inside, "Turn", X, 200, "swing", "hose reel unwinds and rewinds")
    q = Pen(reel, None, True)
    for s in (-1, 1):
        q.lathe((6.42 + s * 0.1, 2.35, -0.75), (s, 0, 0), [(0.2, -0.015), (0.34, -0.015), (0.34, 0.015), (0.1, 0.02), (0, 0.02)], "safety", 24, lv=1)
    for k in range(4):
        q.ring((6.35 + k * 0.047, 2.35, -0.75), X, 0.2, 0.28, 0, 0.045, "hose", 14, 0, lv=0)
    for k in range(3):
        a = math.radians(k * 120)
        q.tube((6.295, 2.35 + 0.2 * math.sin(a), -0.75 + 0.2 * math.cos(a)), (6.31, 2.35 + 0.2 * math.sin(a), -0.75 + 0.2 * math.cos(a)), 0.05, "hull", 12, lv=0)
    b.hose([(6.58, 2.1, -0.52), (6.62, 1.3, -0.5), (6.62, 0.9, -0.35), (6.62, 1.35, -0.2)], 0.024, "hose", 0.25, 7)
    b.box((6.62, 1.4, -0.2), (0.07, 0.16, 0.07), "safety", bevel=0.01, lv=0)
    b.box((6.66, 1.45, -0.2), (0.08, 0.06, 0.12), "graphite", bevel=0, lv=0)
    # ---- bench on the old collider (x 5.6..6.6, z 0.5..2.7, 0.9 m)
    b.box((6.12, 0.86, 1.6), (1.0, 0.08, 2.2), "wood", bevel=0.02, lv=1)
    for z in (0.62, 2.58):
        b.box((6.12, 0.45, z), (0.86, 0.74, 0.08), "graphite", bevel=0.02, lv=1)
    b.box((6.15, 0.45, 1.15), (0.78, 0.66, 0.8), "red", bevel=0.03, lv=1)
    for k in range(4):
        b.box((5.755, 0.2 + k * 0.165, 1.15), (0.02, 0.14, 0.72), "red", bevel=0.005, lv=0)
        b.box((5.735, 0.24 + k * 0.165, 1.15), (0.03, 0.024, 0.36), "chrome", bevel=0, lv=0)
    crate(b, (6.15, 0.1, 2.0), (0.5, 0.4, 0.6), "sky")
    crate(b, (6.3, 0.9, 2.42), (0.36, 0.26, 0.34), "red")
    b.box((6.58, 1.45, 1.6), (0.06, 0.96, 2.2), "petrol_dark", bevel=0.01, lv=1)
    f = Pen(inside, bone_frame((6.545, 0, 1.6), Z, Y, (-1, 0, 0)), True)
    for s, c in ((-1, "glow_cyan"), (0, "glow_amber")):
        f.span((s * 0.62 - 0.26 - 0.1, s * 0.62 + 0.26 - 0.1), (1.35, 1.75), (0.02, 0.06), "graphite", 0.012, lv=0)
        f.span((s * 0.62 - 0.22 - 0.1, s * 0.62 + 0.22 - 0.1), (1.39, 1.71), (0.05, 0.066), "screen", 0, lv=0)
        for k in range(4):
            f.span((s * 0.62 - 0.28, s * 0.62 - 0.22 + 0.07 * ((k * 2) % 5)), (1.43 + k * 0.07, 1.46 + k * 0.07), (0.06, 0.072), c, 0, lv=0)
    for k in range(5):
        m = f.sub(Matrix.Translation((0.42 + k * 0.13, 1.5, 0)) @ Matrix.Rotation(math.radians(90), 4, 'Z'))
        m.plate(wrench(0.6 - k * 0.06, 0.05 - k * 0.004), 0.0, 0.02, "chrome", 0, lv=0)
    b.lathe((6.3, 0.9, 1.45), Y, [(0.13, 0), (0.13, 0.03), (0.03, 0.05), (0.03, 0.12), (0, 0.12)], "graphite", 14, lv=0)          # drone under repair
    b.box((6.3, 1.06, 1.45), (0.2, 0.08, 0.2), "hull", bevel=0.02, lv=0)
    for s in (-1, 1):
        for e in (-1, 1):
            b.tube((6.3, 1.06, 1.45), (6.3 + s * 0.16, 1.08, 1.45 + e * 0.2), 0.014, "graphite", 6, lv=0)
            b.ring((6.3 + s * 0.16, 1.08, 1.45 + e * 0.2), Y, 0.05, 0.065, -0.015, 0.02, "safety", 14, 0.004, lv=0)
    b.box((5.82, 0.915, 1.0), (0.3, 0.03, 0.4), "hose", bevel=0.005, lv=0)
    b.tube((5.8, 0.95, 0.85), (5.86, 0.95, 1.12), 0.022, "safety", 8, lv=0)


def carousel(r, inside):
    x, z = 2.4, -3.0
    b = Pen(inside, None, True)
    b.lathe((x, FL, z), Y, [(0.52, 0), (0.52, 0.05), (0.42, 0.12), (0.2, 0.16), (0, 0.16)], "graphite", 24, lv=1)
    b.ring((x, FL, z), Y, 0.42, 0.5, 0.05, 0.08, "hazard", 24, lv=0)
    part = r.moving("Werkzeugkarussell", (x, FL + 0.16, z), inside, "Spin", Y, 20, "working", "tool carousel turns while an order is built (stepping by 60 degrees looks best)")
    q = Pen(part, None, True)
    q.tube((x, FL + 0.15, z), (x, 2.2, z), 0.075, "chrome", 16, lv=1)
    for y, rad, c in ((0.42, 0.6, "safety"), (1.02, 0.56, "hull"), (1.62, 0.52, "safety")):
        plan(part, y, True).plate([(x + rad * math.cos(math.radians(a)), z + rad * math.sin(math.radians(a))) for a in range(0, 360, 60)], 0, 0.05, c, 0.015, lv=1)
        q.ring((x, y, z), Y, 0.07, 0.13, 0.04, 0.1, "graphite", 14, lv=0)
    q.lathe((x, 2.18, z), Y, [(0.2, 0), (0.24, 0.03), (0.24, 0.09), (0.12, 0.14), (0, 0.15)], "petrol", 18, lv=1)
    q.ring((x, 2.2, z), Y, 0.235, 0.25, 0.02, 0.06, "glow_cyan", 18, 0, lv=0)
    colours = ("red", "sky", "hazard", "leaf", "violet", "petrol")
    for k in range(6):
        m = q.sub(Matrix.Translation((x, 0, z)) @ Matrix.Rotation(math.radians(30 + 60 * k), 4, 'Y'))
        # lower tray: boxes, middle: drill heads, upper: hanging power tools
        m.box((0.36, 0.58, 0), (0.2, 0.22, 0.24), colours[k], bevel=0.02, lv=0)
        m.lathe((0.36, 1.07, 0), Y, [(0.07, 0), (0.07, 0.1), (0.05, 0.12), (0.045, 0.3), (0, 0.4)], "tooth" if k % 2 else "chrome", 10, lv=0)
        m.box((0.36, 1.72, 0), (0.22, 0.12, 0.09), colours[(k + 2) % 6], bevel=0.02, lv=0)
        m.box((0.31, 1.82, 0), (0.08, 0.12, 0.07), "graphite", bevel=0.01, lv=0)
        m.tube((0.46, 1.73, 0), (0.54, 1.73, 0), 0.024, "chrome", 8, lv=0)


def extras(r, inside):
    """Ceiling lights, duct, cable trays, barrels beside arm 0."""
    b = Pen(inside, None, True)
    for x, z, w, d in ((3.0, -2.6, 0.22, 3.4), (4.9, -2.6, 0.22, 3.4), (-4.6, 4.5, 3.2, 0.22), (-0.8, 4.5, 3.2, 0.22), (3.6, 4.5, 3.2, 0.22)):
        b.box((x, 4.42, z), (w + 0.08, 0.12, d + 0.08), "graphite", bevel=0.02, lv=1)
        b.box((x, 4.35, z), (w, 0.03, d), "glow_warm", bevel=0, lv=1)
    b.tube((6.28, 4.1, -5.6), (6.28, 4.1, 5.6), 0.24, "hull_shade", 16, lv=1)
    for k in range(5):
        b.ring((6.28, 4.1, -4.8 + k * 2.4), Z, 0.235, 0.27, -0.04, 0.04, "graphite", 16, lv=0)
        b.box((6.28, 4.4, -4.8 + k * 2.4), (0.05, 0.2, 0.05), "graphite", bevel=0, lv=0)
    for z in (-3.2, 0.0, 3.2):
        b.box((6.06, 4.0, z), (0.06, 0.2, 0.5), "graphite_dark", rot=(0, 0, -25), bevel=0, lv=0)
        for k in range(3):
            b.box((6.035, 3.95 + k * 0.05, z), (0.05, 0.012, 0.46), "hull", bevel=0, lv=0)
    # cable tray along the ceiling between footpath and bay
    for s in (-1, 1):
        b.box((2.3, 4.3, s * 0.11 + 2.95), (8.6, 0.08, 0.02), "iron", bevel=0, lv=0)
    for k in range(18):
        b.box((-1.8 + k * 0.48, 4.27, 2.95), (0.03, 0.02, 0.22), "iron", bevel=0, lv=0)
    for k, c in enumerate(("hose", "safety", "sky")):
        b.tube((-1.9, 4.3, 2.89 + k * 0.06), (6.5, 4.3, 2.89 + k * 0.06), 0.022, c, 6, chamfer=0, lv=0)
    for x in (-1.6, 1.0, 3.6, 6.0):
        for s in (-1, 1):
            b.tube((x, 4.3, 2.95 + s * 0.12), (x, 4.5, 2.95 + s * 0.12), 0.010, "iron", 5, chamfer=0, lv=0)
    # barrels and crate stack in the corner behind arm 0
    for x, z, c in ((-6.36, 2.62, "sky"), (-6.36, 3.22, "safety")):
        b.lathe((x, FL, z), Y, [(0.26, 0), (0.28, 0.02), (0.28, 0.26), (0.295, 0.28), (0.28, 0.30), (0.28, 0.56), (0.295, 0.58), (0.28, 0.60), (0.28, 0.82), (0.26, 0.84), (0.25, 0.80), (0, 0.80)], c, 20, lv=1)
        b.tube((x + 0.12, FL + 0.79, z), (x + 0.12, FL + 0.83, z), 0.035, "graphite", 8, lv=0)
    # fire extinguisher beside the cabinet, first aid box on the wall between bench and footpath
    f = wall_pen(inside, "right", HX, True)
    f.lathe((-1.42, 0.75, -0.40), Y, [(0.07, 0), (0.085, 0.02), (0.085, 0.4), (0.04, 0.46), (0.03, 0.52), (0, 0.52)], "red", 14, lv=0)
    f.box((-1.42, 0.95, -0.315), (0.22, 0.6, 0.02), "hull", bevel=0.005, lv=0)
    f.box((2.84, 1.65, -0.34), (0.36, 0.36, 0.08), "hull", bevel=0.02, lv=0)
    f.box((2.84, 1.65, -0.384), (0.2, 0.06, 0.012), "leaf", bevel=0, lv=0)
    f.box((2.84, 1.65, -0.384), (0.06, 0.2, 0.012), "leaf", bevel=0, lv=0)
    # ceiling beams over the working side
    for x in (1.6, 3.9, 5.6):
        b.box((x, 4.43, 0), (0.16, 0.14, 11.3), "lining_shade", bevel=0, lv=1)
    for z in (-4.4, 2.1):
        b.box((3.9, 4.45, z), (5.4, 0.1, 0.12), "lining_shade", bevel=0, lv=1)


# ------------------------------------------------------------------ console
def console(r):
    p = r.part("Pult")
    cx = 4.5
    f = side(p, cx, True)
    body = [(0.22, FL), (0.70, FL), (0.70, 0.2), (0.78, 0.3), (0.78, 0.93), (0.26, 1.24), (0.22, 1.24)]
    f.plate(body, -0.86, 0.86, "hull", 0.025, lv=1)
    cheek = [(0.2, FL), (0.8, FL), (0.8, 0.96), (0.27, 1.3), (0.2, 1.3)]
    for s in (-1, 1):
        f.plate(cheek, *sorted((s * 0.85, s * 0.94)), "safety", 0.02, lv=1)
    b = Pen(p, None, True)
    front = Pen(p, bone_frame((cx, 0, 0.78), X, Y, Z), True)
    front.panel((-0.8, 0.8), (0.36, 0.86), (-0.01, 0.014), "petrol", 0.08, bevel=0.008, rivets=True, lv=0)
    front.span((-0.5, 0.5), (0.59, 0.63), (0.01, 0.022), "glow_cyan", 0, lv=0)
    front.span((-0.8, 0.8), (FL, 0.19), (-0.1, -0.06), "graphite_dark", 0, lv=0)
    # desk surface
    up = Vector((0, 0.31, -0.52)).normalized()
    d = Pen(p, bone_frame((cx, 1.085, 0.52), X, up, Vector(X).cross(up) * -1 if Vector(X).cross(up).y < 0 else Vector(X).cross(up)), True)
    d.span((-0.82, 0.82), (-0.27, 0.27), (-0.005, 0.012), "graphite", 0.005, lv=1)
    d.span((-0.36, 0.36), (-0.2, 0.22), (0.01, 0.03), "graphite_dark", 0.005, lv=0)
    d.span((-0.33, 0.33), (-0.17, 0.19), (0.025, 0.035), "screen", 0, lv=0)
    for k in range(5):
        h = (0.1, 0.2, 0.15, 0.26, 0.12)[k]
        d.span((-0.29 + k * 0.06, -0.25 + k * 0.06), (-0.14, -0.14 + h), (0.03, 0.041), "glow_cyan", 0, lv=0)
    for k in range(4):
        d.span((0.05, 0.14 + 0.05 * ((k * 3) % 4)), (-0.12 + k * 0.075, -0.09 + k * 0.075), (0.03, 0.041), "glow_amber" if k == 1 else "glow_cyan", 0, lv=0)
    for k in range(12):
        d.box((-0.73 + (k % 4) * 0.09, 0.14 - (k // 4) * 0.12, 0.02), (0.06, 0.07, 0.03), ("safety", "hull", "hull", "petrol", "hull", "hazard", "hull", "hull", "red", "hull", "petrol", "hull")[k], bevel=0.008, lv=0)
    for s in (0, 1):
        d.span((0.5 + s * 0.14 - 0.015, 0.5 + s * 0.14 + 0.015), (-0.18, 0.16), (0.01, 0.016), "hose", 0, lv=0)
        d.box((0.5 + s * 0.14, (0.05, -0.08)[s], 0.04), (0.08, 0.05, 0.06), "safety", bevel=0.01, lv=0)
    d.tube((0.74, 0.08, 0.01), (0.74, 0.08, 0.04), 0.045, "graphite", 12, lv=0)
    d.tube((0.74, 0.08, 0.04), (0.74, 0.08, 0.075), 0.035, "red", 12, lv=0)
    # posts of the overhead screen
    for s in (-1, 1):
        x = cx + s * 0.8
        b.box((x, 1.05, 0.3), (0.12, 1.95, 0.14), "graphite", bevel=0.02, lv=1)
        b.box((x, 2.25, 0.3), (0.09, 0.6, 0.1), "graphite", bevel=0.01, lv=1)
        b.box((x, 1.5, 0.3), (0.15, 0.14, 0.17), "safety", bevel=0.02, lv=0)
        b.hose([(x - s * 0.02, 0.4, 0.22), (x - s * 0.02, 2.5, 0.22)], 0.018, lv=0)
        b.box((x, 0.12, 0.34), (0.2, 0.08, 0.3), "graphite", bevel=0.01, lv=0)
        b.tube((x - s * 0.1, 2.45, 0.3), (x + s * 0.07, 2.45, 0.3), 0.06, "safety", 14, lv=0)
    screen = r.moving("Schirm", (cx, 2.45, 0.3), p, "Turn", X, 10, "door", "overhead screen tilts down to greet whoever comes in")
    q = Pen(screen, Matrix.Translation((cx, 2.45, 0.3)) @ Matrix.Rotation(math.radians(8), 4, 'X'), True)
    q.plate(cut_rect(-0.92, 0.92, -0.46, 0.46, 0.1), -0.05, 0.05, "hull", 0.015, lv=1)
    q.plate(cut_rect(-0.86, 0.86, -0.40, 0.40, 0.08), 0.04, 0.06, "screen", 0, lv=1)
    q.louvre((-0.5, 0.5), (-0.25, 0.25), (-0.085, -0.045), 7)
    s = q.sub(Matrix.Translation((-0.45, 0.02, 0.0)))
    s.plate(gear_outline(0.2, 0.26, 10), 0.055, 0.066, "glow_cyan", 0, lv=0)
    s.lathe((0, 0, 0), Z, [(0.11, 0.067), (0, 0.068)], "screen", 16, lv=0)
    q.plate([(-0.02, -0.08), (0.52, -0.08), (0.68, 0.0), (0.5, 0.06), (0.34, 0.07), (0.24, 0.17), (0.06, 0.17), (0.0, 0.07)], 0.055, 0.066, "glow_amber", 0, lv=0)
    for e in (0.1, 0.46):
        q.span((e, e + 0.14), (-0.15, -0.11), (0.055, 0.066), "glow_cyan", 0, lv=0)
    for k in range(6):
        q.span((-0.05 + k * 0.13, 0.04 + k * 0.13), (-0.3, -0.26), (0.055, 0.066), "glow_cyan" if k < 4 else "petrol", 0, lv=0)
    q.span((-0.05, 0.75), (0.27, 0.30), (0.055, 0.066), "glow_cyan", 0, lv=0)
    q.span((-0.72, -0.18), (-0.32, -0.29), (0.055, 0.066), "glow_amber", 0, lv=0)
    # hologram over the rear edge of the desk
    hc = (cx, 1.52, 0.42)
    b.lathe((cx, 1.2, 0.36), Y, [(0.2, -0.06), (0.2, 0.05), (0.16, 0.08), (0, 0.08)], "graphite", 20, lv=0)
    b.ring((cx, 1.2, 0.36), Y, 0.1, 0.14, 0.07, 0.09, "glow_cyan", 20, 0, lv=0)
    hc = (cx, 1.6, 0.36)
    ring = r.moving("Hologrammring", (cx, 1.42, 0.36), p, "Spin", Y, -40, "power", "light ring turns against the hologram")
    q = Pen(ring, None, True)
    q.ring((cx, 1.42, 0.36), Y, 0.27, 0.285, -0.005, 0.005, "glow_cyan", 32, 0, lv=1)
    for k in range(8):
        a = math.radians(k * 45)
        q.sub(trs((cx + 0.31 * math.cos(a), 1.42, 0.36 + 0.31 * math.sin(a)), (0, -k * 45, 0))).box((0, 0, 0), (0.04, 0.01, 0.05 if k % 2 else 0.1), "glow_cyan", bevel=0, lv=0)
    holo = r.moving("Hologramm", hc, p, "Spin", Y, 25, "power", "vehicle hologram turns over the console")
    q = Pen(holo, Matrix.Translation(hc) @ bone_frame((0, 0, 0), Z, Y, X), True)
    q.plate([(-0.2, 0.0), (0.12, -0.02), (0.22, 0.02), (0.2, 0.06), (0.1, 0.09), (0.02, 0.05), (-0.1, 0.06), (-0.16, 0.1), (-0.22, 0.09)], -0.035, 0.035, "glow_cyan", 0.008, lv=1)
    q.box((0.1, 0.12, 0), (0.02, 0.05, 0.16), "glow_cyan", bevel=0, lv=0)
    for u in (-0.15, 0.15):
        q.lathe((u, -0.06, 0), Y, [(0, -0.015), (0.06, -0.01), (0.07, 0.01), (0.03, 0.02), (0, 0.025)], "glow_cyan", 14, lv=0)
    return p


def wall_fan(r, hall):
    u, v = -3.95, 2.95
    part = r.moving("Luefter2", (6.87, v, u), hall, "Spin", X, 240, "working", "wall fan over the compressor runs while the arms weld")
    Pen(part).fan((6.87, v, u), X, 0.69, 7, "hull_shade", "safety", 0.11)


def build(r):
    floor(r)
    hall = walls(r)
    gate(r, hall)
    door_leaves(r, hall)
    wall_fan(r, hall)
    top = roof(r)
    emblem(r, hall, top)
    inside = r.part("Einrichtung")
    tool_wall(r, inside)
    shelves(r, inside)
    right_side(r, inside)
    carousel(r, inside)
    extras(r, inside)
    crane(r, inside)
    arm(r, inside, 0, (-5.35, 2.72), 1)
    arm(r, inside, 1, (0.35, -4.58), -1)
    console(r)
    colliders(r)


def colliders(r):
    t = 0.3
    gz0, gz1, gh = GATE
    dx0, dx1, dh = DOOR
    # ---- the old proxies, unchanged
    r.collider("Wand_Rueck", (0, H / 2, -HZ + t / 2), (14, H, t))
    r.collider("Wand_Rechts", (HX - t / 2, H / 2, 0), (t, H, 12 - 2 * t))
    r.collider("Wand_VornL", ((-HX + dx0) / 2, H / 2, HZ - t / 2), (dx0 + HX, H, t))
    r.collider("Wand_VornR", ((HX + dx1) / 2, H / 2, HZ - t / 2), (HX - dx1, H, t))
    r.collider("Wand_Tuersturz", ((dx0 + dx1) / 2, (dh + H) / 2, HZ - t / 2), (dx1 - dx0, H - dh, t))
    r.collider("Wand_LinksA", (-HX + t / 2, H / 2, (-HZ + t + gz0) / 2), (t, H, gz0 + HZ - t))
    r.collider("Wand_LinksB", (-HX + t / 2, H / 2, (HZ - t + gz1) / 2), (t, H, HZ - t - gz1))
    r.collider("Wand_Torsturz", (-HX + t / 2, (gh + H) / 2, (gz0 + gz1) / 2), (t, H - gh, gz1 - gz0))
    r.collider("Dach", (0, H + 0.2, 0), (14, 0.4, 12))
    r.collider("Boden", (0, -0.46, 0), (14, 1.08, 12))
    r.collider("Regal", (4.6, 1.2, -5.3), (3.8, 2.4, 0.7))
    r.collider("Werkbank", (6.1, 0.45, 1.6), (1.0, 0.9, 2.2))
    r.collider("Pult", (4.5, 0.65, 0.5), (1.9, 1.3, 0.6))
    # ---- new furniture
    r.collider("Werkzeugwand", (-2.15, 1.25, -5.3), (9.1, 2.5, 0.8))
    r.collider("Arm0", (-5.35, 1.0, 2.72), (0.96, 2.0, 0.96))
    r.collider("Arm1", (0.35, 1.0, -4.52), (0.96, 2.0, 0.96))
    r.collider("Pultschirm", (4.5, 2.15, 0.3), (1.9, 1.7, 0.3))
    r.collider("Werkbankwand", (6.33, 1.45, 1.6), (0.54, 1.1, 2.2))
    r.collider("Faesser", (-6.36, 0.5, 2.92), (0.66, 1.0, 1.24))
    r.collider("Karussell", (2.4, 1.2, -3.0), (1.1, 2.4, 1.1))
    r.collider("Kompressor", (6.33, 1.1, -2.9), (0.74, 2.2, 3.2))
    r.collider("Oberlicht", (-2.5, 5.12, -1.0), (7.1, 0.48, 4.9))
    r.collider("Dachluefter", (3.75, 5.1, -4.1), (3.9, 0.5, 1.9))
    r.collider("Klimageraet", (2.6, 5.1, -1.32), (1.8, 0.5, 1.2))


# Working picture: signal values (gebaeude_kit: MOTION TABLE) and the seconds the Spin parts have turned.
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.6}
WORK_SECONDS = 1.3
