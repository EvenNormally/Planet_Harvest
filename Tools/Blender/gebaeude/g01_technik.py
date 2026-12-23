"""g01 workshop · machinery the assembly drives: crane, hoist and gripper, scan ring, scissor lift, the two assembly arms.

Names, pivots, axes and ranges are the rig contract of Assets/_Game/Buildings/WorkshopLayout.cs. solve() repeats the arm solver of
WeldingArm.cs, so the audit and the renders pose the arms exactly like the game does.
"""
import math

from mathutils import Matrix, Vector

from gebaeude_kit import X, Y, Z, bone_frame, cut_rect
from g01_formen import FL, Form, across, moving, plan, polar
from g01_halle import CHANNEL, LIFT

POSTS = [(x, z) for x in (-6.60, 1.255) for z in (-4.06, 2.06)]
RAILS = (-4.24, 2.24)                        # z of the crane runways
CRANE = (0.55, 4.0, -1.0)
CRANE_X, CRANE_Z, STAGE, SCAN, LIFT_UP = -5.9, 1.2, -1.0, -3.3, 1.2
WHEEL, ROLLER = 0.095, 0.05                  # drive wheels of bridge and trolley

ARMS = ({"foot": (-5.35, 0.54, 2.72), "side": 1}, {"foot": (0.35, 0.54, -4.58), "side": -1})
UPPER, FORE, HEAD, SHOULDER_Y = 1.60, 1.55, 0.45, 1.0
REST = (103.0, -49.0, -90.0)                 # directions of upper arm, forearm and head at rest (seen from the arm's side)


def joints(i):
    """Shoulder, elbow, wrist and tip of an arm at rest."""
    (x, _, z), s = ARMS[i]["foot"], ARMS[i]["side"]
    out = [Vector((x, SHOULDER_Y, z))]
    for length, angle in zip((UPPER, FORE, HEAD), REST):
        a = math.radians(angle)
        out.append(out[-1] + Vector((s * math.cos(a) * length, math.sin(a) * length, 0)))
    return out


def solve(i, tip, weight=1.0):
    """Turns {part: (axis, degrees)} that bring the tip of arm i towards a hall point, as WeldingArm.Solve does."""
    s, (fx, _, fz) = ARMS[i]["side"], ARMS[i]["foot"]
    dx, dz = tip[0] - fx, tip[2] - fz
    turn = math.degrees(math.atan2(s * -dz, s * dx))                    # signed angle about up from (side, 0, 0)
    tilt = math.radians(50)
    x, y = math.hypot(dx, dz) - HEAD * math.cos(tilt), tip[1] - SHOULDER_Y + HEAD * math.sin(tilt)
    reach = min(max(math.hypot(x, y), abs(UPPER - FORE) + 0.02), UPPER + FORE - 0.02)
    aim = math.atan2(y, x)
    up = aim + math.acos(min(1, max(-1, (UPPER ** 2 + reach ** 2 - FORE ** 2) / (2 * UPPER * reach))))
    down = math.atan2(math.sin(aim) * reach - math.sin(up) * UPPER, math.cos(aim) * reach - math.cos(up) * UPPER)

    def delta(a, b):
        return (b - a + 180) % 360 - 180
    a, b, c = delta(REST[0], math.degrees(up)), delta(REST[1], math.degrees(down)), delta(REST[2], -50)
    axis = (0, 0, s)
    return {f"Schweissarm{i}": (Y, turn * weight), f"Oberarm{i}": (axis, a * weight), f"Unterarm{i}": (axis, delta(a, b) * weight),
            f"Werkzeugkopf{i}": (axis, delta(b, c) * weight)}


