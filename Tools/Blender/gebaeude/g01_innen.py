"""g01 workshop · interior: tool wall with bench and printer, parts shelf with picker, tool carousel, compressor, console, office corner.

The strip x 1.3..3.1, z -4.2..2.2 between lift and bay stays free: parts travel through it.
"""
import math

from mathutils import Matrix, Vector

from gebaeude_kit import X, Y, Z, bone_frame, cut_rect, gear_outline
from g01_formen import FL, Form, across, moving, plan, polar
from g01_halle import bore, wrench

BACK = -5.60                                 # back of the furniture along the back wall


def at_back(p, z=BACK):
    """u = x, v = y, w = towards the room, measured from the plane z."""
    return Form(p, bone_frame((0, 0, z), X, Y, Z))


def at_right(p, x=6.62):
    """u = z, v = y, w = towards the room, measured from the plane x."""
    return Form(p, bone_frame((x, 0, 0), Z, Y, (-1, 0, 0)))


def feet(b, u, w, color="graphite_dark"):
    """Recessed plinth under a cabinet."""
    b.span((u[0] + 0.03, u[1] - 0.03), (FL - 0.02, FL + 0.09), (w[0] + 0.02, w[1] - 0.05), color, lv=1)


def drawers(b, u, v, face, rows, color="petrol", grip="chrome"):
    h = (v[1] - v[0]) / rows
    for k in range(rows):
        b.span((u[0] + 0.02, u[1] - 0.02), (v[0] + h * k + 0.012, v[0] + h * (k + 1) - 0.012), (face - 0.02, face + 0.016), color)
        c = (u[0] + u[1]) / 2
        b.span((c - 0.11, c + 0.11), (v[0] + h * (k + 1) - 0.055, v[0] + h * (k + 1) - 0.035), (face + 0.010, face + 0.036), grip)


