"""g08 Schwimmpumpe (Building_FloatPump): pump raft on two pontoons, 6 x 6 m grid cell, rebuilt on the building kit.

Unity space, metres, +z = operating side, -z = rear. The model floats: PumpRules.FloatDraft puts the water line 0.35 m above
the model foot (y = 0, the pontoon keels), and the game lifts the whole model with the water level. Drop-in replacement of
Tools/Blender/pumpen/p02_schwimmpumpe.py: same footprint, origin, height limit, anchors (Bedienpult, Port_Out, Saugpunkt,
Emitter) and every part PumpRig or BuildingRegistry uses (the part "Emitter" carries an anchor of the same name, which
Blender exports as "Emitter.001", exactly as the old model did).

Layout: two yellow pontoons with thruster pods at the stern, deck between them. Vertical turbine column in the middle
(the suction pipe drops through the deck to a rotating strainer basket under water, the turbine rotor spins on top inside
a shroud with louvre blades), open triplex crank engine with flywheel on the left, lying tank with sight glass and outlet
valve on the right, discharge nozzle on the right side, hose reel at the rear, four fold-down stilts at the deck corners,
beam emitter mast at the front left, beacon with radar at the rear right, console and gauge board in front.

Moving parts: PumpRig drives Schwungrad0, Kolben0..2, Pleuel0..2, Turbine0, Regler, Reglerarm0/1, Ventilrad0, Zeiger0..2,
Fuellstand, Schlauchtrommel, Warnleuchte and Stelze0..3; everything declared with r.moving(...) is in the motion table.
"""
import math

from mathutils import Matrix, Vector

import g_hilfe_pumpe as H
from g_hilfe_pumpe import G, K, Pen, X, Y, Z, beam, pipe

NAME = "Building_FloatPump"
DESCRIPTION = ("Schwimmpumpe 6 x 6 m: Pumpfloss auf zwei Pontons mit Strahlrudern, Turbinensaeule mit drehendem Saugkorb unter "
               "Wasser und Laeufer unter einer Lamellenhaube, offene Dreizylinder-Maschine mit Schwungrad und Fliehkraftregler, "
               "liegender Tank mit Schauglas und Auslassventil, Schlauchtrommel mit Fuehrung, vier klappbare Stelzen, "
               "Strahl-Emitter mit Ringen, Warnleuchte mit Radar, Pult und Anzeigetafel.")
SIZE = 6.0
FOOTPRINT = (6.0, 6.0)
HEIGHT = 3.8
LEVELS = 2
PARTS = ("Turbine0", "Kolben0", "Kolben1", "Kolben2", "Schlauchtrommel", "Warnleuchte", "Stelze0", "Stelze1", "Stelze2", "Stelze3",
         "Zeiger0", "Ventilrad0", "Fuellstand", "Emitter")
ANCHORS = ("Saugpunkt",)
RIG = {"crank": 0.14, "rod": 0.6}
AO_REACH = 0.35

DECK = 1.33                       # deck top
WATER = 0.35                      # PumpRules.FloatDraft
PONT_X, PONT_R = 2.15, 0.6        # pontoon axis x (both sides) and radius, axis height = radius
SH = (1.77, 0.95)                 # crankshaft y, z (even pistons rest at y 2.51 like the old model)
XS = (-2.0, -1.5, -1.0)           # cylinders
FLY = (-0.45, 0.4, 0.15)          # flywheel x, radius, width
TURB = (0.0, -0.45)               # turbine column x, z
TANK = (1.55, 2.08, -1.85, 0.55)  # lying tank: axis x, y, cylinder z0, z1
TANK_R = 0.7
REEL = (-0.15, 2.0, -2.0)         # hose reel pivot (axis x)
MANI = (3.08, 1.4)                # discharge manifold y, z
SUCK = (2.9, 0.53)                # suction header y, z

CLEAR = (
    ("operator in front of the console", (-0.5, 1.45, 2.2), (0.5, 3.0, 2.45), ()),
)
UNCOVERED_OK = ("Stelze0", "Stelze1", "Stelze2", "Stelze3")

VIEWS = (
    ("vorne", (8.6, 5.0, 10.4), (0.0, 1.7, 0.0), 34, (0.0, DECK, 2.38, 180)),
    ("hinten", (-8.4, 5.2, -10.2), (0.0, 1.6, -0.2), 34, (-1.2, DECK, -1.75, 210)),
    ("links", (-11.0, 3.2, 2.0), (0.0, 1.7, 0.0), 32, (0.0, DECK, 2.38, 180)),
    ("oben", (4.0, 13.0, 7.0), (0.0, 1.2, 0.0), 38, (0.0, DECK, 2.38, 180)),
    ("nah_maschine", (1.0, 3.6, 3.6), (-1.3, 2.5, 0.7), 46, None),
    ("nah_rechts", (5.0, 2.6, 3.2), (1.6, 1.9, 0.2), 44, None),
    ("nah_hinten", (-2.6, 2.9, -5.0), (0.0, 1.7, -1.8), 44, None),
)
WORK_VIEWS = (
    ("vorne", (8.6, 5.0, 10.4), (0.0, 1.7, 0.0), 34, (0.0, DECK, 2.38, 180)),
    ("hinten", (-8.4, 5.2, -10.2), (0.0, 1.6, -0.2), 34, None),
    ("nah_maschine", (1.0, 3.6, 3.6), (-1.3, 2.5, 0.7), 46, None),
)
WORK = {"power": 1, "working": 1, "swing": 0.7, "fill": 0.6, "door": 1}
WORK_SECONDS = 0.6

H.register(NAME, RIG, water=[(-40.0, 40.0, -40.0, 40.0, WATER)],
           pose=lambda r: H.rig_pose(r, RIG, crank=70.0, fill=0.6, legs=1.0))


