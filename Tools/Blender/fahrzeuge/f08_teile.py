"""Moving parts of the transport drone (f08_towdrone.py). Not a vehicle module."""
import math

from mathutils import Vector

from f08_mass import (AERIAL, ARM, ARM_A, BEACON, CLAW_P, CLAW_Q, DRUM_R, DUCT_IN, DUCT_OUT, ELBOW, EYE, FAIRLEAD, FAN, FLAP, FLAME_IN, FORE_D, FORE_L, FOOT_H,
                      HOOK, LAMP, LEG_EXT, LEG_LEN, MOUTH, ROTORS, SIDE, TORCH, WINCH, Stift, claw_frames, foot, hip, leg_axis, leg_dir, side, yaw_of, zy)
from fahrzeug_kit import K, X, Y, Z, add_faces, axis_frame, ball, bone_frame, fan, sector, shell

UPV = Vector(Y)


# ------------------------------------------------------------------ nacelles
def nacelle(r, g, i):
    """Duct in armour rings with a dark ribbed channel, light ring below, bumper on the outer corner, motor on five vanes.
    A stub shaft on the inner side runs in the tilt bearing of the boom."""
    c, b = ROTORS[i], Stift(g)
    sx, sz = side(i)
    if r.lod == 2:
        shell(g, c, Y, [(DUCT_IN, -0.076, "graphite_dark"), (0.300, -0.088, "graphite"), (DUCT_OUT, 0.030, "hull_shade"), (0.290, 0.090, "hull_shade")], 30)
    elif r.lod == 1:
        shell(g, c, Y, [(DUCT_IN, -0.078, "glow_cyan"), (0.276, -0.090, "hull_dark"), (0.314, -0.078, "hull_dark"), (0.314, -0.036, "graphite_dark"),
                        (0.302, -0.034, "graphite_dark"), (0.302, 0.030, "graphite_dark"), (DUCT_OUT, 0.034, "hull_shade"), (0.310, 0.082, "hull_shade"), (0.270, 0.086, "graphite"),
                        (DUCT_IN, 0.058, "graphite_dark")], 32)
    else:
        shell(g, c, Y, [(DUCT_IN, -0.078, "glow_cyan"), (0.276, -0.090, "graphite"), (0.302, -0.088, "hull_dark"), (0.315, -0.066, "hull_dark"),
                        (0.315, -0.038, "graphite_dark"), (0.300, -0.033, "graphite_dark"), (0.300, 0.029, "graphite_dark"), (DUCT_OUT, 0.034, "hull_shade"),
                        (DUCT_OUT, 0.056, "hull_shade"), (0.308, 0.082, "hull_shade"), (0.288, 0.091, "hull_shade"), (0.267, 0.081, "graphite"), (DUCT_IN, 0.058, "graphite_dark")],
              46)
    mid = math.degrees(math.atan2(sx, sz))
    # ribs across the channel, except behind bumper and bearing
    for k in range(12 if r.lod == 0 else 0):
        a = k * 30.0 + 15
        if abs((a - mid + 180) % 360 - 180) > 34 and abs((a - (-sx * 90) + 180) % 360 - 180) > 20:
            sector(g, c, Y, [(0.294, -0.040), (0.3095, -0.040), (0.3095, 0.037), (0.294, 0.037)], a - 4, a + 4, "hull_dark", 1, lv=0)
    # bumper with hazard marks and the position light: red left, green right, amber at the tail
    if r.lod == 0:
        sector(g, c, Y, [(0.292, -0.056), (0.322, -0.056), (0.331, -0.036), (0.331, 0.040), (0.324, 0.062), (0.292, 0.066)], mid - 30, mid + 30, "safety", 6)
    else:                                                # few facets: further out, so their middle still clears the duct
        sector(g, c, Y, [(0.290, -0.056), (0.338, -0.050), (0.338, 0.044), (0.290, 0.062)], mid - 28, mid + 28, "safety", 6 if r.lod == 1 else 1)
    for e in (-1, 1):
        for q in (15.5, 22.5):
            sector(g, c, Y, [(0.320, -0.030), (0.3345, -0.030), (0.3345, 0.034), (0.320, 0.034)], mid + e * q - 1.8, mid + e * q + 1.8, "graphite_dark", 1, lv=0)
    d = Vector((sx, 0, sz)).normalized()
    b.lamp(c + d * 0.331 + Vector((0, 0.002, 0)), (0.070, 0.026, 0.006), "glow_amber" if sz < 0 else "glow_red" if sx < 0 else "glow_mint", (0, yaw_of(d), 0), lv=1)
    # lug and stub shaft of the tilt bearing
    n = Vector((-sx, 0, 0))
    b.box(c + n * 0.314, (0.046, 0.104, 0.150), "graphite", bevel=0.010, lv=1)
    b.tube(c + n * 0.330, c + n * 0.352, 0.047, "hull_dark", 16, open=1, lv=1)
    b.tube(c + n * (0.350 if r.lod < 2 else 0.284), c + n * 0.380, 0.034, "chrome", 14, chamfer=0, open=3, lv=2)
    for y, z in ((-0.036, -0.058), (-0.036, 0.058), (0.036, -0.058), (0.036, 0.058)):
        b.nut(c + n * 0.337 + Vector((0, y, z)), n, 0.0085, 0.005)
    # motor and vanes
    prof = [(0, -0.104), (0.034, -0.102), (0.050, -0.084), (0.056, -0.050), (0.056, -0.022), (0.047, -0.017), (0, -0.017)]
    b.lathe(c, Y, (prof, prof[::2], [(0, -0.110), (0.060, -0.045), (0, -0.017)])[r.lod], "graphite", (16, 16, 20)[r.lod], lv=2)
    for h in (-0.030, -0.042, -0.054):
        b.band(c, Y, 0.0555, 0.0605, h - 0.003, h + 0.003, "hull_dark", 14, lv=0)
    b.lathe(c, Y, [(0.029, -0.0990 if r.lod == 0 else -0.0880), (0.026, -0.1090), (0, -0.1100)], "glow_cyan", 12, lv=1)
    if r.lod == 2:                                       # one bar right across
        b.box(c + UPV * -0.050, (0.540, 0.040, 0.022), "graphite", bevel=0, lv=2)
        return
    count = 5 if r.lod == 0 else 3
    for k in range(count):
        a = 360.0 * k / count + 90 * sx
        v = Vector((math.sin(math.radians(a)), 0, math.cos(math.radians(a))))
        b.girder([tuple(c + v * 0.040 + UPV * -0.050) + (0.020, 0.050), tuple(c + v * 0.268 + UPV * -0.048) + (0.013, 0.040)], "graphite", cut=0, lv=2)


