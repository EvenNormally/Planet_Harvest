"""g05 Drohnenhangar (Building_Hangar): 6 x 6 m grid building, 3.1 m tall, home of the work drones (TowDrone).

Concept. A small armoured silo for flying machines: a low hall of worn dark steel, held by four leaning corner pylons whose heads
stand over the roof like the towers of a fort. Between them two sloped housings swallow the roof leaves. Over the service door
a gable carries the rotor of a drone, so the building is known from afar. Orange marks what moves or holds, cyan what has power.

    silhouette   corner heads with beacon, radar, wind vane and aerial · leaf housings left and right · rotor gable in front
    front        service door with lock room and a window into the launch well, status lamp left, desk with screen right
    sides        flywheel stores (the energy for the charging arms) between buttresses, louvres, maintenance hatches
    back         battery rack, two fans, charger box, ladder to the roof

Launch well, 3.3 x 3.3 m. The platform rests at 0.62 m and rises 1.88 m on four turning spindles until it is level with the roof
(2.50 m). A trough in its middle takes the hook of the drone. A docked drone stands with its centre 1.2 m above the platform.

    movement                                                      signal (BuildingRig)
    Tuer_L/R           service door opens                         Door      a player within 6 m
    LukeL/R0, 1        two stage roof leaves slide away           Gate      a drone starts, lands or stands on the pad
    Hebebuehne         platform rises, Hubspindel0..3 turn        Gate      same answer speed, one turn per 0.2 m
    Leitlicht0..3      light runs from the rim to the pad         Gate      bob with a phase step from ring to ring
    Rundumleuchte      beacon turns                               Gate
    Klammer0..3        clamps tip over the runners                Work      a drone stands on the pad and the hangar has power
    Tankarm, -duese    charging arms swing in, plugs push out     Work      (they let go as soon as the drone lifts off)
    Ladespule0, 1      flywheel stores turn                       Power
    Luefter0, 1        fans                                       Power
    Radar, Windfahne, Anemometer                                  Always

Unity space, metres, +z = front. Kept from the older models: anchors Start, Bedienpult, Landeplatz, Andockpunkt, status lamp,
level marks, colliders, lift 1.88 m, leaf 0.85 m, all part names. Geometry: g05_halle, g05_schacht, g05_dach; helpers: g05_formen.
"""
import g05_dach as D
import g05_formen as F
import g05_halle as H
import g05_schacht as S

NAME = "Building_Hangar"
DESCRIPTION = ("Drohnenhangar 6 x 6 m: Panzerhalle mit vier Eckpylonen, Startschacht 3,3 x 3,3 m mit Hebebuehne auf vier Hubspindeln, "
               "zweistufige Dachluken in seitlichen Gehaeusen, zwei Ladearme, vier Fussklammern, Lauflichter, Rundumleuchte, Radar, "
               "Windfahne, Schwungradspeicher, Batterieregal, Leiter. Bewegte Teile siehe moving.")
SIZE = 6.0
FOOTPRINT = (6.0, 6.0)
HEIGHT = 3.1
LEVELS = 3
PARTS = ()
NO_PORT = True
ANCHORS = ("Start",)
AO_REACH = 0.4
BUDGET = (44000, 15400, 3520)

CLAMPS = tuple(f"Klammer{i}" for i in range(4))
RAISED = S.PAD_REST + S.LIFT
# TowDrone (2.279 x 1.606 x 2.079 m, radius 1.43, soles 1.2 m below its centre) + 10 %: radius 1.57 at the ducts, top 0.6 above.
CLEAR = (
    ("lift path, x band", (-1.57, S.PAD_REST + 0.03, -1.20), (1.57, D.LOW[0] - 0.01, 1.20), ("Hebebuehne",) + CLAMPS),
    ("lift path, z band", (-1.20, S.PAD_REST + 0.03, -1.57), (1.20, D.LOW[0] - 0.01, 1.57), ("Hebebuehne",) + CLAMPS),
    ("drone over the roof, x band", (-1.62, 2.72, -1.20), (1.62, RAISED + 1.8, 1.20), ()),
    ("drone over the roof, z band", (-1.20, 2.74, -1.62), (1.20, RAISED + 1.8, 1.62), ()),
    ("way through the door", (-0.58, 0.33, 2.62), (0.58, 1.98, 2.95), ()),
    ("player at the desk", (1.70, 0.02, 2.95), (2.50, 1.9, 3.85), ()),
)
UNCOVERED_OK = ()