# ------------------------------------------------------------------ hull: pontoons, deck, cross beams, thrusters
def hull(r, b):
    pen = Pen(b)
    L0, L = -2.7, 5.4
    prof = [(0, 0), (0.22, 0.04), (0.42, 0.13), (0.55, 0.28), (0.6, 0.45), (0.6, L - 0.45), (0.55, L - 0.28), (0.42, L - 0.13),
            (0.22, L - 0.04), (0, L)]
    for s in (-1, 1):
        x = s * PONT_X
        pen.lathe((x, PONT_R, L0), Z, prof, "pontoon", 32, lv=2)
        for z in (-1.9, -0.6, 0.6, 1.9):
            pen.ring((x, PONT_R, z), Z, PONT_R - 0.01, PONT_R + 0.025, -0.05, 0.05, "pontoon_dark", 32, lv=1)
        # bow and stern caps, fenders, drain plugs
        for z, d in ((L0 + 0.45, -1), (L0 + L - 0.45, 1)):
            pen.ring((x, PONT_R, z), Z, PONT_R - 0.01, PONT_R + 0.02, -0.03, 0.03, "graphite", 32, lv=1)
        for z in (-1.25, 0.0, 1.25):
            pen.box((x + s * 0.6, 0.95, z), (0.08, 0.16, 0.5), "graphite_dark", bevel=0.03, lv=1)
            pen.screws((x + s * 0.64, 0.95, z), (s, 0, 0), 0.1, 4, 0.014, phase=0.78)
        # saddles under the deck
        for z in (-1.9, -0.6, 0.6, 1.9):
            pen.box((x, 1.12, z), (0.9, 0.16, 0.22), "graphite", bevel=0.02, lv=1)
    # deck slab with cut corners, deck tiles, edge stripes
    plan = H.plan_pen(b)
    hw, hd, cut = 2.6, 2.45, 0.32
    plan.plate(G.cut_rect(-hw, hw, -hd, hd, cut), 1.05, DECK - 0.03, "graphite", 0.03, lv=2)
    nx, nz, gap = 6, 6, 0.025
    tw, td = (2 * hw - 0.2) / nx, (2 * hd - 0.2) / nz
    for i in range(nx):
        for k in range(nz):
            u0, v0 = -hw + 0.1 + i * tw + gap, -hd + 0.1 + k * td + gap
            corners = ("a" if i == 0 and k == 0 else "") + ("b" if i == nx - 1 and k == 0 else "") + \
                      ("c" if i == nx - 1 and k == nz - 1 else "") + ("d" if i == 0 and k == nz - 1 else "")
            plan.plate(G.cut_rect(u0, u0 + tw - 2 * gap, v0, v0 + td - 2 * gap, cut * 0.5, corners), DECK - 0.03, DECK, "deck", 0.0,
                       lv=1 if (i + k) % 2 == 0 else 0)
    if plan.lod == 2:
        plan.plate(G.cut_rect(-hw + 0.1, hw - 0.1, -hd + 0.1, hd - 0.1, cut * 0.6), DECK - 0.03, DECK, "deck", 0.0, lv=2)
    pen.hazard((0, 1.17, hd + 0.004), (2 * hw - 2 * cut - 0.1, 0.16, 0.012), 14, lv=1)
    pen.hazard((0, 1.17, -hd - 0.004), (2 * hw - 2 * cut - 0.1, 0.16, 0.012), 14, rot=(0, 180, 0), lv=1)
    for k in range(6):
        u = -1.9 + k * 0.76
        for s in (-1, 1):
            pen.box((s * (hw + 0.004), 1.17, u), (0.012, 0.05, 0.2), "glow_cyan", bevel=0.0, lv=0)
    # cross beams under the deck between the pontoons
    for z in (-2.1, -0.95, 0.95, 2.1):
        pen.box((0, 0.97, z), (2 * (PONT_X - 0.35), 0.16, 0.14), "graphite", bevel=0.02, lv=1)
    for s in (-1, 1):
        beam(pen, (s * (PONT_X - 0.45), 0.86, -2.1), (s * 0.3, 1.04, -0.95), 0.06, 0.06, "graphite_dark", lv=1)
        beam(pen, (s * (PONT_X - 0.45), 0.86, 2.1), (s * 0.3, 1.04, 0.95), 0.06, 0.06, "graphite_dark", lv=1)
    # mooring bollards
    for sx in (-1, 1):
        for sz in (-1, 1):
            x, z = sx * 2.3, sz * 2.12
            pen.box((x, DECK + 0.02, z), (0.24, 0.04, 0.2), "graphite_dark", bevel=0.0, lv=1)
            pen.lathe((x, DECK, z), Y, [(0.07, 0), (0.06, 0.2), (0.1, 0.23), (0.1, 0.27), (0.0, 0.28)], "hazard", 12, lv=1)
    # thruster pods behind both pontoons (Propeller0/1 spin about z)
    for i, s in enumerate((-1, 1)):
        x = s * PONT_X
        c = Vector((x, PONT_R, -2.86))
        pen.ring(tuple(c), Z, 0.24, 0.29, -0.09, 0.09, "graphite", 28, lv=2)
        pen.ring(tuple(c), Z, 0.28, 0.3, -0.03, 0.03, "pontoon_dark", 28, lv=1)
        for k in range(4):
            a = math.radians(45 + k * 90)
            pen.tube((x + math.cos(a) * 0.05, PONT_R + math.sin(a) * 0.05, -2.82), (x + math.cos(a) * 0.25, PONT_R + math.sin(a) * 0.25, -2.82),
                     0.014, "graphite", 5, lv=0)
        pen.tube((x, PONT_R, -2.62), (x, PONT_R, -2.8), 0.05, "graphite", 12, lv=1)
        pen.lathe((x, PONT_R, -2.8), Z, [(0.07, 0), (0.07, -0.03), (0.0, -0.03)], "graphite", 12, lv=1)
        p = r.moving(f"Propeller{i}", tuple(c), b, "Spin", Z, 540 * s, "working", "thruster propeller keeps the raft on station")
        Pen(p).fan(tuple(c + Vector((0, 0, -0.03))), (0, 0, -1), 0.22, 4, "graphite", "safety", 0.06, lv=1)