def rotor(r, g, i):
    """Five blades, every second rotor runs the other way."""
    c, turn, b = ROTORS[i], 1 if i % 2 == 0 else -1, Stift(g)
    fan(g, c + UPV * 0.012, Y, 0.040, 0.245, 5 if r.lod < 2 else 4, (0.078, 0.104), (38 * turn, 15 * turn), "hull_shade", "safety", sweep=-16 * turn, thick=0.11)
    b.lathe(c, Y, [(0, -0.010), (0.046, -0.010), (0.050, 0.008), (0.048, 0.030), (0.034, 0.050), (0.016, 0.060), (0, 0.062)] if r.lod < 2
            else [(0, -0.010), (0.052, 0.010), (0, 0.062)], "graphite", 14, lv=2)
    b.band(c, Y, 0.0485, 0.0535, 0.012, 0.024, "safety", 14, lv=0)
    b.nut(c + UPV * 0.058, Y, 0.012, 0.012)


# ------------------------------------------------------------------ landing gear
def leg(r, g, i):
    """Outer leg, folded below the duct: hip drum, box beam, damper, collar in which the telescope runs."""
    h, d, a = hip(i), leg_dir(i), leg_axis(i)
    b, p = Stift(g), lambda s, y=0.0: h + d * s + UPV * y
    if r.lod < 2:
        b.drum(h, a, 0.037, 0.053, "safety", 16, 0)
    row = lambda s, w, t, y=0.0: tuple(p(s, y)) + (w, t)
    b.girder([row(0.018, 0.042, 0.050), row(0.110, 0.050, 0.066), row(0.330, 0.048, 0.058), row(LEG_LEN - 0.050, 0.042, 0.046)] if r.lod < 2
             else [row(0.018, 0.050, 0.064), row(LEG_LEN - 0.030, 0.046, 0.050)], "hull_shade")
    b.girder([row(0.150, 0.054, 0.036, 0.004), row(0.300, 0.053, 0.032, 0.003)], "graphite", cut=0.2, lv=1)
    for s0 in (0.385, 0.425):
        b.girder([row(s0, 0.0535, 0.0620), row(s0 + 0.020, 0.0530, 0.0610)], "safety", cut=0.2, lv=1 if s0 < 0.4 else 0)
    b.tube(p(LEG_LEN - 0.070), p(LEG_LEN - 0.022), 0.0315, "graphite", 14, chamfer=0, lv=2 if r.lod < 2 else 1)
    b.band(p(0), d, 0.0305, 0.0345, LEG_LEN - 0.040, LEG_LEN - 0.028, "safety", 14, lv=0)
    # damper below the beam
    b.tube(p(0.080, -0.044), p(0.225, -0.044), 0.0130, "graphite_dark", 8, lv=0)
    b.tube(p(0.220, -0.044), p(0.345, -0.040), 0.0075, "chrome", 7, open=3, lv=0)
    for s0, t in ((0.082, 0.034), (0.345, 0.030)):
        b.box(p(s0, -0.036), (0.020, t, 0.024), "graphite", (0, yaw_of(d), 0), 0, lv=0)


