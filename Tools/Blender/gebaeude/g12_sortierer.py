"""g12 Sortierer (Building_Sorter): splits one material stream by kind onto the outlets A, B and C, 4 x 4 m, 3.8 m tall.

Unity space, metres, +z = operating side, origin = footprint centre at the foot.

Concept
    A sorting tower without floor or belt. The stream falls from the beam above (Port_In) through a lens and four inlet flaps into an
    open chamber. There a selector head hovers in the tractor field between two emitters: it has one chute with a wide orange mouth
    and swings it to the outlet that hands out. Each outlet is a gate house with a knife gate (Klappe0..2) whose rods and coloured
    cross bar rise above the roof of the house, so an open gate is seen from all sides, and a lens that takes the beam over.
    A on -x orange, B on -z mint, C on +x periwinkle: the colours of Buildings/BuildingModels.OutletColor, which the sorter screen
    and the store lists show as well (the old model still wore cyan and lime there).

Silhouette
    four pylons, eight sided crown with the inlet tower on top, three gate houses at the edges, the chamber between them open to
    the eye from every side.

Materials
    bare and dark steel; orange bands and mouth; violet band = sign of the sorter; cyan = tractor field and operating light; the
    outlet colours only at their gate house, on the field ring in the floor and on the lamps.

Animations (all rest without rotation)
    LogisticsRig.cs, code:
        Waehlkopf (yaw to the outlet that hands out: A 0, B -90, C 180), Klappe0..2 (slide 0.32 m up while the head aims at them),
        Fuellstand and Zeiger0 (fill), Warnleuchte
    BuildingRig signals, movement table:
        working   Einlassblatt0..3 (NEW: inlet flaps fold down), Verteilerstern (arms with samples above the head), Einlasslinse,
                  Weiche (tongue in the bowl of the head), Kopfring, Signalleuchte0..2, Linse0..2, Probenkarussell
        power     Scannerring, Luefter0, Hologramm, Messzeiger0
        swing     Antenne, Antennenschuessel, Probennadel
        door      Pultklappe (NEW: cover of the console screen)
"""
import math

from mathutils import Matrix, Vector

import g10_formen as F
from g10_formen import X, Y, Z, bone_frame, coded, cut_rect, d2, move

NAME = "Building_Sorter"
DESCRIPTION = ("Sortierer 4 x 4 m: Einlassturm mit Linse und vier Klappen, offene Sortierkammer mit schwebendem Waehlkopf im Traktorfeld, "
               "drei Schieberhaeuser mit Linsen zu Port_Out_A (-x), Port_Out_B (-z), Port_Out_C (+x), Scannerring, Probenkarussell, "
               "Messsaeule und Pult. +z = Bedienseite, Pivot = Boden.")
SIZE = 4.2
FOOTPRINT = (4.0, 4.0)
HEIGHT = 3.8
LEVELS = 1
PARTS = ("Waehlkopf", "Klappe0", "Klappe1", "Klappe2", "Fuellstand", "Zeiger0", "Warnleuchte")
ANCHORS = ("Port_In", "Port_Out_A", "Port_Out_B", "Port_Out_C")
NO_PORT = True
RIG = {"gate": 0.32, "clamp": 0.0, "arm": 0.0, "flap": 0.0}
BUDGET = (44000, 15400, 3520)
AO_REACH = 0.3

F.K.PALETTE.update({"outlet_a": (F.hexc("#F2811F"), F.K.PAINTED), "outlet_b": (F.hexc("#61D6AD"), F.K.PAINTED), "outlet_c": (F.hexc("#8C9EFF"), F.K.PAINTED),
                    "glow_orange": (F.hexc("#FF9B42"), F.K.CRYSTAL), "glow_mint": (F.hexc("#7BF0C8"), F.K.CRYSTAL), "glow_blue": (F.hexc("#A3B1FF"), F.K.CRYSTAL)})
# angle from +x towards +z, paint, light, port
OUTLETS = ((180, "outlet_a", "glow_orange", "Port_Out_A"), (270, "outlet_b", "glow_mint", "Port_Out_B"), (0, "outlet_c", "glow_blue", "Port_Out_C"))
HEAD = (0.0, 1.45, 0.0)
GATE = (1.35, 1.05)                         # radius and height of the knife gates (pivot)
OPEN = (0.19, 0.87, 1.13)                   # half width, sill and lintel of the outlet opening
PYLON = 1.02
CROWN = (2.36, 2.8, 1.3, 0.45)              # y from, y to, half width, cut corner
TOP = 2.86
CAROUSEL = (-1.45, 1.42)
CABINET = (-1.46, -1.46)

CLEAR = (
    ("beam into the inlet lens", (-0.2, 3.66, -0.2), (0.2, 4.6, 0.2), ()),
    ("beam out of A", (-2.4, 0.9, -0.08), (-1.92, 1.1, 0.08), ()),
    ("beam out of B", (-0.08, 0.9, -2.4), (0.08, 1.1, -1.92), ()),
    ("beam out of C", (1.92, 0.9, -0.08), (2.4, 1.1, 0.08), ()),
    ("place in front of the console", (-0.6, 0.29, 2.05), (0.6, 2.0, 2.6), ()),
)
UNCOVERED_OK = ("Hologramm",)               # light, not a body

VIEWS = (
    ("vorne", (-4.6, 3.0, 7.4), (0.0, 1.7, 0.0), 34, (0.9, 0, 2.6, 200)),
    ("hinten", (5.4, 3.6, -6.8), (0.0, 1.7, 0.0), 34, (2.7, 0, -2.0, 30)),
    ("links", (-7.6, 2.2, 0.8), (0.0, 1.7, 0.0), 33, (-2.6, 0, 1.2, 270)),
    ("rechts", (7.4, 2.4, 2.4), (0.0, 1.7, 0.0), 33, None),
    ("oben", (2.6, 9.4, 5.2), (0.0, 1.4, 0.0), 32, None),
    ("front", (0.1, 1.75, 5.6), (0.0, 1.7, 0.0), 44, None),
    ("kammer", (1.5, 2.0, 2.6), (-0.3, 1.35, 0.0), 52, None),
    ("pult", (0.5, 1.75, 3.3), (0.1, 1.1, 1.4), 44, None),
    ("ecke", (-3.0, 1.9, 3.0), (-1.4, 1.0, 1.2), 40, None),
)
WORK_VIEWS = tuple(v for v in VIEWS if v[0] in ("vorne", "hinten", "kammer", "pult", "oben"))
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.6, "fill": 0.6}
WORK_SECONDS = 0.4


