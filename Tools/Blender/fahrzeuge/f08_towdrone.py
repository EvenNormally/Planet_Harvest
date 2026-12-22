"""f08 transport drone (TowDrone): petrol shell on a graphite frame, orange joints, cyan light, same family as the HoverBike.

One model for three jobs in the game: the drone fleet (Drones/DroneFleet.cs), the couriers between drone stations
(Buildings/CourierViews.cs, they carry 20-40 m3 and dock on landing pads) and the build drones of the vehicle assembly
(Vehicles/AssemblyView.cs, they weld). Many fly at once, so LOD0 stays lean (about 20k triangles).

Four ducted rotors sit on gimbals in fixed yoke rings at the end of four short arms; the ducts tip forward in flight.
Under the belly: a four-finger cargo claw around the place where the courier code hangs its cargo box (0, -0.55, 0),
a winch with cable and hook (the hook hangs low at rest like the old model), four landing legs that swing down from
under the arms and telescope out to reach y -1.2 (the courier hovers 1.2 m above its pad). In front a scanner eye with
two shutters, under the chin a welding arm for the build drones; on top a rotating beacon, status light and aerial.

Unity space, metres, z = flight direction, origin = body centre (as the old model). Conventions: fahrzeug_kit.py.
The code spins Rotor0..3 about their local y (Quaternion.Euler(0, a, 0)) and looks up "Haken": both kept.
"""
import functools
import math

from mathutils import Vector

from fahrzeug_kit import (K, X, Y, Z, Hull, Pen, Scratch, axis_frame, add_faces, ball, bone_frame, circle, fan, helix, limb, outline, patch,  # noqa: F401
                          rounded_rect, sector, shell, smooth, trs, turned)

NAME = "TowDrone"
CATEGORY = "Transport"
DESCRIPTION = ("Transportdrohne: vier Mantelrotoren auf Kardanringen, Greifer mit vier Fingern, Seilwinde mit Haken, "
               "vier Teleskop-Landebeine, Scanner-Auge, Schweissarm, Rundumlicht. Pivot = Rumpfmitte.")
SIZE = 2.4
OLD_SIZE = (2.254, 1.620, 2.054)
AO_REACH = 0.16
PARTS = ("Rotor0", "Rotor1", "Rotor2", "Rotor3", "Haken", "Statusleuchte")
ANCHORS = ("Lastpunkt", "Hakenpunkt", "Strahlpunkt", "Schweisspunkt", "Leuchtfeuerpunkt", "Fusspunkt0", "Fusspunkt1",
           "Fusspunkt2", "Fusspunkt3")

# ------------------------------------------------------------------ dimensions
# rotor centres of the old model: 0 front left, 1 front right, 2 rear left, 3 rear right (the code finds them by name)
ROTORS = (Vector((-0.82, 0.12, 0.72)), Vector((0.82, 0.12, 0.72)), Vector((-0.82, 0.12, -0.72)), Vector((0.82, 0.12, -0.72)))
DUCT_R = 0.300                                          # outer radius of a duct
YOKE_R = 0.335                                          # middle of the yoke ring (gimbal pins on +-x of the duct)
EYE = Vector((0, 0.055, 0.540))                         # centre of the scanner ball
EYE_R = 0.100
WINCH = Vector((0, -0.196, -0.060))                     # winch drum axis (x)
SWIVEL = Vector((0, -0.252, 0))                         # cable exit: pivot of the pendulum and the cable
HOOK = Vector((0, -1.020, 0))                           # hook eye at rest
REEL = 0.740                                            # the hook is reeled up by this much when loaded
CLAW_R = 0.430                                          # radius of the finger hinges
CLAW_Y = -0.215
LEG_FOLD = 65.0                                         # landing legs swing down by this angle (25 deg splay)
LEG_LEN = 0.620                                         # hip to foot joint, folded
LEG_EXT = 0.500                                         # telescope travel
ARM = Vector((0.165, -0.112, 0.400))                    # welding arm hinge under the right cheek
BEACON = Vector((0, 0.292, -0.300))
LAMP = Vector((0, 0.262, 0.070))
AERIAL = Vector((-0.150, 0.228, -0.400))
GRILL_Z = 0.150                                         # front edge (hinge) of the cooling flaps
CARGO = Vector((0, -0.55, 0))                           # where CourierViews hangs its box (0.8 x 0.5 x 0.8)

BODY = Hull([                                           # z, top, waist, bottom, half width, exponents above / below
    (0.610, 0.080, 0.050, 0.010, 0.070, 2.2, 2.2), (0.580, 0.150, 0.050, -0.055, 0.170, 2.3, 2.2),
    (0.500, 0.215, 0.048, -0.112, 0.265, 2.5, 2.3), (0.340, 0.255, 0.045, -0.148, 0.325, 2.7, 2.5),
    (0.100, 0.270, 0.045, -0.162, 0.345, 2.8, 2.6), (-0.180, 0.268, 0.045, -0.162, 0.343, 2.8, 2.6),
    (-0.380, 0.250, 0.048, -0.148, 0.312, 2.7, 2.5), (-0.500, 0.210, 0.052, -0.110, 0.250, 2.5, 2.3),
    (-0.565, 0.150, 0.056, -0.050, 0.165, 2.3, 2.2), (-0.590, 0.100, 0.058, 0.010, 0.080, 2.2, 2.2)])


def side(i):
    """(sx, sz) of rotor / leg i."""
    c = ROTORS[i]
    return (1 if c.x > 0 else -1), (1 if c.z > 0 else -1)


def hip(i):
    sx, sz = side(i)
    return Vector((sx * 0.380, -0.120, sz * 0.300))


def leg_dir(i):
    """Folded leg: horizontal, from the hip to below the rotor centre."""
    c, h = ROTORS[i], hip(i)
    return Vector((c.x - h.x, 0, c.z - h.z)).normalized()


def leg_axis(i):
    """Turn axis of leg i: + swings the folded leg down (d x -y)."""
    d = leg_dir(i)
    return Vector((d.z, 0, -d.x))


def foot(i):
    return hip(i) + leg_dir(i) * LEG_LEN


CLAW_DIRS = (Vector((0, 0, 1)), Vector((1, 0, 0)), Vector((0, 0, -1)), Vector((-1, 0, 0)))   # 0 front, 1 right, 2 rear, 3 left


def claw_axis(k):
    """+ closes finger k (tip moves inwards): y x e."""
    return Y_V.cross(CLAW_DIRS[k])


Y_V = Vector((0, 1, 0))


