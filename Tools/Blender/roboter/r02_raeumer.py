"""r02 Flaechenraeumer (Machine_AreaSweeper): low, wide autonomous tracked vehicle that clears wide, shallow areas.

Style: Docs/Art/Referenzen/Referenz_Bergbau.png (light grey armour, safety orange joints, graphite chassis, cyan light).
Unity space, metres, +Z = working direction, origin on the ground in the middle between the two tracks.

Layout from front to back: milling drum (Walze) between two long arms that run OUTSIDE the tracks (Walzenarm, trunnions in
the middle of the track frames), clearing blade (Schild) between drum and tracks on two push arms, glacis with headlights and
the sensor head, engine with two roof fans, beacon tower with exhausts, open hopper with the tailgate (Klappe).

The low trunnions keep the drum travelling almost straight up and down, so blade and drum never meet inside their ranges
(drum arm -25..+15 degrees, blade -20..+10 degrees, every combination).

Track: one closed run of 34 links per side. Loop direction when driving forward (as seen from the vehicle): the bottom run
slides to -z, the top run to +z, the half rounds turn about +x. All four pieces move by the same distance d in [0, PITCH);
the link that leaves one piece covers the gap the next piece opens.
"""
import math

from mathutils import Matrix, Vector

from robot_kit import K, axis_frame, trs

NAME = "Machine_AreaSweeper"
CATEGORY = "Buildings"
DESCRIPTION = ("Flaechenraeumer: Raupenfahrzeug mit Raeumschild und Fraeswalze. Ketten laufen ueber KetteUnten/Oben (z) und "
               "KetteVorn/Hinten (x), Schild und Walzenarm kippen um x, Walze und Raeder drehen um x.")
SIZE = 3.5
CHECK = dict(tracks=True)

# ------------------------------------------------------------------ track numbers (the game uses the same values)
TRACK_PITCH = 0.16                               # metres per link
TRACK_RADIUS = 7 * TRACK_PITCH / math.pi         # pitch line of the half rounds: 7 links each
TRACK_STRAIGHT = 10 * TRACK_PITCH                # straight runs: 10 links each
WHEELS = (("Antriebsrad", TRACK_RADIUS), ("Laufrolle", 0.150), ("Laufrolle", 0.150), ("Laufrolle", 0.150),
          ("Leitrad", TRACK_RADIUS))             # Rad_{s}0..4 from rear to front with their rolling radius

GROUSER = 0.075                                  # reach of a link outside the pitch line
RAIL = 0.040                                     # reach of a link inside the pitch line (wheels roll on it)
XC = 1.010                                       # centre of a track
LINK_W = 0.500
AXLE_Y = TRACK_RADIUS + GROUSER                  # end wheel centres
AXLE_Z = TRACK_STRAIGHT / 2
ROAD_R = 0.150
ROAD_Y = GROUSER + RAIL + ROAD_R
ROAD_Z = 0.342

# ------------------------------------------------------------------ joints
BLADE = (0.0, 0.420, 0.450)                      # Schild, pitch about x: -20 (up) .. +10
DRUM_ARM = (0.0, 0.620, 0.000)                   # Walzenarm, pitch about x: -25 (up) .. +15
DRUM = (0.0, 0.350, 1.920)                       # Walze
DRUM_R = 0.338                                   # tip circle of the picks
DRUM_HALF = 1.235
TIP = (0.0, DRUM[1] - DRUM_R * math.sin(math.radians(60)), DRUM[2] + DRUM_R * math.cos(math.radians(60)))
HATCH = (0.0, 1.035, -1.245)                     # Klappe, bottom hinge: 0 closed .. -115 open (falls to the rear, becomes the chute)
EJECT = (0.0, 0.800, -1.750)                     # just behind the lip of the open tailgate (-115 degrees)
HEAD = (0.0, 1.975, 0.360)
ARM_X = 1.400                                    # plane of the drum arms and their cylinders
PUSH_X = 0.600                                   # plane of the push arms
BLADE_CYL = ((1.330, 0.690), (0.640, 1.245), 0.36, 0.520, 0.585)      # (y, z) base on the hull, eye on the blade, x, lengths
DRUM_CYL = ((1.150, -0.660), (1.105, 0.340), ARM_X, 0.660, 0.660)

SIDE = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))   # (u, v, w) -> (z = u, y = v, x = w)


# ------------------------------------------------------------------ preview poses
def _line(base, eye, pivot, degrees):
    """Angles of cylinder and rod (relative to its turned parent) when the parent of `eye` is pitched by `degrees`."""
    a = math.radians(degrees)
    dy, dz = eye[0] - pivot[1], eye[1] - pivot[2]
    y, z = pivot[1] + dy * math.cos(a) - dz * math.sin(a), pivot[2] + dy * math.sin(a) + dz * math.cos(a)
    turn = math.degrees(math.atan2(eye[0] - base[0], eye[1] - base[1]) - math.atan2(y - base[0], z - base[1]))
    return turn, turn - degrees, math.hypot(y - base[0], z - base[1])


def pose(blade, drum, hatch=0.0, head=(0.0, 0.0), spin=0.0):
    x = (1, 0, 0)
    out = {"Schild": (x, blade), "Walzenarm": (x, drum), "Walze": (x, spin), "Klappe": (x, hatch),
           "Sensorkopf": ((0, 1, 0), head[0])}
    for k, (cyl, pivot, angle) in enumerate(((BLADE_CYL, BLADE, blade), (BLADE_CYL, BLADE, blade),
                                             (DRUM_CYL, DRUM_ARM, drum), (DRUM_CYL, DRUM_ARM, drum))):
        a, b, _ = _line(cyl[0], cyl[1], pivot, angle)
        out[f"Zylinder{k}"], out[f"Stange{k}"] = (x, a), (x, b)
    return out


POSES = {
    "fahrt": pose(-20.0, -25.0, 0.0, (25.0, 0.0)),
    "arbeit": pose(8.0, 12.0, 0.0, (-20.0, 0.0), 20.0),
    "entladen": pose(0.0, -10.0, -115.0),
}
VIEWS = (("vorne", 215.0, 22.0), ("seite", 90.0, 4.0), ("hinten", 40.0, 38.0), ("front", 180.0, 10.0), ("oben", 160.0, 50.0))


# ------------------------------------------------------------------ small shape helpers (all pass keep through add)
THIN = (0.0, 0.030, 0.150)      # per level: shapes whose second largest extent is smaller are dropped (louvres, bars, hoses)


def put(p, geo, m, color, b=0.0, angle=45.0, seg=1, keep=False):
    """Every shape of this model goes through here: bevels only on level 0, thin shapes leave the lower levels early."""
    lod = p.tool.lod
    if lod and not keep:
        pts = [m @ Vector(v) for v in geo[0]] if m is not None else geo[0]
        if sorted(max(q[i] for q in pts) - min(q[i] for q in pts) for i in range(3))[1] < THIN[lod]:
            return
    p.add(geo, m, color, 0.0 if lod else b, angle, seg, keep)


def bx(p, pos, size, color, rot=(0, 0, 0), b=None, seg=1, m=None, keep=False):
    b = min(min(size) * 0.2, 0.012) if b is None else b
    put(p, K.geo_box(), (m if m is not None else Matrix.Identity(4)) @ trs(pos, rot, size), color, b, 45.0, seg, keep)


def cy(p, m, r, z0, z1, color, n=20, r1=None, b=0.0, seg=1, keep=False):
    put(p, K.geo_cyl_z(r, z0, z1, p._n(n), r1), m, color, b, 45.0, seg, keep)


def rg(p, m, r_in, r_out, z0, z1, color, n=24, b=0.0, seg=1, keep=False):
    put(p, K.geo_ring_z(r_in, r_out, z0, z1, p._n(n)), m, color, b, 45.0, seg, keep)


def bar(p, a, b, r, color, n=10, r1=None, bev=0.0, keep=False):
    d = Vector(b) - Vector(a)
    cy(p, axis_frame(a, d), r, 0, d.length, color, n, r1, bev, 1, keep)


def sd(p, poly_zy, x0, x1, color, b=0.008, seg=1, keep=False):
    """Plate drawn in the side view (z, y), extruded across x."""
    put(p, K.geo_prism(poly_zy, min(x0, x1), max(x0, x1)), SIDE, color, b, 45.0, seg, keep)


def fr(p, poly_xy, z0, z1, color, b=0.008, seg=1, m=None, keep=False):
    """Plate drawn in the front view (x, y), extruded along z."""
    put(p, K.geo_prism(poly_xy, min(z0, z1), max(z0, z1)), m, color, b, 45.0, seg, keep)


def stud(p, pos, axis, r, h=None, color="iron", sides=6):
    """Bolt head without underside, level 0 only: 28 triangles with a chamfer, small ones 16, four sides 10."""
    if p.tool.lod:
        return
    h = h or r * 0.75
    v, n = [], sides
    for rr, z in ((r, -0.002), (r, h * 0.6), (r * 0.72, h)) if r > 0.0125 and n == 6 else ((r, -0.002), (r * 0.88, h)):
        v += [(rr * math.cos((k + 0.5) * 2 * math.pi / n), rr * math.sin((k + 0.5) * 2 * math.pi / n), z) for k in range(n)]
    f = [(o + k, o + (k + 1) % n, o + n + (k + 1) % n, o + n + k) for o in range(0, len(v) - n, n) for k in range(n)]
    p.add((v, f + [tuple(range(len(v) - n, len(v)))]), axis_frame(pos, axis), color)


def studs(p, centre, axis, circle, count, r, color="iron", phase=0.0):
    m = axis_frame(centre, axis)
    for i in range(count):
        a = phase + 2 * math.pi * i / count
        stud(p, tuple(m @ Vector((math.cos(a) * circle, math.sin(a) * circle, 0))), axis, r, None, color)