def out_frame(part, a):
    """Frame of an outlet: u = along the edge, v = up, w = outwards from the centre."""
    return F.radial(part, a)


# ------------------------------------------------------------------ chamber
def octagon(h, cut=None):
    c = h * (2 - math.sqrt(2)) if cut is None else cut
    return cut_rect(-h, h, -h, h, c)


def base(r, b):
    p, q = F.pen(b), F.plan(b)
    q.plate(octagon(1.16), 0.232, 0.33, "graphite", 0.02, lv=2)
    q.plate(octagon(1.03), 0.32, 0.4, "steel_deep", 0.012, lv=2)
    # field ring: one segment in the colour of each outlet, violet where the desk stands
    for a, paint, glow, _ in OUTLETS:
        q0 = F.pen(b)
        q0.sector(0.74, 0.96, a - 30, a + 30, 0.39, 0.42, paint, lv=1)
        q0.sector(0.66, 0.7, a - 30, a + 30, 0.39, 0.414, glow, lv=0)
    F.pen(b).sector(0.74, 0.96, 60, 120, 0.39, 0.42, "sort", lv=1)
    # lower emitter
    p.solid((0, 0.39, 0), Y, [(0.62, 0), (0.62, 0.035), (0.52, 0.09), (0.44, 0.17), (0.44, 0.215)], "steel_mid", 32, lv=2)
    p.shell((0, 0.5, 0), Y, [(0.46, 0), (0.545, -0.02), (0.555, 0.01), (0.47, 0.035)], "safety", 32, lv=1)
    p.shell((0, 0.6, 0), Y, [(0.3, -0.012), (0.4, -0.012), (0.4, 0.022), (0.3, 0.022)], "glow_cyan", 28, lv=1)
    p.solid((0, 0.59, 0), Y, [(0.24, 0), (0.24, 0.028), (0.12, 0.06), (0.05, 0.12)], "graphite", 24, lv=1)
    for k in range(8 if r.lod == 0 else 0):
        F.radial(b, 45 * k + 22.5).box((0, 0.51, 0.55), (0.07, 0.15, 0.12), "graphite")
    # pylons
    for sx in (-1, 1):
        for sz in (-1, 1):
            F.column(b, sx * PYLON, sz * PYLON, 0.33, 2.4, 0.2, 0.17, 0.5, "steel_mid", lights=((sx, 0), (0, sz)))
            for dx, dz in ((-sx, 0), (0, -sz)):
                p.strut((sx * PYLON + dx * 0.06, 2.0, sz * PYLON + dz * 0.06), (sx * PYLON + dx * 0.36, 2.38, sz * PYLON + dz * 0.36), 0.05, 0.07, "graphite", lv=1)


def crown(r, b):
    y0, y1, h, cut = CROWN
    p, q = F.pen(b), F.plan(b)
    inner = octagon(0.49)
    q.band(octagon(h, cut), inner, y0, y1, "steel_mid", 0.0, lv=2)
    q.band(octagon(h + 0.022, cut + 0.01), octagon(h - 0.05, cut - 0.02), 2.43, 2.51, "safety", 0.0, lv=2)
    q.band(octagon(h + 0.018, cut + 0.01), octagon(h - 0.05, cut - 0.02), 2.7, 2.75, "sort", 0.0, lv=1)
    q.band(octagon(h + 0.035, cut + 0.015), inner, y1 - 0.006, TOP, "steel_deep", 0.0, lv=2)
    # vents, sign, junction boxes on the faces of the crown
    for k, f in enumerate((F.front(b, h), F.side(b, h), F.back(b, -h), F.side(b, -h, -1))):
        if k:
            f.vent((-0.62, -0.18), (2.54, 2.67), (0.0, 0.03), 3)
            f.vent((0.18, 0.62), (2.54, 2.67), (0.0, 0.03), 3)
            f.light((-0.1, 0.1), (2.59, 2.615), 0.0)
        else:                                                   # one stream in, three out
            f.plate(cut_rect(-0.5, 0.5, 2.4, 2.82, 0.06), -0.01, 0.05, "graphite", 0.01, lv=2)
            f.frame((-0.46, 0.46), (2.44, 2.78), (0.042, 0.062), 0.014, "safety")
            f.span((-0.02, 0.02), (2.64, 2.755), (0.044, 0.062), "steel_light")
            f.box((0, 2.61, 0.056), (0.09, 0.09, 0.03), "glow_violet", rot=(0, 0, 45), lv=1)
            for u, turn, paint in ((-0.27, 90, "glow_orange"), (0.27, -90, "glow_blue"), (0, 180, "glow_mint")):
                if u:
                    f.span(tuple(sorted((u * 0.36, u * 0.92))), (2.598, 2.622), (0.044, 0.062), "steel_light")
                    f.chevron((u * 1.22, 2.61), 0.075, (0.044, 0.066), paint, turn, lv=1)
                else:
                    f.span((-0.012, 0.012), (2.52, 2.565), (0.044, 0.062), "steel_light")
                    f.chevron((0, 2.49), 0.06, (0.044, 0.066), paint, turn, lv=1)
    for sx in (-1, 1):
        for sz in (-1, 1):
            m = F.on(b, (sx * (h - cut / 2), 0, sz * (h - cut / 2)), (sx, 0, sz))
            m.span((-0.13, 0.13), (2.55, 2.67), (-0.01, 0.022), "steel_deep", lv=1)
            for u in (-0.09, 0.09):
                m.screw((u, 2.61, 0.022), Z, 0.014)
    # upper emitter under the crown, round the throat of the tower
    p.shell((0, 0, 0), Y, [(0.6, y0 + 0.02), (0.6, 2.28), (0.68, 2.22), (0.8, 2.22), (0.88, 2.3), (0.88, y0 + 0.02)], "steel_deep", 32, lv=1)
    p.shell((0, 0, 0), Y, [(0.69, 2.206), (0.79, 2.206), (0.79, 2.235), (0.69, 2.235)], "glow_cyan", 32, lv=1)


