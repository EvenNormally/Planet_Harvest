"""f04 bucket wheel excavator (BucketWheelDrill, VehicleKind.BucketWheel), modelled from scratch after real open-cast machines.

Silhouette   A long lattice boom that ends in a fork with the open, spoked wheel; a tall A-shaped tower over the boom hinge; tie rods
             from its head to a counter jib whose ballast hangs free behind the machine; four separate crawler units on a spider.
             Side view: wheel - boom with king frame - tower - tie rods - ballast. From behind and above (the game's camera) one looks
             between the tower legs into the open bunker.
Materials    Art bible "Stahlflut": bare and dark steel (hull_dark, graphite, iron), few light plates (hull), orange (safety) only on
             joints, edges, lips and bearings, cyan working lights, amber and red signal lights, warning stripes at front and tail.
             Vertex colours of the kit only.
Files        f04_werk (drawing helpers), f04_fahrwerk (undercarriage), f04_oberbau (superstructure), f04_ausleger (boom, wheel),
             f04_details (close-up details, level 0 only).

Animations and their signals (VehicleRig; "code" = BucketWheelRig)
  code       Oberbau slews, Ausleger luffs, Schaufelrad turns.
  code (new) Hubzylinder_L/R (tower head) and Hubstange_L/R (king frame) point at each other's pivot while the boom luffs: RIG["aim"].
  Speed      Kettenrad, Leitrad, Laufrad, Stuetzrolle roll; Kabeltrommel pays out; Antenne0 bends back.
  Pivot      Raupe_L/R steer into the curve, Raupe_HL/HR out of it; the wheels run against each other when it turns on the spot.
  Travel0-7  Raupe_* rock and slide on the ball of their post (front and rear end of L, R, HL, HR); code aims the struts Federbein0-7.
  Dig        Pratze_* press down (1 cm above y 0), Schwenkritzel turn, Bandtrommel0/1 and Radantrieb run, Ruettelschurre shakes the ore into
             the bunker, louvres open, fans run up, rain caps flutter, wiper, work lights and beacons sweep, transfer coil spins.
  Load       Fuellung rises in the bunker, Fuellzeiger climbs on the gauge at the rear.
  Unload     Bunkerschieber opens, Abwurfausleger swings out over the tail, its drum and chute run.
  Ridden     Radar, fans, beacons, louvres idle. Parked: Kabinentuer opens over the landing.
  Stage      1 Schwenkantrieb (two large slew drives), 2 Zusatzbunker (raised hopper), 3 Grossrad (long lips, coarse teeth), 4 Strahlwerfer
             with Strahlspule (transfer beam).

Contract   (Vehicles/BucketWheelRig.cs, VehicleBay.cs, Tests BucketWheelModelTests) Unterwagen (pivot = vehicle origin), Oberbau (on the slew
           axis), Ausleger (boom hinge), Schaufelrad (hub, 16 m in front of the slew axis), BW_Seat (rider's feet), BW_Cam (camera pivot).
           Unity space, metres, z = driving direction, ground = y 0. Chain parts keep the names of the track contract in robot_kit.py; the
           front units carry L and R, the rear ones HL and HR.
"""
import f04_ausleger as BOOM
import f04_details as MORE
import f04_fahrwerk as BASE
import f04_oberbau as TOP
import f04_werk as W
from f04_werk import V, Vector, math
from mathutils import Quaternion

NAME = "BucketWheelDrill"
CATEGORY = "Machines"
DESCRIPTION = ("Schaufelradbagger: vier lenkbare Raupen an Spinnenarmen, auf Kugelzapfen pendelnd mit je zwei Hydraulikfederbeinen, Pratzen, Kabeltrommel; drehbarer Oberbau mit Abspannturm, offenem Bunker, "
               "Maschinen- und Schalthaus, begehbarer Kabine, Gegenausleger mit Ballast und Abwurfausleger; Gitterausleger mit Band, Spannbock und "
               "Hubzylindern, offenes Speichenrad mit zwoelf Schaufeln in der Gabel. Pivot = Boden unter der Drehachse.")
