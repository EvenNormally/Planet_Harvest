"""g01 workshop · roof: ribbed deck, portal frames over a glazed monitor with vent flaps, roof fans, stacks, radar, tracking dish."""
import math

from mathutils import Matrix, Vector

from gebaeude_kit import X, Y, Z, bone_frame, cut_rect
from g01_formen import DECK, FRAMES, H, HX, HZ, MONITOR, Form, across, moving, plan, polar

HINGE = (0.46, 5.355)                        # z (front), y of the flap hinges
EAVE = (1.20, 4.915)                         # lower end of the slope
MID_Z = -1.0                                 # ridge of the monitor
FLAP_BAYS = ((-5.84, -4.67), (-4.43, -2.32), (-2.08, 0.03))


def slope(part, side):
    """u = x, v = down the slope from the hinge line, w = outward; side +1 front, -1 back."""
    z = MID_Z + side * (HINGE[0] - MID_Z)
    dz, dy = EAVE[0] - HINGE[0], EAVE[1] - HINGE[1]
    n = math.hypot(dz, dy)
    return Form(part, bone_frame((0, HINGE[1], z), X, (0, dy / n, side * dz / n), (0, dz / n, -side * dy / n))), n


def roof(r):
    p = r.part("Dach")
    top, b = plan(p), Form(p)
    x0, x1, z0, z1 = MONITOR
    top.sheet((-6.90, 6.90), (-5.92, 5.92), (H, 4.70), [MONITOR], "graphite_dark", lv=2)
    # deck of trapezoid sheet; the ribs run to the eaves
    for u, v in (((-6.80, 6.80), (1.24, 5.83)), ((-6.80, 6.80), (-5.83, -3.24)), ((1.24, 6.80), (-3.23, 1.23)), ((-6.80, -6.04), (-3.23, 1.23))):
        if r.lod == 0:
            top.corrugated(u, v, 4.66, 4.775, DECK, "roofing", 0.42)
        else:
            top.span(u, v, (4.66, 4.80), "roofing", lv=2)
    # eaves: gutter frame with an orange line
    top.frame((-6.95, 6.95), (-5.97, 5.97), (4.46, 4.93), 0.16, "graphite", 0.0, 0.0, 2)
    top.frame((-6.962, 6.962), (-5.982, 5.982), (4.80, 4.88), 0.185, "safety", lv=2)
    # curb and glazed monitor
    top.frame((x0 - 0.12, x1 + 0.12), (z0 - 0.12, z1 + 0.12), (4.49, 4.93), 0.125, "graphite", lv=1)
    for x in (x0 - 0.06, x1 + 0.06):
        across(p, x).plate([(-3.17, 4.88), (-2.44, 5.375), (0.44, 5.375), (1.17, 4.88)], -0.025, 0.025, "hull_shade", lv=2)
        if x > 0:
            across(p, x).vent((-2.0, 0.0), (4.96, 5.26), (-0.02, 0.05), 5)
    top.span((x0 - 0.10, x1 + 0.10), (-2.46, 0.46), (5.335, 5.392), "hull_shade", lv=2)
    for a, c in ((-5.75, -4.80), (-4.30, -2.45), (-1.95, -0.10), (0.38, 1.05)):
        top.frame((a, c), (-2.20, 0.20), (5.36, 5.418), 0.06, "graphite", lv=1)
        top.span((a + 0.05, c - 0.05), (-2.15, 0.15), (5.37, 5.404), "glass", lv=1)
        if c - a > 1:
            for k in (1, 2):
                z = -2.15 + 2.30 * k / 3
                top.span((a + 0.04, c - 0.04), (z - 0.018, z + 0.018), (5.375, 5.413), "graphite")
    # portal frames carry on over the roof
    poly = [(6.03, 4.44), (6.03, 4.95), (5.86, 5.03), (1.30, 5.03), (0.52, 5.455), (-2.52, 5.455), (-3.30, 5.03), (-5.86, 5.03), (-6.03, 4.95), (-6.03, 4.44),
            (-5.785, 4.44), (-5.785, 4.60), (-3.16, 4.60), (-2.40, 5.285), (0.40, 5.285), (1.16, 4.60), (5.785, 4.60), (5.785, 4.44)]
    for x in FRAMES:
        across(p, x).plate(poly, -0.075, 0.075, "hull_dark", 0.012 if r.lod == 0 else 0.0, lv=2)
        if r.lod == 0:
            for s, z in ((1, 5.0), (1, 2.2), (-1, -5.0), (-1, -4.0)):
                across(p, x).span((z - 0.12, z + 0.12), (4.90, 5.042), (-0.088, 0.088), "safety")
                b.screw((x, 5.042, z), Y, 0.024)
    across(p, 4.6).plate([(-6.03, 4.44), (-6.03, 4.95), (-5.86, 5.03), (-2.6, 5.03), (-2.4, 4.90), (-2.4, 4.60), (-5.785, 4.60), (-5.785, 4.44)], -0.075, 0.075, "hull_dark", lv=1)
    for side in (1, -1):
        f, n = slope(p, side)
        f.span((x0 - 0.02, x1 + 0.02), (-0.03, 0.035), (-0.05, 0.028), "graphite", lv=1)
        f.span((x0 - 0.02, x1 + 0.02), (n - 0.05, n + 0.02), (-0.05, 0.020), "graphite", lv=1)
        # fixed light in the short bay, posts beside the flaps
        f.span((0.225, 1.12), (0.02, n - 0.03), (-0.03, 0.0), "glass", lv=1)
        for u in (0.52, 0.82):
            f.span((u - 0.015, u + 0.015), (0.01, n - 0.02), (-0.04, 0.014), "graphite")
        if r.lod < 2:
            for u in (-5.93, -4.55, -2.2, 0.15):
                f.span((u - 0.105, u + 0.105) if u > -5.9 else (u, u + 0.075), (0.0, n), (-0.045, -0.006), "graphite_dark", lv=1)
        else:
            f.span((x0, x1), (0.0, n), (-0.04, 0.0), "glass", lv=2)
    ceiling(r, p)
    outfit(r, p)
    return p


