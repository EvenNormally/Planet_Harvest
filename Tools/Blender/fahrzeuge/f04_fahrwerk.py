"""f04 bucket wheel excavator · undercarriage: slewing pedestal on four spider arms, four steering crawler units, jacks, reel."""
from f04_werk import *  # noqa: F401,F403
from f04_werk import K, V, X, Y, Z, PLAN, SIDE, Stift, Vector, add_faces, bone_frame, joint, ladder, math, mir, octagon, railing, span, tube_line, vec

SLEW = Vector((0, 3.05, 0))                 # pivot of the superstructure (slew axis)
UNIT_X, UNIT_Z = 3.55, 3.70                 # king pins of the crawler units
STEER = 10.0                                # degrees a unit turns when the machine turns on the spot
LINKS, HALF, PITCH, SHOE, WIDTH = 12, 6, 0.36, 0.20, 1.90
RC = HALF * PITCH / math.pi                 # radius of the link centres round sprocket and idler
YC = RC + SHOE / 2                          # axle height of both
SPROCKET_R = RC - SHOE / 2
ROAD_R = 0.36
ROAD_Z = (-1.20, -0.42, 0.42, 1.20)
ROLLER_Z = (-0.85, 0.85)
ROLLER_R = 0.15
DRIVE = 3.0                                 # m/s at Speed 1 (VehicleUpgrades: BucketWheel drive 3)
SPOT = 0.62                                 # m/s of the outer tracks while the machine turns on the spot (10 deg/s)

UNITS = (("L", -1, 1), ("R", 1, 1), ("HL", -1, -1), ("HR", 1, -1))      # name, side, front (1) or rear (-1)
JACKS = {"VL": (-1, 1), "VR": (1, 1), "HL": (-1, -1), "HR": (1, -1)}
JACK_X, JACK_Z = 1.55, {1: 7.25, -1: 6.95}
JACK_DROP = 0.56
FOOT_Y = 0.57                               # sole of the raised jacks: 1 cm above the ground when pressed down
REEL = Vector((0, 1.17, -7.72))             # low enough for the lowered boom to pass over it when the superstructure looks backwards
REEL_R = 0.58