# ------------------------------------------------------------------ turbine column (centre)
def turbine(r, b):
    tx, tz = TURB
    pen = Pen(b)
    # suction pipe through the deck down to the strainer basket
    pen.tube((tx, 0.45, tz), (tx, 1.06, tz), 0.13, "aqua", 18, lv=2)
    H.collar(pen, (tx, 0.95, tz), Y, 0.13, 0.06, "safety", lv=1)
    H.collar(pen, (tx, 0.62, tz), Y, 0.13, 0.05, "graphite", lv=1)
    pen.lathe((tx, 0.42, tz), Y, [(0.0, 0), (0.2, 0), (0.2, 0.04), (0.13, 0.06), (0, 0.06)], "graphite", 18, lv=1)
    basket = r.moving("Saugkorb", (tx, 0.25, tz), b, "Spin", Y, 120, "working", "strainer basket under the raft turns while it sucks")
    q = Pen(basket)
    q.ring((tx, 0.36, tz), Y, 0.15, 0.22, 0, 0.05, "safety", 18, lv=2)
    q.lathe((tx, 0.06, tz), Y, [(0.0, 0), (0.17, 0), (0.2, 0.02), (0.2, 0.05), (0, 0.05)], "safety", 18, lv=2)
    if q.lod < 2:
        for k in range(12):
            a = math.radians(k * 30)
            q.tube((tx + math.cos(a) * 0.19, 0.1, tz + math.sin(a) * 0.19), (tx + math.cos(a) * 0.19, 0.37, tz + math.sin(a) * 0.19), 0.013, "chrome", 5, lv=1)
    q.ring((tx, 0.2, tz), Y, 0.18, 0.205, 0, 0.03, "glow_water", 18, lv=1)
    r.anchor("Saugpunkt", (tx, 0.1, tz), b)
    # base drum (volute) on the deck
    pen.lathe((tx, DECK, tz), Y, [(0.64, 0), (0.64, 0.08), (0.56, 0.12), (0.55, 0.12), (0.55, 1.0), (0.6, 1.04), (0.6, 1.1), (0.0, 1.1)],
              "aqua", 36, lv=2)
    pen.screws((tx, DECK + 0.08, tz), Y, 0.6, 12, 0.016)
    for y in (DECK + 0.2, DECK + 0.95):
        pen.ring((tx, y, tz), Y, 0.54, 0.74, 0, 0.04, "graphite", 36, lv=2)
    # louvre blades between the two rings (Lamelle0..5 turn about their own vertical axis)
    for k in range(6):
        a = math.radians(k * 60 + 30)
        c = Vector((tx + math.cos(a) * 0.69, DECK + 0.6, tz + math.sin(a) * 0.69))
        inner = Vector((tx + math.cos(a) * 0.553, DECK + 0.6, tz + math.sin(a) * 0.553))
        pen.box(tuple(inner), (0.012, 0.66, 0.2), "graphite_dark", rot=(0, -math.degrees(a), 0), bevel=0.0, lv=0)
        part = r.moving(f"Lamelle{k}", tuple(c), b, "Turn", Y, 55, "working", "louvre blade of the turbine column opens while it pumps")
        lq = Pen(part)
        lq.box(tuple(c), (0.022, 0.66, 0.24), "hull" if k % 2 == 0 else "pontoon", rot=(0, -math.degrees(a) + 90, 0), bevel=0.008, lv=1)
        lq.tube(tuple(c - Vector((0, 0.36, 0))), tuple(c + Vector((0, 0.36, 0))), 0.014, "chrome", 6, lv=0)
    # outlet into the tank (right) and drain cock
    pipe(pen, [(tx + 0.5, 1.75, tz), (0.95, 1.75, tz)], 0.09, "aqua", flanges=True)
    # shroud on top and turbine rotor (PumpRig: Turbine0 spins about y)
    top = DECK + 1.1
    pen.ring((tx, top, tz), Y, 0.3, 0.62, 0, 0.06, "graphite", 36, lv=2)
    pen.ring((tx, top + 0.06, tz), Y, 0.64, 0.74, 0, 0.34, "safety", 40, lv=2)
    pen.ring((tx, top + 0.38, tz), Y, 0.66, 0.77, 0, 0.05, "graphite", 40, lv=1)
    pen.ring((tx, top + 0.2, tz), Y, 0.735, 0.75, 0, 0.06, "glow_water", 40, lv=1)
    for k in range(8):
        a = math.radians(k * 45 + 22.5)
        pen.box((tx + math.cos(a) * 0.765, top + 0.2, tz + math.sin(a) * 0.765), (0.04, 0.3, 0.08), "graphite", rot=(0, -k * 45 - 22.5, 0),
                bevel=0.0, lv=0)
    pen.tube((tx, top + 0.04, tz), (tx, top + 0.06, tz), 0.12, "chrome", 14, lv=1)
    tur = r.part("Turbine0", pivot=(tx, top + 0.18, tz), parent=b)
    q = Pen(tur)
    q.fan((tx, top + 0.18, tz), Y, 0.6, 9, "hull", "aqua", 0.16, lv=2)
    q.ring((tx, top + 0.11, tz), Y, 0.58, 0.62, 0, 0.12, "hull_shade", 36, lv=1)
    q.lathe((tx, top + 0.26, tz), Y, [(0.15, 0), (0.15, 0.08), (0.11, 0.2), (0.05, 0.28), (0, 0.3)], "hull", 18, lv=2)
    for k in range(3):
        a = k * 120
        m = Matrix.Translation((tx, top + 0.42, tz)) @ Matrix.Rotation(math.radians(-a), 4, 'Y')
        q.put(K.geo_box(), m @ Matrix.Translation((0.07, 0, 0)) @ Matrix.Rotation(math.radians(-38), 4, 'Z') @
              Matrix.Diagonal((0.012, 0.13, 0.05, 1)), "glow_water", 0.0, lv=0)
    q.lathe((tx, top + 0.56, tz), Y, [(0.0, 0), (0.035, 0.0), (0.0, 0.05)], "glow_water", 10, lv=1)


# ------------------------------------------------------------------ triplex engine (left front)
def engine(r, b):
    sy, sz = SH
    pen = Pen(b)
    H.crank_engine(r, b, SH, XS, RIG["crank"], RIG["rod"], FLY, bore=0.15, cyl_color="aqua", ends=(-2.38, -0.62), floor=DECK)
    fx, fr, fw = FLY
    # flywheel guard arc and outer bearing post
    for k in range(9):
        a0, a1 = math.radians(18 + k * 16), math.radians(34 + k * 16)
        p0 = (fx, sy + (fr + 0.08) * math.sin(a0), sz + (fr + 0.08) * math.cos(a0))
        p1 = (fx, sy + (fr + 0.08) * math.sin(a1), sz + (fr + 0.08) * math.cos(a1))
        beam(pen, p0, p1, fw + 0.1, 0.03, "hazard" if k % 2 == 0 else "graphite_dark", lv=1 if k % 2 == 0 else 0)
    for s in (-1, 1):
        a = math.radians(90 - s * 72)
        top = (fx, sy + (fr + 0.08) * math.sin(a), sz + (fr + 0.08) * math.cos(a))
        pen.tube((fx, DECK, top[2]), top, 0.03, "graphite", 8, lv=1)
        pen.box((fx, DECK + 0.02, top[2]), (0.14, 0.04, 0.14), "graphite_dark", bevel=0.0, lv=0)
    # discharge manifold in front of the cylinders, air dome, flow window, down into the tank
    my, mz = MANI
    for x in XS:
        pipe(pen, [(x, my, sz + 0.14), (x, my, mz)], 0.06, "aqua", flanges=False, lv=1)
        H.flange(pen, (x, my, sz + 0.16), Z, 0.06)
    pipe(pen, [(-2.15, my, mz), (0.68, my, mz), (0.68, my, 0.1), (0.68, 2.4, 0.1), (0.95, 2.4, 0.1)], 0.075, "aqua", bend=0.2,
         flanges=False)
    pen.lathe((-2.15, my, mz), X, [(0, 0), (0.09, 0), (0.09, -0.05), (0.06, -0.08), (0, -0.08)], "graphite", 14, lv=1)
    pen.tube((-0.8, my + 0.06, mz), (-0.8, my + 0.14, mz), 0.055, "graphite", 12, lv=1)
    pen.lathe((-0.8, my + 0.14, mz), Y, [(0, 0), (0.13, 0.02), (0.15, 0.1), (0.14, 0.2), (0.09, 0.26), (0, 0.28)], "brass", 18, lv=2)
    pen.ring((-0.8, my + 0.23, mz), Y, 0.145, 0.162, 0, 0.035, "graphite", 18, lv=0)
    H.flow_window(r, "Durchflussrad", b, (-0.3, my, mz), Z, 0.09, proud=0.1)
    # governor on the manifold (PumpRig: Regler + Reglerarm0/1)
    pen.box((0.25, my + 0.09, mz), (0.15, 0.04, 0.15), "graphite", bevel=0.01, lv=1)
    H.governor(r, b, (0.25, my + 0.1, mz), height=0.4, arm=0.2)
    # suction header behind the cylinders, down to the turbine column
    hy, hz = SUCK
    for x in XS:
        pipe(pen, [(x, hy, hz), (x, hy, sz - 0.15)], 0.055, "tank_shade", flanges=False, lv=1)
        H.flange(pen, (x, hy, sz - 0.16), (0, 0, -1), 0.055)
    pipe(pen, [(-2.15, hy, hz), (-0.2, hy, hz), (-0.2, 1.45, hz), (-0.2, 1.45, -0.05)], 0.065, "tank_shade", bend=0.16, flanges=False)
    pen.lathe((-2.15, hy, hz), X, [(0, 0), (0.08, 0), (0.08, -0.05), (0, -0.06)], "graphite", 12, lv=1)
    H.flange(pen, (-0.2, 1.45, 0.02), (0, 0, -1), 0.065)
    # oil cups on the bearings
    for x in (-2.28, -1.75, -1.25, -0.72):
        pen.lathe((x, sy + 0.115, sz), Y, [(0.012, 0), (0.035, 0.03), (0.045, 0.09), (0.0, 0.1)], "brass", 10, lv=0)


