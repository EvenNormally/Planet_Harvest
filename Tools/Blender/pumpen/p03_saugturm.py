"""p03 Saugturm (Building_SuctionTower): the large pump of the late game, 6 x 6 m, 10.5 m high.

Unity space, +z = operating side (land), -z = water. Layout: machine house front left with an open four-cylinder
engine and its flywheel on the roof, standing tank front right, lattice tower at the rear with the jib and the
telescopic suction pipe hanging over the water side, turbine rear right, cooler rear left.
"""
import math

from pump_kit import (X, Y, Z, ball, bar, beam, bx, console, crank_set, cy, dome, flywheel, gauge, handwheel, ladder, lamp,
                      lathe, level_marks, needle, pipe, plinth, railing, rg, sight_glass)

NAME = "Building_SuctionTower"
DESCRIPTION = ("Saugturm: Maschinenhaus mit offener Vierzylinder-Maschine und Schwungrad auf dem Dach, Gitterturm mit "
               "Ausleger und dreiteiligem Teleskop-Saugrohr, Turbine, Kuehler, Tank. Bewegte Teile siehe pump_kit.")
SIZE = 10.5
FOOTPRINT = (6.0, 6.0)
HEIGHT = 10.5
LEVELS = 2
PARTS = ("Schwungrad0", "Kolben0", "Kolben1", "Kolben2", "Kolben3", "Pleuel0", "Pleuel1", "Pleuel2", "Pleuel3", "Turbine0",
         "Kuehlluefter0", "Ventilrad0", "Ventilrad1", "Zeiger0", "Zeiger1", "Fuellstand", "Ausleger", "Saugrohr0", "Saugrohr1",
         "Saugrohr2", "Saugkopf")
RIG = {"crank": 0.18, "rod": 0.7, "telescope": 2.1}

ROOF = 2.9
SHAFT_Y, SHAFT_Z = 3.36, 0.85
TANK = (1.95, 1.5)
TANK_R = 0.85
TZ = -1.6                     # tower axis
TOP = 9.0                     # tower platform
JIB = (0.0, 9.35, TZ)
TIP_Z = -2.68                 # the telescope hangs here
PIPE_TOP, PIPE_LEN = 8.95, 2.4


