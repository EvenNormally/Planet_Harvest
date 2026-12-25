"""f03 giant drill (DrillTank, VehicleKind.GiantDrill): a tracked tunnel boring machine that shows how it works.

SILHOUETTE. Not a box with a cone but a chain of machines, read from front to back as the way of the rock:
  auger (slim core, deep double flight) -> toothed crown with muck openings -> telescope in a ring of eight thrust rams ->
  round shield can -> open screw conveyor that climbs past the LEFT side of the cab -> shaking spout -> open ore bunker ->
  low engine block with radiator, two fans and two stacks. The cab is narrow and stands in the middle; its RIGHT side has a
  platform with railing, a ladder and a door of a man's height. The hull sides carry plain service panels and intake grilles
  (no outriggers: the machine drills and drives without bracing); the running gear below lies open: ten
  trailing arms, each on its own coil-over strut in the lane between the narrow road wheels and the edge of the chain.

MATERIAL (art bible "Stahlflut"). Bare light steel on wearing faces, dark steel and cast iron on bodies, orange only on joints,
  rims, rails and the cutting edge, cyan as operating light, amber on lamps, magenta only on the plasma stage.

ANIMATION and the signal it hangs on (Vehicles/VehicleRig.cs):
  Speed    louvres open; the plough lifts its edge off the ground
  Travel   stations 0-4 left, 5-9 right, front to rear: every road wheel follows the ground on its swing arm, the lower run
           of the chain follows the wheels (see SUSPENSION GEAR below)
  WayL/R   the track runs: links scroll by less than one pitch, sprockets, idlers, road wheels and rollers roll in step
  Steer    the two search lights on the cab roof look into the curve, the left lever follows
  Throttle right lever, exhaust flaps
  Dig      telescope runs out and hammers (the eight thrust rods pump with it), auger and pilot bit turn, the crown turns the
           other way, the screw conveyor lifts rock, the spout shakes, wiper, beacons, pump wheel, fans at full speed
  Load     the ore heap rises in the bunker, the level pointer climbs its scale
  Unload   the two side doors of the bunker swing open
  Parked   cab door and roof hatch stand open
  stage    1 Rampenschild (plough), 2 Bunkermodul (raised bunker walls), 3 Grosskrone (reamer ring), 4 Plasmamodul with coil

THE DRIVER kneels in the cab (clip "Ride" of the figures). The game puts the figure's feet 0.2 m below "Sitzpunkt"
(HeavyVehicleDriver.PlaceRider: capsule centre = anchor + 0.9 m, half the capsule = 1.1 m), so the cab floor lies there.
RIDER_CLEAR (common/rider.py) checks that figure with backpack against everything, at rest, driving and digging.

Unity space, metres, z = driving direction, ground = y 0, origin under the middle of the tracks. The model is built at the size
the game shows (VehicleBay fits DrillTank into 5.5 x 4.5 x 10 m over all parts). Conventions: fahrzeug_kit.py.
"""
import math

import bmesh
from mathutils import Matrix, Vector

import fahrzeug_kit as V
from fahrzeug_kit import K, X, Y, Z, Pen, add_faces, axis_frame, bone_frame, fan, outline, sector, shell, trs, turned
from robot_kit import hexc

NAME = "DrillTank"
CATEGORY = "Vehicles"
DESCRIPTION = ("Riesenbohrer: Tunnelbohrmaschine auf Ketten. Schnecke mit zwei durchlaufenden Wendeln, Zahnkranz und Spitze auf einem "
               "Teleskop im Kranz aus acht Vortriebszylindern, Schild, offene Foerderschnecke neben der schmalen Kabine, offener "
               "Erzbunker mit Seitenklappen, offenes Fahrwerk mit Schwingarmen. Pivot = Boden.")
SIZE = 10.0
OLD_SIZE = (4.36, 4.05, 9.96)
BUDGET = (73400, 25600, 5870)
AO_REACH = 0.40
PARTS = ("Bohrer", "Teleskop0", "Teleskop1", "Bohrspitze", "Kettenrad_L", "Kettenrad_R", "Statusleuchte",
         "Rampenschild", "Bunkermodul", "Grosskrone", "Plasmamodul", "Plasmaspule")
ANCHORS = ("Sitzpunkt", "Augpunkt", "Bohrpunkt", "Ladepunkt")

K.PALETTE.update({
    "glow_magenta": (hexc("#F76BDB"), K.CRYSTAL),
    "glow_red": (hexc("#FF5A3C"), K.CRYSTAL),
    "visor": (hexc("#1C4654"), K.GLASS),
    # bare metal, light to dark (Art/IndustrialPalette maps greys to steel and cast iron by brightness)
    "rb_light": (hexc("#C2C4C5"), K.PAINTED),
    "rb_steel": (hexc("#8E9296"), K.PAINTED),
    "rb_dark": (hexc("#5A5F66"), K.PAINTED),
    "rb_iron": (hexc("#3C4046"), K.PAINTED),
    "rb_flight": (hexc("#CDCFD1"), K.METAL),
    "rb_cone": (hexc("#6A6E74"), K.METAL),
    "rb_ore": (hexc("#6F5E6B"), K.PAINTED),
    "rb_ore_light": (hexc("#9A8492"), K.PAINTED),
})

# ====================================================================== measures
# -- running gear: stadium loop, K_LINKS links on each half round, M_LINKS on each straight run
TRACK_X, TRACK_W, TRACK_T = 1.715, 0.86, 0.14
TRACK_Z = (-2.36, 2.875)                    # sprocket, idler
K_LINKS, M_LINKS = 7, 19
PITCH = (TRACK_Z[1] - TRACK_Z[0]) / M_LINKS
TRACK_R = K_LINKS * PITCH / math.pi         # radius of the link centres on the half rounds
TRACK_Y = TRACK_R + TRACK_T / 2
WHEELS = 5
ROAD_Z = tuple(TRACK_Z[0] + (3.5 + 3 * i) * PITCH for i in range(WHEELS))       # three links apart, each over the middle of a link
ROAD_R = 0.27
ROAD_IN, ROAD_OUT = 0.26, 0.21              # half widths: the outer one leaves the lane in which arm and strut work
ROAD_Y = TRACK_T + ROAD_R
ROLLERS = (-0.32, 1.34)                     # between two struts
ROLLER_R = 0.115
ROLLER_Y = TRACK_Y + TRACK_R - TRACK_T / 2 - ROLLER_R

# -- SUSPENSION GEAR. Trailing arms: hinge SWING behind the wheel. Signal Travel<n> 1 = wheel TRAVEL[0] up, below 0 = hanging out.
TRAVEL = (0.14, 0.10)                       # of a road wheel, in and out
DROOP = -TRAVEL[1] / TRAVEL[0]              # the signal when a wheel hangs out completely
SWING, SWING_Y = 0.36, 0.47
_REACH, _DROP = math.hypot(SWING, SWING_Y - ROAD_Y), math.asin((SWING_Y - ROAD_Y) / math.hypot(SWING, SWING_Y - ROAD_Y))
SWING_TURN = round(math.degrees(math.asin((TRAVEL[0] - (SWING_Y - ROAD_Y)) / _REACH) + _DROP), 2)      # degrees at signal 1
LANE = 2.10                                 # |x| of the struts: outside the wheels, inside the ladder
STRUT_A, STRUT_B = (-0.16, 1.13), (-0.02, 0.47)     # joints (z from the wheel, y): on the girder, on the arm
STRUT_SEAT = 0.105                          # the spring's seats, from either joint
# The lower run is a row of pieces from the sprocket to the idler: one link under every wheel (slides with it) and slopes
# between them (two links; three to sprocket and idler). A slope is a guide "Kettenfuehrung_*" that slides and tilts between
# the travels of its two ends, the links scroll inside it: so they run along the slope and not through it.
SLOPES = [(0, 3)] + [(4 + 3 * i, 2) for i in range(WHEELS - 1)] + [(M_LINKS - 3, 3)]     # (first link, links)


# Slide (m) and tilt (degrees) of a slope for one wheel fully in at one of its ends. While the chain runs, its end links pass the
# corner to the level link by up to half a link; tilted a little less than the straight line, they stand as far above the
# corner then as they lie below it at rest (0.014 m between a wheel fully in and one at rest) and stay out of the tyre. The
# long slopes hold their far end just below the bend, so sprocket and idler run free.
SLOPE_MOVE = {2: (TRAVEL[0] / 2, round(math.degrees(math.atan2(TRAVEL[0], 2.5 * PITCH)), 2)), 3: (0.060, 9.0)}


def lower_piece(i, slope):
    """Number of a piece of the lower run, counted from the sprocket: slope i or the link under wheel i."""
    return 2 * i if slope else 2 * i + 1


def station(s, i):
    """Number of strut and station of wheel i (counted from the rear like the swing arms): 0-4 left, 5-9 right, front to rear."""
    return WHEELS - 1 - i + (WHEELS if s > 0 else 0)


# -- drill
AXIS_Y = 2.02
FLANGE = (3.94, 4.05)                       # ring that carries the front ends of the thrust cylinders
STROKE = 0.48                               # travel of each telescope stage
CROWN_Z = 4.36                              # back face of the crown (retracted)
SEGMENTS = [(CROWN_Z + a, CROWN_Z + b) for a, b in ((0.380, 0.875), (0.877, 1.375), (1.377, 1.815), (1.817, 2.110))]    # joints of 2 mm: they turn as one
TIP = (CROWN_Z + 2.12, CROWN_Z + 2.54)
RAM_R, RAMS = 1.13, [22.5 + 45 * k for k in range(8)]
SHIELD_R = 1.36

# -- hull and superstructure
HULL_W, HULL_Y = 1.62, (1.46, 2.30)
FENDER = (1.50, 1.56)
CAB_W, FLOOR, CEIL = 0.80, 2.36, 4.20
SEAT = Vector((0, FLOOR + 0.20, 1.25))      # the figure's feet stand 0.2 m below the anchor
EYE = Vector((0, FLOOR + 1.42, 1.36))
BUNKER_IN = (1.50, -1.74, 0.22)             # cavity: half width, z from, z to
BUNKER_Y = (2.20, 3.14)                     # floor and upper edge of its walls
SLOPE = (Vector((1.545, 1.98, 0)), Vector((2.00, 3.02, 0)))     # flared side wall (right), foot and head
HEAP_LIFT = 0.46
FLAP_TURN = 48.0
SCREW_A, SCREW_B = Vector((-1.22, 2.66, 2.62)), Vector((-1.22, 3.76, 0.10))      # axis of the screw conveyor
SCREW_R = 0.27
DECK = 3.02                                 # engine deck
FANS = (Vector((-0.72, 3.13, -2.42)), Vector((0.72, 3.13, -2.42)))
FAN_R = 0.50
STACK = Vector((1.36, 4.24, -2.88))
BEACON = Vector((1.36, 3.46, -1.99))
DOOR = Vector((0.835, 3.26, 1.46))          # hinge of the cab door: front edge
SCREEN = (Vector((0, 3.27, 2.44)), Vector((0, 4.18, 2.07)))
LAMP = Vector((0.56, 4.30, 1.96))           # search lights
DRIVE = 6.0                                 # m/s at Speed 1


# ====================================================================== pen and small tools
class HPen(Pen):
    """Pen whose level-of-detail limits grow with the vehicle (r.detail = 1 for a bike-sized model)."""

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        s = getattr(self.p.tool, "detail", 1.0)
        pts = [m @ Vector(v) for v in geo[0]]
        size = max(max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3))
        if self.lod:
            if self.lod > (lv if lv is not None else 2 if size >= 0.26 * s else 1 if size >= 0.075 * s else 0):
                return
            bevel = 0.0
        elif bevel and size < 0.045 * s:
            bevel = 0.0
        self.p.add(geo, m, color, bevel, angle, seg, keep=True)

    def ring(self, c, axis, r_in, r_out, z0, z1, color, n=20, chamfer=0.0, lv=None):
        e = 0.0 if self.lod else chamfer
        prof = [(r_out, z0), (r_out, z1 - e), (r_out - e, z1), (r_in, z1), (r_in, z0)] if e else [(r_out, z0), (r_out, z1), (r_in, z1), (r_in, z0)]
        self.put(K.geo_lathe_z(prof, self.p._n(n), closed=True), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def frame(self, outer, inner, w0, w1, color, bevel=0.0, lv=None):
        """Flat frame between two outlines with the same number of points (window, door, hatch): one closed body."""
        n = len(outer)
        verts = [(u, v, w) for poly, w in ((outer, w0), (outer, w1), (inner, w1), (inner, w0)) for u, v in poly]
        faces = [(a * n + i, a * n + (i + 1) % n, (a + 1) % 4 * n + (i + 1) % n, (a + 1) % 4 * n + i) for a in range(4) for i in range(n)]
        self.put((verts, faces), self.m, color, bevel, 60.0, 1, lv)

    def rivets(self, points, r=0.030, color="iron"):
        for p in points:
            self.screw(p, (0, 0, 1), r, color)

    def hexbolt(self, c, axis, r, color="iron", lv=0):
        c, ax = Vector(c), Vector(axis).normalized()
        self.tube(c - ax * r * 0.4, c + ax * r * 0.7, r, color, 6, chamfer=0, lv=lv)

    def hazard(self, pos, size, count, rot=(0, 0, 0)):
        w, h, t = size
        f = HPen(self.p, self.m @ trs(pos, rot))
        f.box((0, 0, 0), (w, h, t), "graphite_dark", bevel=0.0, lv=1)
        step = (w - h * 0.5) / count
        for i in range(count):
            x = -w / 2 + step * (i + 0.28)
            f.plate([(x, -h * 0.42), (x + step * 0.52, -h * 0.42), (x + step * 0.52 + h * 0.5, h * 0.42), (x + h * 0.5, h * 0.42)],
                    t * 0.3, t * 0.5 + 0.006, "hazard", 0, lv=1)


def tag(s):
    return "L" if s < 0 else "R"


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


def side(part, s, x=0.0):
    """Pen on a vertical plane at |x|: u = z, v = y, w = outwards."""
    return HPen(part, bone_frame((s * x, 0, 0), Z, Y, (s, 0, 0)))


def deck(part, y=0.0):
    """Pen on a floor: u = x, v = z, w = up."""
    return HPen(part, bone_frame((0, y, 0), X, Z, Y))


def rear(part, z=0.0):
    """Pen on a wall that looks back: u = x, v = y, w = -z."""
    return HPen(part, bone_frame((0, 0, z), X, Y, (0, 0, -1)))


def flare(part, s):
    """Pen on the flared bunker wall: u = z, v = up along the wall from its foot, w = outwards."""
    a, b = SLOPE
    v = (b - a).normalized()
    return HPen(part, bone_frame((s * a.x, a.y, 0), Z, (s * v.x, v.y, 0), (s * v.y, -v.x, 0)))


def cut(u0, u1, v0, v1, c):
    """Rectangle with chamfered corners."""
    return [(u0 + c, v0), (u1 - c, v0), (u1, v0 + c), (u1, v1 - c), (u1 - c, v1), (u0 + c, v1), (u0, v1 - c), (u0, v0 + c)]


def spoke(deg):
    """Unit vectors outwards and round the drill axis at an angle (0 = +x, 90 = up)."""
    a = math.radians(deg)
    return Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))


def on_axis(z):
    return Vector((0, AXIS_Y, z))


def slab(part, sections, color, bevel=0.04, lv=2, angle=20.0):
    """Body through cross sections (z, right half of the outline from the bottom up), mirrored to the left."""
    HPen(part).loft([[(x, y, z) for x, y in half] + [(-x, y, z) for x, y in reversed(half)] for z, half in sections], color, bevel, 1, angle, lv=lv)


def vessel(part, rows, colors, lv=2):
    """Open box from rectangles (half width, z0, z1, y): outside upwards, over the rim, inside down to the floor."""
    if part.tool.lod > lv:
        return
    verts = [p for w, z0, z1, y in rows for p in ((-w, y, z0), (w, y, z0), (w, y, z1), (-w, y, z1))]
    faces, cols = [(3, 2, 1, 0)], [colors[0]]
    for k in range(len(rows) - 1):
        for i in range(4):
            faces.append((k * 4 + i, k * 4 + (i + 1) % 4, k * 4 + 4 + (i + 1) % 4, k * 4 + 4 + i))
            cols.append(colors[k])
    n = (len(rows) - 1) * 4
    add_faces(part, verts, faces + [(n, n + 1, n + 2, n + 3)], cols + [colors[-1]])


def solid(part, c, axis, rows, n, lv=2):
    """Turned body closed on its axis: rows (radius, height, colour of the stretch to the next row), first and last radius 0."""
    if part.tool.lod > lv:
        return
    n, m = part._n(n), axis_frame(c, axis)
    ring = [(math.cos(2 * math.pi * i / n), math.sin(2 * math.pi * i / n)) for i in range(n)]
    verts = [m @ Vector((0, 0, rows[0][1])), m @ Vector((0, 0, rows[-1][1]))] + [m @ Vector((x * q, y * q, h)) for q, h, _ in rows[1:-1] for x, y in ring]
    faces, cols, k = [], [], len(rows) - 2
    for i in range(n):
        j = (i + 1) % n
        faces += [(0, 2 + j, 2 + i)] + [(2 + a * n + i, 2 + a * n + j, 2 + a * n + n + j, 2 + a * n + n + i) for a in range(k - 1)] + [(1, 2 + (k - 1) * n + i, 2 + (k - 1) * n + j)]
        cols += [row[2] for row in rows[:-1]]
    add_faces(part, verts, faces, cols)


def panel(pen, u0, u1, v0, v1, w, color, lift=0.030, c=0.05, bolts=True, bevel=0.010, lv=1):
    """Bolted plate with chamfered corners on a surface at height w."""
    pen.plate(cut(u0, u1, v0, v1, c), w - 0.02, w + lift, color, bevel, lv=lv)
    if bolts:
        e = c * 0.6 + 0.035
        pen.rivets([(u, v, w + lift) for u in (u0 + e, u1 - e) for v in (v0 + e, v1 - e)], 0.022)


