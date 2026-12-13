"""l01 Zusammenfuehrer (Building_Merger): 4 x 4 m, joins up to four chains into one (ENTSCHEIDUNGEN.md #238).

Four inlet chutes from the corners lead into a central funnel (Port_In above it, where the chains' beams end); below, the
collecting drum (Trommel) turns in an open housing and hands everything to the outlet on the +x side (Port_Out, where the
outgoing chain's hopper takes it). Each chute has a flap (Einlassklappe0..3) that opens while its inlet delivers.
Unity space, +z = operating side.
"""
import math

from logistics_kit import gauge_with_needle, store_window
from pump_kit import X, Y, Z, bar, beam, bx, console, cy, lamp, lathe, level_marks, pipe, plinth, rg

NAME = "Building_Merger"
DESCRIPTION = ("Zusammenfuehrer: vier Einlassschurren mit Klappen (Einlassklappe0..3) in einen Mitteltrichter, darunter die "
               "Sammeltrommel (Trommel) im offenen Gehaeuse, Auslass mit Flansch auf +x. Bewegte Teile siehe logistics_kit.")
SIZE = 4.2
FOOTPRINT = (4.0, 4.0)
HEIGHT = 3.2
LEVELS = 2
PARTS = ("Trommel", "Einlassklappe0", "Einlassklappe1", "Einlassklappe2", "Einlassklappe3", "Fuellstand", "Zeiger0", "Warnleuchte")
ANCHORS = ("Port_In",)
RIG = {"gate": 0.0, "clamp": 0.0, "arm": 0.0, "flap": 70.0}

DRUM_Y = 0.55          # foot of the drum housing
DRUM_R = 1.0
FUNNEL_Y = 2.35        # rim of the central funnel