# ====================================================================== pedestal
def pedestal(r, u):
    b, plan, side = Stift(u), Stift(u, PLAN), Stift(u, SIDE)
    # chalice: narrow foot between the tracks, wide flange under the race
    b.revolve((0, 0, 0), Y, [(0, 1.02, "graphite"), (1.55, 1.02, "graphite"), (1.80, 1.22, "graphite"), (1.80, 1.95, "graphite"), (2.62, 2.50, "graphite"),
                             (2.90, 2.58, "hull_dark"), (2.90, 2.96, "hull_dark"), (2.80, 3.02, "graphite_dark"), (0, 3.02, "graphite_dark")], 40, 2,
              [(0, 1.02, "graphite"), (1.80, 1.10, "graphite"), (1.80, 1.95, "graphite"), (2.90, 2.55, "hull_dark"), (2.90, 3.00, "graphite_dark"), (0, 3.02, "graphite_dark")])
    for k in range(16 if r.lod == 0 else 0):                 # ribs of the casting between the spider arms
        a = math.radians(22.5 * k + 11.25)
        d = vec(math.cos(a), 0, math.sin(a))
        f = Stift(u, bone_frame((0, 0, 0), d, Y, d.cross(Vector(Y))))
        f.plate([(1.70, 1.45), (1.98, 1.62), (2.76, 2.44), (2.60, 2.52), (1.70, 1.90)], -0.035, 0.035, "hull_dark", 0.0, lv=0)
    # fixed ring gear of the slewing drive, light ring below it
    teeth = 72
    if r.lod == 0:
        pts = []
        for k in range(teeth):
            for da, rad in ((-0.30, 2.84), (-0.14, 2.965), (0.14, 2.965), (0.30, 2.84)):
                a = 2 * math.pi * (k + da) / teeth
                pts.append((math.cos(a) * rad, math.sin(a) * rad))
        n = len(pts)
        ins = [(x * 0.875, z * 0.875) for x, z in pts]
        verts = [(x, y, z) for y in (3.00, 3.24) for x, z in pts] + [(x, y, z) for y in (3.00, 3.24) for x, z in ins]
        faces, cols = [], []
        for i in range(n):
            j = (i + 1) % n
            faces += [(i, j, n + j, n + i), (n + i, n + j, 3 * n + j, 3 * n + i), (3 * n + i, 3 * n + j, 2 * n + j, 2 * n + i), (2 * n + i, 2 * n + j, j, i)]
            cols += ["iron"] * 4
        add_faces(u, verts, faces, cols)
    else:
        b.ring((0, 0, 0), Y, 2.50, 2.93, 3.00, 3.24, "iron", 40, lv=2)
    b.ring((0, 0, 0), Y, 2.80, 2.955, 2.69, 2.83, "safety", 56, 0.015, lv=1)
    # spider arms with the king pin heads
    for _, s, e in UNITS:
        d = vec(s * UNIT_X, 0, e * UNIT_Z).normalized()
        q = vec(-d.z, 0, d.x)
        end = vec(s * UNIT_X, 0, e * UNIT_Z).length
        secs = []
        for t, w, y0, y1 in ((1.55, 1.30, 1.72, 2.90), (2.75, 1.10, 2.36, 2.95), (end - 0.1, 0.84, 2.50, 2.92)):
            c = d * t
            secs.append([tuple(c + q * (w / 2 * k) + vec(0, y, 0)) for k, y in ((-1, y0 + 0.10), (-0.8, y0), (0.8, y0), (1, y0 + 0.10), (1, y1 - 0.10), (0.8, y1), (-0.8, y1), (-1, y1 - 0.10))])
        b.loft(secs, "hull_dark", 0.0, lv=2)
        c = vec(s * UNIT_X, 0, e * UNIT_Z)
        b.revolve(c, Y, [(0, 2.44, "graphite"), (0.60, 2.44, "graphite"), (0.66, 2.50, "graphite"), (0.66, 2.86, "safety"), (0.66, 2.92, "safety"), (0.60, 2.98, "safety"),
                         (0.46, 2.98, "graphite"), (0.42, 2.95, "graphite"), (0.20, 2.95, "iron"), (0.17, 3.03, "iron"), (0, 3.03, "iron")], 28, 2,
                  [(0, 2.44, "graphite"), (0.66, 2.44, "graphite"), (0.66, 2.98, "safety"), (0, 2.98, "safety")])
        b.bolt_ring(c + vec(0, 2.98, 0), Y, 0.53, 10, 0.04, "graphite_dark")
        # web plates on the arm, hydraulic line to the unit
        f = Stift(u, bone_frame((0, 0, 0), d, Y, q))
        for w in (-0.30, 0.30):
            f.plate([(2.92, 2.90), (4.20, 2.86), (4.20, 2.96), (3.10, 3.00), (2.92, 3.00)], w - 0.03, w + 0.03, "iron", 0.0, lv=0)
        for w in (-0.12, 0.10):
            b.hose([d * 2.70 + q * w + vec(0, 2.90, 0), d * 3.2 + q * w + vec(0, 3.015, 0), d * 4.25 + q * w + vec(0, 3.00, 0), d * 4.55 + q * w * 0.8 + vec(0, 2.85, 0)], 0.045, "hose", 0.2, 6, lv=0)
        f.lamp((3.55, 2.72, 0.50), (0.62, 0.10), "glow_amber", axis="z", lv=1)