def glow(pen, u0, u1, v0, v1, w, color="glow_cyan", lv=2):
    """Light strip in a dark bezel."""
    pen.plate([(u0 - 0.03, v0 - 0.03), (u1 + 0.03, v0 - 0.03), (u1 + 0.03, v1 + 0.03), (u0 - 0.03, v1 + 0.03)], w - 0.02, w + 0.012, "rb_iron", 0, lv=1)
    pen.plate([(u0, v0), (u1, v0), (u1, v1), (u0, v1)], w - (0.01 if pen.lod < 2 else 0.05), w + 0.022, color, 0, lv=lv)


def bit(part, base, out, along, size, body="rb_cone", tip="rb_flight", wide=0.5):
    """Carbide pick: tapered block with a chisel tip; one closed body with two colours."""
    if part.tool.lod > 1:
        return
    out, along = Vector(out).normalized(), Vector(along).normalized()
    across = along.cross(out).normalized()
    along = out.cross(across)
    m = bone_frame(base, across, out, along)
    w, h = size * wide, size
    rows = ((-h * 0.25, 0.62, -0.62, 0.62), (h * 0.55, 0.46, -0.50, 0.36), (h, 0.16, -0.10, 0.04))
    verts = [m @ Vector(p) for y, x, z0, z1 in rows for p in ((-w * x, y, w * z0), (w * x, y, w * z0), (w * x, y, w * z1), (-w * x, y, w * z1))]
    faces = [(3, 2, 1, 0), (8, 9, 10, 11)] + [(k * 4 + i, k * 4 + (i + 1) % 4, k * 4 + 4 + (i + 1) % 4, k * 4 + 4 + i) for k in (0, 1) for i in range(4)]
    add_faces(part, verts, faces, [body, tip] + [body] * 4 + [tip] * 4)


def ore(part, c, size, seed, color, lv=1):
    """Lump of rock: a ball with few faces, pushed out of shape."""
    if part.tool.lod > lv:
        return
    n, rows = (6, 4) if part.tool.lod == 0 else (4, 2)
    v, f = turned([(0, -1)] + [(math.sin(math.pi * i / rows), -math.cos(math.pi * i / rows)) for i in range(1, rows)] + [(0, 1)], n)
    v = [tuple(Vector(q) * (0.84 + 0.26 * abs(math.sin(seed * 12.9 + i * 78.2)))) for i, q in enumerate(v)]
    part.add((v, f), trs(c, (seed * 50, seed * 83, seed * 31), (size, size * 0.86, size)), color, keep=True)


# ------------------------------------------------------------------ spiral flights (drill and screw conveyor)
ROOT = 0.055                                # the flights are let into the core this deep


def spiral(z0, z1, pitch, starts, step=0.004):
    """[(turns, z)] along a flight whose neighbours are pitch(z) apart."""
    z, turn, out = z0, 0.0, []
    while z < z1:
        out.append((turn, z))
        z += step
        turn += step / (starts * pitch(z))
    return out


def along(table, turn):
    """Place of a flight after so many turns."""
    lo, hi = 0, len(table) - 1
    while hi - lo > 1:
        mid = (lo + hi) // 2
        lo, hi = (mid, hi) if table[mid][0] <= turn else (lo, mid)
    (a, za), (b, zb) = table[lo], table[hi]
    return za + (zb - za) * (turn - a) / (b - a)


def flight(part, m, table, core, rim, z0, z1, phase, section, per, cap):
    """Piece of a spiral blade between two planes z0 and z1 of the frame m (axis = local z), cut off flat at both.
    section rows: (place along the axis in metres, 0 = in the core .. 1 = rim, colour of the stretch to the next row)."""
    half = max(abs(u) for u, _, _ in section) + 0.01
    first = next((t for t, z in table if z + half >= z0), table[0][0])
    last = next((t for t, z in table if z - half >= z1), table[-1][0])
    count = max(4, int(math.ceil((last - first) * per)))
    n = len(section)
    bm = bmesh.new()
    rings, tint = [], {}
    names = sorted({c for _, _, c in section} | {cap})
    for i in range(count + 1):
        t = first + (last - first) * i / count
        z, a = along(table, t), 2 * math.pi * (t + phase)
        ring = []
        for u, h, _ in section:
            q = z + u
            rad = core(q) - ROOT + (rim(q) - core(q) + ROOT) * h
            ring.append(bm.verts.new((rad * math.cos(a), rad * math.sin(a), q)))
        rings.append(ring)

    def face(vs, color):
        f = bm.faces.new(vs)
        f.material_index = names.index(color)
        return f
    for a, b in zip(rings, rings[1:]):
        for k in range(n):
            face((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]), section[k][2])
    face(tuple(reversed(rings[0])), cap)
    face(tuple(rings[-1]), cap)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for z, over in ((z0, False), (z1, True)):
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=0.0015, plane_co=(0, 0, z), plane_no=(0, 0, 1),
                               clear_inner=not over, clear_outer=over)
        edges = [e for e in bm.edges if len(e.link_faces) == 1]
        if edges:
            for f in bmesh.ops.holes_fill(bm, edges=edges, sides=0)["faces"]:
                f.material_index = names.index(cap)
    bm.verts.index_update()
    verts = [m @ v.co for v in bm.verts]
    faces = [tuple(v.index for v in f.verts) for f in bm.faces]
    tint = [names[f.material_index] for f in bm.faces]
    bm.free()
    if faces:
        add_faces(part, verts, faces, tint)


# ====================================================================== running gear
def link_frames(x, where, links=(0, M_LINKS)):
    """(centre, outwards, tangent) of the links of one stretch: unten, oben, vorn, hinten. links = (first, count) of a straight run."""
    out = []
    if where in ("unten", "oben"):
        s = 1 if where == "oben" else -1
        for i in range(links[0], links[0] + links[1]):
            out.append((Vector((x, TRACK_Y + s * TRACK_R, TRACK_Z[0] + (i + 0.5) * PITCH)), Vector((0, s, 0)), Vector((0, 0, -s))))
        return out
    f = 1 if where == "vorn" else -1
    for j in range(K_LINKS):
        a = math.radians(-90 + (j + 0.5) * 180 / K_LINKS)
        o = Vector((0, math.sin(a), math.cos(a) * f))
        out.append((Vector((x, TRACK_Y, TRACK_Z[1] if f > 0 else TRACK_Z[0])) + o * TRACK_R, o, Vector((0, math.cos(a) * f, -math.sin(a)))))
    return out


def shoes(part, x, where, links=(0, M_LINKS)):
    """Track shoes: rolled plate with a tall and a low grouser, two chain rails (short enough for the bend) and the guide horn inside."""
    lod, p, w = part.tool.lod, PITCH, TRACK_W / 2
    if lod == 0:
        poly = [(-0.48, -0.022), (0.48, -0.022), (0.48, 0.020), (0.31, 0.020), (0.25, 0.068), (0.15, 0.068), (0.09, 0.020), (-0.20, 0.020),
                (-0.25, 0.046), (-0.33, 0.046), (-0.38, 0.020), (-0.48, 0.020)]
    else:
        poly = [(-0.48, -0.022), (0.48, -0.022), (0.48, 0.020), (0.19, 0.068), (-0.48, 0.020)]
    for c, o, t in link_frames(x, where, links):
        f = HPen(part, bone_frame(c, t, o, X))                              # u = running direction, v = outwards, w = x
        f.plate([(u * p, v) for u, v in poly], -w, w, "rb_dark", 0, lv=1)
        if lod == 0:
            for e in (-1, 1):
                f.box((0, -0.043, e * 0.185), (p * 0.86, 0.054, 0.060), "rb_iron", bevel=0)
            f.loft([[(-0.075, -0.015, -0.035), (0.075, -0.015, -0.035), (0.075, -0.015, 0.035), (-0.075, -0.015, 0.035)],
                    [(-0.030, -0.125, -0.022), (0.030, -0.125, -0.022), (0.030, -0.125, 0.022), (-0.030, -0.125, 0.022)]], "iron", 0, lv=0)


def track(r, body, s):
    """The chain of one side: upper run and two bends in one part each, the lower run in pieces that follow the road wheels."""
    x, T = s * TRACK_X, tag(s)
    y0, h = TRACK_Y - TRACK_R, 0.045

    def lower(k, first, count, parent):
        """Piece k of the lower run."""
        z = TRACK_Z[0] + (first + count / 2) * PITCH
        part = r.part(f"KetteUnten_{T}{k}", (x, y0, z), parent)
        if r.lod < 2:
            shoes(part, x, "unten", (first, count))
        else:
            HPen(part).box((x, y0, z), (TRACK_W, 2 * h, count * PITCH), "rb_dark", bevel=0, lv=2)

    for i, (first, count) in enumerate(SLOPES):
        z = TRACK_Z[0] + (first + count / 2) * PITCH
        guide = r.part(f"Kettenfuehrung_{T}{i}", (x, y0, z), body)
        for e in (-1, 1):                                                   # slide bars beside the horns, the links pass below
            HPen(guide).box((x + e * 0.105, y0 + 0.040, z), (0.036, 0.024, 0.20), "rb_iron", bevel=0, lv=0)
        lower(lower_piece(i, True), first, count, guide)
        if i < WHEELS:
            lower(lower_piece(i, False), first + count, 1, body)
    up = r.part("KetteOben_" + T, (x, TRACK_Y + TRACK_R, TRACK_Z[0]), body)
    fr = r.part("KetteVorn_" + T, (x, TRACK_Y, TRACK_Z[1]), body)
    bk = r.part("KetteHinten_" + T, (x, TRACK_Y, TRACK_Z[0]), body)
    if r.lod < 2:
        for part, where in ((up, "oben"), (fr, "vorn"), (bk, "hinten")):
            shoes(part, x, where)
        return
    w = TRACK_W / 2
    HPen(up).box((x, TRACK_Y + TRACK_R, sum(TRACK_Z) / 2), (TRACK_W, 2 * h, TRACK_Z[1] - TRACK_Z[0]), "rb_dark", bevel=0, lv=2)
    prof = [(TRACK_R - h, -w), (TRACK_R + h, -w), (TRACK_R + h, w), (TRACK_R - h, w)]
    sector(fr, (x, TRACK_Y, TRACK_Z[1]), X, prof, 90, 270, "rb_dark", 15, lv=2)
    sector(bk, (x, TRACK_Y, TRACK_Z[0]), X, prof, -90, 90, "rb_dark", 15, lv=2)


def road_wheel(part, c, s):
    """Twin road wheel: two rubber tyres beside the guide horns, dish outside in which the swing arm holds it."""
    c, r, n, h, g = Vector(c), ROAD_R - 0.006, -ROAD_IN, ROAD_OUT, 0.075
    ax = (s, 0, 0)
    if part.tool.lod:
        rows = [(0, n, "rb_iron"), (r, n, "rubber"), (r, h, "rb_steel"), (r * 0.70, h, "safety"), (0, h * 0.62, "rb_iron")]
        solid(part, c, ax, rows if part.tool.lod == 1 else rows[:3] + [(0, h * 0.8, "rb_iron")], 28)
        return
    shell(part, c, ax, [(0.05, n * 0.9, "rb_iron"), (r, n, "rubber"), (r, -g, "rb_iron"), (r * 0.62, -g, "rb_iron"),
                        (r * 0.62, g, "rb_iron"), (r, g, "rubber"), (r, h * 0.88, "rubber"), (r * 0.94, h, "rb_steel"), (r * 0.80, h, "rb_steel"),
                        (r * 0.68, h * 0.55, "safety"), (r * 0.42, h * 0.55, "rb_iron"), (0.05, h * 0.48, "rb_iron")], 32)


def swing_arm(part, z, s):
    """Trailing arm outside its wheel: orange hinge boss, forged arm, hub in the dish of the wheel, pin that carries the strut."""
    f = side(part, s)
    a, b, c = (z - SWING, SWING_Y), (z, ROAD_Y), (z + STRUT_B[0], STRUT_B[1])
    f.plate(f.out((a[0], a[1], 0.066), (b[0], b[1], 0.088), (c[0], c[1], 0.060)), 1.942, 1.992, "rb_steel", 0.010, lv=1)
    f.tube((a[0], a[1], 1.934), (a[0], a[1], 2.050), 0.078, "safety", 20, chamfer=0.012, lv=1)
    f.hexbolt((a[0], a[1], 2.050), (0, 0, 1), 0.040)
    f.tube((b[0], b[1], 1.800), (b[0], b[1], 1.970), 0.062, "iron", 14, chamfer=0, lv=0)
    f.tube((b[0], b[1], 1.985), (b[0], b[1], 2.030), 0.060, "rb_iron", 14, chamfer=0, lv=0)
    f.tube((c[0], c[1], 1.970), (c[0], c[1], 2.155), 0.028, "iron", 8, chamfer=0, lv=0)
    f.tube((c[0], c[1], 2.150), (c[0], c[1], 2.182), 0.046, "safety", 14, chamfer=0, lv=0)


def coil(part, a, b, radius, wire, turns, color, n=10):
    """Compression spring from seat to seat: the first and the last turn lie flat, the others stand apart."""
    if part.tool.lod:
        return
    m, h = axis_frame(a, Vector(b) - Vector(a)), (Vector(b) - Vector(a)).length
    low, flat = wire * 0.55, wire * 2.15

    def rise(t):
        if t <= 1:
            return low + flat * t
        if t >= turns - 1:
            return h - low - flat * (turns - t)
        return low + flat + (h - 2 * (low + flat)) * (t - 1) / (turns - 2)
    count = int(round(turns * n))
    pts = []
    for i in range(count + 1):
        t = turns * i / count
        pts.append(tuple(m @ Vector((radius * math.cos(2 * math.pi * t), radius * math.sin(2 * math.pi * t), rise(t)))))
    part.add(K.geo_sweep(pts, V.circle(wire, 4)), None, color, keep=True)


def strut_joints(z, s):
    return Vector((s * LANE, STRUT_A[1], z + STRUT_A[0])), Vector((s * LANE, STRUT_B[1], z + STRUT_B[0]))


def strut_length(signal):
    """Distance of a strut's joints at a signal of its wheel."""
    a = math.radians(SWING_TURN * signal)
    v, u = STRUT_B[1] - SWING_Y, STRUT_B[0] + SWING
    return math.hypot(SWING_Y + v * math.cos(a) + u * math.sin(a) - STRUT_A[1], -SWING + u * math.cos(a) - v * math.sin(a) - STRUT_A[0])


def coil_over(r, n, body, arm, z, s):
    """Strut of one wheel: heavy cylinder with two seats, chrome rod, spring of thick wire outside."""
    a, b = strut_joints(z, s)
    rest, short, far = strut_length(0), strut_length(1), strut_length(DROOP)
    d, seat = (b - a) / rest, STRUT_SEAT
    cyl, rod, spring = r.strut(n, body, arm, a, b, (round(rest - short, 4), round(far - rest, 4)), (seat, seat))
    if r.lod > 1:
        return
    c, q = HPen(cyl), HPen(rod)
    end = short - seat - 0.012                                              # of the cylinder: clear of the lower seat when closed
    c.tube(a + d * 0.030, a + d * end, 0.054, "rb_iron", 16, chamfer=0, lv=1)
    q.tube(b - d * 0.030, b - d * (short - seat - 0.012), 0.032, "chrome", 12, chamfer=0, lv=1)
    if r.lod:
        c.tube(a + d * seat, a + d * (end - 0.03), 0.082, "safety", 14, chamfer=0, lv=1)
        return
    for p, o, k in ((c, a, 1), (q, b, -1)):
        p.tube(o - Vector((0.043, 0, 0)), o + Vector((0.043, 0, 0)), 0.060, "rb_dark", 16, chamfer=0, lv=0)
        p.tube(o + d * k * (seat - 0.026), o + d * k * seat, 0.095, "rb_steel", 20, chamfer=0, lv=0)
    q.tube(b - d * 0.030, b - d * (seat - 0.010), 0.050, "rb_dark", 14, chamfer=0, lv=0)
    coil(spring, a + d * seat, b - d * seat, 0.0755, 0.0165, 6.5, "safety")


