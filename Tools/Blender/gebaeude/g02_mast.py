"""g02 survey station · instrument deck and telescopic mast: scan boom, two mast stages, slewing head with the tracking dish."""
import math

from mathutils import Matrix, Vector

from gebaeude_kit import X, Y, Z, bone_frame, cut_rect, gear_outline
from g02_formen import Form, across, front, moving, plan, railing, status_lamp
from g02_gestell import AX, CY, FX, FZ0, FZ1, bolts

BOOM_Y = 3.45                               # scan boom
STEP = 0.2                                  # stroke of each mast stage when the station starts
HEAD_Y, AXLE_Y = 4.10, 4.60                 # slewing ring and elevation axle of the dish (rest pose, mast drawn in)
TILT, DISH = 35.0, 0.60                     # elevation of the dish at rest, its radius
RADAR, SAT, WIND, LOOP = (-1.0, -0.5), (1.0, -0.5), (0.62, -1.29), (-0.42, -1.32)
LAMP = (1.12, 2.72, 0.52)
CAMERA = (0.90, 2.12, 0.86)


def deck(r):
    p = r.part("Dach")
    f, b = plan(p), Form(p)
    f.plate(cut_rect(-FX, FX, FZ0, FZ1, 0.07), 2.222, 2.282, "graphite", 0.012, lv=2)
    xs, zs = (-1.325, -0.665, 0.0, 0.665, 1.325), (-1.525, -0.77, -0.02, 0.725)
    for i, (x0, x1) in enumerate(zip(xs, xs[1:])):
        for k, (z0, z1) in enumerate(zip(zs, zs[1:])):
            corner = "abcd"["abcd".index({(0, 0): "a", (3, 0): "b", (3, 2): "c", (0, 2): "d"}.get((i, k), "a"))] if (i, k) in ((0, 0), (3, 0), (3, 2), (0, 2)) else ""
            f.plate(cut_rect(x0 + 0.008, x1 - 0.008, z0 + 0.008, z1 - 0.008, 0.055 if corner else 0.0, corner), 2.27, CY, "floor" if (i + k) % 2 else "floor_dark", lv=1)
    # edge: orange cap at the front with the running light below it
    e = front(p, FZ1)
    e.span((-1.2, 1.2), (2.236, 2.27), (-0.03, 0.016), "safety", lv=2)
    e.glow((-0.62, 0.62), (2.15, 2.17), (-0.03, 0.002))
    railing(b, [(0.82, CY, 0.685), (-1.28, CY, 0.685), (-1.28, CY, -1.485), (-1.10, CY, -1.485)], 0.70,
            posts=[(0.82, CY, 0.685), (0.12, CY, 0.685), (-0.58, CY, 0.685), (-1.28, CY, 0.645), (-1.28, CY, -0.42), (-1.28, CY, -1.445)])
    railing(b, [(-0.62, CY, -1.485), (1.28, CY, -1.485), (1.28, CY, 0.12)], 0.70,
            posts=[(-0.62, CY, -1.485), (0.02, CY, -1.485), (0.66, CY, -1.485), (1.28, CY, -1.445), (1.28, CY, -0.70), (1.28, CY, 0.12)])
    for u, w in (((-1.27, 0.81), (0.698, 0.711)), ((-0.61, 1.27), (-1.511, -1.498))):        # toe boards
        b.span(u, (2.29, 2.372), w, "hull_dark", lv=0)
    for u in ((-1.311, -1.297), (1.297, 1.311)):
        b.span(u, (2.29, 2.372), (-1.47, 0.67 if u[0] < 0 else 0.11), "hull_dark", lv=0)
    # flood lights on the front rail
    for x in (-0.95, 0.45):
        b.span((x - 0.02, x + 0.02), (2.93, 2.99), (0.66, 0.80), "graphite")
        b.spot((x, 2.90, 0.755), (0, -0.55, 0.835), 0.05, depth=0.09)
    # instruments on the deck
    x, z = RADAR
    b.lathe((x, 2.29, z), Y, [(0.13, 0), (0.13, 0.03), (0.055, 0.06), (0.055, 0.30), (0.085, 0.32), (0.085, 0.36)], "hull_dark", 14, lv=1)
    m = moving(r, "Radar", (x, 2.66, z), p, "Spin", Y, 60, "always", "search radar bar")
    q = Form(m)
    q.lathe((x, 2.645, z), Y, [(0.06, 0), (0.07, 0.03), (0.07, 0.06)], "graphite", 12)
    q.box((x, 2.755, z), (0.50, 0.115, 0.085), "hull", bevel=0.012, lv=1)
    q.box((x, 2.755, z + 0.043), (0.43, 0.06, 0.012), "graphite_dark")
    for s in (-1, 1):
        q.box((x + s * 0.235, 2.755, z), (0.036, 0.123, 0.093), "safety")
    x, z = SAT
    b.lathe((x, 2.29, z), Y, [(0.11, 0), (0.11, 0.03), (0.045, 0.05), (0.045, 0.30), (0.07, 0.32), (0.07, 0.35)], "hull_dark", 12, lv=1)
    m = moving(r, "Satschuessel", (x, 2.65, z), p, "Turn", Y, 50, "reach", "data link dish follows the relay to and fro", ease=2)
    a = math.radians(40)
    s = Form(m, bone_frame((x, 2.74, z), (0, 0, -1), (-math.sin(a), math.cos(a), 0), (math.cos(a), math.sin(a), 0)))
    Form(m).lathe((x, 2.635, z), Y, [(0.05, 0), (0.055, 0.05), (0.03, 0.11)], "graphite", 10)
    s.lathe((0, 0, 0.0), Z, [(0.05, -0.03), (0.06, 0.02), (0.13, 0.045), (0.205, 0.095), (0.205, 0.107), (0.13, 0.062), (0, 0.04)], "hull", 18, lv=1)
    s.tube((0, 0, 0.03), (0, 0, 0.17), 0.009, "iron", 6)
    s.lathe((0, 0, 0.16), Z, [(0.014, 0), (0.024, 0.015), (0.012, 0.04)], "glow_amber", 8)
    x, z = WIND
    b.lathe((x, 2.29, z), Y, [(0.08, 0), (0.08, 0.025), (0.022, 0.05), (0.022, 0.69)], "iron", 10, lv=0)
    m = moving(r, "Windmesser", (x, 3.0, z), p, "Spin", Y, 240, "always", "cup anemometer")
    q = Form(m)
    q.lathe((x, 2.985, z), Y, [(0.03, 0), (0.03, 0.05), (0.012, 0.07)], "graphite", 8)
    for k in range(3):
        a = math.radians(120 * k)
        c, s = math.cos(a), math.sin(a)
        q.tube((x + 0.01 * c, 3.015, z + 0.01 * s), (x + 0.105 * c, 3.015, z + 0.105 * s), 0.006, "iron", 5)
        q.lathe((x + 0.115 * c, 3.015, z + 0.115 * s), (-s, 0, c), [(0.032, -0.022), (0.03, 0.0), (0.016, 0.022)], "safety", 8)
    m = moving(r, "Windfahne", (x, 2.80, z), p, "Sway", Y, 35, "always", "wind vane swings with the gusts", rate=0.07)
    q = Form(m)
    q.lathe((x, 2.78, z), Y, [(0.034, 0), (0.034, 0.04)], "graphite", 8)
    q.tube((x, 2.80, z + 0.13), (x, 2.80, z - 0.13), 0.008, "iron", 6)
    q.lathe((x, 2.80, z + 0.12), Z, [(0.018, 0), (0, 0.05)], "safety", 6)
    across(m, x).plate([(z - 0.16, 2.75), (z - 0.06, 2.785), (z - 0.06, 2.815), (z - 0.16, 2.87)], -0.004, 0.004, "safety")
    x, z = LOOP
    b.lathe((x, 2.29, z), Y, [(0.10, 0), (0.10, 0.03), (0.035, 0.05), (0.035, 0.22), (0.055, 0.24), (0.055, 0.28)], "hull_dark", 12, lv=1)
    m = moving(r, "Peilantenne", (x, 2.58, z), p, "Spin", Y, 45, "work", "direction finder loop searches for the ore bearing")
    q = Form(m)
    q.lathe((x, 2.565, z), Y, [(0.045, 0), (0.05, 0.03), (0.025, 0.05)], "graphite", 10)
    q.torus((x, 2.80, z), X, 0.185, 0.016, "safety", 20, 6, lv=1)
    q.tube((x, 2.60, z), (x, 2.985, z), 0.009, "iron", 6)
    q.box((x, 2.80, z), (0.06, 0.09, 0.05), "graphite")
    status_lamp(r, p, LAMP, 2.28)
    # camera below the front edge looks at the place in front of the console
    x, y, z = CAMERA
    b.span((x - 0.05, x + 0.05), (2.185, 2.221), (0.68, z + 0.03), "graphite")
    m = moving(r, "Kamera", (x, 2.15, z), p, "Turn", Y, 35, "reach", "camera pans over the place in front of the console", ease=2)
    q = Form(m)
    q.lathe((x, 2.10, z), Y, [(0.03, 0), (0.03, 0.09)], "iron", 8)
    c = q.sub(Matrix.Translation((x, 2.10, z)) @ Matrix.Rotation(math.radians(18), 4, 'X'))
    c.box((0, 0, 0.0), (0.085, 0.075, 0.16), "hull", bevel=0.0)
    c.box((0, 0.043, 0.012), (0.095, 0.014, 0.19), "safety")
    c.lathe((0, 0, 0.075), Z, [(0.03, 0), (0.034, 0.03)], "graphite_dark", 10)
    c.lathe((0, 0, 0.095), Z, [(0.022, 0), (0.016, 0.016)], "glow_cyan", 8)
    return p


