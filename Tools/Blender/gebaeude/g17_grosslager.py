"""g17 Industrielles Grosslager (Building_GreatStore): 4 x 4 cells (8 x 8 m), 7.5 m tall, two levels (plan LOGISTIKNETZ, #297).

Unity space, metres, +z = front (console in a niche of the plinth, status lamp, two fill gauges), origin = footprint centre at
the foot. Points the game looks up (Buildings/BuildingModels): "Port_In" (0, 7.9, 0) over the inlet lens on the distributor
(StorageRules: four inlets, all beams end there), "Port_Out" = outlet A (4.3, 1, 2); further outlets B (-4.3, 1, 2),
C (4.3, 1, -2), D (-4.3, 1, -2) as "Port_Out_B/C/D" exactly where BuildingModels.StoreOutlet puts its own points (the game does
not read them from the model yet), "Bedienpult" in front of the console niche, status lamp on the plinth's front left corner,
level marks Stufe1..2.

Four armoured drums stand on a 1.45 m plinth gallery; the four beam outlets (A orange, B cyan, C lime, D yellow, pips 1..4) leave
the plinth's long sides at 1 m. A central column carries the distributor on top: the inlet lens, a turning distributor head and
four chutes into the drum inlets (the four inlets). A cross shaped catwalk with rails runs between the drum tops; a ladder on
+x leads from the ground over the plinth to it. Front drums: telescoping fill gauges; plinth front: dial and level marks.

Rest pose = empty, idle and closed. Moving parts: see r.moving(...) (gebaeude_kit MOTION TABLE, "fill" = BuildingRig.Fill).
"""
import math

from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import PLAN, Pen, X, Y, Z, bone_frame, cut_rect
import g_hilfe_logistik as L
import g_hilfe_lager as S
from g_hilfe_lager import at, normal, tangent, surf, arc
import pump_kit as P

NAME = "Building_GreatStore"
DESCRIPTION = ("Industrielles Grosslager 8 x 8 m, 7.5 m hoch: vier gepanzerte Trommeln auf einem Sockel mit Galerie, vier Auslaesse "
               "A..D an den Seiten (Port_Out = A, Port_Out_B..D), Verteilerkopf mit Einlasslinse (Port_In) und vier Rinnen in die "
               "Trommeln, Laufsteg mit Gelaender, Leiter, Pult in einer Nische, Teleskop-Fuellstaende, Zeiger, Warnleuchte, Luefter. "
               "Bewegte Teile siehe moving.")
SIZE = 8.0
FOOTPRINT = (8.0, 8.0)
HEIGHT = 7.5
LEVELS = 2
PARTS = ("Sockel", "Trommeln", "Verteiler")
ANCHORS = ("Port_In", "Port_Out_B", "Port_Out_C", "Port_Out_D")
AO_REACH = 0.5

GROUND = 0.2                  # floor slab
PX, PZ = 3.58, 3.92           # plinth half extents
PT = 1.45                     # plinth top
NICHE = (1.15, 3.05)          # console niche (open to the sky): half width, back wall z
DC = 1.95                     # drum centres (+-DC, +-DC)
R, RA = 1.58, 1.66            # drum core / armour
TIERS = ((1.55, 2.95), (3.01, 4.41), (4.47, 5.8))
TOP = 5.92                    # top of the drums (shoulder starts)
CAP = 6.24                    # drum caps
WALK = 6.3                    # catwalk floor
HUB_R = 0.72
OUT_FACE = 3.54               # outlet housing faces (lens at 4.0, port at 4.3)
OUTLETS = ((1, 2.0, "outlet_a", "Port_Out"), (-1, 2.0, "outlet_b", "Port_Out_B"), (1, -2.0, "outlet_c", "Port_Out_C"), (-1, -2.0, "outlet_d", "Port_Out_D"))
LADDER = (3.74, 0.0)
LAMP = (-3.3, 2.25, 3.62)

CLEAR = tuple((f"beam to {port}", (sx * 4.04 if sx > 0 else -4.6, 0.8, z - 0.2), (4.6 if sx > 0 else -4.04, 1.2, z + 0.2), ())
              for sx, z, _, port in OUTLETS) + (
    ("beam to Port_In", (-0.4, 7.25, -0.4), (0.4, 8.2, 0.4), ()),
    ("place in front of the console", (-0.6, GROUND + 0.05, 3.98), (0.6, 2.0, 4.6), ()),
)
UNCOVERED_OK = ("Hologramm",)