SIZE = 30.0
OLD_SIZE = (10.6, 15.05, 29.76)
BUDGET = (105000, 36700, 8400)
# The sprung machine: some 1000 t on eight long struts, slow and well damped, it hardly leans.
SUSPENSION = dict(frequency=0.7, damping=0.75, heave=0.07, pitch=0.8, roll=0.7, dive=0.4, lean=0.3)
AO_REACH = 0.9
UNIT = ("Raupe_", "Kettenrad_", "Leitrad_", "Laufrad_", "Stuetzrolle_", "KetteUnten_", "KetteOben_", "KetteVorn_", "KetteHinten_")
PARTS = ("Unterwagen", "Oberbau", "Ausleger", "Schaufelrad", "Statusleuchte", "Schwenkantrieb", "Zusatzbunker", "Grossrad", "Strahlwerfer", "Strahlspule",
         "Kabeltrommel", "Kabinentuer", "Wischer", "Radar", "Antenne0", "Abwurfausleger", "Abwurfrutsche", "Radantrieb", "Bandtrommel0", "Bandtrommel1",
         "Hubzylinder_L", "Hubzylinder_R", "Hubstange_L", "Hubstange_R", "Fuellung") + \
    tuple(f"Luefter{i}" for i in range(3)) + tuple(f"Lamelle{i}" for i in range(6)) + tuple(f"Warnleuchte{i}" for i in range(4)) + \
    tuple("Pratze_" + k for k in BASE.JACKS) + tuple(n + t for t in ("L", "R", "HL", "HR") for n in ("Raupe_", "Kettenrad_", "Leitrad_"))
ANCHORS = ("BW_Seat", "BW_Cam", "Radnabe")

# Room the rider needs (local to the seat anchor, facing +z): (half width, y0, y1, z0, z1) of torso with head and arms, of the legs
# standing or half seated. Checked against the finished cab on every build.
FIGURE = ((0.45, 0.66, 1.95, -0.36, 0.30), (0.30, 0.02, 0.97, -0.22, 0.78))


def figure_check(r):
    bad = []
    for w, y0, y1, z0, z1 in FIGURE:
        pts = [TOP.SEAT + Vector((x, y, z)) for x in (-w, w) for y in (y0, y1) for z in (z0, z1)]
        faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        bad += W.clear_check(r, pts, faces, ("Rumpf", "Oberbau", "Kabinentuer", "Wischer", "Suchscheinwerfer0", "Suchscheinwerfer1", "Warnleuchte1"), "rider")
    print("[f04] rider in the cab:", "; ".join(bad) if bad else "clear of cab, controls and door")
    if bad:
        raise SystemExit("[f04] the rider does not fit")


def build(r):
    u = BASE.build(r)
    ob, h = TOP.build(r, u)
    a, w = BOOM.build(r, ob, h)
    TOP.slew_stage(r, ob)
    TOP.bunker_stage(r, h)
    BOOM.big_wheel(r, w)
    TOP.beam_stage(r, h)
    MORE.build(r, u, ob, h, a, w)
    r.anchor("BW_Seat", TOP.SEAT, ob)
    r.anchor("BW_Cam", TOP.CAM, ob)
    r.anchor("Radnabe", TOP.HUB, w)
    if r.lod == 0:
        figure_check(r)


# ====================================================================== poses, checks, pictures
def luff(degrees):
    """Turns of boom and luffing cylinders; + lowers the wheel."""
    out = {"Ausleger": degrees}
    for t in "LR":
        out["Hubzylinder_" + t], out["Hubstange_" + t] = BOOM.luff_angles(degrees)
    return out


FULL_OUT = -BASE.OUT / BASE.IN              # signal of a chain end that hangs out all the way


def gear(tag, e, steer, travel):
    """(turn, slide) of a crawler unit from the signals of its two stations, as the rows of the game add them up."""
    front, rear = travel.get(tag, (0.0, 0.0)) if isinstance(travel, dict) else travel
    q = Quaternion((0, 1, 0), math.radians(e * steer)) @ Quaternion((1, 0, 0), math.radians(BASE.ROCK * (rear - front)))
    axis, angle = q.to_axis_angle()
    return (tuple(axis) if angle else (1, 0, 0), math.degrees(angle)), (0, BASE.LIFT * (front + rear), 0)


