"""Planet Harvest · Orbital cannon: measures and plot layout (Unity space, metres).

Deck, ramps, plots, ports and the teleporter keep the values of the space elevator (se5_layout.py of the
removed elevator kit): the game reads them from the model and places everything around them. The platform stands on no
legs: it rides down one central shaft that reaches to the planet heart. The deck ring holds twelve container plots, one
per material, and the intake hopper. A ring rail runs around the collar of the breech above the heads
of the players; the carriage with the loading arm circles on it and changes at 270 deg onto the vertical rail.
"""
import math

from mathutils import Vector

from k_kit import polar

# ------------------------------------------------------------------ deck interface (do not change)
DECK = 3.0                 # SE_Platform pivot = DeckHeight in SpaceElevatorRig
WALK = DECK + 0.05         # top of the walking plates
UNDER = 0.4                # lowest point of the platform slab (SlabBottom)
PR = 17.5                  # platform radius (ph_platform_radius)
RAIL_R = PR - 0.28
TOWER_FOOT = 6.25          # ph_tower_foot
RING_C = 13.6              # ph_ring_radius
# container plots, 21 deg apart (the hopper stands on 90, the ramps on 0 and 180, the rail switch on 270)
SLOT_ANGLES = (27.0, 48.0, 69.0, 111.0, 132.0, 153.0, 207.0, 228.0, 249.0, 291.0, 312.0, 333.0)
RAMP_HALF = 3.2
RAMPS = (0.0, 180.0)
PORT_R = PR + 1.05
PORT_Y = DECK + 2.2
KEEP_R = 3.0               # region the sinking slab clears (COL_CoreAnchor_Keepout); the ground in it is minable like any other
ANCHOR_TIP = -31.0         # foot of that region; in the renders the top of the planet heart lies here
INTAKE_SLOT_ANGLE = 90.0
WATER_PORT_ANGLE = 20.0
WATER_RISER_ANGLE = 68.0
BRIDGE_W = 6.0
BRIDGE_STARTS = {"connector": PR - 0.2, "straight": PR + 3.8, "ramp": PR + 11.8}
BRIDGE_LEN = {"connector": 4.0, "straight": 8.0, "ramp": 10.0}
RAMP_DROP = 3.0
SUPPORT_LEG = 4.5

# ------------------------------------------------------------------ shaft and climbing gear (k_shaft; read by the game from the parts)
WELL_TOP = 1.75            # roof of the well in the hub: nothing of the shaft shows above it
WELL_R = 4.6               # wall of the well
DRIVE_R = 4.55             # largest radius of the climbing gear
SHAFT_TOP = WELL_TOP + 0.15                    # the shaft ends inside the solid hub
SHAFT_SEG = 8.0            # height of one segment
FOOT_Y = SHAFT_TOP - SHAFT_SEG                  # pivot of the anchor in the model file: the end of the one segment (the game puts it on the heart)
SHAFT_R = 2.7              # envelope of the shaft with racks and rails
RACK_PITCH = 0.4           # 20 teeth per segment
PINION_TEETH = 8
PINION_R = RACK_PITCH * PINION_TEETH / (2 * math.pi)                # pitch radius 0.50930
PRESSURE = 25.0            # pressure angle (deg): eight teeth without undercut
BACKLASH = 0.02            # play at the pitch line, along the rack
RACK_LINE = 2.58           # pitch line of the racks
PINION_C = RACK_LINE + PINION_R                # axle
PINION_Y = 1.1             # 18 rack pitches above the foot of the modelled segment = middle of a gap
BRAKE_TIP, BRAKE_HALF, BRAKE_TAPER = 2.64, 0.11, 0.375              # fin of a brake rail: crown radius, half width there, taper of the flanks
CLAMP_R, CLAMP_Y, CLAMP_HALF_Y = 2.95, 0.76, 0.24                   # pivot and half height of a brake jaw
CLAMP_TRAVEL = 0.22        # way of a jaw: the linings (from PAD_R0) then stand outside the crown of the rail
PAD_R0 = 2.46
ROLLER_R = 0.17
HEART_R = 20.0             # planet heart the anchor is shaped for