def sprocket(part, c, s):
    """Drive sprocket: two toothed discs in the lanes beside the horns, drum between them, light holes, orange final drive."""
    c, ax, r = Vector(c), Vector((s, 0, 0)), TRACK_R - TRACK_T / 2 - 0.006
    if part.tool.lod == 2:
        solid(part, c, ax, [(0, -0.36, "rb_iron"), (r, -0.36, "rb_steel"), (r, 0.36, "rb_steel"), (0, 0.40, "safety")], 34)
        return
    shell(part, c, ax, [(0.06, -0.38, "rb_iron"), (r * 0.80, -0.38, "rb_steel"), (r * 0.86, -0.35, "rb_steel"), (r * 0.86, -0.12, "rb_iron"), (r * 0.66, -0.10, "rb_iron"),
                        (r * 0.66, 0.10, "rb_iron"), (r * 0.86, 0.12, "rb_steel"), (r * 0.86, 0.35, "rb_steel"), (r * 0.80, 0.38, "rb_steel"),
                        (r * 0.46, 0.38, "rb_dark"), (r * 0.42, 0.33, "rb_iron"), (0.06, 0.33, "rb_iron")], 40)
    for k in range(2 * K_LINKS // 2 + 2):
        a = 2 * math.pi * k / (K_LINKS + 2)
        d, t = Vector((0, math.sin(a), math.cos(a))), Vector((0, math.cos(a), -math.sin(a)))
        for e in (-1, 1):
            f = HPen(part, bone_frame(c + ax * e * 0.235 + d * r * 0.84, X, d, t))
            f.loft([[(-0.085, 0, -0.075), (0.085, 0, -0.075), (0.085, 0, 0.075), (-0.085, 0, 0.075)],
                    [(-0.065, r * 0.155, -0.026), (0.065, r * 0.155, -0.026), (0.065, r * 0.155, 0.026), (-0.065, r * 0.155, 0.026)]], "iron", 0, lv=1)
    pen = HPen(part)
    for k in range(6):
        a = 2 * math.pi * (k + 0.5) / 6
        d = Vector((0, math.sin(a), math.cos(a)))
        pen.tube(c + ax * 0.34 + d * r * 0.62, c + ax * 0.386 + d * r * 0.62, 0.062, "vent", 14, chamfer=0, lv=0)
    pen.tube(c + ax * 0.30, c + ax * 0.43, r * 0.36, "safety", 28, r1=r * 0.30, chamfer=0.014, lv=1)
    pen.screws(c + ax * 0.43, ax, r * 0.21, 6, 0.020)


def idler(part, c, s):
    """Idler: big spoked disc wheel, runs in the yoke of the tensioner."""
    c, ax, r = Vector(c), Vector((s, 0, 0)), TRACK_R - TRACK_T / 2 - 0.006
    if part.tool.lod:
        rows = [(0, -0.36, "rb_iron"), (r, -0.36, "rb_steel"), (r, 0.36, "rb_steel"), (r * 0.84, 0.36, "rb_dark"), (0, 0.24, "rb_iron")]
        solid(part, c, ax, rows if part.tool.lod == 1 else rows[:3] + [(0, 0.30, "rb_iron")], 40)
        return
    shell(part, c, ax, [(0.05, -0.36, "rb_iron"), (r * 0.97, -0.37, "rb_steel"), (r, -0.35, "rb_steel"), (r, -0.075, "rb_iron"), (r * 0.74, -0.075, "rb_iron"),
                        (r * 0.74, 0.075, "rb_iron"), (r, 0.075, "rb_steel"), (r, 0.35, "rb_steel"), (r * 0.97, 0.37, "rb_steel"), (r * 0.84, 0.37, "rb_steel"),
                        (r * 0.78, 0.22, "rb_dark"), (0.05, 0.20, "rb_iron")], 44)
    pen = HPen(part)
    for k in range(5):
        a = 2 * math.pi * k / 5
        d, t = Vector((0, math.sin(a), math.cos(a))), Vector((0, math.cos(a), -math.sin(a)))
        HPen(part, bone_frame(c + ax * 0.24, d, t, ax)).plate([(0.10, -0.075), (r * 0.80, -0.045), (r * 0.80, 0.045), (0.10, 0.075)], -0.06, 0.055, "rb_steel", 0.008, lv=0)
    pen.tube(c + ax * 0.18, c + ax * 0.33, 0.13, "rb_iron", 20, chamfer=0.012, lv=0)


def running_gear(r, body, s):
    """One side: chain, wheels on swing arms, the girder that carries them, tensioner."""
    T, x = tag(s), s * TRACK_X
    sprocket(r.part("Kettenrad_" + T, (x, TRACK_Y, TRACK_Z[0]), body), (x, TRACK_Y, TRACK_Z[0]), s)
    idler(r.part("Leitrad_" + T, (x, TRACK_Y, TRACK_Z[1]), body), (x, TRACK_Y, TRACK_Z[1]), s)
    for i, z in enumerate(ROAD_Z):
        arm = r.part(f"Schwinge_{T}{i}", (s * 1.965, SWING_Y, z - SWING), body)
        swing_arm(arm, z, s)
        road_wheel(r.part(f"Laufrad_{T}{i}", (x, ROAD_Y, z), arm), (x, ROAD_Y, z), s)
        coil_over(r, station(s, i), body, arm, z, s)
    for i, z in enumerate(ROLLERS):
        p = r.part(f"Stuetzrolle_{T}{i}", (x, ROLLER_Y, z), body)
        if r.lod < 2:
            shell(p, (x, ROLLER_Y, z), (s, 0, 0), [(0.02, -0.30, "rb_iron"), (ROLLER_R - 0.004, -0.30, "rb_steel"), (ROLLER_R - 0.004, 0.30, "safety"), (0.02, 0.33, "rb_iron")], 18)
    track(r, body, s)

    b, f = HPen(body), side(body, s)
    # girder between the runs, high enough for the wheels to rise below it; legs between the wheels carry the hinges
    b.plate([(s * 1.06, 0.850), (s * 1.89, 0.850), (s * 1.930, 0.885), (s * 1.930, 0.940), (s * 1.89, 0.975), (s * 1.06, 0.975)], -1.82, 2.12, "rb_iron", 0.012, lv=2)
    lo, hi = sorted((s * 1.36, s * 1.925))
    leg = HPen(body, bone_frame((0, 0, 0), Z, Y, X))
    for i, z in enumerate(ROAD_Z):
        rear = [(-0.40, 0.40), (-0.40, 0.87)] if i == 0 else [(-0.415, 0.40), (-0.480, 0.62), (-0.520, 0.87)]      # the first one clears the sprocket
        leg.plate([(z + u, v) for u, v in rear + [(-0.285, 0.87), (-0.325, 0.74), (-0.328, 0.40)]], lo, hi, "rb_iron", 0, lv=1)
        f.tube((z - SWING, SWING_Y, 1.85), (z - SWING, SWING_Y, 1.960), 0.036, "iron", 10, chamfer=0, lv=0)
        # tower on the girder with a fork for the upper end of the strut
        u, v = z + STRUT_A[0], STRUT_A[1]
        f.plate([(u - 0.15, 0.862), (u + 0.15, 0.862), (u + 0.15, 0.945), (u + 0.075, 1.07), (u + 0.075, 1.225), (u - 0.075, 1.225), (u - 0.075, 1.07), (u - 0.15, 0.945)],
                1.915, 1.985, "rb_dark", 0.010, lv=1)
        f.box((u, 1.213, 2.068), (0.104, 0.028, 0.190), "rb_dark", bevel=0, lv=1)
        f.plate([(u - 0.055, 1.222), (u - 0.055, v - 0.01), (u - 0.03, v - 0.045), (u + 0.03, v - 0.045), (u + 0.055, v - 0.01), (u + 0.055, 1.222)], 2.152, 2.177, "rb_dark", 0, lv=0)
        f.tube((u, v, 1.970), (u, v, 2.165), 0.028, "iron", 8, chamfer=0, lv=0)
        f.tube((u, v, 2.170), (u, v, 2.200), 0.044, "safety", 14, chamfer=0, lv=0)
        f.box((z + 0.17, 0.912, 1.930), (0.24, 0.045, 0.022), "rb_steel", bevel=0, lv=0)
        # bump stop above the wheel
        b.box((s * 1.80, 0.843, z), (0.16, 0.026, 0.12), "rubber", bevel=0, lv=0)
    # brackets of the return rollers
    for z in ROLLERS:
        f.plate([(z - 0.085, 0.885), (z + 0.085, 0.885), (z + 0.055, ROLLER_Y + 0.055), (z - 0.055, ROLLER_Y + 0.055)], 2.018, 2.062, "rb_dark", 0.008, lv=1)
        f.box((z, 0.922, 1.975), (0.13, 0.044, 0.110), "rb_dark", bevel=0, lv=1)
        f.tube((z, ROLLER_Y, 2.030), (z, ROLLER_Y, 2.095), 0.050, "safety", 12, chamfer=0.006, lv=0)
    # tensioner: cylinder on the end of the girder, chrome rod, yoke that holds the idler from outside
    f.box((2.06, 0.862, 2.03), (0.24, 0.13, 0.23), "rb_dark", bevel=0.012, lv=1)
    f.tube((2.02, 0.855, 2.165), (2.36, 0.795, 2.165), 0.060, "rb_light", 14, chamfer=0.01, lv=1)
    f.tube((2.34, 0.7985, 2.165), (2.62, 0.749, 2.165), 0.034, "chrome", 10, chamfer=0, lv=1)
    f.plate(f.out((2.62, 0.75, 0.075), (TRACK_Z[1], TRACK_Y, 0.125)), 2.130, 2.206, "safety", 0.012, lv=1)
    f.tube((TRACK_Z[1], TRACK_Y, 1.93), (TRACK_Z[1], TRACK_Y, 2.15), 0.060, "iron", 14, chamfer=0, lv=0)
    f.hexbolt((TRACK_Z[1], TRACK_Y, 2.195), (0, 0, 1), 0.050)
    # axles of sprocket and idler on the inner side
    for z in TRACK_Z:
        b.tube((s * 1.05, TRACK_Y, z), (s * 1.50, TRACK_Y, z), 0.105, "iron", 14, chamfer=0, lv=1)


# ====================================================================== hull
def fender(body, s):
    """Running board over the track: tread plate, orange nose that follows the idler, side lamps, struts to the hull."""
    b, d = HPen(body), deck(body)
    b.box((s * 1.86, sum(FENDER) / 2, 0.02), (0.60, FENDER[1] - FENDER[0], 5.44), "rb_dark", bevel=0.010, lv=2)
    prof = HPen(body, bone_frame((0, 0, 0), Z, Y, X))
    lo, hi = sorted((s * 1.30, s * 2.17))
    prof.plate([(2.70, 1.488), (3.06, 1.488), (3.46, 1.22), (3.50, 1.28), (3.08, 1.572), (2.70, 1.572)], lo, hi, "safety", 0.010, lv=2)
    prof.plate([(-2.66, 1.488), (-2.66, 1.572), (-2.90, 1.572), (-3.08, 1.40), (-3.04, 1.35), (-2.86, 1.488)], lo, hi, "rb_steel", 0.010, lv=2)
    for z in (-1.55, -0.70, 0.15, 2.45):
        d.plate(cut(*sorted((s * 1.66, s * 2.10)), z - 0.30, z + 0.30, 0.04), 1.55, 1.568, "rb_steel", 0, lv=1)
    f = side(body, s, 2.16)
    for u0, u1 in ((-2.40, -1.55), (-1.45, -0.60), (-0.50, 0.35), (1.62, 2.55)):         # short skirts, bolted
        f.plate([(u0, 1.54), (u0, 1.36), (u0 + 0.08, 1.29), (u1 - 0.08, 1.29), (u1, 1.36), (u1, 1.54)], -0.012, 0.022, "rb_light", 0.008, lv=1)
        f.rivets([(u0 + 0.10, 1.46, 0.022), (u1 - 0.10, 1.46, 0.022), ((u0 + u1) / 2, 1.46, 0.022)], 0.022)
    glow(f, -0.42, 0.27, 1.355, 1.385, 0.022, lv=1)
    for z in (-2.05, -1.10, 0.55, 1.35, 2.30):
        prof.plate([(z - 0.03, 1.50), (z + 0.03, 1.50), (z + 0.03, 1.42), (z - 0.03, 1.42)], *sorted((s * 1.10, s * 2.08)), "rb_iron", 0, lv=1)


def tub(body):
    """Belly between the tracks, hull box above them, bumper and tow hitch."""
    b = HPen(body)
    slab(body, [(-2.92, [(0.94, 0.86), (1.13, 1.00), (1.13, 1.52)]), (-2.55, [(0.90, 0.54), (1.13, 0.74), (1.13, 1.52)]),
                (2.46, [(0.90, 0.54), (1.13, 0.74), (1.13, 1.52)])], "rb_iron", 0.03)
    slab(body, [(2.40, [(0.90, 0.50), (1.12, 0.72), (1.12, 0.86)]), (3.12, [(0.90, 0.44), (1.12, 0.62), (1.12, 0.86)]),
                (3.43, [(0.84, 0.45), (1.04, 0.60), (1.04, 0.82)])], "rb_dark", 0.02)
    for s in (-1, 1):                                                       # lugs for the push arms of the plough
        side(body, s, 1.12).plate([(2.86, 0.80), (3.14, 0.80), (3.09, 1.03), (2.91, 1.03)], -0.07, 0.03, "rb_steel", 0.008, lv=1)
    y0, y1 = HULL_Y
    slab(body, [(-1.92, [(1.40, y0), (HULL_W, y0 + 0.16), (HULL_W, y1 - 0.07), (HULL_W - 0.07, y1)]),
                (2.47, [(1.40, y0), (HULL_W, y0 + 0.16), (HULL_W, y1 - 0.07), (HULL_W - 0.07, y1)])], "rb_dark", 0.022)
    b.box((0, 0.532, 0), (1.40, 0.06, 4.60), "rb_dark", bevel=0.015, lv=0)
    # bow plate with two towing eyes and hazard stripes
    b.hazard((0, 0.545, 3.435), (1.50, 0.13, 0.04), 8)
    for s in (-1, 1):
        b.bar([(s * 0.965, 0.79, 3.40), (s * 0.965, 0.79, 3.53), (s * 0.965, 0.64, 3.53), (s * 0.965, 0.64, 3.40)], 0.028, "safety", 0.045, 8, lv=0)
    # tail bumper with hitch
    b.box((0, 1.12, -2.98), (2.10, 0.36, 0.20), "rb_iron", bevel=0.03, lv=2)
    b.hazard((0, 1.12, -3.076), (1.62, 0.20, 0.03), 7, rot=(0, 180, 0))
    b.tube((0, 0.90, -3.00), (0, 0.90, -2.70), 0.09, "rb_dark", 14, chamfer=0, lv=1)
    b.bar([(-0.09, 0.90, -2.98), (-0.09, 0.90, -3.09), (0.09, 0.90, -3.09), (0.09, 0.90, -2.98)], 0.028, "safety", 0.05, 8, lv=0)


def service_flap(body, s):
    """Fixed service flap at the front end of the hull side: bolted plate, two hinges, orange grab handle."""
    f = side(body, s, HULL_W)
    panel(f, 1.84, 2.34, 1.68, 2.18, 0, "rb_light")
    for v in (1.80, 2.06):
        f.tube((2.34, v - 0.05, 0.018), (2.34, v + 0.05, 0.018), 0.022, "rb_iron", 8, chamfer=0, lv=0)
    f.bar([(1.99, 1.93, 0.02), (1.99, 1.93, 0.085), (2.19, 1.93, 0.085), (2.19, 1.93, 0.02)], 0.014, "safety", 0.02, 6, lv=0)


def flank_right(body):
    """Right hull side: bolted plates, maintenance flap, ladder to the platform beside the cab, railing."""
    f, b, d = side(body, 1, HULL_W), HPen(body), deck(body)
    panel(f, 0.40, 0.74, 1.68, 2.18, 0, "rb_steel")
    panel(f, 1.32, 1.62, 1.68, 2.18, 0, "rb_steel")
    panel(f, -1.80, -0.40, 1.67, 1.93, 0, "rb_light", c=0.05)
    glow(f, -1.55, -0.65, 1.775, 1.825, 0.030)
    # platform: plate on the hull roof, brackets below, grating
    d.plate(cut(0.82, 2.10, 0.46, 1.66, 0.05), 2.285, 2.350, "rb_steel", 0.012, lv=2)
    for i in range(6):
        d.box((1.50, 0.62 + i * 0.176, 2.352), (1.00, 0.055, 0.018), "rb_iron", bevel=0, lv=0)
    for z in (0.56, 1.56):
        HPen(body).plate([(1.60, 1.86), (2.05, 2.29), (1.60, 2.29)], z - 0.03, z + 0.03, "safety", 0, lv=1)
    lz = 1.03
    for e in (-1, 1):
        z = lz + e * 0.25
        b.bar([(2.245, 0.46, z), (2.245, 3.22, z), (2.03, 3.22, z), (2.03, 2.33, z)], 0.028, "safety", 0.09, 8, lv=1)
        b.tube((2.10, 1.53, z), (2.235, 1.53, z), 0.020, "rb_iron", 8, chamfer=0, lv=0)
        b.tube((2.08, 2.31, z), (2.235, 2.31, z), 0.020, "rb_iron", 8, chamfer=0, lv=0)
    for i in range(7):
        b.box((2.245, 0.58 + i * 0.29, lz), (0.050, 0.034, 0.50), "rb_light", bevel=0.006, lv=1)
    for z0, z1 in ((0.52, lz - 0.25), (1.60, lz + 0.25)):
        b.bar([(0.98, 3.22, z0), (2.03, 3.22, z0), (2.03, 3.22, z1)], 0.026, "safety", 0.10, 8, lv=1)
        b.tube((1.50, 2.80, z0), (2.03, 2.80, z0), 0.016, "rb_iron", 6, chamfer=0, lv=0)
        for x in (0.98, 1.50, 2.03):
            b.tube((x, 2.33, z0), (x, 3.215, z0), 0.022, "rb_iron", 8, chamfer=0, lv=1)


def flank_left(body):
    """Left hull side: open pump bay below the conveyor with pipes and valves (the wheel in it is a part), bolted plates."""
    f, b = side(body, -1, HULL_W), HPen(body)
    f.frame(cut(0.42, 1.60, 1.66, 2.22, 0.07), cut(0.50, 1.52, 1.73, 2.15, 0.05), -0.02, 0.085, "rb_steel", 0.010, lv=1)
    f.plate([(0.48, 1.71), (1.54, 1.71), (1.54, 2.17), (0.48, 2.17)], -0.015, 0.008, "vent", 0, lv=1)
    # pump: housing on the back wall, two pipes over the frame to the shield, valve block, gauge
    f.tube((0.80, 1.94, -0.02), (0.80, 1.94, 0.045), 0.10, "rb_dark", 16, chamfer=0.01, lv=0)
    f.box((1.20, 1.88, 0.030), (0.22, 0.20, 0.09), "rb_light", bevel=0.012, lv=0)
    for i in range(3):
        f.tube((1.13 + i * 0.07, 1.96, 0.03), (1.13 + i * 0.07, 2.03, 0.03), 0.022, "safety", 8, chamfer=0, lv=0)
    f.tube((1.42, 2.04, 0.0), (1.42, 2.04, 0.040), 0.055, "chrome", 16, chamfer=0.006, lv=0)
    f.tube((1.42, 2.04, 0.030), (1.42, 2.04, 0.046), 0.042, "glow_cyan", 14, chamfer=0, lv=0)
    for i, y in enumerate((1.80, 1.86)):
        f.hose([(1.29, y, 0.035), (1.70 + i * 0.02, y, 0.035), (1.70 + i * 0.02, y, -0.08)], 0.022, "hose", 0.05, 8, lv=0)
    panel(f, -1.80, -0.75, 1.67, 1.93, 0, "rb_light")
    panel(f, -0.68, 0.34, 1.67, 1.93, 0, "rb_steel")
    glow(f, -1.60, -0.95, 1.775, 1.825, 0.030)
    # reserve canisters strapped to the running board
    for z in (0.72, 1.10):
        b.box((-1.93, 1.75, z), (0.24, 0.40, 0.30), "safety" if z < 1 else "rb_steel", bevel=0.03, lv=1)
        b.tube((-1.93, 1.94, z), (-1.93, 1.99, z), 0.035, "rb_iron", 8, chamfer=0, lv=0)
        b.box((-1.93, 1.70, z), (0.262, 0.05, 0.322), "rb_iron", bevel=0, lv=0)


def engine(r, body):
    """Rear block: chamfered housing with radiator (the slats are parts), fan housings, stacks, tail lights, flaps."""
    b, d = HPen(body), deck(body)
    y0 = HULL_Y[0]
    full = [(1.36, y0), (1.58, y0 + 0.16), (1.58, DECK - 0.18), (1.42, DECK)]
    slab(body, [(-3.03, [(1.30, y0 + 0.06), (1.50, y0 + 0.20), (1.50, DECK - 0.24), (1.36, DECK - 0.08)]), (-2.93, full), (-1.80, full)], "rb_dark", 0.025)
    k = rear(body, -3.03)
    outer, inner = cut(-1.06, 1.06, 1.70, 2.86, 0.10), cut(-0.96, 0.96, 1.80, 2.76, 0.03)
    k.frame(outer, inner, -0.02, 0.085, "rb_steel", 0.012, lv=2)
    k.plate([(-0.98, 1.78), (0.98, 1.78), (0.98, 2.78), (-0.98, 2.78)], -0.015, 0.010, "vent", 0, lv=1)
    for s in (-1, 1):
        k.box((s * 1.28, 2.58, 0.02), (0.26, 0.34, 0.09), "rb_iron", bevel=0.015, lv=1)
        k.box((s * 1.28, 2.665, 0.066 if r.lod < 2 else 0.030), (0.18, 0.09, 0.03 if r.lod < 2 else 0.10), "glow_red", bevel=0, lv=2)
        k.box((s * 1.28, 2.515, 0.066), (0.18, 0.09, 0.03), "glow_amber", bevel=0, lv=1)
        k.box((s * 1.28, 2.05, 0.01), (0.30, 0.46, 0.05), "rb_light", bevel=0.010, lv=1)
        k.bar([(s * 1.28, 1.94, 0.02), (s * 1.28, 1.94, 0.085), (s * 1.28, 2.14, 0.085), (s * 1.28, 2.14, 0.02)], 0.014, "safety", 0.02, 6, lv=0)
        # hinged maintenance flap at the tail corner, intake grille of the engine in front of it
        f = side(body, s, 1.58)
        panel(f, -2.90, -2.60, 1.74, 2.72, 0, "rb_steel", c=0.04)
        for v in (1.95, 2.50):
            f.tube((-2.60, v - 0.05, 0.018), (-2.60, v + 0.05, 0.018), 0.022, "rb_iron", 8, chamfer=0, lv=0)
        f.box((-2.845, 2.22, 0.034), (0.034, 0.14, 0.024), "safety", bevel=0, lv=0)
        f.frame(cut(-2.50, -1.98, 1.74, 2.72, 0.05), cut(-2.44, -2.04, 1.80, 2.66, 0.03), -0.02, 0.060, "rb_steel", 0.010, lv=1)
        f.plate([(-2.46, 1.78), (-2.02, 1.78), (-2.02, 2.68), (-2.46, 2.68)], -0.015, 0.008, "vent", 0, lv=1)
        for i in range(6):
            f.box((-2.24, 1.88 + i * 0.140, 0.026), (0.44, 0.060, 0.044), "rb_light", bevel=0, lv=0)
        # stack: socket, pipe, slotted heat shield, orange collar
        top = mir(STACK, s)
        b.box((top.x, DECK + 0.02, top.z), (0.34, 0.14, 0.24), "rb_iron", bevel=0.02, lv=1)
        b.tube((top.x, DECK, top.z), (top.x, top.y, top.z), 0.095, "rb_iron", 18, chamfer=0, lv=2)
        b.tube((top.x, DECK + 0.20, top.z), (top.x, 3.78, top.z), 0.132, "rb_steel", 18, chamfer=0.015, lv=1)
        b.ring((top.x, 3.90, top.z), Y, 0.085, 0.120, 0, 0.09, "safety", 18, lv=1)
        for i in range(5 if r.lod == 0 else 0):
            a = 72 * i + 18
            q = HPen(body, trs((top.x, 3.52, top.z), (0, a, 0)))
            q.box((0, 0, 0.126), (0.050, 0.34, 0.022), "vent", bevel=0, lv=0)
        # post of the beacon
        p = mir(BEACON, s)
        b.box((p.x, DECK + 0.01, p.z), (0.20, 0.08, 0.20), "rb_iron", bevel=0.012, lv=1)
        b.tube((p.x, DECK, p.z), (p.x, p.y - 0.03, p.z), 0.040, "rb_steel", 10, chamfer=0, lv=1)
        b.tube((p.x, p.y - 0.05, p.z), (p.x, p.y - 0.004, p.z), 0.105, "safety", 20, chamfer=0.010, lv=1)
    # fan housings
    for c in FANS:
        b.ring((c.x, DECK - 0.03, c.z), Y, FAN_R + 0.025, FAN_R + 0.115, 0, 0.23, "rb_steel", 44, chamfer=0.022, lv=2)
        b.tube((c.x, DECK - 0.02, c.z), (c.x, DECK + 0.012, c.z), FAN_R + 0.06, "vent", 28, chamfer=0, lv=2)
        if r.lod < 2:
            m = axis_frame((c.x, DECK + 0.198, c.z), Y)
            for rad in (0.20, 0.36) if r.lod == 0 else ():
                pts = [tuple(m @ Vector((math.cos(2 * math.pi * i / 24) * rad, math.sin(2 * math.pi * i / 24) * rad, 0))) for i in range(24)]
                body.add(K.geo_sweep(pts, K.circle(0.010, 4), caps=False, closed=True), None, "rb_iron", keep=True)
            for i in range(4):
                a = math.radians(45 + 90 * i)
                e = Vector((math.sin(a), 0, math.cos(a)))
                q = Vector((c.x, DECK + 0.180, c.z))
                b.tube(q + e * 0.06, q + e * (FAN_R + 0.05), 0.016, "rb_iron", 6, chamfer=0, lv=1)
            b.tube((c.x, DECK + 0.165, c.z), (c.x, DECK + 0.215, c.z), 0.095, "safety", 18, chamfer=0.010, lv=1)
    # service hatch between the fans, filler caps, foot of the aerial
    d.plate(cut(-0.085, 0.085, -2.70, -2.10, 0.03), DECK - 0.02, DECK + 0.030, "rb_light", 0.008, lv=0)
    b.tube((0, DECK - 0.01, -2.885), (0, DECK + 0.055, -2.885), 0.060, "rb_iron", 12, chamfer=0.008, lv=1)
    b.tube((0, DECK - 0.01, -1.98), (0, DECK + 0.050, -1.98), 0.055, "safety", 12, chamfer=0.008, lv=0)


def bunker(body):
    """Open ore bunker: flared walls with ribs, orange rim, frames of the two side doors, scale of the level pointer."""
    w, z0, z1 = BUNKER_IN
    y0, y1 = BUNKER_Y
    a, h = SLOPE
    vessel(body, [(a.x, z0 - 0.10, z1 + 0.10, a.y), (h.x, z0 - 0.10, z1 + 0.10, h.y), (h.x, z0 - 0.10, z1 + 0.10, y1), (w, z0, z1, y1), (w, z0, z1, y0)],
           ["rb_dark", "rb_dark", "rb_dark", "rb_steel", "rb_iron"])
    d, b = deck(body), HPen(body)
    d.frame(cut(-2.06, 2.06, z0 - 0.15, z1 + 0.145, 0.05), cut(-1.84, 1.84, z0 - 0.045, z1 + 0.040, 0.03), y1 - 0.05, y1 + 0.055, "safety", 0.014, lv=2)
    d.frame(cut(-1.88, 1.88, z0 - 0.075, z1 + 0.070, 0.02), cut(-w + 0.02, w - 0.02, z0 + 0.02, z1 - 0.02, 0.02), y1 - 0.03, y1 + 0.022, "rb_steel", 0, lv=2)
    for s in (-1, 1):
        for z in (-1.40, -0.98, -0.56, -0.14):
            b.box((s * (w - 0.005), (y0 + y1) / 2 + 0.03, z), (0.05, y1 - y0 - 0.02, 0.09), "rb_dark", bevel=0, lv=0)
    for s in (-1, 1):
        for z in (-1.70, -1.46, -0.04, 0.20):                               # ribs carry the rim
            HPen(body, bone_frame((0, 0, z), (s, 0, 0), Y, Z)).plate([(1.58, 2.12), (1.70, 2.12), (2.045, 2.86), (2.045, 3.12), (1.96, 3.12)], -0.035, 0.035, "rb_light", 0.008, lv=1)
        f = flare(body, s)
        f.frame(cut(-1.37, -0.13, 0.20, 0.985, 0.05), cut(-1.29, -0.21, 0.28, 0.905, 0.03), -0.02, 0.062, "rb_steel", 0.010, lv=1)
        f.plate([(-1.31, 0.26), (-0.19, 0.26), (-0.19, 0.925), (-1.31, 0.925)], -0.015, 0.008, "vent", 0, lv=1)
        # lip below the door: the ore slides over it
        HPen(body, bone_frame((0, 0, 0), (s, 0, 0), Y, Z)).plate([(1.60, 2.03), (1.86, 1.91), (1.875, 1.95), (1.62, 2.12)], -1.24, -0.26, "rb_steel", 0, lv=1)
    # scale of the level pointer on the front wall, seen from the cab
    f = HPen(body, bone_frame((0, 0, z1 + 0.10), X, Y, Z))
    f.plate([(0.30, 2.42), (0.56, 2.42), (0.56, 3.06), (0.30, 3.06)], -0.02, 0.018, "rb_iron", 0, lv=1)
    for i in range(5):
        f.box((0.485, 2.50 + i * 0.12, 0.020), (0.07, 0.018, 0.014), "rb_light", bevel=0, lv=0)


# ====================================================================== shield and conveyor
def shield(r, body):
    """Round shield can with ribs, bolted armour, lamps, and the ring of eight thrust cylinders in front of it."""
    b = HPen(body)
    rows = [(0.98, 2.46, "rb_iron"), (1.22, 2.46, "rb_dark"), (SHIELD_R, 2.58, "rb_dark"), (SHIELD_R, 2.70, "rb_steel"), (1.415, 2.73, "rb_steel"),
            (1.415, 2.83, "rb_steel"), (SHIELD_R, 2.86, "rb_dark"), (SHIELD_R, 3.24, "safety"), (1.425, 3.27, "safety"), (1.425, 3.37, "safety"),
            (SHIELD_R, 3.40, "rb_dark"), (1.33, 3.50, "rb_iron"), (1.24, 3.57, "rb_iron"), (0.98, 3.57, "rb_iron")]
    if r.lod == 2:
        rows = [(0.98, 2.46, "rb_iron"), (SHIELD_R, 2.52, "rb_dark"), (SHIELD_R, 3.24, "safety"), (1.42, 3.27, "safety"), (1.42, 3.38, "rb_dark"), (1.24, 3.57, "rb_iron"),
                (0.98, 3.57, "rb_iron")]
    shell(body, on_axis(0), Z, rows, 56)
    # armour plates between the ribs
    for k, a in enumerate((-32, -2, 28, 58, 90, 122, 152, 182, 212)):
        sector(body, on_axis(0), Z, [(1.335, 2.885), (1.395, 2.885), (1.395, 3.215), (1.335, 3.215)], a - 12.5, a + 12.5, "rb_light" if k % 2 else "rb_steel", 4, lv=1)
        if r.lod == 0:
            for e in (-9.5, 9.5):
                d, _ = spoke(a + e)
                for z in (2.94, 3.16):
                    b.screw(on_axis(z) + d * 1.394, d, 0.024)
        if k in (0, 2, 4, 8):
            sector(body, on_axis(0), Z, [(1.385, 3.03), (1.408, 3.03), (1.408, 3.07), (1.385, 3.07)], a - 6.5, a + 6.5, "glow_cyan", 3, lv=1)
    # work lights on the shoulders, lifting eyes on top
    for s in (-1, 1):
        d, t = spoke(90 - s * 47)
        f = HPen(body, bone_frame(on_axis(0) + d * 1.50, t, d, Z))
        f.box((0, 0.0, 3.29), (0.40, 0.22, 0.30), "rb_iron", bevel=0.03, lv=2)
        f.box((0, 0.118, 3.265), (0.44, 0.035, 0.37), "safety", bevel=0.008, lv=1)
        for e in (-1, 1):
            f.tube((e * 0.095, -0.005, 3.42), (e * 0.095, -0.005, 3.462), 0.078, "rb_steel", 18, chamfer=0.008, lv=1)
            f.lathe((e * 0.095, -0.005, 3.44), Z, [(0, 0), (0.062, 0), (0.060, 0.030), (0.034, 0.042), (0, 0.046)], "glow_amber", 14, lv=1)
        if r.lod == 2:
            f.box((0, -0.005, 3.44), (0.30, 0.10, 0.03), "glow_amber", bevel=0, lv=2)
        d, t = spoke(90 - s * 16)
        f = HPen(body, bone_frame(on_axis(3.32) + d * 1.41, t, d, Z))
        f.bar([(-0.07, 0, 0), (-0.07, 0.10, 0), (0.07, 0.10, 0), (0.07, 0, 0)], 0.022, "rb_iron", 0.04, 6, lv=0)
    # thrust cylinders: open barrels, so the rods of Teleskop1 run in them
    b.ring(on_axis(0), Z, 0.975, 1.285, FLANGE[0], FLANGE[1], "rb_dark", 52, chamfer=0.012, lv=2)
    b.ring(on_axis(0), Z, 0.998, 1.016, 3.40 if r.lod < 2 else 3.575, FLANGE[0] - 0.002, "rb_iron", 40, lv=2)
    for a in RAMS:
        d, t = spoke(a)
        c = on_axis(0) + d * RAM_R
        b.ring(c, Z, 0.066, 0.104, 3.50, 4.10, "rb_light", 18, chamfer=0.008, lv=1)
        b.ring(c, Z, 0.080, 0.122, 3.82, 3.885, "safety", 18, lv=0)
        f = HPen(body, bone_frame(c, t, d, Z))
        if a > 0 and a < 180:                                               # pressure line of the upper cylinders
            f.hose([(0, 0.08, 3.70), (0, 0.17, 3.70), (0, 0.17, 3.52), (0, 0.14, 3.40)], 0.018, "hose", 0.05, 6, lv=0)
    for k in range(8 if r.lod == 0 else 0):
        d, _ = spoke(45 * k)
        b.hexbolt(on_axis(FLANGE[1]) + d * 1.13, Z, 0.036)
    # manifold with four hoses back into the hull, on the free right shoulder
    for i in range(3):
        x = 0.92 + i * 0.10
        b.hose([(x, 2.27, 2.36), (x, 2.62 + i * 0.03, 2.36), (x + 0.02, 2.76 + i * 0.03, 2.66)], 0.028, "hose", 0.12, 8, lv=0)
    b.box((1.02, 2.33, 2.34), (0.40, 0.10, 0.16), "rb_steel", bevel=0.012, lv=1)


def conveyor(r, body):
    """Open trough of the screw conveyor from the shield over the bunker rim, the screw itself, the shaking spout."""
    b = HPen(body)
    ax = (SCREW_B - SCREW_A).normalized()
    L = (SCREW_B - SCREW_A).length
    m = axis_frame(SCREW_A, ax)
    # transfer box at the shield: the muck comes out of it
    b.loft([[(-1.60, 2.29, 2.94), (-0.84, 2.29, 2.94), (-0.84, 3.02, 2.94), (-1.42, 3.02, 2.94), (-1.60, 2.84, 2.94)],
            [(-1.60, 2.27, 2.56), (-0.84, 2.27, 2.56), (-0.84, 3.10, 2.56), (-1.42, 3.10, 2.56), (-1.60, 2.92, 2.56)]], "rb_steel", 0.016, lv=2)
    b.box((-1.22, 3.055, 2.76), (0.30, 0.10, 0.24), "safety", (-12, 0, 0), 0.012, lv=1)
    sector(body, SCREW_A, ax, [(0.315, -0.05), (0.350, -0.05), (0.350, L), (0.315, L)], 168, 372, "rb_steel", 12, lv=2)
    for k, h in enumerate((0.42, 1.12, 1.82, L - 0.06)):                    # ribs round the trough
        sector(body, SCREW_A, ax, [(0.335, h - 0.035), (0.385, h - 0.035), (0.385, h + 0.035), (0.335, h + 0.035)], 164, 376, "safety" if k in (0, 3) else "rb_dark", 10, lv=1)
    for h in (0.92, 1.76):                                                  # struts down to the hull roof
        c = m @ Vector((0, 0, h))
        for e in (-1, 1):
            b.tube((c.x + e * 0.20, c.y - 0.30, c.z), (c.x + e * 0.20, 2.27, c.z), 0.032, "rb_iron", 8, chamfer=0, lv=1)
    # bearing bracket of the lower shaft end is the box, the upper one a cross bar
    c = m @ Vector((0, 0, L - 0.06))
    HPen(body, m).box((0, 0, L - 0.045), (0.70, 0.075, 0.050), "rb_iron", bevel=0.008, lv=1)
    HPen(body, m).tube((0, 0, L - 0.075), (0, 0, L + 0.055), 0.085, "safety", 16, chamfer=0.010, lv=1)

    p = r.part("Foerderschnecke", SCREW_A, body)
    table = spiral(0.10, L + 0.5, lambda z: 0.36, 1)
    HPen(p, m).tube((0, 0, 0.02), (0, 0, L - 0.09), 0.070, "rb_iron", 14, chamfer=0, lv=1)
    if r.lod < 2:
        sec = [(-0.030, 0.0, "rb_cone"), (-0.014, 0.88, "safety"), (-0.012, 1.0, "rb_flight"), (0.012, 1.0, "safety"), (0.014, 0.88, "rb_flight"), (0.030, 0.0, "rb_cone")]
        if r.lod:
            sec = [(-0.02, 0.0, "rb_cone"), (-0.012, 1.0, "safety"), (0.012, 1.0, "rb_flight"), (0.02, 0.0, "rb_cone")]
        flight(p, m, table, lambda z: 0.070, lambda z: SCREW_R, 0.16, L - 0.12, 0.0, sec, (22, 9)[r.lod], "rb_cone")
        for i in range(12):                                                 # rock between the flights, it turns with them
            h, a = 0.42 + i * 0.185, 2 * math.pi * ((0.42 + i * 0.185 - 0.10) / 0.36 + 0.5) + 0.5 * math.sin(i * 7.0)
            q = m @ Vector((0.120 * math.cos(a), 0.120 * math.sin(a), h))
            if h < L - 0.25:
                ore(p, q, 0.066 + 0.014 * math.sin(i * 3.1), i + 0.7, ("rb_ore", "rb_ore_light")[i % 2], lv=0)
    else:
        HPen(p, m).tube((0, 0, 0.10), (0, 0, L - 0.12), 0.20, "rb_ore", 14, chamfer=0, lv=2)

    q = r.part("Schurre", (SCREW_B.x, 3.36, 0.14), body)
    f = HPen(q, bone_frame((SCREW_B.x, 0, 0), Z, Y, X))
    line = [(0.16, 3.300), (-0.12, 3.255), (-0.46, 3.105)]                 # floor of the spout, falls into the bunker
    f.plate([(z, y) for z, y in line] + [(z, y - 0.035) for z, y in reversed(line)], -0.36, 0.36, "rb_steel", 0, lv=1)
    for e in (-1, 1):
        lo, hi = sorted((e * 0.352, e * 0.392))
        f.plate([(0.16, 3.245), (0.16, 3.46), (-0.14, 3.42), (-0.46, 3.24), (-0.46, 3.05), (-0.12, 3.20)], lo, hi, "safety", 0.008, lv=1)
        HPen(q).box((SCREW_B.x + e * 0.415, 3.40, 0.10), (0.07, 0.08, 0.10), "rubber", bevel=0, lv=0)


# ====================================================================== cab
def screen_frame():
    a, c = SCREEN
    up = (c - a).normalized()
    n = Vector((0, -up.z, up.y))
    return a, up, n if n.z > 0 else -n


def cab(r, body):
    """Narrow cab one can look into: low steel walls, slim pillars, open sides with guard bars, windscreen, roof with hatch."""
    b, d = HPen(body), deck(body)
    W, top = CAB_W, CEIL
    d.plate(cut(-W + 0.01, W - 0.01, 0.50, 2.38, 0.03), 2.26, FLOOR, "rb_iron", 0, lv=1)
    # walls: left whole, right in front of the door, rear, bow
    left = side(body, -1, W)
    left.plate([(0.52, 2.27), (2.40, 2.27), (2.44, 3.20), (0.52, 3.20)], -0.055, 0.0, "rb_light", 0.012, lv=2)
    right = side(body, 1, W)
    right.plate([(1.50, 2.27), (2.40, 2.27), (2.44, 3.20), (1.50, 3.20)], -0.055, 0.0, "rb_light", 0.012, lv=2)
    right.plate([(0.52, 2.27), (0.70, 2.27), (0.70, 3.20), (0.52, 3.20)], -0.055, 0.0, "rb_light", 0.012, lv=2)
    b.box((0, 2.66, 0.545), (1.56, 0.80, 0.055), "rb_steel", bevel=0.010, lv=2)
    b.loft([[(-0.775, 2.27, 2.33), (0.775, 2.27, 2.33), (0.775, 2.27, 2.405), (-0.775, 2.27, 2.405)],
            [(-0.775, 3.22, 2.37), (0.775, 3.22, 2.37), (0.775, 3.22, 2.445), (-0.775, 3.22, 2.445)]], "rb_light", 0.012, lv=2)
    # plates and lights on the walls
    panel(left, 1.62, 2.30, 2.44, 3.06, 0, "rb_steel", c=0.05)
    panel(left, 0.66, 1.52, 2.44, 3.06, 0, "rb_steel", c=0.05)
    panel(right, 1.62, 2.30, 2.44, 3.06, 0, "rb_steel", c=0.05)
    glow(right, 1.74, 2.18, 2.72, 2.77, 0.030)
    k = rear(body, 0.5175)
    k.hazard((0, 2.52, 0.012), (1.20, 0.13, 0.04), 6)
    for i in range(4):
        k.box((-0.33 + i * 0.22, 2.84, 0.005), (0.13, 0.20, 0.03), "vent", bevel=0, lv=0)
    # sills and pillars
    for s in (-1, 1):
        f = side(body, s, W)
        f.box(((0.50 + 2.46) / 2 if s < 0 else (1.475 + 2.46) / 2, 3.225, -0.024), (1.96 if s < 0 else 0.985, 0.07, 0.085), "safety", bevel=0.012, lv=1)
        f.box((0.555, (3.06 + top) / 2, -0.032), (0.090, top - 3.06 + 0.04, 0.090), "rb_steel", bevel=0.012, lv=2)
        f.box((1.535, (3.215 + top + 0.02) / 2, -0.032), (0.075, top + 0.02 - 3.215, 0.085), "rb_steel", bevel=0.012, lv=2)
        a, up, n = screen_frame()
        f2 = HPen(body, bone_frame(a, X, up, n))
        f2.box((s * 0.755, 0.49, -0.035), (0.095, 1.02, 0.095), "rb_steel", bevel=0.012, lv=2)
        for i, y in enumerate((3.46, 3.70, 3.94)):                           # guard bars in the side openings
            z1 = SCREEN[0].z - (y - SCREEN[0].y) * (SCREEN[0].z - SCREEN[1].z) / (SCREEN[1].y - SCREEN[0].y)
            b.tube((s * 0.768, y, 1.54), (s * 0.768, y, z1 - 0.03), 0.014, "rb_iron", 6, chamfer=0, lv=1)
            if s < 0:
                b.tube((s * 0.768, y, 0.56), (s * 0.768, y, 1.54), 0.014, "rb_iron", 6, chamfer=0, lv=1)
    for y in (3.30, 3.60, 3.90):
        b.tube((-0.76, y, 0.555), (0.76, y, 0.555), 0.014, "rb_iron", 6, chamfer=0, lv=1)
    b.box((0, 3.055, 0.540), (1.50, 0.06, 0.085), "safety", bevel=0.010, lv=1)
    # windscreen: glass in a dark frame
    a, up, n = screen_frame()
    f = HPen(body, bone_frame(a, X, up, n))
    f.frame(cut(-0.715, 0.715, 0.0, 0.985, 0.05), cut(-0.645, 0.645, 0.075, 0.905, 0.04), -0.045, 0.018, "rb_iron", 0.0, lv=2)
    # one-sided pane, its edges sit in the frame: dark glass from outside, free view from inside (the game drops back faces)
    V.add_open(body, [f.at(q) for q in ((-0.68, 0.035, -0.012), (0.68, 0.035, -0.012), (0.68, 0.945, -0.012), (-0.68, 0.945, -0.012))], [(0, 1, 2, 3)], "visor", 0, n)
    # roof with the opening of the hatch, light bar, handrails, foot of the status lamp
    hole = cut(-0.35, 0.35, 0.90, 1.58, 0.05)
    d.frame(cut(-0.88, 0.88, 0.40, 2.16, 0.08), hole, top - 0.01, top + 0.085, "rb_light", 0.016, lv=2)
    d.frame(cut(-0.43, 0.43, 0.82, 1.66, 0.06), cut(-0.36, 0.36, 0.89, 1.59, 0.05), top + 0.07, top + 0.118, "safety", 0.008, lv=1)
    b.box((0, top + 0.045, 2.185), (1.24, 0.12, 0.11), "rb_iron", bevel=0.014, lv=1)
    for i in range(4):
        b.box((-0.45 + i * 0.30, top + 0.045, 2.242), (0.20, 0.070, 0.022), "glow_amber", bevel=0, lv=1)
    for s in (-1, 1):
        b.bar([(s * 0.74, top + 0.07, 0.56), (s * 0.74, top + 0.145, 0.56), (s * 0.74, top + 0.145, 1.40), (s * 0.74, top + 0.07, 1.40)], 0.017, "safety", 0.04, 6, lv=1)
        c = mir(LAMP, s)
        b.tube((c.x, top + 0.07, c.z), (c.x, c.y - 0.006, c.z), 0.060, "rb_iron", 14, chamfer=0, lv=1)
    d.plate(cut(-0.34, 0.34, 0.66, 1.52, 0.06), FLOOR - 0.01, FLOOR + 0.014, "rubber", 0, lv=0)      # kneeling mat
    # door frame: post behind the door, sill, lintel
    b.box((0.772, 2.355, 1.10), (0.075, 0.05, 0.80), "rb_iron", bevel=0, lv=0)
    # inside: console with three screens, pedestals of the levers, switch board, back rest on the rear wall
    if r.lod < 2:
        con = HPen(body, bone_frame((0, 0, 0), Z, Y, X))
        con.plate([(2.36, 2.90), (2.36, 3.17), (2.24, 3.20), (1.97, 3.06), (1.97, 2.98), (2.12, 2.90)], -0.70, 0.70, "rb_dark", 0.012, lv=1)
        lean = HPen(body, bone_frame((0, 3.13, 2.105), X, Vector((0, 0.14, 0.27)).normalized(), Vector((0, 0.27, -0.14)).normalized()))
        for u, w in ((-0.44, 0.30), (0, 0.42), (0.44, 0.30)):
            lean.box((u, 0.0, 0.010), (w, 0.22, 0.040), "rb_iron", bevel=0.006, lv=1)
            lean.box((u, 0.0, 0.030), (w - 0.06, 0.16, 0.012), "glow_cyan" if u <= 0 else "glow_amber", bevel=0, lv=1)
        for s in (-1, 1):
            b.box((s * 0.34, 2.68, 2.13), (0.10, 0.66, 0.14), "rb_iron", bevel=0.010, lv=0)
        lw = side(body, -1, W - 0.055)
        lw.box((1.70, 2.98, -0.035), (0.34, 0.26, 0.08), "rb_dark", bevel=0.010, lv=0)
        for i in range(6):
            lw.box((1.60 + (i % 3) * 0.10, 2.93 + (i // 3) * 0.10, -0.077), (0.05, 0.05, 0.014), ("glow_cyan", "glow_amber", "safety")[i % 3], bevel=0, lv=0)
        b.box((0, 2.86, 0.592), (0.52, 0.30, 0.055), "rubber", bevel=0.015, lv=0)


def door(r, body):
    """Cab door of a man's height, hinged at its front edge; open window with a guard bar, handle inside and out."""
    p = r.part("Kabinentuer", DOOR, body)
    x, _, z = DOOR
    f = HPen(p, bone_frame((x, 0, 0), Z, Y, X))
    f.frame(cut(z - 0.735, z - 0.012, 2.385, 4.185, 0.06), cut(z - 0.655, z - 0.092, 3.24, 4.10, 0.05), -0.020, 0.024, "safety", 0.008, lv=2)
    f.plate(cut(z - 0.63, z - 0.12, 2.47, 3.16, 0.06), 0.010, 0.040, "rb_light", 0.008, lv=1)
    f.tube((z - 0.70, 3.66, 0.002), (z - 0.05, 3.66, 0.002), 0.013, "rb_iron", 6, chamfer=0, lv=0)
    f.bar([(z - 0.695, 2.96, 0.015), (z - 0.695, 2.96, 0.075), (z - 0.695, 3.20, 0.075), (z - 0.695, 3.20, 0.015)], 0.014, "chrome", 0.025, 6, lv=0)
    for y in (2.60, 3.24, 3.90):
        f.tube((z, y - 0.06, 0.0), (z, y + 0.06, 0.0), 0.026, "rb_iron", 10, chamfer=0, lv=0)


def hatch(r, body):
    """Roof hatch above the driver, hinged at the back."""
    y = CEIL + 0.150
    p = r.part("Lukendeckel", (0, y - 0.004, 0.80), body)
    d = deck(p)
    d.plate(cut(-0.42, 0.42, 0.835, 1.65, 0.07), y - 0.026, y + 0.012, "rb_light", 0.008, lv=2)
    d.plate(cut(-0.28, 0.28, 0.97, 1.51, 0.05), y, y + 0.026, "rb_steel", 0.006, lv=0)
    for s in (-1, 1):
        d.box((s * 0.24, 0.86, y + 0.002), (0.07, 0.16, 0.040), "rb_iron", bevel=0, lv=0)
        HPen(p).tube((s * 0.24 - 0.06, y - 0.004, 0.80), (s * 0.24 + 0.06, y - 0.004, 0.80), 0.024, "safety", 10, chamfer=0, lv=0)
    HPen(p).bar([(-0.11, y + 0.01, 1.43), (-0.11, y + 0.058, 1.43), (0.11, y + 0.058, 1.43), (0.11, y + 0.01, 1.43)], 0.012, "safety", 0.02, 6, lv=0)


def controls(r, body):
    """Two levers at the console; the search lights on the roof."""
    for s in (-1, 1):
        c = Vector((s * 0.34, 3.00, 1.93))
        p = r.part("Steuerhebel_" + tag(s), c, body)
        b = HPen(p)
        b.tube(c, c + Vector((0, 0.17, -0.030)), 0.014, "chrome", 8, chamfer=0, lv=1)
        b.tube(c + Vector((0, 0.15, -0.026)), c + Vector((0, 0.26, -0.046)), 0.026, "safety" if s > 0 else "rubber", 10, chamfer=0.006, lv=1)
        V.ball(p, c, 0.034, "rubber", 10, lv=0)
        if r.lod == 0:                                                      # bracket on the console
            HPen(body).box((s * 0.34, 2.985, 1.955), (0.10, 0.045, 0.07), "rb_iron", bevel=0.006, lv=0)
        q = mir(LAMP, s)
        p = r.part("Suchscheinwerfer_" + tag(s), q, body)
        b = HPen(p)
        b.box(q + Vector((0, 0.045, -0.01)), (0.20, 0.085, 0.17), "rb_iron", bevel=0.012, lv=2)
        b.box(q + Vector((0, 0.047, 0.080)), (0.17, 0.062, 0.024), "glow_cyan", bevel=0, lv=2)


def wiper(r, body):
    a, up, n = screen_frame()
    base = a + up * 0.035 + n * 0.020
    p = r.part("Wischer", base, body)
    b = HPen(p)
    b.tube(base - n * 0.012, base + n * 0.036, 0.034, "rb_iron", 10, chamfer=0, lv=0)
    b.tube(base + n * 0.028, base + n * 0.028 + up * 0.70, 0.010, "rb_iron", 6, chamfer=0, lv=1)
    HPen(p, bone_frame(base + n * 0.016 + up * 0.52, X, up, n)).box((0, 0, 0), (0.024, 0.44, 0.018), "rubber", bevel=0.0, lv=1)
    return n


# ====================================================================== telescope and drill
def telescope(r, t0, t1):
    """Two sliding tubes, and the thrust ring with the eight rods that run in the cylinders of the shield."""
    a, b = HPen(t0), HPen(t1)
    if r.lod == 2:
        solid(t0, on_axis(0), Z, [(0, 3.02, "rb_iron"), (0.92, 3.02, "chrome"), (0.92, 4.11, "rb_iron"), (0, 4.11, "rb_iron")], 40)
        solid(t1, on_axis(0), Z, [(0, 3.10, "rb_iron"), (0.78, 3.10, "rb_steel"), (0.78, 4.165, "rb_dark"), (1.27, 4.175, "safety"), (1.27, 4.27, "rb_iron"), (0, 4.325, "rb_iron")], 40)
        return
    a.ring(on_axis(0), Z, 0.86, 0.920, 2.96, 4.09, "chrome", 48, lv=2)
    a.ring(on_axis(0), Z, 0.815, 0.950, 4.05, 4.125, "rb_iron", 48, lv=1)
    b.ring(on_axis(0), Z, 0.74, 0.800, 3.02, 4.20, "rb_steel", 44, lv=2)
    shell(t1, on_axis(0), Z, [(0.40, 4.165, "rb_iron"), (1.24, 4.165, "rb_dark"), (1.285, 4.195, "safety"), (1.285, 4.265, "rb_dark"), (1.20, 4.325, "rb_iron"), (0.40, 4.325, "rb_iron")], 48)
    for k, deg in enumerate(RAMS):
        d, t = spoke(deg)
        c = on_axis(0) + d * RAM_R
        b.tube(c + Vector((0, 0, 3.05)), c + Vector((0, 0, 4.19)), 0.048, "chrome", 12, chamfer=0, lv=1)
        b.hexbolt(c + Vector((0, 0, 4.166)), (0, 0, -1), 0.082)
    # shaft inside the drill: closes the seams between crown, segments and tip
    rows = [(0, CROWN_Z - 0.06), (0.80, CROWN_Z - 0.06), (0.80, CROWN_Z + 0.30)]
    rows += [(core_r(z) - 0.08, z) for z in (SEGMENTS[0][0] - 0.02, SEGMENTS[1][0], SEGMENTS[2][0], SEGMENTS[3][0])] + [(0.13, TIP[0] + 0.03), (0, TIP[0] + 0.03)]
    b.lathe(on_axis(0), Z, rows, "vent", 28, lv=1)


def _taper(z):
    return min(1.0, max(0.0, (z - SEGMENTS[0][0]) / (SEGMENTS[3][1] - SEGMENTS[0][0])))


def core_r(z):
    """Slim conical core of the auger."""
    return 0.17 + (0.70 - 0.17) * (1 - _taper(z) ** 1.05)


def rim_r(z):
    """Cutting edge: full at the crown, closes to the pilot bit like a bullet."""
    return 0.36 + (1.40 - 0.36) * (1 - _taper(z) ** 1.45)


STARTS = 2
SPIRAL = spiral(SEGMENTS[0][0] - 0.40, TIP[0] + 0.30, lambda z: 0.25 * rim_r(z) + 0.125, STARTS)
FLIGHT = ((-0.085, 0.0, "rb_cone"), (-0.036, 0.86, "safety"), (-0.026, 1.0, "rb_flight"), (0.026, 1.0, "safety"), (0.036, 0.86, "rb_flight"), (0.085, 0.0, "rb_cone"))


def segment(r, part, i):
    """Piece of the auger: core, two flights with an orange cutting edge, carbide picks on the edge."""
    z0, z1 = SEGMENTS[i]
    lod = r.lod
    c0, c1 = z0 + 0.003, z1 - 0.003                                         # core a touch shorter than the flights, its ends hollow: no
    zs = [c0, (z0 + z1) / 2, c1] if lod == 0 else [c0, c1]                  # face of the seam lies beside a flank of the blade
    shell(part, on_axis(0), Z, [(core_r(z0) - 0.11, c0 + 0.09, "rb_iron")] + [(core_r(z), z, "rb_iron") for z in zs] + [(core_r(z1) - 0.11, c1 - 0.09, "rb_iron")], 40 - i * 6)
    sec = FLIGHT if lod == 0 else ((-0.045, 0.0, "rb_cone"), (0.0, 1.0, "safety"), (0.030, 0.80, "rb_flight"), (0.045, 0.0, "rb_cone")) if lod == 2 else (FLIGHT[0], FLIGHT[2], FLIGHT[3], FLIGHT[4], FLIGHT[5])
    m = Matrix.Translation(on_axis(0))
    for k in range(STARTS):
        flight(part, m, SPIRAL, core_r, rim_r, z0, z1, k / STARTS, sec, (44, 20, 8)[lod], "rb_cone")
    if lod == 2:
        return
    step = 1 / (11.0 if lod == 0 else 6.0)
    for n in range(80):
        turn = 0.06 + n * step
        if turn > SPIRAL[-1][0] - 0.1:
            break
        z = along(SPIRAL, turn)
        size = 0.075 + 0.075 * rim_r(z)
        if z - size * 0.42 < z0 or z + size * 0.55 > z1:
            continue
        d, t = spoke(360.0 * (turn + (n % STARTS) / STARTS))
        bit(part, on_axis(z) + d * (rim_r(z) - 0.004), d * 0.86 + t * 0.42 + Vector((0, 0, 0.28)), Vector(Z) + t * 0.55, size)


def crown(r, part):
    """Cutter crown: heavy ring with dark muck openings in its face, ten holders with carbide teeth, wear blocks between them."""
    z, b = CROWN_Z, HPen(part)
    if r.lod == 2:
        solid(part, on_axis(z), Z, [(0, 0.0, "rb_iron"), (1.44, 0.0, "rb_dark"), (1.57, 0.06, "rb_steel"), (1.57, 0.24, "rb_dark"), (1.40, 0.335, "rb_iron"), (0, 0.335, "rb_iron")], 52)
    else:
        shell(part, on_axis(z), Z, [(0.86, 0.0, "rb_iron"), (1.44, 0.0, "rb_dark"), (1.56, 0.06, "rb_steel"), (1.56, 0.24, "rb_steel"), (1.45, 0.335, "rb_dark"), (0.86, 0.335, "rb_iron")], 56)
    for k in range(6 if r.lod < 2 else 0):                                  # muck openings with an orange lip
        a = 60 * k + 12
        sector(part, on_axis(z), Z, [(0.92, 0.32), (1.38, 0.32), (1.38, 0.343), (0.92, 0.343)], a, a + 34, "vent", 4, lv=1)
        d, t = spoke(a + 37)
        HPen(part, bone_frame(on_axis(z), d, t, Z)).plate([(0.90, -0.030), (1.40, -0.030), (1.40, 0.030), (0.90, 0.030)], 0.31, 0.368, "safety", 0, lv=1)
    n = 14 if r.lod < 2 else 7
    for k in range(n):                                                      # two rows: outer gauge cutters and forward face cutters
        fore = k % 2
        d, t = spoke(360 / n * k + 9)
        base = on_axis(z + (0.180 if fore else 0.130)) + d * 1.545
        if r.lod < 2:
            HPen(part, bone_frame(base, t, d, Z)).loft([[(-0.175, -0.08, -0.118), (0.175, -0.08, -0.118), (0.175, -0.08, 0.118), (-0.175, -0.08, 0.118)],
                                                        [(-0.140, 0.085, -0.106), (0.095, 0.115, -0.106), (0.095, 0.115, 0.106), (-0.140, 0.085, 0.106)]], "rb_iron", 0.014, lv=1)
            bit(part, base + d * 0.055 - t * 0.02 + Vector((0, 0, 0.01)), d * (0.75 if fore else 1.0) + Vector((0, 0, 0.75 if fore else 0.15)) - t * 0.42, t, 0.28, wide=0.55)
            sector(part, on_axis(z), Z, [(1.53, 0.09), (1.592, 0.09), (1.592, 0.21), (1.53, 0.21)], 360 / n * (k + 0.5) + 4, 360 / n * (k + 0.5) + 14, "rb_light", 1, lv=0)
        else:                                                               # one plain wedge keeps the toothed outline
            HPen(part, bone_frame(base, t, d, Z)).loft([[(-0.15, -0.10, -0.09), (0.15, -0.10, -0.09), (0.15, -0.10, 0.09), (-0.15, -0.10, 0.09)],
                                                        [(-0.10, 0.27, -0.08), (-0.05, 0.27, -0.08), (-0.05, 0.27, 0.05), (-0.10, 0.27, 0.05)]], "rb_iron", 0, lv=2)


def pilot(r, part):
    """Pilot bit: fat steel point with three cutting fins."""
    z0, z1 = TIP
    HPen(part).lathe(on_axis(0), Z, [(0, z0), (0.27, z0), (0.27, z0 + 0.055), (0.20, z0 + 0.10), (0.145, z0 + 0.25), (0.045, z1 - 0.015), (0, z1)], "rb_flight", 22, lv=2)
    for k in range(3):
        d, t = spoke(120 * k + 20)
        HPen(part, bone_frame(on_axis(z0), d, t, Z)).loft(
            [[(0.10, -0.040, 0.030), (0.355, -0.040, 0.030), (0.355, 0.026, 0.030), (0.10, 0.026, 0.030)],
             [(0.08, -0.034, 0.150), (0.300, -0.034, 0.150), (0.300, 0.004, 0.150), (0.08, 0.026, 0.150)],
             [(0.03, -0.018, 0.330), (0.105, -0.018, 0.330), (0.105, 0.004, 0.330), (0.03, 0.018, 0.330)]], "safety", 0, lv=1)


# ====================================================================== moving extras
def cooler(r, body, i):
    c = FANS[i]
    p = r.part(f"Luefter{i}", c, body)
    fan(p, c - Vector((0, 0.02, 0)), Y, 0.11, FAN_R * 0.97, 6 if r.lod < 2 else 4, (0.17, 0.30), (36, 24), "rb_light", "safety", sweep=-16, thick=0.12, fine=False)
    HPen(p).lathe(c - Vector((0, 0.02, 0)), Y, [(0, -0.060), (0.13, -0.060), (0.13, 0.020), (0.09, 0.042), (0, 0.042)], "rb_iron", 18, lv=2)


def louvres(r, body):
    for i in range(6):
        y = 2.728 - i * 0.157
        p = r.part(f"Lamelle{i}", (0, y, -3.078), body)
        HPen(p, bone_frame((0, y, -3.078), X, Y, (0, 0, -1))).box((0, -0.070, 0), (1.90, 0.132, 0.022), "rb_light" if i % 2 else "rb_steel", bevel=0.006, lv=2)


def beacon(r, body, s):
    """Warning beacon on its post: dark drum with two lit lenses, so the turning reads from afar."""
    c = mir(BEACON, s)
    p = r.part("Warnleuchte_" + tag(s), c, body)
    if r.lod == 2:
        solid(p, c, Y, [(0, 0, "graphite_dark"), (0.10, 0, "glow_amber"), (0.10, 0.13, "graphite_dark"), (0, 0.198, "graphite_dark")], 18)
        return
    HPen(p).lathe(c, Y, [(0, 0), (0.090, 0), (0.090, 0.130), (0.070, 0.175), (0.040, 0.195), (0, 0.198)], "graphite_dark", 18, lv=2)
    for a in (0, 180):
        sector(p, c, Y, [(0.080, 0.025), (0.102, 0.030), (0.102, 0.125), (0.080, 0.130)], a - 58, a + 58, "glow_amber", 6, lv=2)


def stack_flap(r, body, s):
    top = mir(STACK, s)
    hinge = top + Vector((0, 0.022, -0.125))
    p = r.part("Auspuffklappe_" + tag(s), hinge, body)
    b = HPen(p)
    b.lathe(top + Vector((0, 0.010, 0)), Y, [(0, 0.024), (0.095, 0.024), (0.118, 0.008), (0.118, -0.004), (0, -0.004)], "rb_steel", 18, lv=2)
    b.box(hinge + Vector((0, -0.002, 0.02)), (0.055, 0.022, 0.09), "rb_iron", bevel=0, lv=0)
    b.tube(hinge - Vector((0.055, 0, 0)), hinge + Vector((0.055, 0, 0)), 0.018, "safety", 8, chamfer=0, lv=0)


def bunker_door(r, body, s):
    """Side door of the bunker, hinged at its upper edge."""
    f0 = flare(body, s)
    top = 0.872
    hinge = f0.at((-0.75, top, 0.050))
    p = r.part("Bunkerklappe_" + tag(s), hinge, body)
    f = flare(p, s)
    f.plate(cut(-1.272, -0.228, 0.296, top, 0.03), 0.020, 0.050, "rb_light", 0.008, lv=1)
    for u in (-1.05, -0.45):
        f.plate([(u - 0.045, 0.36), (u + 0.045, 0.36), (u + 0.045, 0.82), (u - 0.045, 0.82)], 0.045, 0.072, "safety", 0.006, lv=1)
    f.box((-0.75, 0.40, 0.056), (0.26, 0.05, 0.030), "rb_iron", bevel=0, lv=0)


def heap(r, body):
    """Ore in the bunker: a mound that the game lifts with the load."""
    w, z0, z1 = BUNKER_IN
    p = r.part("Erzhaufen", (0, BUNKER_Y[0], (z0 + z1) / 2), body)
    w, z0, z1 = w - 0.06, z0 + 0.06, z1 - 0.06
    nx, nz = ((14, 9), (7, 4), (3, 2))[r.lod]
    y0 = BUNKER_Y[0] + 0.035
    verts, faces, cols = [], [], []
    for j in range(nz + 1):
        for i in range(nx + 1):
            u, v = i / nx, j / nz
            bump = math.sin(math.pi * u) ** 0.6 * math.sin(math.pi * v) ** 0.6 if 0 < u < 1 and 0 < v < 1 else 0.0
            rough = 0.05 * math.sin(i * 5.1 + j * 2.3) * (1 if bump else 0)
            verts.append((-w + 2 * w * u, y0 + 0.13 + 0.26 * bump + rough, z0 + (z1 - z0) * v))
    q = nx + 1
    for j in range(nz):
        for i in range(nx):
            a = j * q + i
            faces += [(a, a + 1, a + q + 1), (a, a + q + 1, a + q)]
            cols += ["rb_ore"] * 2
    n = len(verts)
    verts += [(-w, y0, z0), (w, y0, z0), (w, y0, z1), (-w, y0, z1)]
    front = list(range(q))
    back = [nz * q + i for i in range(q)]
    lft, rgt = [j * q for j in range(nz + 1)], [j * q + nx for j in range(nz + 1)]
    faces += [tuple(front) + (n + 1, n), tuple(reversed(back)) + (n + 3, n + 2), tuple(reversed(lft)) + (n, n + 3), tuple(rgt) + (n + 2, n + 1), (n, n + 1, n + 2, n + 3)]
    cols += ["rb_ore"] * 5
    add_faces(p, verts, faces, cols)
    for i in range(30):
        x, zz = 1.22 * math.sin(i * 2.4 + 0.4), (z0 + z1) / 2 + 0.68 * math.sin(i * 1.7 + 1.0)
        u, v = (x + w) / (2 * w), (zz - z0) / (z1 - z0)
        y = y0 + 0.14 + 0.26 * (math.sin(math.pi * u) * math.sin(math.pi * v)) ** 0.6
        if x < -0.70 and zz > -0.75:                                        # room for the spout above
            continue
        ore(p, (x, y, zz), 0.10 + 0.05 * abs(math.sin(i * 4.3)), i + 1.3, ("rb_ore_light", "rb_ore", "rb_ore")[i % 3], lv=1 if i % 3 == 0 else 0)


def small_parts(r, body):
    # pump wheel in the bay on the left side
    c = Vector((-HULL_W - 0.062, 1.94, 0.80))
    p = r.part("Pumpenrad", c, body)
    b, ax = HPen(p), Vector((-1, 0, 0))
    b.ring(c - ax * 0.012, ax, 0.135, 0.175, -0.014, 0.022, "safety", 22, lv=1)
    b.tube(c - ax * 0.019, c + ax * 0.024, 0.045, "iron", 12, chamfer=0, lv=1)
    for k in range((3, 1, 0)[r.lod]):
        a = math.radians(60 * k)
        q = Vector((0, math.sin(a), math.cos(a)))
        HPen(p, bone_frame(c + ax * (-0.008 + 0.004 * k), ax, q, ax.cross(q))).box((0, 0, 0), (0.010, 0.29, 0.030), "rb_light", bevel=0, lv=1)
    # level pointer on the front wall of the bunker
    c = Vector((0.40, 2.50, BUNKER_IN[2] + 0.128))
    p = r.part("Fuellstandzeiger", c, body)
    if r.lod < 2:
        HPen(p).box(c, (0.13, 0.055, 0.016), "glow_cyan", bevel=0, lv=1)
    # aerial
    c = Vector((0, DECK + 0.055, -2.885))
    p = r.part("Antenne0", c, body)
    b = HPen(p)
    b.tube(c + Vector((0, -0.02, 0)), c + Vector((0, 0.09, 0)), 0.030, "safety", 10, chamfer=0, lv=1)
    b.tube(c + Vector((0, 0.08, 0)), c + Vector((0, 1.24, 0)), 0.011, "rb_iron", 6, 0.007, chamfer=0, lv=1)
    b.tube(c + Vector((0, 1.22, 0)), c + Vector((0, 1.28, 0)), 0.022, "safety", 8, chamfer=0, lv=1)
    # status lamp at the rear edge of the cab roof
    c = Vector((0, CEIL + 0.080, 0.56))
    p = r.part("Statusleuchte", c, body)
    HPen(p).lathe(c, Y, [(0, 0), (0.065, 0), (0.065, 0.045), (0.046, 0.092), (0, 0.105)], "lamp", 14, lv=2)


# ====================================================================== stage parts
PLOUGH = Vector((0, 0.96, 3.00))


def plough(r, p):
    """Stage 1, ramp profile: curved plough in front of the tracks, low in the middle, on two push arms hinged at the bow."""
    b = HPen(p)

    def profile(x, y1):
        y0, h = 0.15, y1 - 0.15
        if r.lod == 2:
            return [(x, y0, 3.72), (x, y0, 4.00), (x, y1, 3.90), (x, y1, 3.70)]
        return [(x, y0, 3.80), (x, y0 + 0.02, 4.00), (x, y0 + h * 0.30, 3.87), (x, y0 + h * 0.65, 3.82), (x, y1, 3.92), (x, y1, 3.80), (x, y0 + h * 0.5, 3.68)]
    b.loft([profile(x, y) for x, y in ((-2.20, 1.10), (-1.34, 1.20), (-0.70, 0.40), (0.70, 0.40), (1.34, 1.20), (2.20, 1.10))], "rb_steel", 0.012, angle=28.0, lv=2)
    for x0, x1 in ((-2.17, -0.74), (-0.70, 0.70), (0.74, 2.17)):            # cutting edge in three pieces
        b.box(((x0 + x1) / 2, 0.165, 3.975), (x1 - x0, 0.12, 0.09), "safety", bevel=0.012, lv=1)
    for s in (-1, 1):
        for x in (1.52, 2.05):                                              # ribs on the back
            b.plate([(s * x - 0.03, 0.22), (s * x + 0.03, 0.22), (s * x + 0.03, 1.02), (s * x - 0.03, 1.02)], 3.64, 3.80, "rb_dark", 0, lv=1)
        b.box((s * 2.195, 0.62, 3.835), (0.045, 0.84, 0.36), "safety", bevel=0.010, lv=1)
        arm = HPen(p, bone_frame((s * 1.205, 0, 0), Z, Y, X))
        arm.plate(arm.out((PLOUGH.z, PLOUGH.y, 0.095), (3.68, 0.36, 0.08), (3.68, 0.52, 0.08)), -0.038, 0.038, "safety", 0.012, lv=2)
        arm.tube((PLOUGH.z, PLOUGH.y, -0.100), (PLOUGH.z, PLOUGH.y, 0.058), 0.050, "iron", 12, chamfer=0, lv=0)


def raised_bunker(r, p):
    """Stage 2, larger hold: boarded walls on the bunker rim, open to the conveyor, corner posts and a lit scale."""
    b = HPen(p)
    w, z0, z1 = 2.00, BUNKER_IN[1] - 0.09, BUNKER_IN[2] + 0.075
    y0, y1 = BUNKER_Y[1] + 0.045, 3.80
    for s in (-1, 1):
        f = side(p, s, w)
        f.plate([(z0, y0), (z1, y0), (z1, y1 - (0.0 if s > 0 else 0.0)), (z0, y1)], -0.050, 0.0, "rb_steel", 0.008, lv=2)
        for k in range(2):                                                  # boards
            f.plate(cut(z0 + 0.10, z1 - 0.10, y0 + 0.055 + k * 0.255, y0 + 0.275 + k * 0.255, 0.03), -0.010, 0.022, "rb_light", 0, lv=1)
        for z in (-1.30, -0.76, -0.22):
            f.box((z, (y0 + y1) / 2, 0.018), (0.070, y1 - y0 - 0.02, 0.060), "rb_dark", bevel=0.008, lv=1)
        f.box(((z0 + z1) / 2, y1 + 0.008, -0.025), (z1 - z0 + 0.06, 0.075, 0.095), "safety", bevel=0.012, lv=1)
        b.box((s * (w - 0.022), (y0 + y1) / 2, z0 + 0.018), (0.105, y1 - y0 + 0.10, 0.105), "safety", bevel=0.012, lv=1)
        b.box((s * (w - 0.022), (y0 + y1) / 2, z1 - 0.018), (0.105, y1 - y0 + 0.10, 0.105), "safety", bevel=0.012, lv=1)
    b.box((0, (y0 + y1) / 2 - 0.03, z0 + 0.024), (2 * w - 0.12, y1 - y0 - 0.06, 0.046), "rb_steel", bevel=0.008, lv=2)
    b.box((0.61, (y0 + y1) / 2 - 0.10, z1 - 0.024), (2.66, y1 - y0 - 0.20, 0.046), "rb_steel", bevel=0.008, lv=2)
    b.box((-0.72, (y0 + y1) / 2 - 0.09, z1 - 0.022), (0.080, y1 - y0 - 0.16, 0.085), "safety", bevel=0.010, lv=1)
    f = side(p, 1, w)
    for i in range(3):
        f.box((-1.03 + i * 0.54, y1 + 0.004, 0.022), (0.36, 0.034, 0.016), "glow_cyan", bevel=0, lv=1)
    g = side(p, -1, w)
    for i in range(3):
        g.box((-1.03 + i * 0.54, y1 + 0.004, 0.022), (0.36, 0.034, 0.016), "glow_cyan", bevel=0, lv=1)


def big_crown(r, p):
    """Stage 3, wider bore: reamer ring behind the crown, eight swept arms with heavy bits."""
    z = CROWN_Z
    shell(p, on_axis(z), Z, [(1.335, -0.19, "rb_iron"), (1.62, -0.19, "safety"), (1.70, -0.15, "safety"), (1.70, -0.03, "rb_dark"), (1.60, 0.03, "rb_iron"), (1.335, 0.03, "rb_iron")], 48)
    for k in range(8):
        d, t = spoke(45 * k + 22.5)
        f = HPen(p, bone_frame(on_axis(z - 0.075), d, t, Z))
        f.plate([(1.50, -0.22), (1.74, -0.22), (1.86, -0.05), (1.86, 0.10), (1.50, 0.20)], -0.075, 0.095, "rb_steel", 0.012, lv=2)
        bit(p, on_axis(z - 0.045) + d * 1.83 + t * 0.02, d * 0.52 + Vector((0, 0, 0.75)) - t * 0.30, t, 0.27)
        bit(p, on_axis(z - 0.045) + d * 1.72 - t * 0.15, d * 0.42 + Vector((0, 0, 0.80)) - t * 0.42, t, 0.22)


def plasma(r, p):
    """Stage 4: four plasma lances on the shield, two cells beside it on the running boards, the coil round the flange."""
    b = HPen(p)
    for deg in (18, 66, 114, 162):
        d, t = spoke(deg)
        c = on_axis(0) + d * 1.545
        f = HPen(p, bone_frame(c, t, d, Z))
        for z in (2.80, 3.32):
            f.box((0, -0.105, z), (0.215, 0.27, 0.085), "rb_iron", bevel=0.010, lv=1 if z > 3 else 2)
        b.tube(c + Vector((0, 0, 2.66)), c + Vector((0, 0, 3.74)), 0.088, "rb_light", 18, chamfer=0.014, lv=2)
        b.tube(c + Vector((0, 0, 3.72)), c + Vector((0, 0, 3.96)), 0.060, "rb_iron", 14, chamfer=0, lv=1)
        b.ring(c, Z, 0.050, 0.082, 3.93, 4.02, "safety", 14, lv=1)
        b.lathe(c + Vector((0, 0, 3.955)), Z, [(0, 0), (0.055, 0), (0.046, 0.055), (0.020, 0.085), (0, 0.090)], "glow_magenta", 12, lv=1)
        for z in (2.96, 3.10):
            b.band(c, Z, 0.088, 0.104, z, z + 0.07, "glow_magenta", 18, lv=1)
    for s in (-1, 1):
        c = Vector((s * 1.80, 1.86, 2.80))
        if r.lod == 2:
            solid(p, c, Z, [(0, -0.46, "rb_steel"), (0.22, -0.44, "rb_steel"), (0.22, -0.17, "glow_magenta"), (0.22, 0.17, "rb_steel"), (0.22, 0.44, "rb_steel"), (0, 0.46, "rb_iron")], 24)
        shell(p, c, Z, [(0.04, -0.46, "rb_steel"), (0.17, -0.46, "rb_steel"), (0.225, -0.41, "rb_steel"), (0.225, -0.17, "rb_iron"), (0.170, -0.165, "glow_magenta"),
                        (0.170, 0.165, "rb_iron"), (0.225, 0.17, "rb_steel"), (0.225, 0.41, "rb_steel"), (0.17, 0.46, "rb_steel"), (0.04, 0.46, "rb_iron")], 24, lv=1)
        for e in (-1, 1) if r.lod < 2 else ():
            b.box(c + Vector((0, -0.24, e * 0.28)), (0.34, 0.16, 0.13), "rb_iron", bevel=0.010, lv=1)
            b.tube(c + Vector((0, 0, e * 0.40)), c + Vector((0, 0, e * 0.49)), 0.065, "safety", 12, chamfer=0.008, lv=1)
        for a in (45, 135, 225, 315):
            d, t = spoke(a)
            HPen(p, bone_frame(c + d * 0.198, t, d, Z)).box((0, 0, 0), (0.05, 0.035, 0.40), "safety", bevel=0, lv=0)
        b.hose([(s * 1.72, 1.96, 3.24), (s * 1.72, 1.96, 3.42), (s * 1.44, 2.02, 3.50), (s * 1.27, 2.02, 3.50)], 0.034, "hose", 0.10, 8, lv=0)
    coil = r.part("Plasmaspule", on_axis(FLANGE[0] - 0.05), p)
    c = on_axis(FLANGE[0] - 0.05)
    if r.lod == 2:
        shell(coil, c, Z, [(1.31, -0.13, "rb_iron"), (1.44, -0.06, "glow_magenta"), (1.44, 0.06, "rb_iron"), (1.31, 0.13, "rb_iron")], 48)
        return
    shell(coil, c, Z, [(1.310, -0.13, "rb_iron"), (1.40, -0.13, "rb_dark"), (1.440, -0.09, "rb_dark"), (1.440, 0.09, "rb_dark"), (1.40, 0.13, "rb_iron"), (1.310, 0.13, "rb_iron")], 48)
    for k in range(8):
        sector(coil, c, Z, [(1.375, -0.055), (1.472, -0.055), (1.472, 0.055), (1.375, 0.055)], 45 * k, 45 * k + 26, "glow_magenta", 4, lv=1)
        d, t = spoke(45 * k + 35.5)
        HPen(coil, bone_frame(c + d * 1.425, t, d, Z)).box((0, 0, 0), (0.13, 0.075, 0.20), "rb_steel", bevel=0.010, lv=0)


# ====================================================================== assembly
def build(r):
    r.detail = 2.0
    body = r.part("Rumpf", (0, 1.50, 0))
    tub(body), flank_right(body), flank_left(body), engine(r, body), bunker(body), shield(r, body)
    for s in (-1, 1):
        fender(body, s), service_flap(body, s)
        running_gear(r, body, s)
    conveyor(r, body)
    cab(r, body)
    t0 = r.part("Teleskop0", on_axis(4.04), body)
    t1 = r.part("Teleskop1", on_axis(4.14), t0)
    telescope(r, t0, t1)
    crn = r.part("Bohrer", on_axis(CROWN_Z), t1)
    crown(r, crn)
    for i in range(4):
        segment(r, r.part(f"Bohrsegment{i}", on_axis(SEGMENTS[i][0]), t1), i)
    pilot(r, r.part("Bohrspitze", on_axis(TIP[0]), t1))
    for i in range(2):
        cooler(r, body, i)
    for s in (-1, 1):
        stack_flap(r, body, s), beacon(r, body, s), bunker_door(r, body, s)
    louvres(r, body), door(r, body), hatch(r, body), controls(r, body)
    r.screen_normal = wiper(r, body)
    heap(r, body), small_parts(r, body)

    plough(r, r.part("Rampenschild", PLOUGH, body, stage=1))
    raised_bunker(r, r.part("Bunkermodul", (0, BUNKER_Y[1], sum(BUNKER_IN[1:]) / 2), body, stage=2))
    big_crown(r, r.part("Grosskrone", on_axis(CROWN_Z), crn, stage=3))
    plasma(r, r.part("Plasmamodul", on_axis(3.74), body, stage=4))

    motions(r)
    r.anchor("Sitzpunkt", SEAT, body)
    r.anchor("Augpunkt", EYE, body)
    r.anchor("Bohrpunkt", on_axis(TIP[1]), "Bohrspitze")
    r.anchor("Ladepunkt", (0, 3.20, -0.65), body)
    for s in (-1, 1):
        for i in reversed(range(WHEELS)):
            r.station(station(s, i), (s * TRACK_X, TRACK_Y - TRACK_R - 0.068, ROAD_Z[i]), TRAVEL, body, f"road wheel Laufrad_{tag(s)}{i} on Schwinge_{tag(s)}{i}")


# ====================================================================== motion
ALWAYS, RIDDEN, PARKED, SPEED, STEER, THROTTLE, DIG, LOAD, UNLOAD = "Always", "Ridden", "Parked", "Speed", "Steer", "Throttle", "Dig", "Load", "Unload"
FEEL = 20                                   # response per second of everything on a Travel signal: one value, or chain and wheels part


def motions(r):
    def m(name, kind, axis, lo, hi, hint, *rows):
        """rows: (move, amount, signal[, dict(ease, rate, delay, phase, pace, pitch, axis)]) for the movement table; axis: only
        where a row moves about another axis than the part's own."""
        r.motion(name, kind, axis, lo, hi, hint, [row[:3] for row in rows])
        for entry, row in zip(r.motions[name]["drive"], rows):
            entry.update(row[3] if len(row) > 3 else {})

    def spin(rad):
        return round(math.degrees(DRIVE / rad))
    # running gear: everything on WayL / WayR runs in step (degrees per metre of way), everything on Travel<n> follows the ground
    big, link, per_link = TRACK_R - TRACK_T / 2, round(PITCH, 5), round(180 / K_LINKS, 4)
    toothed = round(180 / K_LINKS / PITCH, 4)
    for s in (-1, 1):
        T = tag(s)
        way, sig = "Way" + T, [f"Travel{station(s, i)}" for i in range(WHEELS)]
        run = ("Scroll", -link, way, dict(pitch=link, axis=[0, 0, 1]))

        def rolls(name, rad, hint, degrees=None):
            m(name, "spin", X, 0, spin(rad), hint, ("Roll", degrees or round(math.degrees(1 / rad), 4), way))
        rolls("Kettenrad_" + T, big, f"r {big:.3f} m, teeth in step with the links, + rolls forward", toothed)
        rolls("Leitrad_" + T, big, f"r {big:.3f} m, in step with the links, + rolls forward", toothed)
        for i in range(WHEELS):
            m(f"Schwinge_{T}{i}", "turn", X, -SWING_TURN, round(-SWING_TURN * DROOP, 2), "trailing arm, - lifts its wheel", ("Turn", -SWING_TURN, sig[i], dict(ease=FEEL)))
            rolls(f"Laufrad_{T}{i}", ROAD_R, "road wheel, rides on its swing arm")
            m(f"KetteUnten_{T}{lower_piece(i, False)}", "slide", Y, -TRAVEL[1], TRAVEL[0], f"link under Laufrad_{T}{i}: follows the wheel, scrolls along -z when driving forward",
              ("Slide", TRAVEL[0], sig[i], dict(ease=FEEL)), run)
        for i, (_, links) in enumerate(SLOPES):
            (slide, turn), rows = SLOPE_MOVE[links], []
            rear, front = sig[i - 1] if i else None, sig[i] if i < WHEELS else None
            for at, sense in ((rear, 1), (front, -1)):
                if at:
                    rows += [("Slide", slide, at, dict(ease=FEEL, axis=[0, 1, 0])), ("Turn", sense * turn, at, dict(ease=FEEL))]
            reach = turn * (1 - DROOP) if rear and front else turn
            lo, hi = (-reach, reach) if rear and front else (turn * DROOP, turn) if rear else (-turn, -turn * DROOP)
            m(f"Kettenfuehrung_{T}{i}", "turn", X, round(lo, 2), round(hi, 2), "slope of the lower run between two wheels: height = mean, tilt = difference of its ends", *rows)
            m(f"KetteUnten_{T}{lower_piece(i, True)}", "slide", Z, -round(PITCH / 2, 4), round(PITCH / 2, 4), "links on that slope: scroll along it, -z when driving forward", run)
        for i in range(len(ROLLERS)):
            rolls(f"Stuetzrolle_{T}{i}", ROLLER_R, "return roller")
        half, turn = round(PITCH / 2, 4), round(90 / K_LINKS, 3)
        m("KetteOben_" + T, "slide", Z, -half, half, "upper run: scrolls along +z when driving forward", ("Scroll", link, way, dict(pitch=link)))
        for n in ("KetteVorn_", "KetteHinten_"):
            m(n + T, "turn", X, -turn, turn, "half round: scrolls about +x in step with the straight runs", ("ScrollTurn", per_link, way, dict(pitch=link)))
    # drill
    m("Bohrer", "spin", Z, -90, 0, "cutter crown, against the auger", ("Spin", -55, DIG), ("Spin", -6, RIDDEN))
    for i in range(4):
        m(f"Bohrsegment{i}", "spin", Z, 0, 420, "auger: all four pieces turn together, + carries the rock backwards", ("Spin", 170, DIG), ("Spin", 12, RIDDEN))
    m("Bohrspitze", "spin", Z, 0, 720, "pilot bit, fastest", ("Spin", 620, DIG), ("Spin", 30, RIDDEN))
    m("Teleskop0", "slide", Z, 0, STROKE, "first telescope stage", ("Slide", STROKE, DIG, dict(ease=2.5)))
    m("Teleskop1", "slide", Z, 0, STROKE, "second stage with thrust ring and rods; hammers while digging, so the eight rods pump",
      ("Slide", STROKE - 0.03, DIG, dict(ease=1.6)), ("Bob", 0.03, DIG, dict(ease=1.6, rate=1.6)))
    # way of the rock
    ax = (SCREW_B - SCREW_A).normalized()
    m("Foerderschnecke", "spin", tuple(ax), -260, 0, "screw conveyor, - lifts the rock from the shield to the bunker", ("Spin", -260, DIG, dict(ease=2)))
    m("Schurre", "slide", Y, -0.012, 0.012, "spout shakes the rock into the bunker", ("Bob", 0.012, DIG, dict(rate=9)))
    m("Erzhaufen", "slide", Y, 0, HEAP_LIFT, "ore rises with the load", ("Slide", HEAP_LIFT, LOAD, dict(ease=2)))
    m("Fuellstandzeiger", "slide", Y, 0, 0.48, "level pointer on the front wall of the bunker", ("Slide", 0.48, LOAD, dict(ease=2)))
    for s in (-1, 1):
        m("Bunkerklappe_" + tag(s), "turn", Z, min(0, s * FLAP_TURN), max(0, s * FLAP_TURN), "side door of the bunker, hinge at the top", ("Turn", s * FLAP_TURN, UNLOAD, dict(ease=5)))
    # cooling, exhaust, lights
    for i in range(2):
        k = 1 - 2 * i
        m(f"Luefter{i}", "spin", Y, -900, 900, "cooling fan (the two turn against each other)", ("Spin", 120 * k, ALWAYS), ("Spin", 380 * k, RIDDEN), ("Spin", 400 * k, DIG))
    m("Pumpenrad", "spin", X, 0, 900, "wheel of the hydraulic pump", ("Spin", 240, RIDDEN), ("Spin", 540, DIG))
    for T in "LR":
        m("Auspuffklappe_" + T, "turn", X, -80, 0, "exhaust flap (hinge at its rear edge), - opens; flutters under throttle",
          ("Turn", -35, RIDDEN), ("Turn", -20, THROTTLE), ("Sway", 6, THROTTLE, dict(rate=5)), ("Turn", -14, DIG), ("Sway", 5, DIG, dict(rate=3.2)))
        m("Warnleuchte_" + T, "spin", Y, 0, 540, "rotating beacon", ("Spin", 420, DIG), ("Spin", 150, RIDDEN))
        m("Suchscheinwerfer_" + T, "turn", Y, -28, 28, "search light on the cab roof looks into the curve", ("Turn", 28, STEER, dict(ease=5)))
    for i in range(6):
        m(f"Lamelle{i}", "turn", X, 0, 54, "radiator slat, + opens (lower edge out)", ("Turn", 24, SPEED), ("Turn", 30, DIG))
    # cab
    m("Kabinentuer", "turn", Y, -80, 0, "cab door (hinge at its front edge), - opens", ("Turn", -78, PARKED, dict(ease=3)))
    m("Lukendeckel", "turn", X, -70, 0, "roof hatch (hinge at the back), - opens: airs the parked cab, closed while someone drives", ("Turn", -62, PARKED, dict(ease=3)))
    m("Steuerhebel_L", "turn", Z, -18, 18, "steering lever", ("Turn", -18, STEER, dict(ease=9)))
    m("Steuerhebel_R", "turn", X, 0, 22, "drive and feed lever, + forward", ("Turn", 14, THROTTLE, dict(ease=9)), ("Turn", 8, DIG))
    m("Wischer", "turn", tuple(r.screen_normal), -45, 45, "windscreen wiper, axis = normal of the glass", ("Sway", 45, DIG, dict(rate=0.8)))
    m("Antenne0", "turn", X, -20, 20, "whip aerial, bends back with speed, trembles while digging", ("Turn", -12, SPEED), ("Sway", 4, DIG, dict(rate=4)), ("Sway", 1.5, ALWAYS))
    # stages
    m("Rampenschild", "turn", X, -5, 0, "plough: edge on the ground, lifted while driving", ("Turn", -5, SPEED, dict(ease=3)))
    m("Plasmaspule", "spin", Z, 0, 360, "plasma coil round the flange", ("Spin", 240, DIG), ("Spin", 20, ALWAYS))


# ====================================================================== preview and checks
def gear_pose(travel=(), scroll=0.0, **more):
    """Running gear as the game shows it. travel = {(side, wheel from the rear): signal}, or one value for all wheels; scroll = way of
    the chain in half links, all pieces of a side in step. more = further entries of the pose (name, turns, slides)."""
    if not isinstance(travel, dict):
        travel = {(T, i): travel or 0.0 for T in "LR" for i in range(WHEELS)}
    a, h = scroll * 90 / K_LINKS, scroll * PITCH / 2
    turns = {n + T: a for n in ("KetteVorn_", "KetteHinten_", "Kettenrad_", "Leitrad_") for T in "LR"} if scroll else {}
    slides = {"KetteOben_" + T: (0, 0, h) for T in "LR"} if scroll else {}
    for T in "LR":
        at = [travel.get((T, i), 0.0) for i in range(WHEELS)]
        for i, v in enumerate(at):
            slides[f"KetteUnten_{T}{lower_piece(i, False)}"] = (0, TRAVEL[0] * v, -h)
            turns[f"Schwinge_{T}{i}"] = -SWING_TURN * v
        for i, (_, links) in enumerate(SLOPES):
            rear, front = at[i - 1] if i else 0.0, at[i] if i < WHEELS else 0.0
            slide, turn = SLOPE_MOVE[links]
            slides[f"Kettenfuehrung_{T}{i}"] = (0, slide * (rear + front), 0)
            turns[f"Kettenfuehrung_{T}{i}"] = turn * (rear - front)
            slides[f"KetteUnten_{T}{lower_piece(i, True)}"] = (0, 0, -h)
    return dict(more, turns={**turns, **more.get("turns", {})}, slides={**slides, **more.get("slides", {})})


ROCK = {("R", 2): 1.0, ("L", 1): 1.0}                                           # one wheel of each side on a rock, the others at rest
ROUGH = {(T, i): v for T, row in (("R", (0.35, DROOP, 0.8, 0.1, -0.5)), ("L", (-0.4, 0.6, DROOP, 0.9, 0.2))) for i, v in enumerate(row)}
WASHBOARD = {(T, i): 1.0 if (i + (T == "L")) % 2 else DROOP for T in "LR" for i in range(WHEELS)}      # the steepest slopes there are


def dig_pose(grown=1.0):
    turns, slides = {}, {}
    slides["Teleskop0"] = (0, 0, STROKE * grown)
    slides["Teleskop1"] = (0, 0, STROKE * grown)
    slides["Erzhaufen"] = (0, HEAP_LIFT * 0.8, 0)
    slides["Fuellstandzeiger"] = (0, 0.38, 0)
    turns.update({**{f"Bohrsegment{i}": 40 for i in range(4)}, "Bohrer": -10, "Foerderschnecke": -70, "Auspuffklappe_L": -54, "Auspuffklappe_R": -54,
                  "Warnleuchte_L": 40, "Warnleuchte_R": 120, "Wischer": 28, "Antenne0": -6, "Steuerhebel_R": 8, "Pumpenrad": 30, **{f"Lamelle{i}": 32 for i in range(6)}})
    return dict(turns=turns, slides=slides)


POSES = {
    "graben": dig_pose(),
    "ausfahren": dig_pose(0.5),
    "geparkt": dict(turns={"Kabinentuer": -78, "Lukendeckel": -62}),
    "fahrt": gear_pose(ROUGH, 0.0, turns={"Auspuffklappe_L": -55, "Auspuffklappe_R": -55, **{f"Lamelle{i}": 30 for i in range(6)}, "Antenne0": -12, "Suchscheinwerfer_L": 26,
                         "Suchscheinwerfer_R": 26, "Steuerhebel_L": -18, "Steuerhebel_R": 22, "Rampenschild": -5}),
    "feder_ein": gear_pose(1.0), "feder_aus": gear_pose(DROOP), "feder_fels": gear_pose(ROCK), "feder_gelaende": gear_pose(ROUGH, 0.6),
    "feder_wechsel": gear_pose(WASHBOARD),
    "entladen": dict(turns={"Bunkerklappe_L": -FLAP_TURN, "Bunkerklappe_R": FLAP_TURN}, slides={"Erzhaufen": (0, HEAP_LIFT, 0), "Fuellstandzeiger": (0, 0.48, 0)}),
}
CLEAR = [
    ("graben", "Teleskop1", ("Rumpf", "Plasmamodul", "Plasmaspule", "Rampenschild", "Teleskop0")), ("ausfahren", "Teleskop1", ("Rumpf", "Plasmaspule", "Teleskop0")),
    ("graben", "Teleskop0", ("Rumpf", "Plasmaspule")), ("graben", "Bohrer", ("Rumpf", "Rampenschild", "Plasmamodul", "Teleskop1", "Bohrsegment0")),
    ("graben", "Grosskrone", ("Rumpf", "Rampenschild", "Plasmamodul", "Plasmaspule", "Teleskop0", "Teleskop1")),
    ("graben", "Foerderschnecke", ("Rumpf", "Schurre")), ("graben", "Erzhaufen", ("Rumpf", "Schurre", "Bunkermodul")),
    ("entladen", "Erzhaufen", ("Rumpf", "Schurre", "Bunkermodul", "Foerderschnecke")), ("entladen", "Bunkerklappe_L", ("Rumpf", "Bunkermodul")),
    ("entladen", "Bunkerklappe_R", ("Rumpf", "Bunkermodul")), ("entladen", "Fuellstandzeiger", ("Rumpf", "Bunkermodul")),
    ("fahrt", "Rampenschild", ("Rumpf", "Grosskrone", "Bohrer", "KetteVorn_L", "KetteVorn_R", "Teleskop1", "Plasmamodul")),
    ("fahrt", "Lamelle0", ("Rumpf", "Lamelle1")), ("graben", "Lamelle3", ("Rumpf", "Lamelle2", "Lamelle4")),
    *[(pose, f"Laufrad_{T}{i}", ("Rumpf", *[f"KetteUnten_{T}{k}" for k in range(2 * i, 2 * i + 3)]))
      for pose in ("feder_ein", "feder_aus", "feder_fels", "feder_gelaende", "feder_wechsel") for T in "LR" for i in range(WHEELS)],
    ("fahrt", "Suchscheinwerfer_L", ("Rumpf", "Lukendeckel")), ("fahrt", "Suchscheinwerfer_R", ("Rumpf", "Lukendeckel")),
    ("geparkt", "Kabinentuer", ("Rumpf",)), ("geparkt", "Lukendeckel", ("Rumpf", "Statusleuchte", "Bunkermodul")), ("graben", "Wischer", ("Rumpf",)),
]

# Exceptions of the geometry audit (fahrzeug_audit.py): (kind, moving part, other part, where, radius, reason)
_CHAIN = "one chain: its pieces scroll in step and follow the wheels together, never one alone; the common way is checked in the groups Kette and Federung"
_GROUND = "wheel and chain follow the ground on the same signal Travel<n>, never one alone; the common way is checked in the group Federung"
_SLOPE = "the slope tilts only together with its slide, which holds its end at the bend; the common way is checked in the group Federung"
AUDIT_ALLOW = (
    ("motion", "Kette[UO]*", "Kette*", None, 0, _CHAIN),
    ("motion", "Kette[VH]*", "Kette*", None, 0, _CHAIN),
    ("motion", "Kettenfuehrung_?0", "Kettenrad_?", None, 0, _SLOPE),
    ("motion", "Kettenfuehrung_?5", "Leitrad_?", None, 0, _SLOPE),
    ("motion", "KetteUnten_*", "Laufrad_*", None, 0, _GROUND),
    ("motion", "Schwinge_*", "KetteUnten_*", None, 0, _GROUND),
)

_RF = Vector((SEAT.x, FLOOR, SEAT.z))
RIDER = {k: tuple(_RF + Vector(v)) for k, v in {
    "hip": (0, 0.50, 0.0), "chest": (0, 1.10, 0.05), "head": (0, 1.40, 0.07), "thigh": (0.12, 0.48, 0.0), "knee": (0.17, 0.13, 0.06), "ankle": (0.17, 0.10, -0.36),
    "toe": (0.17, 0.06, -0.48), "shoulder": (0.24, 1.14, 0.03), "elbow": (0.37, 0.88, 0.14), "hand": (0.31, 0.86, 0.44)}.items()}
RIDER_CLEAR = {"at": "Sitzpunkt", "pose": "kneel", "figure": "Yellow", "hands": {"L": (-0.34, 3.21, 1.892), "R": (0.34, 3.21, 1.892)}, "poses": ("fahrt", "graben", "ausfahren")}
# parts that move at the same time, driven through their ranges in step
AUDIT_GROUPS = (
    {"name": "Graben", "poses": ("ausfahren", "graben")}, {"name": "Fahren", "poses": ("fahrt",)},
    {"name": "Entladen", "poses": ("entladen",)}, {"name": "Geparkt", "poses": ("geparkt",)},
    {"name": "Kette", "poses": tuple(gear_pose(0.0, f, name=f"{f:+.2f} half link") for f in (-1.0, -0.66, -0.33, 0.33, 0.66, 1.0))},
    {"name": "Federung", "poses": tuple(gear_pose(travel, f, name=f"{label}, {f:+.1f} half link") for label, travel in
                                        (("in", 1.0), ("half in", 0.5), ("half out", DROOP / 2), ("out", DROOP), ("rock", ROCK), ("rough", ROUGH), ("washboard", WASHBOARD))
                                        for f in (0.0, -1.0, 0.5, 1.0))},
    ("Teleskop0", "Teleskop1"), ("Luefter0", "Luefter1"), ("Bohrer", "Bohrsegment0", "Bohrsegment1", "Bohrsegment2", "Bohrsegment3", "Bohrspitze"),
    tuple(f"Lamelle{i}" for i in range(6)), ("Erzhaufen", "Foerderschnecke", "Schurre"),
)
MID = (0, 1.95, 1.8)
SHOTS = (
    ("vorne", dict(target=MID, yaw=218, pitch=16, distance=17.5, stage=0)),
    ("vorne_links", dict(target=MID, yaw=140, pitch=18, distance=17.5, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=3, distance=17.5, stage=0)),
    ("seite_links", dict(target=MID, yaw=90, pitch=3, distance=17.5, stage=0)),
    ("hinten", dict(target=MID, yaw=38, pitch=20, distance=17.5, stage=0)),
    ("hinten_links", dict(target=MID, yaw=-36, pitch=24, distance=17.5, stage=0)),
    ("oben", dict(target=MID, yaw=90, pitch=78, distance=18.0, stage=0)),
    ("front", dict(target=MID, yaw=180, pitch=4, distance=17.0, stage=0)),
    ("ausbau", dict(target=MID, yaw=142, pitch=18, distance=17.5, stage=4)),
    ("ausbau_hinten", dict(target=MID, yaw=38, pitch=22, distance=17.5, stage=4)),
    ("graben", dict(target=(0, 1.95, 2.2), yaw=215, pitch=14, distance=19.0, stage=4, pose="graben")),
    ("graben_hinten", dict(target=(0, 1.95, 2.2), yaw=-40, pitch=20, distance=19.0, stage=0, pose="graben")),
    ("entladen", dict(target=(0, 2.4, -0.6), yaw=-52, pitch=20, distance=11.0, stage=2, pose="entladen")),
    ("geparkt", dict(target=(0.4, 2.8, 1.0), yaw=-58, pitch=16, distance=10.0, stage=0, pose="geparkt")),
    ("fahrer", dict(target=(0.2, 3.1, 1.2), yaw=-68, pitch=12, distance=7.5, stage=0, dummy=True, pose="fahrt")),
    ("fahrer_hinten", dict(target=(0, 3.2, 1.2), yaw=14, pitch=22, distance=8.0, stage=0, dummy=True, pose="fahrt")),
    ("cockpit", dict(eye=tuple(EYE + Vector((0, 0.05, -0.62))), target=(0, 3.0, 2.6), fov=80, stage=0)),
    ("bohrkopf", dict(target=(0, 2.0, 5.2), yaw=212, pitch=8, distance=7.5, stage=0)),
    ("vortrieb", dict(target=(0, 2.2, 4.2), yaw=236, pitch=18, distance=7.0, stage=0, pose="graben")),
    ("kette", dict(target=(1.7, 0.8, 0.3), yaw=-70, pitch=6, distance=8.0, stage=0)),
    ("lauf_ruhe", dict(target=(1.9, 0.75, 0.3), yaw=-90, pitch=4, distance=8.0, stage=0)),
    ("lauf_ein", dict(target=(1.9, 0.75, 0.3), yaw=-90, pitch=4, distance=8.0, stage=0, pose="feder_ein")),
    ("lauf_aus", dict(target=(1.9, 0.75, 0.3), yaw=-90, pitch=4, distance=8.0, stage=0, pose="feder_aus")),
    ("lauf_fels", dict(target=(1.9, 0.75, 0.3), yaw=-90, pitch=4, distance=8.0, stage=0, pose="feder_fels")),
    ("lauf_wechsel", dict(target=(1.9, 0.75, 0.3), yaw=-90, pitch=4, distance=8.0, stage=0, pose="feder_wechsel")),
    ("lauf_links", dict(target=(-1.9, 0.75, 0.3), yaw=90, pitch=4, distance=8.0, stage=0, pose="feder_fels")),
    ("bein_ruhe", dict(target=(1.9, 0.75, 0.0), yaw=-62, pitch=10, distance=3.6, stage=0)),
    ("bein_ein", dict(target=(1.9, 0.75, 0.0), yaw=-62, pitch=10, distance=3.6, stage=0, pose="feder_ein")),
    ("bein_aus", dict(target=(1.9, 0.75, 0.0), yaw=-62, pitch=10, distance=3.6, stage=0, pose="feder_aus")),
    ("bein_fels", dict(target=(1.9, 0.60, 0.25), yaw=-68, pitch=8, distance=4.0, stage=0, pose="feder_fels")),
    ("gelaende", dict(target=(0, 1.6, 1.0), yaw=-50, pitch=12, distance=15.0, stage=0, pose="feder_gelaende")),
    ("lauf_lod1", dict(target=(1.9, 0.75, 0.3), yaw=-70, pitch=8, distance=9.0, stage=0, level=1, pose="feder_fels")),
    ("lauf_lod2", dict(target=(1.9, 0.75, 0.3), yaw=-70, pitch=8, distance=9.0, stage=0, level=2, pose="feder_fels")),
    ("foerderer", dict(target=(-1.2, 3.1, 1.0), yaw=62, pitch=32, distance=6.5, stage=0)),
    ("heck", dict(target=(0, 2.4, -2.4), yaw=24, pitch=28, distance=8.0, stage=0)),
    ("lod0", dict(target=MID, yaw=218, pitch=16, distance=17.5, stage=4)),
    ("lod1", dict(target=MID, yaw=218, pitch=16, distance=17.5, stage=4, level=1)),
    ("lod2", dict(target=MID, yaw=218, pitch=16, distance=17.5, stage=4, level=2)),
    ("lod1_hinten", dict(target=MID, yaw=38, pitch=20, distance=17.5, stage=0, level=1)),
    ("lod2_hinten", dict(target=MID, yaw=38, pitch=20, distance=17.5, stage=0, level=2)),
)
# the sprung hull (KIT_READY.md, Federung): a heavy machine, slow and well damped
SUSPENSION = dict(frequency=1.1, damping=0.75, heave=0.05, pitch=1.4, roll=1.6, dive=0.9, lean=0.7)
RIG = {"leans": False, "driveSpeed": DRIVE, "drillAxis": [0, AXIS_Y, 0], "stroke": STROKE, "riderFeet": FLOOR, "seat": [round(c, 3) for c in SEAT],
       "eye": [round(c, 3) for c in EYE],
       "track": {"pitch": round(PITCH, 5), "degreesPerLink": round(180 / K_LINKS, 4), "radius": round(TRACK_R, 5), "gauge": 2 * TRACK_X,
                 "forward": {"KetteUnten": "-z", "KetteOben": "+z", "KetteVorn": "+x", "KetteHinten": "+x"},
                 "lowerRun": {"slopes": "Kettenfuehrung_* (slide, tilt) > KetteUnten_* even (scroll)", "wheels": "KetteUnten_* odd (slide + scroll)"}}}