VIEWS = (
    ("vorne", (-11.0, 7.4, 13.6), (0.2, 3.4, 0.4), 38, (-1.6, 0, 4.6, 200)),
    ("hinten", (12.0, 8.4, -12.6), (0.0, 3.4, 0.0), 38, (2.6, 0, -4.6, 30)),
    ("oben", (-5.4, 18.0, 8.6), (0.0, 5.0, 0.0), 42, None),
    ("auslass", (11.0, 3.2, 5.0), (1.8, 1.8, 0.2), 38, (4.6, 0, -0.8, 260)),
    ("pult", (2.6, 2.4, 8.0), (0.0, 1.0, 3.4), 40, None),
)
WORK_VIEWS = (
    ("vorne", (-11.0, 7.4, 13.6), (0.2, 3.4, 0.4), 38, (-1.6, 0, 4.6, 200)),
    ("oben", (-4.0, 12.0, 6.0), (0.0, 6.4, 0.0), 40, None),
)
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.6, "fill": 0.8}
WORK_SECONDS = 0.35


def plan(part, y=0.0):
    return Pen(part, Matrix.Translation((0, y, 0)) @ PLAN)


def side_pen(part, n):
    """Pen on the plinth wall facing n: u along the wall, v up, w outwards (w = 0 on the wall face)."""
    half = PX if abs(n[0]) > 0.5 else PZ
    return G.wall_pen(part, {(1, 0): "right", (-1, 0): "left", (0, 1): "front", (0, -1): "back"}[(n[0], n[1])], half)


# ------------------------------------------------------------------ plinth gallery
def plinth(r):
    p = r.part("Sockel")
    L.deck(r, p, 7.9, 7.9, h=GROUND, cut=0.4)
    q = plan(p)
    nx, nz = NICHE
    # body: the back block and two wings beside the console niche; graphite rim on top
    for e, y0, y1, colour, bev in ((0.0, GROUND, PT - 0.08, "violet_dark", 0.03), (0.03, PT - 0.08, PT - 0.02, "graphite", 0.01)):
        q.plate(cut_rect(-PX - e, PX + e, -PZ - e, nz + 0.01, 0.4 + e, "ab"), y0, y1, colour, bev, lv=2)
        q.plate(cut_rect(-PX - e, -nx, nz - 0.01, PZ + e, 0.4 + e, "d"), y0, y1, colour, bev, lv=2)
        q.plate(cut_rect(nx, PX + e, nz - 0.01, PZ + e, 0.4 + e, "c"), y0, y1, colour, bev, lv=2)
    if r.lod < 2:
        for i in range(6):
            for k in range(6):
                x0, z0 = -PX + 0.12 + i * (2 * PX - 0.24) / 6, -PZ + 0.12 + k * (2 * PZ - 0.24) / 6
                x1, z1 = x0 + (2 * PX - 0.24) / 6, z0 + (2 * PZ - 0.24) / 6
                corners = {(0, 0): "a", (5, 0): "b", (5, 5): "c", (0, 5): "d"}.get((i, k), "")
                if k == 5 and i in (2, 3):
                    z1 = nz + 0.012                  # the console niche is open
                q.plate(cut_rect(x0 + 0.012, x1 - 0.012, z0 + 0.012, z1 - 0.012, 0.3 if corners else 0, corners), PT - 0.02, PT, "deck" if (i + k) % 2 else "floor", 0.0, lv=1)
    else:
        q.plate(cut_rect(-PX, PX, -PZ, nz, 0.4, "ab"), PT - 0.02, PT, "deck", 0.0, lv=2)
    b = Pen(p)
    for n in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        f = side_pen(p, n)
        half = PZ if abs(n[0]) > 0.5 else PX
        runs = ((-half + 0.45, -NICHE[0] - 0.05), (NICHE[0] + 0.05, half - 0.45)) if n == (0, 1) else ((-half + 0.45, half - 0.45),)
        for u0, u1 in runs:
            f.span((u0, u1), (PT - 0.2, PT - 0.14), (0.0, 0.012), "glow_violet", 0.0, lv=0)
            f.span((u0 - 0.05, u1 + 0.05), (PT - 0.08, PT - 0.02), (0.0, 0.035), "safety", 0.0, lv=1)
        # pilasters, skipping the outlets, the niche and the ladder
        for u in (-3.0, -1.0, 1.0, 3.0) if abs(n[0]) > 0.5 else (-3.0, -1.6, 1.6, 3.0):
            if abs(n[0]) > 0.5 and (abs(abs(u) - 2.0) < 0.6 or abs(u) < 0.5):
                continue
            f.span((u - 0.07, u + 0.07), (GROUND, PT - 0.08), (0.0, 0.07), "graphite", 0.01, lv=1)
            f.screw((u, 0.45, 0.07), Z, 0.018)
            f.screw((u, PT - 0.25, 0.07), Z, 0.018)
    # long sides: louvres between the outlets, back: maintenance door and louvres
    for sx in (-1, 1):
        f = side_pen(p, (sx, 0))
        for u in (-3.05, 3.05):
            f.louvre((u - 0.3, u + 0.3), (0.45, 1.05), (-0.01, 0.03), 5, lv=0)
    f = side_pen(p, (0, -1))
    for u in (-2.3, 2.3, -0.4):
        if u == -0.4:
            continue
        f.louvre((u - 0.45, u + 0.45), (0.45, 1.05), (-0.01, 0.03), 5, lv=0)
    door(r, p)
    # niche: back wall panel, light strip in the ceiling, hazard edge at the front of the floor
    f = Pen(p, bone_frame((0, 0, nz), X, Y, Z))
    f.span((-nx + 0.05, nx - 0.05), (GROUND + 0.05, PT - 0.32), (0.0, 0.02), "graphite", 0.0, lv=1)
    f.span((-nx + 0.15, nx - 0.15), (1.15, 1.22), (0.02, 0.03), "glow_violet", 0.0, lv=0)
    S.rail(b, [(-nx + 0.04, PZ - 0.06), (-nx + 0.04, nz + 0.05), (nx - 0.04, nz + 0.05), (nx - 0.04, PZ - 0.06)], PT, height=0.9, posts=1.2)
    for s in (-1, 1):
        b.box((s * (nx - 0.04), (GROUND + PT) / 2, PZ - 0.04), (0.1, PT - GROUND - 0.1, 0.1), "safety", bevel=0.01, lv=1)
    # corner bumpers on the floor slab
    for sx in (-1, 1):
        for sz in (-1, 1):
            if sz > 0 and sx < 0:
                continue
            L.bumper(p, sx * 3.72, sz * 3.72, GROUND)
    return p