# ------------------------------------------------------------------ mast
def mast(r, p):
    ax, az = AX
    f, b = plan(p), Form(p)
    f.plate(cut_rect(ax - 0.25, ax + 0.25, az - 0.25, az + 0.25, 0.05), 2.292, 2.335, "iron", 0.01, lv=1)
    bolts(b, [(ax + sx * 0.215, 2.335, az + sz * 0.13) for sx in (-1, 1) for sz in (-1, 1)], Y, 0.02)
    # lattice foot around the sleeve
    leg = 0.185
    for sx in (-1, 1):
        for sz in (-1, 1):
            f.plate(cut_rect(ax + sx * leg - 0.025, ax + sx * leg + 0.025, az + sz * leg - 0.025, az + sz * leg + 0.025), 2.30, 3.13, "graphite", lv=1)
    for s in range(4):
        g = Form(p, Matrix.Translation((ax, 0, az)) @ Matrix.Rotation(math.radians(90 * s), 4, 'Y') @ bone_frame((0, 0, leg), X, Y, Z))
        for k in range(3):
            y0, y1 = 2.36 + k * 0.25, 2.61 + k * 0.25
            w = 0.008 if k % 2 else -0.008
            a, c = ((-leg, y0, w), (leg, y1, w)) if (k + s) % 2 else ((leg, y0, w), (-leg, y1, w))
            g.strut(a, c, 0.012, 0.028, "hull_dark", Y)
            g.span((-leg, leg), (y1 - 0.013, y1 + 0.013), (-0.017, 0.017), "hull_dark")
    f.plate(cut_rect(ax - 0.24, ax + 0.24, az - 0.24, az + 0.24, 0.07), 3.10, 3.17, "safety", 0.012, lv=2)
    b.lathe((ax, 2.33, az), Y, [(0.15, 0), (0.15, 0.05), (0.125, 0.07), (0.125, 1.25), (0.15, 1.262), (0.15, 1.30), (0.135, 1.31)], "hull_dark", 20, lv=2)
    b.ring((ax, 3.20, az), Y, 0.115, 0.165, 0.0, 0.05, "graphite", 20)
    b.ring((ax, 3.605, az), Y, 0.14, 0.166, 0.0, 0.028, "safety", 20)
    # raked legs from the deck corners up to the collar
    for sx in (-1, 1):
        for dz, fz in ((-0.17, -1.16), (0.17, 0.20)):
            foot, top = Vector((sx * 1.10, 2.335, fz)), Vector((ax + sx * 0.20, 3.135, az + dz))
            b.tube(tuple(foot), tuple(top), 0.036, "hull", 10, lv=2)
            d = (top - foot).normalized()
            b.lathe(tuple(foot + d * 0.16), tuple(d), [(0.047, 0), (0.05, 0.02), (0.05, 0.10), (0.047, 0.12)], "safety", 10)
            b.lathe(tuple(top - d * 0.24), tuple(d), [(0.043, 0), (0.046, 0.01), (0.046, 0.05), (0.043, 0.06)], "iron", 10)
            f.plate(cut_rect(foot.x - 0.09, foot.x + 0.09, foot.z - 0.09, foot.z + 0.09, 0.03), 2.291, 2.325, "graphite", lv=1)
            ball(b, tuple(foot), 0.052)
            bolts(b, [(foot.x + a * 0.066, 2.325, foot.z + c * 0.066) for a in (-1, 1) for c in (-1, 1)], Y, 0.012)
    b.line([(ax - 0.16, 2.29, az + 0.33), (ax - 0.05, 2.36, az + 0.20), (ax - 0.05, 3.09, az + 0.145)], 0.013, "hose", 0.05, 5)
    b.line([(ax + 0.10, 2.29, az + 0.33), (ax + 0.02, 2.36, az + 0.20), (ax + 0.02, 3.09, az + 0.145)], 0.013, "safety", 0.05, 5)
    boom(r, p)
    s0 = moving(r, "Mastrohr0", (ax, 3.64, az), p, "Slide", Y, STEP, "power", "lower mast stage runs out when the station starts, in when it is switched off", ease=1.2)
    q = Form(s0)
    q.tube((ax, 3.20, az), (ax, 3.95, az), 0.095, "chrome", 16, lv=2)
    for k in range(4):
        q.ring((ax, 3.68 + k * 0.05, az), Y, 0.088, 0.099, 0.0, 0.014, "safety" if k % 2 else "graphite", 16)
    q.lathe((ax, 3.915, az), Y, [(0.105, 0), (0.122, 0.012), (0.122, 0.075), (0.105, 0.09)], "graphite", 16, lv=1)
    s1 = moving(r, "Mastrohr1", (ax, 3.99, az), s0, "Slide", Y, STEP, "power", "upper mast stage", ease=1.2)
    q = Form(s1)
    q.tube((ax, 3.60, az), (ax, 4.115, az), 0.068, "chrome", 14, lv=2)
    head(r, s1)