def tower(r, b):
    """Inlet: throat through the crown, lens on top, four flaps in a square frame."""
    p = F.pen(b)
    p.shell((0, 0, 0), Y, [(0.46, 2.27), (0.52, 2.25), (0.54, 2.29), (0.54, 2.84), (0.74, 2.84), (0.74, 2.93), (0.71, 2.96), (0.56, 3.22), (0.56, 3.46), (0.54, 3.48), (0.46, 3.48)],
            "steel_mid", 32, lv=2)
    p.shell((0, 0, 0), Y, [(0.7, 2.872), (0.756, 2.872), (0.756, 2.92), (0.7, 2.92)], "safety", 32, lv=1)
    p.shell((0, 0, 0), Y, [(0.55, 3.27), (0.574, 3.27), (0.574, 3.3), (0.55, 3.3)], "glow_violet", 32, lv=1)
    p.screws((0, 2.93, 0), Y, 0.725, 12, 0.012)
    for k in range(8):
        f = F.radial(b, 45 * k)
        s = F.Form(b, f.m @ bone_frame((0, 0, 0), (0, 0, 1), (0, 1, 0), (-1, 0, 0)))
        s.plate([(0.52, 2.9), (0.72, 2.9), (0.72, 2.95), (0.6, 3.2), (0.6, 3.4), (0.52, 3.4)], -0.018, 0.018, "safety" if k % 2 else "graphite", lv=1 if k % 2 else 0)
    F.lens(r, b, "Einlasslinse", (0, 3.6, 0), Y, 0.48, "safety", 90, "inlet lens turns while material arrives", "glow_violet", 0.16, closed=False)
    # square frame of the flaps
    n, s = 16, 0.32
    outer = [(0.485 * math.cos(2 * math.pi * k / n), 0.485 * math.sin(2 * math.pi * k / n)) for k in range(n)]
    square = []
    for x, z in outer:
        m = max(abs(x), abs(z))
        square.append((x * s / m, z * s / m))
    F.plan(b).band(outer, square, 3.15, 3.18, "graphite", 0.0, lv=1)
    for k in range(4):
        a = 45 + 90 * k + 45
        x, z = d2(a)
        u = (-z, 0, x)
        c = (x * 0.318, 3.2, z * 0.318)
        w = move(r, f"Einlassblatt{k}", c, b, "Turn", u, 78, "working", "inlet flap folds down while material falls in", 3)
        f = F.radial(w, a)
        g = f.sub(bone_frame((0, 3.2, 0.318), (1, 0, 0), (0, 0, -1), (0, 1, 0)))     # u along the hinge, v inwards, w up
        g.plate([(-0.285, 0.012), (0.285, 0.012), (0.025, 0.27), (-0.025, 0.27)], 0.004, 0.016, "steel_light", lv=1)
        g.plate([(-0.17, 0.04), (0.17, 0.04), (0.06, 0.15), (-0.06, 0.15)], 0.01, 0.022, "safety")
        g.rod((-0.285, 0, 0.006), (0.285, 0, 0.006), 0.012, "iron", 6)
    for k in range(4):                                          # hinge blocks on the frame
        f = F.radial(b, 90 * k)
        for e in (-1, 1):
            f.box((e * 0.302, 3.196, 0.325), (0.024, 0.05, 0.05), "graphite")