# ------------------------------------------------------------------ back wall
def tool_wall(r, p):
    b = at_back(p)
    # locker
    feet(b, (-6.55, -5.35), (0, 0.55))
    b.span((-6.55, -5.35), (FL + 0.08, 2.16), (0, 0.55), "petrol_dark", 0.015, lv=1)
    b.span((-6.56, -5.34), (2.10, 2.18), (-0.005, 0.565), "safety", lv=1)
    for k in range(2):
        a = -6.53 + k * 0.59
        b.span((a, a + 0.57), (0.20, 2.08), (0.53, 0.568), "petrol", lv=1)
        for j in range(4):
            b.span((a + 0.12, a + 0.45), (1.78 + j * 0.05, 1.80 + j * 0.05), (0.55, 0.576), "graphite_dark")
        c = a + (0.50 if k == 0 else 0.07)
        b.span((c - 0.015, c + 0.015), (1.0, 1.24), (0.56, 0.60), "chrome")
    b.span((-6.40, -5.80), (2.17, 2.42), (0.08, 0.48), "safety_dark", 0.02)
    b.span((-5.72, -5.45), (2.17, 2.32), (0.12, 0.42), "graphite", 0.015)
    # bench
    b.span((-5.24, -1.04), (0.88, 0.955), (0.0, 0.62), "wood", 0.012, lv=1)
    b.span((-5.25, -1.03), (0.895, 0.940), (0.55, 0.632), "graphite", lv=1)
    for u, rows, c in (((-5.18, -4.28), 4, "safety"), ((-3.42, -2.62), 3, "petrol"), ((-1.92, -1.10), 4, "safety")):
        feet(b, u, (0.02, 0.56))
        b.span(u, (FL + 0.08, 0.89), (0.02, 0.56), "graphite", lv=1)
        drawers(b, u, (0.20, 0.86), 0.56, rows, c)
    b.span((-4.29, -3.41), (0.30, 0.33), (0.05, 0.52), "hull_dark")
    b.span((-2.63, -1.91), (0.30, 0.33), (0.05, 0.52), "hull_dark")
    b.span((-4.18, -3.86), (0.325, 0.60), (0.12, 0.45), "safety_dark", 0.015)
    b.lathe((-3.62, 0.325, 0.30), Y, [(0, 0), (0.12, 0), (0.12, 0.30), (0.10, 0.34), (0, 0.34)], "petrol", 12)
    for k in range(2):
        b.lathe((-2.44 + k * 0.32, 0.325, 0.28), Y, [(0, 0), (0.10, 0), (0.13, 0.05), (0.13, 0.20), (0.10, 0.25), (0, 0.25)], ("iron", "brass")[k], 14)
    # board with tools: outlines cut from plate
    b.span((-4.34, -2.42), (1.24, 2.56), (-0.13, -0.035), "graphite", lv=1)
    b.frame((-4.37, -2.39), (1.21, 2.59), (-0.12, -0.012), 0.05, "hull_dark", lv=1)
    b.span((-4.20, -2.56), (2.62, 2.66), (-0.12, 0.10), "graphite")
    b.span((-4.14, -2.62), (2.598, 2.628), (0.0, 0.08), "glow_warm")
    for k in range(5):                                          # spanners by size
        q = b.sub(Matrix.Translation((-4.16 + k * 0.15, 1.98 + k * 0.035, 0)) @ Matrix.Rotation(math.radians(90), 4, 'Z'))
        q.plate(wrench(0.74 - k * 0.085, 0.056 - k * 0.005), -0.045, -0.018, "chrome")
    for k in range(4):                                          # screwdrivers
        x = -3.36 + k * 0.10
        b.lathe((x, 2.12, -0.008), Y, [(0, 0), (0.017, 0), (0.021, 0.03), (0.021, 0.12), (0.012, 0.14), (0, 0.14)], ("safety", "petrol", "red", "safety")[k], 8)
        b.lathe((x, 1.92, -0.008), Y, [(0, 0), (0.006, 0), (0.006, 0.21), (0, 0.21)], "chrome", 6)
        b.span((x - 0.03, x + 0.03), (2.085, 2.105), (-0.045, 0.018), "graphite_dark")
    b.plate([(-2.90, 1.90), (-2.87, 1.90), (-2.87, 2.32), (-2.74, 2.32), (-2.70, 2.36), (-2.74, 2.44), (-3.02, 2.44), (-3.02, 2.34), (-2.90, 2.34)], -0.045, -0.010, "iron")   # hammer
    b.plate([(-2.62, 1.80), (-2.54, 1.80), (-2.52, 2.30), (-2.56, 2.40), (-2.62, 2.32)], -0.045, -0.020, "safety")                                                             # saw
    for k, (u, q, c) in enumerate(((-3.28, 0.10, "iron"), (-3.02, 0.13, "safety"), (-2.72, 0.09, "hull"))):                                                                      # gears on pegs
        b.sub(Matrix.Translation((u, 1.60, 0))).annulus(gear_outline(q - 0.02, q, 10), bore(q * 0.45, 10),
                                                        -0.045, -0.015, c)
    b.span((-3.50, -2.50), (1.30, 1.36), (-0.05, 0.10), "hull_dark")
    for k in range(5):
        b.span((-3.46 + k * 0.19, -3.31 + k * 0.19), (1.35, 1.46), (-0.02, 0.08), ("safety", "petrol", "red", "petrol", "safety")[k])
    # grinder
    x, y, w = -4.72, 1.24, 0.34
    b.span((x - 0.13, x + 0.13), (0.945, 0.985), (w - 0.13, w + 0.13), "graphite", lv=1)
    b.plate([(x - 0.075, 0.97), (x + 0.075, 0.97), (x + 0.045, 1.20), (x - 0.045, 1.20)], w - 0.05, w + 0.05, "hull_shade", lv=1)
    b.lathe((x - 0.13, y, w), X, [(0, 0), (0.07, 0), (0.085, 0.03), (0.085, 0.23), (0.07, 0.26), (0, 0.26)], "petrol", 14, lv=1)
    for s in (-1, 1):                                           # half open guards
        g = b.sub(bone_frame((x + s * 0.21, y, w), Z, Y, X))
        g.plate([polar(0, 0, 0.165, a) for a in range(60, 281, 20)] + [polar(0, 0, 0.148, a) for a in range(280, 59, -20)], -0.045, 0.045, "graphite")
        b.span(tuple(sorted((x + s * 0.12, x + s * 0.17))), (y - 0.166, y - 0.146), (w - 0.03, w + 0.02), "graphite")
    z = BACK + w
    wheel = moving(r, "Schleifscheibe", (x, y, z), p, "Spin", X, 720, "working", "grinding wheels run while parts are being built", 2)
    q = Form(wheel)
    q.tube((x - 0.262, y, z), (x + 0.262, y, z), 0.014, "chrome", 8, lv=1)
    for s, c in ((-1, "hull"), (1, "brass")):
        q.lathe((x + s * 0.21, y, z), X, [(0, -0.028), (0.134, -0.028), (0.134, 0.028), (0, 0.028)], c, 18, lv=1)
        q.lathe((x + s * 0.21, y, z), X, [(0, -0.034), (0.045, -0.034), (0.045, 0.034), (0, 0.034)], "iron", 10)
        q.box((x + s * 0.21, y + 0.09, z), (0.062, 0.05, 0.014), "safety")
    # vice
    x, w = -3.95, 0.47
    b.span((x - 0.09, x + 0.09), (0.945, 0.99), (w - 0.15, w + 0.10), "graphite")
    b.span((x - 0.05, x + 0.05), (0.98, 1.05), (w - 0.13, w + 0.20), "petrol")
    for a, c in ((w - 0.10, w - 0.035), (w + 0.055, w + 0.115)):
        b.span((x - 0.085, x + 0.085), (1.03, 1.15), (a, c), "petrol")
    b.tube((x, 1.015, w + 0.19), (x, 1.015, w + 0.28), 0.014, "chrome", 8)
    b.tube((x - 0.10, 1.015, w + 0.262), (x + 0.10, 1.015, w + 0.262), 0.008, "chrome", 6)
    printer(r, p, b)
    # low rack of gas bottles behind the arm
    for k, c in enumerate(("sky", "safety", "red")):
        b.lathe((-0.55 + k * 0.31, FL - 0.01, 0.20), Y, [(0, 0), (0.12, 0), (0.12, 1.22), (0.07, 1.34), (0.045, 1.36), (0.045, 1.42), (0, 1.42)], c, 14, lv=1)
        b.span((-0.55 + k * 0.31 - 0.03, -0.55 + k * 0.31 + 0.03), (1.46, 1.52), (0.17, 0.23), "chrome")
        b.span((-0.55 + k * 0.31 - 0.02, -0.55 + k * 0.31 + 0.02), (1.40, 1.48), (0.18, 0.22), "brass")
    for y in (0.42, 0.98):
        b.span((-0.72, 0.24), (y, y + 0.06), (0.04, 0.335), "graphite")
    # hover pads and a crate of parts beside the shelf
    b.span((1.34, 2.30), (FL - 0.01, FL + 0.10), (0.04, 0.62), "wood", lv=1)
    b.span((1.38, 1.80), (FL + 0.09, 0.62), (0.08, 0.58), "petrol", 0.012, lv=1)
    b.span((1.37, 1.81), (0.54, 0.60), (0.07, 0.59), "graphite")
    for k in range(3):
        b.lathe((2.06, FL + 0.092 + k * 0.17, 0.33), Y, [(0, 0), (0.16, 0), (0.205, 0.03), (0.205, 0.10), (0.16, 0.15), (0, 0.15)], "hose", 18, lv=1)
        b.lathe((2.06, FL + 0.092 + k * 0.17, 0.33), Y, [(0, 0.04), (0.215, 0.04), (0.215, 0.085), (0, 0.085)], "safety" if k % 2 else "hull_shade", 18)
    b.lathe((2.06, 0.70, 0.33), Y, [(0, -0.05), (0.10, -0.05), (0.08, 0.02), (0, 0.02)], "glow_cyan", 14)
    # extinguisher and hose bracket on the wall
    b.lathe((1.78, 1.02, 0.03), Y, [(0, 0), (0.075, 0), (0.08, 0.02), (0.08, 0.40), (0.04, 0.48), (0, 0.48)], "red", 14, lv=1)
    b.span((1.71, 1.85), (1.14, 1.18), (-0.09, 0.05), "graphite", lv=1)
    b.span((1.75, 1.81), (1.48, 1.55), (0.0, 0.06), "graphite")
    b.line([(1.80, 1.52, 0.05), (1.90, 1.52, 0.05), (1.90, 1.18, 0.05)], 0.012, "hose", 0.06, 6)
    b.span((1.55, 2.02), (1.90, 2.20), (-0.09, -0.045), "red", lv=1)
    b.span((1.60, 1.97), (1.95, 2.15), (-0.08, -0.038), "hull")