def spine(r, u):
    """Long beam between the tracks: carries the jacks, the power pack in front and the cable reel at the rear."""
    b, side = Stift(u), Stift(u, SIDE)
    for e in (-1, 1):
        b.loft([[(-0.95, 1.12, e * 1.2), (0.95, 1.12, e * 1.2), (0.95, 2.00, e * 1.2), (-0.95, 2.00, e * 1.2)],
                [(-0.85, 1.22, e * 6.5), (0.85, 1.22, e * 6.5), (0.85, 1.90, e * 6.5), (-0.85, 1.90, e * 6.5)]], "graphite", 0.06, lv=2)
        for s in (-1, 1):               # flange strips and stiffeners of the beam
            b.bar((s * 0.90, 1.97, e * 1.9), (s * 0.80, 1.88, e * 6.4), 0.24, 0.09, "hull_dark", lv=1)
            for k in range(5):
                z = e * (2.3 + k * 0.85)
                b.box((s * (0.93 - 0.020 * k), 1.56, z), (0.10, 0.62, 0.07), "hull_dark", bevel=0, lv=0)
        # cross head with the jack housings
        z = e * JACK_Z[e]
        h0, h1 = (z - 0.36, z + 0.36) if e > 0 else (-6.96, -6.46)
        q = [(-1.30, 1.16), (1.30, 1.16), (1.62, 1.40), (1.62, 1.80), (1.30, 2.00), (-1.30, 2.00), (-1.62, 1.80), (-1.62, 1.40)]
        b.plate(q, h0, h1, "hull_dark", 0.05, lv=2)
        b.box((0, 1.56, 6.65 if e > 0 else -6.50), (1.30, 0.56, 0.80 if e > 0 else 0.60), "graphite", bevel=0.05, lv=2)
        for s in (-1, 1):
            if e > 0:
                b.lamp((s * 0.72, 1.86, h1), (0.40, 0.15), "glow_amber", axis="z")
            else:
                b.lamp((s * JACK_X, 1.80, z - 0.375), (0.26, 0.16), "glow_red", axis="-z")
            c = vec(s * JACK_X, 0, z)
            b.revolve(c, Y, [(0, 1.10, "graphite"), (0.36, 1.10, "graphite"), (0.42, 1.14, "safety"), (0.42, 1.30, "graphite"), (0.38, 1.34, "graphite"), (0.38, 1.86, "safety"),
                             (0.44, 1.90, "safety"), (0.44, 2.02, "graphite"), (0.40, 2.07, "graphite"), (0, 2.07, "graphite")], 22, 2,
                      [(0, 1.10, "graphite"), (0.42, 1.10, "graphite"), (0.42, 2.07, "graphite"), (0, 2.07, "graphite")])
            b.bolt_ring(c + vec(0, 2.07, 0), Y, 0.31, 8, 0.035, "iron")
            b.hose([(s * 1.40, 2.02, z - e * 0.14), (s * 1.30, 2.26, z - e * 0.45), (s * 0.95, 2.24, z - e * 1.0), (s * 0.62, 1.80, z - e * 1.35)], 0.045, "hose", 0.25, 6, lv=0)
    b.stripes((0, 1.42, JACK_Z[1] + 0.375), (1.70, 0.24, 0.05), 6)
    # power pack: two tanks, pump block, step plate
    for s in (-1, 1):
        b.revolve((s * 0.40, 2.26, 2.95), Z, [(0, 0.0, "hull_dark"), (0.24, 0.0, "hull_dark"), (0.33, 0.10, "hull_dark"), (0.33, 1.70, "hull_dark"), (0.24, 1.80, "hull_dark"), (0, 1.80, "hull_dark")], 16, 1)
        for z in (3.35, 4.35):
            b.ring((s * 0.40, 2.26, z), Z, 0.32, 0.355, 0, 0.10, "safety", 16, 0.0, lv=0)
    b.box((0, 2.24, 5.45), (1.10, 0.62, 0.90), "graphite", bevel=0.05, lv=2)
    b.box((0, 2.46, 5.905), (0.74, 0.12, 0.04), "glow_cyan", bevel=0, lv=1)
    for k in range(4):
        b.box((0, 2.12 + 0.075 * k, 5.905), (0.80, 0.035, 0.05), "vent", bevel=0, lv=0)
    for x in (-0.3, 0.0, 0.3):
        tube_line(b, [(x, 2.45, 5.2), (x, 2.66, 5.2), (x, 2.66, 4.9), (x * 1.2, 2.45, 4.55)], 0.04, "chrome", 0)
    b.box((0, 1.94, 6.40), (1.20, 0.07, 0.90), "iron", bevel=0, lv=1)
    # rear: cheeks of the cable reel, cable guide, trailing cable
    for s in (-1, 1):
        w = span(s, 0.80, 0.94)
        side.plate(side.out((-6.90, 1.24), (-6.90, 1.96), (REEL.z, REEL.y, 0.30)), *w, "graphite", 0.03, lv=2)
        joint(b, (s * 0.94, REEL.y, REEL.z), (s, 0, 0), 0.22, 0.07, "safety", bolts=0, lv=1)
    # the trailing cable curls to the side: it stays inside the circle of the lowered wheel
    b.hose([(0.05, REEL.y - REEL_R + 0.05, REEL.z), (0.05, 0.34, REEL.z - 0.22), (0.18, 0.085, REEL.z - 0.50), (0.62, 0.078, REEL.z - 0.66)], 0.075, "hose", 0.35, 8, lv=1)
    # cable tray on the spine
    b.box((0, 2.02, -3.6), (0.50, 0.12, 4.2), "iron", bevel=0, lv=1)
    for x in (-0.14, 0.0, 0.14):
        tube_line(b, [(x, 2.10, -1.9), (x, 2.10, -5.5), (x * 1.3, 1.72, -6.4)], 0.05, "hose", 0)


