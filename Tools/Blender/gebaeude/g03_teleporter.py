"""g03 Feldteleporter (Building_Teleporter): 4 x 4 m round pad between two charging pylons with a gyroscope halo above.

Unity space, metres, +z = front. Drop-in replacement of the old model (Tools/Blender/buildings/models_buildings.py):
round platform r 1.9 with its deck at 0.3 m, the arrival point "Ankunft" (0, 0.3, 0) in the middle, two pylons in the old
"Arm" boxes at x +-1.65, z -0.45 (0.5 x 2.4 x 0.75 m), console on the ground at (1.3, 0, 1.5) with the anchor "Bedienpult",
status lamp at (-1.5, 1.7, 1.5) on a post. No ports, no level marks. Top below 3.6 m (BuildingModels.BodyHeight).

The pad: static centre disc with the arrival mark, two counter-turning floor rings, seven field mirrors on the ledge that
tilt up while a transfer runs. Each pylon: a crystal charging core behind two shutters, a coil cage turning around it,
two arc emitters on top that lean towards the pad, a fan at the back. The pylons carry curved arms up to a static halo,
in which three nested rings lie flat at rest and tumble like a gyroscope while the field is working, with the focus
crystal in the middle. Console with a destination globe, a selector dial and a lever.

Collider-free above the pad (the game puts an arriving player there, BuildingRegistry.TryArrival): nothing solid below
the halo inside r 0.6. The old proxies are kept; the lamp post gets its own small box ("Lampe").
"""
import math

from mathutils import Matrix, Vector

import pump_kit as P
from gebaeude_kit import Pen, X, Y, Z, axis_frame, bone_frame, cut_rect, trs
from g_hilfe_vtd import arc_tube, ball, fan_unit, moving, plan, plaque, screen_bars, side, status_lamp, torus  # noqa: F401

NAME = "Building_Teleporter"
DESCRIPTION = ("Feldteleporter 4 x 4 m: runde Plattform mit Ankunftspunkt, zwei gegenlaeufige Bodenringe, Feldspiegel, zwei "
               "Ladepylone mit Kristallkern, Blenden, Spulenkaefig und Bogenemittern, Halo mit drei Kreiselringen und "
               "Fokuskristall, Pult mit Zielglobus. Bewegte Teile siehe moving.")
SIZE = 4.0
FOOTPRINT = (4.0, 4.0)
HEIGHT = 3.6
LEVELS = 0
PARTS = ()
NO_PORT = True
ANCHORS = ("Ankunft",)
AO_REACH = 0.3

DECK = 0.3                                  # top of the pad
LEDGE = 0.16                                # top of the outer ledge
R_DECK, R_LEDGE = 1.72, 1.9                 # radius of the deck drum and of the base
PY = (1.65, -0.45)                          # pylon centre (x mirrored)
HALO_Y = 3.08                               # centre of the halo and of the gyroscope
CONSOLE = (1.3, 1.5)
LAMP = (-1.5, 1.5)
MIRRORS = (15, 90, 130, 165, 230, 270, 310)  # angles (degrees, from +x towards +z) of the field mirrors on the ledge

CLEAR = (
    ("arriving player", (-0.34, DECK + 0.03, -0.34), (0.34, 2.5, 0.34), ()),
    ("walk off to the front", (-1.2, 0.42, 0.4), (0.85, 2.2, 1.7), ()),
    ("walk off to the back", (-1.0, 0.42, -1.7), (1.0, 2.2, -0.5), ()),
    ("walk off to the right", (1.15, 0.42, 0.1), (1.75, 2.2, 1.0), ()),
    ("walk off to the left", (-1.75, 0.42, 0.1), (-1.15, 2.2, 1.2), ()),
    ("player at the console", (0.9, 0.05, 1.84), (1.7, 2.0, 2.0), ()),
)
# The destination globe and its ring are light above the console, not a body.
UNCOVERED_OK = ("Zielkugel", "Zielring")

VIEWS = (
    ("vorne", (5.0, 3.2, 6.4), (0.0, 1.5, 0.0), 40, (0.9, 0, 2.6, 200)),
    ("hinten", (-5.4, 3.6, -5.6), (0.0, 1.6, -0.2), 40, (-1.4, 0, -2.5, 20)),
    ("links", (-6.6, 2.0, 1.4), (0.0, 1.6, -0.2), 40, None),
    ("dach", (2.6, 7.4, 3.6), (0.0, 2.0, -0.2), 44, None),
    ("pylon", (-0.2, 1.7, 1.6), (1.55, 1.4, -0.45), 50, None),
    ("halo", (1.4, 2.0, 2.2), (0.0, 3.0, -0.1), 50, None),
    ("pult", (0.6, 1.9, 3.0), (1.3, 1.0, 1.45), 46, None),
)
WORK_VIEWS = (
    ("vorne", (5.0, 3.2, 6.4), (0.0, 1.5, 0.0), 40, (0.0, DECK, 0.0, 180)),
    ("halo", (1.8, 1.6, 2.8), (0.0, 2.8, -0.1), 48, None),
)


def part_named(r, name):
    return next(x for x in r.parts if x.name == name)


def polar(a, r, y):
    return (r * math.cos(math.radians(a)), y, r * math.sin(math.radians(a)))