def telescope(r, g, i):
    h, d, a = hip(i), leg_dir(i), leg_axis(i)
    b = Stift(g)
    b.tube(h + d * (LEG_LEN - LEG_EXT - 0.022), h + d * (LEG_LEN - 0.010 if r.lod < 2 else LEG_LEN), 0.0185, "chrome", 12, chamfer=0, open=1, lv=2)
    for t in (-1, 1):
        b.box(foot(i) + a * t * 0.0245 - d * 0.002, (0.010, 0.038, 0.040), "graphite", (0, yaw_of(d), 0), 0, lv=1)
    b.box(foot(i) - d * 0.019, (0.056, 0.038, 0.010), "graphite", (0, yaw_of(d), 0), 0, lv=1)


def footpad(r, g, i):
    """Round foot that stays level: the game turns it back by the angle of the leg."""
    f, a, b = foot(i), leg_axis(i), Stift(g)
    down = (0, -1, 0)
    b.tube(f - a * 0.034, f + a * 0.034, 0.0085, "iron", 8, chamfer=0, lv=0)
    b.lathe(f, down, [(0, -0.013), (0.013, -0.013), (0.016, 0.004), (0.018, 0.018), (0.030, 0.030)], "graphite", 12, lv=1)
    b.lathe(f, down, [(0, 0.022), (0.036, 0.024), (0.066, 0.036), (0.072, 0.044), (0.070, 0.054), (0, 0.054)] if r.lod < 2 else [(0, -0.012), (0.070, 0.038), (0.068, FOOT_H), (0, FOOT_H)],
            "safety", 16, lv=2)
    b.lathe(f, down, [(0.064, 0.050), (0.062, FOOT_H - 0.003), (0.058, FOOT_H), (0, FOOT_H)], "rubber", 16 if r.lod == 0 else 12, lv=1)


# ------------------------------------------------------------------ claw
def finger(r, g, k):
    """Upper half of a claw finger: hinge drum, box beam, fork round the knuckle."""
    m, _ = claw_frames(k)
    b = Stift(g, m)
    W = (0, 0, 1)
    p, q = CLAW_P, CLAW_Q
    if r.lod == 2:
        b.girder([(p.x, p.y, 0, 0.050, 0.076), (q.x, q.y, 0, 0.050, 0.076)], "graphite", up=W)
        return
    b.drum(p, W, 0.031, 0.070, "safety", 16, 0)
    b.girder([(0.436, -0.230, 0, 0.042, 0.062), (0.470, -0.300, 0, 0.060, 0.090), (0.504, -0.376, 0, 0.048, 0.080)], "hull_shade", up=W)
    b.girder([(0.471, -0.2600, 0, 0.018, 0.036), (0.5025, -0.299, 0, 0.018, 0.042), (0.5215, -0.352, 0, 0.018, 0.036)], "graphite", up=W, cut=0, lv=0)
    for s in (-1, 1):
        b.plate(b.out((q.x, q.y, 0.026), (0.473, -0.352), (0.513, -0.340)), *sorted((s * 0.0360, s * 0.0480)), "graphite", 0, lv=1)
        b.nut((q.x, q.y, s * 0.0480), (0, 0, s), 0.013, 0.006)


