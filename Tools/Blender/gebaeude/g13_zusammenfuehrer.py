"""g13 Zusammenfuehrer (Building_Merger): merges up to four streams into one outlet, 4 x 4 m, 3.2 m tall. Counterpart of g12.

Unity space, metres, +z = operating side, origin = footprint centre at the foot.

Concept
    A vortex collector. Four intake horns stand on pylons at the corners, one per arriving chain; the flap of a horn stands open while
    its chain delivers. Their pipes drop into the cone over a round cage, in which a drum with eight scoops whirls the material round
    until it is one stream. That stream leaves through a single heavy outlet on the right (Port_Out): a duct with a main valve, three
    collars and the largest lens of the material buildings. Two compressors on the left feed the field through a tank at the back.
    Many small mouths above, one big mouth at the side: the function can be read from the silhouette.

Silhouette
    spider of four horns around a cone with a lens on top, glowing cage below, outlet block pointing right, two masts at the corners.

Materials
    bare and dark steel; orange collars, scoops and flaps' edges; blue band = sign of the merger; cyan = tractor field.

Animations (all rest without rotation)
    LogisticsRig.cs, code:
        Einlassklappe0..3 (70 degrees, flap i opens while more than i chains deliver), Trommel (spins while working), Fuellstand and
        Zeiger0 (fill), Warnleuchte
    BuildingRig signals, movement table:
        working   Durchflussrad0..3 (flow wheels in the pipes), Einlasslinse, Linse0
        power     Leitring (guide ring over the drum), Ventilrad0 (main valve), Luefter0/1, Hologramm, Messzeiger0
        swing     Verdichter0/1 (compressor rods, in opposition), Antenne, Antennenschuessel
        door      Pultklappe (NEW: cover of the console screen)
"""
import math

from mathutils import Matrix, Vector

import g10_formen as F
from g10_formen import X, Y, Z, bone_frame, coded, cut_rect, d2, move

NAME = "Building_Merger"
DESCRIPTION = ("Zusammenfuehrer 4 x 4 m: vier Einlasstrichter mit Klappen auf Pylonen, Wirbelkammer mit Sammeltrommel und Leitring, ein "
               "starker Auslass mit Hauptventil und Linse zu Port_Out (+x), Verdichter, Drucktank, Schauglas, Messsaeule und Pult. "
               "+z = Bedienseite, Pivot = Boden.")
SIZE = 4.2
FOOTPRINT = (4.0, 4.0)
HEIGHT = 3.2
LEVELS = 2
PARTS = ("Trommel", "Einlassklappe0", "Einlassklappe1", "Einlassklappe2", "Einlassklappe3", "Fuellstand", "Zeiger0", "Warnleuchte")
ANCHORS = ("Port_In",)
RIG = {"gate": 0.0, "clamp": 0.0, "arm": 0.0, "flap": 70.0}
BUDGET = (35000, 12250, 2800)
AO_REACH = 0.3

CORNERS = (45, 135, 225, 315)               # angles of the horns from +x towards +z = order of the flaps
HORN = 1.28                                 # radius of the horn centre
HINGE = (1.5, 2.98)                         # radius and height of the flap hinge
MOUTH = (0.27, 1.045, 1.515, 2.94)          # half width, inner and outer radius, height of the rim
DRUM = 0.8
TANK = (0.56, -1.62, 0.21, 0.62)            # y, z, radius, half length of the pressure tank
PRESS = (-1.62, 0.5)                        # x, |z| of the two compressors

CLEAR = (
    ("beam into the inlet lens", (-0.16, 2.95, -0.16), (0.16, 3.9, 0.16), ()),
    ("beam out of the outlet", (1.92, 0.9, -0.08), (2.4, 1.1, 0.08), ()),
    ("place in front of the console", (-0.6, 0.29, 2.05), (0.6, 2.0, 2.6), ()),
)
UNCOVERED_OK = ("Hologramm",)               # light, not a body

VIEWS = (
    ("vorne", (-4.4, 3.0, 7.2), (0.0, 1.45, 0.0), 34, (0.95, 0, 2.6, 200)),
    ("hinten", (5.2, 3.6, -6.6), (0.0, 1.4, 0.0), 34, (2.8, 0, -1.6, 30)),
    ("links", (-7.4, 2.2, 0.8), (0.0, 1.45, 0.0), 32, (-2.6, 0, 1.3, 270)),
    ("rechts", (7.0, 2.4, 3.2), (0.0, 1.45, 0.0), 32, None),
    ("oben", (2.6, 8.8, 5.2), (0.0, 1.2, 0.0), 32, None),
    ("front", (0.1, 1.75, 5.4), (0.0, 1.5, 0.0), 42, None),
    ("kammer", (-1.9, 1.9, 2.7), (0.0, 1.2, 0.0), 48, None),
    ("pult", (0.5, 1.75, 3.3), (0.1, 1.1, 1.4), 44, None),
    ("horn", (2.6, 3.4, 2.8), (0.9, 2.6, 0.9), 36, None),
)
WORK_VIEWS = tuple(v for v in VIEWS if v[0] in ("vorne", "hinten", "kammer", "pult", "horn"))
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.8, "fill": 0.6}
WORK_SECONDS = 0.35


