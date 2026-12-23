"""Fixed body of the transport drone (f08_towdrone.py): cast frame round the open cable shaft, armour, winch stand, booms with
the tilt bearings, belly ring with the carrier of the claw, tail with power cells. Not a vehicle module."""
import math

from mathutils import Vector

from f08_mass import (AERIAL, ARM, BEACON, BOOM_END, BOOM_KNEE, BOOM_ROOT, CLAW_DIRS, CLAW_P, EYE, FAN, FLAP, LAMP, PLAN, SHAFT, SIDE, WINCH, Stift,
                      claw_axis, corner, hip, leg_axis, leg_dir, side)
from fahrzeug_kit import K, X, Y, Z, axis_frame, bone_frame

FRAME = [(-0.100, -0.135), (0.100, -0.135), (0.205, -0.085), (0.235, 0.020), (0.235, 0.100), (0.170, 0.185), (-0.170, 0.185),
         (-0.235, 0.100), (-0.235, 0.020), (-0.205, -0.085)]
TAIL = [(-0.075, -0.112), (0.075, -0.112), (0.115, -0.065), (0.115, 0.125), (0.072, 0.176), (-0.072, 0.176), (-0.115, 0.125), (-0.115, -0.065)]
# armour of one flank: outline outside, then back inside the cast frame
ARMOUR = [(0.150, -0.129), (0.217, -0.098), (0.2515, 0.014), (0.2515, 0.107), (0.179, 0.2035), (0.106, 0.2035), (0.106, 0.170), (0.160, 0.170),
          (0.220, 0.093), (0.220, 0.024), (0.190, -0.072), (0.140, -0.095)]


def m2(poly, s):
    return [(s * u, v) for u, v in poly]


def frame(r, body):
    """Cast frame: front and rear block, two cheeks, between them the open shaft of the cable."""
    b = Stift(body)
    if r.lod == 2:                                       # far away without the shaft
        b.plate(FRAME, -0.360, 0.385, "graphite_dark", 0, lv=2)
        b.plate(TAIL, -0.525, -0.350, "graphite_dark", 0, lv=2)
        return
    b.plate(FRAME, SHAFT, 0.385, "graphite_dark", 0.008, lv=2)
    b.plate(FRAME, -0.360, -SHAFT, "graphite_dark", 0.008, lv=2)
    cheek = [(0.085, -0.130), (0.098, -0.130), (0.199, -0.082), (0.229, 0.022), (0.229, 0.098), (0.167, 0.179), (0.085, 0.179)]
    for s in (-1, 1):
        b.plate(m2(cheek, s), -0.097, 0.097, "graphite_dark", 0, lv=2)
    b.box((0, 0.117, 0), (0.186, 0.110, 0.186), "graphite_dark", bevel=0, lv=2)                 # ceiling of the shaft
    b.plate(TAIL, -0.525, -0.350, "graphite_dark", 0.008, lv=2)
    # fairlead in the ceiling
    b.ring((0, 0.066, 0), (0, -1, 0), 0.0240, 0.040, -0.006, 0.008, "chrome", 14, lv=0)


