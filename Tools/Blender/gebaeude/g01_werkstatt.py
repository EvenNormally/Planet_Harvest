"""g01 Fahrzeugwerkstatt (Building_Workshop): walk-in assembly hall 14 x 12 m, 5.4 m high.

CONCEPT  A steel hall that shows how it stands: H columns on graphite plinths carry portal frames which run over the roof and
over a glazed monitor; between them hang ribbed steel sheet, factory sashes (real openings, some panes glazed) and sign boards
with pictograms (no text). Lattice masts mark the corners, the gate portal is a heavy steel box with floodlights and beacons,
the pedestrian door carries the gear train of the workshop in its head. Inside everything serves one job: a vehicle is ordered at
the console, its parts rise out of the print field in the floor, the gantry crane carries them over, two arms weld them on the
turntable and a light ring scans the finished machine.

LAYOUT  (Unity space, metres, +z = front with the door, gate in the -x wall, floor at y 0.08)
  bay            x -6.7..1.3, z -4..2       turntable flush in the floor, four corner rails, scan ring parked under the crane
  parts lift     (2.2, -0.4)                print field with a frame on two scissors that fold flat into it
  assembly arms  (-5.35, 2.72), (0.35, -4.58)   outside the long sides of the bay, folded
  back wall      locker, bench with grinder, vice, tool board and printer | gas bottles | crates | shelf with picker
  right side     tool carousel (4.3, -2.6), compressor under the wall fan, power cabinet, hose reel, office desk with clock
  console        (4.5, 0.5)                 desk with hologram table, tilting screen above it
  footpath       z 3.7..5.7                 kept free from the door to the gate corner
  roof           monitor with six vent flaps, fan stacks, exhaust stacks, radar bar, tracking dish, air conditioner, lamp

MATERIALS  steel greys (hull, hull_shade, hull_dark), cast iron (graphite), orange (safety) for everything that moves or warns, petrol for
cabinets, wood for benches, cyan for operating light, warm light for lamps, amber for beacons.

ANIMATIONS  (signal of BuildingRig -> parts)
  Gate      five slats rise as a telescope, three beacons turn
  Door      door leaves, screen tilts towards whoever comes in
  Power     gear train, roof fans, light ring in the floor, compressor wheel, hologram and its ring
  Always    radar bar, second hand of the office clock
  Work      wall fan, grinder, tool carousel, vent flaps of the monitor, rain flaps of the stacks
  Reach     shelf picker, bench printer, hose reel, tracking dish
  Progress  basket of the picker climbs, marker runs along the bar of the screen
  CraneX    bridge, its two drive shafts    CraneZ  trolley, its two axles    Hoist  two telescope stages, rope drum, four claws
  Scan      scan ring    Lift  print frame, four scissor bars    Turn  turntable    Arm0/Arm1 (WeldingArm)  two four-joint arms

Fixed dimensions and the rig contract: Assets/_Game/Buildings/WorkshopLayout.cs. Drawing helpers: g01_formen (closed bodies: sheet with
openings, frames, sections), g01_halle (floor, walls, gate, door), g01_dach, g01_technik (machinery), g01_innen (interior).
"""
import math

from mathutils import Vector

from gebaeude_kit import Y  # noqa: F401
import g01_dach
import g01_halle
import g01_innen
import g01_technik as T
from g01_formen import BAY, FL
from g01_halle import SLATS

NAME = "Building_Workshop"
DESCRIPTION = ("Fahrzeugwerkstatt 14 x 12 m: Stahlhalle mit Segmenttor 6,0 x 3,6 m in der -x-Wand, Schiebetuer 1,4 x 2,6 m vorn, Innenbucht 8 x 6 m "
               "mit Drehteller, Portalkran mit Teleskophub und Greifer, Abtastring, Teilelift auf Scheren, zwei Montagearmen, Regalgreifer, "
               "Werkzeugkarussell, Pult mit Hologramm. Bewegte Teile siehe moving.")