def posed(slew=0.0, lift=0.0, wheel=0.0, steer=0.0, jacks=False, dig=False, load=0.0, unload=0.0, door=0.0, travel=(0.0, 0.0), body=0.0):
    """travel = signals (front, rear) of all units or {unit: (front, rear)}; body = height of the sprung machine."""
    turns = {"Oberbau": slew, **luff(lift), "Schaufelrad": wheel, "Kabinentuer": door, "Abwurfausleger": 20 * unload}
    slides = {"Unterwagen": (0, body, 0)}
    for t, _, e in BASE.UNITS:
        turns["Raupe_" + t], slides["Raupe_" + t] = gear(t, e, steer, travel)
    slides |= {"Fuellung": (0, TOP.FILL * load, 0), "Fuellzeiger": (0, 1.2 * load, 0), "Bunkerschieber": (0, 0.62 * unload, 0)}
    if jacks:
        slides.update({"Pratze_" + k: (0, -BASE.JACK_DROP, 0) for k in BASE.JACKS})
    if dig:
        turns.update({f"Lamelle{i}": -60 for i in range(6)})
        turns.update({"Auspuffklappe0": -52, "Auspuffklappe1": -46, "Wischer": 30, "Suchscheinwerfer0": -14, "Suchscheinwerfer1": 14})
    return dict(turns=turns, slides=slides)


POSES = {
    "graben": posed(slew=26, lift=3, wheel=14, jacks=True, dig=True, load=0.75),
    "graben_hoch": posed(slew=-50, lift=-24, wheel=9, jacks=True, dig=True, load=1.0),
    "geparkt": posed(door=80, load=0.3),
    "abladen": posed(unload=1.0, load=0.5),
    "lenken": posed(steer=10, lift=-20),
    "links_tief": posed(slew=-50, lift=20, wheel=15),
    "rechts_tief": posed(slew=50, lift=20, wheel=15),
    "links_hoch": posed(slew=-50, lift=-30, wheel=15),
    "rechts_hoch": posed(slew=50, lift=-30, wheel=15),
    "tief": posed(lift=30),
    "tief_schraeg": posed(slew=13, lift=30, jacks=True),
    "kette": dict(turns={n + t: 15 for t in ("L", "R", "HL", "HR") for n in ("KetteVorn_", "KetteHinten_")},
                  slides={n + t: (0, 0, d * 0.18) for t in ("L", "R", "HL", "HR") for n, d in (("KetteUnten_", -1), ("KetteOben_", 1))}),
    "hoch": posed(lift=-30),
    "lenken_l": posed(steer=10, jacks=True, slew=50, lift=20),
    "lenken_r": posed(steer=-10, jacks=True, slew=-50, lift=20),
    # suspension: all ends pushed in / hanging out (the machine sinks or rises, the chains stay on the ground), one unit climbing,
    # every unit rocked as far as it goes, neighbours against each other
    "feder_ein": posed(travel=(1, 1), body=-BASE.IN),
    "feder_aus": posed(travel=(FULL_OUT, FULL_OUT), body=BASE.OUT),
    "feder_gemischt": posed(travel={"L": (1, 0.25)}),
    "feder_wippe": posed(travel={"L": (1, FULL_OUT), "R": (FULL_OUT, 1), "HL": (FULL_OUT, 1), "HR": (1, FULL_OUT)}, body=BASE.OUT),
}
# All the way round, boom down and up. The cab stands on the right side only, so both directions count.
ROUND = {}
for _tag, _slew in (("90", 90), ("-90", -90), ("135", 135), ("-135", -135), ("180", 180)):
    ROUND[f"rund_{_tag}_tief"] = posed(slew=_slew, lift=30, wheel=15, jacks=True)
    ROUND[f"rund_{_tag}_hoch"] = posed(slew=_slew, lift=-30, wheel=15, steer=10, unload=1.0)
POSES.update(ROUND)


POSES.update({f"drehung_{a}": posed(slew=a, lift=3, wheel=14, jacks=True, dig=True, load=0.75) for a in (0, 90, 180)})


def rider_view(pose):
    """The same pose seen from the cab: the undercarriage turns back by the slew, so cab and figure stay where they are."""
    turns = dict(pose["turns"])
    turns["Unterwagen"] = ((0, 1, 0), -turns["Oberbau"])
    return dict(pose, turns=turns)