# ------------------------------------------------------------------ barrel
BASE_TOP = DECK + 7.0      # 10: first barrel segment
SEG_H = 8.0
N_SEG = 8
CROWN_Y = BASE_TOP + N_SEG * SEG_H    # 74
CROWN_H = 10.0
MUZZLE_Y = CROWN_Y + CROWN_H          # 84
SEG_PATTERN = "AABAABAA"   # B = segment with maintenance gallery
CORE_R = 4.66              # dark body under the plates
PLATE_R = 4.80             # outer face of the proud plates
BAND_R = 5.22              # red bolt bands (their lugs reach LUG_R)
LUG_R = 5.35
BORE_R = 4.0
RECOIL = 1.25              # way of barrel and vertical rail into the breech on a shot (SpaceElevatorRig.RecoilTravel):
#                            whatever stands on the deck keeps clear of the barrel over this way
MUZZLE_R = 6.14            # outer radius of the muzzle ring

# angles around the barrel that carry something over the full height
LADDER_A = 312.0
PIPES_A = 226.0
BUYER_A = 110.0
RECOIL_ANGLES = (37.0, 150.0, 210.0, 323.0)

# ------------------------------------------------------------------ rail, carriage, arm (rest: in the plane at 270 deg)
RAIL_A = 270.0
RAIL_FACE = 6.4            # running face of the rail heads and of the guide ring
RAIL_HALF = 0.78           # the two rails stand at +-RAIL_HALF tangentially
# ring rail: box girder around the collar, crane rail on top, gear rim outside, guide ring on posts above
GIRDER_IN, GIRDER_OUT = 6.28, 7.34
GIRDER_Y0, GIRDER_Y1 = 9.05, 9.95              # underside 6 m above the walking plates
CRANE_R, CRANE_Y = 6.95, 10.15                 # centre and top of the crane rail the carriage stands on
GEAR_R = 7.62                                  # tips of the gear rim
GUIDE_Y0, GUIDE_Y1 = 11.88, 12.52              # guide ring, outer face at RAIL_FACE
GUIDE_GAP = 11.0                               # half opening (deg) of the guide ring at the switch
RAIL_PIT = 9.7                                 # half opening (deg) of the notch in the girder the rail foot recoils into (breech: k_barrel.build_base)
# carriage at the bottom of its travel = on the ring
ROLLER_Y = (10.52, 11.02, 11.97, 12.43)        # roller pairs on the vertical rails
TURRET_R, TURRET_Y = 8.2, 12.75
SHOULDER = (8.2, 13.7)                         # (radius, y)
TRAVEL = 71.1              # ph_travel_max: shoulder 0.8 m above the muzzle edge, top rollers still on the rail
UPPER_L, FORE_L, HEAD_L = 6.0, 6.0, 1.3
WRIST = (11.8, 11.2)                           # rest pose: the claws hang above the largest container
TIP = (WRIST[0], WRIST[1] - HEAD_L)


def elbow_of(wrist, shoulder=SHOULDER, up=1):
    """Elbow (radius, y) of the arm for a wrist in the arm's plane; the elbow points up."""
    dx, dy = wrist[0] - shoulder[0], wrist[1] - shoulder[1]
    d = math.hypot(dx, dy)
    a = (UPPER_L ** 2 - FORE_L ** 2 + d * d) / (2 * d)
    h = math.sqrt(max(0.0, UPPER_L ** 2 - a * a))
    return (shoulder[0] + dx * a / d - up * dy * h / d, shoulder[1] + dy * a / d + up * dx * h / d)


ELBOW = elbow_of(WRIST)