# ------------------------------------------------------------------ bay frame, runways, scan ring
def bay_frame(r, p):
    """Corner rails of the scan ring and the crane's runways under the roof beams (fixed)."""
    b, top = Form(p), plan(p)
    for x, z in POSTS:
        sx, sz = (1 if x > 0 else -1), (1 if z > 0 else -1)
        top.plate(cut_rect(x - 0.035, x + 0.035, z - 0.035, z + 0.035), FL - 0.03, 4.52, "hull_shade", lv=1)
        top.plate(cut_rect(x - 0.045, x + 0.045, z - (0.09 if sz < 0 else 0.028), z + (0.028 if sz < 0 else 0.09)), FL - 0.02, FL + 0.16, "safety")
        # toothed belt of the ring's drive on the outer face, motor above it
        a, c = sorted((z + sz * 0.030, z + sz * 0.043))
        top.span((x - 0.014, x + 0.014), (a, c), (FL + 0.1, 4.0), "graphite_dark")
        a, c = sorted((z + sz * 0.024, z + sz * 0.13))
        top.span((x - 0.032, x + 0.032), (a, c), (0.26, 0.42), "graphite")
    for z in RAILS:
        b.girder((-6.62, 4.24, z), (1.50, 4.24, z), Y, 0.28, 0.14, "hull_dark", 0.022, 0.024, lv=1)
        for x in (-6.50, 1.38):
            b.span((x - 0.05, x + 0.05), (4.37, 4.51), (z - 0.10, z + 0.10), "graphite", lv=1)
        for x in (-4.55, -2.2, 0.15):
            b.span((x - 0.13, x + 0.13), (4.355, 4.395), (z - 0.105, z + 0.105), "safety")
        for x in (-6.55, 1.44):                                      # end stops
            b.span((x - 0.045, x + 0.045), (4.10 - 0.05, 4.33), (z - 0.055, z + 0.055), "safety")
        s = 1 if z > 0 else -1
        for x in (-5.4, -3.4, -1.0):                                 # conductor line in its holders
            a, c = sorted((z + s * 0.008, z + s * 0.14))
            b.span((x - 0.02, x + 0.02), (4.23, 4.27), (a, c), "graphite")
        b.tube((-6.5, 4.25, z + s * 0.125), (1.4, 4.25, z + s * 0.125), 0.013, "brass", 6)


def scan_ring(r, p):
    part = moving(r, "Abtastring", (-2.7, 3.70, -1.0), p, "Slide", Y, SCAN, "scan", "scan and paint frame sweeps down over the vehicle in the bay", 14)
    top, b = plan(part), Form(part)
    x0, x1, z0, z1 = -6.64, 1.28, -3.98, 1.98
    outer, inner = cut_rect(x0, x1, z0, z1, 0.05), cut_rect(-6.56, 1.16, -3.86, 1.86, 0.05)
    top.annulus(outer, inner, 3.665, 3.775, "graphite", 0.0, 1)
    top.annulus(cut_rect(x0 + 0.02, x1 - 0.02, z0 + 0.02, z1 - 0.02, 0.05), cut_rect(-6.552, 1.152, -3.852, 1.852, 0.05), 3.705, 3.738, "glow_cyan", 0.0, 1)
    if r.lod:
        return
    for z, s in ((z0, 1), (z1, -1)):                                  # projector blocks on the long bars
        for k in range(6):
            x = -5.95 + k * 1.30
            a, c = sorted((z + s * 0.01, z + s * 0.112))
            top.span((x - 0.16, x + 0.16), (a, c), (3.66, 3.770), "hull_shade")
            a, c = sorted((z + s * 0.03, z + s * 0.09))
            top.span((x - 0.11, x + 0.11), (a, c), (3.655, 3.70), "glow_cyan")
    for x, s in ((-6.60, 1), (1.22, -1)):
        for k in range(4):
            z = -3.10 + k * 1.40
            top.span((x - 0.034, x + 0.034), (z - 0.16, z + 0.16), (3.66, 3.770), "hull_shade")
            top.span((x - 0.018, x + 0.018), (z - 0.11, z + 0.11), (3.655, 3.70), "glow_cyan")
    for x, z in POSTS:                                                # guide shoes: cheek beside the rail, roller in front of it
        sx, sz = (1 if x > 0 else -1), (1 if z > 0 else -1)
        edge = z0 if sz < 0 else z1
        a, c = sorted((edge - sz * 0.05, edge + sz * 0.020))
        top.span(tuple(sorted((x - sx * 0.05, x + sx * 0.024))), (a, c), (3.668, 3.772), "safety")
        a, c = sorted((edge - sz * 0.05, z + sz * 0.030))
        u = tuple(sorted((x - sx * 0.047, x - sx * 0.072)))
        top.span(u, (a, c), (3.670, 3.769), "safety")
        a, c = (u[0] - 0.012, u[1] - 0.003) if sx > 0 else (u[0] + 0.003, u[1] + 0.012)
        b.tube((a, 3.72, z), (c, 3.72, z), 0.022, "chrome", 10)