def head(r, b):
    """Selector head: bowl, chute with mouth, counterweight; it hovers. Rest = outlet A (-x)."""
    h = coded(r, "Waehlkopf", HEAD, b)
    p = F.pen(h)
    q = F.back(h)                                               # u = -x (towards the outlet), v = up
    p.solid((0, 0, 0), Y, [(0.06, 0.74), (0.17, 0.8), (0.2, 0.86), (0.2, 1.12), (0.3, 1.2), (0.34, 1.26), (0.34, 1.5)], "steel_deep", 28, lv=2)
    p.shell((0, 0, 0), Y, [(0.22, 1.47), (0.35, 1.44), (0.47, 1.62), (0.47, 1.68), (0.44, 1.68), (0.31, 1.53), (0.22, 1.51)], "steel_light", 28, lv=2)
    p.shell((0, 0, 0), Y, [(0.455, 1.63), (0.492, 1.63), (0.492, 1.665), (0.455, 1.665)], "safety", 28, lv=1)
    p.solid((0, 1.49, 0), Y, [(0.12, 0), (0.12, 0.03), (0.06, 0.07)], "graphite", 18, lv=1)
    p.shell((0, 0, 0), Y, [(0.16, 0.775), (0.212, 0.8), (0.212, 0.84), (0.16, 0.84)], "glow_cyan", 24, lv=1)
    # chute: floor and two cheeks, the mouth at the height of the outlets
    q.plate([(0.24, 1.42), (0.62, 1.12), (1.04, 0.9), (1.04, 0.855), (0.6, 1.07), (0.24, 1.35)], -0.2, 0.2, "steel_light", lv=2)
    for s in (-1, 1):
        q.plate([(0.24, 1.29), (0.58, 1.02), (1.06, 0.8), (1.06, 1.2), (0.74, 1.33), (0.5, 1.46), (0.3, 1.46)], *sorted((s * 0.192, s * 0.22)), "steel_mid", 0.0, lv=2)
        q.plate([(0.42, 1.2), (0.62, 1.075), (0.92, 0.94), (0.92, 1.02), (0.62, 1.17), (0.42, 1.31)], *sorted((s * 0.212, s * 0.234)), "safety", lv=1)
        q.plate([(0.5, 1.265), (0.86, 1.08), (0.86, 1.105), (0.5, 1.29)], *sorted((s * 0.226, s * 0.246)), "glow_cyan")
    m = q.sub(bone_frame((1.02, 0, 0), (0, 0, -1), (0, 1, 0), (1, 0, 0)))
    m.frame((-0.29, 0.29), (0.77, 1.26), (0.0, 0.12), 0.075, "safety", lv=2)
    m.frame((-0.225, 0.225), (0.835, 1.195), (0.03, 0.135), 0.014, "glow_cyan", lv=1)
    floor = q.sub(bone_frame((0.62, 1.12, 0), (0, 0, -1), Vector((0.42, -0.22, 0)).normalized(), Vector((0.22, 0.42, 0)).normalized()))
    for k in range(3):                                          # arrows on the floor of the chute point outwards
        floor.chevron((0, 0.09 + 0.12 * k), 0.085, (-0.004, 0.012), "glow_cyan")
    # counterweight with a hazard stripe, stays between chute and weight
    q.span((-0.62, -0.2), (1.28, 1.36), (-0.06, 0.06), "graphite", lv=2)
    q.plate([(-0.8, 1.2), (-0.56, 1.16), (-0.56, 1.48), (-0.8, 1.44)], -0.17, 0.17, "graphite", 0.02, lv=2)
    q.plate([(-0.73, 1.182), (-0.65, 1.166), (-0.65, 1.474), (-0.73, 1.458)], -0.182, 0.182, "hazard", lv=1)
    for s in (-1, 1):
        q.rod((-0.7, 1.42, s * 0.1), (-0.4, 1.538, s * 0.1), 0.012, "chrome", 6)
    # tongue in the bowl: leans the stream towards the chute
    c = (0.27, 1.57, 0)
    w = move(r, "Weiche", c, h, "Turn", Z, 22, "working", "tongue in the bowl of the selector head leans the stream into the chute", 3)
    g = F.Form(w, bone_frame(c, (0, 0, -1), Vector((0.3, 1, 0)).normalized(), Vector((1, -0.3, 0)).normalized()))
    g.rod((-0.16, 0, 0), (0.16, 0, 0), 0.013, "iron", 8, lv=1)
    g.plate([(-0.14, 0.004), (0.14, 0.004), (0.1, 0.2), (-0.1, 0.2)], -0.007, 0.007, "steel_light", lv=1)
    g.plate([(-0.1, 0.13), (0.1, 0.13), (0.085, 0.18), (-0.085, 0.18)], -0.013, 0.013, "safety")
    for e in (-1, 1):
        p.box((0.27, 1.55, e * 0.172), (0.05, 0.08, 0.02), "graphite")
    # free ring round the neck
    k = move(r, "Kopfring", (0, 1.02, 0), h, "Spin", Y, -120, "working", "field ring turns round the neck of the head")
    q = F.pen(k)
    q.shell((0, 0, 0), Y, [(0.225, 0.985), (0.3, 0.97), (0.32, 0.99), (0.32, 1.035), (0.225, 1.03)], "steel_mid", 24, lv=1)
    for i in range(6):
        F.radial(k, 60 * i).box((0, 1.005, 0.318), (0.07, 0.028, 0.03), "glow_cyan")


def distributor(r, b):
    """Star with three samples in claws above the head, scanner ring under the emitter."""
    y = 1.93
    s = move(r, "Verteilerstern", (0, y, 0), b, "Spin", Y, 160, "working", "distributor star carries samples round the falling stream")
    q = F.pen(s)
    q.shell((0, 0, 0), Y, [(0.4, y - 0.03), (0.46, y - 0.04), (0.48, y), (0.46, y + 0.04), (0.4, y + 0.03)], "steel_light", 28, lv=1)
    for k, ore in enumerate(("ore_rust", "ore_copper", "ore_stone")):
        f = F.radial(s, 120 * k + 30)
        f.loft([[(-0.05, y - 0.018, 0.45), (0.05, y - 0.018, 0.45), (0.05, y + 0.018, 0.45), (-0.05, y + 0.018, 0.45)],
                [(-0.025, y - 0.012, 0.64), (0.025, y - 0.012, 0.64), (0.025, y + 0.012, 0.64), (-0.025, y + 0.012, 0.64)]], "safety", lv=1)
        x, z = d2(120 * k + 30)
        F.lump(q, (x * 0.73, y, z * 0.73), 0.105, ore, k + 1, lv=1)
        for e in (-1, 1):
            f.strut((e * 0.012, y, 0.62), (e * 0.105, y + 0.0, 0.7), 0.03, 0.016, "graphite", up=Y, lv=0)
    c = move(r, "Scannerring", (0, 2.12, 0), b, "Spin", Y, 30, "power", "scanner ring looks for the kind of material in the chamber")
    q = F.pen(c)
    q.shell((0, 0, 0), Y, [(0.96, 2.09), (1.05, 2.1), (1.05, 2.14), (0.96, 2.15)], "graphite", 36, lv=1)
    for k in range(3):
        f = F.radial(c, 120 * k + 90)
        f.box((0, 2.12, 0.985), (0.17, 0.1, 0.13), "steel_mid", lv=1)
        f.box((0, 2.115, 0.914), (0.11, 0.05, 0.024), "glow_violet", lv=1)
        f.box((0, 2.12, 1.052), (0.1, 0.04, 0.016), "safety")
    for k in range(4 if r.lod == 0 else 0):                    # magnetic guides hang from the crown, 12 mm clear of the ring
        f = F.radial(b, 90 * k)
        f.box((0, 2.27, 1.08), (0.06, 0.21, 0.02), "graphite")
        f.box((0, 2.185, 1.02), (0.07, 0.036, 0.13), "graphite")


