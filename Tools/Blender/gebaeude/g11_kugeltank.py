"""g11 Kugeltank (Building_BallTank): 4 x 4 m water store, the detailed successor of Tools/Blender/pumpen/p04_kugeltank.py.

Unity space, metres, +z = operating side, origin = footprint centre at the foot. Drop-in replacement of the pump kit model:
same file name, footprint, height (5.2 m), anchors (Bedienpult, Port_In above the inlet dish, Port_Out at the outlet),
the collider names Sockel, Kugel, Beine and Pult, and every part that Assets/_Game/Buildings/PumpRig.cs drives:

  Fuellstand    the water body INSIDE the sphere, seen through the window band; pivot at its foot (the false floor at the
                bottom of the band), PumpRig scales it along y with the fill (was: water column in an outside standpipe)
  Schwimmer     float on the guide rod at the front right, slides along y by fill x 2.6 m (RIG float)
  Zeiger0       needle of the pressure gauge on the front board, turns about z, rest pointing up
  Ventilrad0    outlet valve wheel facing +z, turns about z
  Statuslampe, Stufe1..2

Layout: the sphere (centre (0, 2.98, -0.12), r 1.66) stands on six legs. A band of seven windows on the front half shows
the water inside; a stirrer turns in it. On top: a deck with railing, the inlet dish (Port_In) with four inlet nozzles,
one for each water beam (TankInputs = 4), two beacons, the stirrer drive, a vent and an aerial; a ladder runs up the left
side and over the sphere. Below: the outlet pump with an impeller behind a window, the outlet valve and the outlet nozzle
(Port_Out). Front: control console (Bedienpult) and a gauge board with the level marks.

Every other moving part is declared with r.moving(...) for the movement table (gebaeude_kit: MOTION TABLE); "fill" is
BuildingRig.Fill (g10_pumpwerk adds it to the kit's signal list).
"""
import math

from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import PLAN, Pen, X, Y, Z, axis_frame, bone_frame, cut_rect, trs
import pump_kit as P
from g10_pumpwerk import beacon, dial, impeller, needle, paddles, plan, pose_extra, side, wheel

if "fill" not in G.SIGNALS:
    G.SIGNALS = G.SIGNALS + ("fill",)

NAME = "Building_BallTank"
DESCRIPTION = ("Kugeltank 4 x 4 m: Kugel auf sechs Beinen mit Fensterband (Wasserkoerper Fuellstand und Ruehrwerk innen), "
               "Schwimmer an der Fuehrungsstange, Deck mit Einlassschale (Port_In) und vier Einlassduesen, Auslasspumpe mit "
               "Ventilrad und Auslassduese (Port_Out), Pult und Anzeigetafel vorne.")
SIZE = 5.2
FOOTPRINT = (4.0, 4.0)
HEIGHT = 5.2
LEVELS = 2
PARTS = ("Fuellstand", "Schwimmer", "Zeiger0", "Ventilrad0")
ANCHORS = ("Port_In",)
RIG = {"float": 2.6}
AO_REACH = 0.34

C = Vector((0.0, 2.98, -0.12))     # centre of the sphere
RAD = 1.66
SKIN = 0.03                         # painted outer skin
LINER = 0.02                        # dark liner inside
LAT0, LAT1 = -18.0, 34.0            # window band (latitude, degrees)
FLOOR = C.y + RAD * math.sin(math.radians(LAT0))    # false floor at the bottom of the band = foot of the water
WATER_R = 1.27
WATER_H = C.y + RAD * math.sin(math.radians(LAT1)) - FLOOR
WINDOWS = (-72, -48, -24, 0, 24, 48, 72)            # window centres (azimuth from +z towards +x)
WIN_HALF = 8.0
LEG_A = (30, 90, 150, 210, 270, 330)                # leg directions (degrees from +x towards +z)
DECK = 4.6
ROD = (1.7, 1.25)                   # float guide rod x, z
FLOAT_Y0 = 1.45
OUT_Y, OUT_Z = 1.1, 0.95            # outlet line
PUMP = (0.72, 0.62, 0.95)           # outlet pump volute centre, facing +z
VALVE_X = 1.25

CLEAR = (
    ("place in front of the console", (-0.45, 0.3, 1.93), (0.45, 2.0, 2.2), ()),
    ("place in front of the board", (-1.85, 0.3, 1.9), (-0.85, 2.0, 2.2), ()),
)
UNCOVERED_OK = ()

VIEWS = (
    ("vorne", (-5.6, 4.0, 8.0), (0.0, 2.35, 0.1), 40, (0.9, 0, 2.6, 200)),
    ("hinten", (6.2, 4.6, -7.2), (0.0, 2.4, -0.3), 40, (2.6, 0, -2.4, 30)),
    ("oben", (1.8, 12.5, 4.8), (0.0, 2.2, 0.0), 34, None),
    ("nah", (0.9, 2.3, 4.6), (-0.5, 2.1, 0.6), 48, None),
    ("deck", (2.4, 6.6, 2.3), (0.0, 4.75, -0.12), 44, None),
    ("rechts", (8.0, 3.4, 1.8), (0.0, 2.4, -0.1), 38, (2.65, 0, 0.6, 90)),
    ("links", (-7.8, 3.4, -1.8), (0.0, 2.4, -0.2), 38, (-2.7, 0, 0.9, 270)),
)
WORK_VIEWS = (
    ("vorne", (-5.6, 4.0, 8.0), (0.0, 2.35, 0.1), 40, (0.9, 0, 2.6, 200)),
    ("nah", (0.9, 2.3, 4.6), (-0.5, 2.1, 0.6), 48, None),
    ("deck", (2.4, 6.6, 2.3), (0.0, 4.75, -0.12), 44, None),
)
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.6, "fill": 0.6}
WORK_SECONDS = 0.7


# ------------------------------------------------------------------ sphere geometry
def on_sphere(lat, az, r):
    la, a = math.radians(lat), math.radians(az)
    return (C.x + r * math.cos(la) * math.sin(a), C.y + r * math.sin(la), C.z + r * math.cos(la) * math.cos(a))


def patch(lat0, lat1, az0, az1, r0, r1, nl, na):
    """Closed piece of a spherical shell between two latitudes, two azimuths and two radii (verts, faces)."""
    verts, faces = [], []
    grid = {}
    for side_, r in ((0, r0), (1, r1)):
        for i in range(nl + 1):
            for k in range(na + 1):
                grid[side_, i, k] = len(verts)
                verts.append(on_sphere(lat0 + (lat1 - lat0) * i / nl, az0 + (az1 - az0) * k / na, r))
    g = grid
    for i in range(nl):
        for k in range(na):
            faces.append((g[1, i, k], g[1, i, k + 1], g[1, i + 1, k + 1], g[1, i + 1, k]))
            faces.append((g[0, i, k], g[0, i + 1, k], g[0, i + 1, k + 1], g[0, i, k + 1]))
    for i in range(nl):
        for k in (0, na):
            faces.append((g[0, i, k], g[1, i, k], g[1, i + 1, k], g[0, i + 1, k]))
    for k in range(na):
        for i in (0, nl):
            faces.append((g[0, i, k], g[0, i, k + 1], g[1, i, k + 1], g[1, i, k]))
    return verts, faces