# ------------------------------------------------------------------ lying tank with sight glass and outlet (right)
def tank(r, b):
    tx, ty, z0, z1 = TANK
    R = TANK_R
    pen = Pen(b)
    head = 0.22
    prof = [(0, 0), (0.35, 0.03), (0.58, 0.1), (0.68, 0.18), (R, head)] + [(R, head + z1 - z0)] + \
           [(0.68, 2 * head + z1 - z0 - 0.18), (0.58, 2 * head + z1 - z0 - 0.1), (0.35, 2 * head + z1 - z0 - 0.03), (0, 2 * head + z1 - z0)]
    pen.lathe((tx, ty, z0 - head), Z, prof, "tank", 48, lv=2)
    for z, col in ((z0 + 0.25, "aqua"), (z0 + 1.2, "aqua"), (z1 - 0.25, "aqua")):
        pen.ring((tx, ty, z), Z, R - 0.01, R + 0.03, -0.04, 0.04, col, 48, lv=1)
    pen.ring((tx, ty, (z0 + z1) / 2 + 0.35), Z, R - 0.01, R + 0.012, -0.3, 0.3, "petrol", 48, lv=2)
    # saddles
    for z in (z0 + 0.45, z1 - 0.45):
        pen.box((tx, DECK + 0.1, z), (1.1, 0.2, 0.22), "graphite", bevel=0.02, lv=2)
        pen.box((tx, DECK + 0.2, z), (0.9, 0.12, 0.18), "graphite_dark", bevel=0.0, lv=1)
        for s in (-1, 1):
            pen.box((tx + s * 0.52, DECK + 0.02, z), (0.12, 0.04, 0.3), "graphite_dark", bevel=0.0, lv=0)
    # manhole and vent on top, emblem on the side
    m = Vector((tx, ty + R - 0.02, z0 + 0.7))
    pen.lathe(tuple(m), Y, [(0.17, 0), (0.17, 0.08), (0.19, 0.08), (0.19, 0.12), (0, 0.13)], "aqua_dark", 18, lv=1)
    pen.screws(tuple(m + Vector((0, 0.125, 0))), Y, 0.16, 8, 0.012)
    pen.tube((tx, ty + R - 0.02, z1 - 0.5), (tx, ty + R + 0.14, z1 - 0.5), 0.04, "graphite", 10, lv=1)
    pen.lathe((tx, ty + R + 0.14, z1 - 0.5), Y, [(0.08, 0), (0.08, 0.03), (0.0, 0.08)], "safety", 12, lv=1)
    e = H.Pen(b, H.bone_frame((tx + R + 0.012, ty, (z0 + z1) / 2 + 0.35), Z, Y, X))
    e.lathe((0, 0, 0), Z, [(0.0, 0.0), (0.2, 0.0), (0.2, 0.014), (0.0, 0.016)], "hull", 24, lv=1)
    e.ring((0, 0, 0), Z, 0.17, 0.2, 0.0, 0.022, "safety", 24, lv=1)
    drop = [(0.11 * math.sin(math.radians(t)), -0.03 - 0.11 * math.cos(math.radians(t))) for t in range(-110, 111, 20)] + [(0.0, 0.15)]
    e.plate(drop, 0.012, 0.024, "glow_water", 0.0, lv=1)
    # sight glass in front of the head (PumpRig: Fuellstand) with its two stubs
    gx, gz = 1.12, 0.97
    H.sight_glass(r, b, (gx, 1.55, gz), 0.95, 0.05)
    for y in (1.6, 2.45):
        pen.tube((gx, y, gz - 0.12), (gx, y, 0.6), 0.03, "chrome", 8, lv=1)
    # float marker beside the glass (Pegelschwimmer rides with the fill)
    for y in (1.52, 2.53):
        pen.box((gx + 0.13, y, gz - 0.06), (0.1, 0.04, 0.06), "graphite", bevel=0.0, lv=1)
    pen.tube((gx + 0.15, 1.52, gz - 0.04), (gx + 0.15, 2.53, gz - 0.04), 0.01, "chrome", 6, lv=1)
    fl = r.moving("Pegelschwimmer", (gx + 0.15, 1.62, gz - 0.04), b, "Slide", Y, 0.82, "fill", "float marker beside the sight glass rises with the fill")
    q = Pen(fl)
    q.box((gx + 0.15, 1.62, gz - 0.04), (0.05, 0.08, 0.05), "hazard", bevel=0.012, lv=1)
    q.lathe((gx + 0.15, 1.62, gz - 0.015), Z, [(0.0, 0), (0.022, 0.0), (0.022, 0.012), (0, 0.018)], "glow_amber", 8, lv=0)
    # outlet valve on the head (PumpRig: Ventilrad0) and the discharge line to the right side
    vx, vy = 1.85, 2.02
    pen.tube((vx, vy, 0.62), (vx, vy, 0.82), 0.075, "tank_shade", 14, lv=1)
    pen.box((vx, vy, 0.86), (0.2, 0.2, 0.1), "graphite", bevel=0.02, lv=2)
    pen.tube((vx, vy, 0.9), (vx, vy, 0.93), 0.03, "chrome", 8, lv=1)
    H.handwheel(r, "Ventilrad0", (vx, vy, 0.95), 0.15, b, Z, "red")
    pipe(pen, [(vx + 0.1, vy, 0.86), (2.45, vy, 0.86), (2.45, 1.8, 1.1), (2.45, 1.8, 1.55), (2.78, 1.8, 1.55)], 0.075, "aqua", bend=0.16,
         flanges=False)
    for y, z in ((1.33, 1.2), (1.33, 1.5)):
        pen.box((2.45, (DECK + 1.72) / 2, z), (0.06, 1.72 - DECK, 0.06), "graphite", bevel=0.0, lv=1)
    pen.lathe((2.78, 1.8, 1.55), X, [(0.1, 0), (0.1, 0.06), (0.12, 0.06), (0.12, 0.12), (0.08, 0.14), (0, 0.14)], "graphite", 18, lv=2)
    pen.ring((2.84, 1.8, 1.55), X, 0.1, 0.125, 0, 0.03, "glow_water", 18, lv=1)
    r.anchor("Port_Out", (3.3, 1.8, 1.55), b)


