"""g03 Teleporter (Building_Teleporter): 4 x 4 m pad between two claw arms that carry a crown of rings over the traveller.

Unity space, metres, +z = front (step and console), 3.6 m high. In play: the player steps on the pad, picks another teleporter or the
station at the console and arrives there on the pad; for four seconds around every jump the machine works.

CONCEPT  Everything points at the one place in the middle. A low cut-cornered pad with turning floor rings and a lit standing disc; from
its flanks two heavy pylons rise and bend inwards as claws, which hold a crown over the pad. In the crown hang three rings one inside
the other. They idle, run up when somebody steps up and come down as a funnel over the traveller during the jump, while the arc
emitters lean in and aim. The pylons show the charge as light columns: they climb while charging and drop at the jump; afterwards the
orange scales of the claws open and let the heat out.
Silhouette: two claws holding a ring, open to the front and to the back.
Materials: dark cast pylons, worn light steel, orange scales and clamps, cyan where it radiates, amber where it is hot.

MOVEMENTS (signal: parts)
    power    Bodenring0, Haloring0..2 idle, Luefter0/1, LadestandL/R and Ladezeiger (charge), Zielkugel, Zielring
    door     (somebody within 5 m) Blende0..3 open the charge chambers, Blendenring uncovers the pad light, Haloring0..2 run up, Hebel
    work     (the jump) Bodenring1, Halokranz0..2 come down, Haloring0..2 race, Bogenemitter0..3 aim, Fokus and Ladekern0/1 flare,
             Spule0/1 spin, Leitblech0..6 rise around the pad, LadestandL/R and Ladezeiger drop, Kuehlklappe0..5 open
    always   Leitpfeil0..2 (running light towards the pad)
    reach    Wahlrad

Files: g03_arme (pylons, claws, crown), g02_formen (shapes shared with g02).
"""
import math

from mathutils import Matrix, Vector

from gebaeude_kit import X, Y, Z, bone_frame, cut_rect
from g02_formen import Form, across, ball, front, gauge, inset, leftward, moving, plan, ray, rear, status_lamp
import g03_arme as A

NAME = "Building_Teleporter"
DESCRIPTION = ("Teleporter 4 x 4 m: Plattform mit drehenden Bodenringen und Standscheibe, zwei Pylone mit Ladekammern, Klauenarme mit Kuehlschuppen "
               "und Bogenemittern, Krone mit drei absenkbaren Haloringen, Pult mit Zielkugel, Lampenmast mit Ladeanzeige.")
SIZE = 4.0
FOOTPRINT = (4.0, 4.0)
HEIGHT = 3.6
LEVELS = 0
PARTS = ()
NO_PORT = True
AO_REACH = 0.30
BUDGET = (46000, 16100, 3680)

TOP = 0.30
OCT = cut_rect(-1.8, 1.8, -1.8, 1.8, 0.36)
WELL = 1.47
PLATES = (16, 114, 140, 166, 225, 270, 315)             # guide plates (degrees, x towards z)
DESK = (1.3, 1.5)
MAST = (-1.5, 1.5)
TILT = Vector((0, 0.8866, 0.4626))                       # normal of the desk

CLEAR = (
    ("traveller", (-0.5, 0.34, -0.5), (0.5, 2.6, 0.5), ()),
    ("walk off to the front", (-1.2, 0.42, 0.4), (0.85, 2.2, 1.7), ()),
    ("walk off to the back", (-1.0, 0.42, -1.7), (1.0, 2.2, -0.5), ()),
    ("walk off to the right", (1.15, 0.42, 0.1), (1.75, 2.0, 1.0), ()),
    ("walk off to the left", (-1.75, 0.42, 0.1), (-1.15, 2.0, 1.2), ()),
    ("player at the console", (0.9, 0.05, 1.86), (1.7, 2.0, 2.6), ()),
)
UNCOVERED_OK = ("Zielkugel", "Zielring")                 # light over the projector

SWEEP = tuple(dict(signals={"always": 1, "power": p, "working": w, "door": d, "swing": s}, seconds=t)
              for p, w, d, s, t in ((1, 0, 0, 0, 1.3), (1, 0, 1, 0, 2.2), (1, 0.3, 1, 0.5, 3.1), (1, 0.6, 1, 1, 4.7), (1, 1, 1, 0, 6.2), (1, 1, 1, -1, 8.9), (1, 1, 0, -0.5, 10.3), (0.4, 0, 1, 0, 12.0)))