def flaps(r, p):
    """Vent flaps of the monitor: they open while the workshop builds and let the fumes out."""
    for i, bay in enumerate(FLAP_BAYS):
        for k, side in enumerate((1, -1)):
            z = MID_Z + side * (HINGE[0] - MID_Z)
            part = moving(r, f"Dachklappe{i * 2 + k}", ((bay[0] + bay[1]) / 2, HINGE[1] + 0.02, z), p, "Turn", X, -20 * side, "working",
                          "glazed vent flap of the roof monitor lifts while an order is built", 1.2)
            if r.lod == 0:
                r.motion[part.name]["delay"] = 0.35
            f, n = slope(part, side)
            u = (bay[0] + 0.012, bay[1] - 0.012)
            f.frame(u, (0.048, n + 0.015), (0.030, 0.075), 0.07, "hull_shade", lv=1)
            f.span((u[0] + 0.05, u[1] - 0.05), (0.10, n - 0.04), (0.040, 0.058), "glass", lv=1)
            m = 4 if bay[1] - bay[0] > 1.5 else 2
            for j in range(1, m):
                c = u[0] + (u[1] - u[0]) * j / m
                f.span((c - 0.016, c + 0.016), (0.085, n - 0.028), (0.034, 0.068), "graphite")
            f.span((u[0] + 0.02, u[1] - 0.02), (n - 0.035, n - 0.005), (0.05, 0.088), "safety", lv=1)