# ------------------------------------------------------------------ hose reel with level wind (rear)
def reel(r, b):
    cx, cy, cz = REEL
    pen = Pen(b)
    xl, xr = cx - 0.6, cx + 0.6
    for x in (xl, xr):
        for s in (-1, 1):
            beam(pen, (x, DECK, cz + s * 0.42), (x, cy, cz), 0.08, 0.09, "safety", lv=2)
        pen.box((x, DECK + 0.02, cz), (0.16, 0.04, 0.95), "graphite_dark", bevel=0.0, lv=1)
        pen.lathe((x, cy, cz), X, [(0.0, -0.06), (0.1, -0.06), (0.1, 0.06), (0.0, 0.06)], "graphite", 16, lv=1)
        pen.screws((x + (0.065 if x > cx else -0.065), cy, cz), (1 if x > cx else -1, 0, 0), 0.07, 5, 0.012)
    # drive motor on the right stand
    pen.lathe((xr + 0.06, cy, cz), X, [(0.0, 0), (0.14, 0), (0.14, 0.24), (0.1, 0.27), (0, 0.27)], "petrol", 18, lv=2)
    for k in range(6):
        a = math.radians(k * 60)
        pen.box((xr + 0.2, cy + math.sin(a) * 0.14, cz + math.cos(a) * 0.14), (0.18, 0.02, 0.02), "petrol_dark", rot=(-k * 60, 0, 0), bevel=0, lv=0)
    pen.box((xr + 0.19, cy - 0.27, cz), (0.24, 0.12, 0.24), "graphite", bevel=0.01, lv=1)
    # the drum (PumpRig: Schlauchtrommel turns about x)
    p = r.part("Schlauchtrommel", pivot=REEL, parent=b)
    q = Pen(p)
    q.tube((xl + 0.06, cy, cz), (xr - 0.06, cy, cz), 0.045, "chrome", 12, lv=1)
    for x in (xl + 0.1, xr - 0.1):
        q.ring((x, cy, cz), X, 0.05, 0.52, -0.025, 0.025, "aqua", 36, lv=2)
        q.ring((x, cy, cz), X, 0.48, 0.53, -0.035, 0.035, "safety", 36, lv=1)
        for k in range(6):
            a = math.radians(k * 60 + 15)
            q.box((x + (0.03 if x > cx else -0.03), cy + math.sin(a) * 0.3, cz + math.cos(a) * 0.3), (0.02, 0.4, 0.05), "graphite",
                  rot=(-(k * 60 + 15) + 90, 0, 0), bevel=0, lv=0)
    q.tube((xl + 0.125, cy, cz), (xr - 0.125, cy, cz), 0.27, "graphite", 24, lv=2)
    n = 9
    w = (xr - xl - 0.25) / n
    for k in range(n):
        x0 = xl + 0.125 + k * w
        q.ring((x0 + w / 2, cy, cz), X, 0.26, 0.37 + 0.02 * (k % 2), -w / 2 + 0.004, w / 2 - 0.004, "hose", 28, 0.02, lv=1 if k % 2 else 2)
    # the hose leaves the reel at the rear over a roller and drops into the water
    pen.hose([(cx, cy - 0.37, cz - 0.08), (cx, 1.5, cz - 0.4), (cx, 1.42, -2.56), (cx, 1.0, -2.72), (cx, 0.2, -2.74)], 0.06, "hose", 0.15, 12, lv=1)
    for s in (-1, 1):
        pen.box((cx + s * 0.16, 1.3, -2.47), (0.05, 0.12, 0.1), "graphite", bevel=0.0, lv=1)
    pen.tube((cx - 0.16, 1.36, -2.5), (cx + 0.16, 1.36, -2.5), 0.045, "safety", 12, lv=1)
    # level wind: carriage slides along the guide bar in front of the drum
    gz = cz + 0.58
    for s in (-1, 1):
        pen.tube((xl + 0.02, cy - 0.38 + s * 0.04, gz), (xr - 0.02, cy - 0.38 + s * 0.04, gz), 0.016, "chrome", 8, lv=1)
    for x in (xl, xr):
        pen.box((x, cy - 0.38, gz - 0.05), (0.06, 0.16, 0.14), "graphite", bevel=0.0, lv=1)
    lw = r.moving("Schlauchfuehrung", (cx, cy - 0.38, gz), b, "Slide", X, 0.28, "swing", "level wind carriage runs to and fro across the drum")
    lq = Pen(lw)
    lq.box((cx, cy - 0.38, gz), (0.16, 0.16, 0.08), "safety", bevel=0.02, lv=1)
    lq.box((cx, cy - 0.38, gz + 0.045), (0.1, 0.06, 0.012), "glow_amber", bevel=0.0, lv=0)


# ------------------------------------------------------------------ fold-down stilts (PumpRig: Stelze0..3 turn 180 about x)
def stilts(r, b):
    pen = Pen(b)
    for i, (x, z) in enumerate(((-1.15, 2.6), (1.15, 2.6), (-1.15, -2.6), (1.15, -2.6))):
        s = 1 if z > 0 else -1
        # hinge bracket on the deck edge
        pen.box((x, 1.2, z - s * 0.2), (0.34, 0.24, 0.2), "graphite", bevel=0.02, lv=2)
        for d in (-1, 1):
            pen.box((x + d * 0.14, 1.3, z), (0.04, 0.22, 0.2), "safety", bevel=0.01, lv=1)
        pen.tube((x - 0.17, 1.3, z), (x + 0.17, 1.3, z), 0.03, "chrome", 10, lv=1)
        leg = r.part(f"Stelze{i}", pivot=(x, 1.3, z), parent=b)
        q = Pen(leg)
        q.tube((x - 0.11, 1.3, z), (x + 0.11, 1.3, z), 0.085, "graphite", 16, lv=2)
        q.tube((x, 1.32, z), (x, 2.0, z), 0.075, "pontoon", 14, lv=2)
        q.tube((x, 2.0, z), (x, 2.42, z), 0.055, "chrome", 12, lv=2)
        q.ring((x, 1.98, z), Y, 0.05, 0.09, 0, 0.05, "graphite", 14, lv=1)
        for y in (1.55, 1.8):
            q.ring((x, y, z), Y, 0.07, 0.082, 0, 0.03, "pontoon_dark", 14, lv=0)
        q.lathe((x, 2.4, z), Y, [(0.05, 0), (0.12, 0.04), (0.2, 0.1), (0.2, 0.15), (0.0, 0.15)], "graphite_dark", 18, lv=2)
        q.ring((x, 2.5, z), Y, 0.16, 0.205, 0, 0.03, "hazard", 18, lv=1)