POSES.update({"fahrer" + k[4:]: rider_view(p) for k, p in ROUND.items()})
# The whole turn in small steps with everything on the undercarriage that moves, for the audit only.
SWEEP = tuple(dict(posed(slew=a, lift=lift, wheel=15, steer=steer, jacks=lift > 0, unload=float(lift < 0), travel=(1, 1) if lift else (0, 0)), name=f"slew {a} luff {lift} steer {steer}")
              for a in range(-180, 180, 15) for lift in (30, 0, -30) for steer in (-10, 10))
# The crawler units through their whole travel while they steer: struts, forks, posts, jacks, ladders, neighbours.
_ENDS = ((1, 1), (FULL_OUT, FULL_OUT), (1, FULL_OUT), (FULL_OUT, 1), (1, 0), (0, 1), (0.5, 0.5))
TRAVELS = tuple(dict(posed(steer=steer, jacks=jacks, travel={"L": (f, b), "R": (f, b), "HL": other, "HR": other}), name=f"travel {f:.2f} {b:.2f} rear {other[0]:.2f} {other[1]:.2f} steer {steer}")
                for f, b in _ENDS for other in ((f, b), (b, f)) for steer, jacks in ((-10, True), (0, False), (10, True)))
_LUFF = ("Ausleger", "Schaufelrad", "Hubstange_L", "Hubstange_R", "Radantrieb", "Bandtrommel0", "Foerdergurt")
_STILL = ("Unterwagen", "Oberbau", "Rumpf", "Ruettelschurre", "Kabinentuer", "Suchscheinwerfer0", "Abwurfausleger") + tuple("Raupe_" + t for t, _, _ in BASE.UNITS) + \
    tuple("Pratze_" + k for k in BASE.JACKS)
_TAIL = ("Oberbau", "Rumpf", "Abwurfausleger", "Abwurfrutsche", "Schwenkantrieb", "Schwenkritzel0", "Schwenkritzel1")
CLEAR = [(pose, part, _STILL) for pose in ("links_tief", "rechts_tief", "links_hoch", "rechts_hoch", "tief", "hoch", "lenken_l", "lenken_r") + tuple(ROUND) for part in _LUFF] + \
        [(pose, part, ("Unterwagen", "Kabeltrommel", "Pratze_HL", "Pratze_HR", "Pratze_VL", "Pratze_VR", "Raupe_L", "Raupe_R", "Raupe_HL", "Raupe_HR", "KetteOben_L", "KetteOben_HR"))
         for pose in ("links_tief", "rechts_tief", "lenken_l", "lenken_r") + tuple(ROUND) for part in _TAIL] + \
        [(pose, part, ("Hubzylinder_L", "Hubzylinder_R")) for pose in ("tief", "hoch") for part in ("Hubstange_L", "Hubstange_R", "Ausleger", "Rumpf")] + \
        [("graben", "Schaufelrad", ("Ausleger", "Radantrieb", "Unterwagen")), ("graben", "Grossrad", ("Ausleger", "Radantrieb", "Unterwagen")), ("graben_hoch", "Grossrad", ("Ausleger",)),
         ("graben", "Fuellung", ("Rumpf", "Ruettelschurre", "Zusatzbunker")), ("graben_hoch", "Fuellung", ("Rumpf", "Ruettelschurre", "Zusatzbunker")),
         ("geparkt", "Kabinentuer", ("Rumpf", "Oberbau")), ("abladen", "Abwurfausleger", ("Rumpf", "Oberbau", "Bunkerschieber", "Kabeltrommel")),
         ("abladen", "Abwurfrutsche", ("Rumpf", "Kabeltrommel", "Unterwagen")), ("abladen", "Bunkerschieber", ("Rumpf", "Abwurfausleger", "Fuellzeiger"))] + \
        [(pose, "Raupe_" + t, ("Unterwagen", "Raupe_" + o) + tuple("Pratze_" + k for k in BASE.JACKS)) for pose in ("lenken_l", "lenken_r") for t, o in (("L", "HL"), ("R", "HR"), ("HL", "L"), ("HR", "R"))] + \
        [(pose, "Raupe_" + t, ("Unterwagen", "Kabeltrommel") + tuple("Pratze_" + k for k in BASE.JACKS)) for pose in ("feder_ein", "feder_aus", "feder_gemischt", "feder_wippe") for t, _, _ in BASE.UNITS]