# ------------------------------------------------------------------ outlets
def outlet(r, b, i):
    a, paint, glow, port = OUTLETS[i]
    f = out_frame(b, a)
    R, gy = GATE
    hu, v0, v1 = OPEN
    f.plate(cut_rect(-0.36, 0.36, 0.232, 0.72, 0.03), 1.3, 1.84, "steel_deep", 0.015, lv=2)
    f.span((-0.4, 0.4), (0.225, 0.29), (1.26, 1.88), "graphite", lv=1)

    def wall(w0, w1, u, v, colour, lv=1, e=0.0):
        f.band(cut_rect(-u, u, v[0], v[1], 0.05), cut_rect(-hu - e, hu + e, v0 - e, v1 + e, 0.012), w0, w1, colour, 0.0, lv)
    # gate house: two slabs with the slot of the knife gate between them, guides at the sides, lid
    wall(1.272, 1.322, 0.41, (0.66, 1.62), "steel_mid")
    wall(1.378, 1.48, 0.41, (0.66, 1.62), "steel_mid", 2)
    for s in (-1, 1):
        f.span(tuple(sorted((s * 0.352, s * 0.424))), (0.68, 1.6), (1.29, 1.46), "graphite", lv=1)
        f.span(tuple(sorted((s * 0.415, s * 0.436))), (0.9, 1.5), (1.31, 1.44), paint, lv=1)
    f.span((-0.352, 0.352), (0.68, 0.8), (1.31, 1.39), "graphite")
    f.span((-0.44, 0.44), (1.6, 1.655), (1.252, 1.5), "steel_deep", lv=2)
    # duct to the lens
    wall(1.47, 1.7, 0.36, (0.68, 1.4), "steel_mid", 2, 0.006)
    f.holed((-0.34, 0.34), (0.7, 1.36), (1.692, 1.77), (0, 1.0), 0.18, "steel_deep", 32, lv=1)
    for s in (-1, 1):
        g = f.sub(bone_frame((s * 0.36, 0, 0), (0, 0, -s), (0, 1, 0), (s, 0, 0)))
        g.flap((-s * 1.585 - 0.085, -s * 1.585 + 0.085), (0.78, 1.0), 0.0, "steel_light")
        for k in range(2):
            g.chevron((-s * (1.545 + 0.075 * k), 1.21), 0.085, (-0.004, 0.016), paint, s * 90, lv=1)
    f.span((-0.3, 0.3), (1.39, 1.43), (1.5, 1.68), "graphite", lv=1)
    x, z = d2(a)
    F.signal(r, b, (x * 1.59, 1.43, z * 1.59), f"Signalleuchte{i}", glow, paint)
    F.lens(r, b, f"Linse{i}", (x * 1.89, 1.0, z * 1.89), (x, 0, z), 0.2, paint, 140, "lens of the outlet turns while the building works", glow, 0.2, closed=False)
    # knife gate: blade, two rods through the lid, coloured cross bar above it
    k = coded(r, f"Klappe{i}", (x * R, gy, z * R), b)
    g = out_frame(k, a)
    g.span((-0.33, 0.33), (0.85, 1.19), (1.336, 1.364), "steel_light", lv=1)
    for e in (-1, 1):
        g.plate([(-0.17, 0.9), (0.17, 0.9), (0.17, 0.94), (-0.17, 0.94)], *sorted((1.35 + e * 0.01, 1.35 + e * 0.02)), paint)
        g.plate([(-0.17, 1.06), (0.17, 1.06), (0.17, 1.1), (-0.17, 1.1)], *sorted((1.35 + e * 0.01, 1.35 + e * 0.02)), "hazard")
        g.rod((e * 0.25, 1.17, 1.35), (e * 0.25, 1.73, 1.35), 0.012, "chrome", 8, lv=1)
    g.span((-0.3, 0.3), (1.7, 1.75), (1.33, 1.37), paint, lv=1)
    g.span((-0.32, -0.27), (1.69, 1.76), (1.322, 1.378), "graphite")
    g.span((0.27, 0.32), (1.69, 1.76), (1.322, 1.378), "graphite")
    r.anchor(port, (x * 2.3, 1.0, z * 2.3), b)