def printer(r, p, b):
    """Small printer on the bench: its head runs along while the arms reach."""
    x0, x1, w0, w1 = -2.36, -1.28, 0.06, 0.54
    b.span((x0, x1), (0.945, 1.04), (w0, w1), "hull_shade", 0.01, lv=1)
    b.span((x0 + 0.10, x1 - 0.10), (1.03, 1.052), (w0 + 0.08, w1 - 0.06), "graphite_dark")
    b.span((x0 + 0.14, x1 - 0.14), (1.035, 1.058), (w0 + 0.12, w1 - 0.10), "glow_cyan")
    for u in (x0 + 0.035, x1 - 0.035):
        for w in (w0 + 0.035, w1 - 0.035):
            b.span((u - 0.022, u + 0.022), (1.02, 1.62), (w - 0.022, w + 0.022), "graphite", lv=1)
    b.span((x0 - 0.006, x1 + 0.006), (1.60, 1.68), (w0 - 0.006, w1 + 0.006), "safety", 0.01, lv=1)
    b.tube((x0 + 0.03, 1.50, 0.30), (x1 - 0.03, 1.50, 0.30), 0.014, "chrome", 8)
    for u in (x0 + 0.035, x1 - 0.035):
        b.span((u - 0.016, u + 0.016), (1.47, 1.53), (w0 + 0.03, w1 - 0.03), "graphite")
    c = (x0 + x1) / 2
    b.lathe((c - 0.22, 1.05, 0.30), Y, [(0, 0), (0.09, 0), (0.09, 0.05), (0.05, 0.06), (0.05, 0.13), (0, 0.13)], "hull", 14)
    b.span((c + 0.10, c + 0.34), (1.05, 1.12), (0.22, 0.38), "hull")
    head = moving(r, "Druckkopf", (c, 1.50, BACK + 0.30), p, "Slide", X, 0.32, "swing", "print head of the bench printer runs from side to side", 1.6)
    q = at_back(head)
    g = Form(head, bone_frame((c, 1.50, BACK + 0.30), Z, Y, X))
    g.annulus(cut_rect(-0.07, 0.07, -0.07, 0.05), cut_rect(-0.022, 0.022, -0.022, 0.022), -0.075, 0.075, "safety", lv=0)
    q.lathe((c, 1.325, 0.30), Y, [(0, 0), (0.008, 0), (0.035, 0.05), (0.035, 0.12), (0, 0.12)], "brass", 10)
    q.span((c - 0.04, c + 0.04), (1.44, 1.47), (0.36, 0.378), "glow_cyan")


# ------------------------------------------------------------------ shelf with picker
def shelf(r, p):
    b = at_back(p)
    x0, x1, depth = 2.78, 6.42, 0.56
    n = 4
    for k in range(n + 1):
        x = x0 + (x1 - x0) * k / n
        for w in (0.03, depth - 0.03):
            b.span((x - 0.028, x + 0.028), (FL - 0.02, 2.42), (w - 0.025, w + 0.025), "safety", lv=1 if w > 0.1 else 0)
        for y in (0.42, 1.02, 1.62):
            b.strut((x, y, 0.04), (x, y + 0.42, depth - 0.04), 0.03, 0.014, "safety", up=X)
    levels = (0.22, 0.80, 1.38, 1.96)
    for y in levels:
        b.span((x0 - 0.02, x1 + 0.02), (y, y + 0.032), (0.014, depth - 0.014), "graphite", lv=1)
        b.span((x0 + 0.03, x1 - 0.03), (y - 0.03, y + 0.042), (depth - 0.030, depth - 0.010), "hull_dark")
    b.span((x0 - 0.03, x1 + 0.03), (2.40, 2.44), (0.0, depth), "graphite", lv=1)
    colors = ("petrol", "safety", "graphite", "petrol", "red", "hull_shade", "safety", "petrol")
    w3 = (x1 - x0) / n
    for j, y in enumerate(levels):
        top = y + 0.028
        for k in range(n):
            a = x0 + w3 * k + 0.05
            kind = (j * 3 + k * 5) % 4
            if kind == 0:                                       # open bins
                for m in range(3):
                    u = a + m * 0.275
                    b.plate([(u, top), (u + 0.25, top), (u + 0.25, top + 0.20), (u, top + 0.20)], 0.10, 0.44, colors[(m + j + k) % 8], lv=1 if m == 1 else 0)
                    b.span((u + 0.02, u + 0.23), (top + 0.19, top + 0.215), (0.14, 0.40), "graphite_dark")
                    b.span((u + 0.06, u + 0.19), (top + 0.05, top + 0.10), (0.43, 0.452), "hull")
            elif kind == 1:                                     # hover pads on edge
                for m in range(4):
                    u = a + 0.05 + m * 0.20
                    b.lathe((u, top + 0.150, 0.29), X, [(0, 0), (0.11, 0), (0.155, 0.03), (0.155, 0.09), (0.11, 0.12), (0, 0.12)], "hose", 16)
                    b.lathe((u, top + 0.150, 0.29), X, [(0, -0.012), (0.06, -0.012), (0.06, 0.132), (0, 0.132)], "glow_cyan" if m == 1 else "chrome", 10)
                b.span((a, a + 0.80), (top - 0.005, top + 0.03), (0.12, 0.46), "hull_dark")
            elif kind == 2:                                     # engine block on a tray
                b.span((a + 0.02, a + 0.78), (top - 0.004, top + 0.05), (0.06, 0.48), "hull_dark", lv=1)
                b.span((a + 0.12, a + 0.52), (top + 0.04, top + 0.26), (0.14, 0.42), "hull_shade", 0.02, lv=1)
                for m in range(3):
                    b.lathe((a + 0.19 + m * 0.13, top + 0.25, 0.28), Y, [(0, 0), (0.045, 0), (0.045, 0.07), (0.03, 0.09), (0, 0.09)], "brass", 10)
                b.lathe((a + 0.51, top + 0.15, 0.28), X, [(0, 0), (0.09, 0), (0.09, 0.06), (0.05, 0.10), (0.05, 0.17), (0, 0.17)], "safety", 14)
            else:                                               # crates
                b.span((a + 0.02, a + 0.40), (top - 0.004, top + 0.34), (0.08, 0.47), "wood", lv=1)
                b.span((a + 0.012, a + 0.408), (top + 0.06, top + 0.11), (0.072, 0.478), "graphite")
                b.span((a + 0.46, a + 0.80), (top - 0.004, top + 0.24), (0.10, 0.46), "safety_dark", 0.012)
                b.span((a + 0.55, a + 0.71), (top + 0.232, top + 0.262), (0.24, 0.32), "graphite")
    # picker: runs on a rail above and in a groove below, its basket climbs with the order
    b.span((x0 - 0.05, x1 + 0.05), (2.52, 2.60), (0.62, 0.70), "hull_dark", lv=1)
    for x in (x0 + 0.06, 4.6, x1 - 0.06):                       # brackets reach over the picker's carriage to the top of the rail
        b.span((x - 0.03, x + 0.03), (2.43, 2.63), (0.44, 0.48), "graphite", lv=1)
        b.span((x - 0.028, x + 0.028), (2.585, 2.625), (0.45, 0.69), "graphite", lv=1)
    b.span((x0 - 0.05, x1 + 0.05), (FL - 0.02, FL + 0.030), (0.625, 0.695), "hull_dark", lv=1)
    x = 4.60
    mast = moving(r, "Regalgreifer", (x, 1.3, BACK + 0.66), p, "Slide", X, 0.95, "swing", "shelf picker drives along the shelf while the arms reach", 1.4)
    q = at_back(mast)
    for s in (-1, 1):
        q.span(tuple(sorted((x + s * 0.145, x + s * 0.185))), (0.18, 2.44), (0.64, 0.68), "safety", lv=1)
    q.span((x - 0.21, x + 0.21), (FL + 0.040, 0.20), (0.615, 0.705), "graphite", lv=1)
    q.span((x - 0.21, x + 0.21), (2.40, 2.512), (0.615, 0.705), "graphite", lv=1)
    for w in ((0.600, 0.614), (0.706, 0.720)):
        q.span((x - 0.16, x + 0.16), (2.44, 2.575), w, "graphite")
    q.span((x - 0.09, x + 0.09), (0.11, 0.19), (0.70, 0.716), "glow_cyan")
    basket = moving(r, "Regalkorb", (x, 0.55, BACK + 0.74), mast, "Slide", Y, 1.45, "progress", "basket of the picker climbs to the parts the order needs next", 2)
    q = at_back(basket)
    q.span((x - 0.205, x + 0.205), (0.40, 0.70), (0.690, 0.712), "graphite", lv=1)
    for s in (-1, 1):
        q.span(tuple(sorted((x + s * 0.190, x + s * 0.205))), (0.42, 0.56), (0.62, 0.70), "graphite")
    q.span((x - 0.2035, x + 0.2035), (0.385, 0.415), (0.700, 0.93), "safety", lv=1)
    q.span((x - 0.205, x + 0.205), (0.39, 0.50), (0.915, 0.935), "safety")
    for s in (-1, 1):
        q.span(tuple(sorted((x + s * 0.184, x + s * 0.199))), (0.405, 0.495), (0.705, 0.925), "safety")
    q.span((x - 0.13, x + 0.02), (0.41, 0.56), (0.75, 0.88), "petrol")
    q.lathe((x + 0.10, 0.41, 0.815), Y, [(0, 0), (0.05, 0), (0.05, 0.12), (0, 0.12)], "brass", 10)