SIZE = 14.0
FOOTPRINT = (14.0, 12.0)
HEIGHT = 5.4
LEVELS = 3
PARTS = ("Abtastring", "Teilelift", "Drehteller", "Kranbruecke", "Krankatze", "Kranhub", "Kranhaken")
NO_PORT = True
ANCHORS = ("Bucht", "Ausgabe", "Kranlast", "Schweissspitze0", "Schweissspitze1")
AO_REACH = 0.8
BUDGET = (99000, 34000, 7900)

SLAT_NAMES = tuple(f"Tor{i}" for i in range(SLATS))
CLEAR = (
    ("bay", (-6.69, FL + 0.03, -3.99), (1.29, 3.6, 1.99), ()),
    ("footpath", (-6.6, FL + 0.03, 3.72), (6.6, 3.6, 5.62), ()),
    ("door", (3.81, FL + 0.03, 5.6), (5.19, 2.59, 6.2), ("Tuer_L", "Tuer_R")),
    ("gate", (-7.2, FL + 0.03, -3.99), (-6.6, 3.59, 1.99), SLAT_NAMES),
    ("way from the path into the bay", (-4.4, FL + 0.03, 1.9), (1.2, 3.6, 3.8), ()),
    ("place in front of the console", (3.55, FL + 0.03, 0.95), (5.45, 2.2, 3.8), ()),
    ("head room", (-6.5, 3.0, -4.0), (1.21, 3.6, 5.6), ()),               # the corner rail of the scan ring stands at x 1.22..1.29
    ("parts field of the lift", (1.45, FL + 0.03, -1.70), (2.95, 3.4, 0.90), ()),
    ("way of the parts from the lift to the bay", (1.32, 0.5, -4.0), (3.10, 3.4, 2.0), ()),
    ("way round the bay behind the lift", (3.15, FL + 0.03, -1.7), (3.5, 2.2, 3.7), ()),
)
# Door and gate have no collider by design; the hologram is light, not a body.
UNCOVERED_OK = ("Tuer_L", "Tuer_R", "Hologramm", "Hologrammring") + SLAT_NAMES

VIEWS = (
    ("vorne", (-13.5, 6.4, 16.5), (-0.3, 2.1, 0.3), 36, (2.6, 0, 7.6, 200)),
    ("tor", (-18.5, 3.6, -1.2), (0, 2.3, -0.6), 36, (-8.3, 0, 3.4, 250)),
    ("hinten", (14.5, 7.2, -14.5), (0.2, 2.0, -0.2), 36, (4.0, 0, -8.0, 20)),
    ("rechts", (16.5, 4.2, 3.5), (0, 2.2, -0.4), 36, (8.4, 0, 2.6, 80)),
    ("tuer", (1.2, 2.6, 12.5), (4.2, 2.5, 6), 40, (3.2, 0, 7.4, 170)),
    ("dach", (-9.5, 14.5, 11), (0.2, 4.2, 0), 38, None),
    ("innen_tuer", (4.6, 1.75, 5.6), (-2.2, 1.45, -2.6), 72, (-4.6, FL, 3.6, 120)),
    ("innen_bucht", (2.3, 1.9, 3.4), (-5.2, 1.5, -2.4), 72, None),
    ("innen_pult", (2.0, 1.8, 4.6), (5.6, 1.35, -1.2), 66, (4.5, FL, 1.9, 180)),
    ("innen_hinten", (-5.6, 1.8, 3.9), (1.6, 1.5, -4.8), 70, None),
)


# ------------------------------------------------------------------ poses for renders and audit
def stand(b, values, arms=(), seconds=1.0):
    """Poses the model for signal values plus the two arms: arms = ((number, tip in hall space, weight), ...)."""
    b.signals(values, seconds)
    turn, shift = {}, {}
    for name, m in b.motion.items():
        v = values.get(m["signal"], 0.0)
        if m["move"] == "Slide":
            shift[name] = tuple(c * m["amount"] * v for c in m["axis"])
        else:
            turn[name] = (tuple(m["axis"]), m["amount"] * v * (seconds if m["move"] == "Spin" else 1.0))
    for i, tip, weight in arms:
        turn.update(T.solve(i, tip, weight))
    b.pose(turn)
    b.slide(shift)


def pose(name, values, arms=(), seconds=1.0):
    def take(b):
        stand(b, values, arms, seconds)
    take.__name__ = name
    return take