# ------------------------------------------------------------------ body
def body_shell(r, body):
    BODY.core(body, -0.590, 0.610, (-0.004, -0.009, -0.016)[r.lod], "graphite_dark", 12, 18)     # few facets: keep clear of the panels
    sink = (0.006, 0.026, 0.045)[r.lod]                     # the coarse body sags: seat the hidden rims deeper there
    S = functools.partial(BODY.skin, sink=sink)
    # dorsal shell: two petrol panels with the status light between them, a petrol hood over the eye
    S(body, 0.105, 0.420, 36, 144, "petrol", 0.016, corner=0.05, mirror=False, res=0.080)
    S(body, -0.490, 0.035, 36, 144, "petrol", 0.016, corner=0.05, mirror=False, res=0.085)
    S(body, 0.432, 0.579, 28, 152, "petrol", 0.021 if r.lod == 1 else 0.016, corner=0.03, mirror=False, slant=(0.0, 0.0), res=0.060)
    # flanks: light armour in front of and behind the cooling flaps, an orange band at the waist
    flank = (0.014, 0.022, 0.022)[r.lod]
    S(body, 0.185, 0.420, -26, 30, "hull", flank, corner=0.04, slant=(0.0, -0.05), res=0.080)
    S(body, -0.490, -0.185, -26, 30, "hull", flank, corner=0.04, slant=(0.0, 0.05), res=0.080)
    # tail collar like the nose: petrol cap, light sides, dark tail plate with the lights
    S(body, -0.582, -0.502, 28, 152, "petrol", 0.016, corner=0.03, mirror=False, res=0.075)
    S(body, -0.578, -0.502, -44, 22, "hull", 0.014, corner=0.03, res=0.070)
    S(body, -0.572, -0.502, -134, -46, "graphite", 0.012, corner=0.03, bevel=0.003, mirror=False, res=0.09)
    S(body, 0.432, 0.580, -44, 22, "hull", 0.014, corner=0.03, res=0.055)
    S(body, -0.470, 0.420, -34, -27.5, "safety", 0.011, corner=0.008, bevel=0.002, res=0.12, lv=1)
    # belly: graphite plate around the winch (ends just short of the orange band), a dark chin under the eye
    S(body, -0.460, 0.426, -145, -35, "graphite", (0.010, 0.016, 0.026)[r.lod], corner=0.05, bevel=0.0, mirror=False, res=0.10)
    S(body, 0.432, 0.575, -134, -46, "graphite", 0.012, corner=0.03, bevel=0.003, mirror=False, res=0.07)
    # light lines along the shoulders
    for z0, z1 in ((0.190, 0.400), (-0.440, -0.190)):
        S(body, z0 - 0.010, z1 + 0.010, 31.5, 34.5, "graphite_dark", 0.0175, corner=0.008, bevel=0.0, res=0.10, lv=0)
        S(body, z0, z1, 32.3, 33.7, "glow_cyan", 0.0195, corner=0.005, bevel=0.0, res=0.10, lv=1)
    if r.lod == 0:
        for s in (-1, 1):
            for z, a, off in ((0.372, 10, 0.0110), (-0.440, 10, 0.0080), (0.150, 60, 0.0155), (-0.440, 60, 0.0100)):  # the drawn panel sags
                Pen(body, BODY.frame(z, a if s > 0 else 180 - a, off)).screw((0, 0, 0), Z, 0.0062)
            # decal on the front flank
            q = Pen(body, BODY.frame(0.350, 4 if s > 0 else 176, 0.0110))
            q.box((0, 0, 0), (0.070, 0.028, 0.006), "safety", bevel=0.001, lv=0)
            q.box((0.008, 0, 0.0025), (0.044, 0.006, 0.0050), "hull", bevel=0, lv=0)
            # hazard stripes on the tail flank
            q = Pen(body, BODY.frame(-0.400, -12 if s > 0 else 192, 0.0065))
            q.hazard((0, 0, 0), (0.140, 0.026, 0.017), 5, (0, -3, 0))          # deep and tilted: its flat foot stays in the bent panel


def nose(r, body):
    """Socket of the scanner eye and the chin."""
    b = Pen(body)
    c = EYE
    b.ring(c, Z, EYE_R + 0.018, EYE_R + 0.034, -0.080, 0.002, "graphite", 30, lv=0)
    b.ring(c, Z, EYE_R + 0.020, EYE_R + 0.030, -0.040, -0.016, "safety", 30, lv=1)
    b.lathe(c, Z, [(EYE_R + 0.010, -0.072), (0.06, -0.090), (0, -0.095)], "graphite_dark", 24, lv=1)
    for s in (-1, 1):
        # cheek lights beside the eye
        p = c + Vector((s * 0.150, -0.010, -0.040))
        b.box(p, (0.030, 0.050, 0.040), "graphite", (0, s * 22, 0), 0.008, lv=1)
        b.box(p + Vector((s * 0.006, 0, 0.018)), (0.018, 0.036, 0.008), "glow_amber", (0, s * 22, 0), 0.002, lv=1)
    # right cheek: hinge block of the welding arm; left cheek: floodlight
    b.box(ARM + Vector((0, 0.020, -0.012)), (0.100, 0.040, 0.070), "graphite", bevel=0.010, lv=1)
    for s in (-1, 1):
        b.drum(ARM + Vector((s * 0.046, 0, 0)), X, 0.022, 0.014, "safety", 12, 0, lv=1)
    m = ARM * Vector((-1, 1, 1))
    b.box(m + Vector((0, 0.016, 0.030)), (0.080, 0.040, 0.100), "graphite", bevel=0.010, lv=1)
    b.box(m + Vector((0, 0.000, 0.080)), (0.064, 0.030, 0.008), "glow_amber", bevel=0.002, lv=1)


def top(r, body):
    """Beacon pedestal, lamp socket, aerial socket, grab rail, intake."""
    b = Pen(body)
    b.tube(BEACON + Vector((0, -0.045, 0)), BEACON + Vector((0, 0.002, 0)), 0.052, "graphite", 24, 0.054, open=1, lv=1)
    b.ring(BEACON, Y, 0.040, 0.058, -0.004, 0.006, "safety", 24, lv=1)
    b.box(LAMP + Vector((0, -0.006, 0)), (0.050, 0.016, 0.070), "graphite_dark", bevel=0.006, lv=1)
    b.tube(AERIAL + Vector((0, -0.030, 0)), AERIAL + Vector((0, 0.012, 0)), 0.016, "graphite", 12, 0.013, open=1, lv=1)
    # grab rail over the tail
    b.bar([(-0.090, 0.215, -0.470), (-0.090, 0.245, -0.500), (0.090, 0.245, -0.500), (0.090, 0.215, -0.470)], 0.008, "chrome", 0.02, 6, lv=1)
    # intake on the back, ahead of the beacon
    f = Pen(body, BODY.frame(-0.120, 90, 0.016))
    f.box((0, 0, 0.004), (0.110, 0.150, 0.014), "graphite", bevel=0.006, lv=1)
    for i in range(5):
        f.box((-0.040 + i * 0.020, 0, 0.012), (0.010, 0.128, 0.006), "graphite_dark", bevel=0, lv=0)
    # tail plate: dark hatch with a red light bar and warning stripes
    t = Pen(body, bone_frame((0, 0.050, -0.588), (-1, 0, 0), (0, 1, 0), (0, 0, -1)))
    t.plate(rounded_rect(0.150, 0.100, 0.030, 3), -0.010, 0.006, "graphite", 0.004, lv=1)
    t.box((0, 0.024, 0.008), (0.110, 0.016, 0.008), "glow_red", bevel=0.002, lv=1)
    t.hazard((0, -0.016, 0.008), (0.110, 0.030, 0.004), 4)
    # tail lights
    for s in (-1, 1):
        q = Pen(body, BODY.frame(-0.548, 30 if s > 0 else 150, 0.022))
        q.box((0, 0, 0), (0.024, 0.050, 0.014), "graphite", bevel=0.004, lv=1)
        q.box((0, 0, 0.006), (0.016, 0.040, 0.006), "glow_red", bevel=0.001, lv=1)


def grills(r, body):
    """Dark radiator behind the cooling flaps."""
    b = Pen(body)
    for s in (-1, 1):
        f = Pen(body, BODY.frame(0.0, 5 if s > 0 else 175, -0.008))         # clear of the back of the closed flap
        f.box((-0.003, 0, 0.002), (0.294, 0.140, 0.010), "graphite_dark", bevel=0.004, lv=1)
        for i in range(6):
            f.box((-0.125 + i * 0.050, 0, 0.007), (0.010, 0.112, 0.004), "glow_cyan" if i % 2 else "iron", bevel=0, lv=1)
        b.box(Vector((s * 0.347, 0.050, GRILL_Z + 0.004)), (0.032, 0.120, 0.016), "graphite", bevel=0.004, lv=1)