# ------------------------------------------------------------------ platform
def platform(r):
    p = r.part("Plattform")
    b = Pen(p)
    lod2 = r.lod == 2
    # base drum with the ledge, deck drum, groove floor under the turning rings
    b.lathe((0, 0, 0), Y, [(0, 0), (R_LEDGE, 0), (R_LEDGE + 0.02, 0.025), (R_LEDGE + 0.02, 0.125), (R_LEDGE, LEDGE), (R_DECK, LEDGE)]
            + ([(R_DECK, 0.28), (R_DECK - 0.02, DECK), (0, DECK)] if lod2 else [(R_DECK, 0.27), (R_DECK - 0.03, DECK), (1.44, DECK),
                                                                                   (1.44, 0.22), (0, 0.22)]), "graphite", 64, lv=2)
    if lod2:
        b.ring((0, DECK, 0), Y, 0.5, 0.56, 0, 0.006, "glow_cyan", 32, 0, lv=2)
        return p
    # bumper band and glow line around the base
    torus(b, (0, 0.075, 0), Y, R_LEDGE + 0.03, 0.035, "safety", 96, 8, lv=1)
    b.ring((0, 0.0, 0), Y, R_LEDGE - 0.1, R_LEDGE + 0.004, LEDGE - 0.002, LEDGE + 0.004, "graphite_dark", 64, 0, lv=1)
    b.ring((0, 0, 0), Y, R_DECK - 0.002, R_DECK + 0.012, 0.2, 0.23, "glow_cyan", 64, 0, lv=1)
    for k in range(24):                                          # ribs on the base drum
        a = k * 15 + 7.5
        b.sub(trs(polar(a, R_LEDGE + 0.02, 0.075), (0, -a, 0))).box((0, 0, 0), (0.03, 0.09, 0.05), "graphite_dark", bevel=0, lv=0)
    # outer deck rim: hull ring, bolts, glow ring, hazard arcs at the front and the back
    b.ring((0, 0, 0), Y, 1.44, R_DECK - 0.03, DECK - 0.02, DECK + 0.004, "floor", 64, 0.004, lv=1)
    b.ring((0, 0, 0), Y, 1.55, 1.57, DECK, DECK + 0.01, "glow_cyan", 64, 0, lv=0)
    for k in range(32):
        a = k * 360 / 32
        b.screw(polar(a, 1.5, DECK + 0.004), Y, 0.014)
        b.screw(polar(a + 5.6, 1.64, DECK + 0.004), Y, 0.014)
    for a0 in (60, 240):
        for k in range(10):
            a = a0 + k * 6
            q = b.sub(trs(polar(a, 1.63, DECK), (0, -a, 0)))
            q.box((0, 0.004, 0), (0.07, 0.008, 0.035), "hazard", rot=(0, 35, 0), bevel=0, lv=0)
    # groove walls between the rings (dark), so the rings run in channels
    for r0, r1 in ((0.6, 0.64), (1.0, 1.04), (1.4, 1.44)):
        b.ring((0, 0, 0), Y, r0, r1, 0.22, 0.24, "graphite_dark", 64, 0, lv=1)
    # centre disc with the arrival mark
    b.lathe((0, 0.22, 0), Y, [(0.6, 0), (0.6, 0.075), (0.59, 0.08), (0, 0.08)], "hull", 48, lv=1)
    b.ring((0, DECK, 0), Y, 0.5, 0.56, -0.004, 0.006, "glow_cyan", 48, 0, lv=1)
    b.lathe((0, DECK, 0), Y, [(0.46, -0.002), (0.46, 0.004), (0, 0.004)], "petrol", 6, lv=0)          # hexagon
    for k in range(6):
        a = k * 60 + 30
        ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
        arrow = [(0.33 + u, w) for u, w in ((-0.09, -0.04), (0.06, 0.0), (-0.09, 0.04), (-0.05, 0.0))]
        plan(p, DECK + 0.004).plate([(u * ca - w * sa, u * sa + w * ca) for u, w in arrow], 0.0, 0.004, "glow_mint", 0, lv=0)
    b.lathe((0, DECK + 0.004, 0), Y, [(0.13, 0), (0.13, 0.004), (0.09, 0.006), (0, 0.006)], "glow_cyan", 24, lv=0)
    b.ring((0, DECK + 0.004, 0), Y, 0.17, 0.2, 0, 0.004, "hull", 32, 0, lv=0)
    # front step and a hazard edge
    for a0, a1 in ((72, 108), (252, 288)):
        prof = []
        for k in range(9):
            a = math.radians(a0 + (a1 - a0) * k / 8)
            prof.append((2.04 * math.cos(a), 2.04 * math.sin(a)))
        for k in range(8, -1, -1):
            a = math.radians(a0 + (a1 - a0) * k / 8)
            prof.append((1.85 * math.cos(a), 1.85 * math.sin(a)))
        plan(p).plate(prof, 0.0, 0.15, "graphite", 0.02, lv=1)
        for k in range(7):
            a = a0 + 2.5 + k * (a1 - a0 - 5) / 6
            b.sub(trs(polar(a, 1.97, 0.15), (0, -a, 0))).box((0, 0.003, 0), (0.1, 0.006, 0.03), "hazard", rot=(0, 30, 0), bevel=0, lv=0)
    # slots for the field mirrors on the ledge
    for a in MIRRORS:
        q = b.sub(trs(polar(a, 1.8, LEDGE), (0, -a, 0)))
        q.box((0, 0.002, 0), (0.18, 0.004, 0.34), "graphite_dark", bevel=0, lv=0)
        for s in (-1, 1):
            q.box((0.07, 0.012, s * 0.165), (0.04, 0.02, 0.02), "graphite", bevel=0, lv=0)                # hinge blocks
    # ground junction box at the back with cables into the pad
    b.box((0.0, 0.12, -1.93), (0.56, 0.24, 0.12), "hull_dark", bevel=0.02, lv=1)
    b.box((0.0, 0.2, -1.995), (0.42, 0.06, 0.01), "glow_amber", bevel=0, lv=0)
    for k, c in enumerate(("hose", "safety", "sky")):
        x = -0.16 + k * 0.16
        b.hose([(x, 0.08, -1.99), (x, 0.04, -2.01), (x, 0.02, -2.02)], 0.018, c, 0.03, 6, lv=0)
    return p