def chamber(r, b):
    p = F.pen(b)
    # bowl with the lower emitter
    p.solid((0, 0, 0), Y, [(1.23, 0.2), (1.23, 0.28), (1.2, 0.3), (1.07, 0.34), (1.07, 0.47), (1.02, 0.52)], "steel_deep", 40, lv=2)
    p.shell((0, 0, 0), Y, [(1.05, 0.39), (1.094, 0.39), (1.094, 0.44), (1.05, 0.44)], "merge", 40, lv=1)
    p.solid((0, 0.51, 0), Y, [(0.24, 0), (0.24, 0.03), (0.16, 0.055)], "graphite", 24, lv=1)
    p.shell((0, 0.514, 0), Y, [(0.84, -0.004), (0.92, -0.004), (0.92, 0.018), (0.84, 0.018)], "glow_cyan", 40, lv=1)
    p.screws((0, 0.318, 0), Y, 1.142, 24, 0.014)
    # cage
    for k in range(8):
        x, z = d2(22.5 + 45 * k)
        F.radial(b, 22.5 + 45 * k).box((0, 1.12, 1.0), (0.06, 1.24, 0.07), "steel_light", lv=2 if k % 2 else 1)
        F.radial(b, 22.5 + 45 * k).box((0, 1.12, 1.04), (0.028, 1.0, 0.03), "safety")
    p.shell((0, 0, 0), Y, [(0.975, 1.02), (1.012, 1.02), (1.012, 1.05), (0.975, 1.05)], "graphite", 40)
    # cone with the neck of the inlet
    p.shell((0, 0, 0), Y, [(0.95, 1.69), (1.08, 1.67), (1.1, 1.7), (1.1, 1.8), (0.62, 2.14), (0.5, 2.2), (0.5, 2.76), (0.42, 2.76), (0.42, 2.18), (0.56, 2.06), (0.95, 1.78)], "steel_mid", 40, lv=2)
    p.shell((0, 0, 0), Y, [(1.06, 1.72), (1.122, 1.72), (1.122, 1.775), (1.06, 1.775)], "safety", 40, lv=2)
    p.shell((0, 0, 0), Y, [(0.48, 2.4), (0.522, 2.4), (0.522, 2.5), (0.48, 2.5)], "merge", 32, lv=1)
    p.shell((0, 0, 0), Y, [(0.49, 2.55), (0.512, 2.55), (0.512, 2.575), (0.49, 2.575)], "glow_cyan", 32, lv=1)
    p.shell((0, 0, 0), Y, [(0.47, 2.225), (0.58, 2.225), (0.58, 2.265), (0.47, 2.265)], "graphite", 32, lv=0)
    p.screws((0, 2.265, 0), Y, 0.548, 16, 0.012)
    for k in range(4):                                          # ribs and maintenance flaps on the cone between the pipes
        f = F.radial(b, 90 * k)
        s = F.Form(b, f.m @ bone_frame((0, 0, 0), (0, 0, 1), (0, 1, 0), (-1, 0, 0)))
        s.plate([(1.06, 1.78), (1.09, 1.82), (0.66, 2.16), (0.54, 2.3), (0.48, 2.3), (0.48, 2.17), (0.62, 2.1)], -0.016, 0.016, "graphite", lv=1)
        for e in (-1, 1):
            t = F.radial(b, 90 * k + e * 17)
            slope = t.sub(bone_frame((0, 1.965, 0.867), (1, 0, 0), Vector((0, 0.34, -0.48)).normalized(), Vector((0, 0.48, 0.34)).normalized()))
            slope.span((-0.1, 0.1), (-0.11, 0.11), (-0.03, 0.024), "steel_light")
            slope.span((-0.03, 0.03), (0.02, 0.045), (0.018, 0.04), "safety")
            for u in (-0.075, 0.075):
                for v in (-0.085, 0.085):
                    slope.screw((u, v, 0.024), Z, 0.01)
    F.lens(r, b, "Einlasslinse", (0, 2.9, 0), Y, 0.42, "safety", 90, "inlet lens turns while material arrives", "glow_cyan", 0.16, closed=False)
    # guide ring, floats under the cone
    g = move(r, "Leitring", (0, 1.62, 0), b, "Spin", Y, -45, "power", "guide ring of the vortex turns against the drum")
    q = F.pen(g)
    q.shell((0, 0, 0), Y, [(0.83, 1.6), (0.92, 1.59), (0.93, 1.62), (0.92, 1.645), (0.83, 1.64)], "graphite", 40, lv=1)
    for k in range(12 if r.lod == 0 else 6):
        f = F.radial(g, 360 / (12 if r.lod == 0 else 6) * k)
        f.box((0, 1.618, 0.8), (0.09, 0.02, 0.1), "glow_cyan", rot=(0, 25, 0), lv=1)