def winch_housing(r, body):
    b = Pen(body)
    b.box((0, -0.180, -0.045), (0.250, 0.050, 0.230), "graphite", bevel=0.014, lv=2)
    b.box((0, -0.205, -0.050), (0.200, 0.020, 0.180), "hull_dark", bevel=0.006, lv=1)
    for s in (-1, 1):
        b.box((s * 0.104, -0.200, WINCH.z), (0.020, 0.060, 0.080), "safety", bevel=0.006, lv=1)
        b.screw((s * 0.115, -0.200, WINCH.z), (s, 0, 0), 0.007)
    # fairlead the cable runs through
    b.tube(SWIVEL + Vector((0, 0.040, 0)), SWIVEL + Vector((0, 0.010, 0)), 0.030, "graphite_dark", 16, 0.022, open=1, lv=1)
    b.ring(SWIVEL + Vector((0, 0.010, 0)), (0, -1, 0), 0.012, 0.024, 0, 0.006, "chrome", 16, lv=0)
    b.hazard((0, -0.2075, 0.075), (0.140, 0.030, 0.020), 5, (90, 0, 0))              # deep: its back sits in the front edge of the housing


def claw_frame(r, body):
    """Fixed carrier of the four fingers under the belly: round ring (clear of the landing legs) with brackets."""
    b = Pen(body)
    n = (28, 16, 10)[r.lod]
    path = [(0.405 * math.cos(2 * math.pi * k / n), CLAW_Y + 0.020, 0.405 * math.sin(2 * math.pi * k / n)) for k in range(n)]
    sec = rounded_rect(0.034, 0.030, 0.010, 1) if r.lod < 2 else [(0.017, 0.015), (-0.017, 0.015), (-0.017, -0.015), (0.017, -0.015)]
    body.add(K.geo_sweep(path, sec, closed=True), None, "graphite", keep=True)
    for k, e in enumerate(CLAW_DIRS):
        p = e * CLAW_R + Vector((0, CLAW_Y, 0))
        t = claw_axis(k)
        # two cheeks either side of the finger drum, a strut up to the belly
        for s in (-1, 1):
            b.box(p + t * s * 0.052 + Vector((0, 0.020, 0)) - e * 0.010, (0.016, 0.070, 0.016), "graphite", bevel=0.0, lv=1)
        b.tube(p - e * 0.030 + Vector((0, 0.020, 0)), p - e * 0.180 + Vector((0, 0.115, 0)), 0.016, "graphite_dark", 8, chamfer=0, open=3 if r.lod else 2, lv=1)
    # posts from the ring corners into the belly
    for sx in (-1, 1):
        for sz in (-1, 1):
            q = Vector((sx * 0.2814, CLAW_Y + 0.020, sz * 0.2814))
            b.tube(q, Vector((sx * 0.20, -0.110, sz * 0.20)), 0.015, "graphite_dark", 8, chamfer=0, open=3 if r.lod else 2, lv=1)


# ------------------------------------------------------------------ arms and yokes
def arm(r, body, i):
    b = Pen(body)
    c = ROTORS[i]
    sx, sz = side(i)
    s = Vector((sx * 0.290, 0.070, sz * 0.270))
    u = Vector((s.x - c.x, 0, s.z - c.z)).normalized()
    j = c + u * (YOKE_R - 0.006)
    mid = s.lerp(j, 0.5) + Vector((0, 0.018, 0))
    limb(body, [(s.x, s.y, s.z, 0.100, 0.080), (mid.x, mid.y, mid.z, 0.076, 0.062), (j.x, j.y, j.z, 0.064, 0.046 if r.lod < 2 else 0.040)], "hull", 2, 1, 0.4)
    limb(body, [tuple(s.lerp(j, 0.18) + Vector((0, 0.046, 0))) + (0.030, 0.012), tuple(mid + Vector((0, 0.032, 0))) + (0.026, 0.012),
                tuple(s.lerp(j, 0.86) + Vector((0, 0.031, 0))) + (0.022, 0.012)], "safety", 3, 1, lv=1)
    # shoulder drum where the arm meets the body
    b.drum(s - u * 0.004, -u, 0.060 if r.lod else 0.056, 0.050, "safety", 16 if r.lod else 12, 0)
    b.tube(s - u * 0.027, s - u * 0.042, 0.036, "graphite", 12, chamfer=0, open=1, lv=1)
    # power line along the arm
    # yoke ring around the duct, orange cap stripe
    shell(body, c, Y, [(YOKE_R - 0.013, -0.022, "graphite"), (YOKE_R + 0.011, -0.022, "graphite"), (YOKE_R + 0.013, 0.008, "safety"),
                       (YOKE_R + 0.010, 0.022, "graphite"), (YOKE_R - 0.011, 0.022, "graphite")], 34)
    # gimbal bearings at +-x of the duct
    for e in (-1, 1):
        p = c + Vector((e * YOKE_R, 0, 0))
        b.tube(p - Vector((0.025, 0, 0)), p + Vector((0.025, 0, 0)), 0.034, "safety", 12, chamfer=0, lv=1)
        b.tube(p + Vector((e * 0.024, 0, 0)), p + Vector((e * 0.031, 0, 0)), 0.024, "graphite", 10, chamfer=0, open=1, lv=1)
    # navigation light on the outer side of the ring: red left, green right, white at the tail
    o = c - u * (YOKE_R + 0.012)
    b.box(o, (0.034, 0.040, 0.034), "graphite", (0, math.degrees(math.atan2(u.x, u.z)), 0), 0.0, lv=1)
    b.box(o - u * 0.014, (0.026, 0.028, 0.012), "glow_amber" if sz < 0 else "glow_red" if sx < 0 else "glow_mint",
          (0, math.degrees(math.atan2(u.x, u.z)), 0), 0.004, lv=1)
    # hip bracket of the landing leg below the arm root
    h, d, a = hip(i), leg_dir(i), leg_axis(i)
    f = Pen(body, bone_frame(h, d, Y, a))
    for e in (-1, 1):
        f.box((-0.010, 0.030, e * 0.046), (0.070, 0.090, 0.014), "graphite", bevel=0.0, lv=1)
    f.box((-0.020, 0.076, 0), (0.080, 0.030, 0.112), "graphite_dark", bevel=0.006, lv=1)