# ------------------------------------------------------------------ crane
def crane(r, hall):
    cx, _, cz = CRANE
    bridge = moving(r, "Kranbruecke", CRANE, hall, "Slide", X, CRANE_X, "craneX", "gantry crane carries parts from the lift into the bay", 14)
    b = Form(bridge)
    for s in (-1, 1):                                                 # box girders with orange lower edge
        x = cx + s * 0.245
        b.span((x - 0.05, x + 0.05), (3.875, 4.08), (RAILS[0] + 0.095, RAILS[1] - 0.095), "safety", 0.012 if r.lod == 0 else 0.0, lv=1)
        for k in range(8):
            z = -3.72 + k * 0.777
            a, c = sorted((x + s * 0.04, x + s * 0.058))
            b.span((a, c), (3.92, 4.035), (z - 0.29, z + 0.29), "graphite")
        b.span((x - 0.018, x + 0.018), (4.07, 4.092 - 0.004), (RAILS[0] + 0.14, RAILS[1] - 0.14), "iron")
    for z in RAILS:                                                   # end carriages around the lower flange of the runway
        for s in (-1, 1):
            a, c = sorted((z + s * 0.088, z + s * 0.108))
            b.plate([(cx - 0.54, 3.90), (cx + 0.54, 3.90), (cx + 0.54, 4.06), (cx + 0.44, 4.19), (cx - 0.44, 4.19), (cx - 0.54, 4.06)], a, c, "graphite", lv=1)
            for u in (-0.30, 0.0, 0.30):
                a, c = sorted((z + s * 0.030, z + s * 0.095))
                b.tube((cx + u, 4.157, a), (cx + u, 4.157, c), 0.028, "chrome", 10)
        b.span((cx - 0.52, cx + 0.52), (3.888, 3.904), (z - 0.115, z + 0.115), "safety", lv=1)
        for s in (-1, 1):
            b.span(tuple(sorted((cx + s * 0.50, cx + s * 0.525))), (3.895, 4.05), (z - 0.092, z + 0.092), "graphite")
            b.lathe((cx + s * 0.525, 3.97, z), (s, 0, 0), [(0, -0.01), (0.03, -0.01), (0.045, 0.02), (0.045, 0.045), (0, 0.05)], "hose", 10)
    for s in (-1, 1):                                                 # panels between the girders at their ends
        z = RAILS[0] + 0.45 if s < 0 else RAILS[1] - 0.45
        b.span((cx - 0.20, cx + 0.20), (3.95, 4.06), (z - 0.24, z + 0.24), "graphite", lv=1)
    b.box((cx, 3.985, 1.42), (0.42, 0.14, 0.30), "hull_shade", lv=1)                                # drive between the girders
    b.box((cx, 3.985, 1.22), (0.20, 0.11, 0.16), "graphite")
    for i, s in enumerate((-1, 1)):
        x, y = cx + s * 0.38, 4.10 - WHEEL - 0.004
        part = moving(r, f"Kranwelle{i}", (x, y, cz), bridge, "Turn", Z, math.degrees(CRANE_X / WHEEL), "craneX", "drive shaft and wheels roll along the runway", 14)
        q = Form(part)
        q.tube((x, y, RAILS[0] - 0.04), (x, y, RAILS[1] + 0.04), 0.02, "chrome", 8)
        for z in RAILS:
            q.lathe((x, y, z), Z, [(0, -0.045), (WHEEL * 0.62, -0.045), (WHEEL * 0.72, -0.03), (WHEEL, -0.03), (WHEEL, 0.03), (WHEEL * 0.72, 0.03), (WHEEL * 0.62, 0.045), (0, 0.045)],
                    "iron", 16)
            for k in range(3):
                e = Form(part, Matrix.Translation((x, y, z)) @ Matrix.Rotation(k * math.pi / 3, 4, 'Z'))
                e.box((0, 0, 0), (0.10, 0.014, 0.102), "safety")
    # ---- trolley
    cat = moving(r, "Krankatze", (cx, 4.13, cz), bridge, "Slide", Z, CRANE_Z, "craneZ", "trolley runs across on the two girders", 14)
    b, top = Form(cat), plan(cat)
    top.annulus(cut_rect(cx - 0.33, cx + 0.33, cz - 0.36, cz + 0.36, 0.05), cut_rect(cx - 0.105, cx + 0.105, cz - 0.105, cz + 0.105, 0.01), 4.19, 4.215, "graphite", 0.0, 1)
    for s in (-1, 1):
        a, c = sorted((cx + s * 0.300, cx + s * 0.322))
        b.span((a, c), (4.105, 4.205), (cz - 0.34, cz + 0.34), "safety", lv=1)
        a, c = sorted((cx + s * 0.165, cx + s * 0.185))
        b.span((a, c), (4.105, 4.200), (cz - 0.34, cz + 0.34), "safety")
    top.annulus(cut_rect(cx - 0.135, cx + 0.135, cz - 0.135, cz + 0.135, 0.02), cut_rect(cx - 0.092, cx + 0.092, cz - 0.092, cz + 0.092, 0.01), 4.12, 4.37, "hull_shade", 0.0, 1)
    top.annulus(cut_rect(cx - 0.150, cx + 0.150, cz - 0.150, cz + 0.150, 0.02), cut_rect(cx - 0.098, cx + 0.098, cz - 0.098, cz + 0.098, 0.01), 4.32, 4.355, "safety")
    b.box((cx - 0.02, 4.30, cz + 0.255), (0.44, 0.17, 0.14), "hull_shade", bevel=0.012, lv=1)
    b.box((cx + 0.245, 4.29, cz + 0.255), (0.12, 0.12, 0.11), "graphite")
    b.span((cx - 0.17, cx + 0.13), (4.32, 4.35), (cz + 0.30, cz + 0.332), "glow_amber")
    for s in (-1, 1):                                                 # bearings of the rope drum
        b.span(tuple(sorted((cx + s * 0.235, cx + s * 0.262))), (4.20, 4.37), (cz - 0.30, cz - 0.18), "graphite")
    drum = moving(r, "Seiltrommel", (cx, 4.315, cz - 0.24), cat, "Turn", X, 900, "hoist", "rope drum turns while the hoist runs", 14)
    q = Form(drum)
    q.lathe((cx, 4.315, cz - 0.24), X, [(0, -0.215), (0.075, -0.215), (0.075, -0.195), (0.055, -0.19), (0.055, 0.19), (0.075, 0.195), (0.075, 0.215), (0, 0.215)], "graphite", 14, lv=1)
    for k in range(7):
        q.ring((cx - 0.165 + k * 0.055, 4.315, cz - 0.24), X, 0.050, 0.062, -0.018, 0.018, "iron", 12)
    q.box((cx + 0.217, 4.315, cz - 0.24), (0.012, 0.11, 0.02), "safety")
    for i, s in enumerate((-1, 1)):
        z, y = cz + s * 0.27, 4.088 + ROLLER + 0.004
        axle = moving(r, f"Katzwelle{i}", (cx, y, z), cat, "Turn", X, math.degrees(CRANE_Z / ROLLER), "craneZ", "axle and wheels of the trolley roll on the girders", 14)
        q = Form(axle)
        q.tube((cx - 0.29, y, z), (cx + 0.29, y, z), 0.012, "chrome", 6)
        for e in (-1, 1):
            q.lathe((cx + e * 0.245, y, z), X, [(0, -0.03), (ROLLER, -0.03), (ROLLER, 0.03), (0, 0.03)], "iron", 12)
            q.box((cx + e * 0.245, y, z), (0.066, 0.06, 0.012), "safety")
    # ---- telescopic hoist: square mast in a square sleeve
    hub = moving(r, "Kranhub", (cx, 4.0, cz), cat, "Slide", Y, STAGE, "hoist", "outer stage of the telescopic hoist", 14)
    top = plan(hub)
    top.annulus(cut_rect(cx - 0.083, cx + 0.083, cz - 0.083, cz + 0.083, 0.01), cut_rect(cx - 0.068, cx + 0.068, cz - 0.068, cz + 0.068, 0.008), 3.955, 5.215, "hull_shade", 0.0, 1)
    top.annulus(cut_rect(cx - 0.105, cx + 0.105, cz - 0.105, cz + 0.105, 0.02), cut_rect(cx - 0.075, cx + 0.075, cz - 0.075, cz + 0.075, 0.011), 3.945, 4.035, "safety", 0.0, 1)
    hook = moving(r, "Kranhaken", (cx, 3.9, cz), hub, "Slide", Y, STAGE, "hoist", "inner stage with the gripper", 14)
    b, top = Form(hook), plan(hook)
    top.plate(cut_rect(cx - 0.058, cx + 0.058, cz - 0.058, cz + 0.058, 0.012), 3.88, 5.17, "chrome", lv=1)
    for s in (-1, 1):
        for k in range(11 if r.lod == 0 else 0):                       # rack teeth (stay below the sleeve's edge gap)
            b.box((cx, 4.30 + k * 0.075, cz + s * 0.0585), (0.05, 0.03, 0.010), "graphite")
    b.lathe((cx, 0, cz), Y, [(0, 3.80), (0.150, 3.80), (0.165, 3.82), (0.165, 3.875), (0.10, 3.915), (0, 3.915)], "graphite", 20, lv=1)
    b.lathe((cx, 0, cz), Y, [(0, 3.672), (0.115, 3.672), (0.130, 3.69), (0.130, 3.76), (0.09, 3.81), (0, 3.81)], "hull_dark", 20, lv=1)
    b.ring((cx, 0, cz), Y, 0.112, 0.140, 3.71, 3.735, "glow_cyan", 20)
    b.lathe((cx, 0, cz), Y, [(0, 3.660), (0.085, 3.660), (0.085, 3.68), (0, 3.68)], "glow_cyan", 16)
    r.anchor("Kranlast", (cx, 3.66, cz), hook)
    for i, (d, axis, turn) in enumerate(((X, Z, -32), ((-1, 0, 0), Z, 32), (Z, X, 32), ((0, 0, -1), X, -32))):
        d = Vector(d)
        side = Vector((0, 1, 0)).cross(d)
        for e in (-1, 1):                                              # lugs that hold the claw
            Form(hook, bone_frame((cx, 0, cz), d, Y, side)).plate([(0.12, 3.805), (0.205, 3.775), (0.205, 3.825), (0.16, 3.862), (0.12, 3.862)], *sorted((e * 0.030, e * 0.044)), "safety")
        pivot = Vector((cx, 3.80, cz)) + d * 0.185
        claw = moving(r, f"Greifklaue{i}", tuple(pivot), hook, "Turn", axis, turn, "hoist", "claw of the gripper closes round the load as the hoist goes down", 14)
        Form(claw, bone_frame((cx, 0, cz), d, Y, side)).plate([(0.172, 3.785), (0.172, 3.815), (0.36, 3.822), (0.415, 3.775), (0.425, 3.665), (0.395, 3.650), (0.375, 3.735), (0.335, 3.775)],
                                                             -0.021, 0.021, "graphite", 0.004, lv=1)
        Form(claw, bone_frame((cx, 0, cz), d, Y, side)).plate([(0.402, 3.66), (0.387, 3.72), (0.375, 3.715), (0.388, 3.655)], -0.026, 0.026, "safety")


