"""p04 Kugeltank (Building_BallTank): 4 x 4 m water store, a sphere on six legs. Pumps within reach hand their tanks
over to it by beam (Port_In above the inlet dish), chain hoppers are fed from its outlet (Port_Out).

Unity space, +z = operating side. A standpipe with the water column (Fuellstand) and a float on a level rail (Schwimmer)
show the fill from far away.
"""
import math

from pump_kit import (X, Y, Z, ball, bar, beam, bx, console, cy, dome, gauge, handwheel, ladder, lamp, lathe, level_marks,
                      needle, pipe, plinth, railing, rg, sight_glass)

NAME = "Building_BallTank"
DESCRIPTION = ("Kugeltank: Kugel auf sechs Beinen mit Standrohr (Fuellstand), Schwimmer an der Pegelschiene, Einlassschale "
               "fuer den Uebergabestrahl und Auslass mit Ventilrad. Bewegte Teile siehe pump_kit (MOTION CONTRACT).")
SIZE = 5.2
FOOTPRINT = (4.0, 4.0)
HEIGHT = 5.2
LEVELS = 2
PARTS = ("Fuellstand", "Schwimmer", "Zeiger0", "Ventilrad0")
ANCHORS = ("Port_In",)
RIG = {"float": 2.6}

C = (0.0, 2.98, -0.12)        # centre of the sphere
RAD = 1.66
STAND = (-0.72, 1.74)         # standpipe x, z
RAIL = (0.78, 1.76)           # level rail x, z
RAIL_Y0 = 1.12