def details(r, b):
    """Close-up layer: coils, lights and ribs in the chamber, grates and bolts at the gate houses, conduits (level 0 only)."""
    if r.lod:
        return
    p, q = F.pen(b), F.plan(b)
    # field coil on the lower emitter, radial ribs and lights under the crown
    p.torus((0, 0.418, 0), Y, 0.626, 0.012, "brass", 32, 6)
    for k in range(8):
        a = 22.5 + 45 * k
        f = F.radial(b, a)
        f.strut((0, 2.345, 0.86), (0, 2.345, 1.27), 0.05, 0.05, "graphite", up=Y, lv=0)
        if k % 2:
            f.box((0.16, 2.352, 1.08), (0.05, 0.03, 0.2), "graphite_dark")
            f.box((0.16, 2.336, 1.08), (0.03, 0.02, 0.16), "glow_warm")
    # bolts of the orange crown band and hand rail round the roof
    for f in (F.front(b, 1.322), F.side(b, 1.322), F.back(b, -1.322), F.side(b, -1.322, -1)):
        for u in (-0.76, -0.38, 0.0, 0.38, 0.76):
            if abs(u) > 0.55 or f.m.translation.z < 1.0:
                f.screw((u, 2.47, 0.0), Z, 0.014)
    for pts in ([(1.27, 0.1), (1.27, 0.76), (1.24, 0.82)], [(-0.5, -1.27), (0.0, -1.27), (0.5, -1.27)], [(-1.27, -0.5), (-1.27, 0.0), (-1.27, 0.55)]):
        for x, z in pts[:3] if pts[0][0] != 1.27 else pts[:2]:
            p.rod((x, TOP - 0.008, z), (x, TOP + 0.3, z), 0.012, "safety", 6)
        ends = pts if pts[0][0] != 1.27 else pts[:2]
        for h, rr in ((0.3, 0.015), (0.16, 0.008)):
            p.rod((ends[0][0], TOP + h, ends[0][1]), (ends[-1][0], TOP + h, ends[-1][1]), rr, "safety", 6)
    # gate houses
    for i, (a, paint, glow, _) in enumerate(OUTLETS):
        f = F.radial(b, a)
        for e in (-1, 1):
            x, z = d2(a)
            f.solid((e * 0.25, 1.648, 1.35), Y, [(0.034, 0), (0.034, 0.02), (0.022, 0.026)], "brass", 10)
            for v in (0.98, 1.2, 1.42):
                f.screw((e * 0.436, v, 1.375), (e, 0, 0), 0.015)
            f.pipe([(e * 0.3, 0.62, 1.83), (e * 0.3, 0.62, 1.87), (e * 0.3, 0.26, 1.87)], 0.014, "brass", 0.02, 6, lv=0)
        for u in (-0.27, 0.27):
            for v in (0.75, 1.31):
                f.screw((u, v, 1.77), Z, 0.017)
        # number of the outlet as pips, name plate on the foot, tread grate towards the chamber
        f.span((-0.13, 0.13), (0.44, 0.58), (1.832, 1.852), "graphite_dark")
        for k in range(i + 1):
            u = (k - i / 2) * 0.07
            f.span((u - 0.022, u + 0.022), (0.47, 0.55), (1.844, 1.862), glow)
        f.warn((-0.3, 0.3), (0.32, 0.38), 1.84, 6)
        for k in range(5):
            f.span((-0.34 + k * 0.15, -0.26 + k * 0.15), (0.236, 0.262), (1.165, 1.255), "steel_mid")
        # lines of the gate cylinders
        f.pipe([(-0.36, 0.5, 1.7), (-0.41, 0.5, 1.7), (-0.41, 0.5, 1.56), (-0.41, 0.72, 1.56)], 0.012, "hose", 0.03, 6, lv=0)
        f.solid((-0.41, 0.7, 1.56), Y, [(0.02, 0), (0.03, 0.01), (0.03, 0.05), (0.018, 0.06)], "safety", 8)
    # switch boxes and conduits on the front pylons
    for s in (-1, 1):
        f = F.front(b, PYLON + 0.092)
        x = s * PYLON
        f.span((x - 0.065, x + 0.065), (0.82, 1.08), (-0.014, 0.05), "steel_deep")
        f.span((x - 0.05, x + 0.05), (0.84, 1.06), (0.044, 0.06), "steel_light")
        for k, paint in enumerate(("leaf", "hazard", "red")):
            f.solid((x - 0.03 + 0.03 * k, 1.03, 0.056), Z, [(0.009, 0), (0.009, 0.01)], paint, 6)
        f.warn((x - 0.08, x + 0.08), (0.42, 0.47), 0.006, 3)
        for k in range(2):
            p.pipe([(x + 0.03 * (k * 2 - 1), 0.41, PYLON + 0.112), (x + 0.03 * (k * 2 - 1), 0.83, PYLON + 0.112)], 0.01, ("hose", "sort")[k], 0.02, 5, lv=0)
    # cable loops from the emitter to the gate houses
    for a in (150, 210, 240, 300, 330, 30):
        f = F.radial(b, a)
        f.box((0, 0.405, 0.99), (0.09, 0.05, 0.07), "graphite")
        f.pipe([(0, 0.41, 0.99), (0, 0.45, 0.99), (0, 0.45, 1.1), (0, 0.3, 1.24), (0, 0.24, 1.3)], 0.016, "hose", 0.05, 6, lv=0)
    # gauge and door of the generator
    F.dial(b, (CABINET[0] + 0.12, 1.22, CABINET[1] + 0.25 + 0.024), 0.07)
    front = F.front(b, CABINET[1] + 0.25)
    front.flap((CABINET[0] - 0.17, CABINET[0] + 0.2), (0.42, 0.96), 0.0, "steel_light")
    front.light((CABINET[0] - 0.17, CABINET[0] - 0.02), (1.2, 1.225), 0.0)
    # ore on its way down the chute
    h = next(t for t in r.parts if t.name == "Waehlkopf")
    g = F.pen(h)
    for k, (x, y, z, rad, ore) in enumerate(((-0.55, 1.215, 0.06, 0.062, "ore_copper"), (-0.72, 1.115, -0.07, 0.055, "ore_rust"), (-0.88, 1.03, 0.04, 0.05, "ore_stone"), (-0.42, 1.31, -0.05, 0.05, "ore_stone"))):
        F.lump(g, (x, y, z), rad, ore, k + 20)


# ------------------------------------------------------------------ corners
def carousel(r, b):
    """Front left: samples of the sorted materials turn under the needle of an analyser."""
    cx, cz = CAROUSEL
    p = F.pen(b)
    p.solid((cx, 0.232, cz), Y, [(0.3, 0), (0.3, 0.05), (0.22, 0.08), (0.18, 0.3), (0.18, 0.52), (0.24, 0.6), (0.24, 0.655)], "steel_deep", 24, lv=2)
    p.shell((cx, 0.846, cz), Y, [(0.22, 0), (0.262, 0), (0.262, 0.03), (0.22, 0.03)], "safety", 24, lv=1)
    p.solid((cx, 0.88, cz), Y, [(0.05, 0), (0.05, 0.025)], "graphite", 12)
    c = move(r, "Probenkarussell", (cx, 0.92, cz), b, "Spin", Y, 25, "working", "carousel turns the samples under the needle")
    q = F.pen(c)
    q.solid((cx, 0.915, cz), Y, [(0.28, 0), (0.3, 0.012), (0.3, 0.03), (0.28, 0.04)], "steel_light", 28, lv=2)
    q.solid((cx, 0.95, cz), Y, [(0.06, 0), (0.06, 0.03), (0.035, 0.05), (0.035, 0.09), (0.05, 0.1), (0.03, 0.125)], "safety", 14, lv=1)
    ores = ("ore_rust", "ore_copper", "ore_stone", "sort", "hazard", "leaf")
    for k in range(6):
        x, z = d2(60 * k + 45)
        at = (cx + x * 0.2, 0.952, cz + z * 0.2)
        q.shell(at, Y, [(0.05, -0.004), (0.068, -0.004), (0.074, 0.05), (0.06, 0.05)], "graphite", 12, lv=1)
        F.lump(q, (at[0], 0.985, at[2]), 0.05, ores[k], k + 7)
    # analyser: post, arm, needle
    dx, dz = d2(135)
    post = (cx + dx * 0.4, cz + dz * 0.4)
    at = (cx + dx * 0.2, cz + dz * 0.2)
    p.solid((post[0], 0.232, post[1]), Y, [(0.05, 0), (0.05, 0.05), (0.03, 0.07), (0.03, 1.22)], "steel_mid", 12, lv=1)
    p.box((post[0], 1.47, post[1]), (0.1, 0.1, 0.1), "graphite", rot=(0, 45, 0), lv=1)
    p.strut((post[0], 1.47, post[1]), (at[0] + dx * 0.03, 1.47, at[1] + dz * 0.03), 0.07, 0.05, "safety", up=Y, lv=1)
    p.shell((at[0], 1.42, at[1]), Y, [(0.022, 0), (0.042, 0), (0.042, 0.1), (0.022, 0.1)], "graphite", 12, lv=0)
    n = move(r, "Probennadel", (at[0], 1.47, at[1]), b, "Slide", Y, -0.08, "swing", "needle dips to the samples and rises again")
    q = F.pen(n)
    q.solid((at[0], 1.16, at[1]), Y, [(0.004, 0), (0.014, 0.06), (0.014, 0.47)], "chrome", 10, lv=1)
    q.solid((at[0], 1.615, at[1]), Y, [(0.03, 0), (0.03, 0.04)], "safety", 10)
    q.shell((at[0], 1.24, at[1]), Y, [(0.01, 0), (0.024, 0), (0.024, 0.02), (0.01, 0.02)], "glow_cyan", 10)