def drum(r, b):
    """Collecting drum: floor disc with whirl marks, eight scoops, open rim ring, ore on its way round."""
    t = coded(r, "Trommel", (0, 0.63, 0), b)
    q = F.pen(t)
    q.solid((0, 0, 0), Y, [(0.76, 0.592), (DRUM, 0.592), (DRUM, 0.64), (0.3, 0.655), (0.17, 0.72), (0.1, 0.98), (0.05, 1.12)], "steel_deep", 40, lv=2)
    q.shell((0, 0, 0), Y, [(0.7, 1.42), (0.79, 1.41), (0.8, 1.44), (0.8, 1.49), (0.7, 1.5)], "steel_light", 40, lv=1)
    q.shell((0, 0, 0), Y, [(0.785, 0.604), (0.822, 0.604), (0.822, 0.65), (0.785, 0.65)], "safety", 40, lv=1)
    n = 8
    for k in range(n):
        f = F.radial(t, 360 / n * k)
        secs = []
        for y, lean in ((0.63, 0.0), (0.95, 0.05), (1.25, 0.04), (1.47, -0.02)):
            secs.append([(lean - 0.01, y, 0.77), (lean - 0.06, y, 0.62), (lean + 0.01, y, 0.46), (lean + 0.03, y, 0.46), (lean - 0.038, y, 0.62), (lean + 0.012, y, 0.77)])
        f.loft(secs, "safety" if k % 2 else "steel_mid", lv=1)
    F.Form(t, Matrix.Identity(4))
    for k in range(4):                                          # whirl marks on the floor
        pts = []
        for s, w in ((0, 0.0), (1, 14.0)):
            line = [(0.3 + 0.13 * i / 5, 90 * k + 20 + 60 * i / 5 + w * (0.3 + 0.7 * i / 5)) for i in range(6)]
            line = [(rr * math.cos(math.radians(a)), rr * math.sin(math.radians(a))) for rr, a in line]
            pts += line if s == 0 else line[::-1]
        F.plan(t).plate(pts, 0.63, 0.664, "glow_cyan")
    for k, ore in enumerate(("ore_rust", "ore_copper", "ore_stone", "ore_rust", "ore_stone", "ore_copper", "hazard")):
        x, z = d2(51 * k + 10)
        R = (0.36, 0.44, 0.27)[k % 3]
        F.lump(q, (x * R, 0.72, z * R), (0.1, 0.085, 0.075)[k % 3], ore, k, lv=1 if k < 4 else 0)