def floor_rings(r, p):
    outer = moving(r, "Bodenring0", (0, 0.22, 0), p, "Spin", Y, 8, "power", "outer floor ring turns slowly while the pad has power")
    q = Pen(outer)
    q.lathe((0, 0.225, 0), Y, [(1.045, 0), (1.395, 0), (1.395, 0.07), (1.385, 0.075), (1.055, 0.075), (1.045, 0.07)], "floor", 64, lv=1)
    for k in range(16):
        a = k * 22.5
        s = q.sub(trs(polar(a, 1.22, DECK), (0, -a, 0)))
        s.box((0, 0.003, 0), (0.24, 0.006, 0.05), "floor_light", bevel=0, lv=0)
        if k % 2 == 0:
            s.box((0.15, 0.003, 0.09), (0.05, 0.006, 0.05), "glow_cyan", bevel=0, lv=0)
    inner = moving(r, "Bodenring1", (0, 0.22, 0), p, "Spin", Y, -25, "working", "inner floor ring turns the other way during a transfer")
    q = Pen(inner)
    q.lathe((0, 0.225, 0), Y, [(0.645, 0), (0.995, 0), (0.995, 0.07), (0.985, 0.075), (0.655, 0.075), (0.645, 0.07)], "graphite", 48, lv=1)
    for k in range(12):
        a = k * 30
        s = q.sub(trs(polar(a, 0.82, DECK), (0, -a, 0)))
        s.box((0, 0.003, 0), (0.28, 0.006, 0.03), "glow_violet", bevel=0, lv=0)
        s.box((0.0, 0.003, 0.07), (0.06, 0.006, 0.06), "hull", bevel=0.004, lv=0)


def mirrors(r, p):
    for i, a in enumerate(MIRRORS):
        rad = math.radians(a)
        hinge = Vector((1.885 * math.cos(rad), LEDGE + 0.012, 1.885 * math.sin(rad)))
        tangent = Vector((-math.sin(rad), 0, math.cos(rad)))
        part = moving(r, f"Leitblech{i}", tuple(round(v, 4) for v in hinge), p, "Turn", tuple(round(v, 5) for v in tangent), -40,
                      "working", "field mirror tilts up towards the pad during a transfer")
        q = Pen(part).sub(trs(polar(a, 1.8, LEDGE + 0.004), (0, -a, 0)))
        q.box((0, 0.008, 0), (0.15, 0.016, 0.3), "hull", bevel=0.005, lv=1)
        q.box((-0.01, 0.017, 0), (0.1, 0.004, 0.24), "chrome", bevel=0, lv=0)
        q.box((-0.06, 0.018, 0), (0.012, 0.004, 0.22), "glow_cyan", bevel=0, lv=0)
        q.tube((0.085, 0.008, -0.14), (0.085, 0.008, 0.14), 0.01, "graphite", 8, lv=0)