def talon(r, g, k):
    """Lower half: knuckle drum, armoured shin with rubber pads, dark hooked tip that reaches below the load."""
    _, m = claw_frames(k)
    b = Stift(g, m)
    W, q = (0, 0, 1), CLAW_Q
    if r.lod == 2:
        b.girder([(q.x, q.y, 0, 0.048, 0.080), (0.470, -0.788, 0, 0.050, 0.098)], "hull_shade", up=W)
        b.girder([(0.476, -0.760, 0, 0.040, 0.076), (0.456, -0.822, 0, 0.040, 0.070), (0.340, -0.862, 0, 0.012, 0.030)], "graphite", up=W)
        return
    b.drum(q, W, 0.0275, 0.066, "safety", 14, 0)
    b.girder([(0.518, -0.436, 0, 0.036, 0.058), (0.506, -0.560, 0, 0.056, 0.106), (0.490, -0.680, 0, 0.052, 0.100), (0.470, -0.788, 0, 0.044, 0.078)], "hull_shade", up=W)
    b.girder([(0.484, -0.728, 0, 0.062, 0.104), (0.4785, -0.758, 0, 0.060, 0.099)], "safety", up=W, cut=0.2, lv=1)
    b.girder([(0.4785, -0.742, 0, 0.034, 0.064), (0.4685, -0.796, 0, 0.035, 0.066), (0.446, -0.830, 0, 0.032, 0.062), (0.402, -0.852, 0, 0.024, 0.050),
              (0.340, -0.863, 0, 0.010, 0.028)], "graphite", up=W)
    b.girder([(0.4500, -0.560, 0, 0.072, 0.072), (0.4410, -0.690, 0, 0.058, 0.068)], "rubber", up=W, cut=0, lv=1)
    for i in range(3):                                  # grooves of the pad
        y = -0.594 - i * 0.032
        b.box((0.4165 - i * 0.0005, y, 0), (0.014, 0.010, 0.078), "graphite_dark", bevel=0, lv=0)
    b.girder([(0.5385, -0.545, 0, 0.016, 0.040), (0.5215, -0.690, 0, 0.016, 0.036)], "graphite", up=W, cut=0, lv=0)


# ------------------------------------------------------------------ winch and hook
def drum(r, g):
    b, c = Stift(g), WINCH
    b.tube(c - Vector((0.098, 0, 0)), c + Vector((0.098, 0, 0)), 0.022, "chrome", 10, chamfer=0, open=3, lv=1)
    if r.lod == 0:                                      # rope layers
        prof = [(0.040, -0.066)]
        for i in range(8):
            x = -0.063 + i * 0.018
            prof += [(DRUM_R - 0.005, x - 0.0085), (DRUM_R, x - 0.003), (DRUM_R, x + 0.003)]
        b.lathe(c, X, prof + [(DRUM_R - 0.005, 0.0725), (0.040, 0.0735)], "hose", 16, lv=0)
    else:
        b.tube(c - Vector((0.070, 0, 0)), c + Vector((0.070, 0, 0)), DRUM_R, "hose", 16, chamfer=0, open=3, lv=2)
    for s in (-1, 1):
        n = Vector((s, 0, 0))
        b.tube(c + n * 0.068, c + n * 0.080, 0.087, "safety", (32, 20, 20)[r.lod], lv=2)
        for k in range(6):                              # six dark pockets show the turning
            a = math.radians(60 * k)
            o = Vector((0, math.sin(a), math.cos(a)))
            b.tube(c + n * 0.076 + o * 0.060, c + n * 0.0835 + o * 0.060, 0.0145, "graphite_dark", 7, chamfer=0, open=1, lv=0)
        b.tube(c + n * 0.078, c + n * 0.0865, 0.032, "graphite", 12, open=1, lv=0)


def swivel(r, g):
    c = FAIRLEAD
    ball(g, c, 0.019, "chrome", 10, lv=0)
    Stift(g).tube(c + Vector((0, -0.012, 0)), c + Vector((0, -0.036, 0)), 0.0125, "safety", 10, chamfer=0, lv=1)


def cable(r, g):
    Stift(g).tube(FAIRLEAD, HOOK + UPV * (0 if r.lod < 2 else -0.030), 0.0070, "hose", 7, chamfer=0, open=1 if r.lod < 2 else 3, lv=2)