AUDIT_GROUPS = ({"name": "Sprung", "poses": SWEEP},)
AUDIT_ALLOW = ()

VIEWS = (
    ("vorne", (4.6, 2.9, 6.0), (0.0, 1.55, 0.0), 40, (0.9, 0, 2.7, 200)),
    ("hinten", (-5.2, 3.4, -5.4), (0.0, 1.6, -0.2), 40, (-1.4, 0, -2.5, 20)),
    ("links", (-6.6, 2.0, 1.4), (0.0, 1.6, -0.2), 40, None),
    ("dach", (2.6, 7.4, 3.6), (0.0, 2.0, -0.2), 44, None),
    ("pylon", (-0.3, 1.8, 1.7), (1.55, 1.4, -0.45), 50, None),
    ("halo", (1.4, 1.7, 2.4), (0.0, 3.0, -0.1), 50, None),
    ("pult", (0.6, 1.9, 3.1), (1.3, 1.0, 1.45), 46, None),
    ("fern", (8.0, 5.0, 11.5), (0.0, 1.5, 0.0), 30, None),
)
WORK = {"always": 1, "power": 1, "working": 1, "door": 1, "swing": 0.8}
WORK_SECONDS = 2.4
WORK_VIEWS = (
    ("vorne", (4.6, 2.9, 6.0), (0.0, 1.55, 0.0), 40, (0.0, 0.3, 0.0, 180)),
    ("halo", (1.4, 1.7, 2.6), (0.0, 2.8, -0.1), 52, None),
    ("hinten", (-5.2, 3.4, -5.4), (0.0, 1.6, -0.2), 40, None),
    ("pylon", (-0.3, 1.8, 1.7), (1.55, 1.5, -0.45), 52, None),
)


# ------------------------------------------------------------------ pad
def rim_tile(f, outer, r0, a0, a1, w0, w1, color, lv):
    """Tile between the round well and the cut-cornered edge."""
    corners = [math.degrees(math.atan2(v, u)) % 360 for u, v in outer]
    n = max(1, round((a1 - a0) / (9.0 * (1, 2, 3)[f.lod])))
    turn = [a0 + (a1 - a0) * k / n for k in range(n + 1)]
    turn += [c + o for c in corners for o in (0, 360) if a0 + 1.0 < c + o < a1 - 1.0]
    turn = sorted(turn)
    keep = [turn[0]]
    for a in turn[1:]:
        if a - keep[-1] > 0.8:
            keep.append(a)
        elif min(abs((a - c) % 360) for c in corners) < 1e-6:
            keep[-1] = a
    far = [ray(outer, (0, 0), math.radians(a)) for a in keep]
    f.strip(far + [(r0 * math.cos(math.radians(a)), r0 * math.sin(math.radians(a))) for a in reversed(keep)], w0, w1, color, lv=lv)