# ------------------------------------------------------------------ pylons
def pylon(r, i):
    s = -1 if i == 0 else 1
    px, pz = s * PY[0], PY[1]
    p = r.part(f"Arm{i}")
    b = Pen(p)
    xi, xo = s * 1.42, s * 1.9                                  # inner face, outer face
    X0, X1 = sorted((xi, xo))
    xb = s * 1.47                                               # body behind the shutter slot
    xc = s * 1.76                                               # back wall of the core chamber
    z0, z1 = -0.8, -0.1
    zi0, zi1 = -0.74, -0.16                                     # window
    yw0, yw1, top = 0.74, 1.86, 2.42
    # foot flare on the deck/ledge
    b.box(((X0 + X1) / 2 + s * 0.01, 0.06, pz), (0.56, 0.12, 0.84), "graphite", bevel=0.03, lv=2)
    b.box(((X0 + X1) / 2, 0.15, pz), (0.5, 0.06, 0.76), "safety", bevel=0.015, lv=1)
    # body: lower block, upper block, back wall of the chamber, side cheeks
    xs = sorted((xb, xo))
    b.span(xs, (0.12, yw0), (z0 + 0.06, z1 - 0.06), "hull", 0.02, lv=2)
    b.span(xs, (yw1, top), (z0 + 0.06, z1 - 0.06), "hull", 0.02, lv=2)
    b.span(sorted((xc, xo)), (yw0, yw1), (z0 + 0.06, z1 - 0.06), "hull_shade", 0.0, lv=2)
    for za, zb in ((z0, zi0), (zi1, z1)):
        b.span((X0, X1), (0.12, top), (za, zb), "safety", 0.02, lv=2)
    # face plates in front of the shutter slot
    fx = sorted((xi, s * 1.44))
    b.span(fx, (0.12, yw0 - 0.02), (zi0, zi1), "hull", 0.008, lv=1)
    b.span(fx, (yw1 + 0.02, top), (zi0, zi1), "hull", 0.008, lv=1)
    if r.lod == 2:
        return p
    # round corner posts with collars, top cap with a lip, glow line on the fascia
    for cxx in (xi, xo):
        for czz in (z0, z1):
            # inner posts start above the deck: the outer floor ring runs right below them
            b.tube((cxx, 0.18 if cxx == xo else DECK + 0.01, czz), (cxx, top, czz), 0.05, "hull", 14, lv=1)
            for yy in (0.62, 1.95):
                b.ring((cxx, yy, czz), Y, 0.045, 0.062, -0.03, 0.03, "graphite", 14, lv=0)
            if cxx == xo:
                b.lathe((cxx, 0.12, czz), Y, [(0.075, 0), (0.075, 0.04), (0.05, 0.07), (0, 0.07)], "graphite", 14, lv=0)
            else:
                b.lathe((cxx, DECK + 0.01, czz), Y, [(0.065, 0), (0.065, 0.03), (0.05, 0.05), (0, 0.05)], "graphite", 14, lv=0)
    b.span((X0 - 0.06, X1 + 0.06), (top, top + 0.05), (z0 - 0.06, z1 + 0.06), "graphite", 0.03, lv=1)
    b.span((X0 - 0.02, X1 + 0.02), (top + 0.05, top + 0.08), (z0 - 0.02, z1 + 0.02), "hull_dark", 0.02, lv=0)
    b.span(sorted((xi - s * 0.004, xi - s * 0.012)), (2.06, 2.1), (zi0 + 0.06, zi1 - 0.06), "glow_cyan", 0, lv=0)
    b.span(sorted((xi - s * 0.004, xi - s * 0.012)), (0.5, 0.54), (zi0 + 0.06, zi1 - 0.06), "glow_cyan", 0, lv=0)
    fp = Pen(p, bone_frame((xi, 0, pz), (0, 0, s), Y, (-s, 0, 0)))          # u along z (mirrored), v = y, w = out of the face
    plaque(fp, (-0.2, 0.2), (2.17, 2.33), 0.0, "petrol", "glow_violet", lv=0)
    fp.hazard((0, 0.32, 0.004), (0.5, 0.12, 0.008), 5, lv=0)
    for u in (-0.27, 0.27):
        for v in (0.22, 0.66, 1.94, 2.36):
            fp.screw((u, v, 0.0), Z, 0.013)
    # window frame and shutter rails
    for zz in (zi0 - 0.015, zi1 + 0.015):
        b.span(sorted((s * 1.425, s * 1.475)), (yw0 - 0.02, yw1 + 0.02), (zz - 0.015, zz + 0.015), "graphite", 0.004, lv=0)
    # chamber: back wall lining, coils, sockets for the crystal
    cx = s * 1.6
    b.span(sorted((xc, xc - s * 0.01)), (yw0, yw1), (zi0, zi1), "graphite_dark", 0, lv=0)
    for k in range(5):
        yy = 0.9 + k * 0.2
        b.span(sorted((xc - s * 0.01, xc - s * 0.02)), (yy, yy + 0.03), (zi0 + 0.06, zi1 - 0.06), "glow_violet", 0, lv=0)
    for yy, up in ((0.86, 1), (1.74, -1)):
        b.lathe((cx, yy, pz), (0, up, 0), [(0.11, 0), (0.11, 0.04), (0.085, 0.06), (0.06, 0.06), (0.06, 0.03), (0, 0.03)], "graphite", 20, lv=0)
        b.span(sorted((cx, xc)), (yy - 0.02 if up > 0 else yy - 0.02, yy + 0.02), (pz - 0.03, pz + 0.03), "graphite", 0, lv=0)
        b.ring((cx, yy + up * 0.04, pz), Y, 0.085, 0.1, -0.01, 0.01, "glow_violet", 20, 0, lv=0)
    # outside: panels, louvres, cable trays and the fan at the back
    o = Pen(p, bone_frame((xo, 0, pz), (0, 0, -s), Y, (s, 0, 0)))          # u along z, w = out of the outer face
    o.panel((-0.3, 0.3), (0.16, 0.62), (0.0, 0.012), "hull_shade", 0.05, lv=0, rivets=True)
    o.panel((-0.3, 0.3), (1.42, 2.36), (0.0, 0.012), "hull_shade", 0.05, lv=0, rivets=True)
    o.louvre((-0.26, 0.26), (1.55, 1.85), (0.0, 0.02), 6)
    plaque(o, (-0.24, 0.24), (2.02, 2.18), 0.012, "graphite", "glow_amber", lv=0)
    fan_unit(r, p, f"Luefter{i}", (xo + s * 0.045, 1.0, pz), (s, 0, 0), 0.2, 7, "power", 280, 0.08, "cooling fan of the pylon")
    for zz, za in ((z0, -1), (z1, 1)):
        sp = Pen(p, bone_frame((0, 0, zz), (s, 0, 0), Y, (0, 0, za)))       # side faces
        sp.panel((1.46, 1.86), (0.2, 0.7), (0.0, 0.01), "hull", 0.04, lv=0)
        sp.panel((1.46, 1.86), (1.9, 2.36), (0.0, 0.01), "hull", 0.04, lv=0)
        sp.box((1.66, 1.3, 0.012), (0.3, 0.7, 0.024), "graphite", bevel=0.01, lv=0)
        for k in range(4):
            sp.box((1.66, 1.03 + k * 0.18, 0.03), (0.22, 0.05, 0.016), ("glow_cyan", "glow_violet", "glow_cyan", "glow_amber")[k], bevel=0, lv=0)
    # cable from the foot over the ledge into the pad
    b.hose([(s * 1.88, 0.3, -0.88), (s * 1.9, 0.18, -0.98), (s * 1.75, LEDGE + 0.02, -1.0), (s * 1.6, DECK - 0.04, -1.04)], 0.025, "hose", 0.06, 7, lv=0)
    b.hose([(s * 1.85, 0.3, -0.86), (s * 1.87, 0.18, -0.95), (s * 1.73, LEDGE + 0.02, -0.97), (s * 1.6, DECK - 0.04, -0.98)], 0.018, "safety", 0.06, 7, lv=0)
    return p


