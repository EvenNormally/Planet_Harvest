"""p01 Uferpumpe (Building_ShorePump): the first pump, 4 x 4 m, built on the shore within reach of the water.

Unity space, metres, +z = operating side (land), -z = water. Layout: an open twin-cylinder pump engine on the left
(crankshaft along x, flywheel outside), a standing tank with a sight glass on the right, the suction spout over the rear
edge, console, gauge and valve wheel at the front.
"""
import math

from pump_kit import (X, Y, Z, ball, bar, beam, bx, console, crank_set, cy, dome, flange, flywheel, gauge, handwheel,
                      ladder, lamp, level_marks, needle, pipe, plinth, rg, sight_glass)

NAME = "Building_ShorePump"
DESCRIPTION = ("Uferpumpe: offene Zweizylinder-Pumpe mit Schwungrad, stehender Tank mit Schauglas, Saugarm ueber der "
               "Wasserseite (-z). Bewegte Teile siehe pump_kit (MOTION CONTRACT).")
SIZE = 4.0
FOOTPRINT = (4.0, 4.0)
HEIGHT = 3.4
LEVELS = 1
PARTS = ("Schwungrad0", "Kolben0", "Kolben1", "Pleuel0", "Pleuel1", "Ventilrad0", "Zeiger0", "Fuellstand", "Saugarm")
RIG = {"crank": 0.16, "rod": 0.62}

SHAFT_Y, SHAFT_Z = 0.86, -0.35
TANK = (1.02, -0.45)          # x, z of the tank axis
TANK_R = 0.74
ARM = (-0.55, 2.35, -1.25)    # pivot of the suction spout


