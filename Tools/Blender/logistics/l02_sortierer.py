"""l02 Sortierer (Building_Sorter): 4 x 4 m, splits one chain into the outlets A, B and C (ENTSCHEIDUNGEN.md #238).

A hopper on top takes the incoming chain (Port_In above it). Below it, the sorting chamber with a glass band shows the
selector head (Waehlkopf), which turns its chute to the outlet that hands out. Three spouts with coloured gates
(Klappe0..2, lifted while open) lead to the ports: A on -x (orange), B on -z (cyan), C on +x (green), matching
Buildings/BuildingModels.OutletColor. Unity space, +z = operating side.
This model replaces the older sorter of Tools/Blender/buildings/models_buildings.py.
"""
import math

from logistics_kit import gauge_with_needle, store_window
from pump_kit import X, Y, Z, bar, bx, console, cy, dome, lamp, lathe, level_marks, pipe, plinth, rg

NAME = "Building_Sorter"
DESCRIPTION = ("Sortierer: Einlasstrichter oben, Sortierkammer mit Glasband und drehbarem Waehlkopf, drei Auslaesse mit "
               "farbigen Schiebern (Klappe0..2) zu Port_Out_A (-x), Port_Out_B (-z), Port_Out_C (+x).")
SIZE = 4.2
FOOTPRINT = (4.0, 4.0)
HEIGHT = 3.8
LEVELS = 1
PARTS = ("Waehlkopf", "Klappe0", "Klappe1", "Klappe2", "Fuellstand", "Zeiger0", "Warnleuchte")
ANCHORS = ("Port_In", "Port_Out_A", "Port_Out_B", "Port_Out_C")
NO_PORT = True
RIG = {"gate": 0.32, "clamp": 0.0, "arm": 0.0, "flap": 0.0}

CHAMBER_Y = 0.75
CHAMBER_R = 1.05
CHAMBER_H = 1.35
OUTLETS = (((-1, 0, 0), "outlet_a", "Port_Out_A"), ((0, 0, -1), "outlet_b", "Port_Out_B"), ((1, 0, 0), "outlet_c", "Port_Out_C"))