# ------------------------------------------------------------------ ducts and rotors
def duct(r, g, i):
    """Duct ring with stator and motor; gimbal pins on +-x. Rotor and pins turn with it."""
    c = ROTORS[i]
    b = Pen(g)
    shell(g, c, Y, [(0.2470, -0.062, "graphite"), (0.2900, -0.072, "safety"), (0.3000, -0.058, "hull"),
                    (0.3020, 0.022, "hull"), (0.2960, 0.046, "petrol"), (0.2840, 0.066, "petrol"), (0.2660, 0.076, "petrol"),
                    (0.2500, 0.070, "graphite_dark")], 34)
    sx, sz = side(i)
    # hazard stripes on the outer front / rear quarter
    mid = 0 if sz > 0 else 180
    sector(g, c, Y, [(0.2990, -0.040), (0.3040, -0.038), (0.3040, 0.012), (0.2990, 0.014)], mid - 20, mid + 20, "graphite_dark", 6, lv=1)
    for k in range(3):
        sector(g, c, Y, [(0.3030, -0.034), (0.3060, -0.033), (0.3060, 0.007), (0.3030, 0.008)], mid - 14 + k * 11, mid - 8 + k * 11, "hazard", 1, lv=0)
    # two armour clips on the inner lip
    for a in (90, 270):
        sector(g, c, Y, [(0.2960, -0.050), (0.3060, -0.030), (0.3060, 0.030), (0.2950, 0.052), (0.2860, 0.050), (0.2900, 0.0)], a + 30 - 5, a + 30 + 5, "graphite", 1, lv=1)
    # gimbal pins
    for e in (-1, 1):
        b.tube(c + Vector((e * 0.292, 0, 0)), c + Vector((e * 0.3085, 0, 0)), 0.018, "chrome", 10, chamfer=0, open=1, lv=1)
        b.box(c + Vector((e * 0.298, 0, 0)), (0.016, 0.070, 0.080), "graphite", bevel=0.0, lv=1)
    if r.lod == 2:                                       # far away one plain pin still holds the duct in its yoke
        e = -side(i)[0]
        b.tube(c + Vector((e * 0.275, 0, 0)), c + Vector((e * 0.325, 0, 0)), 0.018, "chrome", 10, open=3, lv=2)
    # stator spokes and motor below the rotor
    for k in range(3):
        a = math.radians(30 + 120 * k + (0 if sx > 0 else 60))
        d = Vector((math.sin(a), 0, math.cos(a)))
        limb(g, [tuple(c + d * 0.045 + Vector((0, -0.040, 0))) + (0.026, 0.020), tuple(c + d * 0.150 + Vector((0, -0.044, 0))) + (0.018, 0.016),
                 tuple(c + d * 0.250 + Vector((0, -0.042, 0))) + (0.026, 0.020)], "graphite", 1, 1, lv=1)
    b.lathe(c, Y, [(0, -0.096)] + ([(0.024, -0.096)] if r.lod < 2 else []) + [(0.044, -0.082), (0.058, -0.056), (0.058, -0.018), (0, -0.018)], "hull_dark", 16, lv=2)
    b.lathe(c, Y, [(0, -0.0975), (0.017, -0.0975), (0.021, -0.0945)], "glow_cyan", 12, lv=0)
    # glowing lenses under the duct
    up = (0.0090, 0.0050) if r.lod == 0 else (0, 0)          # seated in the duct; the few facets of level 1 stay below it
    for k in range(4 if r.lod < 2 else 0):
        sector(g, c, Y, [(0.2560, -0.0700 + up[0]), (0.2580, -0.0790), (0.2820, -0.0790), (0.2840, -0.0730 + up[1])], k * 90 + 20, k * 90 + 70, "glow_cyan", 2, lv=1)


def rotor(r, g, i):
    c = ROTORS[i]
    turn = 1 if i % 2 == 0 else -1                      # every second rotor runs the other way (MoveSpec mirror)
    b = Pen(g)
    fan(g, c + Vector((0, 0.008, 0)), Y, 0.046, 0.236, 5, (0.080, 0.100), (38 * turn, 16 * turn), "chrome", "safety", sweep=-14 * turn, thick=0.11, fine=False)
    under = [(0, -0.012), (0.054, -0.012)] if r.lod == 0 else [(0.052, -0.022)]    # closed below; far away the rim ends in the motor
    b.lathe(c, Y, under + [(0.058, 0.004), (0.058, 0.014), (0.046, 0.040), (0.026, 0.053), (0, 0.057)], "petrol", 14, lv=2)
    b.band(c, Y, 0.0575, 0.0605, 0.004, 0.012, "safety", 12, lv=0)
    b.box(c + Vector((0.034, 0.0455, 0)), (0.020, 0.010, 0.012), "safety", (0, 0, -33), 0, lv=0)    # mark: the turning can be seen


# ------------------------------------------------------------------ landing gear
def leg(r, g, i):
    """Outer leg, folded under the arm: hinge drum at the hip, orange stripe, collar at the end."""
    h, d, a = hip(i), leg_dir(i), leg_axis(i)
    b = Pen(g)
    b.drum(h, a, 0.040, 0.074, "safety", 16 if r.lod else 14, 0)
    for e in (-1, 1):
        b.tube(h + a * e * 0.036, h + a * e * 0.044, 0.032 if r.lod else 0.028, "graphite", 12, chamfer=0, open=1, lv=1)
    p = lambda s, y=0.0: h + d * s + Vector((0, y, 0))
    limb(g, [tuple(p(0.020)) + (0.058, 0.064), tuple(p(0.200, -0.004)) + (0.060, 0.058), tuple(p(0.420, -0.002)) + (0.052, 0.052),
             tuple(p(LEG_LEN - 0.060)) + (0.046, 0.048)], "hull", 2, 1, 0.34)
    limb(g, [tuple(p(0.100, 0.031)) + (0.020, 0.008), tuple(p(0.300, 0.027)) + (0.018, 0.008), tuple(p(0.470, 0.0245)) + (0.016, 0.008)], "safety", 2, 1, lv=1)
    b.tube(p(LEG_LEN - 0.075), p(LEG_LEN - 0.035), 0.033, "graphite", 12, chamfer=0, lv=1)
    # damper alongside the leg
    b.tube(p(0.070, -0.030), p(0.300, -0.030), 0.011, "graphite_dark", 8, chamfer=0, lv=0)


def telescope(r, g, i):
    h, d = hip(i), leg_dir(i)
    b = Pen(g)
    b.tube(h + d * (LEG_LEN - LEG_EXT - 0.020), h + d * (LEG_LEN + (-0.010 if r.lod < 2 else 0.012)), 0.019, "chrome", 12, chamfer=0, open=1, lv=2)
    # fork of the foot joint
    for e in (-1, 1):
        b.box(foot(i) + leg_axis(i) * e * 0.024 - d * 0.001, (0.012, 0.040, 0.034), "graphite", (0, math.degrees(math.atan2(d.x, d.z)), 0), 0.0, lv=1)


def footpad(r, g, i):
    """Round foot that stays level: the game turns it back by the leg angle."""
    f = foot(i)
    b = Pen(g)
    b.tube(f + leg_axis(i) * -0.021, f + leg_axis(i) * 0.021, 0.016, "iron", 8, chamfer=0, open=3, lv=1)
    b.tube(f + Vector((0, -0.004 if r.lod < 2 else 0, 0)), f + Vector((0, -0.040, 0)), 0.018 if r.lod < 2 else 0.012, "graphite", 10, 0.030, chamfer=0, open=2 if r.lod < 2 else 3, lv=2)
    b.lathe(f + Vector((0, -0.040, 0)), (0, -1, 0), [(0.024, -0.0087), (0.064, 0.008), (0.068, 0.016), (0.066, 0.022), (0, 0.022)] if r.lod < 2
            else [(0, -0.0087), (0.066, 0.010), (0.066, 0.022), (0, 0.022)], "safety", 12, lv=2)
    b.lathe(f + Vector((0, -0.062, 0)), (0, -1, 0), [(0.060, -0.004), (0.064, 0.002), (0.056, 0.002), (0.056, -0.002)], "rubber", 12, lv=0)