def horns(r, b):
    """Four intakes: pylon, horn with flap, pipe with a flow wheel into the cone."""
    p = F.pen(b)
    hw, w0, w1, top = MOUTH
    wm = (w0 + w1) / 2
    for i, a in enumerate(CORNERS):
        f = F.radial(b, a)
        x, z = d2(a)
        # pylon behind the pipe
        def ring_(y, u, wa, wb):
            return [(-u, y, wa), (u, y, wa), (u, y, wb), (-u, y, wb)]
        f.loft([ring_(0.234, 0.1, 1.42, 1.62), ring_(2.3, 0.08, 1.44, 1.58)], "steel_mid", 0.015, lv=2)
        f.box((0, 0.26, 1.52), (0.3, 0.06, 0.3), "graphite", lv=1)
        for u in (-0.12, 0.12):
            for w in (1.405, 1.635):
                f.screw((u, 0.29, w), Y, 0.014)
        f.box((0, 1.25, 1.516), (0.22, 0.1, 0.22), "safety", lv=2)
        f.box((0, 1.335, 1.516), (0.2, 0.02, 0.2), "graphite")
        face = f.sub(bone_frame((0, 1.65, 1.594), X, Y, Z))
        face.light((-0.018, 0.018), (-0.2, 0.2), -0.002)
        for s in (-1, 1):
            f.strut((s * 0.05, 2.1, 1.5), (s * 0.2, 2.52, 1.42), 0.04, 0.05, "graphite", lv=1)
        # horn: outer skin tapers to the pipe, the mouth is a dark throat with a glowing seam
        f.loft([ring_(2.3, 0.13, HORN - 0.13, HORN + 0.24), ring_(2.44, 0.14, HORN - 0.14, HORN + 0.24), ring_(2.72, hw - 0.01, w0 + 0.01, w1 - 0.01), ring_(2.86, hw - 0.01, w0 + 0.01, w1 - 0.01)],
               "steel_mid", 0.012, lv=2)
        q = f.sub(bone_frame((0, 0, wm), (1, 0, 0), (0, 0, -1), (0, 1, 0)))     # u = tangent, v = inwards, w = up
        d = (w1 - w0) / 2
        q.band(cut_rect(-hw, hw, -d, d, 0.03), cut_rect(-hw + 0.045, hw - 0.045, -d + 0.045, d - 0.045, 0.01), 2.84, top, "safety", 0.0, lv=1)
        q.span((-hw + 0.03, hw - 0.03), (-d + 0.03, d - 0.03), (2.85, 2.872), "graphite_dark", lv=1)
        if r.lod == 2:                                          # plain rim, so that the flap still rests on its horn
            f.box((0, (2.84 + top) / 2, wm), (2 * hw, top - 2.84, 2 * d), "safety", lv=2)
        q.frame((-0.15, 0.15), (-0.14, 0.14), (2.866, 2.884), 0.016, "glow_cyan")
        # one to four pips on the outer face number the inlet
        o = f.sub(bone_frame((0, 2.79, w1 - 0.01), X, Y, Z))
        o.span((-0.13, 0.13), (-0.035, 0.035), (-0.006, 0.012), "graphite_dark", lv=0)
        for k in range(i + 1):
            o.span((-0.018 + (k - i / 2) * 0.055, 0.018 + (k - i / 2) * 0.055), (-0.02, 0.02), (0.004, 0.02), "hazard")
        # flap: hinge at the outer edge, lifts its inner edge (LogisticsRig: 70 degrees about cross(up, outwards))
        c = (x * HINGE[0], HINGE[1], z * HINGE[0])
        k = coded(r, f"Einlassklappe{i}", c, b)
        g = F.radial(k, a).sub(bone_frame((0, HINGE[1], HINGE[0]), (1, 0, 0), (0, 0, -1), (0, 1, 0)))
        g.plate(cut_rect(-hw + 0.012, hw - 0.012, 0.018, 0.44, 0.03), -0.028, -0.006, "steel_light", lv=2)
        g.plate(cut_rect(-0.16, 0.16, 0.09, 0.36, 0.03), -0.012, 0.008, "merge", lv=1)
        g.chevron((0, 0.22), 0.09, (0.002, 0.02), "hazard", 180)
        g.rod((-hw + 0.03, 0, 0), (hw - 0.03, 0, 0), 0.017, "iron", 8, lv=1)
        for s in (-1, 1):
            g.span((s * 0.19 - 0.025, s * 0.19 + 0.025), (-0.012, 0.1), (-0.012, 0.004), "graphite")
            f.box((s * (hw + 0.004), 2.965, HINGE[0] - 0.004), (0.026, 0.09, 0.05), "graphite", lv=0)
        # pipe with flow window
        path = [(0, 2.36, HORN), (0, 2.18, HORN), (0, 1.92, 0.78)]
        f.pipe(path, 0.1, "steel_light", 0.12, 14, lv=1)
        f.solid((0, 2.33, HORN), (0, -1, 0), [(0.128, 0), (0.128, 0.04), (0.112, 0.06)], "graphite", 18, lv=1)
        v = Vector((0, 1.92 - 2.18, 0.78 - HORN)).normalized()
        at = Vector((0, 2.18, HORN)) + v * 0.23
        f.flange(at + v * 0.17, v, 0.1, "graphite", 0.024, 8, lv=0)
        f.solid(at, X, [(0.1, -0.15), (0.126, -0.14), (0.126, 0.09)], "graphite", 20, lv=1)
        f.shell(at, X, [(0.105, 0.08), (0.138, 0.08), (0.138, 0.135), (0.118, 0.15), (0.105, 0.15)], "safety", 20, lv=1)
        w = move(r, f"Durchflussrad{i}", tuple(f.at(at + Vector((0.118, 0, 0)))), b, "Spin", (-z, 0, x), 300, "working", "flow wheel in the pipe of the inlet")
        h = F.radial(w, a).sub(bone_frame(at + Vector((0.118, 0, 0)), (0, 0, -1), (0, 1, 0), (1, 0, 0)))
        h.solid((0, 0, 0), Z, [(0.026, -0.02), (0.026, 0.022), (0.014, 0.032)], "graphite", 10, lv=1)
        for j in range(6):
            h.sub(Matrix.Rotation(math.pi / 3 * j, 4, 'Z')).box((0.055, 0, 0), (0.08, 0.01, 0.034), "hazard" if j % 2 else "steel_light", lv=j % 2)
        # field cable up the pylon
        for s in (-1, 1):
            f.pipe([(s * 0.06, 0.28, 1.418), (s * 0.05, 2.32, 1.438)], 0.011, ("hose", "merge")[s > 0], 0.02, 5, lv=0)


