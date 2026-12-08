"""p02 Schwimmpumpe (Building_FloatPump): 6 x 6 m pump raft on two pontoons. It rides on the water line (draft 0.35 m,
PumpRules.FloatDraft) and settles on the bed when the body is empty; then its four outriggers swing down.

Unity space, +z = operating side. Layout: turbine housing with an open rotor in the middle, three plunger pumps on the
left, lying tank on the right, hose reel at the rear with the strainer below the deck, beam emitter front left, beacon
rear right.
"""
import math

from pump_kit import (X, Y, Z, ball, bar, beam, bx, console, cy, dome, gauge, handwheel, lamp, lathe, level_marks, needle,
                      pipe, railing, rg, sight_glass)

NAME = "Building_FloatPump"
DESCRIPTION = ("Schwimmpumpe: Pumpfloss auf zwei Pontons mit Turbine, drei Tauchkolben, Schlauchtrommel, Saugkorb, "
               "Strahl-Emitter und vier Stelzen. Bewegte Teile siehe pump_kit (MOTION CONTRACT).")
SIZE = 6.0
FOOTPRINT = (6.0, 6.0)
HEIGHT = 3.8
LEVELS = 2
PARTS = ("Turbine0", "Kolben0", "Kolben1", "Kolben2", "Schlauchtrommel", "Warnleuchte", "Stelze0", "Stelze1", "Stelze2",
         "Stelze3", "Zeiger0", "Ventilrad0", "Fuellstand")
ANCHORS = ("Emitter",)
RIG = {"crank": 0.14, "rod": 0.6}

DECK = 1.3                    # top of the deck
PX = 2.15                     # pontoon axis
HOUSE = (0.0, -0.45)          # turbine housing axis (x, z)
TANK = (1.55, 1.98)           # lying tank: x, y of its axis (along z)
REEL = (-0.15, 2.0, -2.0)
LEG = 1.2
LEGS = ((-1.15, 2.6), (1.15, 2.6), (-1.15, -2.6), (1.15, -2.6))