def pad(r):
    p = r.part("Plattform")
    f, b = plan(p), Form(p)
    f.plate(OCT, 0.0, 0.11, "graphite", 0.012, lv=2)
    f.pierced(inset(OCT, 0.035), (0, 0), WELL, 0.10, 0.262, "hull_dark", 48, lv=2)
    f.pierced(OCT, (0, 0), WELL + 0.015, 0.25, 0.289, "graphite", 48, 0.008, lv=2)
    seams = (3, 28, 69, 111, 127, 153, 177, 205, 248, 292, 335, 363)
    for k, (a0, a1) in enumerate(zip(seams, seams[1:])):
        rim_tile(f, inset(OCT, 0.05), 1.512, a0 + 0.35, a1 - 0.35, 0.27, TOP, "floor" if k % 2 else "floor_light", 1)
    for a in seams[:-1]:                    # fixings of the tiles
        for d in (-2.6, 2.6):
            u, v = ray(inset(OCT, 0.095), (0, 0), math.radians(a + d))
            A.bolts(b, [(u, TOP, v)], Y, 0.012)
    # side walls: panels, light lines, corner bumpers
    for k in range(4):
        g = Form(p, Matrix.Rotation(math.radians(90 * k), 4, 'Y') @ bone_frame((0, 0, 1.765), X, Y, Z))
        if k != 0:                          # k = 0 is the front with its step
            # behind: light line between two louvres; at the sides the pylon covers the middle of the rear half
            for u0, u1 in {1: ((1.02, 1.36),), 2: ((-1.36, -0.76), (0.76, 1.36)), 3: ((-1.36, -1.02),)}[k]:
                g.vent((u0, u1), (0.125, 0.235), (-0.01, 0.026), 2)
            g.glow({1: (-1.24, -0.10), 2: (-0.60, 0.60), 3: (0.10, 1.24)}[k], (0.17, 0.195), (-0.01, 0.018), lv=1)
        else:
            for s in (-1, 1):
                g.glow((min(s * 0.72, s * 0.86), max(s * 0.72, s * 0.86)), (0.17, 0.195), (-0.01, 0.018), lv=0)
        c = Form(p, Matrix.Rotation(math.radians(45 + 90 * k), 4, 'Y') @ bone_frame((0, 0, 3.24 / math.sqrt(2)), X, Y, Z))
        if k != 0:                          # the console stands on the front right corner
            c.span((-0.20, 0.20), (0.035, 0.27), (-0.06, 0.022), "safety", 0.008, lv=1)
            c.span((-0.15, 0.15), (0.085, 0.215), (0.0, 0.034), "graphite")
            A.bolts(c, [(u, 0.15, 0.022) for u in (-0.175, 0.175)], Z, 0.013)
    # well: bearing rings and the standing disc
    b.lathe((0, 0.101, 0), Y, [(1.46, 0), (1.46, 0.054)], "graphite_dark", 48, lv=0)
    b.hoop((0, 0, 0), Y, [(1.434, 0.14), (1.484, 0.14), (1.484, 0.2975), (1.434, 0.2975)], "steel", 48, lv=1)
    for r0, r1 in ((0.935, 0.972), (1.168, 1.192)):
        b.hoop((0, 0, 0), Y, [(r0, 0.14), (r1, 0.14), (r1, 0.2965), (r0, 0.2965)], "steel", 48, lv=0)
    b.lathe((0, 0.095, 0), Y, [(0.95, 0), (0.95, 0.145)], "graphite_dark", 40, lv=0)
    for k in range(8):
        f.sector((0, 0), 0.66, 0.87, 45 * k + 2.0, 45 * k + 20.5, 0.22, 0.257, "glow_cyan", 9)
    b.lathe((0, 0.09, 0), Y, [(0.575, 0), (0.575, 0.203), (0.567, 0.2115)], "graphite", 32, lv=2)
    b.hoop((0, 0, 0), Y, [(0.455, 0.27), (0.505, 0.27), (0.505, 0.3045), (0.455, 0.3045)], "glow_cyan", 40, lv=2)
    b.hoop((0, 0, 0), Y, [(0.38, 0.28), (0.40, 0.28), (0.40, 0.3035), (0.38, 0.3035)], "safety", 32)
    for s in (-1, 1):                       # where the feet go
        sole = [(0.055, -0.15), (0.075, -0.05), (0.072, 0.06), (0.05, 0.14), (0.0, 0.155), (-0.045, 0.14), (-0.055, 0.05), (-0.04, -0.05), (-0.045, -0.15), (0.0, -0.175)]
        f.plate([(s * (0.13 + u), v) for u, v in sole], 0.28, 0.3032, "glow_cyan", lv=0)
        f.plate([(s * (0.13 + u * 0.72), v * 0.86) for u, v in sole], 0.285, 0.3052, "graphite_dark", lv=0)
    # front step
    f.plate(cut_rect(-0.62, 0.62, 1.74, 1.985, 0.05, "cd"), 0.0, 0.132, "graphite", 0.008, lv=2)
    f.span((-0.57, 0.57), (1.77, 1.955), (0.12, 0.15), "floor", lv=1)
    for s in (-1, 1):
        f.span(sorted((s * 0.585, s * 0.633)), (1.78, 1.93), (0.02, 0.153), "safety", lv=1)
        f.span(sorted((s * 0.40, s * 0.46)), (1.50, 1.735), (0.28, 0.304), "safety", lv=0)
    front(p, 1.985).hazard((0, 0.068, 0.0), (1.02, 0.062, 0.014), 11, base="graphite_dark")
    for k, (c, y) in enumerate(((1.862, 0.15), (1.655, TOP), (1.555, TOP))):
        m = moving(r, f"Leitpfeil{k}", (0, y - 0.01, c), p, "Bob", Y, 0.009, "always", "running light: the arrows towards the pad come up one after the other", rate=0.6, delay=-0.33)
        plan(m).strip([(-0.26, c + 0.045), (0, c - 0.045), (0.26, c + 0.045), (0.26, c + 0.086), (0, c - 0.004), (-0.26, c + 0.086)], y - 0.024, y + 0.0035, "glow_cyan", lv=1)
    # floor rings
    m = moving(r, "Bodenring0", (0, 0.25, 0), p, "Spin", Y, 8, "power", "outer floor ring turns slowly while the pad has power")
    q, g = Form(m), plan(m)
    q.hoop((0, 0, 0), Y, [(1.202, 0.19), (1.424, 0.19), (1.424, 0.299), (1.202, 0.299)], "graphite", 48, lv=2)
    for k in range(12):
        g.sector((0, 0), 1.226, 1.402, 30 * k - 12.5, 30 * k + 12.5, 0.28, 0.3022 if k % 3 else 0.3032, "hull_dark" if k % 3 else "safety", 8.5, lv=1 if k % 3 == 0 else 0)
        g.sector((0, 0), 1.25, 1.378, 30 * k + 14.0, 30 * k + 16.0, 0.28, 0.3028, "glow_cyan", 9)
        if k % 3 == 0:
            for a in (-8, 0, 8):
                g.sector((0, 0), 1.25, 1.378, 30 * k + a - 1.6, 30 * k + a + 1.6, 0.285, 0.3052, "graphite_dark", 9)
    m = moving(r, "Bodenring1", (0, 0.25, 0), p, "Spin", Y, -90, "work", "inner floor ring races during the jump", ease=1.5)
    q, g = Form(m), plan(m)
    q.hoop((0, 0, 0), Y, [(0.982, 0.18), (1.158, 0.18), (1.158, 0.2985), (0.982, 0.2985)], "hull_shade", 48, lv=2)
    for k in range(8):
        g.sector((0, 0), 1.045, 1.095, 45 * k - 15, 45 * k + 15, 0.28, 0.3018, "glow_cyan", 7.5, lv=1)
        g.sector((0, 0), 1.005, 1.135, 45 * k + 18.5, 45 * k + 26.5, 0.28, 0.3030, "graphite", 8)
    m = moving(r, "Blendenring", (0, 0.28, 0), p, "Turn", Y, -22.5, "door", "shutter ring uncovers the light under the pad when somebody steps up", ease=2)
    q, g = Form(m), plan(m)
    for r0, r1, y in ((0.588, 0.665, 0.2985), (0.862, 0.926, 0.2978)):
        q.hoop((0, 0, 0), Y, [(r0, 0.268), (r1, 0.268), (r1, y), (r0, y)], "graphite", 40, lv=1)
    for k in range(8):
        g.sector((0, 0), 0.65, 0.875, 45 * k + 0.5, 45 * k + 22.0, 0.271, 0.2955, "hull_dark", 11, lv=1)
        g.sector((0, 0), 0.70, 0.83, 45 * k + 5.5, 45 * k + 17.0, 0.28, 0.2990, "graphite", 11)
    # guide plates around the pad
    for k, a in enumerate(PLATES):
        t = math.radians(a)
        c, s = math.cos(t), math.sin(t)
        far = min(math.hypot(*ray(inset(OCT, 0.07), (0, 0), math.radians(a + d))) for d in (-9, 0, 9))
        far = min(far, 1.84)
        m = moving(r, f"Leitblech{k}", (1.535 * c, 0.318, 1.535 * s), p, "Turn", (-s, 0, c), 42, "work", "guide plates rise around the pad and hold the field together", ease=4)
        q = Form(m, bone_frame((0, 0.300, 0), (c, 0, s), (-s, 0, c), Y))        # u outwards, v along the rim, w up
        w = 0.21
        q.plate([(1.548, -w + 0.03), (1.585, -w), (far - 0.05, -w), (far, -w + 0.05), (far, w - 0.05), (far - 0.05, w), (1.585, w), (1.548, w - 0.03)], 0.0085, 0.028, "hull", 0.004, lv=1)
        q.tube((1.535, -w + 0.026, 0.018), (1.535, w - 0.026, 0.018), 0.0125, "iron", 8)
        q.span((1.60, far - 0.055), (-w + 0.045, w - 0.045), (0.02, 0.0325), "graphite")
        q.span((far - 0.042, far - 0.012), (-w + 0.07, w - 0.07), (0.02, 0.0345), "safety")
        q.span((1.60, far - 0.06), (-w + 0.06, w - 0.06), (0.0035, 0.012), "glow_cyan")
        g = Form(p, bone_frame((0, 0.300, 0), (c, 0, s), (-s, 0, c), Y))
        for v in (-w + 0.008, w - 0.008):
            g.span((1.520, 1.545), (v - 0.007, v + 0.007), (-0.015, 0.034), "graphite_dark")
    r.anchor("Ankunft", (0, TOP, 0), p)
    return p