# ------------------------------------------------------------------ emitter mast (front left, part "Emitter")
def emitter(r, b):
    ex, ey, ez = -2.15, 3.05, 1.85
    pen = Pen(b)
    pen.box((ex, DECK + 0.03, ez), (0.36, 0.06, 0.36), "graphite", bevel=0.02, lv=2)
    pen.tube((ex, DECK, ez), (ex, ey - 0.16, ez), 0.07, "graphite", 14, lv=2)
    for y in (1.7, 2.3):
        H.collar(pen, (ex, y, ez), Y, 0.07, 0.06, "safety", lv=1)
    pen.lathe((ex, ey - 0.22, ez), Y, [(0.13, 0), (0.13, 0.04), (0.08, 0.08), (0, 0.08)], "graphite", 16, lv=1)
    em = r.part("Emitter", pivot=(ex, ey, ez), parent=b)
    q = Pen(em)
    q.lathe((ex, ey - 0.16, ez), Y, [(0.0, 0), (0.12, 0.0), (0.3, 0.12), (0.33, 0.18), (0.3, 0.2), (0.12, 0.1), (0.0, 0.1)], "hull", 28, lv=2)
    q.ring((ex, ey + 0.02, ez), Y, 0.29, 0.335, 0, 0.03, "safety", 28, lv=1)
    q.tube((ex, ey - 0.06, ez), (ex, ey + 0.16, ez), 0.05, "graphite", 12, lv=1)
    q.lathe((ex, ey + 0.16, ez), Y, [(0.0, -0.04), (0.08, -0.02), (0.1, 0.06), (0.07, 0.14), (0, 0.17)], "glow_water", 18, lv=2)
    q.tube((ex, ey + 0.31, ez), (ex, ey + 0.37, ez), 0.012, "chrome", 6, lv=0)
    r.anchor("Emitter", (ex, ey + 0.4, ez), em)
    # two rings that turn around the core
    g0 = r.moving("Emitterring0", (ex, ey + 0.24, ez), em, "Spin", Y, 90, "power", "outer emitter ring turns while the raft has power")
    q0 = Pen(g0)
    q0.ring((ex, ey + 0.23, ez), Y, 0.2, 0.225, 0, 0.025, "graphite", 28, lv=1)
    for k in range(3):
        a = math.radians(k * 120)
        q0.box((ex + math.cos(a) * 0.212, ey + 0.242, ez + math.sin(a) * 0.212), (0.04, 0.02, 0.04), "glow_amber", rot=(0, -k * 120, 0), bevel=0, lv=0)
    g1 = r.moving("Emitterring1", (ex, ey + 0.12, ez), em, "Spin", Y, -200, "working", "lower emitter ring turns the other way while it pumps")
    q1 = Pen(g1)
    q1.ring((ex, ey + 0.11, ez), Y, 0.25, 0.27, 0, 0.025, "aqua", 32, lv=1)
    for k in range(4):
        a = math.radians(k * 90 + 45)
        q1.box((ex + math.cos(a) * 0.26, ey + 0.135, ez + math.sin(a) * 0.26), (0.05, 0.02, 0.03), "glow_water", rot=(0, -k * 90 - 45, 0), bevel=0, lv=0)
    # anemometer on a side arm
    pen.tube((ex, 2.45, ez), (ex + 0.32, 2.45, ez + 0.25), 0.02, "graphite", 6, lv=1)
    pen.tube((ex + 0.32, 2.45, ez + 0.25), (ex + 0.32, 2.58, ez + 0.25), 0.02, "graphite", 6, lv=1)
    an = r.moving("Windmesser", (ex + 0.32, 2.58, ez + 0.25), b, "Spin", Y, 300, "always", "anemometer cups turn in the wind")
    aq = Pen(an)
    aq.tube((ex + 0.32, 2.586, ez + 0.25), (ex + 0.32, 2.66, ez + 0.25), 0.015, "chrome", 6, lv=0)
    for k in range(3):
        a = math.radians(k * 120)
        tip = (ex + 0.32 + math.cos(a) * 0.12, 2.64, ez + 0.25 + math.sin(a) * 0.12)
        aq.tube((ex + 0.32, 2.64, ez + 0.25), tip, 0.008, "chrome", 5, lv=0)
        aq.lathe(tip, (math.sin(a), 0, -math.cos(a)), [(0.0, -0.02), (0.035, -0.01), (0.035, 0.015), (0.0, 0.02)], "safety", 10, lv=0)


# ------------------------------------------------------------------ beacon mast with radar (rear right)
def beacon_mast(r, b):
    bx, by, bz = 2.25, 3.07, -2.05
    pen = Pen(b)
    pen.box((bx, DECK + 0.03, bz), (0.3, 0.06, 0.3), "graphite", bevel=0.02, lv=2)
    pen.tube((bx, DECK, bz), (bx, by - 0.12, bz), 0.05, "graphite", 12, lv=2)
    H.collar(pen, (bx, 2.2, bz), Y, 0.05, 0.06, "safety", lv=1)
    H.beacon(r, b, (bx, by, bz))
    pen.tube((bx, by + 0.28, bz), (bx, by + 0.36, bz), 0.025, "graphite", 8, lv=1)
    rad = r.moving("Radar", (bx, by + 0.36, bz), b, "Spin", Y, 70, "always", "radar bar on the beacon mast keeps turning")
    q = Pen(rad)
    q.tube((bx, by + 0.37, bz), (bx, by + 0.43, bz), 0.03, "graphite", 8, lv=1)
    q.box((bx, by + 0.45, bz), (0.5, 0.05, 0.07), "hull", bevel=0.02, lv=1)
    q.lathe((bx, by + 0.475, bz), Y, [(0.0, 0), (0.02, 0.0), (0.0, 0.03)], "glow_amber", 6, lv=0)
    q.box((bx, by + 0.45, bz + 0.037), (0.44, 0.03, 0.006), "graphite_dark", bevel=0.0, lv=0)


