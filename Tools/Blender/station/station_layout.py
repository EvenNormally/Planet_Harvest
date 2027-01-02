"""Orbital station: every measure in one place (plain Python, no Blender).

Unity space, metres: x right, y up, gravity along -y, -z points to the planet. Origin = middle of the arrival node on the floor.
All pressurised rooms share one floor at y = 0.

Every room but the arrival node has a frame of its own: w = away from the arrival node, v = up, u = v x w. So the room lies at
w = ROOM.a .. ROOM.b, its door to the arrival node is at the small end, and u = +-half is a side wall.
"""
from collections import namedtuple

Room = namedtuple("Room", "name out half high a b radius axis_y chamfer")
#                                 w direction    half width, clear height, inner ends along w, hull radius, hull axis height, cut of the ceiling edge
CUPOLA = Room("Cupola", (0, 0, -1), 2.2, 3.0, 4.15, 10.15, 3.10, 1.60, 0.62)
TOOLS = Room("Tools", (0, 0, 1), 2.2, 3.0, 4.15, 18.35, 3.10, 1.45, 0.62)
UPGRADES = Room("Upgrades", (-1, 0, 0), 3.6, 3.6, 4.15, 15.15, 4.40, 1.80, 0.80)
QUARTERS = Room("Quarters", (1, 0, 0), 2.2, 3.0, 4.15, 14.15, 3.10, 1.45, 0.62)
ROOMS = (CUPOLA, TOOLS, UPGRADES, QUARTERS)

NODE_HALF, NODE_HIGH, NODE_RADIUS, NODE_AXIS_Y, NODE_END = 2.5, 3.0, 3.30, 1.45, 3.2
DOOR_W, DOOR_H = 1.8, 2.5
DOOR_PIVOT = 1.35                       # u of the pivot of a leaf, middle of the leaf
DOOR_AT, DOOR_SLIDE = 2.75, 0.95
LOCK_TURN, BOLT_SLIDE = 120.0, 0.11    # lock discs (degrees) and bolts (metres) of the leaves          # middle plane of the sliding doors (w), way of each leaf
RACK = 0.28                             # how far the wall racks stand out into a room
PAD_RADIUS = 1.6
TRENCH = (1.605, 1.790)                 # annular trench in the floor the rings of the teleporter rest in
PAD_RINGS = ((1.616, 1.658), (1.674, 1.716), (1.732, 1.774))      # inner and outer radius, details reach 3 mm further
PAD_LIFT = (1.9, 1.3, 0.7)              # how far the game lifts each ring
PYLON = 2.22                            # x and z of the four energy pylons
PADTOP_Y = 2.60                         # lower lens face of the projector under the ceiling
PADLAMP_Y = 2.25

# tool room: seven places on each side wall
TOOL_PITCH, TOOL_Y, TOOL_OUT = 1.6, 1.30, 0.50     # TOOL_OUT = hanging point in front of the wall line
TOOL_FIRST = TOOLS.a + 1.5 + TOOL_PITCH / 2
TOOL_COUNT = 14
CLAMP_Y, CLAMP_OUT = 0.985, 0.645       # joint of the locking bar: below and in front of the tool
LAMP_Y, LAMP_OUT = 2.03, 0.36

# upgrade room, (u, w) in the room frame
TABLE_W, TABLE_RADIUS, TABLE_Y = 9.4, 1.5, 0.20
LEVEL_R, LEVEL_Y, LEVEL_STEP = 1.715, 0.095, 11.0                  # middle of the stage lamps on the rim, degrees between them
TRAY_U = 1.31                           # cable trays under the ceiling
CHANGERS = ((1, 7.95), (-1, 10.85))     # magazines for the arms: (side of the wall, w)
ARM_U, ARM_SHOULDER_Y = 2.0, 3.0
ARM_W = {"A": 7.95, "B": 10.85}          # between two desks each, A on the side u > 0
ARM_ELBOW, ARM_WRIST, ARM_NECK_Y = (3.20, 2.45), (1.98, 2.62), 2.36      # (|u|, y)
TOOL_TILT, TOOL_FOOT, TOOL_STEP = 32.0, (0.045, 0.085), 120.0       # tools lean out of the axis of the head: angle, foot (out, below the neck), degrees between them
TOOL_LONG, TOOL_SCAN = 0.30, 0.215      # foot to tip: gripper, screwdriver and nozzle; scanner
FINGERS = 3
JAW_IN = 0.41                           # way of the clamping jaws towards the middle of the table
GEAR_TEETH, PINION_TEETH = 120, 12      # toothed rim of the turntable, its pinion
GEAR_R, PINION_AT = 1.516, 45.0         # pitch radius of the rim, where the pinion stands (0 = u, 90 = to the door)
DESKS = {                               # name: (side of the wall, w)
    "ST_Desk_Tools": (1, 6.5), "ST_Desk_Pack": (1, 9.4), "ST_Desk_Vehicles": (-1, 6.5), "ST_Desk_Machines": (-1, 9.4), "ST_Desk_Beam": (-1, 12.3)}