AUDIT_GROUPS = (
    {"name": "Zusammenspiel", "poses": tuple(k for k in POSES if k != "kette" and not k.startswith("fahrer"))},             # slew + luff + wheel + jacks + steering, every part against every other
    {"name": "Kette", "poses": ("kette",)},
    {"name": "Federung", "parts": tuple("Raupe_" + t for t, _, _ in BASE.UNITS) + tuple(f"Federbein{i}_{k}" for i in range(8) for k in ("Zylinder", "Stange")), "poses": TRAVELS},
    {"name": "Rundum", "parts": ("Oberbau",), "poses": SWEEP},                               # full slew: every part above the ring gear against every part below it
)
_CHAIN = "the four pieces of one chain scroll together (group pose 'kette' proves it), never one alone"
_PAIR = "boom, piston rod and barrel are one linkage and always move together (group poses with luff -30..+30 prove it), never one alone"
AUDIT_ALLOW = (
    ("motion", "Kette[UO]*", "Kette[VH]*", None, 0, _CHAIN),
    ("motion", "Kette[VH]*", "Kette[UO]*", None, 0, _CHAIN),
    ("motion", "Ausleger", "Hubzylinder_?", None, 0, _PAIR),
    ("motion", "Hubzylinder_?", "Hubstange_?", None, 0, _PAIR),
)

# Figure at the seat anchor: half seated on the perch, hands at the joysticks.
_S = TOP.SEAT
RIDER = {k: (x, _S.y + y, _S.z + z) for k, (x, y, z) in {
    "hip": (_S.x, 0.80, -0.14), "chest": (_S.x, 1.22, -0.12), "head": (_S.x, 1.62, -0.06)}.items()}
RIDER_LIMBS = {"thigh": (0.11, 0.76, -0.08), "knee": (0.14, 0.52, 0.30), "ankle": (0.14, 0.10, 0.36), "toe": (0.15, 0.06, 0.55),
               "shoulder": (0.22, 1.38, -0.12), "elbow": (0.38, 1.10, -0.06), "hand": (0.40, 0.98, 0.20)}
RIDER.update({k: (_S.x + x, _S.y + y, _S.z + z) for k, (x, y, z) in RIDER_LIMBS.items()})
RIDER_CLEAR = {"at": "BW_Seat", "joints": RIDER, "figure": "Yellow", 
               "poses": ("geparkt", "abladen") + tuple("fahrer" + k[4:] for k in ROUND)}        # the figure does not slew along: poses without a slew or seen from the cab
MID = (0, 6.6, 5.2)


def shot(yaw, pitch, distance=43, target=MID, **more):
    return dict(target=target, yaw=yaw, pitch=pitch, distance=distance, **more)


FEDER = dict(eye=(-17.0, 3.0, 1.5), target=(-3.5, 1.9, 0.0), fov=36, stage=0)