def build(r):
    b = r.part("Rumpf")

    # ---- pontoons and frame
    for s in (-1, 1):
        cy(b, (s * PX, 0.6, -2.05), Z, 0.6, 4.1, "tank", 24, keep=True)
        dome(b, (s * PX, 0.6, 2.05), Z, 0.6, 0.42, "tank", 24, keep=True)
        dome(b, (s * PX, 0.6, -2.05), (0, 0, -1), 0.6, 0.42, "tank", 24, keep=True)
        for z in (-1.5, 0.0, 1.5):
            rg(b, (s * PX, 0.6, z - 0.09), Z, 0.59, 0.64, 0.18, "safety" if z else "aqua", 24, keep=z == 0.0)
        # water line mark
        bx(b, (s * (PX + 0.585), 0.36, 0), (0.03, 0.06, 3.6), "hazard")
        for z in (-1.6, 0.0, 1.6):
            bx(b, (s * PX, 1.13, z), (0.5, 0.22, 0.3), "graphite", keep=True)
    for z in (-1.9, -0.6, 0.7, 2.0):
        beam(b, (-PX, 1.12, z), (PX, 1.12, z), 0.16, 0.2, "graphite", keep=True)
    bx(b, (0, DECK - 0.05, 0), (5.3, 0.1, 4.9), "deck", b=0.02, keep=True)
    bx(b, (0, DECK - 0.04, 0), (5.42, 0.14, 5.02), "safety_dark", b=0.03)
    bx(b, (0, DECK - 0.03, 0), (5.2, 0.14, 4.8), "deck", b=0.0, keep=True)
    if b.tool.lod == 0:
        for k in range(9):
            bx(b, (-2.2 + k * 0.55, DECK + 0.012, 0.6), (0.04, 0.02, 3.2), "graphite_dark", b=0.0)
    railing(b, [(-0.9, DECK, 2.4), (-2.6, DECK, 2.4), (-2.6, DECK, -2.4), (2.6, DECK, -2.4), (2.6, DECK, 2.4), (0.9, DECK, 2.4)])

    # ---- turbine housing with the open rotor
    hx, hz = HOUSE
    cy(b, (hx, DECK, hz), Y, 1.05, 0.14, "graphite", 28, keep=True)
    cy(b, (hx, DECK + 0.14, hz), Y, 0.95, 1.05, "hull", 28, b=0.03, keep=True)
    for y in (DECK + 0.3, DECK + 1.0):
        rg(b, (hx, y, hz), Y, 0.94, 1.0, 0.1, "aqua", 28, keep=True)
    for k in range(8):
        a = math.radians(22.5 + k * 45)
        bx(b, (hx + math.cos(a) * 0.96, DECK + 0.66, hz + math.sin(a) * 0.96), (0.1, 0.5, 0.16), "graphite_dark",
           rot=(0, -math.degrees(a) + 90, 0))
    rg(b, (hx, DECK + 1.19, hz), Y, 0.7, 0.98, 0.1, "safety", 28, keep=True)
    for k in range(6):
        a = math.radians(k * 60)
        bar(b, (hx + math.cos(a) * 0.84, DECK + 1.28, hz + math.sin(a) * 0.84), (hx + math.cos(a) * 0.84, DECK + 1.74, hz + math.sin(a) * 0.84),
            0.03, "chrome", 6)
    rg(b, (hx, DECK + 1.74, hz), Y, 0.78, 0.9, 0.06, "graphite", 28, keep=True)
    for k in range(3):
        a = math.radians(k * 60)
        bar(b, (hx - math.cos(a) * 0.84, DECK + 1.77, hz - math.sin(a) * 0.84), (hx + math.cos(a) * 0.84, DECK + 1.77, hz + math.sin(a) * 0.84),
            0.022, "graphite", 6)
    t = r.part("Turbine0", pivot=(hx, DECK + 1.3, hz), parent=b)
    cy(t, (hx, DECK + 1.22, hz), Y, 0.2, 0.42, "graphite", 14, keep=True)
    dome(t, (hx, DECK + 1.64, hz), Y, 0.2, 0.1, "safety", 14)
    for k in range(8):
        a = k * 45
        m_pos = (hx + math.cos(math.radians(a)) * 0.44, DECK + 1.44, hz - math.sin(math.radians(a)) * 0.44)
        bx(t, m_pos, (0.5, 0.035, 0.22), "aqua", rot=(28, a, 0), b=0.006, keep=True)

    # ---- three plunger pumps (left)
    c = RIG["crank"]
    for i, z in enumerate((-1.25, -0.5, 0.25)):
        x = -1.75
        bx(b, (x, DECK + 0.12, z), (0.62, 0.24, 0.56), "graphite", b=0.03, keep=True)
        cy(b, (x, DECK + 0.24, z), Y, 0.2, 0.62, "aqua", 18, b=0.01, keep=True)
        for k in range(3):
            rg(b, (x, DECK + 0.34 + k * 0.14, z), Y, 0.195, 0.24, 0.04, "tank_shade", 18)
        cy(b, (x, DECK + 0.86, z), Y, 0.24, 0.07, "graphite", 18, keep=True)
        top = DECK + 0.93 + c + (c if i % 2 == 0 else -c)
        k = r.part(f"Kolben{i}", pivot=(x, top, z), parent=b)
        cy(k, (x, top - 0.62, z), Y, 0.07, 0.62, "chrome", 12, keep=True)
        cy(k, (x, top, z), Y, 0.15, 0.1, "safety", 14, keep=True)
        bx(k, (x, top + 0.14, z), (0.12, 0.1, 0.12), "graphite")
    pipe(b, [(-1.75, DECK + 0.5, -1.25), (-1.3, DECK + 0.5, -1.25), (-1.3, DECK + 0.5, 0.25), (-1.75, DECK + 0.5, 0.25)], 0.06,
         "tank_shade", flanges=False)
    pipe(b, [(-1.3, DECK + 0.5, -0.5), (-0.9, DECK + 0.5, -0.5)], 0.08, "aqua")

    # ---- lying tank (right)
    tx, ty = TANK
    for z in (-1.3, 0.2):
        bx(b, (tx, DECK + 0.2, z), (1.0, 0.4, 0.2), "graphite", keep=True)
    cy(b, (tx, ty, -1.75), Z, 0.6, 2.4, "tank", 26, keep=True)
    dome(b, (tx, ty, 0.65), Z, 0.6, 0.3, "tank", 26, keep=True)
    dome(b, (tx, ty, -1.75), (0, 0, -1), 0.6, 0.3, "tank", 26, keep=True)
    for z in (-1.3, -0.55, 0.2):
        rg(b, (tx, ty, z - 0.04), Z, 0.59, 0.635, 0.08, "aqua", 26, keep=z == -0.55)
    cy(b, (tx, ty + 0.56, -0.55), Y, 0.14, 0.16, "graphite", 12)
    cy(b, (tx, ty + 0.72, -0.55), Y, 0.2, 0.05, "safety", 12)
    lv = r.part("Fuellstand", pivot=(tx - 0.2, DECK + 0.24, 1.08), parent=b)
    sight_glass(b, lv, (tx - 0.2, DECK + 0.18, 1.08), 1.1, 0.05)
    pipe(b, [(hx + 0.9, DECK + 0.7, hz), (tx - 0.2, DECK + 0.7, hz), (tx - 0.2, ty - 0.5, hz)], 0.085, "aqua")
    pipe(b, [(tx + 0.3, ty - 0.45, 0.4), (tx + 0.3, DECK + 0.4, 0.4), (tx + 0.3, DECK + 0.4, 1.55), (2.45, DECK + 0.4, 1.55)], 0.085, "aqua")
    lathe(b, (2.45, DECK + 0.4, 1.55), X, [(0, 0), (0.1, 0), (0.19, 0.11), (0.19, 0.18), (0, 0.16)], "safety", 16, keep=True)
    bx(b, (tx + 0.3, DECK + 0.4, 0.95), (0.26, 0.26, 0.22), "graphite", b=0.03)
    vw = r.part("Ventilrad0", pivot=(tx + 0.3, DECK + 0.72, 0.95), parent=b)
    cy(b, (tx + 0.3, DECK + 0.5, 0.95), Y, 0.03, 0.2, "chrome", 8)
    handwheel(vw, (tx + 0.3, DECK + 0.72, 0.95), 0.17, axis=Z)
    r.anchor("Port_Out", (3.3, DECK + 0.5, 1.55), b)

    # ---- hose reel and strainer
    rx, ry, rz = REEL
    for s in (-1, 1):
        beam(b, (rx + s * 0.62, DECK, rz - 0.34), (rx + s * 0.62, ry, rz), 0.08, 0.08, "safety", keep=True)
        beam(b, (rx + s * 0.62, DECK, rz + 0.34), (rx + s * 0.62, ry, rz), 0.08, 0.08, "safety", keep=True)
        cy(b, (rx + s * 0.58 - 0.05, ry, rz), X, 0.1, 0.1, "graphite", 12)
    reel = r.part("Schlauchtrommel", pivot=REEL, parent=b)
    cy(reel, (rx - 0.5, ry, rz), X, 0.3, 1.0, "hose", 20, keep=True)
    for s in (-1, 1):
        rg(reel, (rx + s * 0.5 - 0.025, ry, rz), X, 0.08, 0.54, 0.05, "aqua", 24, keep=True)
        for k in range(4):
            a = math.radians(k * 90 + 45)
            bx(reel, (rx + s * 0.53, ry + math.sin(a) * 0.3, rz + math.cos(a) * 0.3), (0.03, 0.12, 0.12), "safety_dark", rot=(k * 90 + 45, 0, 0))
    for k in range(6):
        rg(reel, (rx - 0.42 + k * 0.14, ry, rz), X, 0.3, 0.36, 0.13, "hose", 18)
    pipe(b, [(rx, ry - 0.3, rz + 0.1), (rx, DECK + 0.1, rz + 0.75), (hx, DECK - 0.3, hz), (hx, 0.8, hz)], 0.09, "hose", bend=0.3, flanges=False)
    # strainer below the deck, in the water
    rg(b, (hx, 0.74, hz), Y, 0.1, 0.5, 0.08, "graphite", 20, keep=True)
    rg(b, (hx, 0.06, hz), Y, 0.3, 0.5, 0.08, "graphite", 20, keep=True)
    for k in range(12):
        a = math.radians(k * 30)
        bar(b, (hx + math.cos(a) * 0.46, 0.1, hz + math.sin(a) * 0.46), (hx + math.cos(a) * 0.46, 0.76, hz + math.sin(a) * 0.46), 0.022,
            "chrome", 6)
    rg(b, (hx, 0.38, hz), Y, 0.3, 0.43, 0.07, "glow_cyan", 20, keep=True)
    r.anchor("Saugpunkt", (hx, 0.1, hz), b)

    # ---- beam emitter (front left): hands the tank over to a ball tank on land
    ex, ez = -2.15, 1.85
    cy(b, (ex, DECK, ez), Y, 0.26, 0.12, "graphite", 14, keep=True)
    cy(b, (ex, DECK + 0.12, ez), Y, 0.11, 1.5, "hull", 12, keep=True)
    for y in (DECK + 0.5, DECK + 1.1):
        rg(b, (ex, y, ez), Y, 0.1, 0.15, 0.06, "safety", 12)
    em = r.part("Emitter", pivot=(ex, DECK + 1.75, ez), parent=b)
    ball(em, (ex, DECK + 1.75, ez), 0.2, "graphite", 14, keep=True)
    for k, rr in enumerate((0.34, 0.26, 0.18)):
        rg(em, (ex, DECK + 1.82 + k * 0.13, ez), Y, rr - 0.045, rr, 0.04, "glow_cyan" if k % 2 == 0 else "chrome", 18, keep=k == 0)
    for k in range(3):
        a = math.radians(k * 120)
        bar(em, (ex + math.cos(a) * 0.3, DECK + 1.82, ez + math.sin(a) * 0.3), (ex + math.cos(a) * 0.15, DECK + 2.1, ez + math.sin(a) * 0.15),
            0.018, "chrome", 5)
    r.anchor("Emitter", (ex, DECK + 2.15, ez), em)

    # ---- beacon (rear right)
    wx, wz = 2.25, -2.05
    bar(b, (wx, DECK, wz), (wx, DECK + 1.55, wz), 0.05, "chrome", 8, keep=True)
    cy(b, (wx, DECK + 1.55, wz), Y, 0.16, 0.08, "graphite", 12, keep=True)
    rg(b, (wx, DECK + 1.92, wz), Y, 0.0, 0.16, 0.05, "graphite", 12)
    for k in range(4):
        a = math.radians(45 + k * 90)
        bar(b, (wx + math.cos(a) * 0.15, DECK + 1.6, wz + math.sin(a) * 0.15), (wx + math.cos(a) * 0.15, DECK + 1.93, wz + math.sin(a) * 0.15),
            0.012, "graphite", 4)
    w = r.part("Warnleuchte", pivot=(wx, DECK + 1.77, wz), parent=b)
    cy(w, (wx, DECK + 1.64, wz), Y, 0.09, 0.26, "glow_amber", 10, keep=True)
    bx(w, (wx, DECK + 1.77, wz - 0.1), (0.24, 0.24, 0.03), "chrome", b=0.0)

    # ---- outriggers: up in the rest pose, they swing down by 180 degrees about x
    for i, (x, z) in enumerate(LEGS):
        s = 1 if z > 0 else -1
        bx(b, (x, DECK - 0.02, z - s * 0.12), (0.34, 0.2, 0.3), "graphite", keep=True)
        cy(b, (x - 0.2, DECK, z), X, 0.09, 0.4, "safety", 12, keep=True)
        leg = r.part(f"Stelze{i}", pivot=(x, DECK, z), parent=b)
        beam(leg, (x, DECK, z), (x, DECK + LEG - 0.1, z), 0.13, 0.13, "hull", keep=True)
        beam(leg, (x, DECK + 0.35, z), (x, DECK + LEG - 0.12, z), 0.17, 0.05, "safety", keep=False)
        cy(leg, (x, DECK + LEG - 0.1, z), Y, 0.24, 0.1, "graphite", 14, keep=True)
        cy(leg, (x, DECK + LEG, z), Y, 0.2, 0.05, "hazard", 14)

    # ---- operating side
    console(r, b, (0, DECK + 0.95, 2.15), base=DECK)
    level_marks(r, b, (-0.15, DECK + 0.45, 2.3), LEVELS)
    bx(b, (hx, DECK + 0.72, hz + 0.97), (0.56, 0.56, 0.08), "hull", b=0.03, keep=True)
    gauge(b, (hx, DECK + 0.72, hz + 1.02), 0.2)
    nd = r.part("Zeiger0", pivot=(hx, DECK + 0.72, hz + 1.02), parent=b)
    needle(nd, (hx, DECK + 0.72, hz + 1.02), 0.2)
    lamp(r, b, (2.3, 3.45, 2.1), post_from=DECK)

    r.collider("PontonL", (-PX, 0.6, 0), (1.2, 1.2, 4.9))
    r.collider("PontonR", (PX, 0.6, 0), (1.2, 1.2, 4.9))
    r.collider("Deck", (0, DECK - 0.12, 0), (5.4, 0.3, 5.0))
    r.collider("Turbine", (hx, DECK + 0.9, hz), (1.9, 1.8, 1.9))
    r.collider("Tank", (tx, ty - 0.1, -0.55), (1.3, 1.5, 3.0))
    r.collider("Kolben", (-1.75, DECK + 0.55, -0.5), (0.7, 1.1, 2.1))
    r.collider("Trommel", (rx, ry - 0.2, rz), (1.4, 1.2, 0.9))


def preview(r, t):
    a = math.radians(t)
    c, l = RIG["crank"], RIG["rod"]
    pose = {"Turbine0": (Y, t * 3), "Schlauchtrommel": (X, 35.0), "Warnleuchte": (Y, 60.0), "Zeiger0": (Z, -80.0),
            "Ventilrad0": (Z, 30.0)}
    for i in range(4):
        pose[f"Stelze{i}"] = (X, 180.0 if LEGS[i][1] > 0 else -180.0)
    slide = {}
    for i in range(3):
        th = a + math.pi * (i % 2)
        y = c * math.cos(th) + math.sqrt(l * l - (c * math.sin(th)) ** 2)
        slide[f"Kolben{i}"] = (0, y - (c * (1 if i % 2 == 0 else -1) + l), 0)
    r.pose(pose)
    r.slide(slide)
    r.stretch("Fuellstand", 0.6)