DESK_Y, DESK_OUT = 1.06, 0.62           # upper edge of the desk top, in front of the wall line
PACK_RACK_W = 12.2                      # on the wall u = +half
BEAM_W, BEAM_Y, BEAM_U = 14.35, 1.40, 2.75

# cupola: a glazed dome of seven panes, seen from inside: a large six sided one in the middle, six leaning ones round it
DOME_Y, DOME_IN, DOME_OUT, DOME_DEPTH = 1.60, 0.80, 1.30, 0.50       # apothems of the inner and outer hexagon
PANE_MID, PANE_RING = 0.075, 0.07       # width of the frame between the edge of a panel and its glass
COLLAR_W = 0.42                         # front of the collar round the dome, from the end of the room
SHUTTER_HINGE, SHUTTER_SEAM = (1.53, 0.475), (0.815, 0.772)          # (apothem, w) of the hinges and of the seam round the middle cover
SHUTTER_OPEN = 22.0                     # how steep an open leaf stands out from the collar (degrees)
HOLO_W, HOLO_Y = 6.9, 0.95
RAIL_W = 9.88
SWITCH_X, SWITCH_Y, SWITCH_OUT = 0.70, 1.04, 0.14      # switch of the shutters on a post of the rail (model x: left of who looks out), out = in front of the rail
SWITCH_LEAN, SWITCH_THROW, SWITCH_ARM = 30.0, 40.0, 0.15        # face leans back, lever stands this far above / below the normal of the face (degrees), length

# quarters
ARCADES = (6.15, 7.75)                  # w of the two places on the wall u = -half
ARCADE_U = -(QUARTERS.half - 0.52)
STATUS_W, STATUS_Y = 7.4, 1.62          # on the wall u = +half
TABLE2_W = 11.1
WARDROBE_W, WARDROBE_WIDE = 13.22, 1.66  # on the wall u = +half, as deep as a rack

# outside
TRUSS_Y, TRUSS_Z, TRUSS_HALF, TRUSS_LONG = 7.2, 9.0, 1.2, 48.0
WINGS = (-40.5, -27.5, 27.5, 40.5)      # stations along x, one wing up and one down at each
WING_IN, WING_OUT, WING_WIDE = 4.3, 27.0, 5.7
RADIATORS = (-14.0, 14.0)
DISH = (7.5, 11.1, 9.0)                 # joint of the dish

SIGNS = {                               # name: (room frame it hangs in, w of the wall, faces the arrival node?)
    "ST_Sign_Tools": (TOOLS, NODE_HALF, True), "ST_Sign_Upgrades": (UPGRADES, NODE_HALF, True),
    "ST_Sign_Cupola": (CUPOLA, NODE_HALF, True), "ST_Sign_Quarters": (QUARTERS, NODE_HALF, True),
    "ST_Sign_Arrival": (TOOLS, TOOLS.a, False)}
SIGN_Y = 2.755


def side(room):
    """u axis of the room frame."""
    x, _, z = room.out
    return (z, 0, -x)


def place(room, u, v, w):
    """Room frame -> model."""
    s, o = side(room), room.out
    return (s[0] * u + o[0] * w, v, s[2] * u + o[2] * w)


def turn(room, u, v, w):
    """Direction in the room frame -> model."""
    return place(room, u, v, w)


def tools():
    """[(number, side of the wall, w)]: odd numbers on the wall u < 0, even ones opposite, counted from the arrival node."""
    return [(i + 1, -1 if i % 2 == 0 else 1, TOOL_FIRST + (i // 2) * TOOL_PITCH) for i in range(TOOL_COUNT)]