# ------------------------------------------------------------------ claw, winch, hook
def finger(r, g, k):
    e, t = CLAW_DIRS[k], claw_axis(k)
    q = lambda rr, y: e * rr + Vector((0, y, 0))
    b = Pen(g)
    p = q(CLAW_R, CLAW_Y)
    b.drum(p, t, 0.030, 0.082, "safety", 14, 0)
    pts = [(CLAW_R + 0.010, CLAW_Y - 0.030, 0.050, 0.090), (0.500, -0.330, 0.054, 0.110), (0.528, -0.500, 0.050, 0.112),
           (0.512, -0.690, 0.046, 0.100), (0.472, -0.810, 0.042, 0.086), (0.405, -0.866, 0.034, 0.060)]
    limb(g, [tuple(q(rr, y)) + (w, h) for rr, y, w, h in pts[:4]], "hull", 2, 1, 0.4, up=t)
    claw = [(0.5180, -0.668, 0.036, 0.090)] + pts[4:]           # the dark tip starts inside the grey limb, a little slimmer
    limb(g, [tuple(q(rr, y)) + (w, h) for rr, y, w, h in claw], "graphite", 2, 1, 0.4, up=t)
    b.box(q(0.516, -0.640), (0.108 if abs(e.x) < 0.5 else 0.056, 0.030, 0.056 if abs(e.x) < 0.5 else 0.108), "safety", (0, 0, 0), 0.0, lv=1)
    # orange spine on the outside, rubber pads on the inside
    limb(g, [tuple(q(rr, y)) + (0.012, 0.030) for rr, y in ((0.531, -0.340), (0.558, -0.500), (0.541, -0.680))], "safety", 2, 1, up=t, lv=1)
    for ym, r0, r1 in ((-0.560, 0.471, 0.506), (-0.680, 0.454, 0.496)):         # inner face, seat inside the limb
        c, w = q((r0 + r1) / 2, ym), r1 - r0
        b.box(c, (0.080 if abs(e.x) < 0.5 else w, 0.070, w if abs(e.x) < 0.5 else 0.080), "rubber", bevel=0.0, lv=1)
    b.tube(p + t * 0.040, p + t * 0.047, 0.022, "graphite", 10, chamfer=0, open=1, lv=1)
    b.tube(p - t * 0.040, p - t * 0.047, 0.022, "graphite", 10, chamfer=0, open=1, lv=1)


def drum(r, g):
    b = Pen(g)
    c = WINCH
    b.tube(c - Vector((0.088, 0, 0)), c + Vector((0.088, 0, 0)), 0.034, "graphite_dark", 18, lv=1)
    b.tube(c - Vector((0.070, 0, 0)), c + Vector((0.070, 0, 0)), 0.037, "hose", 18, chamfer=0, lv=1)
    for e in (-1, 1):
        b.tube(c + Vector((e * 0.074, 0, 0)), c + Vector((e * 0.084, 0, 0)), 0.046, "safety", 20, lv=1)
    for k in range(2 if r.lod == 0 else 0):              # marks: the turning can be seen
        a = math.radians(180 * k)
        b.box(c + Vector((0, math.sin(a), math.cos(a))) * 0.037 + Vector((0, 0, 0)), (0.120, 0.006, 0.006), "hazard", (math.degrees(a), 0, 0), 0, lv=0)


def swivel(r, g):
    b = Pen(g)
    c = SWIVEL
    ball(g, c + Vector((0, -0.010, 0)), 0.022, "chrome", 10, lv=1)
    b.tube(c + Vector((0, -0.014, 0)), c + Vector((0, -0.034, 0)), 0.0185, "safety", 14, lv=1)
    b.tube(c + Vector((0, -0.030, 0)), c + Vector((0, -0.038, 0)), 0.024, "graphite", 14, lv=1)


def cable(r, g):
    top, end = (-0.034, 0.018) if r.lod < 2 else (0.055, -0.015)   # far away without swivel and eye: from the winch into the block
    Pen(g).tube(SWIVEL + Vector((0, top, 0)), HOOK + Vector((0, end, 0)), 0.0065, "hose", 8, chamfer=0, open=3, lv=2)


def hook(r, g):
    b = Pen(g)
    c = HOOK
    # eye, swivel block with hazard stripes, the hook itself and its latch
    b.ring(c + Vector((0, 0.004, 0)), X, 0.009, 0.0175, -0.0095, 0.0095, "graphite", 10, chamfer=0, lv=1)
    b.box(c + Vector((0, -0.040, 0)), (0.060, 0.060, 0.050), "safety", bevel=0.010, lv=2)
    for s in (-1, 1):
        b.hazard(c + Vector((0, -0.040, s * 0.0262)), (0.050, 0.040, 0.004), 3, (0, 0 if s > 0 else 180, 0))
    b.tube(c + Vector((0, -0.070, 0)), c + Vector((0, -0.090, 0)), 0.016, "graphite", 12, lv=1)
    arc = []
    for k in range(13 if r.lod == 0 else 7 if r.lod == 1 else 4):
        n = 12 if r.lod == 0 else 6 if r.lod == 1 else 3
        a = math.radians(180 + 215 * k / n)
        arc.append((0.040 * math.cos(a) + 0.040, -0.140 + 0.048 * math.sin(a), 0))
    path = [tuple(c + Vector((0, -0.088 if r.lod < 2 else -0.060, 0)))] + [tuple(c + Vector(p)) for p in arc]
    g.add(K.geo_sweep(path, rounded_rect(0.022, 0.028, 0.008, 1)), None, "safety", keep=True)
    b.box(c + Vector((0.068, -0.110, 0)), (0.008, 0.050, 0.016), "chrome", (0, 0, -24), 0.002, lv=0)


# ------------------------------------------------------------------ eye, arm, lights
def eye(r, g):
    b = Pen(g)
    c = EYE
    # ball without the caps nobody sees: the lens closes it in front, the nose hides it behind
    rings = ((131, 109.5, 88, 66.5, 45), (131, 102, 74, 45), (131, 70, 45))[r.lod]
    b.lathe(c, Z, [(EYE_R * math.sin(math.radians(a)), EYE_R * math.cos(math.radians(a))) for a in rings], "graphite", 22 if r.lod < 2 else 32, lv=2)
    # bezel, lens and pupil stay inside a radius of 0.109, so the shutters pass over them
    b.lathe(c, Z, [(0.080, 0.050), (0.080, 0.0735), (0.070, 0.0785), (0.0705, 0.0710)], "chrome", 32, lv=1)
    # far away: a full bright disc with a small pupil
    b.lathe(c, Z, [(0.0715, 0.0740), (0.056, 0.0850), (0.034, 0.0922)] if r.lod < 2 else [(0.0740, 0.0600), (0.0728, 0.0735), (0.050, 0.0880), (0.011, 0.0940)], "glow_cyan", 32, lv=2)
    b.lathe(c, Z, [(0.0410, 0.0885), (0.0385, 0.0945), (0.022, 0.0985)] if r.lod < 2 else [(0.0155, 0.0910), (0.0148, 0.0965), (0, 0.0985)], "graphite", 22, lv=2)
    b.lathe(c, Z, [(0.0255, 0.0962), (0.0235, 0.1000), (0, 0.1015)], "dial", 16, lv=1)
    # side ears with small aerials
    for s in (-1, 1):
        b.tube(c + Vector((s * EYE_R * 0.86, 0, 0)), c + Vector((s * (EYE_R + 0.016), 0, 0)), 0.026, "safety", 16, open=1, lv=1)