# ------------------------------------------------------------------ middle: carousel
def carousel(r, p):
    x, z = 4.30, -2.60
    b = Form(p)
    b.lathe((x, 0, z), Y, [(0, FL - 0.02), (0.50, FL - 0.02), (0.50, FL + 0.06), (0.44, FL + 0.12), (0.30, FL + 0.14), (0.24, 0.40), (0, 0.40)], "graphite", 24, lv=1)
    b.ring((x, 0, z), Y, 0.47, 0.513, FL + 0.015, FL + 0.045, "safety", 24)
    b.span((x - 0.09, x + 0.09), (0.16, 0.30), (z + 0.20, z + 0.33), "hull_shade")
    part = moving(r, "Werkzeugkarussell", (x, 0.41, z), p, "Spin", Y, 20, "working", "tool carousel brings the next head for the arms", 1.5)
    q = Form(part)
    q.lathe((x, 0, z), Y, [(0, 0.41), (0.56, 0.41), (0.60, 0.44), (0.60, 0.50), (0.56, 0.52), (0.16, 0.53), (0.13, 0.58), (0.13, 1.60), (0.10, 1.68), (0, 1.68)], "hull_shade", 24, lv=1)
    q.ring((x, 0, z), Y, 0.588, 0.612, 0.455, 0.485, "safety", 24)
    q.lathe((x, 0, z), Y, [(0, 1.18), (0.36, 1.18), (0.38, 1.20), (0.38, 1.235), (0.36, 1.25), (0, 1.25)], "graphite", 24, lv=1)
    q.lathe((x, 0, z), Y, [(0, 1.66), (0.075, 1.66), (0.075, 1.74), (0.05, 1.77), (0, 1.77)], "glow_cyan", 14)
    for k in range(4):                                          # guide rods, light strips and index numbers as bars on the column
        m = q.sub(Matrix.Translation((x, 0, z)) @ Matrix.Rotation(math.radians(90 * k + 45), 4, 'Y'))
        m.span((0.115, 0.142), (0.62, 1.12), (-0.022, 0.022), "graphite")
        m.span((0.120, 0.148), (0.68, 1.06), (-0.008, 0.008), "glow_cyan")
        m.span((0.115, 0.140), (1.32, 1.54), (-0.030, 0.030), "safety")
    q.lathe((x, 0, z), Y, [(0, 1.56), (0.138, 1.56), (0.138, 1.60), (0, 1.60)], "safety", 24)
    for k in range(8):                                          # low ring: heads standing in sockets
        cx, cz = polar(x, z, 0.44, 45 * k)
        q.lathe((cx, 0, cz), Y, [(0, 0.50), (0.075, 0.50), (0.075, 0.56), (0.05, 0.58), (0, 0.58)], "graphite", 10)
        c = ("safety", "petrol", "hull", "brass")[k % 4]
        if k % 2:
            q.lathe((cx, 0, cz), Y, [(0, 0.57), (0.035, 0.57), (0.035, 0.70), (0.062, 0.72), (0.062, 0.84), (0.02, 0.90), (0.014, 1.02), (0, 1.02)], c, 12, lv=0)
        else:
            q.lathe((cx, 0, cz), Y, [(0, 0.57), (0.045, 0.57), (0.055, 0.60), (0.055, 0.86), (0.03, 0.89), (0, 0.89)], c, 12, lv=0)
            q.ring((cx, 0, cz), Y, 0.045, 0.063, 0.76, 0.79, "glow_cyan" if k % 4 == 0 else "graphite", 12)
    for k in range(6):                                          # upper ring: hanging drills
        cx, cz = polar(x, z, 0.29, 60 * k + 30)
        q.lathe((cx, 0, cz), Y, [(0, 0.86), (0.012, 0.88), (0.022, 1.06), (0.045, 1.08), (0.045, 1.185), (0, 1.185)], "iron" if k % 2 else "chrome", 10)
        q.lathe((cx, 0, cz), Y, [(0, 1.24), (0.04, 1.24), (0.04, 1.32), (0.022, 1.36), (0, 1.36)], "safety" if k % 2 else "petrol", 10)


