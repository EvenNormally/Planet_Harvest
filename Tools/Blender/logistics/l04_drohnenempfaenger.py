"""l04 Drohnenempfaenger (Building_DroneReceiver): 6 x 6 m hall with a landing pad on its roof (ENTSCHEIDUNGEN.md #240).

The store hands out to chains through the spout on the -x side (Port_Out); courier drones start and land on the pad (anchor "Start"),
four clamps (Landeklammer0..3) hold a docked drone, the loading arm (Ladearm) swings over it while it unloads, the beacon
(Warnleuchte) turns while the receiver works. Unity space, +z = operating side.
"""
from logistics_kit import drone_station
from pump_kit import Y, Z

NAME = "Building_DroneReceiver"
DESCRIPTION = ("Drohnenempfaenger: Halle 6 x 6 m mit Landeplatz auf dem Dach (Start), Landeklammern, Ladearm, Leuchtfeuer, "
               "Auslass auf -x (Port_Out). Bewegte Teile siehe logistics_kit.")
SIZE = 6.2
FOOTPRINT = (6.0, 6.0)
HEIGHT = 4.2
LEVELS = 3
PARTS = ("Landeklammer0", "Landeklammer1", "Landeklammer2", "Landeklammer3", "Ladearm", "Warnleuchte", "Fuellstand", "Zeiger0")
ANCHORS = ("Port_Out", "Start")
NO_PORT = True
RIG = {"gate": 0.0, "clamp": 55.0, "arm": 28.0, "flap": 0.0}


def build(r):
    drone_station(r, False, LEVELS, HEIGHT)


def preview(r, t):
    r.pose({"Landeklammer0": ((1, 0, 0), RIG["clamp"]), "Landeklammer2": ((1, 0, 0), -RIG["clamp"]),
            "Landeklammer1": ((0, 0, 1), -RIG["clamp"]), "Landeklammer3": ((0, 0, 1), RIG["clamp"]),
            "Ladearm": ((-1, 0, 1), RIG["arm"]), "Warnleuchte": (Y, t), "Zeiger0": (Z, -30.0)})
    r.stretch("Fuellstand", 0.6)