def put_patch(pen, lat0, lat1, az0, az1, r0, r1, colour, lv=2):
    lod = pen.lod
    nl = max(2, int(abs(lat1 - lat0) / (4.0, 7.0, 12.0)[lod] + 0.5))
    na = max(1, int(abs(az1 - az0) / (4.0, 7.5, 15.0)[lod] + 0.5))
    pen.put(patch(lat0, lat1, az0, az1, r0, r1, nl, na), Matrix.Identity(4), colour, lv=lv)


def cap_profile(lat_from, lat_to, r_out, r_in, steps):
    """Lathe profile (r, y - C.y) of a closed cap shell from lat_from (pole) to lat_to and back on the inner radius."""
    out = []
    for k in range(steps + 1):
        la = math.radians(lat_from + (lat_to - lat_from) * k / steps)
        out.append((max(0.0, r_out * math.cos(la)), r_out * math.sin(la)))
    for k in range(steps, -1, -1):
        la = math.radians(lat_from + (lat_to - lat_from) * k / steps)
        out.append((max(0.0, r_in * math.cos(la)), r_in * math.sin(la)))
    return out


def ring_at(lat):
    return C.y + RAD * math.sin(math.radians(lat)), RAD * math.cos(math.radians(lat))


# ------------------------------------------------------------------ builders
def plinth(r, b):
    p = Pen(b)
    p.box((0, 0.1, 0), (3.9, 0.2, 3.9), "graphite", bevel=0.05, lv=2)
    xs = (-1.9, -1.27, -0.63, 0.0, 0.63, 1.27, 1.9)
    if r.lod == 2:
        p.box((0, 0.22, 0), (3.76, 0.04, 3.76), "deck", bevel=0, lv=2)
    else:
        for i, (x0, x1) in enumerate(zip(xs, xs[1:])):
            for k, (z0, z1) in enumerate(zip(xs, xs[1:])):
                verts, faces = P.K.geo_frustum((x1 - x0 - 0.02, z1 - z0 - 0.02), (x1 - x0 - 0.05, z1 - z0 - 0.05), 0.04)
                centre = abs((x0 + x1) / 2) < 0.7 and abs((z0 + z1) / 2 + 0.12) < 0.7
                colour = "floor_dark" if centre else "deck" if (i + k) % 2 else "floor"
                p.put((verts, faces), trs(((x0 + x1) / 2, 0.2, (z0 + z1) / 2)), colour, 0, lv=1)
    f = Pen(b, bone_frame((0, 0, 1.95), X, Y, Z))
    f.hazard((0.0, 0.1, 0.004), (3.3, 0.11, 0.012), 18, lv=1)
    for sx in (-1, 1):
        for sz in (-1, 1):
            p.box((sx * 1.88, 0.125, sz * 1.88), (0.16, 0.25, 0.16), "safety", bevel=0.03, lv=1)
            p.screw((sx * 1.88, 0.25, sz * 1.88), Y, 0.04)
    # drain ring around the outlet under the sphere
    p.ring((0, 0.24, C.z), Y, 0.42, 0.5, -0.004, 0.006, "hazard", 28, lv=0)
    for k in range(8):
        a = math.radians(k * 45 + 22.5)
        p.box((0.46 * math.cos(a), 0.246, C.z + 0.46 * math.sin(a)), (0.05, 0.01, 0.05), "graphite_dark", bevel=0, lv=0)


def sphere(r, b):
    p = Pen(b)
    y_band0, _ = ring_at(LAT0)
    y_band1, _ = ring_at(LAT1)
    steps = (12, 7, 4)[r.lod]
    # caps: painted skin outside, dark liner inside (two closed shells)
    for lat_a, lat_b in ((-90.0, LAT0), (90.0, LAT1)):
        p.lathe(tuple(C), Y, cap_profile(lat_a, lat_b, RAD, RAD - SKIN, steps), "tank", 48, lv=2)
        p.lathe(tuple(C), Y, cap_profile(lat_a, lat_b, RAD - SKIN, RAD - SKIN - LINER, steps), "graphite_dark", 48, lv=2)
    # band: solid back, mullions between the windows on the front half
    back0, back1 = WINDOWS[-1] + WIN_HALF, 360 + WINDOWS[0] - WIN_HALF
    put_patch(p, LAT0, LAT1, back0, back1, RAD - SKIN, RAD, "tank")
    put_patch(p, LAT0, LAT1, back0, back1, RAD - SKIN - LINER, RAD - SKIN, "graphite_dark")
    for a, b_ in zip(WINDOWS, WINDOWS[1:]):
        put_patch(p, LAT0, LAT1, a + WIN_HALF, b_ - WIN_HALF, RAD - SKIN - LINER, RAD + 0.035, "safety")
        mid = (a + b_) / 2
        put_patch(p, LAT0 + 2, LAT1 - 2, mid - 0.7, mid + 0.7, RAD + 0.03, RAD + 0.042, "glow_cyan", lv=0)
    for edge in (back0, back1):
        put_patch(p, LAT0, LAT1, edge - 3.0, edge + 3.0, RAD - SKIN - LINER, RAD + 0.045, "safety")
    # fill scale on the mullion right of the middle window
    for k in range(9):
        lat = LAT0 + 4 + k * (LAT1 - LAT0 - 8) / 8
        put_patch(p, lat - 0.4, lat + 0.4, 9.0, 11.5 if k % 4 else 14.5, RAD + 0.034, RAD + 0.045, "hazard" if k % 4 == 0 else "dial", lv=0)
    # sills: rings around the sphere at the band edges, weld bands further out
    p.ring((C.x, y_band0, C.z), Y, 1.50, RAD * math.cos(math.radians(LAT0)) + 0.06, -0.045, 0.03, "aqua", 48, lv=2)
    p.ring((C.x, y_band1, C.z), Y, 1.32, RAD * math.cos(math.radians(LAT1)) + 0.06, -0.03, 0.045, "aqua", 48, lv=2)
    p.ring((C.x, y_band0, C.z), Y, RAD * math.cos(math.radians(LAT0)) + 0.055, RAD * math.cos(math.radians(LAT0)) + 0.065, -0.04, -0.02,
           "glow_cyan", 48, lv=0)
    for lat in (-48.0, 56.0):
        y, rr = ring_at(lat)
        p.ring((C.x, y, C.z), Y, rr - 0.08, rr + 0.025, -0.035, 0.035, "aqua_dark", 48, lv=1)
        for k in range(32):
            a = 360 * k / 32
            n = Vector(on_sphere(lat + (5 if lat > 0 else -5), a, 1.0)) - C
            p.screw(on_sphere(lat + (5 if lat > 0 else -5), a, RAD), tuple(n.normalized()), 0.014, "aqua_dark")
    # false floor inside (the water rests on it), stirrer foot bearing
    p.lathe((C.x, FLOOR - 0.035, C.z), Y, [(0, 0), (1.53, 0), (1.53, 0.035), (0, 0.035)], "aqua_dark", 48, lv=2)
    p.lathe((C.x, FLOOR, C.z), Y, [(0.12, 0), (0.1, 0.05), (0.05, 0.07), (0, 0.07)], "graphite", 14, lv=1)
    # water body (PumpRig: Fuellstand, scaled along y with the fill)
    w = r.part("Fuellstand", pivot=(C.x, FLOOR, C.z), parent=b)
    q = Pen(w)
    q.lathe((C.x, FLOOR, C.z), Y, [(0, 0), (WATER_R, 0), (WATER_R, WATER_H), (0, WATER_H)], "water", 48, lv=2)
    q.ring((C.x, FLOOR, C.z), Y, WATER_R - 0.002, WATER_R + 0.012, WATER_H - 0.03, WATER_H, "glint", 48, lv=0)
    return y_band0, y_band1