def armour(r, body):
    b = Stift(body)
    for s in (-1, 1):
        poly = m2(ARMOUR if r.lod < 2 else ARMOUR[1:5], s)
        b.plate(poly, 0.168, 0.372, "hull", 0.007, lv=2)
        b.plate(poly, -0.345, -0.168, "hull", 0.007, lv=2)
        # light bars on the shoulders, warning fields and nuts on the flanks
        n = Vector((0.0965 * s, 0.0725, 0)).normalized()
        v = Vector((-n.y * s, n.x * s, 0))
        for z, w in ((0.315, 0.070), (-0.312, 0.034)):
            f = Stift(body, bone_frame((s * 0.2150, 0.1555, z), Z, v, n))
            f.lamp((0, 0, 0.001), (w, 0.018, 0.0055), lv=1)
        for z, y in ((0.186, 0.030), (0.354, 0.030), (0.354, 0.092), (-0.186, 0.030), (-0.327, 0.030), (-0.327, 0.092)):
            b.nut((s * 0.2515, y, z), (s, 0, 0), 0.0085, 0.005)
    # spine in front: brow that carries the head, orange cap with the work light
    def sec(z, w, y0, y1, c=0.016):
        return [(w, y0, z), (w, y1 - c, z), (w - c, y1, z), (c - w, y1, z), (-w, y1 - c, z), (-w, y0, z)]
    b.loft([sec(0.135, 0.086, 0.150, 0.228), sec(0.330, 0.080, 0.168, 0.264), sec(0.460, 0.066, 0.200, 0.268), sec(0.610, 0.052, 0.212, 0.262)], "hull", 0.006, lv=2)
    b.loft([sec(0.572, 0.0605, 0.2060, 0.2715, 0.018), sec(0.628, 0.0540, 0.2095, 0.2675, 0.018)], "safety", 0.005, lv=2)
    b.lamp((0, 0.2400, 0.628), (0.070, 0.020, 0.005), "glow_amber", rim=0.006, lv=1)
    b.tube((0, 0.196, EYE.z), (0, 0.222, EYE.z), 0.054, "graphite", 18, open=2, lv=1)
    for s in (-1, 1):                                    # struts from the shoulders to the brow
        b.girder([(s * 0.150, 0.172, 0.330, 0.030, 0.026), (s * 0.058, 0.226, 0.500, 0.026, 0.022)], "graphite", lv=1)
    # lamp socket
    b.box(LAMP + Vector((0, -0.012, 0)), (0.050, 0.020, 0.074), "graphite_dark", bevel=0, lv=1)
    # spine behind the winch: cooler hump with ribs, foot of the beacon
    b.loft([sec(-0.352, 0.074, 0.150, 0.214), sec(-0.330, 0.086, 0.150, 0.236), sec(-0.208, 0.086, 0.150, 0.236), sec(-0.190, 0.076, 0.150, 0.222)], "hull", 0, lv=2)
    b.tube(BEACON + Vector((0, -0.050, 0)), BEACON + Vector((0, 0.0, 0)), 0.052, "graphite", 18, 0.046, open=1, lv=1)
    b.band(BEACON, Y, 0.0485, 0.0545, -0.022, -0.012, "safety", 18, lv=0)


def front(r, body):
    """Front plate below the brow: shoulder block of the arm (right), floodlight (left)."""
    b = Stift(body)
    b.plate([(-0.120, -0.105), (0.120, -0.105), (0.165, -0.060), (0.165, 0.110), (0.120, 0.150), (-0.120, 0.150), (-0.165, 0.110), (-0.165, -0.060)],
            0.380, 0.394, "graphite", 0.004, lv=1)
    a = ARM
    b.box((a.x, a.y, 0.386), (0.060, 0.064, 0.030), "graphite", bevel=0, lv=1)
    side_ = Stift(body, SIDE)
    side_.plate(side_.out((a.z, a.y, 0.025), (0.380, a.y + 0.026), (0.380, a.y - 0.026)), a.x - 0.0165, a.x + 0.0165, "graphite_dark", 0, lv=1)
    c = Vector((-0.176, -0.036, 0.372))                  # floodlight
    b.tube(c, c + Vector((0, 0, 0.050)), 0.036, "graphite", 14, 0.044, open=1, lv=1)
    b.ring(c + Vector((0, 0, 0.044)), Z, 0.034, 0.0475, 0, 0.018, "safety", 14, lv=1)
    b.lathe(c + Vector((0, 0, 0.040)), Z, [(0.036, 0.004), (0.030, 0.014), (0.014, 0.019), (0, 0.020)], "glow_amber", 12, lv=1)
    for s in (-1, 1):
        b.nut((s * 0.140, 0.085, 0.394), Z, 0.009, 0.005)
        for j in range(3):                               # air slots beside the head, bolt row below
            b.box((s * 0.1450, 0.052 - j * 0.026, 0.392), (0.030, 0.011, 0.012), "hull_dark", (0, 0, s * 12), 0, lv=0)
        b.nut((s * 0.080, -0.088, 0.394), Z, 0.009, 0.005)
    # lines from the spine to the head bearing and from the gearbox into the frame
    b.pipe([(0.050, 0.150, 0.388), (0.050, 0.150, 0.430), (0.036, 0.200, 0.470), (0.036, 0.226, 0.470)], 0.0075, "hose", 0.025, 6, lv=0)
    b.pipe([(-0.050, 0.150, 0.388), (-0.050, 0.150, 0.430), (-0.036, 0.200, 0.470), (-0.036, 0.226, 0.470)], 0.0075, "hose", 0.025, 6, lv=0)