def build(r):
    b = r.part("Rumpf")
    plinth(b, 3.9, 3.9)

    # ---- drum housing: lower shell, open cage, upper ring
    cy(b, (0, 0.24, 0), Y, DRUM_R + 0.18, DRUM_Y - 0.24 + 0.1, "merge_dark", 32, keep=True)
    rg(b, (0, DRUM_Y, 0), Y, DRUM_R + 0.02, DRUM_R + 0.16, 0.14, "merge", 32, keep=True)
    rg(b, (0, DRUM_Y + 1.05, 0), Y, DRUM_R + 0.02, DRUM_R + 0.16, 0.12, "merge", 32, keep=True)
    for k in range(8):
        a = math.radians(22.5 + k * 45)
        x, z = math.cos(a) * (DRUM_R + 0.09), math.sin(a) * (DRUM_R + 0.09)
        bar(b, (x, DRUM_Y + 0.1, z), (x, DRUM_Y + 1.06, z), 0.045, "graphite", 8, keep=k % 2 == 0)
    cy(b, (0, DRUM_Y, 0), Y, DRUM_R - 0.02, 0.06, "graphite_dark", 32, keep=True)

    # ---- the drum: hub, eight vanes and a rim, turns about y
    d = r.part("Trommel", pivot=(0, DRUM_Y + 0.08, 0), parent=b)
    cy(d, (0, DRUM_Y + 0.08, 0), Y, 0.18, 0.95, "chrome", 16, keep=True)
    for k in range(8):
        a = math.radians(k * 45)
        mid = (math.cos(a) * 0.52, DRUM_Y + 0.55, math.sin(a) * 0.52)
        bx(d, mid, (0.7, 0.8, 0.05), "hull" if k % 2 else "hull_shade", rot=(0, -math.degrees(a), 0), b=0.01, keep=k % 2 == 0)
    rg(d, (0, DRUM_Y + 0.92, 0), Y, 0.8, 0.92, 0.08, "safety", 28, keep=True)
    rg(d, (0, DRUM_Y + 0.12, 0), Y, 0.8, 0.92, 0.06, "safety_dark", 28)

    # ---- central funnel above the drum, Port_In over it
    lathe(b, (0, DRUM_Y + 1.15, 0), Y, [(0.22, 0), (0.3, 0), (0.9, FUNNEL_Y - DRUM_Y - 1.2), (0.96, FUNNEL_Y - DRUM_Y - 1.15),
                                        (0.86, FUNNEL_Y - DRUM_Y - 1.15), (0.24, 0.06)], "hull", 28, keep=True)
    rg(b, (0, FUNNEL_Y - 0.04, 0), Y, 0.84, 0.98, 0.07, "glow_cyan", 28, keep=True)
    r.anchor("Port_In", (0, HEIGHT + 0.6, 0), b)

    # ---- four inlet chutes from the corners with their flaps
    for i in range(4):
        a = math.radians(45 + i * 90)
        cx, cz = math.cos(a), math.sin(a)
        top = (cx * 1.65, 2.95, cz * 1.65)
        low = (cx * 0.95, FUNNEL_Y + 0.05, cz * 0.95)
        beam(b, top, low, 0.42, 0.08, "merge", keep=True)
        for s in (-1, 1):
            side = (-cz * 0.22 * s, 0, cx * 0.22 * s)
            bar(b, (top[0] + side[0], top[1] + 0.08, top[2] + side[2]), (low[0] + side[0], low[1] + 0.1, low[2] + side[2]),
                0.03, "chrome", 6)
        # post under the chute head
        bar(b, (cx * 1.65, 0.24, cz * 1.65), (cx * 1.65, 2.88, cz * 1.65), 0.07, "graphite", 8, keep=True)
        bx(b, (cx * 1.65, 0.3, cz * 1.65), (0.3, 0.12, 0.3), "graphite_dark", keep=True)
        # coloured inlet number plate
        bx(b, (cx * 1.75, 2.62, cz * 1.75), (0.22, 0.22, 0.04), ("outlet_a", "outlet_b", "outlet_c", "hazard")[i],
           rot=(0, -math.degrees(a) + 90, 0), b=0.0)
        f = r.part(f"Einlassklappe{i}", pivot=(cx * 1.5, 2.98, cz * 1.5), parent=b)
        bx(f, (cx * 1.36, 2.98, cz * 1.36), (0.46, 0.04, 0.3), "safety", rot=(0, -math.degrees(a) + 90, 0), b=0.0, keep=True)

    # ---- outlet on +x with flange and glow
    pipe(b, [(0.5, DRUM_Y + 0.35, 0), (1.55, DRUM_Y + 0.35, 0), (1.85, 1.0, 0)], 0.17, "merge_dark")
    lathe(b, (1.85, 1.0, 0), X, [(0, 0), (0.2, 0), (0.28, 0.1), (0.28, 0.14), (0, 0.12)], "safety", 18, keep=True)
    rg(b, (1.93, 1.0, 0), X, 0.18, 0.24, 0.03, "glow_cyan", 18)
    r.anchor("Port_Out", (2.3, 1.0, 0), b)

    # ---- operating side: console, store window, gauge, beacon, lamp, level marks
    console(r, b, (0.0, 0.95, 1.6))
    store_window(r, b, (-1.15, 0.3, 1.55), 1.6)
    bx(b, (1.15, 0.9, 1.62), (0.1, 1.3, 0.1), "graphite", keep=True)
    bx(b, (1.15, 1.45, 1.66), (0.5, 0.5, 0.08), "hull", b=0.03, keep=True)
    gauge_with_needle(r, b, (1.15, 1.45, 1.71), 0.18)
    level_marks(r, b, (-0.55, 0.55, 1.9), LEVELS)
    bar(b, (-1.65, 0.24, -1.65), (-1.65, 2.6, -1.65), 0.05, "chrome", 8, keep=True)
    w = r.part("Warnleuchte", pivot=(-1.65, 2.72, -1.65), parent=b)
    lathe(w, (-1.65, 2.6, -1.65), Y, [(0, 0), (0.12, 0), (0.12, 0.2), (0.08, 0.26), (0, 0.27)], "glow_amber", 12, keep=True)
    bx(w, (-1.65, 2.72, -1.57), (0.16, 0.12, 0.03), "chrome", b=0.0)
    lamp(r, b, (1.6, 2.4, 1.6), post_from=0.24)

    r.collider("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9))
    r.collider("Trommel", (0, 1.2, 0), (2.4, 1.9, 2.4))
    r.collider("Pult", (0.0, 0.7, 1.55), (1.0, 1.0, 0.5))


def tangent(i):
    """Hinge axis of flap i: horizontal, across its chute (LogisticsRig: cross(up, radial))."""
    a = math.radians(45 + i * 90)
    return (math.sin(a), 0.0, -math.cos(a))


def preview(r, t):
    r.pose({"Trommel": (Y, t), "Einlassklappe0": (tangent(0), RIG["flap"]), "Einlassklappe2": (tangent(2), RIG["flap"] * 0.6),
            "Zeiger0": (Z, -40.0)})
    r.stretch("Fuellstand", 0.55)
