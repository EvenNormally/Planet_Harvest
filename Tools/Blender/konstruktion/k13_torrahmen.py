"""k13 Torrahmen (Kit_GateFrame): a wall that is nearly all opening, 3.2 x 3.4 m, for vehicles. Foot, coping and end stiles are those of the
wall. Dark jambs with orange warning stripes, an orange lintel with a light on both faces. The jambs stand 5.5 cm behind the clear line
x = +-1.6, which is the hinge axis of k14: so a leaf 9 cm thick turns by 90 degrees to both sides without touching them."""
from k_formen import (HALF, STILE, Z, along_x, back, coping, foot, front, pen, pillow, ribs, stile)

CONSTRUCTION = True
NAME = "Kit_GateFrame"
DESCRIPTION = "Torrahmen 4 x 4 m an einer Kante, Oeffnung 3,2 x 3,4 m in der Mitte, Aussenseite +z: Pfosten mit Warnstreifen, Sturz mit Licht, Angeln bei x = +-1,6."
SIZE = 4.0
LO, HI = (-2.0, -0.019, -0.15), (2.0, 3.9921, 0.15)
EXACT = {"x": (-2.0, 2.0)}
COLLIDERS = ("Links", "Rechts", "Sturz")
GLOW = True
BUDGET = (1500, 525, 120)
CLEAR = (("gate opening 3.2 x 3.4 m", (-1.599, 0.008, -0.3), (1.599, 3.399, 0.3)),)
JOINT_ALLOW = tuple(("zfight", "Kit_GateFrame", "Kit_Ramp", (x, 0.05, -3.93), 0.25, "level 2 only, end cap and flank of the ramp in x = +-2, both in the colour frame, like Kit_Wall")
                    for x in (-2.0, 2.0))
VIEWS = (
    ("aussen", (4.2, 2.9, 6.6), (0, 1.95, 0), 38, (0.1, 0, 0.6, 200)),
    ("innen", (4.2, 2.9, -6.6), (0, 1.95, 0), 38, None),
    ("pfosten", (0.4, 1.5, 2.3), (1.7, 1.0, 0), 46, None),
    ("sturz", (0.4, 2.6, 2.4), (1.2, 3.5, 0), 46, None),
)
IN, GATE, TOP = HALF - STILE, 1.6, 3.4
JAMB, DEEP = GATE + 0.055, 0.1425


def build(r):
    part = r.part("Torrahmen")
    p = pen(part)
    if r.lod == 2:
        far(p)
    else:
        near(r, p)
    for name, x in (("Links", -1.8), ("Rechts", 1.8)):
        r.collider(name, (x, 2, 0), (0.4, 4, 0.3))
    r.collider("Sturz", (0, 3.7, 0), (3.2, 0.6, 0.3))


def slant(p, f, u0, u1, v, high, lean, base, top, color, lv):
    """Warning stripe: parallelogram between u0 and u1 that rises by `lean`."""
    pillow(p, f, [(u0, v), (u1, v + lean), (u1, v + lean + high), (u0, v + high)], base, top, 0.002, color, lv=lv)


def near(r, p):
    lod = r.lod
    coping(p)
    for s in (-1, 1):
        stile(p, s)
        foot(p, *sorted((s * (JAMB + 0.012), s * HALF)))
        p.span((s * JAMB, s * (IN + 0.025)), (-0.005, TOP + 0.03), (-DEEP, DEEP), "frame_dark2", lv=1)
        p.span((s * (GATE + 0.004), s * (JAMB + 0.02)), (-0.003, 0.024), (-0.045, 0.045), "steel_mid")          # bearing of the leaf
        for f, m in ((front(p.p), s), (back(p.p), -s)):
            count = 7 if lod == 0 else 4
            step = 3.06 / count
            for i in range(count):
                u0, u1 = JAMB + 0.014, IN - 0.004
                a, b = sorted((m * u0, m * u1))
                rise = 0.12 if m > 0 else -0.12
                v = 0.24 + step * i + (0.12 if m < 0 else 0)
                slant(p, f, a, b, v, step * 0.5, rise, DEEP - 0.004, DEEP + 0.0045, "safety", 1)
    p.span((-IN - 0.03, IN + 0.03), (TOP, TOP + 0.23), (-0.1465, 0.1465), "safety", lv=1)
    p.span((-IN - 0.01, IN + 0.01), (TOP + 0.2, 3.83), (-0.108, 0.108), "frame", lv=1)
    p.span((-JAMB - 0.01, JAMB + 0.01), (-0.0015, 0.006), (-0.10, 0.10), "steel_deep")
    for f in (front(p.p), back(p.p)):
        # dark stripes at both ends of the lintel, stiffeners and a light above it
        for m in (-1, 1):
            for i in range(3 if lod == 0 else 0):
                x, w, k = 1.0 + 0.27 * i, 0.13, 0.07
                pillow(p, f, [(m * q, v) for q, v in ((x, TOP + 0.022), (x + w, TOP + 0.022), (x + w + k, TOP + 0.208), (x + k, TOP + 0.208))][::m],
                       0.142, 0.1496, 0.002, "frame_dark2")
            for x in (0.78, 1.12, 1.46):
                for d in (-0.075, 0.075) if x > 1 else ():
                    f.screw((m * (x + d), TOP + 0.315, 0.108), Z, 0.018)
                f.span((m * x - 0.025, m * x + 0.025), (TOP + 0.2, 3.82), (0.1, 0.134), "steel_mid")
        f.span((-0.62, 0.62), (TOP + 0.262, 3.785), (0.1, 0.122), "frame_dark2")
        f.span((-0.55, 0.55), (TOP + 0.292, 3.755), (0.09, 0.136), "glow_cyan", lv=1)


def far(p):
    """Level 2: two jambs and a lintel beam, all with the ribs of the wall."""
    t = 0.115
    for s in (-1, 1):
        x0, x1 = sorted((s * JAMB, s * HALF))
        along_x(p, ribs(t) + [(t, TOP), (-t, TOP)], x0, x1, "frame", lv=2)
        a, b = sorted((s * (JAMB + 0.03), s * (IN - 0.03)))
        for f, m in ((front(p.p), 1),):
            pillow(p, f, [(a, 0.3), (b, 0.3), (b, 3.2), (a, 3.2)], 0.10, 0.135, 0.004, "safety", lv=2)
    along_x(p, ribs(t, 4.0)[::-1] + [(-t, TOP), (t, TOP)], -HALF, HALF, "frame", lv=2)
    for f in (front(p.p), back(p.p)):
        pillow(p, f, [(-IN, TOP + 0.02), (IN, TOP + 0.02), (IN, TOP + 0.23), (-IN, TOP + 0.23)], 0.10, 0.1425, 0.004, "safety", lv=2)
