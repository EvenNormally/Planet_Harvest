"""g14 Drohnensender (Building_DroneSender): 6 x 6 m, 4.2 m tall. Courier drones are loaded here, in plain view.

Concept. An open, low drone yard instead of a tower: the goods arrive as a beam high on the buffer tank, run down the tank, along
the pipe on the ground to the slewing column and through the arm into the crate the drone holds. Orange is the colour of the
sender; the receiver (g15) is the same yard in green with the flow turned round.

    part                              purpose                                                     moved by
    deck with steps (anchor Start)    the drone stands at eye level, one can walk up to it
    Landeklammer0..3                  forks that hold the feet while loading                      LogisticsRig, docked (90 degrees)
    tank, Fuellstand                  takes what arrives at the port, strip of light = level      LogisticsRig, fill
    Einlasslinse (anchor Port_In)     mouth of the beam chain, turns while goods arrive           Work
    pipe                              carries the goods from the tank to the arm
    Ladearm (anchor Kupplung)         slews to the crate and fills it                             LogisticsRig, docked (50 degrees)
    Strom                             light in the mouths of the coupling: goods are running      LogisticsRig, flow
    mast: Warnleuchte                 warns while a drone is near or docked                       LogisticsRig
          Statuslampe, approach light state of the station, where to fly to
          Stufe1..3                   number of drones of this level; Stufe2 and Stufe3 carry the
                                      perches (anchors Warte1, Warte2) of the drones that wait
    Landelicht0..3                    edge lights of the deck, sunk without power                 Power
    desk (anchor Bedienpult)          opens the device window

Drawing, measures and the rig contract (arm pivot and angle, Kupplung, Warte1/2, clamps): g14_station; helpers: g05_formen.
"""
import g14_station as S
from g14_station import (AUDIT_GROUPS, AUDIT_MOVES, CLEAR, RIG, UNCOVERED_OK, VIEWS, WORK, WORK_SECONDS, WORK_VIEWS)  # noqa: F401

NAME = "Building_DroneSender"
DESCRIPTION = ("Drohnensender 6 x 6 m: offener, niedriger Drohnenhof. Landedeck mit Tritten (Start), vier Fussklammern (Landeklammer0..3), "
               "Puffertank mit Schaurohr (Fuellstand) und Einlasslinse auf -x (Port_In), Leitung zum Ladearm (Ladearm, Kupplung), Leitmast mit "
               "Warnleuchte, Statuslampe und zwei Warteplaetzen (Warte1/2 an Stufe2/3), Pult. Code-Teile siehe logistics_rig, uebrige moving.")
SIZE = 6.2
FOOTPRINT = (6.0, 6.0)
HEIGHT = 4.2
LEVELS = 3
PARTS = S.CODED
ANCHORS = ("Port_In", "Start", "Kupplung", "Warte1", "Warte2")
NO_PORT = True
AO_REACH = 0.35
BUDGET = (34000, 11900, 2720)
AUDIT_ALLOW = ()


def build(r):
    S.yard_station(r, S.SEND, "Port_In", (-2.9, 2.2, 0), "Einlasslinse", "inlet lens turns while chains deliver")