GATE = ("LukeL0", "LukeL1", "LukeR0", "LukeR1", "Hebebuehne", "Rundumleuchte") + tuple(f"{n}{i}" for n in ("Leitlicht", "Hubspindel") for i in range(4))
AUDIT_GROUPS = (
    {"name": "roof opens before the platform", "parts": GATE,
     "poses": tuple({"name": f"leaves {a}, platform {c}", "slides": {**{n: ((-1 if "L" in n[4] else 1) * D.LEAF * a, 0, 0) for n in GATE[:4]}, "Hebebuehne": (0, S.LIFT * c, 0)}}
                    for a, c in ((0.3, 0.1), (0.6, 0.25), (0.85, 0.5), (0.97, 0.75), (1, 0.9), (1, 1)))},
    {"name": "drone docked", "poses": tuple({"name": f"docked {w}", "signals": {"power": 1, "gate": 1, "working": w, "door": w, "always": 1}, "seconds": 0.4 + w}
                                            for w in (0.25, 0.5, 0.75, 1))},
)
AUDIT_ALLOW = ()

VIEWS = (
    ("vorne", (-7.4, 4.6, 9.4), (0.0, 1.35, 0.2), 36, (-0.9, 0, 3.7, 200)),
    ("hinten", (7.6, 4.6, -9.0), (0.0, 1.35, 0.0), 36, (3.6, 0, -2.6, 30)),
    ("oben", (-4.2, 11.0, 6.2), (0.0, 1.9, 0.0), 38, (-2.2, 0, 3.7, 200)),
    ("links", (-10.0, 2.2, 0.8), (0, 1.4, 0), 36, (-3.6, 0, 1.6, 250)),
    ("pult", (3.6, 2.0, 6.4), (1.2, 1.3, 2.0), 42, (0.6, 0, 3.7, 170)),
)
WORK_VIEWS = (
    ("vorne", (-6.4, 5.4, 8.8), (0.1, 1.7, 0.2), 38, (-0.9, 0, 3.7, 200)),
    ("oben", (-4.2, 11.0, 6.2), (0.0, 1.9, 0.0), 38, None),
    ("feld", (-3.2, 5.2, 3.8), (0.1, 2.4, -0.1), 48, None),
    ("tuer", (-0.7, 1.7, 5.6), (0.1, 1.3, 1.8), 40, None),
)
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "always": 1}
WORK_SECONDS = 1.3


def build(r):
    H.plinth(r)
    hall = H.walls(r)
    H.desk(r)
    pit = S.well(r, hall)
    S.platform(r, pit)
    roof = D.build(r, hall)
    r.anchor("Start", (0, 2.7, 0), roof)
    r.anchor("Andockpunkt", (0, RAISED + 1.2, 0), roof)
    colliders(r)


def colliders(r):
    # unchanged proxies of the older models
    r.collider("Kuppel", (0, 1.2, 0), (5.0, 2.4, 5.0))
    r.collider("Sockel", (0, 0.25, 0), (5.7, 0.5, 5.7))
    r.collider("Pult", (2.1, 0.65, 2.55), (0.9, 1.3, 0.6))
    r.collider("Akkus", (0, 1.15, -2.68), (3.9, 1.7, 0.36))
    r.collider("Lampe", (-2.1, 1.85, 2.5), (0.4, 0.66, 0.4))
    r.collider("Pultschirm", (2.18, 1.62, 2.64), (0.78, 0.62, 0.24))
    # new: the roof deck (feet used to sink 12 cm into it), housings, corner heads and the gable
    r.collider("Dach", (0, 2.46, 0), (4.92, 0.12, 4.92))
    for s, tag in ((-1, "L"), (1, "R")):
        r.collider(f"Gehaeuse_{tag}", (s * 2.19, 2.70, 0), (1.04, 0.40, 3.72))
        for t, end in ((-1, "H"), (1, "V")):
            r.collider(f"Kopf_{tag}{end}", (s * D.HEAD, 2.66, t * D.HEAD), (0.58, 0.28, 0.58))
    r.collider("Giebel", (0, 2.79, 2.40), (1.68, 0.54, 0.16))