def crane_poses():
    out = []
    for i in range(6):
        for z in (-1, 0, 1):
            for h in (0, 1):
                out.append(pose(f"crane x {i / 5:.1f} z {z} hoist {h}", {"craneX": i / 5, "craneZ": z, "hoist": h}))
    for h in (0.25, 0.5, 0.75):
        out.append(pose(f"hoist {h}", {"craneX": 0.4, "craneZ": 0.3, "hoist": h}))
    return tuple(out)


def tips(i):
    """Working points of an arm over the vehicle in the bay: near, middle, far, high and low."""
    x, _, z = T.ARMS[i]["foot"]
    s = 1 if z < BAY[1] else -1
    cx = BAY[0]
    return ((cx, 1.0, BAY[1]), (cx, 2.6, BAY[1]), (cx, 0.4, BAY[1] - s * 1.3), (x, 1.2, BAY[1] - s * 0.8), (x + T.ARMS[i]["side"] * 4.5, 1.6, BAY[1] - s * 1.0),
            (x - T.ARMS[i]["side"] * 0.8, 1.0, BAY[1] - s * 1.0))


def arm_poses():
    out = []
    for i in (0, 1):
        for k, tip in enumerate(tips(i)):
            for w in (0.2, 0.4, 0.6, 0.8, 1.0):
                out.append(pose(f"arm {i} point {k} weight {w}", {}, ((i, tip, w),)))
    return tuple(out)


BUILD = {"power": 1, "working": 1, "swing": 0.5, "progress": 0.55}
AUDIT_GROUPS = (
    {"name": "crane over its whole way", "parts": ("Kranbruecke", "Krankatze", "Kranhub", "Kranhaken", "Kranwelle0", "Kranwelle1", "Katzwelle0", "Katzwelle1", "Seiltrommel",
                                              "Greifklaue0", "Greifklaue1", "Greifklaue2", "Greifklaue3"), "poses": crane_poses()},
    {"name": "arms from folded to stretched", "parts": tuple(f"{n}{i}" for n in ("Schweissarm", "Oberarm", "Unterarm", "Werkzeugkopf") for i in (0, 1)), "poses": arm_poses()},
    {"name": "parts lift on its scissors", "parts": ("Teilelift", "Scherenarm0", "Scherenarm1", "Scherenarm2", "Scherenarm3"),
     "poses": tuple(pose(f"lift {k / 8:.2f}", {"lift": k / 8}) for k in range(1, 9))},
    {"name": "scan ring under the parked crane", "parts": ("Abtastring",), "poses": tuple(pose(f"scan {k / 6:.2f}", {"scan": k / 6}) for k in range(1, 7))},
    {"name": "gate and door", "parts": SLAT_NAMES + ("Tuer_L", "Tuer_R", "Schirm"),
     "poses": tuple(pose(f"gate and door {k / 4}", {"gate": k / 4, "door": k / 4}) for k in range(1, 5))},
    {"name": "shelf picker", "parts": ("Regalgreifer", "Regalkorb"),
     "poses": tuple(pose(f"picker {s} {q}", {"swing": s, "progress": q}) for s in (-1, 0, 1) for q in (0, 0.5, 1))},
    {"name": "tracking dish", "parts": ("Antenne", "Antennenschuessel"), "poses": tuple(pose(f"dish {s}", {"swing": s}) for s in (-1, -0.5, 0.5, 1))},
    {"name": "building", "poses": (pose("lift up, crane over it, arms working", {**BUILD, "lift": 1, "craneX": 0, "craneZ": 0.5, "hoist": 0.6},
                                        ((0, tips(0)[1], 1), (1, tips(1)[0], 1))),
                                   pose("crane over the bay, turntable half way", {**BUILD, "craneX": 0.6, "craneZ": 0, "hoist": 0.35, "turn": 0.5}, ((0, tips(0)[3], 1), (1, tips(1)[3], 1))))},
)
AUDIT_MOVES = (("Krankatze", "slide", (0, 0, 1), -T.CRANE_Z, T.CRANE_Z), ("Drehteller", "turn", (0, 1, 0), -90, 90))
AUDIT_ALLOW = ()