def landings(r, u):
    """Boarding steps in the gap between the front and rear units."""
    b = Stift(u)
    for s in (-1, 1):
        b.bar((s * 2.55, 2.70, 0), (s * 4.51, 2.70, 0), 0.34, 0.20, "graphite", lv=2)
        b.box((s * 3.90, 2.84, 0), (1.30, 0.10, 0.94), "hull_dark", bevel=0.02, lv=1)
        for k in range(5):
            b.box((s * (3.46 + 0.22 * k), 2.895, 0), (0.07, 0.03, 0.82), "iron", bevel=0, lv=0)
        ladder(b, (s * 4.62, 0.42, 0), (s * 4.62, 3.08, 0), 0.56, 8, across=Z)
        b.box((s * 4.60, 2.70, 0), (0.12, 0.12, 0.74), "safety", bevel=0, lv=1)
        b.bar((s * 4.60, 1.05, 0), (s * 1.70, 1.60, 0), 0.14, 0.16, "iron", lv=1)
        b.box((s * 4.60, 1.06, 0), (0.10, 0.10, 0.70), "iron", bevel=0, lv=1)
        b.lamp((s * 4.72, 2.70, 0), (0.44, 0.09), "glow_cyan", axis="x" if s > 0 else "-x", lv=0)


# ====================================================================== crawler units
def links(part, items):
    """Track shoes: a thick plate with raised grouser and a guide horn each."""
    lod = part.tool.lod
    p, t, w = PITCH, SHOE, WIDTH / 2
    prof = [(-p * 0.46, -t * 0.30), (p * 0.46, -t * 0.30), (p * 0.46, t * 0.10), (p * 0.14, t * 0.5), (-p * 0.14, t * 0.5), (-p * 0.46, t * 0.10)]
    for c, o, tg in items:
        f = Stift(part, bone_frame(c, X, o, tg))
        if lod == 0:
            f.loft([[(x, v * k - (1 - k) * t * 0.05, a) for a, v in prof] for x, k in ((-w, 0.62), (-w + 0.10, 1.0), (w - 0.10, 1.0), (w, 0.62))], "graphite", 0.0, lv=0)
            f.box((0, -t * 0.42, 0), (0.13, t * 0.44, p * 0.5), "graphite_dark", bevel=0.0, lv=0)
        else:
            f.loft([[(x, v, a) for a, v in (prof[0], prof[1], prof[3], prof[4])] for x in (-w, w)], "graphite", 0.0, lv=1)


