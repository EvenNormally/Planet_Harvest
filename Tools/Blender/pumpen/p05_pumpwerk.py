"""p05 Pumpwerk (Building_PumpHub): 4 x 4 m booster station. One of it raises the rate of every pump (PumpHubRules).

Unity space, +z = operating side. Layout: open four-cylinder engine with its flywheel on the left, flyball governor on
the right, pressure vessel on stilts behind, a board with three gauges and the valve wheel at the front.
"""
import math

from pump_kit import (X, Y, Z, ball, bar, beam, bx, console, crank_set, cy, dome, flywheel, gauge, handwheel, lamp, lathe,
                      level_marks, needle, pipe, plinth, rg)

NAME = "Building_PumpHub"
DESCRIPTION = ("Pumpwerk: offene Vierzylinder-Maschine mit Schwungrad, Fliehkraftregler, Druckkessel, Tafel mit drei "
               "Manometern. Bewegte Teile siehe pump_kit (MOTION CONTRACT).")
SIZE = 4.0
FOOTPRINT = (4.0, 4.0)
HEIGHT = 3.6
LEVELS = 2
NO_PORT = True
PARTS = ("Schwungrad0", "Kolben0", "Kolben1", "Kolben2", "Kolben3", "Pleuel0", "Pleuel1", "Pleuel2", "Pleuel3", "Regler",
         "Reglerarm0", "Reglerarm1", "Ventilrad0", "Zeiger0", "Zeiger1", "Zeiger2")
RIG = {"crank": 0.15, "rod": 0.58}

SHAFT_Y, SHAFT_Z = 0.9, -0.25
GOV = (1.5, 2.25, -0.25)      # pivot of the governor head
ARM = 0.52
VESSEL = (2.78, -1.32)        # y, z of the pressure vessel axis (along x)


