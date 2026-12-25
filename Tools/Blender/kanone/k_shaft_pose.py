"""Planet Harvest · Orbital cannon: poses of the climbing gear for renders and checks, the same movement the game drives.

The shaft is fixed to the planet and the platform sinks by `travel`. The renders keep the platform where it is, so here the
shaft rises by `travel` instead: relative to each other that is the same. A pinion rolls down its rack, turning about
cross(up, radial) by + travel / pitch radius (component formula, the same sign in Unity's Quaternion.AngleAxis); a released
jaw stands ph_travel_max further out."""
import math

from mathutils import Matrix, Vector

import k_kit as K
import k_layout as Lo

UP = Vector((0, 1, 0))
SEGMENT, FOOT = "SE_Shaft_Segment", "SE_Shaft_Foot"
PINIONS = tuple("SE_Shaft_Pinion_%02d" % k for k in range(1, 7))
CLAMPS = tuple("SE_Shaft_Clamp_%02d" % k for k in range(1, 7))


def radial(pivot):
    return Vector((pivot.x, 0, pivot.z)).normalized()


def pinion(pivot, travel, r=Lo.PINION_R):
    """Rest -> posed (Unity space) of the pinion with this pivot after the platform sank by `travel`."""
    return Matrix.Translation(pivot) @ Matrix.Rotation(travel / r, 4, UP.cross(radial(pivot))) @ Matrix.Translation(-pivot)


def clamp(pivot, release, way=Lo.CLAMP_TRAVEL):
    """release 0 = closed on the rail, 1 = open."""
    return Matrix.Translation(radial(pivot) * way * release)


def shaft(travel, index=0):
    """Segment `index` of the stack (0 = the modelled one, counted downwards)."""
    return Matrix.Translation(UP * (travel - index * Lo.SHAFT_SEG))


def foot(travel):
    """The anchor on the heart (its top at Lo.ANCHOR_TIP in the renders), fixed to the planet like the shaft."""
    return Matrix.Translation(UP * (Lo.ANCHOR_TIP - Lo.FOOT_Y + travel))


def poses(pivots, travel=0.0, release=0.0):
    """{part: Unity-space transform} for pivots = {part: Vector}; shaft and anchor come from shaft() and foot()."""
    out = {n: pinion(pivots[n], travel) for n in PINIONS}
    out.update({n: clamp(pivots[n], release) for n in CLAMPS})
    return out


def cut(y, top=Lo.SHAFT_TOP):
    """Height of a shaft vertex after the game's cut: whatever stands above the roof of the well is pressed onto the plane."""
    return min(y, top)