def ceiling(r, p):
    """What hangs under the roof: beams on the frame lines, lamps, air duct, cable tray."""
    if r.lod > 1:
        return
    b, top = Form(p), plan(p)
    for x in FRAMES:
        for za, zb in ((1.13, 5.72), (-5.72, -3.13)) if x < 1 else ((-5.72, 5.72),):
            b.girder((x, 4.44, za), (x, 4.44, zb), Y, 0.15, 0.20, "graphite", 0.022, 0.03, lv=1)
    b.girder((4.6, 4.44, -5.72), (4.6, 4.44, 5.72), Y, 0.15, 0.20, "graphite", 0.022, 0.03, lv=1)
    lights = [(-3.4, 3.35, 1.6), (-1.05, 3.35, 1.6), (1.35, 3.35, 1.6), (3.55, 3.35, 1.4), (5.65, 3.35, 1.4), (3.55, -1.6, 1.4), (5.65, -1.6, 1.4), (3.55, 1.1, 1.4),
              (5.65, 1.1, 1.4), (-3.4, -4.95, 1.6), (-1.05, -4.95, 1.6), (1.35, -4.95, 1.6), (3.55, -4.5, 1.4), (-5.6, 3.35, 1.3)]
    for x, z, w in lights:
        b.box((x, 4.42, z), (w, 0.13, 0.24), "hull_dark", lv=1)
        b.box((x, 4.352, z), (w - 0.10, 0.03, 0.15), "glow_warm", lv=1)
        for s in (-1, 1):
            b.box((x + s * (w / 2 - 0.05), 4.41, z), (0.05, 0.16, 0.27), "safety")
    # air duct above the footpath with outlets
    b.tube((-6.35, 4.02, 5.12), (6.35, 4.02, 5.12), 0.20, "hull_dark", 14, lv=1)
    for k in range(6):
        x = -5.5 + k * 2.15
        b.ring((x, 4.02, 5.12), X, 0.17, 0.222, -0.03, 0.03, "graphite", 14)
        b.span((x - 0.012, x + 0.012), (4.0, 4.51), (5.30, 5.325), "graphite", lv=1)
        b.box((x + 0.75, 3.99, 4.94), (0.62, 0.18, 0.09), "graphite")
        b.box((x + 0.75, 3.99, 4.90), (0.52, 0.10, 0.03), "graphite_dark")
    # cable tray along the back wall with hangers
    b.span((-6.40, 6.40), (4.02, 4.045), (-5.60, -5.24), "graphite", lv=1)
    for z in (-5.60, -5.24):
        b.span((-6.41, 6.41), (4.01, 4.10), (z - 0.012, z + 0.012), "graphite")
    for z, c, q in ((-5.52, "hose", 0.03), (-5.44, "safety_dark", 0.022), (-5.37, "petrol_dark", 0.026), (-5.30, "hose", 0.02)):
        b.tube((-6.36, 4.04 + q * 0.7, z), (6.36, 4.04 + q * 0.7, z), q, c, 6)
    for k in range(7):
        x = -6.0 + k * 2.0
        b.span((x - 0.015, x + 0.015), (4.0, 4.51), (-5.245, -5.205), "graphite", lv=1)