def outlet(r, b):
    """The single strong outlet on +x."""
    f = F.radial(b, 0)                                          # u = z, v = up, w = x
    p = F.pen(b)
    hole = cut_rect(-0.21, 0.21, 0.79, 1.21, 0.05)
    f.plate(cut_rect(-0.34, 0.34, 0.232, 0.66, 0.04), 1.1, 1.8, "steel_deep", 0.015, lv=2)
    f.band(cut_rect(-0.42, 0.42, 0.58, 1.42, 0.12), hole, 0.96, 1.7, "steel_mid", 0.0, lv=2)
    f.holed((-0.36, 0.36), (0.62, 1.38), (1.69, 1.76), (0, 1.0), 0.25, "steel_deep", 32, lv=2)
    for w in (1.12, 1.34, 1.56):
        f.band(cut_rect(-0.45, 0.45, 0.55, 1.45, 0.135), cut_rect(-0.4, 0.4, 0.6, 1.4, 0.11), w - 0.035, w + 0.035, "safety", 0.0, lv=2 if w > 1.5 else 1)
    for s in (-1, 1):
        g = f.sub(bone_frame((s * 0.42, 0, 0), (0, 0, -s), (0, 1, 0), (s, 0, 0)))
        for w in (1.23, 1.45):
            g.chevron((-s * w, 1.0), 0.16, (-0.004, 0.022), "merge", s * 90, lv=1)
        for w in (1.23, 1.45):
            g.light((-s * w - 0.05, -s * w + 0.05), (0.72, 0.745), 0.0, rim=0.012)
    F.lens(r, b, "Linse0", (1.885, 1.0, 0), X, 0.285, "safety", 140, "lens of the outlet turns while the building works", "glow_cyan", 0.24, closed=False)
    # main valve on top
    c = (1.34, 1.74, 0)
    p.solid((1.34, 1.392, 0), Y, [(0.17, 0), (0.17, 0.083), (0.12, 0.09), (0.1, 0.17), (0.055, 0.19), (0.045, 0.315), (0.03, 0.325)], "graphite", 20, lv=1)
    p.screws((1.34, 1.475, 0), Y, 0.146, 8, 0.013)
    p.rod((1.34, 1.7, 0), (1.34, 1.775, 0), 0.02, "chrome", 8)
    v = move(r, "Ventilrad0", c, b, "Turn", Y, 90, "power", "main valve opens with the power", 2)
    F.wheel(v, c, Y, 0.2, spokes=5)


def compressors(r, b):
    """Left: two compressors with a cooler fan between them, lines to the tank at the back."""
    px, pz = PRESS
    p, q = F.pen(b), F.plan(b)
    q.plate(cut_rect(px - 0.25, px + 0.25, -0.76, 0.76, 0.06), 0.232, 0.34, "graphite", 0.01, lv=2)
    F.side(b, px - 0.25, -1).warn((-0.62, 0.62), (0.255, 0.32), 0.0, 9)
    for i, s in enumerate((-1, 1)):
        z = s * pz
        p.solid((px, 0.33, z), Y, [(0.2, 0), (0.2, 0.06), (0.17, 0.08), (0.17, 0.46), (0.2, 0.48), (0.2, 0.54), (0.09, 0.57), (0.06, 0.62)], "steel_mid", 24, lv=2)
        for k in range(4):
            p.shell((px, 0.46 + k * 0.075, z), Y, [(0.16, 0), (0.198, 0.004), (0.198, 0.016), (0.16, 0.02)], "steel_deep", 24)
        p.shell((px, 0.835, z), Y, [(0.18, -0.02), (0.214, -0.02), (0.214, 0.016), (0.18, 0.016)], "safety", 24, lv=1)
        # guide frame of the rod
        for e in (-1, 1):
            p.rod((px + e * 0.14, 0.86, z), (px + e * 0.14, 1.52, z), 0.014, "steel_light", 8, lv=1)
        p.box((px, 1.525, z), (0.36, 0.05, 0.1), "graphite", lv=1)
        p.solid((px, 1.545, z), Y, [(0.05, 0), (0.05, 0.03), (0.03, 0.045)], "safety", 12)
        v = move(r, f"Verdichter{i}", (px, 1.14, z), b, "Slide", Y, 0.09 if i == 0 else -0.09, "swing", "compressor rod goes up and down, the two in opposition")
        k = F.pen(v)
        k.rod((px, 0.86, z), (px, 1.15, z), 0.034, "chrome", 12, lv=1)
        k.box((px, 1.18, z), (0.2, 0.09, 0.13), "safety", lv=1)
        k.box((px, 1.18, z), (0.16, 0.05, 0.146), "graphite")
        for e in (-1, 1):
            k.shell((px + e * 0.14, 1.18, z), Y, [(0.02, -0.055), (0.044, -0.055), (0.044, 0.055), (0.02, 0.055)], "graphite", 12, lv=1)
        k.solid((px, 1.22, z), Y, [(0.045, 0), (0.045, 0.03), (0.025, 0.045)], "iron", 10)
        p.pipe([(px + 0.1, 0.62, z), (px + 0.34, 0.62, z), (px + 0.34, 0.42, z)] if s > 0 else [(px, 0.6, z - 0.15), (px, 0.6, z - 0.42), (px + 0.0, 0.56, -1.4), (px + 0.36, 0.56, TANK[1]), (-TANK[3] - 0.02, 0.56, TANK[1])],
               0.035, "brass", 0.1, 10, lv=1)
    # cooler between them
    p.box((px, 0.44, 0), (0.42, 0.24, 0.46), "steel_deep", bevel=0.012, lv=2)
    F.side(b, px - 0.21, -1).vent((-0.18, 0.18), (0.37, 0.53), (0.0, 0.028), 3)
    c = (px, 0.555 + 0.08, 0)
    fan = move(r, "Luefter1", c, b, "Spin", Y, 380, "power", "fan between the compressors")
    F.fan(r, b, fan, c, Y, 0.13, 6, 0.13)