def build(r):
    b = r.part("Rumpf")
    plinth(b, 3.9, 3.9)

    # ---- engine
    bx(b, (-0.1, 0.4, SHAFT_Z), (2.7, 0.3, 1.3), "hull_shade", b=0.03, keep=True)
    xs = (-0.95, -0.4, 0.15, 0.7)
    top = crank_set(r, b, SHAFT_Y, SHAFT_Z, xs, RIG["crank"], RIG["rod"], bore=0.16)
    for x in (-1.25, 1.0):
        bx(b, (x, 0.72, SHAFT_Z), (0.14, 0.4, 0.3), "graphite", keep=True)
        cy(b, (x - 0.09, SHAFT_Y, SHAFT_Z), X, 0.13, 0.18, "safety", 14, keep=True)
    bx(b, (-0.125, top - 0.02, SHAFT_Z - 0.3), (2.05, 0.2, 0.22), "aqua_dark", b=0.03, keep=True)
    fw = r.part("Schwungrad0", pivot=(-1.6, SHAFT_Y, SHAFT_Z), parent=b)
    flywheel(fw, (-1.6, SHAFT_Y, SHAFT_Z), 0.62, 0.17)
    for k in range(7):
        a0, a1 = math.radians(20 + k * 20), math.radians(40 + k * 20)
        beam(b, (-1.6, SHAFT_Y + 0.7 * math.sin(a0), SHAFT_Z + 0.7 * math.cos(a0)), (-1.6, SHAFT_Y + 0.7 * math.sin(a1), SHAFT_Z + 0.7 * math.cos(a1)),
             0.27, 0.03, "hazard" if k % 2 == 0 else "graphite_dark", keep=k % 3 == 0)
    for sz in (-1, 1):
        bar(b, (-1.6, 0.24, SHAFT_Z + sz * 0.68), (-1.6, SHAFT_Y + 0.2, SHAFT_Z + sz * 0.68), 0.03, "graphite", 6)

    # ---- pressure vessel on stilts (rear)
    vy, vz = VESSEL
    for x in (-1.0, 1.0):
        for sz in (-1, 1):
            beam(b, (x, 0.24, vz + sz * 0.36), (x, vy - 0.3, vz + sz * 0.2), 0.1, 0.1, "safety", keep=True)
        bx(b, (x, vy - 0.36, vz), (0.24, 0.16, 0.7), "graphite", keep=True)
        bar(b, (x, 0.5, vz - 0.33), (x, vy - 0.5, vz + 0.2), 0.03, "hull_shade", 6)
    cy(b, (-1.3, vy, vz), X, 0.44, 2.6, "tank", 26, keep=True)
    dome(b, (1.3, vy, vz), X, 0.44, 0.24, "tank", 26, keep=True)
    dome(b, (-1.3, vy, vz), (-1, 0, 0), 0.44, 0.24, "tank", 26, keep=True)
    for x in (-0.9, 0.0, 0.9):
        rg(b, (x - 0.04, vy, vz), X, 0.43, 0.475, 0.08, "aqua", 26, keep=x == 0.0)
    cy(b, (0, vy + 0.4, vz), Y, 0.1, 0.14, "graphite", 10)
    ball(b, (0, vy + 0.62, vz), 0.14, "brass", 12, keep=True)
    for x in (-0.6, 0.45):
        pipe(b, [(x, top - 0.02, SHAFT_Z - 0.3), (x, top + 0.2, SHAFT_Z - 0.3), (x, vy - 0.1, vz + 0.42)], 0.07, "aqua", bend=0.2)

    # ---- flyball governor (right)
    gx, gy, gz = GOV
    cy(b, (gx, 0.24, gz), Y, 0.3, 0.14, "graphite", 18, keep=True)
    cy(b, (gx, 0.38, gz), Y, 0.17, gy - 0.5, "hull", 16, keep=True)
    for y in (0.7, 1.5):
        rg(b, (gx, y, gz), Y, 0.16, 0.21, 0.08, "safety", 16)
    cy(b, (gx, gy - 0.12, gz), Y, 0.22, 0.1, "graphite", 16, keep=True)
    # bevel drive from the crankshaft
    cy(b, (1.0, SHAFT_Y, SHAFT_Z), X, 0.05, gx - 1.0, "chrome", 10, keep=True)
    bx(b, (gx, SHAFT_Y, gz), (0.36, 0.34, 0.36), "aqua_dark", b=0.04, keep=True)
    g = r.part("Regler", pivot=GOV, parent=b)
    cy(g, (gx, gy - 0.02, gz), Y, 0.05, 1.0, "chrome", 10, keep=True)
    cy(g, (gx, gy + 0.86, gz), Y, 0.12, 0.12, "safety", 12, keep=True)
    ball(g, (gx, gy + 1.06, gz), 0.08, "brass", 10)
    rg(g, (gx, gy + 0.22, gz), Y, 0.05, 0.12, 0.1, "graphite", 12, keep=True)
    for i, s in enumerate((-1, 1)):
        hinge = (gx + s * 0.1, gy + 0.9, gz)
        arm = r.part(f"Reglerarm{i}", pivot=hinge, parent=g)
        bar(arm, hinge, (hinge[0] + s * 0.12, hinge[1] - ARM, gz), 0.028, "chrome", 8, keep=True)
        ball(arm, (hinge[0] + s * 0.14, hinge[1] - ARM - 0.06, gz), 0.15, "brass", 16, keep=True)

    # ---- board with three gauges, valve wheel below
    bx(b, (0.35, 0.95, 1.28), (0.12, 1.45, 0.12), "graphite", keep=True)
    bx(b, (0.35, 1.72, 1.32), (2.05, 0.74, 0.1), "hull", b=0.04, keep=True)
    bx(b, (0.35, 2.12, 1.32), (2.15, 0.1, 0.16), "safety", b=0.02, keep=True)
    for i, x in enumerate((-0.32, 0.35, 1.02)):
        gauge(b, (x, 1.72, 1.38), 0.24)
        nd = r.part(f"Zeiger{i}", pivot=(x, 1.72, 1.38), parent=b)
        needle(nd, (x, 1.72, 1.38), 0.24)
    pipe(b, [(-0.5, 0.78, SHAFT_Z + 0.6), (-0.5, 0.78, 1.1), (1.2, 0.78, 1.1)], 0.075, "aqua")
    bx(b, (0.35, 0.78, 1.1), (0.3, 0.3, 0.26), "graphite", b=0.03, keep=True)
    cy(b, (0.35, 0.78, 1.22), Z, 0.035, 0.14, "chrome", 8)
    vw = r.part("Ventilrad0", pivot=(0.35, 0.78, 1.38), parent=b)
    handwheel(vw, (0.35, 0.78, 1.38), 0.22)

    console(r, b, (-1.2, 0.95, 1.58))
    level_marks(r, b, (-1.35, 0.5, 1.74), LEVELS)
    lamp(r, b, (1.65, 3.05, 1.65), post_from=0.24)

    r.collider("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9))
    r.collider("Maschine", (-0.3, 1.25, SHAFT_Z), (3.1, 2.0, 1.5))
    r.collider("Kessel", (0, vy - 0.9, vz), (3.2, 2.7, 0.95))
    r.collider("Regler", (gx, 1.7, gz), (0.7, 3.0, 0.7))
    r.collider("Tafel", (0.35, 1.2, 1.3), (2.1, 1.9, 0.3))


def preview(r, t):
    a = math.radians(t)
    c, l = RIG["crank"], RIG["rod"]
    pose = {"Schwungrad0": (X, t), "Regler": (Y, 40.0), "Reglerarm0": (Z, -42.0), "Reglerarm1": (Z, 42.0), "Ventilrad0": (Z, 30.0),
            "Zeiger0": (Z, -85.0), "Zeiger1": (Z, -60.0), "Zeiger2": (Z, -100.0)}
    slide = {}
    for i in range(4):
        th = a + math.pi * (i % 2)
        y = c * math.cos(th) + math.sqrt(l * l - (c * math.sin(th)) ** 2)
        slide[f"Kolben{i}"] = (0, y - (c * (1 if i % 2 == 0 else -1) + l), 0)
        pose[f"Pleuel{i}"] = (X, -math.degrees(math.asin(c * math.sin(th) / l)))
    r.pose(pose)
    r.slide(slide)