def shell_colliders(r):
    box = r.collider
    box("Wand_Rueck", (0, 2.25, -5.85), (14, 4.5, 0.3))
    box("Wand_Rechts", (6.85, 2.25, 0), (0.3, 4.5, 11.4))
    box("Wand_VornL", (-1.6, 2.25, 5.85), (10.8, 4.5, 0.3))
    box("Wand_VornR", (6.1, 2.25, 5.85), (1.8, 4.5, 0.3))
    box("Wand_Tuersturz", (4.5, 3.55, 5.85), (1.4, 1.9, 0.3))
    box("Wand_LinksA", (-6.85, 2.25, -4.85), (0.3, 4.5, 1.7))
    box("Wand_LinksB", (-6.85, 2.25, 3.85), (0.3, 4.5, 3.7))
    box("Wand_Torsturz", (-6.85, 4.05, -1.0), (0.3, 0.9, 6.0))
    box("Dach", (0, 4.7, 0), (14, 0.4, 12))
    box("Oberlicht", (-2.4, 5.12, -1.0), (7.2, 0.5, 4.0))
    box("Boden", (0, -0.46, 0), (14, 1.08, 12))


def furniture_colliders(r):
    box = r.collider
    for i, (x, z) in enumerate(T.POSTS):
        box(f"Schiene{i}", (x, 2.2, z), (0.14, 4.4, 0.14))
    box("Schrank", (-5.95, 1.2, -5.33), (1.24, 2.4, 0.64))
    box("Werkbank", (-3.14, 0.82, -5.26), (4.24, 1.64, 0.76))
    box("Gasflaschen", (-0.24, 0.8, -5.42), (1.0, 1.6, 0.44))
    box("Kisten", (1.82, 0.42, -5.28), (0.98, 0.84, 0.66))
    box("Feuerloescher", (1.80, 1.30, -5.62), (0.34, 0.7, 0.24))
    box("Regal", (4.6, 1.3, -5.15), (3.76, 2.6, 0.92))
    box("Karussell", (4.30, 0.95, -2.60), (1.24, 1.8, 1.24))
    box("Kompressor", (6.26, 0.78, -3.70), (0.66, 1.56, 1.66))
    box("Schaltschrank", (6.41, 1.04, -2.00), (0.52, 2.08, 1.0))
    box("Schlauch", (6.42, 1.75, -0.75), (0.5, 1.7, 0.8))
    box("Pult", (4.5, 0.60, 0.50), (1.94, 1.2, 0.68))
    box("Pultschirm", (4.5, 2.55, 0.25), (1.84, 0.7, 0.3))
    box("Schreibtisch", (6.28, 0.68, 2.66), (0.76, 1.36, 1.92))
    box("Faesser", (-6.32, 0.52, 2.95), (0.62, 1.04, 1.26))
    box("Arm0", (-5.24, 1.05, 2.72), (1.30, 2.1, 0.76))
    box("Arm1", (0.24, 1.05, -4.58), (1.30, 2.1, 0.76))
    box("Lueftung", (4.6, 5.05, -4.25), (3.94, 0.4, 1.64))
    box("Klima", (3.55, 5.05, 3.05), (1.8, 0.5, 1.2))


def build(r):
    floor = g01_halle.floor(r)
    hall = g01_halle.walls(r)
    g01_halle.gate(r, hall)
    g01_halle.door_leaves(r, hall)
    g01_halle.wall_fan(r, hall)
    g01_halle.gears(r, hall)
    g01_halle.level_marks(r, hall)
    roof = g01_dach.roof(r)
    g01_dach.flaps(r, roof)
    inside = g01_innen.interior(r)
    if r.lod < 2:
        T.bay_frame(r, inside)
    g01_halle.beacon(r, roof, "Warnleuchte2", (1.95, 4.50, 2.95), -1)
    T.scan_ring(r, hall)
    T.crane(r, hall)
    T.lift(r, floor, hall)
    for i in (0, 1):
        T.arm(r, i, inside)
    g01_innen.console(r, floor)
    if r.lod == 0:
        shell_colliders(r)
        furniture_colliders(r)