def stirrer(r, b):
    """Ruehrwerk: shaft down the axis from the top with two paddle crosses, seen through the windows."""
    y_top = C.y + RAD - 0.05
    part = r.moving("Ruehrwerk", (C.x, FLOOR + 0.07, C.z), b, "Spin", Y, 45, "power",
                    "stirrer inside the sphere, seen through the window band, turns slowly while the tank has power")
    q = Pen(part)
    q.tube((C.x, FLOOR + 0.07, C.z), (C.x, y_top, C.z), 0.045, "chrome", 12, lv=1)
    for y, phase in ((FLOOR + 0.45, 0), (FLOOR + 1.15, 45)):
        q.lathe((C.x, y - 0.06, C.z), Y, [(0.045, 0), (0.09, 0.0), (0.09, 0.12), (0.045, 0.12)], "graphite", 12, lv=1)
        for k in range(4):
            g = q.sub(Matrix.Translation(Vector((C.x, y, C.z))) @ Matrix.Rotation(math.radians(phase + 90 * k), 4, 'Y'))
            g.box((0.5, 0, 0), (0.75, 0.04, 0.05), "chrome", bevel=0, lv=1)
            g.box((0.82, 0, 0), (0.12, 0.26, 0.03), "safety" if k % 2 else "hazard", rot=(0, 0, 0), bevel=0.01, lv=1)


def legs(r, b):
    p = Pen(b)
    tops = []
    for a in LEG_A:
        ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
        y_top, rr = ring_at(-30.0)
        top = Vector((C.x + ca * (rr - 0.02), y_top, C.z + sa * (rr - 0.02)))
        foot = Vector((C.x + ca * 1.55, 0.24, C.z + sa * 1.55))
        tops.append((top, foot, ca, sa))
        p.tube(foot + Vector((0, 0.08, 0)), top, 0.085, "graphite", 14, lv=2)
        for t in (0.25, 0.62):
            c = foot.lerp(top, t)
            p.tube(c - (top - foot).normalized() * 0.05, c + (top - foot).normalized() * 0.05, 0.1, "safety", 14, lv=1)
        p.box((foot.x, 0.28, foot.z), (0.34, 0.08, 0.34), "graphite_dark", rot=(0, -a, 0), bevel=0.02, lv=1)
        p.lathe((foot.x, 0.32, foot.z), Y, [(0.14, 0), (0.1, 0.06), (0.085, 0.1), (0, 0.1)], "graphite", 14, lv=1)
        for k in range(4):
            q = math.radians(a + 45 + 90 * k)
            p.screw((foot.x + 0.13 * math.cos(q), 0.32, foot.z + 0.13 * math.sin(q)), Y, 0.022)
        # saddle pad welded to the sphere
        n = (top - C).normalized()
        pad = Pen(b, axis_frame(top, n))
        pad.lathe((0, 0, -0.05), Z, [(0.0, 0.0), (0.2, 0.0), (0.2, 0.06), (0.14, 0.1), (0, 0.1)], "safety_dark", 16, lv=1)
    # ring girder and cross bracing on the back and the sides (the front bays stay open for the console and the pump)
    for k in range(6):
        (t0, f0, _, _), (t1, f1, _, _) = tops[k], tops[(k + 1) % 6]
        mid_a = (LEG_A[k] + 60 / 2) % 360
        if 20 < mid_a < 160:
            continue
        m0, m1 = f0.lerp(t0, 0.4), f1.lerp(t1, 0.4)
        p.tube(m0, m1, 0.045, "hull_dark", 10, lv=1)
        p.tube(f0.lerp(t0, 0.08), m1, 0.03, "hull_shade", 8, chamfer=0, lv=1)
        p.tube(f1.lerp(t1, 0.08), m0, 0.03, "hull_shade", 8, chamfer=0, lv=1)
        p.tube(m0.lerp(t0, 0.75), m1.lerp(t1, 0.75), 0.035, "hull_dark", 10, lv=1)
    # outlet at the bottom pole
    p.tube((C.x, C.y - RAD - 0.06, C.z), (C.x, C.y - RAD + 0.08, C.z), 0.2, "graphite", 18, lv=1)
    p.screws((C.x, C.y - RAD - 0.06, C.z), (0, -1, 0), 0.17, 8, 0.016)