def cabinet(r, b):
    """Rear left: field generator with vents, lights and a cable to the crown."""
    cx, cz = CABINET
    p, q = F.pen(b), F.plan(b)
    w = 0.25
    q.plate(cut_rect(cx - w - 0.03, cx + w + 0.03, cz - w - 0.03, cz + w + 0.03, 0.12, "a"), 0.236, 0.3, "graphite", lv=1)
    q.plate(cut_rect(cx - w, cx + w, cz - w, cz + w, 0.1, "a"), 0.232, 1.5, "steel_mid", 0.015, lv=2)
    q.plate(cut_rect(cx - w - 0.015, cx + w + 0.015, cz - w - 0.015, cz + w + 0.015, 0.11, "a"), 1.36, 1.44, "safety", lv=1)
    q.plate(cut_rect(cx - w - 0.02, cx + w + 0.02, cz - w - 0.02, cz + w + 0.02, 0.11, "a"), 1.49, 1.54, "graphite", lv=1)
    for f, u in ((F.back(b, cz - w), -cx - 0.03), (F.side(b, cx - w, -1), -(-cz) + 0.03)):
        f.vent((u - 0.17, u + 0.17), (0.98, 1.3), (0.0, 0.03), 5)
        f.flap((u - 0.15, u + 0.15), (0.4, 0.84), 0.0, "steel_light")
        f.light((u - 0.1, u + 0.1), (0.895, 0.92), 0.0)
    for k in range(3):                                          # insulators
        at = (cx + 0.12 - 0.12 * k, 1.53, cz + 0.12 - 0.12 * k)
        p.solid(at, Y, [(0.035, 0), (0.035, 0.03), (0.022, 0.035), (0.036, 0.055), (0.022, 0.075), (0.036, 0.095), (0.02, 0.115), (0.02, 0.14)], "dial", 10, lv=0)
        p.pipe([(at[0], 1.655, at[2]), (at[0], 1.95 - 0.05 * k, at[2]), (-1.13 + 0.03 * k, 2.1, -1.13 - 0.03 * k), (-1.03 + 0.03 * k, 2.4, -1.03 - 0.03 * k)], 0.012, ("safety", "hose", "sort")[k], 0.1, 6, lv=0)


def bottles(r, b):
    """Rear right: three pressure bottles of the gates in a rack, lines to the gate houses B and C."""
    p = F.pen(b)
    c = Vector((1.42, 0, -1.42))
    t = Vector((1, 0, 1)).normalized()
    o = Vector((1, 0, -1)).normalized()
    m = F.on(b, c, o)                                           # u along the rack, v up, w outwards
    m.span((-0.36, 0.36), (0.232, 0.29), (-0.17, 0.13), "graphite", lv=1)
    for k in range(3):
        at = c + t * (0.22 * (k - 1))
        p.solid((at.x, 0.234, at.z), Y, [(0.09, 0), (0.098, 0.02), (0.098, 0.766), (0.08, 0.846), (0.035, 0.906), (0.03, 0.946)], ("steel_light", "steel_deep", "steel_light")[k], 18, lv=2)
        p.shell((at.x, 0.86, at.z), Y, [(0.09, 0), (0.106, 0), (0.106, 0.06), (0.09, 0.06)], "safety", 18, lv=1)
        p.solid((at.x, 1.17, at.z), Y, [(0.04, 0), (0.04, 0.03), (0.022, 0.035), (0.022, 0.07)], "brass", 10)
    for y in (0.52, 0.98):
        m.span((-0.36, 0.36), (y, y + 0.045), (0.06, 0.12), "steel_deep", lv=1)
    for s in (-1, 1):
        m.span(tuple(sorted((s * 0.335, s * 0.375))), (0.28, 1.12), (-0.13, 0.118), "steel_deep", lv=1)
    a, e = c + t * -0.22, c + t * 0.22
    p.pipe([(a.x, 1.23, a.z), (a.x, 1.34, a.z), (0.75, 1.34, -1.58), (0.38, 1.34, -1.58)], 0.012, "brass", 0.06, 6, lv=0)
    p.pipe([(e.x, 1.23, e.z), (e.x, 1.34, e.z), (1.58, 1.34, -0.75), (1.58, 1.34, -0.38)], 0.012, "brass", 0.06, 6, lv=0)


def front_side(r, b):
    p = F.pen(b)
    F.console(r, b, 0.0, 1.72, 0.96, "safety", (0, 1.05, 1.7))
    F.marks(r, b, (0.0, 0.61), 1, 1.72)
    F.hologram(r, b, (0.3, 1.075, 1.39), "glow_violet")
    F.pillar(r, b, 1.12, 1.54, 1.42, 1.62, 1.68, 1.44, 1.1)
    F.sight_glass(r, b, (0.8, 0.42, 1.56), 1.06)
    p.box((0.8, 0.31, 1.47), (0.12, 0.16, 0.08), "graphite", lv=1)
    p.box((0.8, 0.255, 1.47), (0.22, 0.044, 0.2), "graphite", lv=0)