def build(r):
    b = r.part("Rumpf")
    plinth(b, 3.9, 3.9)

    # ---- pump engine (left)
    bx(b, (-0.75, 0.38, SHAFT_Z), (1.9, 0.28, 1.25), "hull_shade", b=0.03, keep=True)
    top = crank_set(r, b, SHAFT_Y, SHAFT_Z, (-0.95, -0.4), RIG["crank"], RIG["rod"])
    for x in (-1.3, -0.05):
        bx(b, (x, 0.68, SHAFT_Z), (0.14, 0.42, 0.3), "graphite", keep=True)
        cy(b, (x - 0.09, SHAFT_Y, SHAFT_Z), X, 0.13, 0.18, "safety", 14, keep=True)
    # valve chest joining both cylinder heads, pressure dome on top
    bx(b, (-0.675, top - 0.02, SHAFT_Z - 0.3), (0.95, 0.2, 0.22), "aqua_dark", b=0.03, keep=True)
    ball(b, (-0.675, top + 0.36, SHAFT_Z - 0.3), 0.24, "brass", 16, keep=True)
    cy(b, (-0.675, top + 0.05, SHAFT_Z - 0.3), Y, 0.09, 0.16, "graphite", 10)

    fw = r.part("Schwungrad0", pivot=(-1.62, SHAFT_Y, SHAFT_Z), parent=b)
    flywheel(fw, (-1.62, SHAFT_Y, SHAFT_Z), 0.6, 0.16)
    # guard over the flywheel
    for k in range(7):
        a0, a1 = math.radians(20 + k * 20), math.radians(40 + k * 20)
        p0 = (-1.62, SHAFT_Y + 0.68 * math.sin(a0), SHAFT_Z + 0.68 * math.cos(a0))
        p1 = (-1.62, SHAFT_Y + 0.68 * math.sin(a1), SHAFT_Z + 0.68 * math.cos(a1))
        beam(b, p0, p1, 0.26, 0.03, "hazard" if k % 2 == 0 else "graphite_dark", keep=k % 3 == 0)
    for sz in (-1, 1):
        bar(b, (-1.62, 0.24, SHAFT_Z + sz * 0.66), (-1.62, SHAFT_Y + 0.2, SHAFT_Z + sz * 0.66), 0.03, "graphite", 6)

    # ---- tank (right)
    tx, tz = TANK
    cy(b, (tx, 0.24, tz), Y, TANK_R * 0.8, 0.22, "graphite", 24, keep=True)
    for k in range(4):
        a = math.radians(45 + k * 90)
        beam(b, (tx + math.cos(a) * TANK_R * 0.95, 0.24, tz + math.sin(a) * TANK_R * 0.95),
             (tx + math.cos(a) * TANK_R * 0.8, 0.7, tz + math.sin(a) * TANK_R * 0.8), 0.1, 0.1, "safety", keep=True)
    cy(b, (tx, 0.46, tz), Y, TANK_R, 1.9, "tank", 28, keep=True)
    dome(b, (tx, 2.36, tz), Y, TANK_R, 0.36, "tank", 28, keep=True)
    for y in (0.62, 1.4, 2.2):
        rg(b, (tx, y, tz), Y, TANK_R - 0.01, TANK_R + 0.035, 0.07, "aqua", 28, keep=y == 1.4)
    cy(b, (tx, 2.7, tz), Y, 0.16, 0.14, "graphite", 12)
    cy(b, (tx, 2.84, tz), Y, 0.22, 0.05, "safety", 12)
    lv = r.part("Fuellstand", pivot=(tx, 0.74, tz + TANK_R + 0.1), parent=b)
    sight_glass(b, lv, (tx, 0.66, tz + TANK_R + 0.1), 1.6, 0.055)
    ladder(b, (tx + TANK_R + 0.06, 0.24, tz - 0.1), 2.2, 0.36, axis=X)

    # ---- pipework: engine -> tank, with the valve wheel at the front
    pipe(b, [(-0.675, top - 0.02, SHAFT_Z - 0.3), (-0.675, top - 0.02, -1.05), (0.25, top - 0.02, -1.05), (0.25, 1.75, -0.6),
             (tx - TANK_R + 0.02, 1.75, -0.6)], 0.085, "aqua")
    pipe(b, [(tx - TANK_R + 0.05, 0.9, tz + 0.25), (0.1, 0.9, tz + 0.25), (0.1, 0.9, 0.6)], 0.075, "tank_shade")
    bx(b, (0.1, 0.9, 0.68), (0.3, 0.3, 0.24), "graphite", b=0.03, keep=True)
    cy(b, (0.1, 0.9, 0.8), Z, 0.035, 0.16, "chrome", 8)
    vw = r.part("Ventilrad0", pivot=(0.1, 0.9, 0.98), parent=b)
    handwheel(vw, (0.1, 0.9, 0.98), 0.2)
    # outlet towards the chain hopper (+x)
    pipe(b, [(tx, 0.95, tz + TANK_R - 0.05), (tx, 0.95, 0.75), (1.7, 0.95, 0.75)], 0.095, "aqua")
    lathe_out = [(0.1, 0), (0.2, 0.12), (0.2, 0.2), (0.12, 0.2)]
    from pump_kit import lathe
    lathe(b, (1.7, 0.95, 0.75), X, [(0, 0)] + lathe_out + [(0, 0.18)], "safety", 16, keep=True)
    r.anchor("Port_Out", (2.3, 1.1, 0.75), b)

    # ---- suction spout over the water side
    bx(b, (ARM[0], 1.2, ARM[2] - 0.1), (0.3, 1.9, 0.3), "hull", b=0.04, keep=True)
    for k in range(3):
        bx(b, (ARM[0], 0.5 + k * 0.6, ARM[2] - 0.1), (0.36, 0.06, 0.36), "graphite")
    pipe(b, [(-0.675, top + 0.1, SHAFT_Z - 0.3), (-0.675, ARM[1] - 0.45, ARM[2] + 0.1), (ARM[0], ARM[1] - 0.2, ARM[2] + 0.1)],
         0.08, "aqua", flanges=False)
    cy(b, (ARM[0] - 0.24, ARM[1], ARM[2]), X, 0.2, 0.48, "safety", 18, keep=True)
    arm = r.part("Saugarm", pivot=ARM, parent=b)
    cy(arm, (ARM[0] - 0.16, ARM[1], ARM[2]), X, 0.15, 0.32, "graphite", 16, keep=True)
    cy(arm, (ARM[0], ARM[1], ARM[2]), (0, -0.35, -1), 0.12, 0.42, "aqua", 16, keep=True)
    tip = (ARM[0], ARM[1] - 0.14, ARM[2] - 0.4)
    rg(arm, tip, (0, -0.35, -1), 0.11, 0.2, 0.1, "safety", 18, keep=True)
    rg(arm, (tip[0], tip[1] - 0.03, tip[2] - 0.09), (0, -0.35, -1), 0.06, 0.16, 0.04, "glow_cyan", 18, keep=True)
    r.anchor("Saugpunkt", (tip[0], tip[1] - 0.06, tip[2] - 0.16), arm)

    # ---- operating side
    console(r, b, (-0.6, 0.95, 1.55))
    bx(b, (0.75, 1.1, 1.5), (0.1, 1.75, 0.1), "graphite", keep=True)
    bx(b, (0.75, 1.72, 1.54), (0.62, 0.62, 0.08), "hull", b=0.03, keep=True)
    gauge(b, (0.75, 1.72, 1.59), 0.22)
    nd = r.part("Zeiger0", pivot=(0.75, 1.72, 1.59), parent=b)
    needle(nd, (0.75, 1.72, 1.59), 0.22)
    level_marks(r, b, (0.75, 1.22, 1.56), LEVELS)
    lamp(r, b, (1.6, 3.0, 1.6), post_from=0.24)

    r.collider("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9))
    r.collider("Pumpe", (-0.85, 1.2, SHAFT_Z), (2.0, 1.95, 1.5))
    r.collider("Tank", (tx, 1.5, tz), (1.5, 2.6, 1.5))
    r.collider("Saugturm", (ARM[0], 1.35, ARM[2] - 0.1), (0.5, 2.3, 0.6))
    r.collider("Pult", (-0.6, 0.7, 1.5), (1.0, 1.0, 0.5))


def preview(r, t):
    a = math.radians(t)
    c, l = RIG["crank"], RIG["rod"]
    pose, slide = {"Schwungrad0": (X, t), "Ventilrad0": (Z, 40.0), "Zeiger0": (Z, -75.0), "Saugarm": (X, 18.0)}, {}
    for i in range(2):
        th = a + math.pi * (i % 2)
        y = c * math.cos(th) + math.sqrt(l * l - (c * math.sin(th)) ** 2)
        rest = c * (1 if i % 2 == 0 else -1) + l
        slide[f"Kolben{i}"] = (0, y - rest, 0)
        pose[f"Pleuel{i}"] = (X, -math.degrees(math.asin(c * math.sin(th) / l)))
    r.pose(pose)
    r.slide(slide)
    r.stretch("Fuellstand", 0.55)