def wheel_body(pen, c, r, w, out, n, tyre="graphite_dark", face="hull_dark", hub="safety", gap=0.16):
    """Twin wheel as one body: two rims, the gap for the guide horns between them, dished face, hub cap."""
    h, g = w / 2, gap / 2
    rows = [(0, -h, "graphite"), (r * 0.80, -h, "graphite"), (r, -h + 0.03, tyre), (r, -g, tyre), (r * 0.62, -g + 0.02, "graphite"), (r * 0.62, g - 0.02, "graphite"),
            (r, g, tyre), (r, h - 0.03, tyre), (r * 0.80, h, face), (r * 0.70, h - 0.05, face), (r * 0.42, h - 0.05, hub), (r * 0.36, h + 0.05, hub), (0, h + 0.05, hub)]
    mid = [(0, -h, "graphite"), (r, -h, tyre), (r, h, face), (r * 0.72, h, face), (r * 0.44, h - 0.05, hub), (0, h + 0.05, hub)]
    pen.revolve(c, (out, 0, 0), rows if pen.lod == 0 else mid, n, 2, [(0, -h, "graphite"), (r, -h, tyre), (r, h, face), (0, h, face)])


def unit(r, u, tag, s, e):
    c = vec(s * UNIT_X, 0, e * UNIT_Z)
    p = r.part("Raupe_" + tag, c + vec(0, 2.30, 0), u)
    r.motion("Raupe_" + tag, "turn", Y, -STEER, STEER, "crawler unit steers about its king pin: the front pair turns into the curve, the rear pair out of it",
             [("Turn", e * STEER, "Pivot")])
    b = Stift(p, V.trs(c))
    side = Stift(p, V.trs(c) @ SIDE)
    w = WIDTH / 2
    # king pin and bridge over the upper run
    b.revolve((0, 0, 0), Y, [(0, 1.95, "graphite"), (0.62, 1.95, "graphite"), (0.62, 2.10, "graphite"), (0.44, 2.22, "chrome"), (0.44, 2.415, "chrome"), (0, 2.415, "chrome")], 24, 1)
    b.box((0, 1.90, 0), (2.44, 0.24, 1.24), "hull_dark", bevel=0.05, lv=2)
    for k in (-1, 1):
        w0, w1 = span(k, w + 0.10, w + 0.24)
        # cheek plates from the bridge down to the rocking axle
        side.plate([(-0.84, 2.06), (-0.84, 1.72), (-0.30, 0.70), (0.30, 0.70), (0.84, 1.72), (0.84, 2.06), (0.70, 2.16), (-0.70, 2.16)], w0, w1, "hull" if k == s else "hull_dark", 0.04, lv=2)
        joint(b, (k * (w + 0.24), 1.10, 0), (k, 0, 0), 0.27, 0.09, "safety", bolts=6, lv=1)
        for z in (-0.52, 0.52):
            b.rivets((k * (w + 0.24), 1.94, z - 0.14), (k * (w + 0.24), 1.94, z + 0.14), 2, (k, 0, 0), 0.045)
        if k == s:
            side.plate([(-0.40, 1.52), (0.40, 1.52), (0.52, 1.74), (-0.52, 1.74)], *span(k, w + 0.20, w + 0.27), "safety", 0.0, lv=1)
    # rocking axle and centre frame between the runs, wheels turn beside it
    b.box((0, 1.10, 0), (2 * w + 0.36, 0.22, 0.30), "iron", bevel=0.0, lv=1)
    if r.lod < 2:
        side.plate([(-1.92, 0.72), (-1.30, 0.62), (1.30, 0.62), (1.92, 0.72), (1.92, 0.86), (1.30, 1.17), (-1.30, 1.17), (-1.92, 0.86)], -0.065, 0.065, "graphite", 0.0, lv=1)
        for k in ROLLER_Z:
            b.box((0, 1.15, k), (0.10, 0.12, 0.16), "graphite", bevel=0, lv=0)
    # mudguards over the upper run, on two brackets each
    for z in (-1, 1):
        side.strap([(z * 0.70, 1.80), (z * 1.95, 1.80), (z * 2.62, 1.52), (z * 2.98, 1.12)], 0.07 * z, -w - 0.06, w + 0.06, "hull_dark", 0.0, lv=2)
        side.strap([(z * 2.40, 1.70), (z * 2.70, 1.565), (z * 3.09, 1.13)], 0.06 * z, -w - 0.10, w + 0.10, "safety", 0.0, lv=2)
        for k in (-1, 1):
            b.box((k * (w + 0.08), 1.80, z * 1.30), (0.10, 0.09, 1.40), "iron", bevel=0, lv=0)
        for x in (-0.6, -0.2, 0.2, 0.6):
            b.box((x, 1.885, z * 1.35), (0.06, 0.035, 0.90), "iron", bevel=0, lv=0)
    b.lamp((s * (w + 0.24), 1.88, 0), (0.50, 0.10), "glow_cyan", axis="x" if s > 0 else "-x", lv=1)

    # wheels
    n = c + vec(0, YC, 0)
    z1, z0 = LINKS * PITCH / 2, -LINKS * PITCH / 2
    rim = math.degrees(DRIVE / RC)
    spot = math.degrees(SPOT / RC)
    turn = -s                               # + yaw = to the right: the left tracks run forward

    def rolls(name, radius, hint):
        a, q = math.degrees(DRIVE / radius), math.degrees(SPOT / radius)
        r.motion(name, "spin", X, 0, round(a), hint, [("Spin", round(a), "Speed"), ("Spin", round(turn * q), "Pivot")])

    q = r.part("Kettenrad_" + tag, n + vec(0, 0, z0), p)
    sprocket(Stift(q), n + vec(0, 0, z0), s)
    rolls("Kettenrad_" + tag, RC, f"drive sprocket, link centres run on r {RC:.2f} m, + rolls forward")
    q = r.part("Leitrad_" + tag, n + vec(0, 0, z1), p)
    wheel_body(Stift(q), n + vec(0, 0, z1), SPROCKET_R - 0.015, 1.50, s, 26)
    if r.lod == 0:
        Stift(q).bolt_ring(n + vec(s * 0.70, 0, z1), (s, 0, 0), SPROCKET_R * 0.56, 6, 0.05, "graphite_dark")
    rolls("Leitrad_" + tag, RC, f"idler, link centres run on r {RC:.2f} m, + rolls forward")
    for i, z in enumerate(ROAD_Z):
        at = c + vec(0, SHOE * 0.8 + ROAD_R + 0.01, z)
        q = r.part(f"Laufrad_{tag}{i}", at, p)
        wheel_body(Stift(q), at, ROAD_R, 1.50, s, 18)
        rolls(f"Laufrad_{tag}{i}", ROAD_R, f"road wheel r {ROAD_R:.2f} m, + rolls forward")
    for i, z in enumerate(ROLLER_Z):
        at = c + vec(0, YC + RC - SHOE * 0.3 - ROLLER_R - 0.015, z)
        q = r.part(f"Stuetzrolle_{tag}{i}", at, p)
        Stift(q).revolve(at, X, [(0, -0.62, "iron"), (ROLLER_R, -0.62, "iron"), (ROLLER_R, -0.09, "graphite"), (0.05, -0.085, "graphite"), (0.05, 0.085, "iron"), (ROLLER_R, 0.09, "iron"),
                                  (ROLLER_R, 0.62, "iron"), (0, 0.62, "iron")], 10, 0)
        rolls(f"Stuetzrolle_{tag}{i}", ROLLER_R, "carrier roller under the upper run")

    # chain in four pieces (names and pivots of the track contract in robot_kit.py)
    parts = {}
    for name, at in (("KetteUnten_", (0, -RC, z0)), ("KetteOben_", (0, RC, z0)), ("KetteVorn_", (0, 0, z1)), ("KetteHinten_", (0, 0, z0))):
        parts[name] = r.part(name + tag, n + Vector(at), p)
    if r.lod < 2:
        for name, o in (("KetteUnten_", -1), ("KetteOben_", 1)):
            links(parts[name], [(n + vec(0, o * RC, z0 + (i + 0.5) * PITCH), vec(0, o, 0), vec(0, 0, -o)) for i in range(LINKS)])
        for name, z, k in (("KetteVorn_", z1, 1), ("KetteHinten_", z0, -1)):
            rows = []
            for j in range(HALF):
                a = math.radians(-90 + (j + 0.5) * 180 / HALF)
                rows.append((n + vec(0, math.sin(a) * RC, z + math.cos(a) * k * RC), vec(0, math.sin(a), math.cos(a) * k), vec(0, math.cos(a), -math.sin(a) * k)))
            links(parts[name], rows)
    else:
        for name, o in (("KetteUnten_", -1), ("KetteOben_", 1)):
            Stift(parts[name]).box(n + vec(0, o * RC, 0), (WIDTH, SHOE, z1 - z0), "graphite", bevel=0, lv=2)
        prof = [(RC - SHOE / 2, -w), (RC + SHOE / 2, -w), (RC + SHOE / 2, w), (RC - SHOE / 2, w)]
        V.sector(parts["KetteVorn_"], n + vec(0, 0, z1), X, prof, 90, 270, "graphite", 12, lv=2)
        V.sector(parts["KetteHinten_"], n + vec(0, 0, z0), X, prof, -90, 90, "graphite", 12, lv=2)
    for name in ("KetteUnten_", "KetteOben_"):
        r.motion(name + tag, "slide", Z, -PITCH, PITCH, f"straight run of links (pitch {PITCH} m), no table row; a code scroll modulo one pitch closes seamlessly "
                 f"(lower run: - = forward drive, upper run: +)")
    for name in ("KetteVorn_", "KetteHinten_"):
        r.motion(name + tag, "turn", X, 0, 180 / HALF, f"half round of {HALF} links round the wheel centre, no table row; repeats every {180 / HALF:.0f} deg, + = forward drive")