def hook(r, g):
    """Ballast block with warning marks, swivel, forged hook with safety latch; slim enough for the shaft."""
    b, c = Stift(g), HOOK
    b.ring(c - Vector((0.008, 0, 0)), X, 0.009, 0.0185, 0, 0.016, "iron", 12, chamfer=0, lv=1)
    b.lathe(c, (0, -1, 0), [(0, 0.010), (0.020, 0.012), (0.040, 0.030), (0.040, 0.078), (0.026, 0.092), (0, 0.092)] if r.lod < 2 else [(0, -0.004), (0.046, 0.054), (0, 0.112)], "safety", 12 if r.lod < 2 else 20, lv=2)
    b.band(c, (0, -1, 0), 0.040, 0.0435, 0.044, 0.062, "graphite_dark", 12, lv=1)
    b.tube(c + Vector((0, -0.088, 0)), c + Vector((0, -0.104, 0)), 0.017, "iron", 8, open=1, lv=1)
    steps = (11, 6, 2)[r.lod]
    rows = [(0, -0.098, 0, 0.022, 0.026), (0, -0.116, 0, 0.022, 0.026)]
    for i in range(steps + 1):
        a = math.radians(118 + 232 * i / steps)
        w = 0.026 - 0.014 * max(0.0, i / steps - 0.45) / 0.55
        rows.append((0.004 + 0.034 * math.cos(a), -0.158 + 0.034 * math.sin(a), 0, w, w + 0.004))
    b_ = Stift(g, K.trs(c))
    b_.girder(rows, "iron", up=Z, cut=0.26)
    b_.box((0.026, -0.130, 0), (0.007, 0.050, 0.012), "chrome", (0, 0, 30), 0, lv=0)


# ------------------------------------------------------------------ head
def fork(r, g):
    """Yoke of the head: turns below the brow."""
    b, c, q = Stift(g), EYE, Stift(g, SIDE)
    b.tube(c + UPV * 0.128, c + UPV * 0.150, 0.043, "safety", 18, open=2, lv=1)
    b.box(c + UPV * 0.122, (0.268, 0.020, 0.062), "graphite", bevel=0.005, lv=2)
    for s in (-1, 1):
        q.plate(q.out((c.z, c.y, 0.032), (c.z - 0.025, c.y + 0.122), (c.z + 0.025, c.y + 0.122)), *sorted((s * 0.1150, s * 0.1310)), "graphite", 0.004, lv=2 if r.lod < 2 else 1)
        b.tube((s * 0.130, c.y, c.z), (s * 0.140, c.y, c.z), 0.023, "safety", 14, open=1, lv=1)
        b.nut((s * 0.140, c.y, c.z), (s, 0, 0), 0.010, 0.004)


def eye(r, g):
    """Sensor block between the forks: large lens, range finder, work light."""
    b, c = Stift(g), EYE
    q = Stift(g, bone_frame(c, Z, Y, X))
    q.plate([(0.078, 0.052), (0.046, 0.084), (-0.046, 0.084), (-0.084, 0.046), (-0.084, -0.046), (-0.046, -0.084), (0.046, -0.084), (0.078, -0.052)],
            -0.088, 0.088, "hull", 0.006, lv=2)
    b.tube(c - Vector((0.118, 0, 0)), c + Vector((0.118, 0, 0)), 0.015, "chrome", 10, chamfer=0, open=3, lv=1)
    b.box(c + Vector((0, 0, 0.076)), (0.158, 0.092, 0.010), "graphite_dark", bevel=0, lv=1)
    m = c + Vector((-0.030, 0, 0))
    b.ring(m, Z, 0.034, 0.0435, 0.076, 0.0885, "chrome", 20, chamfer=0.0015, lv=1)
    b.lathe(m, Z, [(0.0355, 0.0790), (0.030, 0.0860), (0.018, 0.0900), (0.0165, 0.0885), (0, 0.0885)] if r.lod < 2 else [(0.044, 0.070), (0.040, 0.0880), (0, 0.0900)],
            "glow_cyan", 18 if r.lod < 2 else 24, lv=2)
    b.lathe(m, Z, [(0.0135, 0.0860), (0.0115, 0.0915), (0, 0.0925)], "dial", 12, lv=0)
    for x, y, rad, col in ((0.047, 0.018, 0.019, "glow_amber"), (0.047, -0.025, 0.013, "glow_cyan")):
        b.ring(c + Vector((x, y, 0)), Z, rad - 0.004, rad + 0.003, 0.076, 0.0865, "graphite", 12, chamfer=0, lv=0)
        b.lathe(c + Vector((x, y, 0)), Z, [(rad - 0.003, 0.077), (rad - 0.005, 0.0840), (0, 0.0850)], col, 10, lv=1)
    for i in range(3):
        b.box(c + Vector((0, 0.030 - i * 0.030, -0.084)), (0.130, 0.012, 0.010), "graphite", bevel=0, lv=0)
    b.box(c + Vector((0, 0.084, 0.010)), (0.100, 0.006, 0.046), "graphite", bevel=0, lv=0)