def door(r, p):
    f = side_pen(p, (0, -1))
    f.span((-0.55, 0.55), (GROUND, 1.3), (-0.02, 0.0), "graphite_dark", 0.0, lv=1)
    f.span((-0.63, 0.63), (1.3, 1.36), (-0.01, 0.06), "graphite", 0.0, lv=1)
    for s in (-1, 1):
        f.span(sorted((s * 0.55, s * 0.63)), (GROUND, 1.3), (-0.01, 0.06), "safety", 0.0, lv=1)
    hinge = f.at((-0.53, 0.75, 0.03))
    part = r.moving("Wartungstuer", tuple(hinge), p, "Turn", Y, 95, "door", "maintenance door into the plinth gallery swings open")
    q = side_pen(part, (0, -1))
    q.panel((-0.53, 0.53), (GROUND + 0.02, 1.28), (0.0, 0.05), "hull", bevel=0.01, lv=1)
    q.span((-0.4, 0.4), (0.95, 1.15), (0.05, 0.056), "graphite_dark", 0.0, lv=0)
    q.span((0.32, 0.42), (0.62, 0.7), (0.05, 0.09), "safety", 0.0, lv=0)
    q.hazard((0.0, 0.32, 0.055), (0.9, 0.1, 0.01), 5, lv=0)