def coolers(r, body):
    """Radiator behind the cooling flaps, ledge above and sill below."""
    b = Stift(body)
    for s in (-1, 1):
        b.box((s * 0.222, 0.045, 0), (0.036, 0.160, 0.290), "graphite", bevel=0, lv=1)
        for i in range(7):
            b.box((s * 0.2400, 0.045, -0.114 + i * 0.038), (0.012, 0.136, 0.010), "glow_cyan" if i % 2 else "iron", bevel=0, lv=0)
        if r.lod == 1:
            b.box((s * 0.2400, 0.045, 0), (0.012, 0.070, 0.230), "glow_cyan", bevel=0, lv=1)
        b.plate([(s * u, v) for u, v in ((0.186, 0.137), (0.272, 0.137), (0.272, 0.147), (0.200, 0.178), (0.176, 0.178))], -0.158, 0.158, "hull_dark", 0.004, lv=1)
        b.box((s * 0.232, -0.047, 0), (0.060, 0.018, 0.312), "hull_dark", (0, 0, 0), 0.004, lv=1)
        # hinge posts
        for y in (-0.030, 0.120):
            b.tube((s * FLAP.x, y - 0.012, FLAP.z), (s * FLAP.x, y + 0.012, FLAP.z), 0.0095, "safety", 8, chamfer=0, lv=0)


def winch(r, body):
    """Stand of the winch on the back: two cheeks, gearbox left, brake right, guard hoop, cable down into the shaft."""
    b, q = Stift(body), Stift(body, SIDE)
    c = WINCH
    b.box((0, 0.189, -0.044), (0.236, 0.036, 0.262), "graphite", bevel=0.006, lv=2)
    q.pair(q.out((c.z, c.y, 0.044), (-0.158, 0.190), (0.062, 0.190)), 0.093, 0.110, "hull", 0.005, lv=2)
    q.pair(q.out((c.z, c.y + 0.002, 0.020), (-0.112, 0.216), (0.018, 0.216)), 0.1095, 0.1150, "graphite", 0, lv=0)
    # gearbox and motor (left), brake disc (right)
    b.tube((-0.108, c.y, c.z), (-0.150, c.y, c.z), 0.040, "graphite", 16, open=1, lv=1)
    b.tube((-0.148, c.y, c.z), (-0.196, c.y, c.z), 0.031, "graphite_dark", 14, open=1, lv=1)
    for x in (0.160, 0.172, 0.184):
        b.band((-x, c.y, c.z), X, 0.031, 0.037, -0.003, 0.003, "iron", 14, lv=0)
    b.tube((-0.150, c.y - 0.052, c.z + 0.004), (-0.106, c.y - 0.052, c.z + 0.004), 0.016, "graphite", 10, open=2, lv=0)
    b.tube((0.108, c.y, c.z), (0.128, c.y, c.z), 0.042, "safety", 16, open=1, lv=1)
    b.tube((0.127, c.y, c.z), (0.136, c.y, c.z), 0.020, "iron", 6, open=1, lv=0)
    b.pipe([(-0.172, c.y - 0.020, c.z), (-0.172, 0.236, c.z - 0.010), (-0.150, 0.215, c.z - 0.060), (-0.134, 0.150, c.z - 0.066)], 0.0070, "hose", 0.030, 6, lv=0)
    for i in range(3):
        a = math.radians(90 + 120 * i)
        b.nut((0.128, c.y + 0.030 * math.sin(a), c.z + 0.030 * math.cos(a)), X, 0.006, 0.004)
    b.pipe([(-0.120, 0.180, 0.092), (-0.120, 0.412, 0.054), (0.120, 0.412, 0.054), (0.120, 0.180, 0.092)], 0.0115, "safety", 0.045, 8, lv=2)
    b.tube((0, c.y, 0), (0, 0.196, 0), 0.0075, "hose", 7, chamfer=0, open=2, lv=1)
    b.ring((0, 0.203, 0), Y, 0.013, 0.028, -0.004, 0.010, "chrome", 12, lv=0)


