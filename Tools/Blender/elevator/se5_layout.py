"""Planet Harvest · Space Elevator v5: measures and plot layout (Unity space, metres).

Every interface value is the v4 value (measured from SpaceElevator_v4.fbx with measure_v4.py, see
BlenderExports/SpaceElevator/v5/measure_v4.json): deck height, platform radius, slab bottom, slot and port angles,
leg positions, segment pivots, cabin travel, bridge pivots and lengths. Only the teleporter balcony is new.
"""
import math

from mathutils import Vector

from se5_kit import polar

# ------------------------------------------------------------------ v4 interface (do not change)
DECK = 3.0                 # SE_Platform pivot = DeckHeight in SpaceElevatorRig
WALK = DECK + 0.05         # top of the walking plates (v4: D + 0.05)
UNDER = 0.4                # lowest point of the platform slab (SlabBottom)
PR = 17.5                  # platform radius (ph_platform_radius)
RAIL_R = PR - 0.28
TOWER_FOOT = 6.25          # ph_tower_foot
SLOT_W, SLOT_D = 2.0, 1.875
SLOT_GAP = 1.5
RING_C = 13.6              # ph_ring_radius
RING_IN, RING_OUT = RING_C - SLOT_D / 2, RING_C + SLOT_D / 2
RAMP_HALF = 3.2
RAMP_CLEAR = 1.5
RAMPS = (0.0, 180.0)
PORT_R = PR + 1.05
PORT_Y = DECK + 2.2
LEG_R = PR - 2.2
LEG_ANGLES = [15 + 30 * k for k in range(12)]
LEG_TOP_Y = DECK - 2.55    # sleeve pivot (0.45)
LEG_FOOT_Y = -1.6
PILLAR_R = 2.6
KEEP_R = 3.0
ANCHOR_TIP = -31.0
INTAKE_SLOT_ANGLE = 90.0
# v5.1: the single water connection (ENTSCHEIDUNGEN.md #239). Water beams end here and the water goes straight up
# (no container on the deck). On the rim between the main ramp bridge (+-9.3 deg at the port radius) and the first
# container port (26.4 deg), clear of the leg at 15 deg; its riser climbs the tower at 68 deg (beside the status screen
# at 52 deg, outside the cabin glazing +-48 deg).
WATER_PORT_ANGLE = 20.0
WATER_RISER_ANGLE = 68.0

BASE_TOP = DECK + 7.0      # 10: first tower segment
SEG_H = 8.0
N_SEG = 8
SEG_PATTERN = "AABAABAA"   # B = segment with service ring
CROWN_Y = BASE_TOP + N_SEG * SEG_H    # 74
CROWN_H = 10.0
TETHER_L = 40.0
CAB_R = 3.45               # cabin floor radius
CAB_TRAVEL = CROWN_Y - DECK - 4.5     # 66.5 (ph_travel_max)
GUIDE_R = 3.95             # cabin guide rails
SHAFT_IN = 4.35            # inner shaft wall
SHAFT_OUT = 4.78           # outer shaft wall (cladding sits on it)
RIB_R = 5.39               # outer radius over the ribs (v4: 10.78 m)
PORTAL_HALF = 32.0         # cabin portal opening +-32 deg (COL_Tower_Base gap)
GATE_R = 3.33

BRIDGE_W = 6.0
BRIDGE_STARTS = {"connector": PR - 0.2, "straight": PR + 3.8, "ramp": PR + 11.8}
BRIDGE_LEN = {"connector": 4.0, "straight": 8.0, "ramp": 10.0}
RAMP_DROP = 3.0
SUPPORT_LEG = 4.5

# ------------------------------------------------------------------ v5: teleporter balcony at the intake side
# The deck in the game holds 12 containers on slots 1..12 (ElevatorContracts_Akt1: 12 materials); beams aim only at
# the ports (BeamNetwork.PortPoint), and the intake plot at +x (90 deg) has no port. Behind the intake hopper the
# outer rim is therefore free of ports, beam paths, ramps and the cabin portal: the balcony sits there.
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


# ------------------------------------------------------------------ plots (identical to se_build_v4)
def slot_angles():
    pitch = 2 * math.degrees(math.asin((SLOT_W + SLOT_GAP) / 2 / RING_IN))
    half = math.degrees(math.asin(SLOT_W / 2 / RING_IN))
    opening = math.degrees(math.atan((RAMP_HALF + RAMP_CLEAR + SLOT_W / 2) / RING_IN))
    arc0, arc1 = opening, 180 - opening
    count = int((arc1 - arc0) / pitch + 1e-6) + 1
    span = (count - 1) * pitch
    first = 90 - span / 2
    right = [first + k * pitch for k in range(count)]
    left = [-a for a in right]
    return right, left, pitch, half, opening


def all_slots():
    right, left, *_ = slot_angles()
    angles = sorted(right + left, key=lambda a: (abs(((a - 0) + 180) % 360 - 180), a))
    intake = min(right, key=lambda a: abs(a - INTAKE_SLOT_ANGLE))
    slots = [a for a in angles if a != intake]
    return slots, intake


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


# Conduit from the teleporter terminal across the deck to the tower foot (flush floor channel).
CONDUIT_ANGLE = 80.5