# ------------------------------------------------------------------ drums
def drums(r, sockel):
    p = r.part("Trommeln", parent=sockel)
    b = Pen(p)
    for sx in (-1, 1):
        for sz in (-1, 1):
            c = (sx * DC, sz * DC)
            inward = math.degrees(math.atan2(-sx, -sz))
            front = sz > 0
            gaps = ((0.0, 6.0),) if front else ()

            def colour(t, k, sx=sx, sz=sz):
                if t == 1:
                    return "hull" if (k + (sx > 0) * 2) % 4 == 0 else "violet"
                return "violet_dark" if t == 0 else "violet"
            S.drum(b, c, R, RA, PT, TOP, TIERS, colour, gaps, 12, 15.0,
                   collars=((PT, TIERS[0][0], "safety", 0.07), (2.95, 3.01, "graphite_dark", 0.025), (4.41, 4.47, "graphite_dark", 0.025),
                            (TIERS[-1][1], TOP, "safety", 0.05)),
                   hidden=(inward - 60, inward + 60), step=6.0, bevel=0.0, far="violet", far_bands=((PT, 1.55, "safety"), (5.8, TOP, "safety")))
            # shoulder and cap with the drum inlet
            b.lathe((c[0], TOP, c[1]), Y, [(0, 0), (RA + 0.02, 0), (RA, 0.05), (1.32, 0.2), (0.62, CAP - TOP), (0, CAP - TOP)], "hull", 40, lv=2)
            for k in range(8):
                a = 22.5 + 45 * k
                if S.in_gap(a, ((inward, 50),)):
                    continue
                f = Pen(p, bone_frame(at(a, 0, TOP, c), normal(a), Y, tangent(a)))
                f.plate([(0.62, CAP - TOP), (1.32, 0.2), (RA, 0.05), (RA + 0.02, 0.0), (RA + 0.02, 0.035), (1.34, 0.23), (0.64, CAP - TOP + 0.03)],
                        -0.025, 0.025, "graphite", 0.0, lv=1)
            b.ring((c[0], TOP + 0.1, c[1]), Y, 1.47, 1.5, 0, 0.025, "glow_violet", 40, 0, lv=0)
            b.ring((c[0], CAP - 0.02, c[1]), Y, 0.26, 0.4, 0, 0.18, "graphite", 20, lv=1)
            b.ring((c[0], CAP + 0.1, c[1]), Y, 0.34, 0.42, 0, 0.06, "safety", 20, 0, lv=1)
            if front:
                S.gauge_column(r, p, 0.0, R, RA, "0" if sx < 0 else "1", 1.62, 0.95, 0.75, 4, c=c)
    return p


# ------------------------------------------------------------------ distributor, chutes, catwalk
def distributor(r, sockel):
    p = r.part("Verteiler", parent=sockel)
    b = Pen(p)
    # central column between the drums
    b.tube((0, PT, 0), (0, WALK, 0), 0.32, "graphite", 20, lv=2)
    for y in (2.2, 3.7, 5.2):
        b.ring((0, y, 0), Y, 0.31, 0.4, 0, 0.12, "safety", 20, 0, lv=1)
    b.lathe((0, PT, 0), Y, [(0, 0), (0.55, 0), (0.55, 0.06), (0.36, 0.14), (0, 0.14)], "graphite_dark", 20, lv=1)
    # distributor housing on the catwalk cross
    b.lathe((0, WALK, 0), Y, [(0, 0), (HUB_R, 0), (HUB_R, 0.42), (HUB_R - 0.06, 0.48), (0.42, 0.52), (0, 0.52)], "hull", 32, lv=2)
    b.ring((0, WALK + 0.06, 0), Y, HUB_R - 0.01, HUB_R + 0.04, 0, 0.08, "violet", 32, 0, lv=1)
    b.ring((0, WALK + 0.3, 0), Y, HUB_R - 0.01, HUB_R + 0.015, 0, 0.03, "glow_violet", 32, 0, lv=0)
    for k in range(8):
        a = 22.5 + 45 * k
        f = surf(p, a, HUB_R)
        f.span((-0.03, 0.03), (WALK + 0.02, WALK + 0.42), (-0.01, 0.03), "graphite", 0.0, lv=1)
    # turning distributor head with four spouts
    head = r.moving("Verteilerkopf", (0, WALK + 0.52, 0), p, "Spin", Y, 60, "working", "distributor head turns its spouts round while material arrives")
    q = Pen(head)
    q.lathe((0, WALK + 0.52, 0), Y, [(0, 0), (0.5, 0), (0.5, 0.1), (0.44, 0.16), (0, 0.16)], "violet", 28, lv=1)
    for k in range(4):
        a = 45 + 90 * k
        g = Pen(head, bone_frame((0, WALK + 0.58, 0), normal(a), Y, tangent(a)))
        g.span((0.38, 0.6), (-0.05, 0.05), (-0.06, 0.06), "safety", 0.0, lv=1)
        g.span((0.58, 0.62), (-0.04, 0.04), (-0.04, 0.04), "glow_violet", 0.0, lv=0)
    # inlet lens on top (all four inlets end in it), Port_In above
    lens_c = (0, WALK + 0.68 + 0.16, 0)
    b.tube((0, WALK + 0.52, 0), (0, WALK + 0.7, 0), 0.18, "graphite", 14, lv=1)
    L.lens(r, p, "Einlasslinse", lens_c, Y, 0.3, "violet", "working", 90, "inlet lens turns while the beams deliver", glow="glow_violet", closed=False)
    r.anchor("Port_In", (0, 7.9, 0), p)
    # four chutes from the housing into the drum inlets
    for sx in (-1, 1):
        for sz in (-1, 1):
            d = Vector((sx, 0, sz)).normalized()
            a0 = Vector((0, WALK + 0.3, 0)) + d * (HUB_R - 0.05)
            a1 = Vector((sx * DC, CAP + 0.2, sz * DC)) - d * 0.32
            b.tube(tuple(a0), tuple(a1), 0.12, "violet", 14, lv=2)
            b.ring(tuple(a0 + d * 0.12), a1 - a0, 0.115, 0.15, 0, 0.06, "graphite", 14, 0, lv=1)
            b.ring(tuple(a1 - (a1 - a0).normalized() * 0.18), a1 - a0, 0.115, 0.15, 0, 0.06, "safety", 14, 0, lv=1)
            b.lathe(tuple(a1), Vector((sx * 0.4, -1, sz * 0.4)), [(0, 0), (0.15, 0), (0.15, 0.12), (0, 0.12)], "graphite", 14, lv=1)
    catwalk(r, p)
    return p