def outfit(r, p):
    b, top = Form(p), plan(p)
    # ---- fan stacks
    for i, x in enumerate((3.45, 5.75)):
        z = -4.25
        b.box((x, 4.86, z), (1.62, 0.20, 1.62), "graphite", bevel=0.03, lv=2)
        b.ring((x, 0, z), Y, 0.665, 0.74, 4.90, 5.22, "hull_shade", 28, 0.012, lv=2)
        b.ring((x, 0, z), Y, 0.655, 0.765, 5.12, 5.18, "safety", 28, lv=2)
        for k in range(2):
            b.sub(Matrix.Translation((x, 5.205, z)) @ Matrix.Rotation(math.radians(45 + 90 * k), 4, 'Y')).box((0, 0, 0), (1.36, 0.022, 0.03), "iron")
        for q in (0.25, 0.45):
            b.ring((x, 0, z), Y, q, q + 0.02, 5.186, 5.208, "iron", 20)
        part = moving(r, f"Luefter{i}", (x, 5.06, z), p, "Spin", Y, (360, 300)[i], "power", "roof fan keeps the hall aired while there is power", 1)
        Form(part).fan((x, 5.06, z), Y, 0.61, 6, "graphite", "safety", 0.09, lv=1)
        if r.lod == 2:
            Form(part).lathe((x, 5.06, z), Y, [(0, -0.02), (0.68, -0.02), (0.68, 0.03), (0, 0.03)], "graphite_dark", 12, lv=2)
    # ---- stacks with rain flaps
    for i, x in enumerate((-3.45, -1.0)):
        z = 3.55
        b.lathe((x, 0, z), Y, [(0, 4.74), (0.30, 4.74), (0.30, 4.90), (0.20, 5.0), (0.20, 5.22), (0.225, 5.22), (0.225, 5.27), (0.165, 5.27), (0.165, 5.02), (0, 5.02)], "hull_dark", 20, lv=1 if r.lod < 2 else 2)
        b.ring((x, 0, z), Y, 0.19, 0.212, 5.05, 5.11, "safety", 20)
        b.span((x + 0.20, x + 0.30), (5.20, 5.262), (z - 0.07, z + 0.07), "graphite")
        lid = moving(r, f"Abgasklappe{i}", (x + 0.265, 5.290, z), p, "Turn", Z, -12, "working", "rain flap of the exhaust stack lifts with the fumes", 5)
        f = Form(lid)
        f.lathe((x, 0, z), Y, [(0, 5.280), (0.222, 5.280), (0.222, 5.300), (0.10, 5.335), (0, 5.335)], "safety", 18, lv=1)
        f.span((x + 0.15, x + 0.30), (5.287, 5.310), (z - 0.045, z + 0.045), "iron")
        f.tube((x + 0.265, 5.290, z - 0.075), (x + 0.265, 5.290, z + 0.075), 0.018, "chrome", 8)
    # ---- radar bar
    x, z = 5.75, -1.15
    b.box((x, 4.86, z), (0.95, 0.20, 0.95), "graphite", bevel=0.03, lv=2)
    b.lathe((x, 0, z), Y, [(0, 4.90), (0.26, 4.90), (0.20, 5.02), (0.20, 5.07), (0, 5.07)], "hull_dark", 16, lv=2)
    part = moving(r, "Radar", (x, 5.08, z), p, "Spin", Y, 60, "always", "radar bar sweeps the sky for returning drones and vehicles", 1)
    q = Form(part)
    q.lathe((x, 0, z), Y, [(0, 5.080), (0.17, 5.080), (0.17, 5.13), (0.10, 5.17), (0, 5.17)], "graphite", 14, lv=2)
    q.plate([(x - 0.72, 5.17), (x + 0.72, 5.17), (x + 0.78, 5.24), (x + 0.70, 5.40), (x - 0.70, 5.40), (x - 0.78, 5.24)], z - 0.06, z + 0.02, "hull_shade", 0.01, lv=2)
    q.span((x - 0.62, x + 0.62), (5.23, 5.35), (z + 0.01, z + 0.045), "graphite_dark", lv=1)
    for k in range(9):
        c = x - 0.56 + k * 0.14
        q.span((c - 0.02, c + 0.02), (5.25, 5.33), (z + 0.03, z + 0.062), "safety" if k in (0, 8) else "hull")
    q.span((x - 0.30, x + 0.30), (5.20, 5.32), (z - 0.17, z - 0.05), "graphite", lv=1)
    # ---- tracking dish
    x, z = 3.6, -0.55
    b.box((x, 4.85, z), (0.75, 0.18, 0.75), "graphite", bevel=0.03, lv=1)
    b.lathe((x, 0, z), Y, [(0, 4.90), (0.20, 4.90), (0.16, 4.955), (0, 4.955)], "hull_dark", 14, lv=1)
    yoke = moving(r, "Antenne", (x, 4.965, z), p, "Turn", Y, 70, "swing", "tracking dish follows the cannon and the fleet", 0.7)
    q = Form(yoke)
    q.lathe((x, 0, z), Y, [(0, 4.964), (0.22, 4.964), (0.22, 5.0), (0, 5.0)], "safety", 16, lv=1)
    for s in (-1, 1):
        across(yoke, x + s * 0.50).plate([(z - 0.09, 5.0), (z + 0.09, 5.0), (z + 0.05, 5.21), (z - 0.05, 5.21)], -0.02, 0.02, "graphite", lv=1)
        q.span(tuple(sorted((x + s * 0.10, x + s * 0.51))), (4.972, 5.012), (z - 0.075, z + 0.075), "graphite", lv=1)
    dish = moving(r, "Antennenschuessel", (x, 5.16, z), yoke, "Turn", X, 14, "swing", "the dish nods while it tracks", 0.9)
    q = Form(dish)
    q.tube((x - 0.47, 5.16, z), (x + 0.47, 5.16, z), 0.022, "chrome", 8, lv=0)
    d = Form(dish, Matrix.Translation((x, 5.16, z)) @ Matrix.Rotation(math.radians(-72), 4, 'X'))
    d.lathe((0, 0, 0), Z, [(0, -0.05), (0.12, -0.045), (0.28, 0.0), (0.40, 0.075), (0.42, 0.105), (0.40, 0.108), (0.27, 0.045), (0.12, 0.005), (0, 0.0)], "hull", 24, lv=2)
    d.lathe((0, 0, 0), Z, [(0, -0.01), (0.025, -0.01), (0.018, 0.20), (0, 0.20)], "graphite", 8)
    d.lathe((0, 0, 0), Z, [(0, 0.18), (0.045, 0.19), (0.045, 0.235), (0, 0.245)], "safety", 8)
    # ---- air conditioner, cable trunk, hatch, walkway
    b.box((3.55, 5.04, 3.05), (1.65, 0.50, 1.05), "hull_shade", bevel=0.035, lv=2)
    b.box((3.55, 4.83, 3.05), (1.78, 0.14, 1.16), "graphite", lv=1)
    b.box((3.55, 5.06, 3.05), (1.67, 0.07, 1.07), "safety", lv=2)
    for s in (-1, 1):
        cx = 3.55 + s * 0.42
        b.ring((cx, 0, 3.05), Y, 0.30, 0.345, 5.27, 5.312, "graphite", 20, lv=1)
        b.lathe((cx, 0, 3.05), Y, [(0, 5.27), (0.31, 5.27), (0.31, 5.296), (0, 5.296)], "graphite_dark", 20)
        for k in range(4):
            b.sub(Matrix.Translation((cx, 5.300 + 0.004 * k, 3.05)) @ Matrix.Rotation(math.radians(45 * k), 4, 'Y')).box((0, 0, 0), (0.62, 0.010, 0.02), "iron")
    Form(p, bone_frame((3.55, 0, 3.56), X, Y, Z)).vent((-0.72, 0.72), (4.905, 5.005), (0.0, 0.05), 1)
    b.line([(4.35, 5.0, 3.3), (4.75, 5.0, 3.3), (4.75, 4.90, 3.3), (4.75, 4.90, 0.2), (6.4, 4.90, 0.2)], 0.05, "hull_dark", 0.12, 8, 0)
    for z in (2.4, 1.1):
        b.box((4.75, 4.86, z), (0.18, 0.13, 0.09), "graphite")
    top.frame((1.55, 2.25), (-5.2, -4.4), (4.74, 4.95), 0.07, "graphite", lv=1)                       # hatch over the service ladder
    top.span((1.60, 2.20), (-5.15, -4.45), (4.76, 4.98), "hull_shade", lv=1)
    b.line([(1.75, 4.96, -4.6), (1.75, 5.05, -4.6), (2.05, 5.05, -4.6), (2.05, 4.96, -4.6)], 0.014, "safety", 0.03, 6)
    for a, c in ((-6.5, -4.7), (-4.4, -2.35), (-2.05, 0.0), (0.3, 2.35)):                              # grating to the stacks
        top.frame((a, c), (4.45, 5.05), (4.80, 4.885), 0.035, "graphite", lv=1)
        n = round((c - a) / 0.16)
        for k in range(1, n):
            u = a + (c - a) * k / n
            top.span((u - 0.012, u + 0.012), (4.47, 5.03), (4.80, 4.873), "iron")
    # ---- status lamp
    x, y, z = 6.3, 5.12, 5.3
    b.lathe((x, 0, z), Y, [(0, 4.74), (0.17, 4.74), (0.17, 4.87), (0.10, 4.93), (0.10, 5.0), (0, 5.0)], "graphite", 14, lv=1)
    for a, top_y in ((45, 5.335), (135, 5.312)):                # two hoops of the guard cross one above the other
        c, s = 0.128 * math.cos(math.radians(a)), 0.128 * math.sin(math.radians(a))
        b.line([(x + c * 0.7, 4.95, z + s * 0.7), (x + c, 5.03, z + s), (x + c, top_y, z + s), (x - c, top_y, z - s), (x - c, 5.03, z - s), (x - c * 0.7, 4.95, z - s * 0.7)],
               0.009, "iron", 0.05, 5)
    lamp = r.part("Statuslampe", (x, y, z))
    Form(lamp).lathe((x, y, z), Y, [(0, -0.14), (0.085, -0.14), (0.092, 0.05), (0.06, 0.13), (0, 0.15)], "lamp", 14, lv=2)