def shutter(r, g, up):
    """Upper (up = 1) or lower (-1) shutter of the eye: slice of a ball shell turning about x through the eye."""
    c = EYE
    ro, ri = EYE_R + (0.0150, 0.0154, 0.0150)[r.lod], EYE_R + (0.0125, 0.0137, 0.0125)[r.lod]            # the middle of the facets still clears bezel and lens
    lo, hi = (46.0, 150.0) if up > 0 else (-46.0, -150.0)     # open, both edges stand outside the bezel

    def fn(u, v):
        th, ph = math.radians(18 + 144 * u), math.radians(lo + (hi - lo) * v)
        n = Vector((math.cos(th), math.sin(th) * math.sin(ph), math.sin(th) * math.cos(ph)))
        return c + n * (ro + ri) / 2, n
    nu, nv = ((9, 5), (14, 8), (7, 4))[r.lod]                # the kit halves them on level 1
    patch(g, fn, nu, nv, ro - ri, "petrol" if up > 0 else "graphite")
    if up > 0:
        def edge(u, v):
            th, ph = math.radians(16.5 + 147 * u), math.radians(lo - 3.5 + 4 * v)
            n = Vector((math.cos(th), math.sin(th) * math.sin(ph), math.sin(th) * math.cos(ph)))
            return c + n * (ro + ri) / 2 + n * 0.0015, n
        patch(g, edge, nu, 1, 0.009, "safety", lv=1)


def welder(r, g):
    """Welding arm, folded forward under the right cheek; the build drones swing it down."""
    b = Pen(g)
    p = ARM
    x = p.x
    b.tube(p - Vector((0.032, 0, 0)), p + Vector((0.032, 0, 0)), 0.019, "iron", 10, lv=1)
    limb(g, [(x, p.y, p.z + 0.010, 0.046, 0.044), (x, p.y - 0.006, p.z + 0.110, 0.042, 0.038), (x, p.y - 0.008, p.z + 0.190, 0.036, 0.032)], "hull", 2, 1, 0.4)
    b.box((x, p.y + 0.021, p.z + 0.100), (0.014, 0.006, 0.120), "safety", bevel=0.0, lv=0)
    b.tube((x, p.y - 0.008, p.z + 0.185), (x, p.y - 0.008, p.z + 0.250), 0.024, "graphite", 14, 0.016, lv=1)
    b.band((x, p.y - 0.008, 0), Z, 0.020, 0.028, p.z + 0.200, p.z + 0.214, "safety", 14, lv=1)
    b.tube((x, p.y - 0.008, p.z + 0.244), (x, p.y - 0.008, p.z + 0.268), 0.011, "chrome", 10, open=1, lv=0)
    b.hose([(x + 0.024, p.y + 0.010, p.z + 0.010), (x + 0.026, p.y + 0.006, p.z + 0.120), (x + 0.021, p.y - 0.002, p.z + 0.203)], 0.0055, n=5, lv=0)


TORCH = Vector((ARM.x, ARM.y - 0.008, ARM.z + 0.250))


def flame(r, g):
    """Glowing torch flame, hidden in the nozzle at rest; slides out and swells while welding."""
    Pen(g).lathe(TORCH, Z, [(0, 0), (0.009, 0.002), (0.008, 0.014), (0.004, 0.024), (0, 0.028)], "glow_amber", 10, lv=1)


def beacon(r, g):
    """Rotating warning light: dark drum with two lenses on opposite sides."""
    b = Pen(g)
    c = BEACON
    b.tube(c + Vector((0, -0.006 if r.lod < 2 else -0.045, 0)), c + Vector((0, 0.060, 0)), 0.036, "graphite_dark", 20, open=3 if r.lod < 2 else 1, lv=2)
    for e in (-1, 1):
        sector(g, c, Y, [(0.0350, 0.010), (0.0400, 0.012), (0.0400, 0.050), (0.0350, 0.052)], 90 * e - 34, 90 * e + 34, "glow_amber", 4, lv=2)
    b.lathe(c + Vector((0, 0.058, 0)), Y, [(0.033, -0.003), (0.040, 0), (0.040, 0.006), (0.030, 0.014), (0, 0.018)], "safety", 20, lv=1)


def lamp(r, g):
    b = Pen(g)
    low = 0 if r.lod < 2 else 0.040                       # far away without its socket: down into the body
    b.box(LAMP + Vector((0, 0.002 - low / 2, 0)), (0.034, 0.010 + low, 0.054), "glow_mint", bevel=0.004, lv=2)


def aerial(r, g):
    q = Pen(g)
    q.tube(AERIAL + Vector((0, -0.004, 0)), AERIAL + Vector((0, 0.026, 0)), 0.0080, "safety", 10, 0.005, lv=1)
    q.tube(AERIAL + Vector((0, 0.024, 0)), AERIAL + Vector((0, 0.300, 0)), 0.0030, "graphite_dark", 6, 0.0018, open=3, lv=1)
    q.tube(AERIAL + Vector((0, 0.292, 0)), AERIAL + Vector((0, 0.316, 0)), 0.0070, "safety", 10, lv=1)


def close_back(bm):
    """Closes the open back of a skin with strips across the section (rows of rim points at the same height)."""
    rim = sorted({v for e in bm.edges if len(e.link_faces) == 1 for v in e.verts}, key=lambda v: v.co.z)
    rows = [[rim[0]]]
    for v in rim[1:]:
        if v.co.z - rows[-1][-1].co.z > 0.0012:
            rows.append([])
        rows[-1].append(v)
    rows = [sorted(row, key=lambda v: v.co.y) for row in rows]
    slot = next(iter(bm.faces)).material_index
    new = []
    for a, b in zip(rows, rows[1:]):
        if len(a) == len(b) == 2:
            new.append((a[0], a[1], b[1], b[0]))
            continue
        i = j = 0
        while i < len(a) - 1 or j < len(b) - 1:
            if j == len(b) - 1 or i < len(a) - 1 and i / (len(a) - 1) <= j / (len(b) - 1):
                new.append((a[i], a[i + 1], b[j]))
                i += 1
            else:
                new.append((a[i], b[j + 1], b[j]))
                j += 1
    for points in new:
        face = bm.faces.new(points)
        face.material_index, face.smooth = slot, True
    K.bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])


def flap(r, g, s):
    """Cooling flap on the flank: louvred panel, hinged at its front edge (vertical axis)."""
    a0, a1 = (-16, 22) if s > 0 else (158, 196)
    with Scratch(g) as bm:                                  # panel with a back: an open flap shows its inside
        bm.faces.layers.int.new("src")
        BODY_FLAP.skin(g, -0.140, GRILL_Z, a0, a1, "hull", 0.010, (0.0, 0.0, 0.024)[r.lod], 0.022, 0.004, mirror=False, res=0.07, lv=2)
        close_back(bm)
    if r.lod < 2:
        for k in range(4):
            z = -0.100 + k * 0.060
            f = Pen(g, BODY_FLAP.frame(z, 3 if s > 0 else 177, 0.012))
            f.box((0, 0, 0.002), (0.034, 0.120, 0.006), "petrol", (0, 0, 0), 0.0, lv=1)
            f.box((0.010, 0, 0.004), (0.010, 0.108, 0.006), "graphite_dark", bevel=0, lv=0)
    b = Pen(g)
    b.tube((s * 0.3440, -0.006, GRILL_Z - 0.002), (s * 0.3440, 0.106, GRILL_Z - 0.002), 0.004, "graphite", 8, lv=0)


# flap surface: the body hull lifted a little, so the flap lies over the grill
BODY_FLAP = Hull([(z, t + 0.006, w, b - 0.006, hw + 0.006, nt, nb) for z, t, w, b, hw, nt, nb in
                  ((0.200, 0.270, 0.045, -0.162, 0.345, 2.8, 2.6), (-0.200, 0.268, 0.045, -0.162, 0.343, 2.8, 2.6))])