def ball(pen, c, rad):
    pen.lathe(c, Y, [(0, -rad), (rad * 0.75, -rad * 0.66), (rad, 0), (rad * 0.75, rad * 0.66), (0, rad)], "iron", 10)


def boom(r, p):
    """Scan boom: two pods on a turning beam look down on the ground around the station."""
    ax, az = AX
    m = moving(r, "Abtastbalken", (ax, BOOM_Y, az), p, "Spin", Y, 24, "work", "scan boom sweeps two sounding pods over the ground around the station")
    q = Form(m, Matrix.Translation((ax, BOOM_Y, az)))
    q.hoop((0, 0, 0), Y, [(0.136, -0.07), (0.20, -0.07), (0.232, -0.04), (0.232, 0.04), (0.20, 0.07), (0.136, 0.07)], "graphite", 24, lv=2)
    q.ring((0, 0, 0), Y, 0.22, 0.243, -0.015, 0.015, "safety", 24)
    for s in (-1, 1):
        g = q.sub(Matrix.Rotation(0 if s > 0 else math.pi, 4, 'Y'))

        def cut(x, h, w):
            c = min(h, w) * 0.3
            return [(x, y, z) for z, y in ((-w + c, -h), (w - c, -h), (w, -h + c), (w, h - c), (w - c, h), (-w + c, h), (-w, h - c), (-w, -h + c))]
        g.loft([cut(0.19, 0.055, 0.085), cut(0.62, 0.05, 0.07), cut(1.36, 0.032, 0.045)], "safety" if s > 0 else "hull_dark", lv=2)
        g.span((0.36, 0.44), (-0.066, 0.066), (-0.088, 0.088), "graphite")
        g.span((1.00, 1.05), (-0.052, 0.052), (-0.068, 0.068), "graphite")
        g.line([(0.21, -0.03, 0.0), (0.40, -0.085, 0.0), (1.02, -0.07, 0.0), (1.33, -0.10, 0.0)], 0.011, "hose", 0.08, 5)
        # pod with its light window
        g.box((1.44, -0.055, 0), (0.18, 0.23, 0.24), "hull", bevel=0.02, lv=2)
        g.box((1.44, -0.055, 0), (0.194, 0.05, 0.254), "graphite", lv=0)
        g.box((1.44, 0.062, 0), (0.12, 0.03, 0.18), "graphite", lv=0)
        g.box((1.44, -0.172, 0), (0.13, 0.024, 0.19), "graphite_dark", lv=1)
        g.box((1.44, -0.182, 0), (0.085, 0.022, 0.15), "glow_cyan", lv=1)
        for z in (-0.07, 0.07):
            g.lathe((1.525, 0.01, z), X, [(0.03, 0), (0.03, 0.022), (0.02, 0.03)], "graphite_dark" if s > 0 else "glow_amber", 8)
        g.screws((1.44, 0.075, 0), Y, 0.04, 4, 0.011)
        # stay over a king post
        g.span((0.195, 0.222), (0.03, 0.15), (-0.014, 0.014), "graphite")
        g.line([(0.208, 0.140, 0.0), (1.355, 0.045, 0.0)], 0.007, "iron", 0, 5)
        g.span((0.80, 0.812), (0.03, 0.098), (-0.008, 0.008), "graphite")
    return m