# ------------------------------------------------------------------ console
def desk(r):
    x, z = DESK
    p = r.part("Pult", pivot=(x, 0, z))
    b, f = Form(p), plan(p)
    f.plate(cut_rect(x - 0.36, x + 0.36, 1.22, 1.812, 0.05), 0.0, 0.345, "graphite", 0.010, lv=2)
    f.plate(cut_rect(x - 0.367, x + 0.367, 1.213, 1.819, 0.05), 0.285, 0.318, "safety", 0.0, lv=1)
    s = across(p, x)
    s.plate([(1.30, 0.33), (1.70, 0.33), (1.70, 0.80), (1.795, 0.915), (1.795, 0.965), (1.445, 1.1476), (1.27, 1.1476), (1.27, 1.02), (1.30, 0.96)], -0.29, 0.29, "hull_dark", 0.012, lv=2)
    for u0, u1 in ((-0.345, -0.28), (0.28, 0.345)):
        s.plate([(1.28, 0.335), (1.72, 0.335), (1.72, 0.78), (1.815, 0.90), (1.815, 0.985), (1.455, 1.172), (1.245, 1.172), (1.245, 1.0), (1.28, 0.94)], u0, u1, "graphite", 0.010, lv=1)
        w = (u0 - 0.006, u0 + 0.03) if u0 < 0 else (u1 - 0.03, u1 + 0.006)
        s.plate([(1.72, 0.755), (1.832, 0.893), (1.832, 0.995), (1.459, 1.189), (1.24, 1.189), (1.24, 1.158), (1.452, 1.158), (1.803, 0.976), (1.803, 0.903), (1.72, 0.80)], *w, "safety", lv=0)
    g = front(p, 1.70)
    g.plate(cut_rect(x - 0.22, x + 0.22, 0.42, 0.74, 0.04), -0.01, 0.018, "hull", 0.004, lv=1)
    g.vent((x - 0.16, x + 0.16), (0.46, 0.60), (0.005, 0.036), 3)
    g.span((x - 0.09, x + 0.09), (0.65, 0.685), (0.01, 0.027), "safety")
    A.bolts(g, [(x + a, y, 0.018) for a in (-0.19, 0.19) for y in (0.45, 0.71)], Z, 0.012)
    g.span((x - 0.26, x + 0.26), (0.375, 0.395), (-0.01, 0.010), "glow_cyan")
    for o in (across(p, x + 0.345), leftward(p, x - 0.345)):
        o.plate(cut_rect(1.36, 1.64, 0.43, 0.83, 0.05), -0.01, 0.016, "hull_dark", lv=0)
        A.bolts(o, [(u, y, 0.016) for u in (1.39, 1.61) for y in (0.47, 0.79)], Z, 0.012)
        o.span((1.45, 1.55), (0.70, 0.725), (0.01, 0.034), "graphite")
        for j in range(3):
            o.span((1.43, 1.57), (0.50 + j * 0.04, 0.518 + j * 0.04), (0.005, 0.022), "graphite_dark")
    h = rear(p, 1.30)
    h.plate(cut_rect(x - 0.2, x + 0.2, 0.44, 0.88, 0.04), -0.01, 0.016, "graphite", lv=0)
    h.vent((x - 0.13, x + 0.13), (0.50, 0.70), (0.003, 0.034), 4)
    # sloped panel: u = x, v = up the slope, w = out of it
    v = Vector((0, TILT.z, -TILT.y))
    c = Vector((x, 1.0563, 1.62))
    d = Form(p, bone_frame(c, X, v, TILT))
    d.span((-0.272, 0.272), (-0.175, 0.175), (-0.012, 0.010), "graphite_dark", lv=1)
    d.span((-0.10, 0.10), (-0.155, 0.155), (0.0, 0.016), "screen")
    for k in range(4):                      # list of destinations
        y = 0.115 - k * 0.068
        d.span((0.062, 0.085), (y - 0.014, y + 0.014), (0.01, 0.022), "glow_amber" if k == 1 else "glow_cyan")
        d.span((-0.075 + 0.03 * (k % 2), 0.05), (y - 0.008, y + 0.008), (0.01, 0.022), "glow_cyan" if k != 1 else "glow_amber")
    for k in range(3):
        d.lathe((-0.225 + k * 0.045, -0.125, 0.004), Z, [(0.015, 0), (0.015, 0.018), (0.011, 0.024)], ("glow_green", "red", "hull")[k], 8)
    # dial: turns through the list of destinations
    o = c + v * 0.045 + Vector(X) * 0.185
    d.ring((0.185, 0.045, 0), Z, 0.074, 0.088, 0.004, 0.018, "iron", 18)
    m = moving(r, "Wahlrad", tuple(o + TILT * 0.03), p, "Turn", tuple(TILT), 60, "reach", "dial turns to the next destination", ease=6)
    q = Form(m, bone_frame(o, X, v, TILT))
    q.lathe((0, 0, 0.012), Z, [(0.058, 0), (0.062, 0.006), (0.062, 0.030), (0.052, 0.038)], "safety", 16, lv=1)
    q.lathe((0, 0, 0.044), Z, [(0.030, 0), (0.030, 0.016), (0.024, 0.020)], "graphite", 12)
    q.span((-0.005, 0.005), (0.026, 0.056), (0.042, 0.0535), "graphite_dark")
    for k in range(8):
        a = math.radians(45 * k + 22.5)
        q.sub(Matrix.Rotation(a, 4, 'Z')).span((0.055, 0.0665), (-0.008, 0.008), (0.018, 0.044), "graphite")
    # lever: arms the pad when somebody steps up
    o = c + v * 0.03 - Vector(X) * 0.185
    d.span((-0.215, -0.155), (-0.06, 0.13), (0.0, 0.017), "graphite")
    m = moving(r, "Hebel", tuple(o + TILT * 0.022), p, "Turn", X, -40, "door", "lever arms the pad when somebody steps up", ease=4)
    q = Form(m, bone_frame(o, X, v, TILT))
    q.tube((-0.020, 0, 0.026), (0.020, 0, 0.026), 0.017, "iron", 10, lv=0)
    q.tube((0, 0, 0.03), (0, 0.0, 0.125), 0.009, "chrome", 8, lv=0)
    ball(Form(m), tuple(o + TILT * 0.135), 0.024, "safety", 10, lv=1)
    # globe of the destination over its projector
    gx, gy, gz = x, 1.375, 1.345
    b.lathe((gx, 1.135, gz), Y, [(0.085, 0), (0.085, 0.030), (0.07, 0.042)], "graphite", 18, lv=1)
    b.lathe((gx, 1.16, gz), Y, [(0.052, 0), (0.040, 0.034)], "glow_cyan", 14)
    m = moving(r, "Zielkugel", (gx, gy, gz), p, "Spin", Y, 30, "power", "globe shows the place at the other end")
    ball(Form(m), (gx, gy, gz), 0.10, "petrol", 16, lv=1)
    for k, (lon, lat, w) in enumerate(((10, 20, 0.05), (75, -15, 0.042), (140, 30, 0.036), (200, -5, 0.055), (285, 35, 0.04), (320, -35, 0.036))):
        a, e = math.radians(lon), math.radians(lat)
        n = Vector((math.cos(e) * math.cos(a), math.sin(e), math.cos(e) * math.sin(a)))
        Form(m).lathe(tuple(Vector((gx, gy, gz)) + n * 0.080), tuple(n), [(w, 0), (w * 0.8, 0.020), (0, 0.0235)], "leaf", 7)
    n = Vector((0.75, 0.45, 0.48)).normalized()
    Form(m).lathe(tuple(Vector((gx, gy, gz)) + n * 0.09), tuple(n), [(0.008, 0), (0.008, 0.03), (0.0, 0.05)], "glow_amber", 6)
    m = moving(r, "Zielring", (gx, gy, gz), p, "Spin", Y, -70, "power", "bearing ring runs round the globe")
    q = Form(m, Matrix.Translation((gx, gy, gz)) @ Matrix.Rotation(math.radians(20), 4, 'X'))
    q.hoop((0, 0, 0), Y, [(0.132, -0.005), (0.144, -0.005), (0.144, 0.005), (0.132, 0.005)], "glow_cyan", 24, lv=1)
    q.lathe((0.138, 0, 0), Y, [(0.0, -0.022), (0.017, 0), (0.0, 0.022)], "glow_amber", 6)
    r.anchor("Bedienpult", (x, 0, z), p)
    return p