def sprocket(pen, c, out):
    """Drive sprocket: two toothed discs on a drum, planetary gear cover."""
    c, q = Vector(c), SPROCKET_R - 0.06
    pen.revolve(c, (out, 0, 0), [(0, -0.72, "graphite"), (q, -0.72, "iron"), (q, -0.10, "iron"), (q * 0.66, -0.08, "graphite"), (q * 0.66, 0.08, "iron"), (q, 0.10, "iron"), (q, 0.74, "safety"), (q * 0.86, 0.78, "safety"),
                                 (q * 0.74, 0.70, "graphite"), (q * 0.46, 0.70, "hull_dark"), (q * 0.42, 0.88, "hull_dark"), (q * 0.30, 0.92, "hull_dark"), (0, 0.92, "hull_dark")]
                if pen.lod == 0 else [(0, -0.72, "graphite"), (q, -0.72, "iron"), (q, 0.76, "safety"), (q * 0.74, 0.70, "graphite"), (0, 0.80, "hull_dark")], 28, 2,
                [(0, -0.72, "graphite"), (q, -0.72, "iron"), (q, 0.76, "safety"), (0, 0.76, "safety")])
    for k in range(12 if pen.lod < 1 else 0):
        a = 2 * math.pi * (k + 0.5) / 12
        d, t = vec(0, math.sin(a), math.cos(a)), vec(0, math.cos(a), -math.sin(a))
        for e in (-0.42, 0.42):
            f = Stift(pen.p, bone_frame(c + vec(e, 0, 0), X, d, t))
            f.loft([[(-0.10, q - 0.04, -0.075), (0.10, q - 0.04, -0.075), (0.10, q - 0.04, 0.075), (-0.10, q - 0.04, 0.075)],
                    [(-0.08, SPROCKET_R - 0.012, -0.035), (0.08, SPROCKET_R - 0.012, -0.035), (0.08, SPROCKET_R - 0.012, 0.035), (-0.08, SPROCKET_R - 0.012, 0.035)]], "iron", 0, lv=1)
    pen.bolt_ring(c + vec(out * 0.70, 0, 0), (out, 0, 0), q * 0.60, 6, 0.045, "iron")