def head(r, parent):
    """Slewing head: dish on its elevation axle, laser drum, electronics with the whip aerials."""
    ax, az = AX
    m = moving(r, "Mastkranz", (ax, HEAD_Y, az), parent, "Spin", Y, 12, "power", "mast head with the dish slews round while the station has power")
    q, f = Form(m), plan(m)
    q.lathe((ax, HEAD_Y, az), Y, [(0.12, 0), (0.17, 0.012), (0.17, 0.09), (0.15, 0.10)], "graphite", 20, lv=2)
    g = f.sub(Matrix.Translation((ax, az, 0)))
    if r.lod == 0:
        g.plate(gear_outline(0.178, 0.198, 22), HEAD_Y + 0.03, HEAD_Y + 0.062, "iron")
    q.span((-0.17, 0.17), (4.18, 4.285), (az - 0.13, az + 0.13), "hull_dark", 0.015, lv=2)
    s = across(m)
    for x0, x1 in ((-0.172, -0.13), (0.13, 0.172)):
        s.plate([(az - 0.12, 4.19), (az + 0.12, 4.19), (az + 0.10, 4.62), (az + 0.05, 4.69), (az - 0.05, 4.69), (az - 0.10, 4.62)], x0, x1, "safety", 0.008, lv=2)
        s.span((az - 0.34, az - 0.06), (4.31, 4.38), (x0 + 0.004, x1 - 0.004), "graphite", lv=2)
    for sx in (-1, 1):
        q.lathe((sx * 0.165, AXLE_Y, az), (sx, 0, 0), [(0.06, 0), (0.06, 0.02), (0.045, 0.03)], "iron", 12)
        q.screws((sx * 0.185, AXLE_Y, az), (sx, 0, 0), 0.045, 5, 0.008)
    # electronics box behind the axle: counterweight and aerials
    q.span((-0.19, 0.19), (4.25, 4.55), (az - 0.58, az - 0.27), "hull_dark", 0.02, lv=2)
    q.span((-0.16, 0.16), (4.30, 4.50), (az - 0.595, az - 0.56), "graphite", lv=0)
    for k in range(4):
        q.span((-0.13, 0.13), (4.325 + k * 0.042, 4.340 + k * 0.042), (az - 0.612, az - 0.585), "hull")
    q.span((-0.197, 0.197), (4.44, 4.475), (az - 0.50, az - 0.40), "safety")
    for i, (x, sway) in enumerate(((-0.12, Z), (0.12, X))):
        q.lathe((x, 4.54, az - 0.43), Y, [(0.03, 0), (0.03, 0.04), (0.016, 0.06)], "graphite", 8)
        w = moving(r, f"Peitschenantenne{i}", (x, 4.59, az - 0.43), m, "Sway", sway, 4, "always", "whip aerial sways in the wind", rate=0.45)
        a = Form(w)
        a.tube((x, 4.58, az - 0.43), (x, 5.12 - i * 0.08, az - 0.43), 0.008, "iron", 5, 0.004)
        a.lathe((x, 5.10 - i * 0.08, az - 0.43), Y, [(0.012, 0), (0.012, 0.03)], "safety", 6)
    # laser drum on the right arm, position light on the left one
    for sx in (-1, 1):
        q.strut((sx * 0.15, 4.23, az), (sx * 0.475, 4.258, az), 0.06, 0.055, "graphite", Y, lv=1)
    q.lathe((0.52, 4.225, az), Y, [(0.05, 0), (0.07, 0.012), (0.07, 0.06), (0.055, 0.07)], "hull_dark", 12)
    q.lathe((-0.52, 4.225, az), Y, [(0.05, 0), (0.07, 0.012), (0.07, 0.06), (0.055, 0.07)], "hull_dark", 12)
    q.lathe((-0.52, 4.30, az), Y, [(0.045, 0), (0.045, 0.05), (0.025, 0.085)], "glow_amber", 10)
    d = moving(r, "Laserkopf", (0.52, 4.315, az), m, "Spin", Y, 150, "always", "laser drum scans the surroundings")
    q = Form(d)
    q.lathe((0.52, 4.313, az), Y, [(0.07, 0), (0.078, 0.01), (0.078, 0.06), (0.062, 0.066), (0.062, 0.15), (0.078, 0.156), (0.078, 0.20), (0.05, 0.225)], "hull", 14, lv=1)
    for k in range(3):
        a = math.radians(120 * k)
        t = Form(d, Matrix.Translation((0.52, 4.42, az)) @ Matrix.Rotation(a, 4, 'Y'))
        t.box((0, 0, 0.06), (0.05, 0.075, 0.03), "graphite_dark")
        t.box((0, 0, 0.0725), (0.03, 0.055, 0.012), "glow_cyan")
    dish(r, m)


