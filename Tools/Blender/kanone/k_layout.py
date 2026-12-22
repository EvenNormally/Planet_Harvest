"""Planet Harvest · Orbital cannon: measures and plot layout (Unity space, metres).

Deck, ramps, legs, plots, ports and the teleporter keep the values of the space elevator (se5_layout.py of the
removed elevator kit): the game reads them from the model and places everything around them. New are the barrel, the rail at
270 deg, the carriage with the loading arm, the loading bay, the fire console and the buyer hatch.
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
WATER_PORT_ANGLE = 20.0
WATER_RISER_ANGLE = 68.0
BRIDGE_W = 6.0
BRIDGE_STARTS = {"connector": PR - 0.2, "straight": PR + 3.8, "ramp": PR + 11.8}
BRIDGE_LEN = {"connector": 4.0, "straight": 8.0, "ramp": 10.0}
RAMP_DROP = 3.0
SUPPORT_LEG = 4.5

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
MUZZLE_R = 6.14            # outer radius of the muzzle ring

# angles around the barrel that carry something over the full height
LADDER_A = 312.0
PIPES_A = 226.0
BUYER_A = 110.0
BRACE_ANGLES = (45.0, 135.0)
RECOIL_ANGLES = (37.0, 150.0, 210.0, 323.0)

# ------------------------------------------------------------------ rail, carriage, arm (all in the plane at 270 deg)
RAIL_A = 270.0
RAIL_FACE = 6.4            # running face of the rail heads
RAIL_HALF = 0.78           # the two rails stand at +-RAIL_HALF tangentially
TRAVEL = 77.0              # ph_travel_max: shoulder 1 m above the muzzle edge
TURRET_R, TURRET_Y = 8.2, 7.2
SHOULDER = (8.2, 8.0)                          # (radius, y)
ELBOW = (SHOULDER[0] + 1.4, SHOULDER[1] + 5.32)
WRIST = (SHOULDER[0] + 5.6, SHOULDER[1] + 1.77)
TIP = (WRIST[0], WRIST[1] - 1.3)

# ------------------------------------------------------------------ loading bay, capsule, console, buyer
BAY_R = 5.5                # circle around the turret axis
BAY_ANGLES = (-54.0, -18.0, 18.0, 54.0)        # yaw of the turret from the rest direction (+ = towards the main ramp)
BAY_Y = WALK + 0.35
CAP_H, CAP_R, NECK_R = 3.0, 0.85, 0.35
CAP_FLOOR, CAP_FILL_H = 0.5, 1.72              # inner floor above the foot, inner height
CONSOLE_A, CONSOLE_R = 330.0, 10.0
BUYER_Y = DECK + 2.5
BUYER_R = 6.75             # outer face of the hatch


def plane(r, y):
    """Point in the radial plane of the rail."""
    return polar(r, RAIL_A, y)


def bay_point(yaw, y=BAY_Y, r=BAY_R):
    return polar(TURRET_R, RAIL_A, y) + polar(r, RAIL_A + yaw)


def in_bay(p, margin=1.55):
    """True if a deck point lies where a cradle or the bay floor stands."""
    c = polar(TURRET_R, RAIL_A)
    q = Vector((p.x - c.x, 0, p.z - c.z))
    yaw = math.degrees(math.atan2(q.dot(polar(1, RAIL_A + 90)), q.dot(polar(1, RAIL_A))))
    return abs(yaw) < 48 and q.length < BAY_R + margin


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


# ------------------------------------------------------------------ plots (identical to the elevator)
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


# Conduit from the teleporter terminal across the deck to the breech (flush floor channel).
CONDUIT_ANGLE = 80.5