def tank(r, b):
    y, z, R, L = TANK
    p = F.pen(b)
    p.solid((-L, y, z), X, [(0, 0), (R * 0.5, 0.02), (R * 0.86, 0.07), (R, 0.15), (R, 2 * L - 0.15), (R * 0.86, 2 * L - 0.07), (R * 0.5, 2 * L - 0.02), (0, 2 * L)], "steel_light", 24, lv=2)
    for x in (-0.36, 0.36):
        p.hoop((x, y, z), X, R - 0.012, R + 0.014, -0.03, 0.03, "merge", 24, lv=1)
        F.side(b, x).plate([(z - 0.2, 0.232), (z + 0.2, 0.232), (z + 0.16, y - 0.03), (z - 0.16, y - 0.03)], -0.024, 0.024, "graphite", lv=2)
    # lines into the bowl, gauge, drain
    for x in (-0.16, 0.16):
        p.pipe([(x, y + 0.1, z), (x, y + 0.36, z), (x, y + 0.36, -1.24), (x, 0.42, -1.24), (x, 0.42, -1.0)], 0.03, "brass", 0.09, 8, lv=1)
        p.flange((x, y + 0.36, -1.44), Z, 0.03, "graphite", 0.014, 4, lv=0, wide=1.8)
    f = F.back(b, z - R)
    f.solid((0, y, 0), Z, [(0.074, -0.03), (0.074, 0.016), (0.044, 0.016), (0.036, 0.03)], "graphite", 18)
    f.screws((0, y, 0.016), Z, 0.056, 5, 0.007)
    f.span((-0.3, -0.12), (y - 0.03, y + 0.03), (-0.02, 0.01), "safety")
    p.pipe([(L - 0.04, y, z), (1.1, y, z), (1.1, 0.42, z), (1.26, 0.42, z)], 0.03, "brass", 0.06, 8, lv=1)


def rear_cooler(r, b):
    """Rear right: field cooler with fan on top."""
    cx, cz, w = 1.46, -1.46, 0.27
    q = F.plan(b)
    q.plate(cut_rect(cx - w - 0.03, cx + w + 0.03, cz - w - 0.03, cz + w + 0.03, 0.12, "b"), 0.236, 0.3, "graphite", lv=1)
    q.plate(cut_rect(cx - w, cx + w, cz - w, cz + w, 0.1, "b"), 0.232, 1.09, "steel_mid", 0.015, lv=2)
    q.plate(cut_rect(cx - w - 0.015, cx + w + 0.015, cz - w - 0.015, cz + w + 0.015, 0.105, "b"), 0.93, 1.0, "safety", lv=1)
    q.plate(cut_rect(cx - w - 0.02, cx + w + 0.02, cz - w - 0.02, cz + w + 0.02, 0.105, "b"), 1.05, 1.1, "graphite", lv=1)
    for f, u in ((F.back(b, cz - w), -cx + 0.03), (F.side(b, cx + w), cz + 0.03)):
        f.vent((u - 0.18, u + 0.18), (0.52, 0.86), (0.0, 0.03), 6)
        f.light((u - 0.12, u + 0.12), (0.4, 0.425), 0.0)
    c = (cx, 1.17, cz)
    fan = move(r, "Luefter0", c, b, "Spin", Y, 420, "power", "fan of the field cooler")
    F.fan(r, b, fan, c, Y, 0.17, 6, 0.14)


def masts(r, b):
    p = F.pen(b)
    # front right: status lamp
    x, z = 1.72, 1.36
    p.solid((x, 0.232, z), Y, [(0.09, 0), (0.09, 0.04), (0.045, 0.07), (0.04, 2.27)], "steel_deep", 14, lv=2)
    p.shell((x, 1.5, z), Y, [(0.03, 0), (0.06, 0), (0.06, 0.07), (0.03, 0.07)], "safety", 14, lv=1)
    p.shell((x, 1.95, z), Y, [(0.03, 0), (0.052, 0), (0.052, 0.12), (0.03, 0.12)], "glow_cyan", 14, lv=1)
    F.lamp(r, b, (x, 2.5, z), 0.12)
    # rear left: beacon, aerial on a bracket
    x, z = -1.6, -1.6
    p.solid((x, 0.232, z), Y, [(0.09, 0), (0.09, 0.04), (0.045, 0.07), (0.04, 2.32)], "steel_deep", 14, lv=2)
    p.shell((x, 1.35, z), Y, [(0.03, 0), (0.06, 0), (0.06, 0.07), (0.03, 0.07)], "safety", 14, lv=1)
    F.beacon(r, b, (x, 2.55, z), "Warnleuchte", code=True)
    p.strut((x, 1.76, z), (x, 1.76, z + 0.5), 0.09, 0.045, "graphite", up=Y, lv=1)
    p.strut((x, 1.45, z), (x, 1.75, z + 0.32), 0.03, 0.04, "graphite", up=Y, lv=1)
    F.dish(r, b, (x, 1.7825, z + 0.4), 0.15, 60, 12, 0.24)