def dish(r, parent):
    ax, az = AX
    m = moving(r, "Schuessel", (ax, AXLE_Y, az), parent, "Turn", X, 12, "reach", "dish tracks in elevation while the station sounds", ease=2)
    a = math.radians(TILT)
    q = Form(m, bone_frame((ax, AXLE_Y, az), X, (0, math.cos(a), -math.sin(a)), (0, math.sin(a), math.cos(a))))
    q.tube((-0.15, 0, 0), (0.15, 0, 0), 0.034, "chrome", 10, lv=1)
    q.span((-0.10, 0.10), (-0.075, 0.075), (-0.10, 0.10), "graphite", 0.012, lv=1)
    q.span((-0.085, 0.085), (-0.06, 0.06), (-0.17, -0.08), "safety", 0.01, lv=0)
    q.lathe((0, 0, 0.08), Z, [(0.09, 0), (0.09, 0.03), (0.13, 0.06), (0.13, 0.09)], "hull_dark", 16, lv=1)

    def sag(rad):
        return 0.155 + 0.145 * (rad / DISH) ** 2
    rows = (0.10, 0.22, 0.34, 0.46, DISH) if r.lod == 0 else (0.2, 0.42, DISH) if r.lod == 1 else (0.3, DISH)
    prof = [(0, sag(0) - 0.022)] + [(x, sag(x) - 0.022) for x in rows] + [(x, sag(x)) for x in reversed(rows)] + [(0, sag(0))]
    q.lathe((0, 0, 0), Z, prof, "hull", 32, lv=2)
    e = sag(DISH) - 0.011
    q.hoop((0, 0, 0), Z, [(DISH - 0.012, e - 0.022), (DISH + 0.016, e - 0.022), (DISH + 0.016, e + 0.022), (DISH - 0.012, e + 0.022)], "safety", 32, lv=2)
    for k in range(8):
        g = q.sub(Matrix.Rotation(math.radians(45 * k + 22.5), 4, 'Z') @ bone_frame((0, 0, 0), X, Z, (0, -1, 0)))
        g.plate([(0.10, 0.115), (0.13, 0.115), (0.55, sag(0.55) - 0.035), (0.55, sag(0.55) - 0.012), (0.33, sag(0.33) - 0.012), (0.10, sag(0.10) - 0.012)], -0.008, 0.008, "iron")
    for rad in (0.22, 0.41):
        w = sag(rad)
        q.hoop((0, 0, 0), Z, [(rad - 0.007, w - 0.012), (rad + 0.007, w - 0.012), (rad + 0.007, w + 0.01), (rad - 0.007, w + 0.01)], "hull_dark", 32)
    for k in range(3):
        t = math.radians(120 * k + 90)
        q.strut((0.40 * math.cos(t), 0.40 * math.sin(t), sag(0.40) - 0.008), (0.035 * math.cos(t), 0.035 * math.sin(t), 0.56), 0.014, 0.014, "iron", (0.3, 0.2, 1), lv=1)
    q.lathe((0, 0, 0.47), Z, [(0.03, 0), (0.055, 0.03), (0.055, 0.09), (0.035, 0.12)], "graphite", 12, lv=1)
    q.lathe((0, 0, 0.455), Z, [(0.022, 0), (0.028, 0.02)], "glow_cyan", 8)