def boom(r, body, i):
    """Cast boom from the shoulder over a knee drum to the tilt bearing of nacelle i; below the knee the hip of the leg."""
    b = Stift(body)
    sx, sz = side(i)
    a, k, e = (corner(v, i) for v in (BOOM_ROOT, BOOM_KNEE, BOOM_END))
    lift = Vector((0, 0.034, 0))
    at = lambda p, w, h, d=0.0: (p.x, p.y + d, p.z, w, h)
    if r.lod < 2:
        b.girder([at(a, 0.108, 0.104), at(k, 0.092, 0.090), at(e, 0.066, 0.076)], "graphite")
        b.girder([at(a, 0.126, 0.058, lift.y), at(k, 0.108, 0.052, lift.y), at(e, 0.078, 0.044, lift.y - 0.002)], "hull_shade", lv=1)
    else:
        b.girder([at(a, 0.126, 0.110), at(k, 0.110, 0.100), at(e, 0.078, 0.080)], "hull_shade")
    m0, m1 = a.lerp(k, 0.40), a.lerp(k, 0.54)
    b.girder([at(m0, 0.140, 0.128, 0.010), at(m1, 0.137, 0.126, 0.010)], "safety", lv=1)
    # knee drum
    b.tube(k - Vector((0, 0.066, 0)), k + Vector((0, 0.072, 0)), 0.073, "hull_dark", (24, 18)[r.lod > 0], lv=1)
    b.tube(k + Vector((0, 0.070, 0)), k + Vector((0, 0.083, 0)), 0.050, "safety", 16, open=1, lv=1)
    b.nut(k + Vector((0, 0.083, 0)), Y, 0.017, 0.008)
    # light on the outer half, power line on the inner side
    p, q = k.lerp(e, 0.36), k.lerp(e, 0.66)
    b.girder([at(p, 0.034, 0.012, 0.0560), at(q, 0.034, 0.012, 0.0545)], "graphite_dark", cut=0, lv=0)
    b.girder([at(k.lerp(e, 0.39), 0.018, 0.012, 0.0600), at(k.lerp(e, 0.63), 0.018, 0.012, 0.0585)], "glow_cyan", cut=0, lv=1)
    inner = Vector((-sx, 0, 0))
    b.pipe([k + inner * 0.030 + Vector((0, -0.030, sz * 0.020)), k + inner * 0.085 + Vector((0, -0.024, sz * 0.080)), e + inner * 0.075 + Vector((0, -0.030, -sz * 0.070)),
            e + inner * 0.030 + Vector((0, -0.030, -sz * 0.010))], 0.0085, "hose", 0.05, 6, lv=0)
    # tilt bearing: orange housing across the end of the boom
    n = Vector((sx, 0, 0))
    c = Vector((0, e.y, e.z))
    b.tube(c + n * 0.364, c + n * 0.455, 0.073, "safety", (28, 18, 16)[r.lod], lv=2)
    b.tube(c + n * 0.352, c + n * 0.366, 0.052, "graphite", 20, open=2, lv=1)
    b.nut(c + n * 0.352, -n, 0.018, 0.008)
    # hip: two cheeks round the leg drum
    h = hip(i)
    f = Stift(body, bone_frame(h, leg_dir(i), Y, leg_dir(i).cross(Vector(Y))))
    for t in (-1, 1):
        f.plate(f.out((0, 0, 0.036), (-0.036, 0.190), (0.036, 0.190)), *sorted((t * 0.0285, t * 0.0385)), "graphite", 0, lv=1)
        f.nut((0, 0, t * 0.0385), (0, 0, t), 0.017, 0.006)
    if r.lod == 2:                                       # one strut instead of the cheeks, it swallows the root of the leg
        f.box((0, 0.082, 0), (0.074, 0.240, 0.078), "graphite", bevel=0, lv=2)


def belly(r, body):
    """Ring of the tractor coil round the mouth of the shaft, four arms with the hinges of the claw and rubber buffers."""
    b = Stift(body)
    n, bore = (24, 16, 8)[r.lod], (0.094, 0.098, 0)[r.lod]
    m = axis_frame((0, 0, 0), (0, -1, 0))
    if r.lod < 2:
        body.add(K.geo_lathe_z([(bore, 0.120), (0.172, 0.120), (0.172, 0.206), (0.158, 0.222), (bore, 0.222)], n, closed=True), m, "graphite", keep=True)
    else:
        b.lathe((0, 0, 0), (0, -1, 0), [(0, 0.110), (0.172, 0.120), (0.165, 0.222), (0, 0.222)], "graphite", 26, lv=2)
    body.add(K.geo_lathe_z([(0.106, 0.216), (0.146, 0.216), (0.142, 0.2300), (0.110, 0.2300)], n, closed=True), m, "glow_cyan", keep=True)
    for k, e in enumerate(CLAW_DIRS):
        t = claw_axis(k)
        p = e * CLAW_P.x + Vector((0, CLAW_P.y, 0))
        b.girder([tuple(e * 0.150 + Vector((0, -0.166, 0))) + (0.070, 0.056), tuple(e * 0.300 + Vector((0, -0.170, 0))) + (0.062, 0.054),
                  tuple(e * 0.402 + Vector((0, -0.182, 0))) + (0.060, 0.050)] if r.lod < 2 else
                 [tuple(e * 0.150 + Vector((0, -0.166, 0))) + (0.070, 0.056), tuple(p + e * 0.020) + (0.060, 0.050)], "hull_dark")
        f = Stift(body, bone_frame(p, e, Y, e.cross(Vector(Y))))
        for s in (-1, 1):
            f.plate(f.out((0, 0, 0.032), (-0.062, 0.050), (-0.062, 0.006)), *sorted((s * 0.0385, s * 0.0515)), "graphite", 0, lv=1)
            f.nut((0, 0, s * 0.0515), (0, 0, s), 0.015, 0.006)
        f.box((-0.060, 0.026, 0), (0.024, 0.048, 0.094), "graphite", bevel=0, lv=1)
        # buffer the load is pressed against
        q = e * 0.292
        b.tube(q + Vector((0, -0.185, 0)), q + Vector((0, -0.262, 0)), 0.024, "chrome", 10, chamfer=0, open=1, lv=1)
        b.tube(q + Vector((0, -0.256, 0)), q + Vector((0, -0.284, 0)), 0.037, "rubber", 12, 0.031, chamfer=0, lv=1)
        b.tube(q + Vector((0, -0.190, 0)), q + Vector((0, -0.222, 0)), 0.034, "safety", 12, chamfer=0, lv=0)