def outlet(r, b):
    """Suction from the bottom pole, outlet pump with an impeller behind a window, valve, outlet nozzle (Port_Out)."""
    p = Pen(b)
    vx, vy, vz = PUMP
    P.pipe(b, [(C.x, C.y - RAD - 0.06, C.z), (C.x, 0.55, C.z), (C.x, 0.55, vz), (vx - 0.31, 0.55, vz)], 0.08, "aqua", bend=0.16)
    # volute facing +z
    spiral = [((0.24 + 0.08 * t / 36) * math.cos(math.radians(t * 10)), (0.24 + 0.08 * t / 36) * math.sin(math.radians(t * 10))) for t in range(37)]
    z0, z1 = vz + 0.1, vz - 0.12
    f = Pen(b, Matrix.Translation((vx, vy, 0)))
    f.plate(spiral, z1, z0, "aqua", 0.02, lv=2)
    f.box((0.27, 0.22, (z0 + z1) / 2), (0.11, 0.44, z0 - z1 - 0.04), "aqua", bevel=0.015, lv=2)
    f.ring((0, 0, 0), Z, 0.17, 0.26, z0, z0 + 0.06, "safety", 28, lv=1)
    f.ring((0, 0, 0), Z, 0.16, 0.175, z0, z0 + 0.05, "glow_cyan", 28, lv=0)
    f.screws((0, 0, z0 + 0.06), Z, 0.22, 8, 0.014)
    part = r.moving("Laufrad", (vx, vy, z0 + 0.03), b, "Spin", Z, -600, "working",
                    "outlet pump impeller behind its window, spins while the tank delivers water")
    impeller(Pen(part), (vx, vy, z0 + 0.03), Z, 0.15, 7, "hazard")
    p.box((vx, 0.3, vz - 0.05), (0.5, 0.12, 0.3), "graphite", bevel=0.02, lv=1)
    # motor behind the volute with its fan
    p.tube((vx, vy, z1), (vx, vy, z1 - 0.36), 0.17, "hull", 20, lv=2)
    for k in range(4):
        p.ring((vx, vy, z1 - 0.04), (0, 0, -1), 0.165, 0.19, 0.03 + k * 0.08, 0.06 + k * 0.08, "hull_shade", 20, lv=0)
    p.ring((vx, vy, z1 - 0.36), (0, 0, -1), 0.13, 0.17, 0.0, 0.05, "graphite", 20, lv=1)
    p.box((vx, 0.36, z1 - 0.18), (0.32, 0.24, 0.3), "graphite", bevel=0.02, lv=1)
    fan = r.moving("Pumpenluefter", (vx, vy, z1 - 0.38), b, "Spin", Z, 720, "working", "fan on the outlet pump motor")
    Pen(fan).fan((vx, vy, z1 - 0.38), (0, 0, -1), 0.11, 5, "hull_shade", "safety", 0.035, lv=1)
    p.box((vx + 0.17, vy + 0.1, z1 - 0.18), (0.08, 0.12, 0.16), "graphite_dark", bevel=0.01, lv=0)
    # discharge up, then towards +x through the valve to the nozzle
    rise = vx + 0.32
    P.pipe(b, [(rise, vy + 0.1, vz - 0.01), (rise, OUT_Y, vz - 0.01), (rise + 0.2, OUT_Y, OUT_Z)], 0.07, "aqua", bend=0.12, flanges=False)
    P.pipe(b, [(rise + 0.12, OUT_Y, OUT_Z), (1.8, OUT_Y, OUT_Z)], 0.08, "aqua", flanges=True)
    p.box((VALVE_X, OUT_Y, OUT_Z), (0.24, 0.26, 0.24), "safety_dark", bevel=0.03, lv=1)
    p.tube((VALVE_X, OUT_Y, OUT_Z + 0.12), (VALVE_X, OUT_Y, OUT_Z + 0.2), 0.04, "graphite", 10, lv=0)
    p.tube((VALVE_X, OUT_Y, OUT_Z + 0.2), (VALVE_X, OUT_Y, OUT_Z + 0.24), 0.016, "chrome", 6, chamfer=0, lv=0)
    vw = r.part("Ventilrad0", pivot=(VALVE_X, OUT_Y, OUT_Z + 0.26), parent=b)
    wheel(Pen(vw), (VALVE_X, OUT_Y, OUT_Z + 0.26), Z, 0.18, "safety", 4)
    # flow indicator and pressure gauge on the line
    c = Vector((1.55, OUT_Y, OUT_Z))
    p.tube(c, c + Vector((0, 0, 0.13)), 0.1, "hull", 20, lv=1)
    p.ring(c + Vector((0, 0, 0.13)), Z, 0.075, 0.11, 0.0, 0.06, "safety", 20, lv=0)
    p.ring(c + Vector((0, 0, 0.13)), Z, 0.07, 0.076, 0.0, 0.05, "glow_cyan", 20, lv=0)
    flow = r.moving("Durchfluss0", tuple(c + Vector((0, 0, 0.165))), b, "Spin", Z, 320, "working", "flow indicator in the outlet line")
    paddles(Pen(flow), c + Vector((0, 0, 0.165)), Z, 0.065)
    gc = (rise, OUT_Y + 0.3, vz - 0.01)
    p.tube((rise, OUT_Y + 0.05, vz - 0.01), (rise, OUT_Y + 0.22, vz - 0.01), 0.016, "chrome", 6, chamfer=0, lv=0)
    dial(p, (gc[0], gc[1], gc[2] + 0.02), 0.07, Z, rim="safety")
    nd = r.moving("Druckzeiger1", (gc[0], gc[1], gc[2] + 0.02), b, "Turn", Z, -160, "working", "outlet pressure while the pump runs")
    needle(nd, (gc[0], gc[1], gc[2] + 0.02), 0.07, Z, 210)
    # outlet nozzle with a flap (Port_Out beyond it)
    p.lathe((1.8, OUT_Y, OUT_Z), X, [(0.08, 0.0), (0.12, 0.0), (0.12, 0.04), (0.1, 0.12), (0.09, 0.12), (0.07, 0.04)], "graphite", 18, lv=1)
    p.ring((1.92, OUT_Y, OUT_Z), X, 0.09, 0.105, -0.005, 0.0, "glow_cyan", 18, lv=0)
    p.box((1.82, 0.67, OUT_Z), (0.14, 0.86, 0.14), "graphite", bevel=0.01, lv=1)
    flap = r.moving("Auslassklappe", (1.935, OUT_Y + 0.12, OUT_Z), b, "Turn", Z, 70, "working",
                    "outlet flap swings open while water flows to the hopper")
    q = Pen(flap)
    q.tube((1.935, OUT_Y + 0.12, OUT_Z - 0.08), (1.935, OUT_Y + 0.12, OUT_Z + 0.08), 0.014, "chrome", 6, chamfer=0, lv=0)
    q.box((1.94, OUT_Y + 0.01, OUT_Z), (0.02, 0.21, 0.2), "safety", bevel=0.005, lv=1)
    q.box((1.952, OUT_Y + 0.01, OUT_Z), (0.006, 0.05, 0.12), "hazard", bevel=0, lv=0)
    r.anchor("Port_Out", (2.3, 1.1, 0.95), b)