# ====================================================================== moving parts of the undercarriage
def jacks(r, u):
    """Pads that press down while digging; raised they hang clear of the ground, pressed they stand on it, never in it."""
    for tag, (s, e) in JACKS.items():
        c = vec(s * JACK_X, 0, e * JACK_Z[e])
        p = r.part("Pratze_" + tag, c + vec(0, 0.62, 0), u)
        b = Stift(p)
        b.tube(c + vec(0, 0.86, 0), c + vec(0, 1.95, 0), 0.25, "chrome", 16, chamfer=0, open=3, lv=1)
        b.revolve(c, Y, [(0, FOOT_Y, "graphite_dark"), (0.52, FOOT_Y, "graphite_dark"), (0.58, FOOT_Y + 0.05, "graphite_dark"), (0.58, FOOT_Y + 0.13, "hull_dark"), (0.34, FOOT_Y + 0.22, "safety"),
                         (0.34, FOOT_Y + 0.36, "safety"), (0.30, FOOT_Y + 0.40, "safety"), (0, FOOT_Y + 0.40, "safety")], 24, 2,
                  [(0, FOOT_Y, "graphite_dark"), (0.58, FOOT_Y, "hull_dark"), (0.56, FOOT_Y + 0.13, "hull_dark"), (0.32, FOOT_Y + 0.40, "safety"), (0, FOOT_Y + 0.40, "safety")])
        for k in range(6 if r.lod == 0 else 0):
            a = math.pi * k / 3 + 0.2
            d = vec(math.cos(a), 0, math.sin(a))
            f = Stift(p, bone_frame(c, d, Y, d.cross(Vector(Y))))
            f.plate([(0.28, FOOT_Y + 0.12), (0.53, FOOT_Y + 0.12), (0.53, FOOT_Y + 0.17), (0.36, FOOT_Y + 0.34), (0.28, FOOT_Y + 0.34)], -0.025, 0.025, "iron", 0, lv=0)
        r.motion("Pratze_" + tag, "slide", Y, -JACK_DROP, 0, "jack: the pad presses down onto the ground while digging (1 cm above y 0, never below)", [("Slide", -JACK_DROP, "Dig")])