# ------------------------------------------------------------------ right wall
def compressor(r, p):
    b = Form(p)
    x, z = 6.24, -3.70
    for e in (-0.48, 0.48):
        b.span((x - 0.24, x + 0.24), (FL - 0.01, 0.32), (z + e - 0.035, z + e + 0.035), "graphite", lv=1)
    b.lathe((x, 0.50, z), Z, [(0, -0.78), (0.16, -0.76), (0.27, -0.66), (0.27, 0.66), (0.16, 0.76), (0, 0.78)], "petrol", 20, lv=1)
    for e in (-0.42, 0.42):
        b.ring((x, 0.50, z), Z, 0.26, 0.282, e - 0.03, e + 0.03, "graphite", 20)
    b.span((x - 0.22, x + 0.22), (0.70, 0.80), (z - 0.60, z + 0.60), "graphite", lv=1)
    b.lathe((x + 0.02, 0.98, z - 0.34), X, [(0, -0.20), (0.15, -0.20), (0.17, -0.16), (0.17, 0.16), (0.12, 0.20), (0, 0.20)], "safety", 16, lv=1)
    b.span((x - 0.10, x + 0.14), (0.78, 0.86), (z - 0.46, z - 0.22), "graphite")
    b.span((x - 0.12, x + 0.18), (0.78, 1.12), (z + 0.18, z + 0.46), "hull_shade", 0.012, lv=1)
    for k in range(4):
        b.span((x - 0.135, x + 0.195), (1.16 + k * 0.05, 1.18 + k * 0.05), (z + 0.165, z + 0.475), "hull_dark")
    b.span((x - 0.09, x + 0.15), (1.10, 1.38), (z + 0.21, z + 0.43), "iron", lv=1)
    b.line([(x + 0.03, 1.36, z + 0.32), (x + 0.03, 1.50, z + 0.32), (x + 0.03, 1.50, z + 0.56), (x + 0.03, 0.76, z + 0.56)], 0.02, "brass", 0.07, 6)
    # drive on the room side: big wheel on the pump, pulley on the motor
    wx = x - 0.215
    b.lathe((wx, 0.98, z - 0.34), X, [(0, -0.022), (0.07, -0.022), (0.07, 0.022), (0, 0.022)], "iron", 14)
    big = moving(r, "Schwungrad0", (wx, 1.05, z + 0.32), p, "Spin", X, 400, "power", "belt wheel of the compressor turns while there is power", 1)
    q = Form(big)
    q.ring((wx, 1.05, z + 0.32), X, 0.185, 0.235, -0.026, 0.026, "safety", 24, lv=1)
    q.lathe((wx, 1.05, z + 0.32), X, [(0, -0.030), (0.05, -0.030), (0.05, 0.035), (0, 0.035)], "iron", 12)
    q.tube((wx + 0.02, 1.05, z + 0.32), (wx + 0.085, 1.05, z + 0.32), 0.022, "chrome", 8)
    for k in range(5):
        a = math.radians(72 * k)
        c, s = math.cos(a), math.sin(a)
        q.strut((wx, 1.05 + s * 0.035, z + 0.32 + c * 0.035), (wx, 1.05 + s * 0.20, z + 0.32 + c * 0.20), 0.035, 0.022, "hull_shade", up=X)
    g = at_right(p)
    # power cabinet
    u0, u1 = -2.48, -1.52
    feet(g, (u0, u1), (0, 0.42))
    g.span((u0, u1), (FL + 0.08, 1.98), (0, 0.42), "hull_shade", 0.015, lv=1)
    g.span((u0 - 0.01, u1 + 0.01), (1.92, 1.995), (-0.01, 0.435), "safety", lv=1)
    g.span((u0 + 0.05, u1 - 0.05), (0.24, 1.86), (0.40, 0.434), "hull_dark", lv=1)
    g.span((u0 + 0.14, u1 - 0.14), (1.38, 1.74), (0.42, 0.446), "graphite_dark")
    for k in range(5):
        h = (0.10, 0.19, 0.14, 0.24, 0.17)[k]
        g.span((u0 + 0.20 + k * 0.12, u0 + 0.27 + k * 0.12), (1.42, 1.42 + h), (0.43, 0.452), "glow_cyan" if k != 3 else "glow_amber")
    for k in range(3):
        g.lathe((u0 + 0.25 + k * 0.23, 1.20, 0.43), Z, [(0, 0), (0.035, 0), (0.028, 0.035), (0, 0.035)], ("glow_cyan", "safety", "red")[k], 10)
    g.vent((u0 + 0.16, u1 - 0.16), (0.34, 0.86), (0.426, 0.460), 7)
    g.span((u1 - 0.10, u1 - 0.075), (0.98, 1.30), (0.43, 0.47), "chrome")
    g.span((u0 + 0.35, u1 - 0.35), (1.98, 4.08), (0.0, 0.14), "graphite")
    # hose reel under a bracket
    y, z0 = 2.30, -0.75
    g.span((z0 - 0.14, z0 + 0.14), (y - 0.22, y + 0.22), (-0.09, 0.03), "graphite", lv=1)
    g.lathe((z0, y, 0.02), Z, [(0, 0), (0.04, 0), (0.04, 0.10), (0, 0.10)], "chrome", 10)
    for s in (-1, 1):
        g.span((z0 + s * 0.36 - 0.02, z0 + s * 0.36 + 0.02), (y - 0.02, y + 0.02), (-0.09, 0.36), "graphite")
    g.span((z0 - 0.39, z0 + 0.39), (y - 0.028, y + 0.028), (0.345, 0.365), "graphite")
    cx = 6.62 - 0.225
    reel = moving(r, "Schlauchtrommel", (cx, y, z0), p, "Turn", X, 200, "swing", "hose reel gives and takes hose as the arms move", 0.8)
    q = Form(reel)
    q.lathe((cx, y, z0), X, [(0, -0.10), (0.28, -0.10), (0.28, -0.082), (0.13, -0.075), (0.13, 0.075), (0.28, 0.082), (0.28, 0.10), (0, 0.10)], "safety", 24, lv=1)
    for k in range(4):
        q.ring((cx, y, z0), X, 0.125, 0.225 if k % 2 else 0.232, -0.072 + k * 0.036, -0.038 + k * 0.036, "hose", 20)
    for k in range(4):
        a = math.radians(90 * k + 45)
        q.lathe((cx - 0.10, y + 0.19 * math.sin(a), z0 + 0.19 * math.cos(a)), (-1, 0, 0), [(0, -0.005), (0.035, -0.005), (0.035, 0.008), (0, 0.008)], "graphite", 8)
    b.line([(cx, y - 0.30, z0 + 0.22), (cx, 1.25, z0 + 0.22), (cx, 1.05, z0 + 0.10), (cx, 1.05, z0 - 0.10), (cx, 1.35, z0 - 0.20)], 0.016, "hose", 0.10, 7)
    b.lathe((cx, 1.33, z0 - 0.20), Y, [(0, 0), (0.024, 0), (0.03, 0.03), (0.03, 0.14), (0.014, 0.18), (0, 0.18)], "safety", 10)
    g.span((z0 + 0.19, z0 + 0.25), (y - 0.33, y - 0.27), (-0.09, 0.26), "graphite")
    g.span((z0 - 0.23, z0 - 0.17), (1.38, 1.42), (-0.09, 0.265), "graphite")