# ------------------------------------------------------------------ console, gauges, status lamp, hatch, railings
def front(r, b):
    pen = Pen(b)
    H.console(r, b, (0.0, 2.25, 2.0), base=DECK, width=0.9)
    H.level_marks(r, b, (-0.15, 1.75, 2.04), LEVELS)
    # gauge board between engine and tank (PumpRig: Zeiger0 pressure, Zeiger1 fill, Zeiger2 speed)
    gx, gy, gz = 0.3, 2.02, 0.6
    for s in (-1, 1):
        pen.box((gx + s * 0.36, (DECK + gy + 0.22) / 2, gz - 0.05), (0.07, gy + 0.22 - DECK, 0.07), "graphite", bevel=0.015, lv=2)
        pen.box((gx + s * 0.36, DECK + 0.03, gz - 0.05), (0.16, 0.06, 0.16), "graphite_dark", bevel=0.0, lv=0)
    pen.box((gx, gy, gz - 0.03), (0.84, 0.44, 0.05), "hull", bevel=0.02, lv=2)
    pen.box((gx, gy + 0.21, gz - 0.01), (0.84, 0.04, 0.08), "safety", bevel=0.01, lv=1)
    for i, dx in enumerate((-0.25, 0.0, 0.25)):
        c = (gx + dx, gy, gz + 0.05)
        H.dial(pen, c, 0.1)
        H.needle(r, f"Zeiger{i}", c, 0.1, b)
        pen.box((gx + dx, gy - 0.16, gz + 0.0), (0.14, 0.035, 0.01), ("aqua", "glow_water", "safety")[i], bevel=0, lv=0)
    # status lamp on its post
    H.status_lamp(r, b, (2.3, 3.45, 2.1), post_from=DECK)
    pen.box((2.3, DECK + 0.03, 2.1), (0.24, 0.06, 0.24), "graphite", bevel=0.01, lv=1)
    # maintenance hatch in the deck (opens when somebody comes close)
    hx0, hx1, hz0, hz1 = 0.75, 1.35, 1.55, 2.0
    pen.box(((hx0 + hx1) / 2, DECK + 0.01, (hz0 + hz1) / 2), (hx1 - hx0 + 0.08, 0.02, hz1 - hz0 + 0.08), "graphite_dark", bevel=0.0, lv=1)
    for x in (hx0 + 0.08, hx1 - 0.08):
        pen.box((x, DECK + 0.035, hz0 - 0.02), (0.08, 0.05, 0.05), "graphite", bevel=0.0, lv=0)
    hatch = r.moving("Wartungsluke", ((hx0 + hx1) / 2, DECK + 0.045, hz0), b, "Turn", X, -100, "door",
                     "maintenance hatch in the deck opens when somebody comes close")
    q = Pen(hatch)
    q.box(((hx0 + hx1) / 2, DECK + 0.045, (hz0 + hz1) / 2), (hx1 - hx0, 0.03, hz1 - hz0), "pontoon", bevel=0.01, lv=2)
    q.hazard(((hx0 + hx1) / 2, DECK + 0.062, (hz0 + hz1) / 2 + 0.05), (hx1 - hx0 - 0.1, 0.18, 0.008), 4, rot=(-90, 0, 0), lv=1)
    q.tube(((hx0 + hx1) / 2 - 0.12, DECK + 0.07, hz1 - 0.06), ((hx0 + hx1) / 2 + 0.12, DECK + 0.07, hz1 - 0.06), 0.012, "chrome", 6, lv=0)
    q.tube((hx0 + 0.04, DECK + 0.045, hz0), (hx1 - 0.04, DECK + 0.045, hz0), 0.018, "chrome", 8, lv=0)
    # railings: front (gap for the operator), rear right, both sides
    H.railing(pen, [(-2.42, DECK, 2.3), (-2.42, DECK, 2.38), (-0.6, DECK, 2.38)], 0.9, "safety", 0.7, lv=1)
    H.railing(pen, [(0.6, DECK, 2.38), (2.42, DECK, 2.38), (2.42, DECK, 1.85)], 0.9, "safety", 0.7, lv=1)
    H.railing(pen, [(0.65, DECK, -2.38), (1.95, DECK, -2.38)], 0.9, "safety", 0.7, lv=1)
    H.railing(pen, [(2.48, DECK, 0.6), (2.48, DECK, -1.6)], 0.9, "safety", 0.7, lv=1)
    H.railing(pen, [(-2.48, DECK, 0.3), (-2.48, DECK, -2.2)], 0.9, "safety", 0.7, lv=1)
    # lifebuoy on the rear rail
    c = Vector((1.3, DECK + 0.55, -2.44))
    pen.put(K.geo_lathe_z([(0.15 + 0.045 * math.cos(math.radians(a)), 0.045 * math.sin(math.radians(a))) for a in range(0, 361, 30)], 24),
            Matrix.Translation(c), "hull", 0.0, lv=1)
    for k in range(4):
        a = math.radians(45 + k * 90)
        pen.box((c.x + math.cos(a) * 0.15, c.y + math.sin(a) * 0.15, c.z), (0.06, 0.1, 0.1), "safety", rot=(0, 0, k * 90 + 45), bevel=0.01, lv=0)


def colliders(r):
    r.collider("Deck", (0, 1.1, 0), (5.3, 0.46, 5.0))
    for i, (x, z) in enumerate(((-1.15, 2.6), (1.15, 2.6), (-1.15, -2.6), (1.15, -2.6))):
        r.collider(f"Lager{i}", (x, 1.27, z - (0.05 if z > 0 else -0.05)), (0.4, 0.34, 0.4))
    r.collider("PontonL", (-PONT_X, 0.6, -0.1), (1.24, 1.2, 5.75))
    r.collider("PontonR", (PONT_X, 0.6, -0.1), (1.24, 1.2, 5.75))
    r.collider("Kolben", (-1.35, 2.4, 0.95), (2.2, 2.2, 1.1))
    r.collider("Turbine", (0.0, 2.2, -0.45), (1.62, 1.8, 1.62))
    r.collider("Saugrohr", (0.0, 0.55, -0.45), (0.44, 1.0, 0.44))
    r.collider("Tank", (1.5, 2.05, -0.65), (1.5, 1.5, 3.0))
    r.collider("Auslass", (2.2, 1.85, 1.2), (1.2, 0.8, 0.9))
    r.collider("Trommel", (-0.1, 1.85, -2.05), (1.75, 1.1, 1.2))
    r.collider("Schlauch", (-0.15, 0.85, -2.62), (0.24, 1.3, 0.36))
    r.collider("Pult", (0.0, 1.85, 1.98), (1.0, 1.05, 0.6))
    r.collider("Tafel", (0.3, 1.75, 0.55), (0.9, 0.95, 0.2))
    r.collider("Glas", (1.15, 2.05, 0.85), (0.4, 1.1, 0.4))
    r.collider("Emitter", (-2.15, 1.85, 1.95), (0.5, 1.1, 0.6))
    r.collider("Mast", (2.25, 1.85, -2.05), (0.3, 1.1, 0.3))
    r.collider("Lampe", (2.3, 1.85, 2.1), (0.3, 1.1, 0.3))
    r.collider("RelingVorne", (0.0, 1.8, 2.38), (4.95, 0.95, 0.12))
    r.collider("RelingHinten", (1.3, 1.8, -2.4), (1.4, 0.95, 0.2))
    r.collider("RelingRechts", (2.48, 1.8, -0.5), (0.12, 0.95, 2.3))
    r.collider("Schrank", (-1.95, 1.95, -1.2), (0.72, 1.3, 0.74))
    r.collider("Kisten", (-1.3, 1.6, -0.75), (0.62, 0.6, 0.55))
    r.collider("Davit", (-1.95, 1.9, -2.12), (0.36, 1.2, 0.36))
    r.collider("RelingLinks", (-2.48, 1.8, -0.95), (0.12, 0.95, 2.6))
    for sx in (-1, 1):
        for sz in (-1, 1):
            r.collider(f"Poller{'L' if sx < 0 else 'R'}{'V' if sz > 0 else 'H'}", (sx * 2.3, DECK + 0.14, sz * 2.12), (0.26, 0.28, 0.22))