BLADE_IN, BLADE_OUT = 0.1015, 0.1060


def blade(r, g, up):
    """Eyelid of the head: slice of a drum shell round the ear axis, a cheek plate at each end."""
    c, b = EYE, Stift(g)
    reach = 0.0960 if up > 0 else 0.1035                # the cheeks of the lower lid run outside those of the upper one
    a0, a1 = 50.0, 140.0
    n = (8, 4, 3)[r.lod]
    verts, faces, colors = [], [], []
    for i in range(n + 1):
        d = zy(up * (a0 + (a1 - a0) * i / n))
        for x, rad in ((-reach, BLADE_IN), (reach, BLADE_IN), (reach, BLADE_OUT), (-reach, BLADE_OUT)):
            verts.append(tuple(c + d * rad + Vector((x, 0, 0))))
    for i in range(n):
        k = i * 4
        faces += [(k + j, k + (j + 1) % 4, k + 4 + (j + 1) % 4, k + 4 + j) for j in range(4)]
        colors += ["safety" if i == 0 else "hull_dark"] * 4
    faces += [(3, 2, 1, 0), tuple(n * 4 + j for j in range(4))]
    add_faces(g, verts, faces, colors + ["safety", "hull_dark"])
    q = Stift(g, SIDE)
    cheek = [zy(up * a, 0.1035) for a in (54, 78, 112, 136)] + [zy(up * 200, 0.026), zy(up * 270, 0.024), zy(up * 340, 0.026)]
    poly = [(c.z + v.z, c.y + v.y) for v in cheek]
    for s in (-1, 1):
        q.plate(poly, *sorted((s * (reach - 0.0062), s * (reach - 0.0016))), "hull_dark", 0, lv=1)


# ------------------------------------------------------------------ welding arm
def upper_arm(r, g):
    """Two plates like the handle of a pocket knife; the forearm folds in between."""
    b, q = Stift(g), Stift(g, SIDE)
    a, e = ARM, ELBOW
    for s in (-1, 1):
        q.plate(q.out((a.z, a.y, 0.030), (e.z, e.y, 0.024)), *sorted((a.x + s * 0.0195, a.x + s * 0.0285)), "hull", 0.003 if r.lod == 0 else 0, lv=2 if r.lod < 2 or s > 0 else 1)
        b.tube((a.x + s * 0.028, a.y, a.z), (a.x + s * 0.037, a.y, a.z), 0.023, "safety", 14, open=1, lv=1)
        b.nut((a.x + s * 0.037, a.y, a.z), (s, 0, 0), 0.010, 0.004)
        b.tube((a.x + s * 0.028, e.y, e.z), (a.x + s * 0.035, e.y, e.z), 0.018, "safety", 12, open=1, lv=1)
        d = zy(ARM_A)
        b.girder([tuple(a + d * 0.055 + Vector((s * 0.0285, 0, 0))) + (0.007, 0.020), tuple(a + d * 0.195 + Vector((s * 0.0285, 0, 0))) + (0.007, 0.016)], "graphite", cut=0, lv=0)
    m = a + zy(ARM_A, 0.060)
    b.girder([tuple(m + UPV * 0.013) + (0.048, 0.016), tuple(a + zy(ARM_A, 0.130) + UPV * 0.012) + (0.048, 0.014)], "graphite", cut=0, lv=1)