# ------------------------------------------------------------------ console
def console(r, floor_part):
    x, z = 4.5, 0.5
    p = r.part("Pult")
    b, s = Form(p), across(p)
    b.span((x - 0.88, x + 0.88), (FL - 0.02, FL + 0.10), (z - 0.24, z + 0.22), "graphite_dark", lv=1)
    body = [(z - 0.28, 0.16), (z + 0.20, 0.16), (z + 0.26, 0.40), (z + 0.26, 0.86), (z + 0.30, 0.92), (z + 0.30, 0.97), (z - 0.04, 1.08), (z - 0.28, 1.08)]
    s.shift(0, 0, x - 0.93).plate(body, 0, 1.86, "hull_shade", 0.015 if r.lod == 0 else 0, lv=2)
    for e in (-1, 1):                                           # orange cheeks
        cheek = [(z - 0.31, 0.14), (z + 0.23, 0.14), (z + 0.29, 0.40), (z + 0.29, 0.85), (z + 0.33, 0.91), (z + 0.33, 1.00), (z - 0.03, 1.115), (z - 0.31, 1.115)]
        a, c = sorted((x + e * 0.915, x + e * 0.965))
        s.shift(0, 0, a).plate(cheek, 0, c - a, "safety", 0.012 if r.lod == 0 else 0, lv=1)
    f = Form(p, bone_frame((x, 0, z + 0.26), X, Y, Z))
    for e in (-1, 0, 1):
        f.span((e * 0.58 - 0.26, e * 0.58 + 0.26), (0.44, 0.82), (-0.02, 0.014), "graphite", lv=1 if e == 0 else 0)
        f.span((e * 0.58 - 0.21, e * 0.58 + 0.21), (0.74, 0.77), (0.0, 0.020), "glow_cyan")
    for k in range(5):
        f.span((-0.18, 0.18), (0.49 + k * 0.045, 0.51 + k * 0.045), (0.0, 0.022), "graphite_dark")
    # sloping desk: u = x, v = up the slope, w = out of it
    d = Vector((0, 0.11, -0.34)).normalized()
    desk = Form(p, bone_frame((x, 0.97, z + 0.30), X, tuple(d), (0, -d.z, d.y)))
    for e in (-1, 1):                                           # side fields: keys and dials
        desk.plate(cut_rect(e * 0.62 - 0.24, e * 0.62 + 0.24, 0.025, 0.335, 0.03), -0.01, 0.012, "graphite", lv=1)
        for i in range(5):
            for k in range(2):
                c = "safety" if (i + k) % 4 == 0 else "hull"
                desk.span((e * 0.62 - 0.20 + i * 0.082, e * 0.62 - 0.14 + i * 0.082), (0.05 + k * 0.062, 0.095 + k * 0.062), (0.005, 0.030), c)
        desk.span((e * 0.62 - 0.20, e * 0.62 + 0.06), (0.195, 0.31), (0.005, 0.019), "glow_cyan" if e < 0 else "glow_amber", lv=1)
        desk.lathe((e * 0.62 + 0.15, 0.25, 0.01), Z, [(0, 0), (0.045, 0), (0.045, 0.018), (0.028, 0.045), (0, 0.045)], "safety" if e > 0 else "chrome", 14)
    desk.plate(cut_rect(-0.32, 0.32, 0.02, 0.10, 0.02), -0.01, 0.012, "graphite")
    for i in range(6):
        desk.lathe((-0.25 + i * 0.10, 0.06, 0.005), Z, [(0, 0), (0.024, 0), (0.020, 0.022), (0, 0.022)], ("glow_cyan", "hull", "hull", "glow_amber", "hull", "red")[i], 10)
    for e in (-1, 1):                                           # grab rail
        b.span(tuple(sorted((x + e * 0.36, x + e * 0.39))), (0.90, 0.935), (z + 0.28, z + 0.375), "graphite")
    b.tube((x - 0.44, 0.918, z + 0.375), (x + 0.44, 0.918, z + 0.375), 0.017, "chrome", 8)
    # projector of the hologram
    hx, hz = x, z - 0.10
    b.lathe((hx, 0, hz), Y, [(0, 1.02), (0.31, 1.02), (0.31, 1.125), (0.28, 1.145), (0.24, 1.145), (0.22, 1.125), (0, 1.125)], "graphite", 28, lv=1)
    b.lathe((hx, 0, hz), Y, [(0, 1.10), (0.19, 1.10), (0.17, 1.135), (0, 1.135)], "glow_cyan", 24, lv=1)
    for k in range(3):
        cx, cz = polar(hx, hz, 0.263, 120 * k + 30)
        b.lathe((cx, 0, cz), Y, [(0, 1.13), (0.02, 1.13), (0.014, 1.165), (0, 1.165)], "safety", 8)
    ring = moving(r, "Hologrammring", (hx, 1.22, hz), p, "Spin", Y, -40, "power", "ring of the hologram table", 1)
    q = Form(ring)
    q.ring((hx, 0, hz), Y, 0.275, 0.295, 1.212, 1.228, "glow_cyan", 28, lv=1)
    for k in range(4):
        q.sub(Matrix.Translation((hx, 1.22, hz)) @ Matrix.Rotation(math.radians(90 * k), 4, 'Y')).box((0.285, 0, 0), (0.05, 0.030, 0.10), "glow_amber" if k == 0 else "glow_cyan")
    holo = moving(r, "Hologramm", (hx, 1.42, hz), p, "Spin", Y, 25, "power", "miniature of a vehicle turns above the table", 1)
    q = across(holo, hx)
    q.plate([(hz - 0.24, 1.36), (hz + 0.18, 1.36), (hz + 0.25, 1.40), (hz + 0.18, 1.43), (hz + 0.08, 1.44), (hz + 0.02, 1.49), (hz - 0.10, 1.49), (hz - 0.15, 1.44), (hz - 0.24, 1.43)],
            -0.075, 0.075, "glow_cyan", lv=1)
    for e in (-1, 1):
        q.plate(cut_rect(hz - 0.20, hz + 0.16, 1.33, 1.365, 0.012), *sorted((e * 0.10, e * 0.14)), "glow_cyan")
        for u in (hz - 0.14, hz + 0.10):
            q.span((u - 0.015, u + 0.015), (1.345, 1.375), tuple(sorted((e * 0.06, e * 0.12))), "glow_cyan")
    # ---- overhead screen on two arms from the ceiling
    y, sz = 2.46, 0.30
    for e in (-1, 1):
        b.span((x + e * 0.62 - 0.025, x + e * 0.62 + 0.025), (2.80, 4.51), (sz - 0.225, sz - 0.175), "graphite", lv=1)
        b.span((x + e * 0.62 - 0.07, x + e * 0.62 + 0.07), (4.46, 4.505), (sz - 0.27, sz - 0.13), "safety")
        b.plate([(x + e * 0.62 - 0.045, 2.77), (x + e * 0.62 + 0.045, 2.77), (x + e * 0.62 + 0.045, 2.95), (x + e * 0.62 - 0.045, 2.95)], sz - 0.24, sz - 0.16, "safety")
    b.span((x - 0.70, x + 0.70), (3.30, 3.34), (sz - 0.215, sz - 0.185), "graphite")
    b.tube((x - 0.70, 2.80, sz - 0.20), (x + 0.70, 2.80, sz - 0.20), 0.020, "chrome", 8)
    screen = moving(r, "Schirm", (x, 2.80, sz - 0.20), p, "Turn", X, 10, "door", "screen tilts down to whoever comes in", 2)
    q = Form(screen, bone_frame((x, y, sz), X, Y, Z))
    q.plate(cut_rect(-0.90, 0.90, -0.29, 0.29, 0.08), -0.05, 0.030, "graphite", 0.010 if r.lod == 0 else 0, lv=2)
    q.plate(cut_rect(-0.82, 0.82, -0.17, 0.23, 0.05), 0.0, 0.040, "screen", lv=1)
    q.plate(cut_rect(-0.905, 0.905, -0.275, -0.245, 0.0), -0.04, 0.036, "safety", lv=1)
    for e in (-1, 1):
        q.plate([(e * 0.30 - 0.05, 0.20), (e * 0.30 + 0.05, 0.20), (e * 0.30 + 0.05, 0.335), (e * 0.30 - 0.05, 0.335)], -0.155, -0.045, "graphite")
    q.span((-0.40, 0.40), (0.02, 0.12), (-0.09, -0.04), "hull_dark")
    # picture: vehicle outline, bars, frame lines
    q.plate([(-0.70, 0.02), (-0.36, 0.02), (-0.28, 0.06), (-0.38, 0.09), (-0.46, 0.14), (-0.60, 0.14), (-0.64, 0.09), (-0.72, 0.08)], 0.03, 0.046, "glow_cyan", lv=1)
    for u in (-0.62, -0.42):
        q.span((u - 0.05, u + 0.05), (-0.03, -0.005), (0.03, 0.046), "glow_cyan")
    for k in range(6):
        h = (0.10, 0.16, 0.07, 0.20, 0.13, 0.18)[k]
        q.span((-0.12 + k * 0.07, -0.08 + k * 0.07), (-0.02, -0.02 + h), (0.03, 0.046), "glow_amber" if k == 3 else "glow_cyan")
    for k in range(4):
        q.span((0.40, 0.72 - (k % 3) * 0.07), (0.17 - k * 0.055, 0.19 - k * 0.055), (0.03, 0.046), "glow_cyan")
    q.span((-0.74, 0.74), (-0.115, -0.105), (0.03, 0.044), "glow_cyan", lv=1)
    mark = moving(r, "Fortschrittsmarke", (x - 0.70, y - 0.11, sz + 0.06), screen, "Slide", X, 1.40, "progress", "marker runs along the bar under the screen as the order advances", 3)
    q = Form(mark, bone_frame((x - 0.70, y - 0.11, sz), X, Y, Z))
    q.plate([(-0.035, 0.045), (0.035, 0.045), (0.035, -0.02), (0, -0.05), (-0.035, -0.02)], 0.050, 0.066, "safety", lv=1)
    return p