# ------------------------------------------------------------------ assembly
def build(r):
    body = r.part("Rumpf", pivot=(0, 0, 0))
    body_shell(r, body), nose(r, body), top(r, body), grills(r, body), winch_housing(r, body), claw_frame(r, body)
    for i in range(4):
        arm(r, body, i)

    for i in range(4):
        g = r.part(f"Gondel{i}", ROTORS[i], body)
        duct(r, g, i)
        rotor(r, r.part(f"Rotor{i}", ROTORS[i], g), i)
    for i in range(4):
        lg = r.part(f"Landebein{i}", hip(i), body)
        leg(r, lg, i)
        te = r.part(f"Teleskop{i}", foot(i), lg)
        telescope(r, te, i)
        footpad(r, r.part(f"Landefuss{i}", foot(i), te), i)
    for k in range(4):
        finger(r, r.part(f"Greifer{k}", CLAW_DIRS[k] * CLAW_R + Vector((0, CLAW_Y, 0)), body), k)

    drum(r, r.part("Seiltrommel", WINCH, body))
    pend = r.part("Pendel", SWIVEL, body)
    swivel(r, pend)
    cable(r, r.part("Seil", SWIVEL, pend))
    hook(r, r.part("Haken", HOOK, pend))

    sk = r.part("Sensorkopf", EYE, body)
    eye(r, sk)
    shutter(r, r.part("Blende0", EYE, sk), 1)
    shutter(r, r.part("Blende1", EYE, sk), -1)
    wa = r.part("Werkarm", ARM, body)
    welder(r, wa)
    flame(r, r.part("Schweissflamme", TORCH, wa))
    for s, t in ((-1, "L"), (1, "R")):
        flap(r, r.part("Kuehlklappe_" + t, (s * 0.352, 0.050, GRILL_Z), body), s)
    beacon(r, r.part("Rundumlicht", BEACON, body))
    lamp(r, r.part("Statusleuchte", LAMP, body))
    aerial(r, r.part("Antenne0", AERIAL, body))

    motions(r)
    r.anchor("Lastpunkt", CARGO, body)
    r.anchor("Hakenpunkt", HOOK + Vector((0, -0.140, 0)), "Haken")
    r.anchor("Strahlpunkt", EYE + Vector((0, 0, EYE_R)), sk)
    r.anchor("Schweisspunkt", TORCH + Vector((0, 0, 0.030)), "Schweissflamme")
    r.anchor("Leuchtfeuerpunkt", BEACON + Vector((0, 0.035, 0)), "Rundumlicht")
    for i in range(4):
        r.anchor(f"Fusspunkt{i}", foot(i) + Vector((0, -0.066, 0)), f"Landefuss{i}")


# Signals of the drones (all 0..1, climb -1..1)
ALWAYS, FLYING, SPEED, CLIMB, LOADED, DOCKED, WORKING = "always", "flying", "speed", "climb", "loaded", "docked", "working"


def motions(r):
    """Axis, range and hint per moving part, plus the suggested rows (move, amount, signal) for the drone movement table."""
    m = r.motion
    for i in range(4):
        turn = 1 if i % 2 == 0 else -1
        m(f"Rotor{i}", "spin", Y, *sorted((0, 1800 * turn)), "rotor, the code spins it about local y (fleet 1440 deg/s, couriers 900 / 1800); "
          "blades pitched for +y on even, -y on odd rotors (row 'Rotor*' with mirror)",
          [("Spin", 360 * turn, ALWAYS), ("Spin", 1080 * turn, FLYING), ("Spin", 360 * turn, CLIMB)])
        m(f"Gondel{i}", "turn", X, -12, 22, "duct on its gimbal, + tips the front edge down: forward with speed, back a little when braking",
          [("Turn", 20, SPEED), ("Sway", 2, FLYING)])
    for i in range(4):
        a = tuple(round(c, 4) for c in leg_axis(i))
        m(f"Landebein{i}", "turn", a, 0, LEG_FOLD, f"landing leg, 0 = folded under the arm, +{LEG_FOLD:.0f} = down with 25 deg splay; "
          "every leg has its own axis (d x -y)", [("Turn", LEG_FOLD, DOCKED)])
        m(f"Teleskop{i}", "slide", tuple(round(c, 4) for c in leg_dir(i)), 0, LEG_EXT,
          f"inner leg, slides out along the folded leg (its parent frame) by {LEG_EXT} m: the feet reach y -1.20 when docked",
          [("Slide", LEG_EXT, DOCKED)])
        m(f"Landefuss{i}", "turn", a, -LEG_FOLD, 0, "foot pad, turns back by the leg angle so it stays level (same ease as the leg)",
          [("Turn", -LEG_FOLD, DOCKED)])
    for k in range(4):
        m(f"Greifer{k}", "turn", tuple(round(c, 4) for c in claw_axis(k)), -10, 14,
          "claw finger (0 front, 1 right, 2 rear, 3 left), + closes round the courier's cargo box (0.8 x 0.5 x 0.8 m at y -0.55); "
          "every finger has its own axis (y x outward)", [("Turn", 12, LOADED), ("Turn", -8, WORKING), ("Sway", 1.5, FLYING)])
    m("Seiltrommel", "turn", X, -1200, 400, "winch drum, turns with the cable: about 1150 deg for the full reel",
      [("Turn", -1150, LOADED), ("Turn", 390, WORKING)])
    m("Pendel", "turn", X, -6, 6, "swivel of cable and hook, swings in flight (a second Sway about z looks livelier)",
      [("Sway", 4, FLYING), ("Sway", -3, SPEED)])
    m("Seil", "scale", Y, 0.03, 1.33, f"cable, pivot = swivel; the move table scales evenly (Swell): scale = 1 - hook travel / {SWIVEL.y - HOOK.y:.3f}",
      [("Swell", -round(REEL / (SWIVEL.y - HOOK.y), 3), LOADED), ("Swell", round(0.25 / (SWIVEL.y - HOOK.y), 3), WORKING)])
    m("Haken", "slide", Y, -0.25, REEL, f"hook, + reels it up under the belly when the claw carries cargo, - lowers it while working",
      [("Slide", REEL, LOADED), ("Slide", -0.25, WORKING), ("Bob", 0.015, FLYING)])
    m("Sensorkopf", "turn", Y, -35, 35, "scanner eye, looks round (Sway, slow rate 0.15) and ahead when flying fast",
      [("Sway", 30, ALWAYS), ("Sway", -22, SPEED)])
    m("Blende0", "turn", X, -20, 60, "upper shutter, + closes over the lens: half shut when docked, wide open when working",
      [("Turn", 45, DOCKED), ("Turn", -18, WORKING)])
    m("Blende1", "turn", X, -60, 20, "lower shutter, mirror image of Blende0", [("Turn", -45, DOCKED), ("Turn", 18, WORKING)])
    m("Werkarm", "turn", X, 0, 55, "welding arm, + swings it down and forward for the build drones", [("Turn", 50, WORKING)])
    m("Schweissflamme", "slide", Z, 0, 0.030, "glowing torch flame (child of the arm): hidden in the nozzle at rest, out and larger when welding",
      [("Slide", 0.024, WORKING), ("Swell", 0.6, WORKING)])
    m("Kuehlklappe_R", "turn", Y, -30, 0, "cooling flap, - opens its rear edge outwards with speed and work", [("Turn", -24, SPEED), ("Turn", -18, WORKING)])
    m("Kuehlklappe_L", "turn", Y, 0, 30, "mirror image of Kuehlklappe_R", [("Turn", 24, SPEED), ("Turn", 18, WORKING)])
    m("Rundumlicht", "spin", Y, 0, 540, "rotating beacon, two amber lenses: flashes while flying and docking", [("Spin", 360, FLYING), ("Spin", 360, DOCKED)])
    m("Antenne0", "turn", X, -18, 18, "whip aerial, - bends it back with speed, trembles a little", [("Turn", -14, SPEED), ("Sway", 3, FLYING)])