def catwalk(r, p):
    b = Pen(p)
    q = plan(p)
    w = 0.36
    for along_x in (True, False):
        for s in (-1, 1):
            u0, u1 = sorted((s * (HUB_R - 0.02), s * 3.5))
            rect = cut_rect(u0, u1, -w, w) if along_x else cut_rect(-w, w, u0, u1)
            q.plate(rect, WALK - 0.06, WALK, "graphite", 0.0, lv=2)
            if r.lod == 0:
                n = int((u1 - u0) / 0.14)
                for k in range(n):
                    u = u0 + (k + 0.5) * (u1 - u0) / n
                    rr = cut_rect(u - 0.035, u + 0.035, -w + 0.04, w - 0.04) if along_x else cut_rect(-w + 0.04, w - 0.04, u - 0.035, u + 0.035)
                    q.plate(rr, WALK, WALK + 0.008, "deck", 0.0, lv=0)
            # edge profiles
            for e in (-1, 1):
                rr = cut_rect(u0, u1, e * w - 0.03, e * w + 0.03) if along_x else cut_rect(e * w - 0.03, e * w + 0.03, u0, u1)
                q.plate(rr, WALK - 0.1, WALK + 0.04, "safety", 0.0, lv=1)
            # struts down onto the drum shoulders on both sides
            for t in (1.4, 2.6):
                for e in (-1, 1):
                    pos = Vector((s * t, 0, e * (w - 0.06))) if along_x else Vector((e * (w - 0.06), 0, s * t))
                    dc = Vector((math.copysign(DC, pos.x), 0, math.copysign(DC, pos.z)))
                    foot = dc + (pos - dc).normalized() * 1.25
                    b.tube((pos.x, WALK - 0.06, pos.z), (foot.x, TOP + 0.24, foot.z), 0.035, "graphite", 8, lv=1)
                    b.box((foot.x, TOP + 0.25, foot.z), (0.12, 0.04, 0.12), "graphite_dark", bevel=0, lv=0)
    # rails along the arms (open at the +x end, where the ladder arrives)
    for along_x in (True, False):
        for s in (-1, 1):
            for e in (-1, 1):
                a, c = s * (HUB_R + 0.1), s * 3.45
                if along_x and s > 0 and e == 0:
                    continue
                pts = [(a, e * w), (c, e * w)] if along_x else [(e * w, a), (e * w, c)]
                S.rail(b, pts, WALK, height=0.82, colour="safety", posts=1.0)
            if not (along_x and s > 0):
                ends = [(s * 3.45, -w), (s * 3.45, w)] if along_x else [(-w, s * 3.45), (w, s * 3.45)]
                S.rail(b, ends, WALK, height=0.82, colour="safety", posts=1.0)


