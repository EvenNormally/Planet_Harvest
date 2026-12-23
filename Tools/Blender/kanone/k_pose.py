"""Planet Harvest · Orbital cannon: poses of the carriage and the loading arm for renders and checks.

The same kinematics as Logistics/LoaderArm: the carriage stands at an azimuth on the ring or at a height on the vertical
rail, the turret slews about its axis, two bones reach in the slewed plane (elbow up), the head hangs straight down."""
import math

from mathutils import Matrix, Vector

import k_kit as K
import k_layout as Lo

CARRIAGE = ("SE_Cabin", "SE_Cabin_Pinion", "SE_Cabin_RingPinion_01", "SE_Cabin_RingPinion_02")
CLAWS = ("SE_Arm_Claw_01", "SE_Arm_Claw_02", "SE_Arm_Claw_03")
MOVING = CARRIAGE + ("SE_Arm_Turret", "SE_Arm_Upper", "SE_Arm_Fore", "SE_Arm_Wrist") + CLAWS
OUT = K.polar(1, Lo.RAIL_A)
UP = Vector((0, 1, 0))
AXIS = OUT.cross(UP)               # turning about it by + raises a bone
C = Matrix((K.B((1, 0, 0)), K.B((0, 1, 0)), K.B((0, 0, 1)))).transposed().to_4x4()      # Unity -> Blender
CLAW_R, CLAW_Y = 0.56, 0.46        # claw hinge: distance from the head axis, height above the tip


def elevation(a, b):
    return math.atan2(b[1] - a[1], b[0] - a[0])


def about(p, m):
    return Matrix.Translation(p) @ m @ Matrix.Translation(-Vector(p))


def reach(wrist):
    """Share of the arm's length the wrist (radius from the turret axis, y) takes."""
    return math.hypot(wrist[0] - Lo.TURRET_R, wrist[1] - Lo.SHOULDER[1]) / (Lo.UPPER_L + Lo.FORE_L)


def bay_wrist(scale):
    """Wrist (radius, y) in the arm's plane when the claws hold a container of this size on its cradle."""
    return Lo.RING_C, Lo.BAY_Y + Lo.CAP_H * scale + Lo.HEAD_L


def hold_angle(scale):
    """Opening of the claws around a neck of this size (deg), as LoaderArm.HoldAngle."""
    return math.degrees(math.asin((scale - 1) * Lo.NECK_R / 0.82))


def pose(azimuth=Lo.RAIL_A, ride=0.0, slew=0.0, wrist=Lo.WRIST, claws=0.0):
    """Unity-space transforms (rest -> posed) per part. wrist = (radius, y) in the arm's plane with the carriage at the
    bottom of its travel; radius counts from the barrel axis at slew 0."""
    base = Matrix.Rotation(math.radians(azimuth - Lo.RAIL_A), 4, 'Y') @ Matrix.Translation(UP * ride)
    at = lambda q: Lo.plane(q[0], q[1])     # noqa: E731
    sh, el, wr = Lo.SHOULDER, Lo.elbow_of(wrist), wrist
    axis = Lo.plane(Lo.TURRET_R, 0)
    turret = base @ about(axis, Matrix.Rotation(math.radians(slew), 4, 'Y'))
    up = turret @ about(at(sh), Matrix.Rotation(elevation(sh, el) - elevation(sh, Lo.ELBOW), 4, AXIS))
    fore = turret @ Matrix.Translation(at(el) - at(Lo.ELBOW)) @ about(at(Lo.ELBOW), Matrix.Rotation(elevation(el, wr) - elevation(Lo.ELBOW, Lo.WRIST), 4, AXIS))
    hand = turret @ Matrix.Translation(at(wr) - at(Lo.WRIST))
    out = {n: base for n in CARRIAGE}
    out.update({"SE_Arm_Turret": turret, "SE_Arm_Upper": up, "SE_Arm_Fore": fore, "SE_Arm_Wrist": hand})
    tip = Lo.plane(*Lo.TIP)
    for k, n in enumerate(CLAWS):
        a = Lo.RAIL_A + 120 * k
        hinge = tip + K.polar(CLAW_R, a, CLAW_Y)
        out[n] = hand @ about(hinge, Matrix.Rotation(math.radians(claws), 4, K.polar(1, a).cross(UP)))
    out["tip"] = hand @ tip
    return out


def blender(m):
    """The Unity-space transform as a Blender matrix."""
    return C @ m @ C.inverted()