def tail(r, body):
    """Power cells in saddles, fan housing, tail lights, handle, socket of the aerial."""
    b = Stift(body)
    for s in (-1, 1):
        c = Vector((s * 0.172, 0.034, -0.434))
        b.tube(c + Vector((0, -0.096, 0)), c + Vector((0, 0.096, 0)), 0.048, "hull", 16, chamfer=0, open=3, lv=1)
        for e in (-1, 1):
            b.tube(c + Vector((0, e * 0.090, 0)), c + Vector((0, e * 0.122, 0)), 0.054, "safety", 16 if r.lod == 0 else 12, 0.046, chamfer=0, lv=1)
            b.tube(c + Vector((0, e * 0.120, 0)), c + Vector((0, e * 0.132, 0)), 0.020, "iron", 8, open=1, lv=0)
        if r.lod == 2:
            b.tube(c + Vector((0, -0.122, 0)), c + Vector((0, 0.122, 0)), 0.052, "hull", 16, lv=2)
        b.box((s * 0.122, 0.034, -0.434), (0.060, 0.120, 0.060), "graphite", bevel=0, lv=2)
        d = Vector((s * 0.72, 0, -0.69)).normalized()
        f = Stift(body, bone_frame(c + d * 0.0470, d.cross(Vector(Y)) * -1, Y, d))
        f.lamp((0, 0, 0), (0.016, 0.124, 0.006), rim=0.007, lv=1)
        b.lamp((s * 0.078, 0.1435, -0.525), (0.026, 0.020, 0.005), "glow_red", (0, 180, 0), rim=0.006, lv=1)
    c = FAN
    if r.lod == 2:
        b.lathe(c, (0, 0, -1), [(0.095, -0.024), (0.095, 0.022), (0, 0.022)], "safety", 20, lv=2)
    else:
        b.p.add(K.geo_lathe_z([(0.079, -0.024), (0.095, -0.024), (0.098, 0.012), (0.094, 0.022), (0.079, 0.022)], (20, 12, 8)[r.lod], closed=True), axis_frame(c, (0, 0, -1)), "safety", keep=True)
    b.lathe((0, c.y, -0.5250), (0, 0, -1), [(0.058, -0.004), (0.055, 0.0035), (0.030, 0.0035), (0.027, -0.004)], "glow_cyan", 16, lv=0)
    for y in (-0.036, 0.036):
        b.box((0, c.y + y, c.z - 0.0205), (0.160, 0.007, 0.006), "iron", bevel=0, lv=0)
    b.hazard((0, -0.090, -0.527), (0.130, 0.026, 0.008), 4, (0, 180, 0))
    b.pipe([(0.020, 0.170, -0.405), (0.020, 0.222, -0.405), (0.020, 0.222, -0.500), (0.020, 0.170, -0.500)], 0.0085, "safety", 0.022, 6, lv=0)
    b.tube(AERIAL + Vector((0, -0.024, 0)), AERIAL + Vector((0, 0.002, 0)), 0.018, "graphite", 10, open=1, lv=1)


def rumpf(r, body):
    frame(r, body), armour(r, body), front(r, body), coolers(r, body), winch(r, body), belly(r, body), tail(r, body)
    for i in range(4):
        boom(r, body, i)