def pylon_parts(r, p, i):
    s = -1 if i == 0 else 1
    pz = PY[1]
    cx = s * 1.6
    # crystal charging core
    core = moving(r, f"Ladekern{i}", (cx, 1.3, pz), p, "Swell", Y, 0.15, "working", "charging crystal swells and glows while the field charges")
    q = Pen(core)
    q.lathe((cx, 1.3, pz), Y, [(0, -0.36), (0.05, -0.3), (0.085, -0.12), (0.09, 0), (0.085, 0.12), (0.05, 0.3), (0, 0.36)], "glow_violet", 8, lv=1)
    q.ring((cx, 1.3, pz), Y, 0.08, 0.094, -0.03, 0.03, "glow_mint", 16, 0, lv=0)
    # coil cage turning around the core
    cage = moving(r, f"Spule{i}", (cx, 1.3, pz), p, "Spin", Y, s * 90, "working", "coil cage turns around the crystal while charging")
    q = Pen(cage)
    for yy in (0.98, 1.3, 1.62):
        torus(q, (cx, yy, pz), Y, 0.12, 0.011, "safety" if yy != 1.3 else "chrome", 32, 6, lv=0)
    for k in range(4):
        a = math.radians(k * 90 + 45)
        q.tube((cx + 0.12 * math.cos(a), 0.98, pz + 0.12 * math.sin(a)), (cx + 0.12 * math.cos(a), 1.62, pz + 0.12 * math.sin(a)), 0.008, "chrome", 6, lv=0)
    for yy in (0.98, 1.62):                                     # spokes to the hub collars on the sockets
        for k in range(3):
            a = math.radians(k * 120)
            q.tube((cx + 0.075 * math.cos(a), yy, pz + 0.075 * math.sin(a)), (cx + 0.11 * math.cos(a), yy, pz + 0.11 * math.sin(a)), 0.007, "graphite", 5, lv=0)
        q.ring((cx, yy, pz), Y, 0.065, 0.078, -0.012, 0.012, "graphite", 16, 0, lv=0)
    # shutters (upper slides up, lower slides down when the pylon has power)
    for k, (y0, y1, d) in enumerate(((1.3, 1.86, 0.5), (0.74, 1.3, -0.38))):
        sh = moving(r, f"Blende{2 * i + k}", (s * 1.458, (y0 + y1) / 2, pz), p, "Slide", Y, d, "power",
                    "shutter opens the view onto the charging crystal")
        q = Pen(sh)
        xs = sorted((s * 1.452, s * 1.464))
        yy0, yy1 = (y0 + 0.004, y1) if k == 0 else (y0, y1 - 0.004)
        q.span(xs, (yy0, yy1), (-0.736, -0.164), "safety", 0.004, lv=1)
        fp = Pen(sh, bone_frame((s * 1.452, 0, pz), (0, 0, s), Y, (-s, 0, 0)))
        edge = y0 + 0.02 if k == 0 else y1 - 0.06
        fp.hazard((0, edge + 0.02, 0.0), (0.54, 0.06, 0.006), 6, lv=0)
        for v in ((y0 + 0.14, y0 + 0.36) if k == 0 else (y0 + 0.16, y0 + 0.4)):
            fp.span((-0.24, 0.24), (v - 0.012, v + 0.012), (0.0, 0.006), "hull_shade", 0, lv=0)
        fp.span((-0.04, 0.04), (y0 + 0.2, y1 - 0.15), (0.0, 0.007), "glow_violet", 0, lv=0)
    # arc emitters on the cap: lean towards the pad while a transfer runs
    for k, ez in enumerate((-0.68, -0.22)):
        foot = (s * 1.52, 2.47, ez)
        Pen(p).lathe(foot, Y, [(0.08, 0), (0.08, 0.03), (0.055, 0.05), (0, 0.05)], "graphite", 16, lv=1)
        em = moving(r, f"Bogenemitter{2 * i + k}", (foot[0], 2.55, ez), p, "Turn", (0, 0, s), 28, "working",
                    "arc emitter leans towards the pad during a transfer")
        q = Pen(em)
        q.tube((foot[0], 2.555, ez), (foot[0], 2.6, ez), 0.035, "chrome", 12, lv=1)
        for kk in range(4):
            yy = 2.62 + kk * 0.07
            q.lathe((foot[0], yy, ez), Y, [(0.02, 0), (0.055, 0.01), (0.055, 0.025), (0.02, 0.035)], "hull" if kk % 2 else "lilac", 14, lv=0)
        q.tube((foot[0], 2.6, ez), (foot[0], 2.92, ez), 0.02, "graphite", 10, lv=1)
        ball(q, (foot[0], 2.95, ez), 0.045, "glow_violet", 14, lv=1)
        q.ring((foot[0], 2.95, ez), Y, 0.05, 0.062, -0.008, 0.008, "safety", 16, 0, lv=0)