def float_rail(r, b):
    """Guide rod with a scale at the front right; Schwimmer (PumpRig) rides on it; Statuslampe on the top yoke."""
    x, z = ROD
    p = Pen(b)
    top = FLOAT_Y0 + RIG["float"] + 0.35
    p.box((x, 0.29, z), (0.24, 0.1, 0.24), "graphite", bevel=0.02, lv=1)
    p.tube((x, 0.3, z), (x, top, z), 0.03, "chrome", 10, lv=2)
    p.tube((x, 0.3, z), (x, 1.3, z), 0.045, "graphite", 10, lv=1)
    # scale board on the left of the rod
    sx0, sx1 = 1.38, 1.53
    p.span((sx0, sx1), (FLOAT_Y0 - 0.1, top - 0.1), (z - 0.03, z - 0.01), "petrol", 0.01, lv=1)
    for k in range(14):
        y = FLOAT_Y0 + k * RIG["float"] / 13
        major = k % 4 == 0
        p.span((sx0 + (0.02 if major else 0.07), sx1 - 0.02), (y - 0.008, y + 0.008), (z - 0.012, z - 0.004), "hazard" if major else "dial", 0, lv=0)
    p.span((sx0 + 0.005, sx0 + 0.015), (FLOAT_Y0 - 0.05, top - 0.15), (z - 0.012, z - 0.004), "glow_cyan", 0, lv=0)
    for y in (FLOAT_Y0 - 0.1, top - 0.1):
        p.box(((sx1 + x) / 2, y, z - 0.02), (x - sx1 + 0.03, 0.04, 0.03), "graphite", bevel=0, lv=0)
    # top yoke with a strut to the sphere
    p.box((x, top + 0.04, z), (0.2, 0.08, 0.2), "graphite", bevel=0.015, lv=1)
    d = Vector((x - C.x, 0, z - C.z)).normalized()
    y_strut = top - 0.2
    rr = math.sqrt(RAD * RAD - (y_strut - C.y) ** 2)
    p.tube((x, y_strut, z), (C.x + d.x * (rr - 0.02), y_strut, C.z + d.z * (rr - 0.02)), 0.035, "graphite", 10, lv=1)
    pad = Pen(b, axis_frame(Vector(on_sphere(math.degrees(math.asin((y_strut - C.y) / RAD)), math.degrees(math.atan2(d.x, d.z)), RAD)),
                            Vector((d.x, 0, d.z))))
    pad.lathe((0, 0, -0.04), Z, [(0, 0), (0.08, 0), (0.06, 0.05), (0, 0.05)], "graphite", 10, lv=0)
    lamp = r.part("Statuslampe", pivot=(x, top + 0.2, z), parent=b)
    Pen(lamp).lathe((x, top + 0.08, z), Y, [(0, 0), (0.12, 0.0), (0.125, 0.05), (0.12, 0.16), (0.07, 0.23), (0, 0.25)], "lamp", 18, lv=2)
    # the float: ring body around the rod, pointer over the scale
    fl = r.part("Schwimmer", pivot=(x, FLOAT_Y0, z), parent=b)
    q = Pen(fl)
    q.lathe((x, FLOAT_Y0 - 0.09, z), Y, [(0.036, 0.0), (0.1, 0.0), (0.14, 0.04), (0.14, 0.14), (0.1, 0.18), (0.036, 0.18)], "safety", 20, lv=1)
    q.ring((x, FLOAT_Y0, z), Y, 0.135, 0.145, -0.03, 0.03, "hazard", 20, lv=0)
    q.ring((x, FLOAT_Y0, z), Y, 0.036, 0.05, 0.09, 0.12, "graphite", 12, lv=0)
    q.box(((x - 0.12 + sx0 + 0.01) / 2, FLOAT_Y0, z), (x - 0.12 - sx0 - 0.01 + 0.02, 0.03, 0.03), "graphite", bevel=0, lv=1)
    Pen(fl, bone_frame((0, FLOAT_Y0, 0), X, Y, Z)).plate([(sx0 + 0.005, 0.0), (sx0 + 0.07, -0.03), (sx0 + 0.07, 0.03)], z, z + 0.018, "red", 0, lv=1)