def reel(r, u):
    p = r.part("Kabeltrommel", REEL, u)
    b, q = Stift(p), REEL_R
    rows = [(0, -0.74, "safety"), (q * 0.55, -0.74, "safety"), (q, -0.70, "safety"), (q, -0.62, "graphite"), (q * 0.84, -0.60, "hose")]
    for k in range(6 if r.lod == 0 else 0):
        x = -0.60 + k * 0.20
        rows += [(q * 0.84, x + 0.001, "hose"), (q * 0.92, x + 0.05, "hose"), (q * 0.92, x + 0.15, "hose")]
    rows += [(q * 0.84, 0.60, "graphite"), (q, 0.62, "safety"), (q, 0.70, "safety"), (q * 0.55, 0.74, "safety"), (0, 0.74, "safety")]
    b.revolve(REEL, X, rows, 30, 2, [(0, -0.72, "safety"), (q, -0.72, "safety"), (q, -0.6, "hose"), (q * 0.86, -0.6, "hose"), (q * 0.86, 0.6, "safety"), (q, 0.6, "safety"), (q, 0.72, "safety"), (0, 0.72, "safety")])
    for e in (-1, 1):                                   # spokes on the cheeks show the turning
        for k in range(6 if r.lod == 0 else 0):
            a = math.pi * k / 3
            f = Stift(p, bone_frame(REEL + vec(e * 0.72, 0, 0), X, (0, math.sin(a), math.cos(a)), (0, math.cos(a), -math.sin(a))))
            f.box((e * 0.015, q * 0.62, 0), (0.05, q * 0.56, 0.09), "graphite", bevel=0, lv=0)
    r.motion("Kabeltrommel", "spin", X, -120, 120, "cable reel at the rear: pays out with speed, winds slowly while digging", [("Spin", -70, "Speed"), ("Spin", 8, "Dig")])


def build(r):
    u = r.part("Unterwagen", (0, 0, 0))
    pedestal(r, u)
    spine(r, u)
    landings(r, u)
    for tag, s, e in UNITS:
        unit(r, u, tag, s, e)
    jacks(r, u)
    reel(r, u)
    return u