SHOTS = (
    ("vorne_links", shot(142, 15, stage=0)),
    ("vorne_rechts", shot(218, 14, stage=0)),
    ("seite_links", shot(90, 3, stage=0)),
    ("seite_rechts", shot(-90, 3, stage=0)),
    ("hinten_links", shot(38, 20, stage=0)),
    ("hinten_rechts", shot(-38, 20, stage=0)),
    ("vorne", shot(180, 6, stage=0)),
    ("hinten", shot(0, 12, stage=0)),
    ("oben", shot(90, 80, stage=0)),
    ("unten", shot(150, 1.5, 34, target=(0, 4.0, 4.0), stage=0)),
    ("spielkamera", dict(eye=(0, 12.5 + 24 * 0.36, -3 - 24 * 0.93), target=(0, 10.6, 4.0), fov=60, stage=0, pose="graben")),
    ("ausbau", shot(142, 18, stage=4)),
    ("ausbau_hinten", shot(-36, 24, stage=4)),
    ("graben", shot(160, 13, 44, stage=4, pose="graben")),
    ("graben_hoch", shot(205, 10, 47, target=(0, 7.4, 4.0), stage=0, pose="graben_hoch")),
    ("abladen", shot(-30, 16, 24, target=(0, 5.4, -4.5), stage=2, pose="abladen")),
    ("kabine", dict(eye=(13.5, 9.4, 9.0), target=(4.4, 7.2, 1.0), fov=32, stage=0, pose="geparkt")),
    ("rad", dict(eye=(11.5, 7.6, 24.5), target=(0, 5.2, 14.6), fov=36, stage=0)),
    ("rad_hinten", dict(eye=(-9.5, 10.5, 5.5), target=(0, 5.6, 13.6), fov=42, stage=3)),
    ("raupe", dict(eye=(13.0, 3.4, 8.5), target=(3.0, 1.7, 1.6), fov=42, stage=1)),
    ("raupe_hinten", dict(eye=(-9.0, 4.0, -15.5), target=(-0.6, 2.9, -4.4), fov=40, stage=0)),
    ("feder_ruhe", FEDER), ("feder_ein", dict(FEDER, pose="feder_ein")), ("feder_aus", dict(FEDER, pose="feder_aus")),
    ("feder_gemischt", dict(FEDER, pose="feder_gemischt")), ("feder_wippe", dict(FEDER, pose="feder_wippe")),
    ("feder_nah", dict(eye=(-8.6, 4.4, 7.6), target=(-3.5, 1.9, 3.7), fov=36, stage=0, pose="feder_gemischt")),
    ("feder_vorne", dict(eye=(-5.6, 3.6, 13.5), target=(-2.4, 1.8, 3.7), fov=32, stage=0, pose="feder_gemischt")),
    ("feder_innen", dict(eye=(-0.9, 4.6, 10.5), target=(-3.6, 2.0, 3.4), fov=36, stage=0, pose="lenken")),
    ("feder_fern", dict(eye=(-36, 9, 20), target=(0, 5.5, 3.0), fov=30, stage=0, pose="feder_wippe")),
    ("bunker", dict(eye=(-6.5, 15.5, -13.0), target=(-0.4, 6.6, -0.8), fov=34, stage=0, pose="graben_hoch")),
    ("turm", dict(eye=(-10.0, 13.5, 9.5), target=(0, 11.2, 0.5), fov=40, stage=4)),
    ("haus", dict(eye=(-15.0, 7.4, -7.5), target=(-2.4, 6.0, -2.2), fov=38, stage=4, pose="graben")),
    ("ausleger", dict(eye=(-9.5, 10.5, 11.5), target=(0, 6.8, 6.4), fov=46, stage=0)),
    ("drehung_0", shot(150, 20, 62, target=(0, 4.5, 0), stage=0, pose="drehung_0")),
    ("drehung_90", shot(150, 20, 62, target=(0, 4.5, 0), stage=0, pose="drehung_90")),
    ("drehung_180", shot(150, 20, 62, target=(0, 4.5, 0), stage=0, pose="drehung_180")),
    ("drehung_180_tief", dict(eye=(-12.5, 4.2, -14.5), target=(0, 2.4, -7.2), fov=36, stage=0, pose="rund_180_tief")),
    ("lod0", shot(218, 14, stage=4, level=0)),
    ("lod1", shot(218, 14, stage=4, level=1)),
    ("lod2", shot(218, 14, stage=4, level=2)),
    ("lod0_hinten", shot(-38, 20, stage=4, level=0)),
    ("lod1_hinten", shot(-38, 20, stage=4, level=1)),
    ("lod2_hinten", shot(-38, 20, stage=4, level=2)),
)


def _r(v):
    return [round(c, 4) for c in v]


RIG = {"leans": False, "driveSpeed": BASE.DRIVE, "slewPivot": _r(TOP.SLEW), "boomHinge": _r(TOP.HINGE), "hub": _r(TOP.HUB), "wheelRadius": BOOM.TIP_R, "wheelRadiusStage3": BOOM.BIG_R,
       "buckets": BOOM.BUCKETS, "seat": _r(TOP.SEAT), "camera": _r(TOP.CAM), "jackDrop": BASE.JACK_DROP, "bunkerFill": TOP.FILL,
       "aim": [{"barrel": "Hubzylinder_" + t, "rod": "Hubstange_" + t, "axis": [1, 0, 0]} for t in "LR"],
       "tracks": {"pitch": BASE.PITCH, "halfRoundDegrees": 180 / BASE.HALF, "units": [t for t, _, _ in BASE.UNITS]},
       "belt": {"part": "Foerdergurt", "pitch": BOOM.CLEAT, "axis": _r(BOOM.BOOM_D), "direction": -1, "signal": "Dig"}}