def build(r):
    b = r.part("Rumpf")
    plinth(b, 5.9, 5.9)

    # ---- machine house
    hx0, hx1, hz0, hz1 = -2.65, 0.55, -0.15, 2.3
    cx, cz, w, d = (hx0 + hx1) / 2, (hz0 + hz1) / 2, hx1 - hx0, hz1 - hz0
    bx(b, (cx, 0.24 + (ROOF - 0.24) / 2, cz), (w, ROOF - 0.24, d), "hull", b=0.05, keep=True)
    bx(b, (cx, 0.42, cz), (w + 0.06, 0.36, d + 0.06), "graphite", b=0.03, keep=True)
    bx(b, (cx, ROOF - 0.08, cz), (w + 0.14, 0.16, d + 0.14), "safety", b=0.03, keep=True)
    for k in range(5):
        bx(b, (-2.2 + k * 0.38, 1.9, hz1 + 0.012), (0.3, 0.7, 0.03), "graphite_dark", b=0.0)
    bx(b, (-0.1, 1.2, hz1 + 0.02), (0.82, 1.84, 0.05), "hull_shade", b=0.02, keep=True)
    bx(b, (-0.1, 1.2, hz1 + 0.035), (0.66, 1.66, 0.04), "aqua", b=0.02)
    bx(b, (0.12, 1.2, hz1 + 0.07), (0.06, 0.2, 0.05), "chrome")
    for k in range(7):
        bx(b, (hx0 - 0.012, 1.0 + k * 0.2, 1.0), (0.03, 0.09, 1.5), "graphite_dark", b=0.0)

    # ---- engine on the roof
    bx(b, (-1.1, ROOF + 0.09, SHAFT_Z), (2.8, 0.18, 1.3), "hull_shade", b=0.03, keep=True)
    xs = (-2.0, -1.4, -0.8, -0.2)
    top = crank_set(r, b, SHAFT_Y, SHAFT_Z, xs, RIG["crank"], RIG["rod"], bore=0.19)
    for x in (-2.35, 0.2):
        bx(b, (x, ROOF + 0.3, SHAFT_Z), (0.16, 0.5, 0.34), "graphite", keep=True)
        cy(b, (x - 0.1, SHAFT_Y, SHAFT_Z), X, 0.14, 0.2, "safety", 14, keep=True)
    bx(b, (-1.1, top - 0.02, SHAFT_Z - 0.36), (2.2, 0.24, 0.26), "aqua_dark", b=0.03, keep=True)
    for x in (-1.7, -0.5):
        ball(b, (x, top + 0.4, SHAFT_Z - 0.36), 0.27, "brass", 16, keep=True)
        cy(b, (x, top + 0.06, SHAFT_Z - 0.36), Y, 0.1, 0.16, "graphite", 10)
    cy(b, (0.2, SHAFT_Y, SHAFT_Z), X, 0.075, 0.75, "chrome", 12, keep=True)
    fw = r.part("Schwungrad0", pivot=(0.86, SHAFT_Y, SHAFT_Z), parent=b)
    flywheel(fw, (0.86, SHAFT_Y, SHAFT_Z), 0.84, 0.2, spokes=8)
    for sz in (-1, 1):
        bar(b, (0.86, 0.24, SHAFT_Z + sz * 0.95), (0.86, SHAFT_Y + 0.3, SHAFT_Z + sz * 0.95), 0.04, "graphite", 6, keep=True)
    for k in range(7):
        a0, a1 = math.radians(20 + k * 20), math.radians(40 + k * 20)
        beam(b, (0.86, SHAFT_Y + 0.95 * math.sin(a0), SHAFT_Z + 0.95 * math.cos(a0)),
             (0.86, SHAFT_Y + 0.95 * math.sin(a1), SHAFT_Z + 0.95 * math.cos(a1)), 0.32, 0.035,
             "hazard" if k % 2 == 0 else "graphite_dark", keep=k % 3 == 0)
    railing(b, [(hx0 + 0.08, ROOF, hz0 + 0.08), (hx0 + 0.08, ROOF, hz1 - 0.08), (hx1 - 0.2, ROOF, hz1 - 0.08)], 0.85)

    # ---- tank (front right)
    tx, tz = TANK
    cy(b, (tx, 0.24, tz), Y, TANK_R * 0.8, 0.24, "graphite", 26, keep=True)
    for k in range(4):
        a = math.radians(45 + k * 90)
        beam(b, (tx + math.cos(a) * TANK_R * 0.96, 0.24, tz + math.sin(a) * TANK_R * 0.96),
             (tx + math.cos(a) * TANK_R * 0.8, 0.8, tz + math.sin(a) * TANK_R * 0.8), 0.12, 0.12, "safety", keep=True)
    cy(b, (tx, 0.48, tz), Y, TANK_R, 2.7, "tank", 30, keep=True)
    dome(b, (tx, 3.18, tz), Y, TANK_R, 0.42, "tank", 30, keep=True)
    for y in (0.7, 1.55, 2.4, 3.05):
        rg(b, (tx, y, tz), Y, TANK_R - 0.01, TANK_R + 0.04, 0.08, "aqua", 30, keep=y in (0.7, 2.4))
    cy(b, (tx, 3.56, tz), Y, 0.2, 0.16, "graphite", 12)
    cy(b, (tx, 3.72, tz), Y, 0.27, 0.06, "safety", 12)
    lv = r.part("Fuellstand", pivot=(tx, 0.8, tz + TANK_R + 0.11), parent=b)
    sight_glass(b, lv, (tx, 0.72, tz + TANK_R + 0.11), 2.3, 0.06)
    pipe(b, [(-0.2, top - 0.02, SHAFT_Z - 0.36), (0.3, top - 0.02, SHAFT_Z - 0.36), (0.3, top - 0.02, -0.05), (tx, top - 0.02, -0.05),
             (tx, 3.5, tz - 0.3)], 0.11, "aqua", bend=0.25)
    pipe(b, [(tx + 0.2, 1.05, tz + TANK_R - 0.06), (tx + 0.2, 1.05, 2.72), (2.6, 1.05, 2.72)], 0.11, "aqua")
    lathe(b, (2.6, 1.05, 2.72), X, [(0, 0), (0.12, 0), (0.23, 0.13), (0.23, 0.22), (0, 0.2)], "safety", 16, keep=True)
    r.anchor("Port_Out", (3.3, 1.2, 2.72), b)

    # ---- lattice tower
    def leg(sx, sz, y):
        t = (y - 0.24) / (TOP - 0.24)
        half = 1.1 + (0.55 - 1.1) * t
        return (sx * half, y, TZ + sz * half)

    for sx in (-1, 1):
        for sz in (-1, 1):
            beam(b, leg(sx, sz, 0.24), leg(sx, sz, TOP), 0.14, 0.14, "safety", keep=True)
            bx(b, (sx * 1.1, 0.3, TZ + sz * 1.1), (0.4, 0.12, 0.4), "graphite", keep=True)
    levels = [0.24 + (TOP - 0.24) * k / 5 for k in range(6)]
    for k, y in enumerate(levels):
        for (ax, az), (bx_, bz) in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
            if k:
                beam(b, leg(ax, az, y), leg(bx_, bz, y), 0.08, 0.08, "safety_dark", keep=k in (2, 5))
            if k < 5:
                p0, p1 = leg(ax, az, y), leg(bx_, bz, levels[k + 1])
                q0, q1 = leg(bx_, bz, y), leg(ax, az, levels[k + 1])
                bar(b, p0, p1, 0.035, "hull_shade", 6, keep=k % 2 == 0)
                bar(b, q0, q1, 0.035, "hull_shade", 6)
    bx(b, (0, TOP + 0.04, TZ), (1.6, 0.08, 1.6), "deck", b=0.02, keep=True)
    railing(b, [(-0.76, TOP + 0.08, TZ - 0.4), (-0.76, TOP + 0.08, TZ + 0.76), (0.76, TOP + 0.08, TZ + 0.76), (0.76, TOP + 0.08, TZ - 0.4)], 0.8)
    ladder(b, (1.18, 0.24, TZ + 0.3), TOP - 0.3, 0.4, axis=X)
    # riser from the jib down to the engine
    pipe(b, [(0, TOP - 0.1, TZ), (0, 4.9, TZ), (0, 4.9, -0.6), (-0.6, 4.9, SHAFT_Z - 0.36), (-0.6, top + 0.1, SHAFT_Z - 0.36)], 0.14, "aqua",
         bend=0.3, keep=True)
    for y in (2.0, 3.6, 6.2, 7.6):
        rg(b, (0, y, TZ), Y, 0.13, 0.2, 0.08, "graphite", 14) if y > 4.9 else None

    # ---- jib with the telescopic suction pipe
    cy(b, (0, TOP + 0.08, TZ), Y, 0.3, 0.16, "graphite", 18, keep=True)
    jib = r.part("Ausleger", pivot=JIB, parent=b)
    cy(jib, (0, TOP + 0.24, TZ), Y, 0.24, 0.3, "safety", 18, keep=True)
    beam(jib, (0, JIB[1] + 0.1, TZ + 0.95), (0, JIB[1] + 0.1, TIP_Z - 0.12), 0.3, 0.3, "hull", keep=True)
    bx(jib, (0, JIB[1] + 0.1, TZ + 0.75), (0.6, 0.55, 0.5), "graphite", b=0.04, keep=True)
    for s in (-1, 1):
        bar(jib, (s * 0.12, JIB[1] + 0.95, TZ), (s * 0.12, JIB[1] + 0.25, TIP_Z), 0.025, "chrome", 6)
        bar(jib, (s * 0.12, JIB[1] + 0.95, TZ), (s * 0.12, JIB[1] + 0.3, TZ + 0.85), 0.025, "chrome", 6)
    beam(jib, (0, JIB[1] + 0.2, TZ), (0, JIB[1] + 0.98, TZ), 0.16, 0.16, "safety", keep=True)
    ball(jib, (0, JIB[1] + 1.06, TZ), 0.09, "glow_amber", 10, keep=True)
    pipe(jib, [(0, JIB[1] - 0.1, TZ + 0.1), (0, JIB[1] - 0.12, TIP_Z + 0.3), (0, PIPE_TOP + 0.1, TIP_Z)], 0.13, "aqua", bend=0.2, flanges=False)
    cy(jib, (0, PIPE_TOP, TIP_Z), Y, 0.27, 0.14, "graphite", 18, keep=True)
    parent, radius = jib, 0.22
    for i in range(3):
        s = r.part(f"Saugrohr{i}", pivot=(0, PIPE_TOP, TIP_Z), parent=parent)
        drop = i * 0.12
        cy(s, (0, PIPE_TOP - PIPE_LEN - drop, TIP_Z), Y, radius, PIPE_LEN, ("hull", "aqua", "hull_shade")[i], 18, keep=True)
        rg(s, (0, PIPE_TOP - PIPE_LEN - drop, TIP_Z), Y, radius - 0.01, radius + 0.035, 0.1, "safety", 18, keep=True)
        parent, radius = s, radius - 0.045
    head_y = PIPE_TOP - PIPE_LEN - 0.36
    head = r.part("Saugkopf", pivot=(0, head_y + 0.12, TIP_Z), parent=parent)
    lathe(head, (0, head_y - 0.12, TIP_Z), Y, [(0, 0.1), (0.3, 0), (0.33, 0.06), (0.16, 0.26), (0.14, 0.4), (0, 0.4)], "safety", 18, keep=True)
    rg(head, (0, head_y - 0.14, TIP_Z), Y, 0.12, 0.27, 0.05, "glow_cyan", 18, keep=True)
    r.anchor("Saugpunkt", (0, head_y - 0.2, TIP_Z), head)

    # ---- turbine (rear right)
    ux, uz = 2.05, -1.6
    cy(b, (ux, 0.24, uz), Y, 0.8, 0.12, "graphite", 24, keep=True)
    cy(b, (ux, 0.36, uz), Y, 0.72, 1.1, "hull", 24, b=0.03, keep=True)
    rg(b, (ux, 0.6, uz), Y, 0.71, 0.77, 0.1, "aqua", 24)
    rg(b, (ux, 1.46, uz), Y, 0.5, 0.76, 0.1, "safety", 24, keep=True)
    for k in range(6):
        a = math.radians(k * 60)
        bar(b, (ux + math.cos(a) * 0.64, 1.54, uz + math.sin(a) * 0.64), (ux + math.cos(a) * 0.64, 2.0, uz + math.sin(a) * 0.64), 0.028, "chrome", 6)
    rg(b, (ux, 2.0, uz), Y, 0.58, 0.7, 0.06, "graphite", 24, keep=True)
    t = r.part("Turbine0", pivot=(ux, 1.6, uz), parent=b)
    cy(t, (ux, 1.5, uz), Y, 0.16, 0.4, "graphite", 12, keep=True)
    dome(t, (ux, 1.9, uz), Y, 0.16, 0.08, "safety", 12)
    for k in range(8):
        a = k * 45
        bx(t, (ux + math.cos(math.radians(a)) * 0.34, 1.72, uz - math.sin(math.radians(a)) * 0.34), (0.4, 0.03, 0.18), "aqua", rot=(28, a, 0),
           b=0.005, keep=True)
    pipe(b, [(ux - 0.7, 0.8, uz), (1.2, 0.8, uz), (1.2, 0.8, -0.3), (tx - 0.3, 0.8, tz - TANK_R + 0.05)], 0.1, "tank_shade")

    # ---- cooler (rear left)
    kx, kz = -2.1, -1.65
    bx(b, (kx, 0.84, kz), (1.3, 1.2, 1.4), "hull_shade", b=0.05, keep=True)
    for k in range(6):
        bx(b, (kx, 0.5 + k * 0.16, kz + 0.71), (1.1, 0.07, 0.03), "graphite_dark", b=0.0)
        bx(b, (kx - 0.66, 0.5 + k * 0.16, kz), (0.03, 0.07, 1.2), "graphite_dark", b=0.0)
    rg(b, (kx, 1.44, kz), Y, 0.5, 0.58, 0.14, "safety", 24, keep=True)
    for k in range(3):
        a = math.radians(k * 60)
        bar(b, (kx - math.cos(a) * 0.54, 1.6, kz - math.sin(a) * 0.54), (kx + math.cos(a) * 0.54, 1.6, kz + math.sin(a) * 0.54), 0.02, "graphite", 5)
    fan = r.part("Kuehlluefter0", pivot=(kx, 1.5, kz), parent=b)
    cy(fan, (kx, 1.45, kz), Y, 0.1, 0.1, "graphite", 10, keep=True)
    for k in range(5):
        a = k * 72
        bx(fan, (kx + math.cos(math.radians(a)) * 0.27, 1.5, kz - math.sin(math.radians(a)) * 0.27), (0.36, 0.025, 0.16), "chrome", rot=(22, a, 0),
           b=0.004, keep=True)
    pipe(b, [(kx + 0.3, 1.2, kz + 0.7), (kx + 0.3, 1.2, -0.4), (kx + 0.3, 1.6, hz0)], 0.07, "tank_shade", flanges=False)

    # ---- operating side: gauges and valves on the house front
    for i, x in enumerate((-2.0, -1.2)):
        bx(b, (x, 1.25, hz1 + 0.04), (0.62, 0.62, 0.08), "hull_shade", b=0.03, keep=True)
        gauge(b, (x, 1.25, hz1 + 0.09), 0.23)
        nd = r.part(f"Zeiger{i}", pivot=(x, 1.25, hz1 + 0.09), parent=b)
        needle(nd, (x, 1.25, hz1 + 0.09), 0.23)
    pipe(b, [(-2.3, 0.62, hz1 + 0.16), (0.3, 0.62, hz1 + 0.16)], 0.08, "aqua")
    for i, x in enumerate((-1.6, -0.75)):
        bx(b, (x, 0.62, hz1 + 0.16), (0.28, 0.28, 0.26), "graphite", b=0.03, keep=True)
        cy(b, (x, 0.62, hz1 + 0.29), Z, 0.035, 0.14, "chrome", 8)
        vw = r.part(f"Ventilrad{i}", pivot=(x, 0.62, hz1 + 0.45), parent=b)
        handwheel(vw, (x, 0.62, hz1 + 0.45), 0.21)
    console(r, b, (0.95, 0.95, 2.6))
    level_marks(r, b, (-1.75, 2.45, hz1 + 0.06), LEVELS)
    lamp(r, b, (2.72, 4.2, 0.55), post_from=0.24)

    r.collider("Sockel", (0, 0.12, 0), (5.9, 0.24, 5.9))
    r.collider("Haus", (cx, 1.5, cz), (w + 0.1, 2.9, d + 0.1))
    r.collider("Maschine", (-1.0, 3.9, SHAFT_Z), (3.0, 2.0, 1.5))
    r.collider("Tank", (tx, 1.9, tz), (1.75, 3.5, 1.75))
    r.collider("Turm", (0, 4.7, TZ), (2.0, 9.0, 2.0))
    r.collider("Turbine", (ux, 1.1, uz), (1.6, 1.8, 1.6))
    r.collider("Kuehler", (kx, 0.9, kz), (1.35, 1.4, 1.45))


def preview(r, t):
    a = math.radians(t)
    c, l = RIG["crank"], RIG["rod"]
    pose = {"Schwungrad0": (X, t), "Turbine0": (Y, t * 3), "Kuehlluefter0": (Y, t * 2), "Zeiger0": (Z, -80.0), "Zeiger1": (Z, -50.0),
            "Ventilrad0": (Z, 30.0), "Ventilrad1": (Z, -20.0)}
    slide = {f"Saugrohr{i}": (0, -RIG["telescope"] * 0.8, 0) for i in range(3)}
    for i in range(4):
        th = a + math.pi * (i % 2)
        y = c * math.cos(th) + math.sqrt(l * l - (c * math.sin(th)) ** 2)
        slide[f"Kolben{i}"] = (0, y - (c * (1 if i % 2 == 0 else -1) + l), 0)
        pose[f"Pleuel{i}"] = (X, -math.degrees(math.asin(c * math.sin(th) / l)))
    r.pose(pose)
    r.slide(slide)
    r.stretch("Fuellstand", 0.7)