def build(r):
    b = r.part("Rumpf")
    plinth(b, 3.9, 3.9)
    cx, cy_, cz = C

    # ---- sphere with weld bands
    ball(b, C, RAD, "tank", 32, keep=True)
    rg(b, (cx, cy_ - 0.09, cz), Y, RAD - 0.02, RAD + 0.05, 0.18, "aqua", 32, keep=True)
    for lat in (-42, 42):
        rr, yy = RAD * math.cos(math.radians(lat)), cy_ + RAD * math.sin(math.radians(lat))
        rg(b, (cx, yy - 0.03, cz), Y, rr - 0.02, rr + 0.025, 0.06, "tank_shade", 32)
    for axis in (X, Z):
        a = (axis[0] * 0.03, 0, axis[2] * 0.03)
        rg(b, (cx - a[0], cy_, cz - a[2]), axis, RAD - 0.01, RAD + 0.022, 0.06, "tank_shade", 32)

    # ---- six legs with bracing
    feet = []
    for k in range(6):
        a = math.radians(30 + k * 60)
        top = (cx + math.cos(a) * RAD * 0.93, cy_ - 0.35, cz + math.sin(a) * RAD * 0.93)
        foot = (cx + math.cos(a) * 1.5, 0.24, cz + math.sin(a) * 1.5)
        feet.append((top, foot))
        beam(b, foot, top, 0.15, 0.15, "safety", keep=True)
        bx(b, (foot[0], 0.3, foot[2]), (0.36, 0.12, 0.36), "graphite", keep=True)
        bx(b, (top[0], top[1], top[2]), (0.3, 0.34, 0.3), "safety_dark", rot=(0, -math.degrees(a), 0), keep=True)
    for k in range(6):
        (t0, f0), (t1, f1) = feet[k], feet[(k + 1) % 6]
        mid0 = tuple((t0[i] + f0[i]) / 2 for i in range(3))
        mid1 = tuple((t1[i] + f1[i]) / 2 for i in range(3))
        bar(b, mid0, mid1, 0.04, "hull_shade", 6, keep=k % 2 == 0)
        bar(b, (f0[0], 0.45, f0[2]), mid1, 0.03, "hull_shade", 6)

    # ---- top: manhole, vent and the inlet dish for the hand-over beam
    top_y = cy_ + RAD
    cy(b, (cx, top_y - 0.1, cz), Y, 0.5, 0.16, "graphite", 22, keep=True)
    cy(b, (cx, top_y + 0.06, cz), Y, 0.42, 0.06, "safety", 22, keep=True)
    lathe(b, (cx, top_y + 0.1, cz), Y, [(0, 0), (0.16, 0), (0.2, 0.08), (0.4, 0.24), (0.43, 0.3), (0.36, 0.28), (0.14, 0.12), (0, 0.12)], "hull", 22,
          keep=True)
    rg(b, (cx, top_y + 0.38, cz), Y, 0.3, 0.42, 0.05, "glow_cyan", 22, keep=True)
    r.anchor("Port_In", (cx, top_y + 0.75, cz), b)
    railing(b, [(cx - 0.62, top_y - 0.28, cz + 0.62), (cx - 0.62, top_y - 0.28, cz - 0.62), (cx + 0.62, top_y - 0.28, cz - 0.62),
                (cx + 0.62, top_y - 0.28, cz + 0.62)], 0.55)
    ladder(b, (cx - RAD - 0.14, 0.24, cz), cy_ + 0.2, 0.4, axis=(-1, 0, 0))
    for y in (1.2, 2.4):
        bar(b, (cx - RAD - 0.14, y, cz), (cx - RAD * 0.8, y + 0.4, cz), 0.03, "chrome", 6)

    # ---- standpipe with the water column
    sx, sz = STAND
    lv = r.part("Fuellstand", pivot=(sx, 1.18, sz), parent=b)
    sight_glass(b, lv, (sx, 1.1, sz), 3.1, 0.075)
    for y in (1.16, 4.14):
        pipe(b, [(sx, y, sz - 0.12), (sx, y, cz + math.sqrt(max(0.05, RAD * RAD - (y - cy_) ** 2 - sx * sx)) - 0.05)], 0.06, "aqua", flanges=False)
    bar(b, (sx, 0.24, sz - 0.08), (sx, 1.05, sz - 0.08), 0.05, "graphite", 8, keep=True)

    # ---- level rail with the float
    rx, rz = RAIL
    for s in (-1, 1):
        bar(b, (rx + s * 0.09, 0.24, rz), (rx + s * 0.09, RAIL_Y0 + RIG["float"] + 0.5, rz), 0.03, "chrome", 6, keep=True)
    bx(b, (rx, RAIL_Y0 + RIG["float"] + 0.5, rz), (0.34, 0.08, 0.12), "graphite", keep=True)
    bar(b, (rx, RAIL_Y0 + RIG["float"] + 0.5, rz), (rx, 4.2, cz + 1.0), 0.03, "chrome", 6)
    if b.tool.lod == 0:
        for k in range(14):
            y = RAIL_Y0 + k * 0.2
            bx(b, (rx + 0.17, y, rz), (0.1 if k % 5 else 0.18, 0.025, 0.03), "safety" if k % 5 == 0 else "dial", b=0.0, keep=True)
    f = r.part("Schwimmer", pivot=(rx, RAIL_Y0, rz), parent=b)
    bx(f, (rx, RAIL_Y0, rz), (0.3, 0.2, 0.16), "safety", b=0.03, keep=True)
    bx(f, (rx - 0.22, RAIL_Y0, rz + 0.02), (0.16, 0.16, 0.06), "hazard", rot=(0, 0, 45), b=0.0, keep=True)
    ball(f, (rx, RAIL_Y0, rz - 0.16), 0.11, "brass", 12)

    # ---- outlet with the valve wheel
    pipe(b, [(cx + 0.6, cy_ - RAD + 0.2, cz + 0.4), (cx + 0.6, 0.95, cz + 0.4), (cx + 0.6, 0.95, 0.95), (1.7, 0.95, 0.95)], 0.11, "aqua")
    lathe(b, (1.7, 0.95, 0.95), X, [(0, 0), (0.12, 0), (0.22, 0.12), (0.22, 0.2), (0, 0.18)], "safety", 16, keep=True)
    bx(b, (cx + 0.6, 0.95, 0.6), (0.3, 0.3, 0.26), "graphite", b=0.03, keep=True)
    cy(b, (cx + 0.6, 1.08, 0.6), Y, 0.035, 0.3, "chrome", 8)
    bx(b, (cx + 0.6, 1.42, 0.6), (0.16, 0.14, 0.16), "graphite")
    cy(b, (cx + 0.6, 1.42, 0.66), Z, 0.03, 0.16, "chrome", 8)
    vw = r.part("Ventilrad0", pivot=(cx + 0.6, 1.42, 0.84), parent=b)
    handwheel(vw, (cx + 0.6, 1.42, 0.84), 0.2)
    r.anchor("Port_Out", (2.3, 1.1, 0.95), b)

    # ---- operating side
    console(r, b, (0.0, 0.95, 1.62))
    bx(b, (-1.5, 0.95, 1.72), (0.1, 1.5, 0.1), "graphite", keep=True)
    bx(b, (-1.5, 1.6, 1.76), (0.6, 0.6, 0.08), "hull", b=0.03, keep=True)
    gauge(b, (-1.5, 1.6, 1.81), 0.21)
    nd = r.part("Zeiger0", pivot=(-1.5, 1.6, 1.81), parent=b)
    needle(nd, (-1.5, 1.6, 1.81), 0.21)
    level_marks(r, b, (-1.65, 1.08, 1.78), LEVELS)
    lamp(r, b, (1.62, 2.7, 1.68), post_from=0.24)

    r.collider("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9))
    r.collider("Kugel", (cx, cy_, cz), (RAD * 1.75, RAD * 1.9, RAD * 1.75))
    r.collider("Beine", (cx, 0.9, cz), (2.7, 1.3, 2.7))
    r.collider("Pult", (0.0, 0.7, 1.55), (1.0, 1.0, 0.5))


def preview(r, t):
    r.pose({"Zeiger0": (Z, -60.0), "Ventilrad0": (Z, 35.0)})
    r.slide({"Schwimmer": (0, RIG["float"] * 0.65, 0)})
    r.stretch("Fuellstand", 0.65)