def details(r, b):
    """Close-up layer of level 0: bolts, clamps, hoses, gauge of the tank, treads."""
    if r.lod:
        return
    p = F.pen(b)
    for k in range(24):                                         # bolts of the orange ring under the cone
        f = F.radial(b, 15 * k + 7.5)
        f.screw((0, 1.7475, 1.118), Z, 0.014)
    for a in CORNERS:
        f = F.radial(b, a)
        for y in (0.7, 1.05, 1.62, 1.98):                       # clamps of the field cables on the pylon
            w = 1.42 + (y - 0.234) / 2.066 * 0.02
            f.box((0, y, w - 0.004), (0.15, 0.026, 0.036), "steel_deep")
        for u in (-0.2, 0.0, 0.2):                              # bolts of the rim
            f.screw((u, 2.905, MOUTH[2]), Z, 0.013)
        for s in (-1, 1):
            for w in (1.14, 1.28, 1.42):
                f.screw((s * MOUTH[0], 2.905, w), (s, 0, 0), 0.013)
        # tread plate at the foot of the bowl
        for k in range(3):
            f.box(((k - 1) * 0.1, 0.25, 1.33), (0.05, 0.034, 0.1), "steel_mid")
    # gauge of the tank on a stem, valves on its lines
    y, z, R, L = TANK
    c = (0.42, y + R + 0.2, z - 0.02)
    p.rod((c[0], y + R - 0.03, c[2] + 0.03), (c[0], c[1], c[2] + 0.03), 0.014, "brass", 8)
    F.dial(b, c, 0.075, (0, 0, -1))
    F.needle(b, c, 0.075, (0, 0, -1), 130)
    for x in (-0.16, 0.16):
        p.solid((x, y + R + 0.04, z), Y, [(0.036, 0), (0.05, 0.01), (0.05, 0.05), (0.036, 0.06)], "safety_dark", 12)
        p.rod((x, y + R + 0.07, z), (x, y + R + 0.07, z - 0.1), 0.0085, "chrome", 6)
        F.wheel(b, (x, y + R + 0.07, z - 0.08), (0, 0, -1), 0.05, grip=False)
    # outlet: bolts of the collars, frame of the lens plate, steps
    f = F.radial(b, 0)
    for w in (1.12, 1.34, 1.56):
        for s in (-1, 1):
            for v in (0.75, 1.0, 1.25):
                f.screw((s * 0.45, v, w), (s, 0, 0), 0.014)
    for s in (-1, 1):
        for v in (0.68, 1.32):
            f.screw((s * 0.3, v, 1.76), Z, 0.018)
    f.warn((-0.28, 0.28), (0.3, 0.36), 1.8, 6)
    f.flap((-0.2, 0.2), (0.42, 0.62), 1.8, "steel_mid")
    # hoses of the compressors to the bowl, name plates
    for s in (-1, 1):
        p.pipe([(PRESS[0] + 0.12, 0.5, s * 0.27), (-1.3, 0.5, s * 0.27), (-1.2, 0.38, s * 0.27), (-1.05, 0.38, s * 0.24)], 0.02, "hose", 0.06, 8, lv=0)
    # back of the instrument pillar: service door and vent
    k = F.back(b, 1.44)
    k.flap((-1.46, -1.18), (0.42, 0.98), 0.0, "steel_light")
    k.vent((-1.46, -1.18), (1.12, 1.4), (0.0, 0.028), 5)


def front_side(r, b):
    p = F.pen(b)
    F.console(r, b, 0.0, 1.72, 0.96, "safety", (0, 1.05, 1.7))
    F.marks(r, b, (0.0, 0.61), 2, 1.72)
    F.hologram(r, b, (0.3, 1.075, 1.39))
    F.pillar(r, b, 1.12, 1.52, 1.44, 1.64, 1.68, 1.44, 1.1)
    F.sight_glass(r, b, (-0.92, 0.42, 1.62), 1.2, 0.065)
    p.box((-0.92, 0.31, 1.52), (0.12, 0.16, 0.08), "graphite", lv=1)
    p.box((-0.92, 0.255, 1.52), (0.22, 0.044, 0.2), "graphite", lv=0)
    # switch box front left with the cables of the horns
    q = F.plan(b)
    q.plate(cut_rect(-1.68, -1.26, 1.36, 1.6, 0.04), 0.232, 1.02, "steel_mid", 0.012, lv=2)
    q.plate(cut_rect(-1.7, -1.24, 1.34, 1.62, 0.045), 1.0, 1.05, "graphite", lv=1)
    f = F.front(b, 1.6)
    f.flap((-1.62, -1.32), (0.36, 0.72), 0.0, "steel_light")
    f.vent((-1.62, -1.32), (0.79, 0.95), (0.0, 0.028), 3)
    f.warn((-1.62, -1.32), (0.27, 0.32), 0.0, 5)
    for k in range(3):
        p.pipe([(-1.56 + 0.09 * k, 1.03, 1.44), (-1.56 + 0.09 * k, 1.2 + 0.03 * k, 1.44), (-1.16 + 0.04 * k, 1.34, 1.16 - 0.03 * k)], 0.012, ("safety", "hose", "merge")[k], 0.08, 6, lv=0)