# ------------------------------------------------------------------ parts lift
def lift(r, floor_part, hall):
    """Print frame round the parts field; it stands on two scissors that fold flat into its hollow profile."""
    part = moving(r, "Teilelift", (2.2, FL, -0.4), hall, "Slide", Y, LIFT_UP, "lift", "print frame rises round the parts that grow out of the field in the floor", 14)
    top, b = plan(part), Form(part)
    o = (CHANNEL[0] + 0.02, CHANNEL[1] - 0.02, CHANNEL[2] + 0.02, CHANNEL[3] - 0.02)
    top.annulus(cut_rect(*o, 0.0), cut_rect(*LIFT), 0.080, FL + 0.014, "graphite", 0.0, 1)
    bar = LIFT[0] - o[0]
    top.frame((o[0] + 0.003, o[1] - 0.003), (o[2] + 0.003, o[3] - 0.003), (0.002, 0.086), 0.009, "safety", lv=1)
    if r.lod < 2:
        top.annulus(cut_rect(LIFT[0] - 0.012, LIFT[1] + 0.012, LIFT[2] - 0.012, LIFT[3] + 0.012), cut_rect(LIFT[0] - 0.003, LIFT[1] + 0.003, LIFT[2] - 0.003, LIFT[3] + 0.003),
                    0.002, 0.086, "safety", 0.0, 1)
        top.frame((LIFT[0] - 0.040, LIFT[1] + 0.040), (LIFT[2] - 0.040, LIFT[3] + 0.040), (0.0875, FL + 0.020), 0.022, "glow_cyan", lv=1)
    if r.lod == 0:
        for x in (o[0] + 0.05, o[1] - 0.05):
            for k in range(8):
                z = -1.62 + k * 0.35
                top.plate([(x - 0.032, z - 0.08), (x + 0.032, z - 0.02), (x + 0.032, z + 0.08), (x - 0.032, z + 0.02)], 0.084, FL + 0.018, "hazard")
        for z in (o[2] + 0.055, o[3] - 0.055):
            for k in range(4):
                x = 1.63 + k * 0.38
                top.span((x - 0.13, x + 0.13), (z - 0.028, z + 0.028), (0.084, FL + 0.018), "hull_shade")
                top.span((x - 0.10, x + 0.10), (z - 0.010, z + 0.010), (0.088, FL + 0.022), "safety")
    z0, length = -1.6, LIFT_UP / math.sin(math.radians(30))
    for i, (x, s) in enumerate(((1.342, 0), (1.400, 1), (3.058, 0), (3.000, 1))):
        arm = moving(r, f"Scherenarm{i}", (x, 0.030, z0), floor_part if s else part, "Turn", X, -30 if s else 30, "lift",
                     "bar of the scissor under the print frame (one foot on the floor, one on the frame)", 14)
        q = across(arm, x)
        q.plate([(z0 - 0.012, 0.018), (z0 + length, 0.015), (z0 + length, 0.045), (z0 - 0.012, 0.042)], -0.0245, 0.0245, "safety" if s else "hull_shade", lv=1)