def top(r, b):
    """Deck, railing with the ladder gate, turret with the inlet dish (Port_In) and four nozzles, beacons, stirrer drive, vent, aerial."""
    p = Pen(b)
    cx, cz = C.x, C.z
    # deck plate on brackets
    p.ring((cx, DECK, cz), Y, 0.3, 1.0, -0.05, 0.0, "deck", 48, lv=2)
    p.ring((cx, DECK, cz), Y, 0.97, 1.01, -0.09, 0.005, "safety", 48, lv=1)
    for k in range(8):
        a = 360 * k / 8 + 22.5
        y_s, rr = DECK - 0.06, 0.9
        foot = Vector(on_sphere(math.degrees(math.asin((DECK - 0.33 - C.y) / RAD)), a, RAD - 0.02))
        p.tube(foot, (cx + rr * math.sin(math.radians(a)), y_s, cz + rr * math.cos(math.radians(a))), 0.03, "graphite", 8, lv=1)
    # railing with a gap on -x for the ladder
    gap = (-100.0, -80.0)
    posts = [a for a in range(-60, 270, 30) if not (gap[0] - 1 < ((a + 180) % 360) - 180 < gap[1] + 1)] + list(gap)
    for a in posts:
        x, z = cx + 0.97 * math.sin(math.radians(a)), cz + 0.97 * math.cos(math.radians(a))
        p.tube((x, DECK - 0.01, z), (x, DECK + 0.5, z), 0.022, "safety", 8, lv=1)
    steps = 40
    for y, rad in ((DECK + 0.5, 0.022), (DECK + 0.26, 0.016)):
        pts = [(cx + 0.97 * math.sin(math.radians(gap[1] + (360 - (gap[1] - gap[0])) * k / steps)), y,
                cz + 0.97 * math.cos(math.radians(gap[1] + (360 - (gap[1] - gap[0])) * k / steps))) for k in range(steps + 1)]
        p.hose(pts, rad, "safety" if rad > 0.02 else "graphite", 0.05, 6, lv=1)
    hx, hz = cx + 0.97 * math.sin(math.radians(gap[1])), cz + 0.97 * math.cos(math.radians(gap[1]))
    ex, ez = cx + 0.97 * math.sin(math.radians(gap[0])), cz + 0.97 * math.cos(math.radians(gap[0]))
    gate = r.moving("Leitertor", (hx, DECK + 0.38, hz), b, "Turn", Y, -80, "door",
                    "safety gate at the head of the ladder swings inwards when someone climbs up")
    q = Pen(gate)
    for y in (DECK + 0.3, DECK + 0.46):
        q.tube((hx, y, hz), (ex, y, ez), 0.018, "hazard", 6, chamfer=0, lv=0)
    q.tube((hx, DECK + 0.28, hz), (hx, DECK + 0.48, hz), 0.03, "graphite", 8, chamfer=0, lv=0)
    q.tube((ex, DECK + 0.28, ez), (ex, DECK + 0.48, ez), 0.014, "hazard", 6, chamfer=0, lv=0)
    # turret and inlet dish
    p.tube((cx, DECK - 0.12, cz), (cx, DECK + 0.2, cz), 0.36, "graphite", 28, lv=2)
    p.ring((cx, DECK + 0.2, cz), Y, 0.2, 0.42, 0.0, 0.05, "safety", 28, lv=1)
    p.screws((cx, DECK + 0.25, cz), Y, 0.38, 12, 0.014)
    p.lathe((cx, DECK + 0.25, cz), Y, [(0, 0), (0.16, 0), (0.2, 0.06), (0.4, 0.2), (0.43, 0.26), (0.36, 0.25), (0.14, 0.1), (0, 0.1)], "hull", 32, lv=2)
    p.ring((cx, DECK + 0.25, cz), Y, 0.36, 0.43, 0.26, 0.29, "glow_cyan", 32, lv=1)
    p.lathe((cx, DECK + 0.35, cz), Y, [(0.0, 0.0), (0.08, 0.0), (0.06, 0.06), (0, 0.07)], "graphite", 12, lv=0)
    r.anchor("Port_In", (0.0, 5.39, -0.12), b)
    # four inlet nozzles, one for each water beam, with turning collars
    for i, a in enumerate((45, 135, 225, 315)):
        s, c = math.sin(math.radians(a)), math.cos(math.radians(a))
        x, z = cx + 0.6 * s, cz + 0.6 * c
        p.tube((x, DECK, z), (x, DECK + 0.32, z), 0.05, "aqua", 12, lv=1)
        p.tube((cx + 0.3 * s, DECK + 0.1, cz + 0.3 * c), (x, DECK + 0.1, z), 0.04, "aqua_dark", 10, lv=1)
        p.lathe((x, DECK + 0.32, z), Y, [(0.05, 0), (0.07, 0.02), (0.11, 0.14), (0.1, 0.15), (0.06, 0.04), (0.04, 0.03)], "hull", 16, lv=1)
        p.ring((x, DECK + 0.32, z), Y, 0.098, 0.112, 0.13, 0.145, "glow_cyan", 16, lv=0)
        p.box((x, DECK + 0.02, z), (0.14, 0.04, 0.14), "graphite", bevel=0.01, lv=0)
        col = r.moving(f"Einlasskragen{i}", (x, DECK + 0.24, z), b, "Spin", Y, 160 if i % 2 == 0 else -160, "working",
                       "inlet collar turns while water beams arrive (the tank takes up to four)")
        q = Pen(col)
        q.ring((x, DECK + 0.24, z), Y, 0.05, 0.075, -0.035, 0.035, "safety", 16, lv=1)
        for k in range(6):
            g = q.sub(Matrix.Translation(Vector((x, DECK + 0.24, z))) @ Matrix.Rotation(math.radians(60 * k), 4, 'Y'))
            g.box((0.085, 0, 0), (0.03, 0.06, 0.012), "hazard", rot=(25, 0, 0), bevel=0, lv=0)
    # beacons
    for i, a in enumerate((0, 90)):
        x, z = cx + 0.74 * math.sin(math.radians(a)), cz + 0.74 * math.cos(math.radians(a))
        beacon(r, b, f"Rundumleuchte{i}", (x, DECK, z), "working", 220 if i == 0 else -220, "beacon on the deck turns while water moves")
    # stirrer drive at the back: motor box with a fan on top, gear housing to the axis
    mx, mz = cx, cz - 0.68
    p.box((mx, DECK + 0.15, mz), (0.3, 0.3, 0.3), "petrol", bevel=0.03, lv=1)
    p.box((mx, DECK + 0.08, (mz + cz - 0.3) / 2), (0.16, 0.14, 0.4), "graphite", bevel=0.02, lv=1)
    p.ring((mx, DECK + 0.3, mz), Y, 0.11, 0.14, 0.0, 0.04, "safety", 20, lv=0)
    fan = r.moving("Ruehrluefter", (mx, DECK + 0.33, mz), b, "Spin", Y, -540, "power", "cooling fan of the stirrer drive")
    Pen(fan).fan((mx, DECK + 0.33, mz), Y, 0.1, 5, "hull_shade", "safety", 0.03, lv=1)
    p.box((mx + 0.152, DECK + 0.15, mz), (0.006, 0.05, 0.18), "glow_cyan", bevel=0, lv=0)
    # vent with a lifting cap
    vx, vz = cx + 0.8 * math.sin(math.radians(112)), cz + 0.8 * math.cos(math.radians(112))
    p.tube((vx, DECK, vz), (vx, DECK + 0.3, vz), 0.045, "graphite", 10, lv=1)
    cap = r.moving("Entlueftung", (vx, DECK + 0.3, vz), b, "Slide", Y, 0.05, "working", "vent cap lifts while the tank fills")
    Pen(cap).lathe((vx, DECK + 0.3, vz), Y, [(0.0, 0.0), (0.05, 0.0), (0.09, 0.02), (0.09, 0.04), (0.04, 0.07), (0, 0.075)], "red", 14, lv=1)
    # aerial
    ax, az = cx + 0.8 * math.sin(math.radians(248)), cz + 0.8 * math.cos(math.radians(248))
    p.tube((ax, DECK, az), (ax, DECK + 0.3, az), 0.025, "graphite", 8, lv=1)
    ant = r.moving("Antenne", (ax, DECK + 0.3, az), b, "Turn", Y, 80, "swing", "telemetry dish looks to and fro")
    q = Pen(ant)
    q.tube((ax, DECK + 0.3, az), (ax, DECK + 0.36, az), 0.04, "hull_dark", 10, lv=0)
    qd = Pen(ant, axis_frame(Vector((ax, DECK + 0.42, az)), Vector((0.6, 0.6, 0.53))))
    qd.lathe((0, 0, 0), Z, [(0, -0.02), (0.03, -0.02), (0.08, 0.0), (0.1, 0.03), (0.09, 0.035), (0.06, 0.01), (0, 0.0)], "hull", 16, lv=1)
    qd.ring((0, 0, 0), Z, 0.09, 0.104, 0.02, 0.035, "safety", 16, lv=0)
    qd.tube((0, 0, -0.08), (0, 0, 0.07), 0.008, "chrome", 6, chamfer=0, lv=0)