# ------------------------------------------------------------------ office corner and gate corner
def office(r, p):
    g, b = at_right(p), Form(p)
    # desk along the right wall between the frames
    u0, u1 = 1.72, 3.60
    g.span((u0, u1), (0.76, 0.81), (0.02, 0.72), "wood", 0.01, lv=1)
    g.span((u0 + 0.02, u0 + 0.62), (0.18, 0.765), (0.05, 0.66), "petrol", lv=1)
    feet(g, (u0 + 0.02, u0 + 0.62), (0.05, 0.66))
    drawers(g, (u0 + 0.02, u0 + 0.62), (0.20, 0.74), 0.66, 3, "petrol_dark")
    for w in (0.08, 0.66):
        g.span((u1 - 0.09, u1 - 0.04), (FL - 0.02, 0.77), (w - 0.025, w + 0.025), "graphite", lv=1)
    # monitor, keyboard, lamp, mug, papers, model of a hover bike
    c = 2.45
    g.span((c - 0.10, c + 0.10), (0.80, 0.825), (0.12, 0.28), "graphite", lv=1)
    g.span((c - 0.025, c + 0.025), (0.82, 1.00), (0.16, 0.19), "graphite", lv=1)
    g.span((c - 0.30, c + 0.30), (0.96, 1.34), (0.17, 0.205), "graphite_dark", 0.008, lv=1)
    g.span((c - 0.275, c + 0.275), (0.985, 1.315), (0.19, 0.212), "screen")
    for k in range(4):
        g.span((c - 0.23, c + 0.05 + (k % 2) * 0.12), (1.03 + k * 0.065, 1.045 + k * 0.065), (0.20, 0.217), "glow_cyan")
    g.span((c - 0.20, c + 0.20), (0.805, 0.828), (0.38, 0.52), "hull_dark")
    for k in range(3):
        g.span((c - 0.185, c + 0.185), (0.82, 0.835), (0.395 + k * 0.04, 0.42 + k * 0.04), "hull")
    g.lathe((c + 0.36, 0.80, 0.40), Y, [(0, 0), (0.038, 0), (0.042, 0.10), (0.034, 0.10), (0.032, 0.08), (0, 0.08)], "safety", 12)
    g.box((c - 0.42, 0.812, 0.42), (0.22, 0.016, 0.30), "hull", rot=(0, 12, 0))
    g.box((c - 0.40, 0.824, 0.40), (0.20, 0.016, 0.28), "sky", rot=(0, -6, 0))
    x, z = 3.38, 0.24
    g.lathe((x, 0.80, z), Y, [(0, 0), (0.085, 0), (0.085, 0.02), (0.02, 0.035), (0, 0.035)], "graphite", 14)
    g.line([(x, 0.82, z), (x, 1.12, z - 0.06), (x - 0.06, 1.44, z + 0.05), (x - 0.10, 1.44, z + 0.14), (x - 0.10, 1.35, z + 0.14)], 0.012, "safety", 0.05, 6)
    g.lathe((x - 0.10, 1.37, z + 0.14), (0, -1, 0.0), [(0, 0), (0.03, 0), (0.04, 0.04), (0.095, 0.12), (0.085, 0.12), (0.035, 0.06), (0, 0.06)], "safety", 14)
    # stool, pushed under
    g.lathe((3.00, FL, 0.62), Y, [(0, -0.01), (0.20, -0.01), (0.20, 0.02), (0.035, 0.05), (0.035, 0.44), (0, 0.44)], "graphite", 16, lv=1)
    g.lathe((3.00, FL, 0.62), Y, [(0, 0.42), (0.17, 0.42), (0.19, 0.45), (0.19, 0.48), (0.16, 0.51), (0, 0.51)], "safety", 16, lv=1)
    # clock on the frame between the windows
    y, zc = 2.62, 2.90
    k = Form(p, bone_frame((6.665, y, zc), Z, Y, (-1, 0, 0)))
    k.lathe((0, 0, 0), Z, [(0, -0.02), (0.20, -0.02), (0.20, 0.05), (0.175, 0.05), (0.17, 0.03), (0, 0.03)], "graphite", 24, lv=1)
    k.lathe((0, 0, 0), Z, [(0, 0.02), (0.165, 0.02), (0.165, 0.036), (0, 0.036)], "hull", 24)
    for a in range(12):
        k.sub(Matrix.Rotation(math.radians(30 * a), 4, 'Z')).span((0.125, 0.155), (-0.006, 0.006), (0.030, 0.041), "graphite_dark")
    hand = moving(r, "Uhrzeiger", (6.665 - 0.05, y, zc), p, "Spin", X, -6, "always", "second hand of the office clock", 1)
    h = Form(hand, bone_frame((6.665, y, zc), Z, Y, (-1, 0, 0)))
    h.span((-0.008, 0.008), (-0.04, 0.145), (0.046, 0.054), "red")
    h.lathe((0, 0, 0), Z, [(0, 0.043), (0.018, 0.043), (0.018, 0.060), (0, 0.060)], "graphite", 10)