# ------------------------------------------------------------------ rear left: switch cabinet, crates, davit
def rear_left(r, b):
    pen = Pen(b)
    # switch cabinet facing +x with a fan in the door
    x0, x1, z0, z1, y1 = -2.32, -1.62, -1.55, -0.85, DECK + 1.25
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    pen.box((cx, DECK + 0.04, cz), (x1 - x0 + 0.06, 0.08, z1 - z0 + 0.06), "graphite_dark", bevel=0.01, lv=1)
    pen.box((cx, (DECK + 0.08 + y1) / 2, cz), (x1 - x0, y1 - DECK - 0.08, z1 - z0), "hull", bevel=0.03, lv=2)
    pen.box((cx, y1 + 0.03, cz), (x1 - x0 + 0.08, 0.06, z1 - z0 + 0.08), "safety", bevel=0.02, lv=1)
    f = H.Pen(b, H.bone_frame((x1, 0, cz), Z, Y, X))
    f.span((-0.3, -0.01), (DECK + 0.15, y1 - 0.08), (0.0, 0.012), "hull_shade", 0.004, lv=1)
    f.span((0.01, 0.3), (DECK + 0.15, y1 - 0.08), (0.0, 0.012), "hull_shade", 0.004, lv=1)
    for u in (-0.06, 0.06):
        f.span((u - 0.012, u + 0.012), (DECK + 0.62, DECK + 0.82), (0.012, 0.03), "graphite_dark", 0.0, lv=0)
    f.span((-0.25, -0.1), (DECK + 1.0, DECK + 1.08), (0.012, 0.018), "hazard", 0.0, lv=0)
    for k in range(3):
        f.span((0.08 + k * 0.06, 0.11 + k * 0.06), (DECK + 1.02, DECK + 1.06), (0.012, 0.02), ("glow_cyan", "glow_amber", "mint")[k], 0.0, lv=0)
    fc = (x1 + 0.03, DECK + 0.38, cz + 0.15)
    pen.ring((x1 + 0.006, fc[1], fc[2]), X, 0.1, 0.125, 0, 0.03, "graphite", 18, lv=1)
    pen.lathe((x1 + 0.006, fc[1], fc[2]), X, [(0.1, 0), (0.1, 0.006), (0, 0.006)], "graphite_dark", 18, lv=1)
    fan = r.moving("Schrankluefter", fc, b, "Spin", X, -300, "power", "cooling fan in the cabinet door")
    Pen(fan).fan(fc, X, 0.09, 6, "hull_shade", "safety", 0.03, lv=0)
    # crates
    for (x, z, w, h, col, rot) in ((-1.3, -0.75, 0.5, 0.38, "pontoon", 8), (-1.3, -0.72, 0.36, 0.26, "aqua", -10)):
        y = DECK + (0.0 if w > 0.4 else 0.38)
        pen.box((x, y + h / 2, z), (w, h, w * 0.9), col, rot=(0, rot, 0), bevel=0.03, lv=2)
        pen.box((x, y + h / 2, z), (w + 0.01, 0.05, w * 0.9 + 0.01), "graphite_dark", rot=(0, rot, 0), bevel=0.0, lv=0)
    # davit crane: the jib swings to and fro, the hook bobs on its rope
    dx, dz = -1.95, -2.12
    pen.box((dx, DECK + 0.03, dz), (0.3, 0.06, 0.3), "graphite", bevel=0.02, lv=2)
    pen.tube((dx, DECK, dz), (dx, DECK + 1.3, dz), 0.06, "safety", 14, lv=2)
    pen.ring((dx, DECK + 1.3, dz), Y, 0.04, 0.09, 0, 0.05, "graphite", 14, lv=1)
    jl = 0.7
    jib = r.moving("Davit", (dx, DECK + 1.36, dz), b, "Turn", Y, 25, "swing", "davit crane swings its hook to and fro")
    q = Pen(jib)
    q.tube((dx, DECK + 1.36, dz), (dx, DECK + 1.5, dz), 0.06, "safety", 14, lv=2)
    beam(q, (dx, DECK + 1.46, dz), (dx + jl, DECK + 1.42, dz), 0.08, 0.1, "safety")
    beam(q, (dx + 0.02, DECK + 1.37, dz), (dx + 0.45, DECK + 1.41, dz), 0.04, 0.05, "graphite", lv=1)
    q.lathe((dx + jl, DECK + 1.36, dz), Z, [(0.0, -0.03), (0.06, -0.03), (0.06, 0.03), (0.0, 0.03)], "graphite", 12, lv=1)
    hook = r.moving("Haken", (dx + jl, DECK + 1.3, dz), jib, "Slide", Y, -0.25, "working", "crane hook lowers on its rope while the raft works")
    hq = Pen(hook)
    hq.tube((dx + jl, DECK + 1.36, dz), (dx + jl, DECK + 0.85, dz), 0.008, "graphite_dark", 5, lv=0)
    hq.box((dx + jl, DECK + 0.82, dz), (0.08, 0.08, 0.06), "hazard", bevel=0.01, lv=1)
    hq.lathe((dx + jl, DECK + 0.72, dz), Y, [(0.0, 0), (0.025, 0.02), (0.025, 0.06), (0.0, 0.07)], "chrome", 8, lv=0)


def build(r):
    b = r.part("Rumpf")
    hull(r, b)
    turbine(r, b)
    engine(r, b)
    tank(r, b)
    reel(r, b)
    stilts(r, b)
    emitter(r, b)
    beacon_mast(r, b)
    front(r, b)
    rear_left(r, b)
    colliders(r)