def ladder(r, b):
    """Straight ladder on the left up to the equator, then curved over the sphere to the deck gate."""
    p = Pen(b)
    z0, z1 = C.z - 0.2, C.z + 0.2
    rr = 1.78
    pts = [Vector((-rr, 0.24, 0))]
    for k in range(0, 13):
        lat = k * 4.6
        pts.append(Vector((-rr * math.cos(math.radians(lat)), C.y + rr * math.sin(math.radians(lat)), 0)))
    pts.append(Vector((-0.97, DECK + 0.5, 0)))
    for z in (z0, z1):
        p.hose([(v.x, v.y, z) for v in pts], 0.024, "safety", 0.2, 8, lv=1)
    # rungs along the path every 0.28 m
    path = [pts[0]] + pts[1:]
    dist, k = 0.0, 0
    targets = [0.35 + 0.28 * n for n in range(40)]
    for a, c in zip(path, path[1:]):
        seg = (c - a).length
        while k < len(targets) and targets[k] <= dist + seg:
            q = a.lerp(c, (targets[k] - dist) / seg)
            if q.y < DECK - 0.05:
                p.tube((q.x, q.y, z0), (q.x, q.y, z1), 0.016, "graphite", 6, chamfer=0, lv=0)
            k += 1
        dist += seg
    # stand-offs to the sphere and the leg
    for lat in (12.0, 36.0):
        q = Vector((-rr * math.cos(math.radians(lat)), C.y + rr * math.sin(math.radians(lat)), 0))
        s = Vector(on_sphere(lat, -90, RAD - 0.02))
        for z in (z0, z1):
            p.tube((q.x, q.y, z), (s.x, s.y, z), 0.018, "graphite", 6, chamfer=0, lv=0)
    p.box((-rr, 0.27, C.z), (0.14, 0.06, 0.5), "graphite_dark", bevel=0.01, lv=0)
    for y in (1.0, 2.0):
        p.tube((-rr, y, C.z), (-1.36, y, C.z), 0.02, "graphite", 6, chamfer=0, lv=0)


def board(r, b):
    """Gauge board at the front left: pressure (Zeiger0, PumpRig), fill and inflow; level marks underneath."""
    p = Pen(b)
    x0, x1, y0, y1, zb = -1.88, -0.84, 1.25, 2.12, 1.74
    for x in (x0 + 0.08, x1 - 0.08):
        p.box((x, (0.24 + y0) / 2 + 0.05, zb - 0.02), (0.08, y0 - 0.14, 0.08), "graphite", bevel=0.01, lv=2)
        p.box((x, 0.28, zb - 0.02), (0.2, 0.08, 0.2), "graphite_dark", bevel=0.01, lv=0)
    f = Pen(b, bone_frame((0, 0, zb), X, Y, Z))
    f.plate(cut_rect(x0, x1, y0, y1, 0.1, "cd"), -0.04, 0.03, "hull", 0.015, lv=2)
    f.plate(cut_rect(x0 - 0.02, x1 + 0.02, y1 - 0.02, y1 + 0.07, 0.04, "cd"), -0.05, 0.04, "safety", 0.01, lv=1)
    f.span((x0 + 0.08, x1 - 0.08), (y1 - 0.06, y1 - 0.035), (0.03, 0.04), "glow_cyan", 0, lv=0)
    gauges = (("Zeiger0", -1.6, 1.68, 0.17), ("Fuellzeiger", -1.13, 1.68, 0.2), ("Druckzeiger0", -1.36, 1.98, 0.08))
    for name, x, y, rad in gauges:
        c = (x, y, zb + 0.06)
        if rad > 0.1:
            p.tube((x, y, zb + 0.02), (x, y, zb + 0.06), rad * 1.2, "graphite", 24, lv=1)
        dial(p, c, rad, Z, body=False, lv=2 if rad > 0.1 else 1)
        if name == "Zeiger0":
            nd = r.part(name, pivot=c, parent=b)
            needle(nd, c, rad, Z, 90)
        elif name == "Fuellzeiger":
            nd = r.moving(name, c, b, "Turn", Z, -240, "fill", "fill gauge: from zero (fill 0) to the red end (full tank)")
            needle(nd, c, rad, Z, 210, "graphite_dark")
        else:
            nd = r.moving(name, c, b, "Turn", Z, -150, "working", "inflow pressure while water beams arrive")
            needle(nd, c, rad, Z, 210)
        if rad > 0.1:
            f.span((x - 0.12, x + 0.12), (y - rad - 0.11, y - rad - 0.06), (0.03, 0.042), "aqua" if name == "Fuellzeiger" else "safety", 0.003, lv=0)
    for u, v in ((x0 + 0.05, y0 + 0.05), (x1 - 0.05, y0 + 0.05), (x0 + 0.05, y1 - 0.1), (x1 - 0.05, y1 - 0.1)):
        f.screw((u, v, 0.03), Z, 0.014)
    P.level_marks(r, b, (-1.65, 1.08, 1.78), LEVELS)