def forearm(r, g):
    b, e, d = Stift(g), ELBOW, FORE_D
    v = Vector((0, d.z, -d.y))                          # local up of the folded forearm
    v = v if v.y > 0 else -v
    b.drum(e, X, 0.0215, 0.036, "graphite", 14, 0, lv=1)
    b.tube(e - Vector((0.0245, 0, 0)), e + Vector((0.0245, 0, 0)), 0.010, "iron", 8, chamfer=0, open=3, lv=1)
    b.girder([tuple(e + d * 0.010) + (0.028, 0.032), tuple(e + d * 0.110) + (0.024, 0.028)], "hull", up=tuple(v), lv=2 if r.lod < 2 else 1)
    b.tube(e + d * 0.095, e + d * 0.136, 0.0165, "graphite", 12, chamfer=0, lv=1)
    if r.lod < 2:
        b.ring(e, d, 0.0125, 0.0180, 0.130, FORE_L, "chrome", 12, chamfer=0, lv=1)
        b.band(e, d, 0.0180, 0.0195, 0.186, 0.196, "safety", 12, lv=0)
    else:
        b.tube(e, MOUTH, 0.018, "hull", 14, lv=2)


def flame(r, g):
    """Torch flame: deep in the nozzle at rest, in front of its mouth while welding."""
    Stift(g).lathe(TORCH, FORE_D, [(0, 0), (0.0045, 0.001), (0.0074, 0.010), (0.0056, 0.028), (0, 0.048)], "glow_amber", 10, lv=1)


# ------------------------------------------------------------------ small parts
def flap(r, g, s):
    """Louvred cooling flap, hinge at its front edge."""
    b = Stift(g)
    h = Vector((s * FLAP.x, FLAP.y, FLAP.z))
    f = Stift(g, bone_frame(h + Vector((0, 0, -0.150)), Z, Y, (s, 0, 0)))
    f.box((0, 0, 0), (0.288, 0.146, 0.010), "hull", bevel=0.003, lv=2 if r.lod < 2 else 2)
    for i in range(4):
        f.box((-0.104 + i * 0.062, 0, 0.0055), (0.030, 0.108, 0.014), "graphite_dark" if r.lod else "graphite", (0, 16, 0), 0, lv=1)
    f.box((0.128, 0, 0.006), (0.018, 0.146 - 0.012, 0.010), "safety", bevel=0, lv=1)
    b.tube(h + Vector((0, -0.060, 0)), h + Vector((0, 0.058, 0)), 0.0070, "iron", 8, chamfer=0, lv=0)


def beacon(r, g):
    """Rotating warning light: two lenses back to back between orange discs."""
    b, c = Stift(g), BEACON
    b.tube(c + UPV * (-0.006 if r.lod < 2 else -0.036), c + UPV * 0.060, 0.032, "graphite_dark", 14, chamfer=0, open=3 if r.lod < 2 else 1, lv=2)
    for e in (-1, 1):
        sector(g, c, Y, [(0.028, 0.012), (0.038, 0.014), (0.038, 0.050), (0.028, 0.052)], 90 * e - 52, 90 * e + 52, "glow_amber", (5, 4, 1)[r.lod], lv=2)
    b.lathe(c, Y, [(0, 0.054), (0.036, 0.054), (0.041, 0.058), (0.041, 0.064), (0.028, 0.074), (0, 0.077)], "safety", 16, lv=1)
    b.lathe(c, Y, [(0, 0.002), (0.040, 0.002), (0.040, 0.009), (0, 0.011)], "safety", 16, lv=0)


def lamp(r, g):
    b = Stift(g)
    low = 0 if r.lod < 2 else 0.030
    b.box(LAMP + Vector((0, 0.003 - low / 2, 0)), (0.034, 0.016 + low, 0.056), "glow_mint", bevel=0, lv=2)


def aerial(r, g):
    b, c = Stift(g), AERIAL
    b.tube(c + UPV * -0.006, c + UPV * 0.026, 0.0085, "safety", 10, 0.0055, lv=1)
    b.tube(c + UPV * 0.022, c + UPV * 0.300, 0.0032, "graphite_dark", 6, 0.0020, open=3, lv=1)
    b.tube(c + UPV * 0.292, c + UPV * 0.314, 0.0070, "safety", 8, lv=1)


def ventilator(r, g):
    """Fan of the power cells in the tail."""
    back = (0, 0, -1)
    fan(g, FAN, back, 0.016, 0.0725, 7, (0.030, 0.044), (42, 26), "hull_shade", sweep=18, thick=0.10, lv=1, fine=False)
    Stift(g).lathe(FAN, back, [(0, -0.011), (0.021, -0.011), (0.021, 0.004), (0.013, 0.012), (0, 0.013)], "safety", 12, lv=1)