def hose(p, points, r, color="hose", bend=0.08, n=8, steps=4, keep=False):
    """Bent round line (hoses, rails, pipes)."""
    lod = p.tool.lod
    path = K.rounded_path(points, bend, (steps, 1, 1)[lod]) if len(points) > 2 else [tuple(q) for q in points]
    if lod and not keep and r * 2 < THIN[lod]:
        return
    p.add(K.geo_sweep(path, K.circle(r, (n, max(4, n // 2), 4)[lod])), None, color, 0.0, keep=keep)


def digits(p, m, text, h, color, t=0.006):
    """Block digits (0, 2) on a plate: local x to the right, y up, z outwards; centred on m."""
    if p.tool.lod:
        return
    w, b = h * 0.56, h * 0.17
    bars = {"0": "TBLlRr", "2": "TrMlB"}
    for i, c in enumerate(text):
        x = (i - (len(text) - 1) / 2) * (w + b * 0.9)
        for k in bars[c]:
            if k in "TMB":
                put(p, K.geo_box(), m @ trs((x, {"T": 1, "M": 0, "B": -1}[k] * (h - b) / 2, t / 2), (0, 0, 0), (w, b, t)), color, keep=True)
            else:
                side, up = {"L": (-1, 1), "l": (-1, -1), "R": (1, -1), "r": (1, 1)}[k]
                put(p, K.geo_box(), m @ trs((x + side * (w - b) / 2, up * h / 4, t / 2 - 0.0008), (0, 0, 0), (b, h / 2, t)), color, keep=True)


def mat(x, y, z, pos):
    m = Matrix((Vector(x), Vector(y), Vector(z))).transposed().to_4x4()
    m.translation = Vector(pos)
    return m


def hazard(p, m, w, h, t, step=0.11, slant=1.0, colors=("hazard", "graphite_dark"), keep=False):
    """Diagonal warning stripes on a rectangle w x h in the local x-y plane of m, thickness t along local z."""
    if p.tool.lod == 2:
        p.add(K.geo_box(), m @ trs((0, 0, t / 2), (0, 0, 0), (w, h, t)), colors[0], keep=keep)
        return
    shift = h * slant
    i, x = 0, -w / 2 - shift
    while x < w / 2:
        poly = [(x, -h / 2), (x + step, -h / 2), (x + step + shift, h / 2), (x + shift, h / 2)]
        for sign, limit in ((1, -w / 2), (-1, w / 2)):
            out = []
            for k, a in enumerate(poly):
                b = poly[(k + 1) % len(poly)]
                ia, ib = (a[0] - limit) * sign >= -1e-9, (b[0] - limit) * sign >= -1e-9
                if ia:
                    out.append(a)
                if ia != ib:
                    u = (limit - a[0]) / (b[0] - a[0])
                    out.append((limit, a[1] + (b[1] - a[1]) * u))
            poly = out
            if len(poly) < 3:
                break
        if len(poly) >= 3:
            area = sum(poly[k][0] * poly[(k + 1) % len(poly)][1] - poly[(k + 1) % len(poly)][0] * poly[k][1] for k in range(len(poly)))
            if abs(area) > 1e-5:
                p.add(K.geo_prism(poly, 0, t), m, colors[i % 2], keep=True)
        x += step
        i += 1


def arm_poly(points, widths):
    """Outline (z, y) of a bent beam along the centre line `points` (z, y) with half widths, mitred at the bends."""
    left, right = [], []
    for i, (z, y) in enumerate(points):
        p = Vector((z, y))
        d0 = (p - Vector(points[i - 1])).normalized() if i else None
        d1 = (Vector(points[i + 1]) - p).normalized() if i < len(points) - 1 else None
        d0, d1 = d0 or d1, d1 or d0
        n = (Vector((-d0.y, d0.x)) + Vector((-d1.y, d1.x))).normalized()
        w = widths[i] / max(0.6, n.dot(Vector((-d0.y, d0.x))))
        left.append((z + n.x * w, y + n.y * w))
        right.append((z - n.x * w, y - n.y * w))
    return left + right[::-1]


def hub(p, pos, axis, r, width, color="safety", cap="graphite", n=24, bolts=6):
    """Chunky round joint of the reference, bolted cap on the outer face only (`axis` points outwards)."""
    a = Vector(axis).normalized()
    m = axis_frame(Vector(pos) - a * width * 0.5, a)
    cy(p, m, r, 0, width, color, n, None, r * 0.09, keep=True)
    if p.tool.lod == 2:
        return
    cy(p, m, r * 0.72, width, width + 0.012, cap, n)
    cy(p, m, r * 0.30, width + 0.012, width + 0.024, "chrome", 12, None, 0.003)
    studs(p, Vector(pos) + a * (width * 0.5 + 0.012), axis, r * 0.52, bolts, r * 0.085, "chrome")


# ------------------------------------------------------------------ crawler tracks
def link(p, m):
    """One track link. Local frame: x across, y outwards, z along the run; origin on the pitch line."""
    lod = p.tool.lod
    if lod == 2:                                 # shoe and grouser in one wedge
        p.add(K.geo_frustum((LINK_W, 0.146), (LINK_W * 0.94, 0.040), GROUSER + 0.014), m @ Matrix.Translation((0, -0.014, 0)), "graphite", keep=True)
        return
    put(p, K.geo_box(), m @ trs((0, 0.005, 0), (0, 0, 0), (LINK_W, 0.034, 0.146)), "graphite", 0.006, keep=True)
    put(p, K.geo_frustum((LINK_W * 0.985, 0.060), (LINK_W * 0.94, 0.030), GROUSER - 0.020), m @ Matrix.Translation((0, 0.020, 0)), "iron", 0.005, 30,
        1, True)
    if lod == 1:
        put(p, K.geo_box(), m @ trs((0, -0.026, 0), (0, 0, 0), (0.348, 0.028, 0.150)), "iron", keep=True)
        return
    for s in (-1, 1):                            # rails for the wheels, guide tooth between them
        bx(p, (s * 0.112, -0.026, 0), (0.124, 0.028, 0.150), "iron", b=0, m=m)
    p.add(K.geo_frustum((0.062, 0.092), (0.030, 0.040), 0.072), m @ trs((0, -0.010, 0), (180, 0, 0)), "graphite_dark")
    cy(p, m @ trs((-LINK_W / 2 - 0.010, -0.002, TRACK_PITCH / 2), (0, 90, 0)), 0.019, 0, LINK_W + 0.020, "chrome", 6)
    for sx in (-1, 1):
        for sz in (-1, 1):
            stud(p, m @ Vector((sx * 0.175, 0.022, sz * 0.051)), m.to_3x3() @ Vector((0, 1, 0)), 0.017, 0.010, "chrome", 4)


def link_frame(cx, a, cy_, cz, along=0.0):
    """Frame of a link at loop angle a (-90 deg bottom, 0 front, 90 top, 180 rear) around the wheel centre (cy_, cz)."""
    sa, ca = math.sin(a), math.cos(a)
    return mat((-1, 0, 0), (0, sa, ca), (0, ca, -sa),
               (cx, cy_ + sa * TRACK_RADIUS, cz + ca * TRACK_RADIUS + along))


def tracks(r, body, s):
    tag, cx = "L" if s < 0 else "R", s * XC
    low = r.part("KetteUnten_" + tag, (cx, AXLE_Y - TRACK_RADIUS, 0), body)
    top = r.part("KetteOben_" + tag, (cx, AXLE_Y + TRACK_RADIUS, 0), body)
    for i in range(10):
        z = -TRACK_STRAIGHT / 2 + TRACK_PITCH * (i + 0.5)
        link(low, link_frame(cx, -math.pi / 2, AXLE_Y, 0, z))
        link(top, link_frame(cx, math.pi / 2, AXLE_Y, 0, z))
    front = r.part("KetteVorn_" + tag, (cx, AXLE_Y, AXLE_Z), body)
    rear = r.part("KetteHinten_" + tag, (cx, AXLE_Y, -AXLE_Z), body)
    for i in range(7):
        a = math.pi * (i + 0.5) / 7
        link(front, link_frame(cx, a - math.pi / 2, AXLE_Y, AXLE_Z))
        link(rear, link_frame(cx, a + math.pi / 2, AXLE_Y, -AXLE_Z))
    # wheels: 0 sprocket (rear), 1..3 road wheels, 4 idler (front)
    for i, (y, z) in enumerate(((AXLE_Y, -AXLE_Z), (ROAD_Y, -ROAD_Z), (ROAD_Y, 0.0), (ROAD_Y, ROAD_Z), (AXLE_Y, AXLE_Z))):
        w = r.part(f"Rad_{tag}{i}", (cx, y, z), body)
        f = axis_frame((cx, y, z), (s, 0, 0))
        if i in (0, 4):
            end_wheel(w, f, i == 0)
        else:
            road_wheel(w, f)


def radial(f, a, r, z):
    """Frame at polar position (a, r, z) of f: local y radial, z along the axis of f."""
    return f @ Matrix.Rotation(a - math.pi / 2, 4, 'Z') @ Matrix.Translation((0, r, z))


def tyre(p, f, r_in, r, z0, z1, color, n, chamfer):
    """Ring with a chamfered outer edge on the visible side (z1)."""
    p.add(K.geo_lathe_z([(r_in, z0), (r, z0), (r, z1 - chamfer), (r - chamfer, z1), (r_in, z1)], p._n(n), closed=True), f, color, keep=True)


def end_wheel(p, f, sprocket):
    """Sprocket (gear disc, bolted drive plate) or idler (six spokes); double rim with a channel for the guide teeth."""
    rim = TRACK_RADIUS - RAIL - 0.001
    lod = p.tool.lod
    if lod == 0:
        tyre(p, f, 0.235, rim, 0.052, 0.172, "iron", 28, 0.010)
        rg(p, f, 0.235, rim, -0.172, -0.052, "iron", 18)
        cy(p, f, 0.245, -0.150, 0.095, "graphite_dark", 22)
    else:
        cy(p, f, rim, -0.172, 0.168, "iron", 24, keep=True)
        cy(p, f, 0.235, 0.168, 0.174, "graphite_dark", 20, keep=lod == 1)
    if sprocket and lod < 2:
        n, poly = 14, []
        for k in range(n):                       # valleys sit on the link pins, teeth between them
            for da, rr in ((-0.36, 0.292), (-0.17, TRACK_RADIUS - 0.022), (0.17, TRACK_RADIUS - 0.022), (0.36, 0.292)):
                a = 2 * math.pi * (k + da) / n
                poly.append((rr * math.cos(a), rr * math.sin(a)))
        p.add(K.geo_prism(poly, 0.176, 0.208), f, "chrome", keep=True)
    if sprocket:
        cy(p, f, 0.250, 0.095, 0.214, "graphite", 22, keep=True)
        for k in range(7 if lod == 0 else 0):
            cy(p, radial(f, 2 * math.pi * k / 7, 0.185, 0), 0.037, 0.205, 0.217, "graphite_dark", 8)
        studs(p, f @ Vector((0, 0, 0.214)), f.to_3x3() @ Vector((0, 0, 1)), 0.185, 7, 0.016, "chrome", math.pi / 7)
    else:
        for k in range(6 if lod < 2 else 0):
            m = radial(f, 2 * math.pi * k / 6, 0.165, 0.118)
            put(p, K.geo_frustum((0.110, 0.070), (0.064, 0.060), 0.150), m @ Matrix.Translation((0, -0.075, 0.03 if lod else 0)), "hull_dark", 0.008, 30,
                1, True)
        if lod == 0:
            rg(p, f, 0.225, 0.250, 0.10, 0.180, "graphite", 22)
    cy(p, f, 0.115, 0.09, 0.222, "safety", 20, None, 0.008, keep=True)
    cy(p, f, 0.070, 0.222, 0.234, "graphite", 14)
    studs(p, f @ Vector((0, 0, 0.222)), f.to_3x3() @ Vector((0, 0, 1)), 0.092, 6, 0.011, "chrome")


def road_wheel(p, f):
    if p.tool.lod == 0:
        tyre(p, f, 0.104, ROAD_R - 0.001, 0.052, 0.172, "graphite_dark", 20, 0.012)
        rg(p, f, 0.104, ROAD_R - 0.001, -0.172, -0.052, "graphite_dark", 14)
        cy(p, f, 0.085, -0.14, 0.060, "graphite_dark", 8)
        for k in range(5):
            cy(p, radial(f, 2 * math.pi * k / 5, 0.078, 0), 0.018, 0.136, 0.143, "graphite_dark", 6)
    else:
        cy(p, f, ROAD_R - 0.001, -0.172, 0.165, "graphite_dark", 20, keep=True)
    if p.tool.lod < 2:
        cy(p, f, 0.108, 0.060, 0.140 if p.tool.lod == 0 else 0.170, "hull_dark", 16, keep=True)
    cy(p, f, 0.050, 0.14, 0.176, "safety", 12, None, 0.005)


# ------------------------------------------------------------------ chassis: tub, track frames, skirts, mud guards
def chassis(p):
    sd(p, [(-1.14, 0.46), (-1.00, 0.30), (0.34, 0.30), (0.34, 0.90), (-1.14, 0.90)], -0.665, 0.665, "graphite", 0.018)
    sd(p, [(0.30, 0.31), (0.62, 0.31), (0.83, 0.50), (0.83, 0.90), (0.30, 0.90)], -0.490, 0.490, "graphite", 0.018)
    # belly skid and nose armour with intake for the cleared material
    bx(p, (0, 0.285, -0.18), (0.80, 0.030, 1.35), "graphite_dark")
    bx(p, (0, 0.715, 0.838), (0.80, 0.250, 0.030), "hull", b=0.008)
    bx(p, (0, 0.715, 0.852), (0.64, 0.150, 0.014), "vent", b=0.003)
    for i in range(7):
        bx(p, (-0.27 + i * 0.09, 0.715, 0.862), (0.024, 0.160, 0.022), "graphite", b=0.003)
    for s in (-1, 1):
        for y in (0.63, 0.80):
            stud(p, (s * 0.362, y, 0.853), (0, 0, 1), 0.014)
        # tow eyes
        rg(p, axis_frame((s * 0.30 - 0.02, 0.525, 0.875), (1, 0, 0)), 0.026, 0.056, 0, 0.040, "safety", 14)
        # pivot brackets of the push arms on the tub shoulder
        bx(p, (s * 0.505, BLADE[1], BLADE[2]), (0.036, 0.24, 0.26), "graphite_dark", b=0.01)
        bar(p, (s * 0.49, BLADE[1], BLADE[2]), (s * 0.700, BLADE[1], BLADE[2]), 0.045, "chrome", 14)
        bx(p, (s * 0.690, BLADE[1] + 0.02, BLADE[2] - 0.065), (0.026, 0.20, 0.27), "graphite_dark", b=0.008)
        track_frame(p, s)
        guard(p, s)
    # tail plate with warning stripes, tail lamps and drawbar
    bx(p, (0, 0.660, -1.150), (1.22, 0.330, 0.030), "hull", b=0.008)
    hazard(p, mat((-1, 0, 0), (0, 1, 0), (0, 0, -1), (0, 0.560, -1.165)), 1.14, 0.085, 0.006, 0.095)
    for s in (-1, 1):
        bx(p, (s * 0.46, 0.715, -1.170), (0.200, 0.090, 0.024), "graphite_dark", b=0.005)
        bx(p, (s * 0.46, 0.715, -1.182), (0.160, 0.052, 0.014), "glow_amber", b=0.004)
    bx(p, (0, 0.44, -1.135), (0.22, 0.12, 0.10), "graphite_dark", b=0.010)
    rg(p, axis_frame((0, 0.425, -1.205), (0, 1, 0)), 0.028, 0.065, 0, 0.032, "safety", 16)


def track_frame(p, s):
    cx = s * XC
    # roller frame between the runs, hull side beam
    bx(p, (cx, 0.560, 0), (0.46, 0.215, 0.84), "graphite_dark", b=0.015)
    bx(p, (s * 0.725, 0.530, -0.16), (0.14, 0.160, 1.20), "graphite", b=0.012)
    for z in (-ROAD_Z, 0.0, ROAD_Z):           # forked hangers of the road wheels
        fr(p, [(-0.055, 0.46), (0.055, 0.46), (0.036, 0.245), (0.0, 0.225), (-0.036, 0.245)], s * 1.206, s * 1.234, "graphite",
           0.004, m=Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, z), (0, 0, 0, 1))))
        cy(p, axis_frame((s * 1.234, ROAD_Y, z), (s, 0, 0)), 0.026, 0, 0.012, "chrome", 10)
    # final drive of the sprocket, yokes of the idler on both sides
    if p.tool.lod < 2:
        cy(p, axis_frame((s * 0.650, AXLE_Y, -AXLE_Z), (s, 0, 0)), 0.130, 0, 0.130, "graphite", 18, 0.105)
        cy(p, axis_frame((s * 0.770, AXLE_Y, -AXLE_Z), (s, 0, 0)), 0.070, 0, 0.120, "chrome", 10)
        bx(p, (s * 0.815, AXLE_Y, AXLE_Z - 0.19), (0.030, 0.085, 0.46), "graphite", b=0)
        cy(p, axis_frame((s * 0.800, AXLE_Y, AXLE_Z), (s, 0, 0)), 0.065, 0, 0.080, "graphite", 10)
    bx(p, (s * 1.262, AXLE_Y, AXLE_Z - 0.19), (0.026, 0.085, 0.44), "graphite", b=0.006)
    cy(p, axis_frame((s * 1.249, AXLE_Y, AXLE_Z), (s, 0, 0)), 0.070, 0, 0.030, "graphite", 16, None, 0.005)
    stud(p, (s * 1.279, AXLE_Y, AXLE_Z), (s, 0, 0), 0.028, 0.018, "chrome")
    # skirts: bolted armour between the runs, the trunnion of the drum arm in the middle
    for d in (-1, 1):
        sd(p, [(d * 0.155, 0.480), (d * 0.470, 0.480), (d * 0.640, 0.640), (d * 0.640, 0.750), (d * 0.155, 0.750)],
           s * 1.268, s * 1.306, "hull", 0.010, keep=True)
        bx(p, (s * 1.308, 0.700, d * 0.395), (0.010, 0.026, 0.330), "glow_cyan", b=0.003)
        for z, y in ((0.195, 0.515), (0.455, 0.515), (0.600, 0.645), (0.195, 0.725)):
            stud(p, (s * 1.306, y, d * z), (s, 0, 0), 0.013)
        bx(p, (s * 1.310, 0.585, d * 0.330), (0.010, 0.085, 0.200), "hull_shade", b=0.003)
        # hangers up to the mud guard
        bx(p, (s * 1.288, 0.865, d * 0.560), (0.030, 0.240, 0.070), "safety", b=0.006)
        stud(p, (s * 1.303, 0.790, d * 0.560), (s, 0, 0), 0.015)
        stud(p, (s * 1.303, 0.930, d * 0.560), (s, 0, 0), 0.015)
    bx(p, (s * 1.268, DRUM_ARM[1] - 0.015, 0), (0.060, 0.270, 0.320), "graphite", b=0.016)
    if p.tool.lod < 2:
        cy(p, axis_frame((s * 1.296, DRUM_ARM[1], 0), (s, 0, 0)), 0.130, 0, 0.034, "iron", 22)


def guard(p, s):
    """Mud guard as a ladder frame: wide openings between the bars show the moving links below."""
    bx(p, (s * 1.260, 1.000, -0.075), (0.090, 0.070, 1.850), "hull", b=0.014, seg=2, keep=True)
    bx(p, (s * 0.870, 1.000, -0.075), (0.180, 0.060, 1.850), "graphite", b=0.010)
    for z in (-0.96, -0.56, -0.12, 0.32, 0.81):
        bx(p, (s * 1.090, 1.000, z), (0.300, 0.046, 0.075), "graphite", b=0.008)
        stud(p, (s * 1.260, 1.035, z), (0, 1, 0), 0.015)
    for z, w in ((-0.76, 0.050), (0.565, 0.050)):
        bx(p, (s * 1.090, 1.000, z), (0.300, 0.034, w), "hull_dark", b=0.006)
    # front: sloped flap with stripes, rear: flap with rubber apron
    slope = math.hypot(0.14, 0.10)
    f = mat((1, 0, 0), (0, 0.10 / slope, -0.14 / slope), (0, 0.14 / slope, 0.10 / slope), (s * 1.045, 0.962, 0.925))
    bx(p, (0, 0, 0), (0.520, slope + 0.03, 0.036), "hull", b=0.008, m=f, keep=True)
    hazard(p, f @ Matrix.Translation((0, 0.0, 0.018)), 0.470, 0.120, 0.005, 0.075)
    g = mat((1, 0, 0), (0, 0.06 / 0.222, 0.2136 / 0.222), (0, 0.2136 / 0.222, -0.06 / 0.222), (s * 1.045, 0.975, -1.10))
    bx(p, (0, 0, 0), (0.520, 0.240, 0.036), "hull", b=0.008, m=g, keep=True)
    for i in range(5):
        bx(p, (-0.16 + i * 0.08, 0, 0.018), (0.030, 0.170, 0.006), "hull_shade", b=0, m=g)
    bx(p, (s * 1.100, 0.780, -1.245), (0.380, 0.330, 0.022), "hose", b=0.005)
    bx(p, (s * 1.100, 0.925, -1.238), (0.400, 0.050, 0.040), "safety", b=0.008)
    for i in range(4):
        stud(p, (s * (0.965 + i * 0.09), 0.925, -1.258), (0, 0, -1), 0.012)
    # work light on the guard
    bx(p, (s * 1.130, 1.105, 0.790), (0.230, 0.150, 0.130), "graphite", b=0.016)
    bx(p, (s * 1.130, 1.190, 0.800), (0.250, 0.024, 0.165), "safety", b=0.007)
    for d in (-1, 1):
        c = (s * 1.130 + d * 0.054, 1.102, 0.852)
        rg(p, axis_frame(c, (0, 0, 1)), 0.036, 0.048, 0, 0.018, "chrome", 14)
        cy(p, axis_frame(c, (0, 0, 1)), 0.037, 0, 0.011, "glow_amber", 14)
    # bracket of the drum cylinder
    y, z = DRUM_CYL[0]
    bx(p, (s * 1.180, 1.085, z), (0.300, 0.110, 0.200), "graphite", b=0.012)
    for x in (1.335, 1.465) if p.tool.lod < 2 else (1.465,):
        sd(p, [(z - 0.10, 1.000), (z + 0.10, 1.000), (z + 0.062, y + 0.045), (z, y + 0.072), (z - 0.062, y + 0.045)],
           s * (x - 0.014), s * (x + 0.014), "safety", 0.005)
    bx(p, (s * 1.390, 1.016, z), (0.180, 0.040, 0.210), "safety", b=0.006)
    bar(p, (s * 1.310, y, z), (s * 1.492, y, z), 0.030, "chrome", 12)
    for d in (0.0, 0.055):                       # hydraulic lines from the hull to the cylinder foot
        path = [(s * 0.940, 1.085, -0.330 + d), (s * 1.010, 1.120, -0.345 + d), (s * 1.130, 1.250, -0.480 + d), (s * 1.225, 1.250, -0.620 + d),
                (s * 1.235, 1.135, -0.650 + d)]
        hose(p, path, 0.016, "hose", 0.09, 6)
        bar(p, path[-1], (path[-1][0], 1.170, path[-1][2]), 0.023, "chrome", 6)
        bar(p, path[0], (s * 0.975, 1.102, -0.337 + d), 0.023, "chrome", 6)


# ------------------------------------------------------------------ upper hull
GLACIS_A, GLACIS_B = (0.840, 0.945), (0.500, 1.400)     # (z, y) lower and upper edge of the sloped front


def glacis_frame(x, t, lift=0.0):
    dz, dy = GLACIS_B[0] - GLACIS_A[0], GLACIS_B[1] - GLACIS_A[1]
    n = math.hypot(dz, dy)
    up, out = Vector((0, dy / n, dz / n)), Vector((0, -dz / n, dy / n))
    return mat((1, 0, 0), up, out, Vector((x, GLACIS_A[1] + dy * t, GLACIS_A[0] + dz * t)) + out * lift)


def hull(p):
    sd(p, [(-1.22, 0.900), (0.810, 0.900), (0.825, 0.930), (0.49, 1.385), (-0.42, 1.385), (-0.42, 0.98), (-1.22, 0.98)],
       -0.900, 0.900, "graphite_dark", 0.012, keep=True)
    # glacis armour: centre plate, two lamp plates; orange corner guards
    for x, w in ((0.0, 0.46), (-0.60, 0.66), (0.60, 0.66)):
        bx(p, (0, 0, 0), (w, 0.545, 0.044), "hull", b=0.012, seg=2, m=glacis_frame(x, 0.5, 0.012), keep=True)
    for s in (-1, 1):
        bx(p, (0, 0, 0), (0.036, 0.560, 0.060), "safety", b=0.008, m=glacis_frame(s * 0.948, 0.5, 0.010))
        m = glacis_frame(s * 0.660, 0.56, 0.034)
        bx(p, (0, 0, 0), (0.420, 0.190, 0.034), "graphite", b=0.010, m=m)
        for d in (-1, 1):
            c = m @ Matrix.Translation((d * 0.100, 0, 0.014))
            rg(p, c, 0.056, 0.076, 0, 0.032, "chrome", 18)
            cy(p, c, 0.058, 0, 0.020, "glow_amber", 18)
        bx(p, (0, 0.108, 0.022), (0.440, 0.024, 0.076), "safety", b=0.006, m=m)
        bx(p, (0, 0, 0), (0.420, 0.026, 0.012), "glow_cyan", b=0.003, m=glacis_frame(s * 0.660, 0.22, 0.036))
        for u, t in ((0.305, 0.07), (0.895, 0.07), (0.895, 0.93)):
            q = glacis_frame(s * u, t, 0.034)
            stud(p, q.translation, q.to_3x3() @ Vector((0, 0, 1)), 0.014)
        # brackets of the blade cylinders, welded to the glacis
        y, z = BLADE_CYL[0]
        for d in (-1, 1):
            x = s * BLADE_CYL[2] + d * 0.062
            sd(p, [(z - 0.135, 1.325), (z - 0.02, y + 0.050), (z + 0.035, y + 0.035), (z + 0.045, y - 0.02), (z + 0.055, 1.090)],
               x - 0.014, x + 0.014, "safety", 0.005)
        bar(p, (s * BLADE_CYL[2] - 0.088, y, z), (s * BLADE_CYL[2] + 0.088, y, z), 0.028, "chrome", 12)
    # emblem of the sweeper on the centre plate: two chevrons
    for t in (0.36, 0.50, 0.64):
        for d in (-1, 1):
            bx(p, (d * 0.052, 0, 0), (0.118, 0.034, 0.010), "safety" if t < 0.6 else "glow_cyan", rot=(0, 0, -d * 28), b=0.002,
               m=glacis_frame(0, t, 0.036))
    for s in (-1, 1):
        hull_side(p, s)
    # front deck plates with a tread pattern
    for x, w in ((0.0, 0.50), (-0.590, 0.640), (0.590, 0.640)):
        bx(p, (x, 1.398, 0.355), (w, 0.036, 0.290), "hull", b=0.010, keep=x != 0)
    for s in (-1, 1):
        for i in range(5):
            bx(p, (s * (0.36 + i * 0.075), 1.419, 0.355), (0.030, 0.008, 0.190), "hull_shade", b=0)
    engine(p)
    hopper(p)
    tower(p)


def hull_side(p, s):
    """Armour on the flank above the mud guard: lower orange band, three panels with gaps, light strip, vents, rail."""
    x0, x1 = s * 0.890, s * 0.950
    sd(p, [(-0.40, 0.945), (0.795, 0.945), (0.760, 0.995), (-0.40, 0.995)], x0, s * 0.955, "safety", 0.006)
    sd(p, [(-0.400, 1.008), (-0.020, 1.008), (-0.020, 1.385), (-0.400, 1.385)], x0, x1, "hull", 0.012, 2, keep=True)
    sd(p, [(-0.004, 1.008), (0.330, 1.008), (0.330, 1.385), (-0.004, 1.385)], x0, x1, "hull", 0.012, 2, keep=True)
    sd(p, [(0.346, 1.008), (0.760, 1.008), (0.490, 1.385), (0.346, 1.385)], x0, x1, "hull", 0.012, 2, keep=True)
    # vents
    bx(p, (s * 0.952, 1.230, -0.210), (0.012, 0.200, 0.290), "graphite_dark", b=0.004)
    for i in range(5):
        bx(p, (s * 0.958, 1.158 + i * 0.036, -0.210), (0.022, 0.014, 0.270), "hull_shade", rot=(0, 0, s * 28), b=0.002)
    # service hatch with handle
    bx(p, (s * 0.953, 1.190, 0.163), (0.014, 0.250, 0.250), "hull_shade", b=0.005)
    bar(p, (s * 0.985, 1.150, 0.090), (s * 0.985, 1.230, 0.090), 0.009, "safety", 8)
    for y in (1.150, 1.230):
        bar(p, (s * 0.955, y, 0.090), (s * 0.990, y, 0.090), 0.008, "safety", 6)
    for z in (0.055, 0.270):
        for y in (1.082, 1.298):
            stud(p, (s * 0.960, y, z), (s, 0, 0), 0.011)
    bx(p, (s * 0.952, 1.052, 0.130), (0.012, 0.026, 0.720), "glow_cyan", b=0.003)
    for z, y in ((0.385, 1.345), (0.480, 1.345), (0.385, 1.10), (-0.370, 1.350), (-0.050, 1.350)):
        stud(p, (s * 0.950, y, z), (s, 0, 0), 0.012)
    digits(p, mat((0, 0, s), (0, 1, 0), (s, 0, 0), (s * 0.950, 1.200, 0.470)), "02", 0.130, "safety")
    # hand rail along the deck
    hose(p, [(s * 0.915, 1.385, 0.440), (s * 0.915, 1.620, 0.440), (s * 0.915, 1.620, -0.370), (s * 0.915, 1.385, -0.370)], 0.018, "safety",
         0.06, 6, 3, keep=True)
    bar(p, (s * 0.915, 1.385, 0.035), (s * 0.915, 1.612, 0.035), 0.013, "safety", 8)
    for z in (0.440, 0.035, -0.370):
        cy(p, axis_frame((s * 0.915, 1.383, z), (0, 1, 0)), 0.030, 0, 0.014, "graphite", 10)
    # hoses of the blade cylinder over the edge of the deck
    xb = s * (BLADE_CYL[2] + 0.02)
    for d in (0.0, 0.05):
        hose(p, [(xb + d * s, 1.405, 0.440), (xb + d * s, 1.480, 0.500), (xb + d * s, 1.440, 0.600), (xb + d * s * 0.4, 1.365, 0.650)], 0.013, "hose", 0.06, 6)
    # deck strip below the rail and the conveying pipe from the nose to the hopper
    bx(p, (s * 0.800, 1.395, -0.085), (0.220, 0.030, 0.560), "graphite", b=0.006)
    x = s * 0.775
    hose(p, [(x, 1.36, 0.275), (x, 1.535, 0.275), (x, 1.535, -0.47)], 0.078, "graphite", 0.11, 14, 6, keep=True)
    if p.tool.lod < 2:
        cy(p, axis_frame((x, 1.405, 0.275), (0, 1, 0)), 0.108, 0, 0.034, "safety", 18, None, 0.005)
    for z in (0.11, -0.10, -0.31):
        rg(p, axis_frame((x, 1.535, z), (0, 0, -1)), 0.070, 0.094, 0, 0.044, "safety" if z == -0.10 else "iron", 16)


def engine(p):
    """Big engine block: chamfered hood, side grilles, radiator at the front, two fan shrouds on the roof."""
    z0, z1 = -0.355, 0.205
    fr(p, [(-0.640, 1.385), (0.640, 1.385), (0.640, 1.700), (0.540, 1.820), (-0.540, 1.820), (-0.640, 1.700)], z0, z1, "graphite_dark",
       0.010, keep=True)
    # hood shells with a gap in the middle, orange bow at both ends
    for a, b in ((z0 + 0.045, -0.083), (-0.067, z1 - 0.045)):
        fr(p, [(-0.655, 1.640), (-0.625, 1.640), (-0.625, 1.700), (-0.535, 1.808), (0.535, 1.808), (0.625, 1.700), (0.625, 1.640),
               (0.655, 1.640), (0.655, 1.706), (0.547, 1.836), (-0.547, 1.836), (-0.655, 1.706)], a, b, "hull", 0.006)
    for z in (z0 + 0.018, z1 - 0.018):
        fr(p, [(-0.668, 1.385), (-0.600, 1.385), (-0.600, 1.688), (-0.520, 1.780), (0.520, 1.780), (0.600, 1.688), (0.600, 1.385),
               (0.668, 1.385), (0.668, 1.712), (0.554, 1.850), (-0.554, 1.850), (-0.668, 1.712)], z - 0.024, z + 0.024, "safety", 0.008,
           keep=True)
    for s in (-1, 1):
        # flank: grille with leaning louvres
        bx(p, (s * 0.642, 1.520, -0.075), (0.016, 0.205, 0.420), "vent", b=0)
        for i in range(6):
            bx(p, (s * 0.652, 1.434 + i * 0.035, -0.075), (0.036, 0.011, 0.430), "hull_shade", rot=(0, 0, s * 32), b=0)
        # light strip on the chamfer
        bx(p, (s * 0.606, 1.776, -0.205), (0.030, 0.010, 0.190), "glow_cyan", rot=(0, 0, -s * 50.3), b=0.002)
        bx(p, (s * 0.606, 1.776, 0.058), (0.030, 0.010, 0.190), "glow_cyan", rot=(0, 0, -s * 50.3), b=0.002)
        # fan shroud with guard
        c = FAN[0] * s, 1.830, FAN[2]
        m = axis_frame(c, (0, 1, 0))
        cy(p, m, 0.205, -0.01, 0.010, "vent", 24)
        rg(p, m, 0.205, 0.242, 0, 0.075, "graphite", 24, 0.006, keep=True)
        rg(p, m, 0.215, 0.250, 0.052, 0.066, "safety", 24) if p.tool.lod < 2 else None
        for k in range(2):
            bx(p, (c[0], c[1] + 0.078, c[2]), (0.430, 0.010, 0.018), "iron", rot=(0, 45 + 90 * k, 0), b=0)
        rg(p, m, 0.112, 0.126, 0.072, 0.084, "iron", 16) if p.tool.lod == 0 else None
        cy(p, m, 0.034, 0.072, 0.090, "iron", 12)
    # radiator at the front between the bow
    bx(p, (0, 1.560, z1 + 0.004), (0.960, 0.270, 0.016), "vent", b=0)
    for i in range(6):
        bx(p, (0, 1.452 + i * 0.043, z1 + 0.018), (0.960, 0.013, 0.034), "hull_shade", rot=(32, 0, 0), b=0)
    for x in (-0.485, 0.485):
        bx(p, (x, 1.560, z1 + 0.018), (0.030, 0.290, 0.044), "hull", b=0.006)
    bx(p, (0, 1.560, z1 + 0.018), (0.024, 0.290, 0.044), "hull", b=0.006)


FAN = (0.290, 1.862, -0.075)


def fan(p, c):
    m = axis_frame(c, (0, 1, 0))
    cy(p, m, 0.058, -0.024, 0.026, "safety", 16, 0.046, 0.006)
    for k in range(7):
        f = radial(m, 2 * math.pi * k / 7, 0.122, 0) @ Matrix.Rotation(math.radians(30), 4, 'Y')
        p.add(K.geo_frustum((0.050, 0.008), (0.092, 0.008), 0.146), f @ Matrix.Translation((0, -0.073, 0)), "hull_dark", keep=p.tool.lod < 2)


HOP_Z0, HOP_Z1 = -1.225, -0.440                  # rear and front of the hopper
HOP_B, HOP_T = (0.800, 0.965), (1.045, 1.590)    # (x, y) outer side wall at the bottom and at the rim


def hop_x(y):
    return HOP_B[0] + (HOP_T[0] - HOP_B[0]) * (y - HOP_B[1]) / (HOP_T[1] - HOP_B[1])


def hopper(p):
    """Open hopper with flared, ribbed walls, dark wear lining, sloped floor and an orange rim."""
    t = 0.045
    for s in (-1, 1):
        wall = [(s * HOP_B[0], HOP_B[1]), (s * HOP_T[0], HOP_T[1]), (s * (HOP_T[0] - t), HOP_T[1]), (s * (HOP_B[0] - t), HOP_B[1])]
        fr(p, wall, HOP_Z0, HOP_Z1, "hull", 0.006, keep=True)
        lining = [(x - s * 0.047, y) for x, y in (wall[0], wall[1], (wall[1][0] - s * 0.010, wall[1][1]), (wall[0][0] - s * 0.010, wall[0][1]))]
        fr(p, lining, HOP_Z0 + 0.03, HOP_Z1 - 0.03, "graphite", 0)
        for k in range(4 if p.tool.lod == 0 else 0):   # wear strips inside
            z = HOP_Z0 + 0.14 + k * 0.17
            rib = [(x - s * 0.057, y) for x, y in ((s * hop_x(1.10), 1.10), (s * hop_x(1.56), 1.56),
                                                   (s * (hop_x(1.56) - 0.016), 1.56), (s * (hop_x(1.10) - 0.016), 1.10))]
            fr(p, rib, z - 0.018, z + 0.018, "iron", 0)
        for k in range(4 if p.tool.lod < 2 else 0):    # ribs outside
            z = HOP_Z0 + 0.030 + k * 0.2415
            rib = [(s * (hop_x(0.99) - 0.005), 0.99), (s * (hop_x(1.57) - 0.005), 1.57), (s * (hop_x(1.57) + 0.034), 1.57),
                   (s * (hop_x(1.12) + 0.040), 1.12), (s * (hop_x(0.99) + 0.010), 0.99)]
            fr(p, rib, z - 0.026, z + 0.026, "hull_dark", 0.006)
        ang = math.degrees(math.atan2(HOP_T[0] - HOP_B[0], HOP_T[1] - HOP_B[1]))
        for k in range(3):                       # panels between the ribs, light strip as fill level
            z = HOP_Z0 + 0.030 + (k + 0.5) * 0.2415
            y = 1.300
            bx(p, (s * (hop_x(y) + 0.004), y, z), (0.014, 0.330, 0.150), "hull_shade", rot=(0, 0, -s * ang), b=0.005)
            bx(p, (s * (hop_x(1.515) + 0.004), 1.515, z), (0.012, 0.030, 0.150), "glow_cyan", rot=(0, 0, -s * ang), b=0.003)
            bx(p, (s * (hop_x(1.06) + 0.004), 1.060, z), (0.012, 0.040, 0.150), "safety", rot=(0, 0, -s * ang), b=0.004)
            for d in (-1, 1):
                stud(p, (s * (hop_x(1.43) + 0.010), 1.430, z + d * 0.055), (s, -0.39, 0), 0.010)
    # front wall and floor
    fr(p, [(-hop_x(0.98), 0.98), (hop_x(0.98), 0.98), (hop_x(1.59), 1.59), (-hop_x(1.59), 1.59)], HOP_Z1 - 0.045, HOP_Z1, "hull", 0.006,
       keep=True)
    fr(p, [(-hop_x(1.0) + 0.05, 1.0), (hop_x(1.0) - 0.05, 1.0), (hop_x(1.58) - 0.05, 1.58), (-hop_x(1.58) + 0.05, 1.58)],
       HOP_Z1 - 0.055, HOP_Z1 - 0.040, "graphite", 0)
    sd(p, [(HOP_Z0 + 0.01, 0.965), (HOP_Z0 + 0.01, 1.030), (HOP_Z1 - 0.28, 1.090), (HOP_Z1 - 0.045, 1.300), (HOP_Z1 - 0.045, 0.965)],
       -0.830, 0.830, "graphite", 0)
    for x in (-0.50, -0.25, 0, 0.25, 0.50) if p.tool.lod == 0 else ():      # slide rails on the floor
        sd(p, [(HOP_Z0 + 0.02, 1.028), (HOP_Z0 + 0.02, 1.046), (HOP_Z1 - 0.28, 1.106), (HOP_Z1 - 0.06, 1.305), (HOP_Z1 - 0.05, 1.28),
               (HOP_Z1 - 0.27, 1.086)], x - 0.018, x + 0.018, "iron", 0)
    for s in (-1, 1):                            # pipes end in the front wall
        rg(p, axis_frame((s * 0.775, 1.500, HOP_Z1 - 0.055), (0, 0, -1)), 0.050, 0.082, 0, 0.030, "iron", 16)
        cy(p, axis_frame((s * 0.775, 1.500, HOP_Z1 - 0.055), (0, 0, -1)), 0.052, 0, 0.004, "vent", 14)
    # rear wall beside and above the tailgate
    for s in (-1, 1):
        fr(p, [(s * 0.585, 0.965), (s * hop_x(0.965), 0.965), (s * hop_x(1.59), 1.59), (s * 0.585, 1.59)], HOP_Z0 - 0.035, HOP_Z0 + 0.010, "hull",
           0.008, keep=True)
        bx(p, (s * 0.600, 1.270, HOP_Z0 - 0.042), (0.036, 0.600, 0.030), "safety", b=0.006)
        back = mat((1, 0, 0), (0, 1, 0), (0, 0, -1), (s * 0.790, 1.290, HOP_Z0 - 0.035))
        fr(p, [(s * 0.660, 1.070), (s * 0.790, 1.070), (s * 0.935, 1.440), (s * 0.660, 1.440)], HOP_Z0 - 0.045, HOP_Z0 - 0.030, "hull_shade", 0.004)
        bx(p, (s * 0.800, 1.512, HOP_Z0 - 0.040), (0.250, 0.030, 0.014), "glow_cyan", b=0.003)
        if s < 0:
            digits(p, back @ Matrix.Translation((0, 0, 0.009)), "02", 0.170, "safety")
        for u, v in ((0.680, 1.092), (0.680, 1.418), (0.905, 1.418), (0.770, 1.092)):
            stud(p, (s * u, v, HOP_Z0 - 0.045), (0, 0, -1), 0.011)
        # hinge and latch of the tailgate
        for d in (0.40, 0.14):
            rg(p, axis_frame((s * d - 0.030, HATCH[1], HATCH[2] - 0.022), (1, 0, 0)), 0.010, 0.034, 0, 0.060, "graphite", 12)
            bx(p, (s * d, HATCH[1] - 0.040, HATCH[2] + 0.002), (0.060, 0.070, 0.030), "graphite", b=0.004)
        bx(p, (s * 0.640, 1.480, HOP_Z0 - 0.055), (0.060, 0.090, 0.045), "graphite", b=0.008)
    bx(p, (0, 0.955, HOP_Z0 - 0.010), (1.600, 0.060, 0.060), "graphite", b=0.010)
    # rim
    zc, zl = (HOP_Z0 + HOP_Z1) / 2 - 0.018, HOP_Z1 - HOP_Z0 + 0.065
    for s in (-1, 1):
        bx(p, (s * 1.030, 1.615, zc), (0.110, 0.062, zl), "safety", b=0.016, seg=2, keep=True)
        bx(p, (0, 1.615, HOP_Z0 - 0.018 if s < 0 else HOP_Z1 - 0.020), (2.00, 0.060, 0.072), "safety", b=0.014, seg=2, keep=True)
        for z in (HOP_Z0 + 0.04, HOP_Z1 - 0.07):
            bx(p, (s * 1.030, 1.618, z), (0.128, 0.076, 0.110), "graphite", b=0.012)
            stud(p, (s * 1.030, 1.656, z), (0, 1, 0), 0.020)
    ladder(p)


def ladder(p):
    """Service ladder at the right rear corner, from the bumper up to the rim of the hopper."""
    x, z = 0.795, -1.318
    for d in (-1, 1):
        hose(p, [(x + d * 0.110, 1.700, -1.215), (x + d * 0.110, 1.700, z), (x + d * 0.110, 0.470, z)], 0.017, "safety", 0.05, 8, 3, keep=True)
        bar(p, (x + d * 0.110, 1.640, -1.215), (x + d * 0.110, 1.700, -1.215), 0.016, "safety", 8)
        for y in (1.160, 1.440):
            bar(p, (x + d * 0.110, y, z), (x + d * 0.110, y, -1.245), 0.013, "graphite", 8)
    bar(p, (x - 0.110, 0.600, z), (0.585, 0.600, -1.150), 0.016, "graphite", 8)
    for i in range(6):
        bar(p, (x - 0.110, 0.540 + i * 0.195, z), (x + 0.110, 0.540 + i * 0.195, z), 0.016, "iron", 8)


def hatch(p):
    """Tailgate with ribs, warning band and latch pins; hinge at the bottom."""
    z = HATCH[2]
    bx(p, (0, 1.300, z), (1.130, 0.500, 0.034), "hull", b=0.010, keep=True)
    bx(p, (0, 1.300, z + 0.020), (1.060, 0.450, 0.012), "graphite", b=0)
    for x in (-0.40, -0.14, 0.14, 0.40):
        bx(p, (x, 1.270, z - 0.028), (0.052, 0.440, 0.030), "safety", b=0.008)
        cy(p, axis_frame((x - 0.026, HATCH[1], z - 0.022), (1, 0, 0)), 0.026, 0, 0.052, "safety", 12)
    bx(p, (0, 1.515, z - 0.028), (1.100, 0.052, 0.036), "hull_dark", b=0.008)
    hazard(p, mat((-1, 0, 0), (0, 1, 0), (0, 0, -1), (0, 1.110, z - 0.017)), 1.10, 0.080, 0.008, 0.10)
    for x in (-0.27, 0.0, 0.27) if p.tool.lod < 2 else ():
        bx(p, (x, 1.320, z - 0.020), (0.150, 0.240, 0.012), "hull_shade", b=0.004)
    bx(p, (0, 1.320, z - 0.028), (0.100, 0.030, 0.010), "glow_cyan", b=0.003)
    for s in (-1, 1):
        bx(p, (s * 0.530, 1.480, z - 0.038), (0.070, 0.050, 0.030), "chrome", b=0.006)
    for x in (-0.40, -0.20, 0, 0.20, 0.40):      # slide rails inside, they carry the material when the gate is open
        bx(p, (x, 1.295, z + 0.028), (0.034, 0.420, 0.012), "iron", b=0)


def tower(p):
    """Beacon tower between engine and hopper with the two exhaust stacks."""
    z = -0.400
    for s in (-1, 1):
        bar(p, (s * 0.300, 1.39, z), (s * 0.120, 2.200, z), 0.026, "hull_dark", 10, keep=True)
        cy(p, axis_frame((s * 0.300, 1.385, z), (0, 1, 0)), 0.055, 0, 0.03, "graphite", 12)
        x = s * 0.470
        bar(p, (x, 1.38, z), (x, 2.060, z), 0.042, "iron", 14, keep=True)
        rg(p, axis_frame((x, 1.850, z), (0, 1, 0)), 0.046, 0.064, 0, 0.170, "graphite", 16, 0.004)
        for k in range(8):
            a = 2 * math.pi * k / 8
            bx(p, (x + math.cos(a) * 0.063, 1.935, z + math.sin(a) * 0.063), (0.007, 0.110, 0.016), "vent", rot=(0, -math.degrees(a), 0), b=0)
        hose(p, [(x, 2.050, z), (x, 2.140, z), (x + s * 0.035, 2.200, z - 0.075)], 0.050, "chrome", 0.06, 12, 3, keep=True)
        d = Vector((s * 0.035, 0.060, -0.075)).normalized()
        cy(p, axis_frame(Vector((x + s * 0.035, 2.200, z - 0.075)) - d * 0.004, d), 0.040, 0, 0.006, "vent", 12)
    for y, w in ((1.70, 0.230), (1.95, 0.175)):
        bar(p, (-w, y, z), (w, y, z), 0.016, "hull_dark", 8)
    bar(p, (-0.225, 1.715, z), (0.165, 1.945, z), 0.012, "safety", 8)
    bx(p, (0, 2.205, z), (0.300, 0.036, 0.190), "graphite", b=0.010, keep=True)
    cy(p, axis_frame((0, 2.222, z), (0, 1, 0)), 0.092, 0, 0.034, "safety", 20, None, 0.006)
    for k in range(4):                           # cage of the beacon
        a = math.pi / 4 + k * math.pi / 2
        x1, z1 = math.cos(a) * 0.104, math.sin(a) * 0.104
        hose(p, [(x1, 2.222, z + z1), (x1, 2.470, z + z1), (x1 * 0.2, 2.530, z + z1 * 0.2)], 0.010, "graphite_dark", 0.04, 6, 3, keep=p.tool.lod == 1)
    if p.tool.lod < 2:
        rg(p, axis_frame((0, 2.350, z), (0, 1, 0)), 0.098, 0.112, 0, 0.014, "graphite_dark", 18, keep=True)
        cy(p, axis_frame((0, 2.515, z), (0, 1, 0)), 0.044, 0, 0.026, "graphite_dark", 14, None, 0.005, keep=True)
    for s in (-1, 1):
        cy(p, axis_frame((s * ANT[0], 1.640, ANT[2]), (0, 1, 0)), 0.044, 0, 0.045, "graphite", 14, None, 0.005)


ANT = (0.900, 1.685, -0.460)
BEACON = (0.0, 2.256, -0.400)


def beacon(p):
    m = axis_frame(BEACON, (0, 1, 0))
    prof = [(0, 0), (0.072, 0), (0.076, 0.010), (0.076, 0.150)]
    prof += [(0.076 * math.cos(a), 0.150 + 0.070 * math.sin(a)) for a in (math.radians(25), math.radians(50), math.radians(72))] + [(0, 0.220)]
    p.add(K.geo_lathe_z(prof, p._n(20)), m, "lamp", keep=True)


def antenna(p, s):
    x, y, z = ANT[0] * s, ANT[1], ANT[2]
    m = axis_frame((x, y, z), (0, 1, 0))
    cy(p, m, 0.024, 0, 0.050, "safety", 12, 0.018)
    for k in range(4):
        rg(p, m, 0.008, 0.019 - k * 0.0015, 0.056 + k * 0.016, 0.066 + k * 0.016, "graphite_dark", 10)
    cy(p, m, 0.0085, 0.04, 1.150, "graphite_dark", 6, 0.0045, keep=True)
    cy(p, m, 0.013, 1.140, 1.175, "glow_cyan", 8)


def mast(p):
    """Short telescopic mast of the sensor head on the front deck."""
    x, _, z = HEAD
    cy(p, axis_frame((x, 1.412, z), (0, 1, 0)), 0.140, 0, 0.034, "graphite", 20, None, 0.006) if p.tool.lod < 2 else None
    studs(p, (x, 1.446, z), (0, 1, 0), 0.118, 6, 0.013, "chrome")
    cy(p, axis_frame((x, 1.440, z), (0, 1, 0)), 0.084, 0, 0.250, "hull", 18, None, 0.006, keep=True)
    for k in range(4):                           # gusset plates at the foot
        bx(p, (0, 0.055, 0.092), (0.020, 0.110, 0.050), "safety", b=0.004, m=trs((x, 1.440, z), (0, 45 + 90 * k, 0)))
    cy(p, axis_frame((x, 1.672, z), (0, 1, 0)), 0.096, 0, 0.044, "safety", 18, None, 0.007)
    cy(p, axis_frame((x, 1.700, z), (0, 1, 0)), 0.060, 0, 0.170, "chrome", 16, keep=True)
    cy(p, axis_frame((x, HEAD[1] - 0.130, z), (0, 1, 0)), 0.070, 0, 0.060, "graphite", 18, 0.092, 0.005)
    for s in (-1, 1):
        hose(p, [(s * 0.115, 1.43, z - 0.085), (s * 0.135, 1.66, z - 0.085), (s * 0.050, 1.78, z - 0.075), (s * 0.04, HEAD[1] - 0.115, z - 0.060)],
             0.013, "hose", 0.09, 6)


def sensor_head(p):
    """Friendly face: wide rounded head, dark visor with two big cyan eyes, brow, ear drums; pivot = neck joint."""
    x, y, z = HEAD
    cy(p, axis_frame((x, y - 0.066, z), (0, 1, 0)), 0.085, 0, 0.060, "safety", 20, None, 0.008)
    c = (x, y + 0.130, z + 0.010)
    p.add(K.geo_box(), trs(c, (0, 0, 0), (0.560, 0.290, 0.320)), "hull", 0.060, 45.0, 3 if p.tool.lod == 0 else 1, keep=True)
    bx(p, (x, c[1], c[2] + 0.012), (0.014, 0.300, 0.300), "hull_dark", b=0.004)
    # visor and eyes
    bx(p, (x, c[1] - 0.006, c[2] + 0.150), (0.490, 0.205, 0.060), "graphite_dark", b=0.026, seg=2, keep=True)
    for s in (-1, 1):
        e = axis_frame((x + s * 0.118, c[1] - 0.006, c[2] + 0.176), (0, 0, 1))
        rg(p, e, 0.070, 0.090, 0, 0.044, "chrome", 24, 0.004)
        cy(p, e, 0.071, 0, 0.026, "glow_cyan", 22, None, 0, keep=True)
        cy(p, e, 0.030, 0.026, 0.032, "lamp", 14)
        rg(p, e, 0.044, 0.050, 0.026, 0.030, "glass", 18)
        # brow over each eye, slightly raised to the outside
        bx(p, (x + s * 0.118, c[1] + 0.108, c[2] + 0.190), (0.220, 0.030, 0.080), "safety", rot=(0, 0, -s * 5), b=0.009)
        # ears
        m = axis_frame((x + s * 0.270, c[1], c[2] - 0.010), (s, 0, 0))
        cy(p, m, 0.098, 0, 0.034, "safety", 22, None, 0.008)
        cy(p, m, 0.064, 0.034, 0.044, "graphite", 18, None, 0.003)
        cy(p, m, 0.024, 0.044, 0.050, "glow_cyan", 12)
    # back of the head: vents, status strip, small top antenna block
    for i in range(3):
        bx(p, (x, c[1] - 0.050 + i * 0.044, c[2] - 0.160), (0.260, 0.018, 0.012), "vent", b=0)
    bx(p, (x, c[1] + 0.152, c[2] - 0.030), (0.240, 0.030, 0.150), "graphite", b=0.010)
    bx(p, (x, c[1] + 0.168, c[2] - 0.030), (0.170, 0.010, 0.030), "glow_cyan", b=0.003)


# ------------------------------------------------------------------ blade
ARC_A, ARC_B, SAG = (1.408, 0.035), (1.420, 1.005), 0.100       # (z, y) front face at the bottom and top, depth of the curve


def arc(t, off=0.0):
    """Point (z, y) of the concave front face, t = 0 bottom .. 1 top; `off` metres behind the face."""
    a, b = Vector(ARC_A), Vector(ARC_B)
    chord = (b - a)
    n = Vector((chord.y, -chord.x)).normalized()           # forward normal (z, y)
    rho = (chord.length ** 2 / 4 + SAG ** 2) / (2 * SAG)
    centre = (a + b) / 2 + n * (rho - SAG)
    half = math.asin(chord.length / 2 / rho)
    ang = -half + 2 * half * t
    u = chord.normalized()
    q = centre + (u * math.sin(ang) - n * math.cos(ang)) * (rho + off)
    return (q.x, q.y)


def arc_band(t0, t1, o0, o1, n, o1b=None):
    """Closed outline between two offsets of the front face (o1b: other rear offset at the top)."""
    o1b = o1 if o1b is None else o1b
    return [arc(t0 + (t1 - t0) * i / n, o0) for i in range(n + 1)] + \
           [arc(t1 - (t1 - t0) * i / n, o1b + (o1 - o1b) * i / n) for i in range(n + 1)]


def arc_frame(x, t, off=0.0):
    a, b = Vector(arc(max(0, t - 0.02), off)), Vector(arc(min(1, t + 0.02), off))
    d = (b - a).normalized()
    c = arc(t, off)
    return mat((1, 0, 0), (0, d.y, d.x), (0, -d.x, d.y), (x, c[1], c[0]))


def blade(p):
    lod = p.tool.lod
    n = (9, 4, 2)[lod]
    half = 1.255
    sd(p, arc_band(0, 1, 0.0, 0.046, n), -half, half, "safety_dark", 0.006 if lod == 0 else 0, keep=True)
    # front panels with gaps
    panels = (5, 5, 1)[lod]
    w = 2 * half / panels
    for i in range(panels):
        x = -half + w * (i + 0.5)
        sd(p, arc_band(0.185, 0.800, -0.012, 0.004, max(2, n - 3)), x - w / 2 + 0.010, x + w / 2 - 0.010, "safety", 0.005 if lod == 0 else 0,
           keep=True)
        for d in (-1, 1):
            for t in (0.23, 0.755):
                f = arc_frame(x + d * (w / 2 - 0.045), t, -0.012)
                stud(p, f.translation, f.to_3x3() @ Vector((0, 0, 1)), 0.014)
    # steel cutting edge: six bolted segments, pointed lower lip
    edges = (6, 6, 1)[lod]
    w = 2 * half / edges
    for i in range(edges):
        x = -half + w * (i + 0.5)
        lip = arc(0, 0.020)
        poly = [(lip[0] + 0.010, 0.012), arc(0.02, -0.026), arc(0.165, -0.020), arc(0.170, 0.010), arc(0.02, 0.060)]
        sd(p, poly, x - w / 2 + 0.005, x + w / 2 - 0.005, "chrome", 0.004 if lod == 0 else 0, keep=True)
        for d in (-1, 1):
            f = arc_frame(x + d * 0.115, 0.105, -0.023)
            stud(p, f.translation, f.to_3x3() @ Vector((0, 0, 1)), 0.020, 0.012, "iron")
    # warning band and round top edge
    hazard(p, arc_frame(0, 0.893, 0.0 if lod < 2 else -0.024), 2 * half - 0.02, 0.140, 0.012, 0.125, keep=True)
    q = arc(1.0, 0.022)
    bar(p, (-half, q[1] + 0.006, q[0]), (half, q[1] + 0.006, q[0]), 0.034, "hull", 12, keep=True)
    # side plates
    for s in (-1, 1):
        m = (2, 2, 1)[lod] * 3
        poly = [arc(i / m, 0.075) for i in range(m + 1)] + [(1.455, 1.045), (1.492, 0.960), (1.494, 0.300), (1.450, 0.030)]
        sd(p, poly, s * (half - 0.004), s * (half + 0.030), "hull", 0.006 if lod == 0 else 0, keep=True)
        xs = s * (half + 0.030)
        sd(p, [(1.424, 0.975), (1.468, 0.945), (1.474, 0.330), (1.430, 0.330)], xs, xs + s * 0.010, "safety", 0.003)
        sd(p, [(1.315, 0.800), (1.395, 0.860), (1.400, 0.400), (1.302, 0.360), (1.290, 0.560)], xs, xs + s * 0.007, "hull_shade", 0.003)
        for z, y in ((1.448, 0.900), (1.452, 0.640), (1.452, 0.380), (1.395, 0.210), (1.445, 0.255)):
            stud(p, (xs + s * (0.010 if y > 0.3 else 0), y, z), (s, 0, 0), 0.013)
        bx(p, (s * (half + 0.019), 0.090, 1.430), (0.036, 0.140, 0.080), "chrome", b=0.006)
    # back: ribs, two cross beams, brackets
    for x, d in ((0.0, 0.085), (0.21, 0.085), (0.51, 0.095), (0.69, 0.095), (0.88, 0.035), (1.10, 0.035)) if lod < 2 else ():
        for s in ((-1, 1) if x else (1,)):
            sd(p, arc_band(0.06, 0.955, 0.040, 0.046 + d, (5, 3, 2)[lod], 0.060), s * x - 0.016, s * x + 0.016, "graphite",
               0.004 if lod == 0 else 0)
    f = arc_frame(0, 0.90, 0.046)
    bx(p, (0, 0, -0.022), (2 * half, 0.085, 0.050), "graphite", b=0.010, m=f)
    f = arc_frame(0, 0.30, 0.046)
    bx(p, (0, 0, -0.030), (1.46, 0.100, 0.070), "graphite", b=0.010, m=f)
    y, z = BLADE_CYL[1]
    for s in (-1, 1):
        for d in (-1, 1):                        # eyes of the lifting rods
            x = s * BLADE_CYL[2] + d * 0.058
            b0, b1 = arc(0.52, 0.040), arc(0.74, 0.040)
            sd(p, [b0, (z - 0.018, y - 0.048), (z - 0.045, y), (z - 0.018, y + 0.045), b1], x - 0.014, x + 0.014, "safety", 0.004)
        bar(p, (s * BLADE_CYL[2] - 0.084, y, z), (s * BLADE_CYL[2] + 0.084, y, z), 0.026, "chrome", 12)
        # push arm
        x = s * PUSH_X
        line = [(BLADE[2], BLADE[1]), (0.90, 0.395), (1.315, 0.370)]
        sd(p, arm_poly(line, [0.075, 0.090, 0.080]), x - 0.058, x + 0.058, "hull", 0.012, 2, keep=True)
        sd(p, arm_poly([(0.56, 0.414), (0.90, 0.395), (1.16, 0.379)], [0.034, 0.046, 0.040]), x - s * 0.040, x + s * 0.064, "graphite", 0.004)
        hub(p, (x, BLADE[1], BLADE[2]), (s, 0, 0), 0.098, 0.130, n=18)
        bx(p, (x, 0.372, 1.272), (0.170, 0.240, 0.080), "safety", b=0.012)
    bar(p, (-0.545, 0.390, 1.060), (0.545, 0.390, 1.060), 0.042, "hull_dark", 14)
    for s in (-1, 1):
        rg(p, axis_frame((s * 0.510, 0.390, 1.060), (s, 0, 0)), 0.040, 0.062, 0, 0.034, "safety", 14)


# ------------------------------------------------------------------ drum arm and drum
ARM_LINE = [(0.0, 0.620), (0.360, 0.955), (1.330, 1.015), (1.700, 0.800), (1.920, 0.350)]


def drum_arm(p):
    lod = p.tool.lod
    for s in (-1, 1):
        x0, x1 = ARM_X - 0.065, ARM_X + 0.065
        sd(p, arm_poly(ARM_LINE, [0.120, 0.108, 0.090, 0.100, 0.125]), s * x0, s * x1, "hull", 0.014, 2, keep=True)
        # window with orange truss on the long section, like the boom of the reference
        a, b = Vector((0.500, 0.9635)), Vector((1.250, 1.010))
        sd(p, arm_poly([tuple(a), tuple(b)], [0.056, 0.048]), s * (x1 - 0.010), s * (x1 + 0.003), "graphite_dark", 0.002)
        steps = 6
        d = (b - a) / steps
        nn = Vector((-d.y, d.x)).normalized()
        for i in range(steps):
            u = a + d * i + nn * (0.046 if i % 2 else -0.046)
            v = a + d * (i + 1) + nn * (-0.046 if i % 2 else 0.046)
            sd(p, arm_poly([tuple(u), tuple(v)], [0.013, 0.013]), s * (x1 - 0.005), s * (x1 + 0.013), "safety", 0)
        # knee plate with light strip, shin plate
        sd(p, arm_poly([(1.375, 0.988), (1.665, 0.820)], [0.060, 0.064]), s * (x1 - 0.005), s * (x1 + 0.010), "safety", 0.005)
        sd(p, arm_poly([(1.440, 0.950), (1.620, 0.846)], [0.015, 0.015]), s * (x1 + 0.006), s * (x1 + 0.016), "glow_cyan", 0.002)
        for z, y in ((1.375, 1.020), (1.350, 0.960), (1.690, 0.835), (1.640, 0.790)):
            stud(p, (s * (x1 + 0.010), y, z), (s, 0, 0), 0.012)
        sd(p, arm_poly([(1.745, 0.715), (1.835, 0.525)], [0.066, 0.074]), s * (x1 - 0.005), s * (x1 + 0.010), "hull_shade", 0.005)
        for z, y in ((1.790, 0.720), (1.715, 0.690), (1.880, 0.535), (1.790, 0.505)):
            stud(p, (s * (x1 + 0.010), y, z), (s, 0, 0), 0.012)
        # rear leg: shoulder plate
        sd(p, arm_poly([(0.125, 0.737), (0.300, 0.900)], [0.072, 0.066]), s * (x1 - 0.005), s * (x1 + 0.010), "hull_shade", 0.005)
        hub(p, (s * ARM_X, DRUM_ARM[1], DRUM_ARM[2]), (s, 0, 0), 0.168, 0.140)
        # lug of the cylinder
        y, z = DRUM_CYL[1]
        for d in (-1, 1):
            x = s * ARM_X + d * 0.050
            sd(p, [(z - 0.105, 0.930), (z - 0.045, y + 0.020), (z - 0.010, y + 0.048), (z + 0.035, y + 0.035), (z + 0.165, 1.020), (z + 0.10, 0.93)],
               x - 0.014, x + 0.014, "safety", 0.005)
        bar(p, (s * (ARM_X - 0.078), y, z), (s * (ARM_X + 0.078), y, z), 0.028, "chrome", 12)
        # gear motor at the drum
        hub(p, (s * ARM_X, DRUM[1], DRUM[2]), (s, 0, 0), 0.182, 0.150)
        cy(p, axis_frame((s * 1.282, DRUM[1], DRUM[2]), (s, 0, 0)), 0.110, 0, 0.060, "iron", 22)
        # hydraulic line on the arm
        xh = s * (ARM_X - 0.020)
        pts = [(0.40, 1.085), (0.70, 1.094), (1.36, 1.130), (1.790, 0.880), (1.960, 0.520), (1.950, 0.480)]
        hose(p, [(xh, yy, zz) for zz, yy in pts], 0.016, "hose", 0.08, 8)
        for zz, yy in ((0.66, 1.080), (1.00, 1.098), (1.32, 1.114)):
            bx(p, (xh, yy, zz), (0.060, 0.036, 0.036), "iron", b=0.005)
    # tie beam behind the top of the drum with spray nozzles against dust
    y, z = 0.672, 1.652
    m = trs((0, y, z), (-40, 0, 0))
    bx(p, (0, 0, 0), (2.680, 0.066, 0.066), "graphite", b=0.012, m=m, keep=True)
    for s in (-1, 1):
        sd(p, [(1.600, 0.640), (1.660, 0.600), (1.800, 0.640), (1.720, 0.800)], s * 1.300, s * 1.345, "safety", 0.008)
        bx(p, (s * 1.180, 0, 0), (0.120, 0.078, 0.078), "safety", b=0.010, m=m)
    for i in range(7):
        x = (i - 3) * 0.34
        bx(p, (x, 0.006, 0.036), (0.052, 0.040, 0.020), "hull_dark", b=0.004, m=m)
        cy(p, m @ Matrix.Translation((x, 0.006, 0.044)), 0.016, 0, 0.026, "glow_cyan", 8, 0.010)


def flight(p, x0, x1, a0, turn, r0, r1, width, n, color):
    """Raised helical ridge on the drum: radial walls, top `width` metres wide along x."""
    v, f = [], []
    for i in range(n + 1):
        t = i / n
        a, x = a0 + turn * t, x0 + (x1 - x0) * t
        for r, d in ((r0, -0.5), (r1, -0.42), (r1, 0.42), (r0, 0.5)):
            v.append((x + d * width, DRUM[1] + math.sin(a) * r, DRUM[2] + math.cos(a) * r))
    for i in range(n):
        for k in range(3):
            f.append((i * 4 + k, i * 4 + k + 1, i * 4 + k + 5, i * 4 + k + 4))
    f += [(0, 1, 2, 3), tuple(n * 4 + k for k in (3, 2, 1, 0))]
    p.add((v, f), None, color, keep=True)


def pick(p, x, a, r=0.250, lean=0.0):
    """Carbide pick in its holder at polar angle a (from +z towards +y); leans into the rotation (front side goes down)."""
    lod = p.tool.lod
    out = Vector((0, math.sin(a), math.cos(a)))
    run = Vector((0, -math.cos(a), math.sin(a)))
    centre = Vector((x, DRUM[1], DRUM[2]))
    if lod < 2:                                  # holder block, higher at the back
        m = mat((1, 0, 0), out, Vector((1, 0, 0)).cross(out), centre + out * (r - 0.012))
        fwd = 1 if (m.to_3x3() @ Vector((0, 0, 1))).dot(run) > 0 else -1
        put(p, K.geo_frustum((0.080, 0.124), (0.062, 0.064), 0.056, (0, -fwd * 0.012)), m, "safety" if lean else "hull_dark", 0.007, 30, 1, True)
    d = (out * 0.80 + run * 0.60 + Vector((lean, 0, 0))).normalized()
    f = axis_frame(centre + out * (r + 0.012) - run * 0.020, d)
    if lod == 0:
        cy(p, f, 0.033, 0, 0.052, "chrome", 7, 0.026)
        cy(p, f, 0.026, 0.052, 0.094, "tooth", 7, 0.007)
    else:                                        # open pyramid
        q = 0.036 if lod == 1 else 0.055
        p.add(([(q, 0, -0.01), (0, q, -0.01), (-q, 0, -0.01), (0, -q, -0.01), (0, 0, 0.100)], [(k, (k + 1) % 4, 4) for k in range(4)]), f, "tooth", keep=True)


def drum(p):
    lod = p.tool.lod
    m = axis_frame((-DRUM_HALF, DRUM[1], DRUM[2]), (1, 0, 0))
    w = 2 * DRUM_HALF
    cy(p, m, 0.222, 0.012, w - 0.012, "graphite", 28, None, 0, keep=True)
    for x in (0.0, w - 0.045):                   # end discs
        cy(p, m, 0.252, x, x + 0.045, "safety", 28, None, 0.007, keep=True)
    for s in (-1, 1):
        cy(p, axis_frame((s * DRUM_HALF, DRUM[1], DRUM[2]), (s, 0, 0)), 0.150, 0, 0.014, "graphite_dark", 22)
        studs(p, (s * (DRUM_HALF), DRUM[1], DRUM[2]), (s, 0, 0), 0.200, 8, 0.016, "chrome")
    rg(p, m, 0.214, 0.232, w / 2 - 0.022, w / 2 + 0.022, "safety", 28) if lod < 2 else None
    # two opposed spirals, three flights each, mirrored about the middle
    starts, turn = 3, math.radians(300)
    for s in (-1, 1):
        for k in range(starts):
            a0 = 2 * math.pi * k / starts + (0 if s > 0 else math.pi / starts)
            flight(p, s * 0.030, s * (DRUM_HALF - 0.040), a0, turn, 0.205, (0.252, 0.256, 0.292)[lod], 0.085, (18, 9, 4)[lod], "hull_shade")
            count = (9, 9, 5)[lod]
            for i in range(count):
                t = (i + 0.45) / count
                pick(p, s * (0.035 + (DRUM_HALF - 0.085) * t), a0 + turn * t)
        if lod < 2:
            for k in range(6):                   # cutters on the end discs keep the trench clean
                pick(p, s * (DRUM_HALF - 0.042), 2 * math.pi * (k + 0.5) / 6 + 0.3 * s, 0.246, s * 0.02)


# ------------------------------------------------------------------ hydraulics
def cylinder(p, base, eye, x, length, radius, color="graphite"):
    a, b = Vector((x, base[0], base[1])), Vector((x, eye[0], eye[1]))
    d = (b - a).normalized()
    m = axis_frame(a, d)
    cy(p, axis_frame(a - Vector((0.038, 0, 0)), (1, 0, 0)), radius * 0.92, 0, 0.076, "safety", 16, None, 0.004)
    cy(p, m, radius, 0.045, length, color, 18, None, 0.005, keep=True)
    for z in (0.070, length - 0.052):
        rg(p, m, radius * 0.9, radius * 1.16, z, z + 0.040, "safety" if z > 0.1 else "iron", 14)
    cy(p, m, radius * 0.80, length, length + 0.010, "iron", 16)
    # pressure line along the cylinder
    up = m.to_3x3() @ Vector((0, 1, 0))
    if up.y < 0:
        up = -up
    o = up * (radius + 0.016)
    hose(p, [a + d * 0.10 + up * radius * 0.8, a + d * 0.125 + o, a + d * (length - 0.10) + o, a + d * (length - 0.075) + up * radius * 0.8], 0.010,
         "hose", 0.01, 6, 1)


def piston(p, base, eye, x, length, radius):
    a, b = Vector((x, eye[0], eye[1])), Vector((x, base[0], base[1]))
    d = (b - a).normalized()
    cy(p, axis_frame(a - Vector((0.034, 0, 0)), (1, 0, 0)), radius * 1.75, 0, 0.068, "safety", 14, None, 0.004)
    cy(p, axis_frame(a, d), radius * 1.35, 0.03, 0.085, "iron", 12)
    cy(p, axis_frame(a, d), radius, 0.02, length, "chrome", 12, keep=True)


# ------------------------------------------------------------------ assembly
def build(r):
    body = r.part("Rumpf")
    chassis(body)
    hull(body)
    mast(body)
    tracks(r, body, -1)
    tracks(r, body, 1)

    beacon(r.part("Statusleuchte", BEACON, body))
    sensor_head(r.part("Sensorkopf", HEAD, body))
    hatch(r.part("Klappe", HATCH, body))
    r.anchor("Auswurf", EJECT, body)
    for i, s in enumerate((-1, 1)):
        c = (s * FAN[0], FAN[1], FAN[2])
        fan(r.part(f"Luefter{i}", c, body), c)
        antenna(r.part(f"Antenne{i}", (s * ANT[0], ANT[1], ANT[2]), body), s)

    shield = r.part("Schild", BLADE, body)
    blade(shield)
    arm = r.part("Walzenarm", DRUM_ARM, body)
    drum_arm(arm)
    drum(r.part("Walze", DRUM, arm))
    r.anchor("Spitze", TIP, arm)

    k = 0
    for (base, eye, x, lc, lr), mover, rad in ((BLADE_CYL, shield, 0.050), (DRUM_CYL, arm, 0.054)):
        for s in (-1, 1):
            cylinder(r.part(f"Zylinder{k}", (s * x, base[0], base[1]), body), base, eye, s * x, lc, rad)
            piston(r.part(f"Stange{k}", (s * x, eye[0], eye[1]), mover), base, eye, s * x, lr, rad * 0.58)
            k += 1