def lamp_post(r):
    x, z = MAST
    p = r.part("Lampenmast", pivot=(x, 0.3, z))
    b, f = Form(p), plan(p)
    f.plate(cut_rect(x - 0.13, x + 0.13, z - 0.13, z + 0.13, 0.04), 0.285, 0.345, "graphite", 0.008, lv=1)
    A.bolts(b, [(x + a, 0.345, z + c) for a in (-0.09, 0.09) for c in (-0.09, 0.09)], Y, 0.014)
    f.plate(cut_rect(x - 0.05, x + 0.05, z - 0.05, z + 0.05, 0.015), 0.33, 1.44, "hull_dark", 0.0, lv=2)
    for y in (0.52, 1.36):
        f.plate(cut_rect(x - 0.062, x + 0.062, z - 0.062, z + 0.062, 0.018), y, y + 0.05, "safety", lv=1)
    status_lamp(r, p, (x, 1.70, z), 1.42)
    # charge dial, looks to the front
    g = front(p, z)
    g.plate(cut_rect(x - 0.135, x + 0.135, 0.87, 1.17, 0.045), -0.075, 0.075, "hull", 0.010, lv=1)
    g.span((x - 0.141, x + 0.141), (0.93, 0.955), (-0.081, 0.055), "graphite")
    gauge(g, (x, 1.045, 0.09), 0.082)
    g.glow((x - 0.075, x + 0.075), (0.892, 0.908), (0.06, 0.084), rim=0.010)
    m = moving(r, "Ladezeiger", (x, 1.045, z + 0.12), p, "Turn", Z, 240, "power", "charge dial climbs while the pylons charge and drops at the jump", ease=0.45,
               also=(("Turn", Z, -200, "work", {"ease": 0.8}),))
    q = Form(m, Matrix.Translation((x, 1.045, z + 0.09)) @ Matrix.Rotation(math.radians(-30), 4, 'Z'))
    q.plate([(-0.022, -0.007), (0.068, -0.002), (0.068, 0.002), (-0.022, 0.007)], 0.034, 0.041, "red")
    q.lathe((0, 0, 0.018), Z, [(0.011, 0), (0.011, 0.026), (0.007, 0.030)], "graphite", 8)
    # cable down into the pad
    b.line([(x, 1.24, z - 0.04), (x, 1.24, z - 0.09), (x, 0.70, z - 0.09), (x, 0.40, z - 0.10), (x, 0.258, z - 0.10)], 0.013, "hose", 0.05, 6)
    return p


def build(r):
    r.collider("Plattform", (0, 0.15, 0), (3.5, 0.3, 3.5))
    r.collider("Tritt", (0, 0.075, 1.87), (1.24, 0.15, 0.24))
    r.collider("Arm0", (-1.65, 1.2, -0.45), (0.5, 2.4, 0.75))
    r.collider("Arm1", (1.65, 1.2, -0.45), (0.5, 2.4, 0.75))
    r.collider("Pult", (1.3, 0.65, 1.5), (0.8, 1.3, 0.6))
    r.collider("Lampe", (-1.5, 0.95, 1.5), (0.3, 1.9, 0.3))
    pad(r)
    for i in (0, 1):
        A.claw(r, A.pylon(r, i), i)
    A.crown(r, None)
    desk(r)
    lamp_post(r)