# ------------------------------------------------------------------ arms
def disc(r_out, n):
    return [(r_out * math.cos(2 * math.pi * k / n), r_out * math.sin(2 * math.pi * k / n)) for k in range(n)]


def link(part, origin, angle, side):
    """u = along the link, v = up/back of the arm, w = across (hall z)."""
    a = math.radians(angle)
    u = Vector((side * math.cos(a), math.sin(a), 0))
    return Form(part, bone_frame(tuple(origin), u, (-side * math.sin(a), math.cos(a), 0), Z))


def tongue(length, h0, h1, r_end, back=0.0, n=5):
    """Outline of a cheek: from u = 0 (height h0) to a round end of radius r_end about u = length."""
    arc = [(length + r_end * math.cos(math.radians(a)), r_end * math.sin(math.radians(a))) for a in [-80 + 160 * k / n for k in range(n + 1)]]
    return [(back, -h0)] + arc + [(back, h1)]


def arm(r, i, base):
    """base = part the fixed pedestal belongs to."""
    (x, y, z), s = ARMS[i]["foot"], ARMS[i]["side"]
    shoulder, elbow, wrist, tip = joints(i)
    b = Form(base)
    b.lathe((x, 0, z), Y, [(0, FL - 0.03), (0.36, FL - 0.03), (0.36, FL + 0.05), (0.31, FL + 0.10), (0.29, 0.46), (0.31, 0.50), (0.31, 0.532), (0, 0.532)], "graphite", 24, lv=1)
    b.ring((x, 0, z), Y, 0.27, 0.324, 0.20, 0.34, "safety", 24, lv=1)
    b.screws((x, FL + 0.050, z), Y, 0.335, 8, 0.018)
    b.box((x - s * 0.27, 0.33, z), (0.12, 0.20, 0.16), "hull_shade")
    # turret with shoulder cheeks and motor
    foot = r.part(f"Schweissarm{i}", (x, y, z))
    b = Form(foot)
    b.lathe((x, 0, z), Y, [(0, 0.543), (0.30, 0.543), (0.30, 0.60), (0.25, 0.64), (0.25, 0.745), (0.215, 0.80), (0, 0.80)], "safety", 24, lv=1)
    b.ring((x, 0, z), Y, 0.24, 0.262, 0.665, 0.70, "glow_cyan", 24)
    g = Form(foot, bone_frame(tuple(shoulder), (s, 0, 0), Y, Z))
    arc = [(0.145 * math.cos(math.radians(a)), 0.145 * math.sin(math.radians(a))) for a in range(0, 181, 30)]
    for e in (-1, 1):
        g.plate([(0.18, -0.24)] + [(0.155, -0.10)] + arc + [(-0.155, -0.10), (-0.18, -0.24)], *sorted((e * 0.100, e * 0.145)), "safety", lv=1)
        g.plate(disc(0.10, 12), *sorted((e * 0.135, e * 0.162)), "graphite")
        for k in range(5):
            g.screw((0.072 * math.cos(k * 1.2566), 0.072 * math.sin(k * 1.2566), e * 0.162), (0, 0, e), 0.012)
    g.lathe((0, 0, 0.150), Z, [(0, 0), (0.085, 0), (0.085, 0.09), (0.06, 0.12), (0, 0.12)], "hull_shade", 14)
    # upper arm: box beam with a fork for the forearm
    upper = r.part(f"Oberarm{i}", tuple(shoulder), foot)
    u = link(upper, shoulder, REST[0], s)
    u.plate(disc(0.135, 16), -0.090, 0.090, "hull_shade", lv=1)
    u.plate([(0.0, -0.105), (0.35, -0.118), (1.10, -0.088), (1.10, 0.088), (0.35, 0.105), (0.0, 0.105)], -0.078, 0.078, "hull", 0.012 if r.lod == 0 else 0, lv=1)
    u.span((0.97, 1.13), (-0.094, 0.094), (-0.132, 0.132), "graphite", 0.01 if r.lod == 0 else 0, lv=1)
    for e in (-1, 1):
        m = u.shift(1.02)
        m.plate(tongue(UPPER - 1.02, 0.080, 0.080, 0.105), *sorted((e * 0.101, e * 0.126)), "hull_shade", lv=1)
        u.plate([(UPPER + a, c) for a, c in disc(0.075, 12)], *sorted((e * 0.120, e * 0.150)), "safety")
        u.plate([(0.20, -0.055), (0.90, -0.045), (0.90, 0.045), (0.20, 0.055)], *sorted((e * 0.070, e * 0.090)), "safety")
        u.plate([(0.26, -0.030), (0.84, -0.022), (0.84, 0.022), (0.26, 0.030)], *sorted((e * 0.074, e * 0.096)), "graphite_dark")
    u.lathe((UPPER, 0, 0.145), Z, [(0, 0), (0.058, 0), (0.058, 0.055), (0.04, 0.075), (0, 0.075)], "hull_shade", 12)
    u.line([(0.16, 0.06, 0.06), (0.24, 0.150, 0.03), (0.95, 0.128, 0.03), (1.05, 0.075, 0.03)], 0.018, "hose", 0.07, 6)
    u.line([(0.16, 0.06, 0.00), (0.24, 0.142, -0.02), (0.95, 0.120, -0.02), (1.05, 0.075, -0.02)], 0.014, "safety_dark", 0.07, 6)
    for e in (-1, 1):
        for a, c in ((0.24, 0.036), (0.24, -0.036), (0.86, 0.030), (0.86, -0.030)):
            u.screw((a, c, e * 0.090), (0, 0, e), 0.009)
        for k in range(4):
            u.screw((1.05 + 0.055 * (-1) ** k, 0.052 * (1 if k < 2 else -1), e * 0.132), (0, 0, e), 0.011)
    for k in range(5):
        u.screw((UPPER + 0.050 * math.cos(k * 1.2566), 0.050 * math.sin(k * 1.2566), -0.150), (0, 0, -1), 0.009)
    for a in (0.42, 0.78):
        u.span((a - 0.02, a + 0.02), (0.08, 0.180), (-0.05, 0.062), "graphite")
    # forearm
    fore = r.part(f"Unterarm{i}", tuple(elbow), upper)
    u = link(fore, elbow, REST[1], s)
    u.plate(disc(0.100, 16), -0.090, 0.090, "graphite", lv=1)
    u.plate([(0.0, -0.076), (1.20, -0.052), (1.20, 0.052), (0.0, 0.076)], -0.066, 0.066, "safety", 0.010 if r.lod == 0 else 0, lv=1)
    u.span((1.10, 1.24), (-0.060, 0.060), (-0.086, 0.086), "graphite", lv=1)
    for e in (-1, 1):
        m = u.shift(1.15)
        m.plate(tongue(FORE - 1.15, 0.050, 0.050, 0.060), *sorted((e * 0.054, e * 0.080)), "hull_shade", lv=1)
        u.plate([(FORE + a, c) for a, c in disc(0.042, 10)], *sorted((e * 0.075, e * 0.098)), "safety")
        u.plate([(0.24, -0.040), (1.02, -0.028), (1.02, 0.028), (0.24, 0.040)], *sorted((e * 0.060, e * 0.074)), "graphite_dark")
        u.plate([(0.34, -0.012), (0.92, -0.008), (0.92, 0.008), (0.34, 0.012)], *sorted((e * 0.066, e * 0.079)), "glow_cyan")
    u.line([(0.13, 0.04, 0.0), (0.20, 0.108, 0.0), (1.05, 0.092, 0.0), (1.16, 0.04, 0.0)], 0.016, "hose", 0.06, 6)
    for a in (0.45, 0.85):
        u.span((a - 0.018, a + 0.018), (0.045, 0.112), (-0.034, 0.034), "graphite")
    # head: welding torch in the middle of a tractor beam ring
    head = r.part(f"Werkzeugkopf{i}", tuple(wrist), fore)
    u = link(head, wrist, REST[2], s)
    u.plate(disc(0.050, 12), -0.044, 0.044, "graphite", lv=1)
    u.lathe((0, 0, 0), X, [(0, 0.02), (0.034, 0.02), (0.034, 0.105), (0.072, 0.115), (0.080, 0.13), (0.080, 0.235), (0.060, 0.255), (0, 0.255)], "hull_shade", 16, lv=1)
    u.ring((0, 0, 0), X, 0.072, 0.086, 0.165, 0.195, "safety", 16)
    u.lathe((0, 0, 0), X, [(0, 0.24), (0.034, 0.24), (0.034, 0.33), (0.014, 0.40), (0.014, HEAD - 0.004), (0, HEAD)], "brass", 10, lv=1)
    u.ring((0, 0, 0), X, 0.082, 0.112, 0.315, 0.350, "graphite", 18)
    u.ring((0, 0, 0), X, 0.088, 0.106, 0.340, 0.358, "glow_cyan", 18)
    for k in range(3):
        m = u.sub(Matrix.Rotation(math.radians(30 + 120 * k), 4, 'X'))
        m.plate([(0.20, 0.060), (0.325, 0.089), (0.325, 0.098), (0.18, 0.076)], -0.010, 0.010, "graphite")
    r.anchor(f"Schweissspitze{i}", tuple(tip), head)