def roof_gear(r, verteiler, trommeln):
    b = Pen(trommeln)
    # beacon on the front right drum cap, vent fans on the back caps, antenna mast on the front left
    x, z = DC + 0.75, DC + 0.4
    yb = 6.16
    b.lathe((x, yb, z), Y, [(0.13, 0), (0.13, 0.03), (0.1, 0.05), (0.08, 0.1), (0.1, 0.12)], "safety", 16, lv=1)
    part = r.moving("Warnleuchte", (x, yb + 0.12, z), trommeln, "Spin", Y, 220, "working", "warning beacon reflector turns while the store works")
    q = Pen(part)
    q.lathe((x, yb + 0.12, z), Y, [(0.085, 0), (0.09, 0.12), (0.05, 0.16), (0, 0.17)], "glow_amber", 14, lv=1)
    arcp = [(0.07 * math.cos(math.radians(a)), 0.07 * math.sin(math.radians(a))) for a in range(-70, 71, 20)]
    arcp += [(0.056 * math.cos(math.radians(a)), 0.056 * math.sin(math.radians(a))) for a in range(70, -71, -20)]
    Pen(part, Matrix.Translation((x, yb + 0.14, z)) @ PLAN).plate(arcp, 0.0, 0.1, "chrome", 0, lv=1)
    for i, sx in enumerate((-1, 1)):
        x, z = sx * (DC + 0.55), -DC - 0.55
        y = 6.22
        b.lathe((x, y - 0.06, z), Y, [(0.2, 0), (0.2, 0.18), (0.185, 0.2), (0.17, 0.2), (0.17, 0.06), (0, 0.06)], "graphite", 20, lv=1)
        b.ring((x, y + 0.02, z), Y, 0.198, 0.212, 0, 0.04, "safety", 20, 0, lv=0)
        fan = r.moving(f"Luefter{i}", (x, y + 0.08, z), trommeln, "Spin", Y, 280 * sx, "power", "vent fan on a drum cap")
        Pen(fan).fan((x, y + 0.08, z), Y, 0.15, 5, color="graphite_dark", tip="safety", depth=0.03, lv=1)
        for k in range(4):
            b.box((x, y + 0.13, z - 0.105 + k * 0.07), (0.3, 0.012, 0.016), "chrome", bevel=0, lv=0)
    L.mast(trommeln, (-DC - 0.6, 6.17, DC + 0.6), 7.05, 0.05)
    b.lathe((-DC - 0.6, 7.05, DC + 0.6), Y, [(0, 0), (0.08, 0), (0.06, 0.08), (0, 0.12)], "glow_violet", 10, lv=0)
    for y in (6.55, 6.85):
        b.tube((-DC - 0.6 - 0.22, y, DC + 0.6), (-DC - 0.6 + 0.22, y, DC + 0.6), 0.015, "chrome", 6, chamfer=0, lv=0)


# ------------------------------------------------------------------ outlets, ladder, front
def outlets(r, sockel):
    for i, (sx, z, colour, port) in enumerate(OUTLETS):
        S.outlet(r, sockel, i, (sx * OUT_FACE, 1.0, z), (sx, 0, 0), colour, port, wide=0.78, high=0.8, depth=0.26)
        b = Pen(sockel)
        b.tube((sx * 3.78, GROUND, z), (sx * 3.78, 0.58, z), 0.05, "graphite", 10, lv=1)


def ladder(r, sockel):
    b = Pen(sockel)
    x, z = LADDER
    S.ladder(b, x, z, 0.16, GROUND, WALK + 0.9, cage_from=PT + 1.0, colour="safety", d=(1, 0, 0), wall_from=99.0, cage_r=0.24)
    for s in (-1, 1):
        b.tube((x, 0.6, s * 0.22), (PX, 0.6, s * 0.22), 0.018, "graphite", 6, chamfer=0, lv=0)
        # braces from the free standing upper part to the two right drums
        for y in (2.6, 4.2, 5.6):
            b.tube((x, y, s * 0.22), (3.3, y, s * 0.99), 0.022, "graphite", 6, chamfer=0, lv=0)
            b.box((3.3, y, s * 0.99), (0.08, 0.1, 0.08), "graphite_dark", bevel=0, lv=0)
    # hand bars over the catwalk end
    for s in (-1, 1):
        b.hose([(x, WALK + 0.9, s * 0.22), (x - 0.12, WALK + 1.0, s * 0.22), (3.45, WALK + 0.9, s * 0.22), (3.45, WALK, s * 0.22)], 0.026, "safety", 0.08, 8, lv=1)
    # landing on the plinth: a grab bar
    for s in (-1, 1):
        b.tube((PX - 0.1, PT, s * 0.32), (PX - 0.1, PT + 0.9, s * 0.32), 0.022, "graphite", 6, chamfer=0, lv=0)