# ------------------------------------------------------------------ containers, cradles, console, buyer
BAY_Y = WALK + 0.35                            # top of the cradle = foot of a container
CAP_H, CAP_R, NECK_R = 3.0, 0.85, 0.35
CAP_SCALE = 1.75                               # largest size in the game (StageCapsule.LargestScale)
# templates in the order of the freight programme (ElevatorContracts_Akt1), so template k stands on cradle k
KINDS = ("PressTub", "Barrel", "MagneticBin", "OreHopper", "PrismBox", "GlassSphere", "OrganicTank", "GlowPrism", "GoldVault", "HeavyDuty", "StasisRing",
         "CoreField")
CONSOLE_A, CONSOLE_R = 330.0, 9.0
BUYER_Y = DECK + 2.5
BUYER_R = 6.75             # outer face of the hatch
# pipes that stand beside the barrel: they stay when it recoils, so the shoes behind them belong to the barrel and end
# just before the pipe clamps, and the pipe of the hatch reaches into a slot of segment 2 that is longer than the recoil
BUYER_PIPE_R, BUYER_CLAMPS = 5.72, (11.6, 14.0, 16.4, 19.2, 21.8)
BUYER_ENTRY_Y = 23.87
BUYER_SLOT = (23.56, 25.66)                    # between the upper bolt band and the joint flange of segment 2
RISER_PIPE_R, RISER_CLAMPS = 5.78, tuple(BASE_TOP + 1.5 + 2.4 * k for k in range(6))


def plane(r, y):
    """Point in the radial plane of the rail."""
    return polar(r, RAIL_A, y)


# ------------------------------------------------------------------ teleporter balcony at the intake side (unchanged)
TP_ANGLE = 90.0
TP_R = 20.7                # pad centre radius
TP_BALCONY_R = 3.55        # balcony circle around the pad centre
TP_NECK_HALF = 2.1         # half width of the walkway neck through the railing
TP_PAD_R = 1.62            # flush standing plate (TeleportPad.Radius = 1.45 is the trigger)
TP_RIM_R = 1.98


def tp_centre(y=WALK):
    return polar(TP_R, TP_ANGLE, y)


def tp_axes():
    """(inward, side): inward points from the pad to the tower, side is tangential (towards +z at 90 deg, which is
    the left hand of a player walking out onto the balcony: terminal and lower arch sit on +side)."""
    out = polar(1, TP_ANGLE)
    inward = -out
    side = Vector((-out.z, 0, out.x))           # at 90 deg: out = +x, side = +z
    return inward, side


def tp_point(i, s, y=WALK):
    """Point in the pad frame: i metres towards the tower, s metres along the side axis, height y."""
    inward, side = tp_axes()
    return tp_centre(y) + inward * i + side * s


def tp_half_angle(r):
    """Angular half width (deg) of the balcony neck at radius r."""
    return math.degrees(math.atan2(TP_NECK_HALF, r))


# ------------------------------------------------------------------ plots
def all_slots():
    """(container plots in reservation order, angle of the hopper): next to the main ramp first, sides alternating."""
    slots = sorted(SLOT_ANGLES, key=lambda a: (adiff(a, 0.0), -a))
    return slots, INTAKE_SLOT_ANGLE


def bay_point(k, y=BAY_Y):
    """Centre of cradle k (0-based, order of all_slots)."""
    return polar(RING_C, all_slots()[0][k], y)


def signed(a):
    """Angle in -180 .. 180, the form the game keeps for plots and ports."""
    return (a + 180.0) % 360.0 - 180.0


def adiff(a, b):
    return abs(((a - b) + 180) % 360 - 180)


def in_ramp(a, extra=0.0, r=RAIL_R):
    for o in RAMPS:
        w = math.degrees(math.atan((RAMP_HALF + extra) / r))
        if adiff(a, o) < w:
            return True
    return False


def in_balcony_neck(a, extra=0.0, r=RAIL_R):
    return adiff(a, TP_ANGLE) < math.degrees(math.atan2(TP_NECK_HALF + extra, r))


def rail_gap(a, extra=0.0, r=RAIL_R):
    return in_ramp(a, extra, r) or in_balcony_neck(a, extra, r)


# Conduit from the teleporter terminal across the deck to the breech (flush floor channel).
CONDUIT_ANGLE = 80.5