def build(r):
    r.rig, r.rig_key, r.rig_pose = RIG, "logistics_rig", rig_pose
    b = r.part("Rumpf")
    F.deck(r, b)
    chamber(r, b)
    drum(r, b)
    horns(r, b)
    outlet(r, b)
    compressors(r, b)
    tank(r, b)
    rear_cooler(r, b)
    masts(r, b)
    front_side(r, b)
    details(r, b)
    r.anchor("Port_In", (0, 3.8, 0), b)
    r.anchor("Port_Out", (2.3, 1.0, 0), b)
    r.collider("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9))
    r.collider("Trommel", (0, 1.05, 0), (2.24, 1.62, 2.24))
    r.collider("Trichter", (0, 2.12, 0), (1.9, 0.6, 1.9))
    r.collider("Hals", (0, 2.62, 0), (1.08, 0.56, 1.08))
    r.collider("Pult", (0, 0.72, 1.52), (0.98, 0.96, 0.48))
    r.collider("Auslass", (1.5, 1.02, 0), (0.8, 1.58, 0.9))
    for i, a in enumerate(CORNERS):
        x, z = d2(a)
        r.collider(f"Einlass{i}", (x * HORN, 2.62, z * HORN), (0.66, 0.66, 0.66))
        r.collider(f"Stuetze{i}", (x * 1.52, 1.3, z * 1.52), (0.26, 2.12, 0.26))
    r.collider("Verdichter", (PRESS[0], 0.9, 0), (0.52, 1.36, 1.54))
    r.collider("Tank", (0.08, 0.6, -1.6), (1.8, 0.76, 0.5))
    r.collider("Rohr", (-1.3, 0.56, -1.32), (0.8, 0.12, 0.7))
    r.collider("Luefter", (1.46, 0.74, -1.46), (0.58, 1.04, 0.58))
    r.collider("Mast", (-1.6, 1.4, -1.6), (0.2, 2.36, 0.2))
    r.collider("Antenne", (-1.6, 1.98, -1.2), (0.44, 0.5, 0.4))
    r.collider("Lampe", (1.72, 1.4, 1.36), (0.2, 2.36, 0.2))
    r.collider("Schauglas", (-0.92, 1.0, 1.57), (0.2, 1.52, 0.24))
    r.collider("Instrumente", (1.32, 0.98, 1.54), (0.44, 1.48, 0.26))
    r.collider("Schaltkasten", (-1.47, 0.76, 1.46), (0.46, 1.08, 0.32))


# ------------------------------------------------------------------ poses of the parts LogisticsRig.cs drives
def hinge(a):
    """cross(up, outwards), as LogisticsRig computes it from the place of the flap."""
    x, z = d2(a)
    return (z, 0, -x)


def flaps(count, share=1.0):
    return {f"Einlassklappe{i}": (hinge(a), RIG["flap"] * share if i < count else 0.0) for i, a in enumerate(CORNERS)}


def rig_pose(values, seconds, inlets=3):
    fill = values.get("fill", 0.0)
    turns = flaps(inlets, values.get("working", 0.0))
    turns.update({"Trommel": (Y, 140 * seconds), "Zeiger0": (Z, 120 - 240 * fill), "Warnleuchte": (Y, 180 * seconds)})
    return turns, {}, {"Fuellstand": max(0.02, fill)}


AUDIT_MOVES = (
    ("Trommel", "spin", Y, 0, 360),
    *((f"Einlassklappe{i}", "turn", hinge(a), 0, 70) for i, a in enumerate(CORNERS)),
    ("Warnleuchte", "spin", Y, 0, 360), ("Fuellstand", "stretch", Y, 0.02, 1.0), ("Zeiger0", "turn", Z, -120, 120),
)
AUDIT_GROUPS = (
    {"name": "Klappen", "parts": tuple(f"Einlassklappe{i}" for i in range(4)) + ("Einlasslinse",), "poses": tuple(dict(name=f"offen {s}", turns=flaps(4, s)) for s in (0.25, 0.5, 0.75, 1.0))},
    {"name": "Wirbel", "parts": ("Trommel", "Leitring"), "poses": tuple(dict(name=f"Trommel {t}", turns={"Trommel": (Y, t * 11), "Leitring": (Y, -t * 3)}) for t in range(1, 9))},
    {"name": "Betrieb", "poses": (dict(signals=WORK, seconds=0.35), dict(signals=dict(WORK, door=0, swing=-1), seconds=0.9), dict(signals=dict(WORK, swing=1, fill=1), seconds=1.3))},
)
AUDIT_ALLOW = ()