# ------------------------------------------------------------------ preview and checks
def legs_out():
    turns = {f"Landebein{i}": LEG_FOLD for i in range(4)}
    turns.update({f"Landefuss{i}": -LEG_FOLD for i in range(4)})
    slides = {f"Teleskop{i}": tuple(leg_dir(i) * LEG_EXT) for i in range(4)}
    return turns, slides


_T, _S = legs_out()
_REELED = {"Haken": (0, REEL, 0)}
_SHORT = {"Seil": (1 - REEL / (SWIVEL.y - HOOK.y),) * 3}
FLY = {**{f"Gondel{i}": 20 for i in range(4)}, "Pendel": 5, "Antenne0": -12, "Kuehlklappe_R": -24, "Kuehlklappe_L": 24, "Sensorkopf": 0}
POSES = {
    "flug": dict(turns={**FLY, **{f"Rotor{i}": 17 for i in range(4)}}),
    "beladen": dict(turns={**FLY, **{f"Greifer{k}": 12 for k in range(4)}, "Seiltrommel": -1150}, slides=_REELED, scales=_SHORT),
    "angedockt": dict(turns={**_T, **{f"Greifer{k}": 12 for k in range(4)}, "Blende0": 45, "Blende1": -45, "Seiltrommel": -1150},
                      slides={**_S, **_REELED}, scales=_SHORT),
    "gelandet": dict(turns={**_T, "Blende0": 45, "Blende1": -45}, slides=_S),
    "arbeit": dict(turns={"Werkarm": 50, "Blende0": -18, "Blende1": 18, **{f"Greifer{k}": -8 for k in range(4)}, "Sensorkopf": -20,
                          "Kuehlklappe_R": -18, "Kuehlklappe_L": 18},
                   slides={"Haken": (0, -0.25, 0), "Schweissflamme": (0, 0, 0.024)}, scales={"Schweissflamme": (1.6,) * 3, "Seil": (1 + 0.25 / (SWIVEL.y - HOOK.y),) * 3}),
    "grenzen": dict(turns={**{f"Gondel{i}": -12 for i in range(4)}, **{f"Greifer{k}": 14 for k in range(4)}, "Blende0": 60, "Blende1": -60,
                           "Werkarm": 55, "Kuehlklappe_R": -30, "Kuehlklappe_L": 30, "Sensorkopf": 35}),
}
CLEAR = [(pose, part, others) for pose in ("flug", "grenzen") for part, others in (
    *((f"Gondel{i}", ("Rumpf", f"Landebein{i}", f"Landefuss{i}")) for i in range(4)),
    *((f"Rotor{i}", (f"Gondel{i}",)) for i in range(4)),
    ("Kuehlklappe_R", ("Rumpf",)), ("Kuehlklappe_L", ("Rumpf",)), ("Werkarm", ("Rumpf", "Greifer0")), ("Blende0", ("Rumpf",)))] + \
    [("angedockt", f"{n}{i}", ("Rumpf", "Greifer0", "Greifer1", "Greifer2", "Greifer3", f"Gondel{i}")) for i in range(4) for n in ("Landebein", "Teleskop", "Landefuss")] + \
    [("beladen", "Haken", ("Rumpf", "Greifer0", "Greifer1", "Greifer2", "Greifer3")), ("beladen", "Pendel", ("Rumpf",))] + \
    [("angedockt", f"Greifer{k}", ("Rumpf", "Haken", "Werkarm")) for k in range(4)] + \
    [("arbeit", "Werkarm", ("Greifer0", "Rumpf")), ("arbeit", "Haken", ("Greifer0", "Greifer1"))]

# Exceptions of the geometry audit (fahrzeug_audit.py): parts that slide into each other because that is how they work
AUDIT_ALLOW = (
    ("motion", "Blende1", "Rumpf", None, 0, "the lower shutter rests folded into the nose and slides out of it while it closes"),
    ("motion", "Seil", "Haken", None, 0, "cable length and hook travel are driven together; alone the cable runs past its hook"),
    ("motion", "Haken", "Seil", None, 0, "the same pair from the other side: the hook moves, the cable shortens with it"),
    ("motion", "Seil", "Pendel", None, 0, "the upper end of the shortened cable is reeled into the hollow swivel"),
    ("motion", "Haken", "Pendel", None, 0, "fully reeled in, the eye of the hook docks inside the sleeve of the swivel"),
)

# Preview only: the origin is the body centre, so every picture lifts the body over the studio floor (a uniform slide of
# "Rumpf" does not change the CLEAR counts). Cargo box and landing pad: scratch preview script, not part of the model.
LIFT = 1.45
for _p in POSES.values():
    _p["slides"] = {**_p.get("slides", {}), "Rumpf": (0, LIFT, 0)}
POSES["ruhe"] = dict(slides={"Rumpf": (0, LIFT, 0)})
POSES["angedockt"]["slides"]["Rumpf"] = POSES["gelandet"]["slides"]["Rumpf"] = (0, 1.2, 0)     # feet on the floor
MID = (0, LIFT - 0.30, 0)
SHOTS = (
    ("vorne", dict(target=MID, yaw=212, pitch=16, distance=4.4, pose="ruhe")),
    ("seite", dict(target=MID, yaw=-90, pitch=2, distance=4.4, pose="ruhe")),
    ("hinten", dict(target=MID, yaw=35, pitch=20, distance=4.4, pose="ruhe")),
    ("oben", dict(target=(0, LIFT, 0.001), yaw=0.01, pitch=89, distance=4.0, pose="ruhe")),
    ("unten", dict(target=MID, eye=(1.7, LIFT - 1.1, 2.5), pose="ruhe")),
    ("flug", dict(target=MID, yaw=222, pitch=10, distance=4.4, pose="flug")),
    ("fracht", dict(target=MID, yaw=146, pitch=10, distance=4.4, pose="beladen")),
    ("angedockt", dict(target=(0, 0.9, 0), yaw=212, pitch=12, distance=4.6, pose="angedockt")),
    ("arbeit", dict(target=(0, LIFT - 0.2, 0.25), yaw=200, pitch=6, distance=3.4, pose="arbeit")),
    ("auge", dict(target=(0, LIFT, 0.45), yaw=200, pitch=10, distance=1.5, pose="ruhe")),
    ("lod1", dict(target=MID, yaw=212, pitch=16, distance=4.4, level=1, pose="ruhe")),
    ("lod2", dict(target=MID, yaw=212, pitch=16, distance=4.4, level=2, pose="ruhe")),
)
# Numbers the game needs besides the motion table
RIG = {"rotors": 4, "rotorCentres": [[round(c, 3) for c in v] for v in ROTORS], "cargoCentre": [round(c, 3) for c in CARGO], "cargoBox": [0.8, 0.5, 0.8],
       "hookReel": REEL, "cableLength": round(SWIVEL.y - HOOK.y, 3), "legFold": LEG_FOLD, "legTravel": LEG_EXT, "footDockedY": -1.20,
       "dockHover": 1.2}