def gate_corner(r, p):
    b = Form(p)
    for k, (z, c) in enumerate(((2.62, "safety"), (3.27, "petrol"))):
        x = -6.32
        b.lathe((x, FL - 0.01, z), Y, [(0, 0), (0.27, 0), (0.28, 0.02), (0.28, 0.27), (0.292, 0.29), (0.28, 0.31), (0.28, 0.56), (0.292, 0.58), (0.28, 0.60), (0.28, 0.86), (0.26, 0.88),
                                       (0.25, 0.86), (0, 0.86)], c, 20, lv=1)
        b.lathe((x + 0.12, 0.90, z), Y, [(0, 0), (0.035, 0), (0.035, 0.05), (0, 0.05)], "iron", 8)
        b.span((x + 0.262, x + 0.294), (0.40, 0.56), (z - 0.05, z + 0.05), "hazard")
    g = Form(p, bone_frame((-6.665, 0, 0), Z, Y, X))            # gate switch on the wall
    g.span((2.36, 2.66), (1.42, 1.90), (-0.01, 0.065), "hull_shade", 0.01, lv=1)
    g.span((2.40, 2.62), (1.70, 1.85), (0.055, 0.071), "glow_cyan")
    for k in range(2):
        g.lathe((2.45 + k * 0.12, 1.56, 0.058), Z, [(0, 0), (0.035, 0), (0.028, 0.03), (0, 0.03)], ("red", "leaf")[k], 10)
    g.span((2.48, 2.54), (1.88, 4.45), (-0.01, 0.045), "graphite")


def interior(r):
    p = r.part("Einrichtung")
    if r.lod < 2:
        tool_wall(r, p)
        shelf(r, p)
        carousel(r, p)
        compressor(r, p)
        office(r, p)
        gate_corner(r, p)
    return p
