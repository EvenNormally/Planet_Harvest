"""Orbital station: the poses the game drives, for the audit and the pictures of the kit (plain Python, no Blender).

The same rules as Assets/_Game/Station/StationArmIk.cs, UpgradeBayRules.cs (Joint) and StationShutters.cs (StationShutterRules): who
changes one side changes the other. Angles in degrees about the axes of the model (st_contract.json)."""
import math

import station_layout as L

LIMIT = {"Base": (-100.0, 100.0), "Shoulder": (0.0, 100.0), "Elbow": (-125.0, 0.0), "Wrist": (-12.0, 80.0)}      # of arm A, mirrored for B
READY = (1.12, 1.45, 50.0)              # distance of the tip from the axis of the turntable, height over the floor, pitch from "down"
# share of the way of the whole arm in which a joint moves: the base first, the wrist last; on the way back the other way round
WINDOW = {"Base": (0.0, 0.55), "Shoulder": (0.12, 0.80), "Elbow": (0.22, 0.95), "Wrist": (0.45, 1.0)}
TOOL_LENGTH = {1: L.TOOL_LONG, 2: L.TOOL_LONG, 3: L.TOOL_SCAN}


def ease(a, b, t):
    t = min(1.0, max(0.0, (t - a) / (b - a)))
    return t * t * (3 - 2 * t)


def wrap(a):
    return (a + 180) % 360 - 180


def tip_of(tool=1):
    """(towards the table, up) of a tip from the wrist while the arm rests."""
    t = math.radians(L.TOOL_TILT)
    return L.TOOL_FOOT[0] + math.sin(t) * TOOL_LENGTH[tool], L.ARM_NECK_Y - L.ARM_WRIST[1] - L.TOOL_FOOT[1] - math.cos(t) * TOOL_LENGTH[tool]


def two_bone(x, y, u, l):
    far, near, d = (u + l) * 0.9995, abs(u - l) + (u + l) * 0.02, math.hypot(x, y)
    line, inside = math.atan2(y, x), near <= d <= far
    d = min(max(d, near), far)
    a = line + math.acos(max(-1.0, min(1.0, (u * u + d * d - l * l) / (2 * u * d))))
    return inside, math.degrees(a), math.degrees(math.atan2(d * math.sin(line) - u * math.sin(a), d * math.cos(line) - u * math.cos(a)))


def solve(distance, height, pitch, tool=1):
    """Joint angles of arm A that put a tip over the table; (reached, {joint: degrees}). The plane of the arm runs through both axes."""
    s, e, w = (L.ARM_U, L.ARM_SHOULDER_Y), L.ARM_ELBOW, L.ARM_WRIST
    upper, fore = (s[0] - e[0], e[1] - s[1]), (e[0] - w[0], w[1] - e[1])          # towards the table, up
    rest = [math.degrees(math.atan2(v[1], v[0])) for v in (upper, fore)]
    away = math.hypot(L.ARM_U, L.TABLE_W - L.ARM_W["A"])
    psi = math.radians(pitch - L.TOOL_TILT)
    r, y = tip_of(tool)
    r, y = r * math.cos(psi) - y * math.sin(psi), r * math.sin(psi) + y * math.cos(psi)
    inside, a, b = two_bone(away - distance - r, -(height - y - s[1]), math.hypot(*upper), math.hypot(*fore))
    shoulder = wrap(-a - rest[0])
    elbow = wrap(-b - rest[1]) - shoulder
    out = {"Base": math.degrees(math.atan2(L.TABLE_W - L.ARM_W["A"], L.ARM_U)), "Shoulder": shoulder, "Elbow": elbow, "Wrist": pitch - L.TOOL_TILT - shoulder - elbow}
    return inside and all(LIMIT[k][0] - 1e-6 <= v <= LIMIT[k][1] + 1e-6 for k, v in out.items()), out


def turns(name, joints, share=1.0):
    """Turns of the parts of an arm; share = how far on the way from rest."""
    out = {}
    for joint, angle in joints.items():
        out[f"ST_Arm{name}_{joint}"] = round(angle * ease(*WINDOW[joint], share) * (1 if name == "A" or joint == "Base" else -1), 4)
    return out


def both(distance, height, pitch, tool=1, a=1.0, b=1.0):
    """Both arms at one pose over the table; a, b = how far on their way."""
    ok, joints = solve(distance, height, pitch, tool)
    if not ok:
        raise ValueError(f"the arms do not reach {distance, height, pitch, tool}: {joints}")
    out = {**turns("A", joints, a), **turns("B", solve(distance, height, pitch)[1], b)}
    if tool > 1:
        out["ST_ArmA_Head"] = L.TOOL_STEP * (tool - 1)
    return out


SHUTTER_RANK = {1: 0, 2: 1, 3: 0, 4: 1, 5: 2, 6: 3, 7: 2}


def shutters(open_, motion):
    """Turns of all shutters while the cupola is at open_ (0 shut .. 1 open); motion = {part: amount}."""
    out = {}
    for n, rank in SHUTTER_RANK.items():
        name = f"ST_Shutter_{n:02d}"
        out[name] = motion[name] * (1 - ease(rank / 6, rank / 6 + 0.5, open_))
    return out