def front(r, sockel):
    nx, nz = NICHE
    L.console(r, sockel, 0.0, nz + 0.56, 1.1, 0.95, "the four drums turn as a hologram over the desk", "violet", (0.0, 1.05, PZ + 0.1), holo="glow_violet")
    b = Pen(sockel)
    f = side_pen(sockel, (0, 1))
    # dial and level marks on the wing beside the niche
    f.plate(cut_rect(1.3, 2.3, 0.45, 1.25, 0.08), 0.0, 0.05, "hull", 0.01, lv=1)
    L.gauge(r, sockel, (1.8, 0.88, PZ + 0.07), 0.24, "Zeiger", "fill", -240, "fill dial needle of the whole store: empty = up left, full = right", axis=Z)
    L.marks(r, sockel, (-2.25, 1.0, PZ + 0.025), LEVELS)
    f.span((-2.6, -1.3), (0.62, 0.7), (0.0, 0.03), "safety", 0.0, lv=0)
    L.lamp(r, sockel, LAMP, post_from=PT)
    f.hazard((-2.0, 0.33, 0.02), (1.6, 0.12, 0.02), 7, lv=0)


# ------------------------------------------------------------------ build
def build(r):
    s = plinth(r)
    t = drums(r, s)
    v = distributor(r, s)
    roof_gear(r, v, t)
    outlets(r, s)
    ladder(r, s)
    front(r, s)
    colliders(r)


def colliders(r):
    nx, nz = NICHE
    r.collider("Boden", (0, GROUND / 2, 0), (7.9, GROUND, 7.9))
    r.collider("Sockel", (0, PT / 2, (nz - PZ) / 2), (2 * PX, PT, nz + PZ))
    for s in (-1, 1):
        r.collider(f"Fluegel{'LR'[s > 0]}", (s * (PX + nx) / 2, PT / 2, (nz + PZ) / 2), (PX - nx, PT, PZ - nz))
    for sx in (-1, 1):
        for sz in (-1, 1):
            r.collider(f"Trommel{'LR'[sx > 0]}{'HV'[sz > 0]}", (sx * DC, (PT + CAP) / 2, sz * DC), (3.3, CAP - PT, 3.3))
    r.collider("Steg", (0, WALK + 0.2, 0), (7.0, 0.5, 0.8))
    r.collider("Steg2", (0, WALK + 0.2, 0), (0.8, 0.5, 7.0))
    r.collider("Verteiler", (0, WALK + 0.5, 0), (1.5, 1.0, 1.5))
    r.collider("Saeule", (0, (PT + WALK) / 2, 0), (1.1, WALK - PT, 1.1))
    r.collider("Gelaender", (0, PT + 0.45, (nz + PZ) / 2), (2 * nx + 0.1, 0.9, PZ - nz + 0.1))
    for i, (sx, z, _, _) in enumerate(OUTLETS):
        r.collider(f"Auslass{'ABCD'[i]}", (sx * 3.78, 1.1, z), (0.5, 1.8, 0.86))
    r.collider("Pult", (0.0, 0.72, nz + 0.33), (1.22, 0.96, 0.56))
    r.collider("Lampe", (LAMP[0], 1.85, LAMP[2]), (0.34, 0.9, 0.34))
    r.collider("Leiter", (LADDER[0] - 0.02, (GROUND + WALK + 0.9) / 2, 0), (0.46, WALK + 0.9 - GROUND, 0.62))
    for sx, sz in ((1, -1), (-1, -1), (1, 1)):
        r.collider(f"Poller{sx}{sz}", (sx * 3.72, GROUND + 0.13, sz * 3.72), (0.26, 0.26, 0.26))