def arms(r):
    """Curved arms from the pylon caps up to the halo (static, part of each pylon), the halo itself."""
    halo = r.part("Halo")
    h = Pen(halo)
    torus(h, (0, HALO_Y, 0), Y, 0.82, 0.07, "safety", 72, 12, lv=2)
    h.ring((0, HALO_Y, 0), Y, 0.72, 0.78, -0.05, 0.05, "hull", 72, 0.006, lv=1)
    h.ring((0, HALO_Y, 0), Y, 0.715, 0.73, -0.06, -0.045, "glow_cyan", 72, 0, lv=0)
    h.ring((0, HALO_Y, 0), Y, 0.715, 0.73, 0.045, 0.06, "glow_cyan", 72, 0, lv=0)
    for k in range(8):                                           # clamps
        a = k * 45 + 22.5
        q = h.sub(trs(polar(a, 0.82, HALO_Y), (0, -a, 0)))
        q.box((0, 0, 0), (0.07, 0.19, 0.06), "graphite", bevel=0.012, lv=0)
        q.screw((0.036, 0.06, 0), X, 0.01)
        q.screw((0.036, -0.06, 0), X, 0.01)
    for a in (45, 90, 135, 225, 270, 315):                        # field nozzles under the halo
        c = polar(a, 0.82, HALO_Y - 0.06)
        h.lathe(c, (0, -1, 0), [(0.045, 0), (0.045, 0.03), (0.03, 0.06), (0.035, 0.09), (0, 0.09)], "graphite", 14, lv=0)
        h.lathe((c[0], HALO_Y - 0.15, c[2]), (0, -1, 0), [(0.026, 0), (0.026, 0.008), (0, 0.01)], "glow_violet", 10, lv=0)
    for k in range(6):                                           # rollers holding the outer gyro ring
        a = k * 60
        c = polar(a, 0.69, HALO_Y)
        h.tube((c[0], HALO_Y - 0.045, c[2]), (c[0], HALO_Y + 0.045, c[2]), 0.016, "chrome", 10, lv=0)
        h.span((min(c[0], polar(a, 0.73, 0)[0]) - 0.01, max(c[0], polar(a, 0.73, 0)[0]) + 0.01), (HALO_Y + 0.045, HALO_Y + 0.055),
               (min(c[2], polar(a, 0.73, 0)[2]) - 0.01, max(c[2], polar(a, 0.73, 0)[2]) + 0.01), "graphite", 0, lv=0)
        h.span((min(c[0], polar(a, 0.73, 0)[0]) - 0.01, max(c[0], polar(a, 0.73, 0)[0]) + 0.01), (HALO_Y - 0.055, HALO_Y - 0.045),
               (min(c[2], polar(a, 0.73, 0)[2]) - 0.01, max(c[2], polar(a, 0.73, 0)[2]) + 0.01), "graphite", 0, lv=0)
    for i in (0, 1):
        s = -1 if i == 0 else 1
        q = Pen(part_named(r, f"Arm{i}"))
        path = [(s * 1.72, 2.44, -0.45), (s * 1.8, 2.8, -0.48), (s * 1.66, 3.14, -0.42), (s * 1.24, 3.16, -0.14), (s * 0.86, HALO_Y, 0.0)]
        q.hose(path, 0.1, "hull", 0.18, 16, lv=2)
        q.hose([(x - s * 0.085, y, z + 0.02) for x, y, z in path[1:]], 0.022, "glow_cyan", 0.18, 8, lv=0)
        q.hose([(x + s * 0.06, y + 0.07, z - 0.03) for x, y, z in path[:-1]], 0.02, "safety", 0.18, 8, lv=0)
        for t in (0.25, 0.5, 0.75):
            k = int(t * (len(path) - 1))
            a, c = Vector(path[k]), Vector(path[k + 1])
            m = a.lerp(c, (t * (len(path) - 1)) - k)
            q.ring(tuple(m), (c - a).normalized(), 0.095, 0.12, -0.035, 0.035, "safety", 18, lv=0)
        q.lathe((s * 1.72, 2.44, -0.45), Y, [(0.15, 0), (0.15, 0.04), (0.11, 0.08), (0, 0.08)], "graphite", 20, lv=1)
        q.ring(path[-1], (s, 0, 0), 0.09, 0.13, -0.06, 0.0, "graphite", 18, lv=1)


def gyro(r):
    halo = part_named(r, "Halo")
    c = (0, HALO_Y, 0)
    g0 = moving(r, "Haloring0", c, halo, "Spin", Y, 35, "power", "outer gyro ring turns in the halo while the pad has power")
    q = Pen(g0)
    torus(q, c, Y, 0.635, 0.035, "hull", 64, 10, lv=1)
    for k in range(12):
        a = k * 30
        q.sub(trs(polar(a, 0.635, HALO_Y), (0, -a, 0))).box((0, 0, 0), (0.05, 0.085, 0.03), "safety" if k % 3 else "graphite", bevel=0.008, lv=0)
    for sx in (-1, 1):                                            # bearings of the middle ring (x axis)
        q.tube((sx * 0.6, HALO_Y, 0), (sx * 0.53, HALO_Y, 0), 0.016, "chrome", 10, lv=0)
        q.lathe((sx * 0.6, HALO_Y, 0), (-sx, 0, 0), [(0.03, 0), (0.03, 0.02), (0, 0.02)], "graphite", 12, lv=0)
    g1 = moving(r, "Haloring1", c, g0, "Spin", X, 70, "working", "middle gyro ring tumbles about x during a transfer")
    q = Pen(g1)
    torus(q, c, Y, 0.5, 0.028, "safety", 56, 10, lv=1)
    for k in range(8):
        a = k * 45 + 22.5
        q.sub(trs(polar(a, 0.5, HALO_Y), (0, -a, 0))).box((0, 0, 0), (0.04, 0.07, 0.025), "hull", bevel=0.006, lv=0)
    for sx in (-1, 1):
        q.lathe((sx * 0.5, HALO_Y, 0), (sx, 0, 0), [(0.03, 0), (0.03, 0.03), (0, 0.03)], "graphite", 12, lv=0)
    for sz in (-1, 1):                                            # bearings of the inner ring (z axis)
        q.tube((0, HALO_Y, sz * 0.47), (0, HALO_Y, sz * 0.405), 0.013, "chrome", 10, lv=0)
    g2 = moving(r, "Haloring2", c, g1, "Spin", Z, -110, "working", "inner gyro ring spins about z during a transfer")
    q = Pen(g2)
    torus(q, c, Y, 0.38, 0.024, "hull", 48, 10, lv=1)
    for k in range(6):
        a = k * 60 + 30
        q.sub(trs(polar(a, 0.38, HALO_Y), (0, -a, 0))).box((0, 0, 0), (0.035, 0.06, 0.02), "glow_cyan", bevel=0, lv=0)
    for sz in (-1, 1):
        q.lathe((0, HALO_Y, sz * 0.38), (0, 0, sz), [(0.026, 0), (0.026, 0.024), (0, 0.024)], "graphite", 12, lv=0)
    q.tube((-0.36, HALO_Y, 0), (-0.12, HALO_Y, 0), 0.012, "chrome", 8, lv=0)                    # rod holding the crystal
    q.tube((0.12, HALO_Y, 0), (0.36, HALO_Y, 0), 0.012, "chrome", 8, lv=0)
    for sx in (-1, 1):
        q.lathe((sx * 0.12, HALO_Y, 0), (-sx, 0, 0), [(0.035, 0), (0.035, 0.015), (0.02, 0.03), (0, 0.03)], "graphite", 12, lv=0)
    focus = moving(r, "Fokus", c, g2, "Swell", Y, 0.25, "working", "focus crystal pulses while the field is working")
    q = Pen(focus)
    q.lathe(c, Y, [(0, -0.2), (0.07, -0.08), (0.09, 0), (0.07, 0.08), (0, 0.2)], "glow_cyan", 6, lv=1)
    q.ring(c, Y, 0.06, 0.095, -0.012, 0.012, "glow_mint", 12, 0, lv=0)