def roof_kit(r, b):
    p = F.pen(b)
    F.lamp(r, b, (-0.9, TOP, 0.9))
    F.beacon(r, b, (0.9, TOP, 0.9), "Warnleuchte", code=True)
    F.dish(r, b, (0.92, TOP, -0.92), 0.15, 60, 12, 0.24)
    c = (-0.89, TOP + 0.075, -0.89)
    fan = move(r, "Luefter0", c, b, "Spin", Y, 420, "power", "fan of the field generator")
    F.fan(r, b, fan, c, Y, 0.16, 6, 0.14)
    # ladder to the crown at the right side
    F.ladder(b, 1.44, -0.84, -0.54, 0.24, 3.25)
    for z in (-0.84, -0.54):
        p.box((1.375, 2.6, z), (0.17, 0.05, 0.05), "graphite", lv=1)
        p.box((1.44, 0.25, z), (0.1, 0.04, 0.08), "graphite", lv=0)
    # conduits down the inner side of the rear pylons
    for sx in (-1, 1):
        x = sx * (PYLON - 0.03)
        for k in range(2):
            p.pipe([(x + 0.03 * k, 0.39, -PYLON + 0.112), (x + 0.03 * k, 2.38, -PYLON + 0.098)], 0.011, ("hose", "safety")[k], 0.02, 5, lv=0)


# ------------------------------------------------------------------ assembly
def build(r):
    r.rig, r.rig_key, r.rig_pose = RIG, "logistics_rig", rig_pose
    b = r.part("Rumpf")
    F.deck(r, b)
    base(r, b)
    crown(r, b)
    tower(r, b)
    head(r, b)
    distributor(r, b)
    for i in range(3):
        outlet(r, b, i)
    carousel(r, b)
    cabinet(r, b)
    bottles(r, b)
    front_side(r, b)
    roof_kit(r, b)
    details(r, b)
    r.anchor("Port_In", (0, 4.4, 0), b)
    r.collider("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9))
    r.collider("Kammer", (0, 1.3, 0), (2.4, 2.12, 2.4))
    r.collider("Krone", (0, 2.6, 0), (2.64, 0.5, 2.64))
    r.collider("Turm", (0, 3.22, 0), (1.2, 0.76, 1.2))
    r.collider("Pult", (0, 0.72, 1.52), (0.98, 0.96, 0.48))
    r.collider("AuslassA", (-1.6, 1.0, 0), (0.7, 1.54, 0.88))
    r.collider("AuslassB", (0, 1.0, -1.6), (0.88, 1.54, 0.7))
    r.collider("AuslassC", (1.6, 1.0, 0), (0.7, 1.54, 0.88))
    r.collider("Karussell", (-1.52, 0.9, 1.48), (0.66, 1.32, 0.6))
    r.collider("Generator", (CABINET[0], 1.12, CABINET[1]), (0.54, 1.76, 0.54))
    r.collider("Flaschen", (1.42, 0.76, -1.42), (0.66, 1.04, 0.66))
    r.collider("Druckleitung", (0.74, 1.34, -1.58), (0.6, 0.1, 0.1))
    r.collider("Schauglas", (0.8, 0.93, 1.51), (0.2, 1.38, 0.24))
    r.collider("Instrumente", (1.33, 0.98, 1.52), (0.46, 1.48, 0.26))
    r.collider("Leiter", (1.44, 1.7, -0.69), (0.1, 2.9, 0.4))


# ------------------------------------------------------------------ poses of the parts LogisticsRig.cs drives
YAW = (0.0, -90.0, 180.0)


def rig_pose(values, seconds, outlet_=1):
    fill = values.get("fill", 0.0)
    work = values.get("working", 0.0)
    slides = {f"Klappe{i}": (0, RIG["gate"] * work if i == outlet_ else 0.0, 0) for i in range(3)}
    turns = {"Waehlkopf": (Y, YAW[outlet_] * work), "Zeiger0": (Z, 120 - 240 * fill), "Warnleuchte": (Y, 180 * seconds)}
    return turns, slides, {"Fuellstand": max(0.02, fill)}


def _head(yaw, gates=(0, 0, 0), extra=22.0):
    return dict(name=f"Kopf {yaw}", turns={"Waehlkopf": (Y, yaw), "Weiche": (Z, extra), "Verteilerstern": (Y, yaw * 1.7), "Scannerring": (Y, yaw * 0.4)},
                slides={f"Klappe{i}": (0, RIG["gate"] * g, 0) for i, g in enumerate(gates)})


AUDIT_MOVES = (
    ("Waehlkopf", "spin", Y, 0, 360), ("Klappe0", "slide", Y, 0.0, 0.32), ("Klappe1", "slide", Y, 0.0, 0.32), ("Klappe2", "slide", Y, 0.0, 0.32),
    ("Warnleuchte", "spin", Y, 0, 360), ("Fuellstand", "stretch", Y, 0.02, 1.0), ("Zeiger0", "turn", Z, -120, 120),
)
AUDIT_GROUPS = (
    {"name": "Waehlkopf", "parts": ("Waehlkopf", "Weiche", "Kopfring", "Klappe0", "Klappe1", "Klappe2", "Verteilerstern", "Scannerring"),
     "poses": (_head(0, (1, 0, 0)), _head(-90, (0, 1, 0)), _head(180, (0, 0, 1)), _head(0, (1, 1, 1))) + tuple(_head(a) for a in range(-345, 0, 15))},
    {"name": "Betrieb", "poses": (dict(signals=WORK, seconds=0.4), dict(signals=dict(WORK, door=0, swing=-1), seconds=0.9), dict(signals=dict(WORK, swing=1, fill=1), seconds=1.3))},
)
AUDIT_ALLOW = ()