def build(r):
    b = r.part("Rumpf")
    plinth(b, 3.9, 3.9)

    # ---- base and sorting chamber with a glass band
    cy(b, (0, 0.24, 0), Y, CHAMBER_R + 0.2, CHAMBER_Y - 0.24, "sort_dark", 32, keep=True)
    cy(b, (0, CHAMBER_Y, 0), Y, CHAMBER_R, 0.45, "sort", 32, keep=True)
    cy(b, (0, CHAMBER_Y + 0.45, 0), Y, CHAMBER_R - 0.02, 0.55, "glass", 32, keep=True)
    cy(b, (0, CHAMBER_Y + 1.0, 0), Y, CHAMBER_R, CHAMBER_H - 1.0, "sort", 32, keep=True)
    for y in (CHAMBER_Y + 0.45, CHAMBER_Y + 1.0):
        rg(b, (0, y - 0.03, 0), Y, CHAMBER_R - 0.01, CHAMBER_R + 0.06, 0.06, "graphite", 32, keep=True)
    for k in range(6):
        a = math.radians(k * 60 + 30)
        x, z = math.cos(a) * (CHAMBER_R + 0.02), math.sin(a) * (CHAMBER_R + 0.02)
        bar(b, (x, CHAMBER_Y + 0.45, z), (x, CHAMBER_Y + 1.0, z), 0.03, "graphite", 6)
    top = CHAMBER_Y + CHAMBER_H
    dome(b, (0, top, 0), Y, CHAMBER_R, 0.3, "sort_dark", 32, keep=True)

    # ---- selector head: hub on a shaft, a tilted chute pointing to outlet A at rest; turns about y
    w = r.part("Waehlkopf", pivot=(0, CHAMBER_Y + 0.7, 0), parent=b)
    cy(w, (0, CHAMBER_Y + 0.2, 0), Y, 0.08, 1.0, "chrome", 12, keep=True)
    cy(w, (0, CHAMBER_Y + 0.78, 0), Y, 0.3, 0.16, "safety", 20, keep=True)
    bx(w, (-0.5, CHAMBER_Y + 0.72, 0), (0.75, 0.1, 0.34), "safety", rot=(0, 0, -14), b=0.02, keep=True)
    for s in (-1, 1):
        bx(w, (-0.5, CHAMBER_Y + 0.8, s * 0.16), (0.75, 0.16, 0.03), "safety_dark", rot=(0, 0, -14), b=0.0)
    cy(w, (-0.88, CHAMBER_Y + 0.62, 0), Y, 0.06, 0.08, "glow_cyan", 10)

    # ---- inlet hopper on top, Port_In above it
    lathe(b, (0, top + 0.25, 0), Y, [(0.18, 0), (0.26, 0), (0.85, 0.85), (0.92, 0.92), (0.82, 0.9), (0.2, 0.06)], "hull", 28, keep=True)
    rg(b, (0, top + 1.1, 0), Y, 0.82, 0.94, 0.06, "glow_cyan", 28, keep=True)
    for k in range(4):
        a = math.radians(45 + k * 90)
        bar(b, (math.cos(a) * 0.9, top + 0.05, math.sin(a) * 0.9), (math.cos(a) * 0.86, top + 0.95, math.sin(a) * 0.86), 0.04,
            "graphite", 6, keep=k % 2 == 0)
    r.anchor("Port_In", (0, HEIGHT + 0.6, 0), b)

    # ---- three spouts with gates and coloured collars
    for i, (d, colour, port) in enumerate(OUTLETS):
        dx, _, dz = d
        start = (dx * CHAMBER_R * 0.9, CHAMBER_Y + 0.35, dz * CHAMBER_R * 0.9)
        end = (dx * 1.82, 1.0, dz * 1.82)
        pipe(b, [start, (dx * 1.45, CHAMBER_Y + 0.3, dz * 1.45), end], 0.17, "sort_dark")
        axis = (dx, 0, dz)
        lathe(b, end, axis, [(0, 0), (0.2, 0), (0.27, 0.08), (0.27, 0.12), (0, 0.1)], colour, 18, keep=True)
        rg(b, (dx * 1.9, 1.0, dz * 1.9), axis, 0.18, 0.24, 0.03, "glow_cyan", 18)
        # gate housing on the spout and the gate that lifts
        gx, gz = dx * 1.35, dz * 1.35
        size = (0.12, 0.62, 0.5) if dx else (0.5, 0.62, 0.12)
        bx(b, (gx, CHAMBER_Y + 0.62, gz), (size[0] + 0.06, 0.18, size[2] + 0.06), "graphite", b=0.02, keep=True)
        g = r.part(f"Klappe{i}", pivot=(gx, CHAMBER_Y + 0.3, gz), parent=b)
        bx(g, (gx, CHAMBER_Y + 0.3, gz), size, colour, b=0.02, keep=True)
        bx(g, (gx, CHAMBER_Y + 0.62, gz), (0.08, 0.14, 0.08), "chrome", b=0.0)
        # letter plate A/B/C as a coloured plate above the spout
        bx(b, (dx * 1.86, 1.48, dz * 1.86), (0.06 if dx else 0.34, 0.34, 0.34 if dx else 0.06), colour, b=0.01, keep=True)
        bar(b, (dx * 1.86, 0.24, dz * 1.86), (dx * 1.86, 0.84, dz * 1.86), 0.05, "graphite", 8, keep=True)
        r.anchor(port, (dx * 2.3, 1.0, dz * 2.3), b)

    # ---- operating side
    console(r, b, (0.0, 0.95, 1.6))
    store_window(r, b, (-1.2, 0.3, 1.5), 1.7)
    bx(b, (1.2, 0.9, 1.58), (0.1, 1.3, 0.1), "graphite", keep=True)
    bx(b, (1.2, 1.45, 1.62), (0.5, 0.5, 0.08), "hull", b=0.03, keep=True)
    gauge_with_needle(r, b, (1.2, 1.45, 1.67), 0.18)
    level_marks(r, b, (0.55, 0.42, 1.9), LEVELS)
    bar(b, (1.65, 0.24, -1.65), (1.65, 3.2, -1.65), 0.05, "chrome", 8, keep=True)
    wl = r.part("Warnleuchte", pivot=(1.65, 3.32, -1.65), parent=b)
    lathe(wl, (1.65, 3.2, -1.65), Y, [(0, 0), (0.12, 0), (0.12, 0.2), (0.08, 0.26), (0, 0.27)], "glow_amber", 12, keep=True)
    bx(wl, (1.65, 3.32, -1.57), (0.16, 0.12, 0.03), "chrome", b=0.0)
    lamp(r, b, (-1.6, 2.6, -1.6), post_from=0.24)

    r.collider("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9))
    r.collider("Kammer", (0, 1.5, 0), (2.3, 2.6, 2.3))
    r.collider("Pult", (0.0, 0.7, 1.55), (1.0, 1.0, 0.5))


def preview(r, t):
    r.pose({"Waehlkopf": (Y, -90.0), "Zeiger0": (Z, -20.0)})
    r.slide({"Klappe1": (0, RIG["gate"], 0)})
    r.stretch("Fuellstand", 0.4)