# ------------------------------------------------------------------ console and lamp
def console(r):
    p = r.part("Pult")
    x0, zc = CONSOLE
    f = side(p, x0, False)
    zf, zb = 1.78, 1.22
    body = [(zb + 0.02, 0.0), (zf - 0.02, 0.0), (zf - 0.02, 0.12), (zf - 0.04, 0.9), (zf - 0.1, 1.0), (zb + 0.12, 1.24), (zb + 0.04, 1.24), (zb + 0.02, 1.14)]
    f.plate(body, -0.34, 0.34, "hull", 0.025, lv=2)
    cheek = [(zb, 0.0), (zf, 0.0), (zf, 0.94), (zf - 0.08, 1.04), (zb + 0.12, 1.3), (zb, 1.3)]
    for s in (-1, 1):
        f.plate(cheek, *sorted((s * 0.33, s * 0.4)), "safety", 0.02, lv=1)
        f.plate([(zb + 0.03, 0.0), (zf - 0.03, 0.0), (zf - 0.03, 0.12), (zb + 0.03, 0.12)], *sorted((s * 0.32, s * 0.405)), "graphite_dark", 0.01, lv=1)
    fr = Pen(p, bone_frame((x0, 0, zf - 0.035), X, Y, Z))
    fr.panel((-0.31, 0.31), (0.16, 0.86), (-0.01, 0.012), "petrol", 0.06, bevel=0.006, lv=0)
    fr.span((-0.31, 0.31), (0.0, 0.12), (-0.05, -0.02), "graphite_dark", 0, lv=0)
    fr.span((-0.24, 0.24), (0.7, 0.73), (0.008, 0.02), "glow_violet", 0, lv=0)
    fr.louvre((-0.22, 0.22), (0.22, 0.5), (0.0, 0.02), 5)
    plaque(fr, (-0.22, 0.22), (0.56, 0.66), 0.01, "graphite", "glow_cyan", lv=0)
    # back of the console against the pad
    bk = Pen(p, bone_frame((x0, 0, zb + 0.02), (-1, 0, 0), Y, (0, 0, -1)))
    bk.panel((-0.3, 0.3), (0.2, 1.05), (0.0, 0.012), "hull_shade", 0.05, lv=0)
    # desk: screen with the planet map, buttons, dial
    up = Vector((0, 0.24, -0.46)).normalized()
    n = Vector(X).cross(up)
    n = n if n.y > 0 else -n
    d = Pen(p, bone_frame((x0, 1.12, 1.45), X, up, n))
    d.span((-0.33, 0.33), (-0.27, 0.27), (-0.005, 0.012), "graphite", 0.005, lv=1)
    d.span((-0.29, 0.07), (-0.16, 0.2), (0.01, 0.026), "graphite_dark", 0.005, lv=0)
    d.span((-0.27, 0.05), (-0.14, 0.18), (0.024, 0.032), "screen", 0, lv=0)
    # little planet map with two teleporters and a route
    for k in range(5):
        d.plate([(-0.25 + 0.06 * k, -0.12 + 0.03 * (k % 2)), (-0.21 + 0.06 * k, -0.1), (-0.2 + 0.06 * k, 0.02 + 0.03 * (k % 3)),
                 (-0.24 + 0.06 * k, 0.06)], 0.031, 0.035, "leaf" if k % 2 else "sky", 0, lv=0)
    d.hose([(-0.2, -0.06, 0.036), (-0.1, 0.06, 0.036), (0.0, 0.1, 0.036)], 0.006, "glow_amber", 0.03, 4, lv=0)
    for u, v in ((-0.2, -0.06), (0.0, 0.1)):
        d.lathe((u, v, 0.034), Z, [(0.018, 0), (0.018, 0.006), (0, 0.008)], "glow_violet", 10, lv=0)
    for k in range(6):
        d.box((0.17 + (k % 2) * 0.09, 0.17 - (k // 2) * 0.075, 0.02), (0.06, 0.05, 0.03), ("safety", "petrol", "hull", "red", "hazard", "hull")[k], bevel=0.006, lv=0)
    wheel_c = d.at((0.21, -0.12, 0.012))
    axis = tuple(round(v, 5) for v in n)
    d.lathe((0.21, -0.12, 0.012), Z, [(0.075, 0), (0.075, 0.008), (0, 0.008)], "graphite_dark", 24, lv=0)
    dial = moving(r, "Wahlrad", tuple(round(v, 4) for v in wheel_c), p, "Turn", axis, 60, "swing", "destination dial clicks through the teleporters")
    q = Pen(dial, bone_frame(tuple(wheel_c), X, up, n))
    q.lathe((0, 0, 0.011), Z, [(0.06, 0), (0.062, 0.01), (0.06, 0.03), (0.045, 0.04), (0, 0.04)], "hull", 24, lv=0)
    q.box((0, 0.035, 0.042), (0.012, 0.04, 0.006), "safety", bevel=0, lv=0)
    for k in range(12):
        a = math.radians(k * 30)
        q.box((0.061 * math.cos(a), 0.061 * math.sin(a), 0.025), (0.01, 0.01, 0.025), "graphite", rot=(0, 0, k * 30), bevel=0, lv=0)
    # lever on the right cheek
    lx = x0 + 0.4
    b = Pen(p)
    b.lathe((lx, 0.82, 1.5), X, [(0.06, 0), (0.06, 0.03), (0.04, 0.045), (0, 0.045)], "graphite", 16, lv=0)
    lever = moving(r, "Hebel", (lx + 0.045, 0.82, 1.5), p, "Turn", X, -40, "door", "transfer lever is pulled when somebody steps up")
    q = Pen(lever)
    q.tube((lx + 0.045, 0.82, 1.5), (lx + 0.075, 0.82, 1.5), 0.025, "chrome", 10, lv=0)
    q.tube((lx + 0.06, 0.82, 1.5), (lx + 0.06, 1.12, 1.58), 0.013, "chrome", 8, lv=0)
    ball(q, (lx + 0.06, 1.14, 1.585), 0.035, "red", 12, lv=0)
    # projector with the destination globe at the back of the desk
    gx, gy, gz = x0, 1.32, 1.3
    b.lathe((gx, 1.24, gz), Y, [(0.14, -0.02), (0.15, 0.03), (0.12, 0.08), (0, 0.08)], "graphite", 24, lv=1)
    b.ring((gx, 1.24, gz), Y, 0.09, 0.12, 0.07, 0.09, "glow_cyan", 24, 0, lv=0)
    globe = moving(r, "Zielkugel", (gx, gy + 0.14, gz), p, "Spin", Y, 30, "power", "destination globe turns above the console")
    q = Pen(globe)
    ball(q, (gx, gy + 0.14, gz), 0.08, "glow_cyan", 20, lv=1)
    torus(q, (gx, gy + 0.14, gz), Y, 0.095, 0.005, "glow_mint", 32, 4, lv=0)
    torus(q, (gx, gy + 0.14, gz), X, 0.095, 0.005, "glow_mint", 32, 4, lv=0)
    for a, e in ((20, 30), (140, -10), (250, 45)):
        ra, re = math.radians(a), math.radians(e)
        pt = (gx + 0.085 * math.cos(re) * math.cos(ra), gy + 0.14 + 0.085 * math.sin(re), gz + 0.085 * math.cos(re) * math.sin(ra))
        ball(q, pt, 0.014, "glow_amber", 8, lv=0)
    ring = moving(r, "Zielring", (gx, gy + 0.14, gz), p, "Spin", Y, -70, "power", "scan ring turns around the globe")
    q = Pen(ring)
    q.ring((gx, gy + 0.14, gz), (0.25, 1, 0), 0.13, 0.14, -0.004, 0.004, "glow_violet", 40, 0, lv=0)
    for k in range(4):
        a = math.radians(k * 90)
        q.box((gx + 0.135 * math.cos(a), gy + 0.14 - 0.135 * math.cos(a) * 0.243, gz + 0.135 * math.sin(a)), (0.025, 0.025, 0.025), "glow_violet", bevel=0, lv=0)
    r.anchor("Bedienpult", (x0, 0.0, zc), p)
    return p


def lamp(r):
    p = r.part("Lampenmast")
    lx, lz = LAMP
    b = Pen(p)
    b.box((lx, 0.03, lz), (0.36, 0.06, 0.36), "graphite", bevel=0.02, lv=1)
    b.screws((lx, 0.06, lz), Y, 0.14, 4, 0.016, phase=45)
    b.tube((lx, 0.06, lz), (lx, 0.4, lz), 0.08, "hull_dark", 14, lv=1)
    b.ring((lx, 0.4, lz), Y, 0.05, 0.09, 0.0, 0.04, "safety", 14, lv=0)
    plaque(Pen(p, bone_frame((lx, 0, lz + 0.08), X, Y, Z)), (-0.06, 0.06), (0.14, 0.34), 0.0, "graphite", "glow_cyan", lv=0)
    status_lamp(r, p, (lx, 1.7, lz), post_from=0.4)
    if r.lod == 2:                                                 # the post is a detail level 1 shape: keep a stand-in
        b.tube((lx, 0.0, lz), (lx, 1.46, lz), 0.06, "hull_dark", 6, lv=2)
    b.hose([(lx + 0.04, 0.04, lz - 0.12), (-1.5, 0.03, 1.22), (-1.6, 0.05, 1.08), (-1.64, 0.08, 1.02)], 0.02, "hose", 0.1, 6, lv=0)
    return p


def build(r):
    p = platform(r)
    floor_rings(r, p)
    mirrors(r, p)
    for i in (0, 1):
        arm = pylon(r, i)
        pylon_parts(r, arm, i)
    arms(r)
    gyro(r)
    console(r)
    lamp(r)
    r.anchor("Ankunft", (0, DECK, 0), p)
    colliders(r)


def colliders(r):
    # the old proxies, unchanged, plus the lamp post
    r.collider("Plattform", (0, 0.15, 0), (3.5, 0.3, 3.5))
    r.collider("Arm0", (-1.65, 1.2, -0.45), (0.5, 2.4, 0.75))
    r.collider("Arm1", (1.65, 1.2, -0.45), (0.5, 2.4, 0.75))
    r.collider("Pult", (1.3, 0.65, 1.5), (0.8, 1.3, 0.6))
    r.collider("Lampe", (LAMP[0], 0.95, LAMP[1]), (0.3, 1.9, 0.3))


# Working picture: shutters open, gyro tumbling, emitters and mirrors leaning in (gebaeude_kit: MOTION TABLE).
WORK = {"power": 1, "working": 1, "door": 1, "gate": 0, "progress": 0.5, "swing": 0.8}
WORK_SECONDS = 1.6