def console(r, b):
    """Control console at the front (Bedienpult): slanted top with a level screen, buttons and a big stop button."""
    x0, x1, z0, z1 = -0.42, 0.42, 1.53, 1.88
    w = x1 - x0
    s = side(b, (0, 0, 0))
    body = [(z0, 0.24), (z1, 0.24), (z1, 0.34), (z1 + 0.02, 0.4), (z1 + 0.02, 0.8), (z1 - 0.22, 1.0), (z0, 1.04)]
    s.plate(body, x0 + 0.04, x1 - 0.04, "hull", 0.02, lv=2)
    cheek = [(z0 - 0.02, 0.24), (z1 + 0.04, 0.24), (z1 + 0.04, 0.82), (z1 - 0.21, 1.05), (z0 - 0.02, 1.08)]
    for e in (-1, 1):
        s.plate(cheek, *sorted((e * (w / 2 - 0.04), e * w / 2)), "safety", 0.012, lv=1)
    front = Pen(b, bone_frame((0, 0, z1 + 0.02), X, Y, Z))
    front.panel((x0 + 0.08, x1 - 0.08), (0.48, 0.74), (-0.01, 0.012), "petrol", 0.04, bevel=0.006, lv=2)
    front.span((x0 + 0.16, x1 - 0.16), (0.6, 0.62), (0.0, 0.018), "glow_cyan", 0, lv=0)
    up = Vector((0, 0.2, -0.22)).normalized()
    n = Vector(X).cross(up)
    if n.y < 0:
        n = -n
    mid = Vector((0, 0.94, z1 - 0.1))
    d = Pen(b, bone_frame(mid, X, up, n))
    d.span((-w / 2 + 0.06, w / 2 - 0.06), (-0.12, 0.12), (-0.01, 0.012), "graphite", 0.006, lv=1)
    d.span((-0.3, 0.04), (-0.09, 0.1), (0.008, 0.02), "screen", 0, lv=1)
    for k in range(7):
        h = (0.06, 0.09, 0.12, 0.14, 0.15, 0.1, 0.07)[k]
        d.span((-0.28 + k * 0.045, -0.25 + k * 0.045), (-0.08, -0.08 + h), (0.018, 0.026), "glow_cyan" if k < 5 else "aqua", 0, lv=0)
    for k in range(4):
        d.box((0.1 + (k % 2) * 0.07, 0.05 - (k // 2) * 0.08, 0.02), (0.045, 0.05, 0.022), ("safety", "leaf", "hull", "petrol")[k], bevel=0.004, lv=0)
    d.lathe((0.29, 0.0, 0.012), Z, [(0, 0), (0.04, 0), (0.04, 0.02), (0.03, 0.025), (0, 0.025)], "hazard", 14, lv=0)
    d.lathe((0.29, 0.0, 0.037), Z, [(0.022, 0), (0.035, 0.006), (0.036, 0.025), (0.02, 0.035), (0, 0.037)], "red", 14, lv=0)
    r.anchor("Bedienpult", (0.0, 1.05, 1.72), b)



def back(r, b):
    """Back of the sphere: manhole with a locking hand wheel, overflow pipe down to the plinth, name plate."""
    p = Pen(b)
    lat, az = 0.0, 180.0
    n = (Vector(on_sphere(lat, az, RAD)) - C).normalized()   # = -z
    c = Vector(on_sphere(lat, az, RAD)) - n * 0.08         # sunk into the shell: the wheel stays inside the footprint
    f = Pen(b, axis_frame(c, n))
    f.lathe((0, 0, -0.08), Z, [(0.3, 0), (0.3, 0.13), (0.26, 0.15), (0, 0.15)], "graphite", 28, lv=2)
    f.ring((0, 0, 0), Z, 0.26, 0.34, 0.05, 0.1, "safety", 28, lv=1)
    f.screws((0, 0, 0.1), Z, 0.3, 12, 0.016)
    f.lathe((0, 0, 0.07), Z, [(0, 0), (0.25, 0), (0.25, 0.04), (0.2, 0.065), (0, 0.07)], "safety_dark", 24, lv=1)
    for e in (-1, 1):                                     # hinge knuckles on one side, dogs on the other
        f.tube((-0.3, e * 0.12 - 0.04, 0.1), (-0.3, e * 0.12 + 0.04, 0.1), 0.025, "graphite_dark", 8, lv=0)
        f.box((0.27, e * 0.1, 0.12), (0.05, 0.04, 0.05), "graphite_dark", bevel=0, lv=0)
    f.tube((0, 0, 0.14), (0, 0, 0.2), 0.03, "graphite", 10, chamfer=0, lv=0)
    hub = c + n * 0.18
    lock = r.moving("Mannlochrad", tuple(hub), b, "Turn", Z, 270, "door",
                    "locking wheel of the manhole at the back turns when the tank is opened for maintenance (door signal)")
    wheel(Pen(lock), hub, tuple(n), 0.15, "hazard", 4)
    # name plate above the manhole
    t = Pen(b, axis_frame(Vector(on_sphere(22.0, 180.0, RAD)), (Vector(on_sphere(22.0, 180.0, RAD)) - C).normalized()))
    t.span((-0.32, 0.32), (-0.1, 0.1), (-0.01, 0.014), "petrol", 0.01, lv=1)
    t.span((-0.28, 0.0), (0.0, 0.05), (0.014, 0.02), "glow_cyan", 0, lv=0)
    t.span((-0.28, 0.12), (-0.06, -0.03), (0.014, 0.02), "hull", 0, lv=0)
    t.span((0.14, 0.28), (-0.06, 0.06), (0.014, 0.02), "hazard", 0, lv=0)
    # overflow: from the top of the band down the back-right to the drain on the plinth
    a = 205.0
    top_ = Vector(on_sphere(40.0, a, RAD + 0.12))
    pts = [Vector(on_sphere(40.0, a, RAD - 0.05)), top_]
    for lat_ in (20, 0, -20, -40):
        pts.append(Vector(on_sphere(lat_, a, RAD + 0.12 + (0.0 if lat_ > -30 else 0.1))))
    low = pts[-1]
    pts.append(Vector((low.x, 0.45, low.z - 0.1)))
    pts.append(Vector((low.x, 0.3, low.z - 0.1)))
    P.pipe(b, [tuple(v) for v in pts], 0.05, "aqua_dark", bend=0.12)
    p.box((low.x, 0.27, low.z - 0.1), (0.24, 0.06, 0.24), "graphite", bevel=0.01, lv=0)
    for lat_ in (20, -20):
        q2 = Vector(on_sphere(lat_, a, RAD + 0.12))
        s2 = Vector(on_sphere(lat_, a, RAD))
        p.tube(q2, s2, 0.02, "graphite", 6, chamfer=0, lv=0)
        p.ring(tuple(q2), Y, 0.05, 0.07, -0.03, 0.03, "safety", 10, lv=0)

def build(r):
    b = r.part("Rumpf")
    plinth(r, b)
    sphere(r, b)
    stirrer(r, b)
    legs(r, b)
    outlet(r, b)
    float_rail(r, b)
    top(r, b)
    ladder(r, b)
    back(r, b)
    board(r, b)
    console(r, b)
    colliders(r)


def colliders(r):
    r.collider("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9))
    r.collider("Kugel", tuple(C), (RAD * 1.75, RAD * 1.9, RAD * 1.75))
    r.collider("Beine", (C.x, 0.9, C.z), (3.3, 1.3, 3.3))
    r.collider("Pult", (0.0, 0.7, 1.55), (1.0, 1.0, 0.5))
    r.collider("Tafel", (-1.36, 1.18, 1.74), (1.08, 1.88, 0.2))
    r.collider("Pumpe", (0.85, 0.7, 0.85), (0.8, 0.9, 0.7))
    r.collider("Auslass", (1.5, 1.0, 0.98), (0.86, 0.5, 0.36))
    r.collider("Schiene", (ROD[0] - 0.08, 1.12, ROD[1]), (0.46, 1.76, 0.3))
    r.collider("Leiter", (-1.76, 1.12, C.z), (0.12, 1.76, 0.5))


def preview_rig(r, crank=70.0, effort=0.85, speed=1.0, fill=0.6):
    """Poses the parts PumpRig.cs drives on top of the current pose (fill 0..1)."""
    turns = {"Zeiger0": (Z, 120 - 240 * effort * 0.82), "Ventilrad0": (Z, 300.0 if effort > 0.02 else 0.0)}
    pose_extra(r, turns, {"Schwimmer": (0, fill * RIG["float"], 0)}, {"Fuellstand": max(0.02, fill)})
