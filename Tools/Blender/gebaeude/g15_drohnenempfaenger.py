"""g15 Drohnenempfaenger (Building_DroneReceiver): 6 x 6 m hall with a landing pad on its roof (ENTSCHEIDUNGEN.md #240).

Unity space, metres, +z = operating side. Replaces Tools/Blender/logistics/l04_drohnenempfaenger (same file name, footprint,
anchors, code-driven parts). Courier drones unload over the pad (anchor "Start"); the store hands out to chains through the
outlet lens on the -x wall (Linse0, Port_Out). The station itself is g14_drohnensender.build_station (receiver colours,
outlet instead of the inlet lens); see there for the parts and the code-driven rows.
"""
import g14_drohnensender as S
from g14_drohnensender import (AO_REACH, FOOTPRINT, HEIGHT, LEVELS, RIG, SIZE, UNCOVERED_OK, WORK, WORK_SECONDS,  # noqa: F401
                               logistics_pose, CLASH_OUTLETS)

NAME = "Building_DroneReceiver"
DESCRIPTION = ("Drohnenempfaenger 6 x 6 m: Halle mit Landeplatz auf dem Dach (Start), vier Andockfuehrungen (Landeklammer0..3), "
               "Ladearm, Hubstrahllinse, Lauflichtring, Landelichter, Leuchtfeuer, Radar, Windsack, Antenne, Auslass mit Strahllinse "
               "auf -x (Port_Out), Pult mit Hologramm. Bewegte Teile siehe moving, Code-Teile siehe logistics_rig.")
PARTS = S.PARTS
ANCHORS = ("Port_Out", "Start")
NO_PORT = False

CLEAR = (
    ("docked drone over the pad", (-1.3, 3.56, -1.3), (1.3, 4.6, 1.3), ()),
    ("beam out of the outlet", (-3.0, 0.9, -0.08), (-2.8, 1.1, 0.08), ()),
)
VIEWS = (
    ("vorne", (-7.6, 5.0, 9.4), (0.0, 2.0, 0.3), 36, (0.4, 0, 3.6, 200)),
    ("hinten", (8.4, 5.6, -8.8), (0.0, 2.0, -0.2), 36, (-3.4, 0, -3.0, 30)),
    ("oben", (-3.4, 14.5, 6.0), (0.0, 2.0, 0.0), 40, None),
    ("nah", (-6.2, 2.6, 2.4), (-2.6, 1.3, 0.0), 40, None),
    ("seite", (-9.6, 3.2, 2.0), (0.0, 2.0, 0.0), 34, (-3.5, 0, 1.6, 100)),
)
WORK_VIEWS = S.WORK_VIEWS


def build(r):
    S.build_station(r, True)
