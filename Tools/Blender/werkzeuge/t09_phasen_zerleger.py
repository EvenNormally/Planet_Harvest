"""09 Phasen-Zerleger (AlienTool_PhaseSplitter), new design "Der Tunnel im Modell", accent mint.

IDEA    The tool shows in small what it is about to do. Two portals ride on a pair of long blades: the first click sends the end portal
        forward and a cage of light spans the stretch between the two, that is the tunnel, held in the hand. The second click lets the
        start portal rush after it: the stretch between them vanishes, and with it the rock.
        The blades are cut into slices, dark and pearl by turns. At rest the pattern of one is half a period ahead of the other, they are
        out of phase; armed they slide until the pattern of both is one. Then the cut shears them past each other.
SHAPE   Slim, upright and sharp: a drop with an iris towards the player, a crown of two nested portals, two blades with a slot between
        them. The player looks down that slot like down a sight. Blades, prism and portals touch nothing; the field holds them. The
        start portal is the smaller one and fits into the end portal, so the stretch between them can really become nothing.
STUFF   Mint mother-of-pearl and deep petrol slices in the blades, bone-coloured portals, night-dark grip, mint light.

MOTION  (input -> part)
  held       blades drift against each other, a ripple runs through the shutter, the iris breathes, the prism turns slowly
  mark       (first click until the second) iris and shutter open, so the light in the slot shows; the blades slide into phase; the end
             portal runs to the front and turns on the way, the tunnel of light grows behind it; the prism whirls up
  shot       (second click, the cut) the start portal shoots after it and swallows the tunnel, the blades shear, the shutter snaps shut,
             a sickle of light flashes between the tips; then both portals glide home as one crown
  charge     (0 after the cut, 1 when ready again) the light of the blades drains and comes back

`mark` falls exactly as fast as `shot` rises: the end portal stays in front while the start portal comes, and the tunnel of light always
reaches from one to the other.

PARTS   Gehaeuse (static) · Klinge_L/R > Phasenlicht_L/R, the blades and the light in their cuts · Lamelle_1..6 the shutter in the
        slot · Portal_Start, Portal_Ende · Tunnelfeld · Schnittsichel · Prisma · Iris_1/2 · Ader_1/2/3 light from the iris forward.
Unity space, metres, +Z = working direction, origin = middle of the grip.
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K
from t08_formen import (Detail, curve, even, frame_m, geo_ball, geo_band, geo_cord, geo_inlay, geo_limb, geo_shard, geo_shell, geo_skin,
                        geo_torus, hump, lin, pick, play)

NAME = "AlienTool_PhaseSplitter"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienPhaseSplitter"

# ---- contract with the kit (KIT_READY.md)
OLD_SIZE = (0.175, 0.270, 0.553)     # this design; the one before was 0.196 x 0.273 x 0.533
SLOTS_MAX = 4
BUDGET = (35000, 8000, 2000)

K.PALETTE.update({
    "ps_perl": ((0.84, 0.95, 0.91), K.ALIEN),
    "ps_perl_tief": ((0.50, 0.74, 0.72), K.ALIEN),
    "ps_petrol": ((0.10, 0.29, 0.34), K.ALIEN),
    "ps_klinge": ((0.20, 0.47, 0.50), K.ALIEN),
    "ps_bein": ((0.95, 0.90, 0.80), K.ALIEN),
    "ps_nacht": ((0.08, 0.11, 0.14), K.JOINT),
    "glow_mint_hell": ((0.45, 1.00, 0.74), K.CRYSTAL),
    "glow_mint_mitte": ((0.16, 0.84, 0.54), K.CRYSTAL),
    "glow_mint_tief": ((0.05, 0.56, 0.38), K.CRYSTAL),
})

AY = 0.090                          # height of the axis above the middle of the grip
AXIS = Vector((0, AY, 0))
# ---- blades
SLOT = 0.0235                       # inner faces of the blades left and right of the axis
Z0, Z1, TIP = 0.108, 0.508, 0.456
PEARL, DARK, CUT = 0.0310, 0.0170, 0.0022       # one period of the pattern: a pearl slice, a cut, a dark slice, a cut
SHIFT = (PEARL + DARK + 2 * CUT) / 4            # each blade slides this far until both patterns are one
LEAN = 0.50                         # the cuts lean forward at the top
WIDE = [(0.108, 0.0095), (0.150, 0.0168), (0.210, 0.0200), (0.300, 0.0188), (0.390, 0.0136), (0.460, 0.0066), (0.508, 0.0013)]
HIGH = [(0.108, 0.0120), (0.150, 0.0252), (0.210, 0.0325), (0.300, 0.0312), (0.390, 0.0230), (0.460, 0.0112), (0.508, 0.0016)]
DROP = [(0.108, 0.0), (0.250, 0.0), (0.340, -0.0025), (0.420, -0.0095), (0.508, -0.0230)]
# ---- portals
R_START, R_END = 0.0622, 0.0730     # the start portal fits through the end portal
ZA, ZE = 0.1260, 0.1340             # rest planes: together they form one crown
RUN = 0.2550                        # way to the front
FIELD_R = 0.0545
# ---- shutter
LAMELLAE = 6
LZ0, LPITCH, LY = 0.1560, 0.0350, AY + 0.0220
OPEN = tuple(lin(46.0, 64.0, i / 5) for i in range(6))
PRISMA = Vector((0, AY + 0.0010, 0.3860))
SICHEL = Vector((0, AY - 0.0060, 0.4400))

PIVOTS = {"Portal_Start": (0, AY, ZA), "Portal_Ende": (0, AY, ZE), "Tunnelfeld": (0, AY, ZA), "Prisma": tuple(PRISMA), "Schnittsichel": tuple(SICHEL)}
PIVOTS.update({f"Lamelle_{_i + 1}": (0, LY, round(LZ0 + LPITCH * _i, 5)) for _i in range(LAMELLAE)})

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
PROFILE = {"spin_up": 0.16, "spin_down": 1.0, "hold": 0.6, "shot_rise": 0.16, "shot_fall": 1.1, "mark_rise": 0.35, "mark_fall": 0.16}
HAND = {"scale": 0.96}
RECHARGE = 1.6                      # HandToolCatalog: Repeat of the splitter, for the preview take
FLASH = 1.45
RIG = []
for _n, _s, _ph in (("Klinge_L", 1, 0.0), ("Klinge_R", -1, 0.0)):
    RIG += [{"part": _n, "kind": "slide", "by": "mark", "axis": [0, 0, _s], "idle": 0.0, "work": round(SHIFT, 5), "pulse_idle": 0.0032, "pulse_work": 0.0,
             "hz_idle": 0.25, "hz_work": 0.25},
            {"part": _n, "kind": "slide", "by": "shot", "axis": [0, 0, _s], "idle": 0.0, "work": round(-SHIFT, 5)}]
for _n, _ph in (("L", 0.0), ("R", 0.5)):
    RIG.append({"part": f"Phasenlicht_{_n}", "kind": "glow", "by": "charge", "idle": 0.4, "work": 2.4, "pulse_idle": 0.0, "pulse_work": 0.8,
                "hz_idle": 0.25, "hz_work": 0.25, "phase": _ph})
for _i in range(LAMELLAE):          # a positive turn about +X (Unity) lowers the front edge: open, the player looks along the lamella
    RIG.append({"part": f"Lamelle_{_i + 1}", "kind": "swing", "by": "mark", "axis": [1, 0, 0], "idle": 5.0, "work": round(OPEN[_i], 3),
                "pulse_idle": 5.0, "pulse_work": 1.5, "hz_idle": 0.25, "hz_work": 2.0, "phase": round(-_i / 6, 5)})
RIG += [
    {"part": "Portal_Start", "kind": "slide", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": RUN},
    {"part": "Portal_Start", "kind": "swing", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": -120.0},
    {"part": "Portal_Ende", "kind": "slide", "by": "mark", "axis": [0, 0, 1], "idle": 0.0, "work": RUN},
    {"part": "Portal_Ende", "kind": "swing", "by": "mark", "axis": [0, 0, 1], "idle": 0.0, "work": 60.0},
    {"part": "Portal_Ende", "kind": "slide", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": RUN},
    {"part": "Portal_Ende", "kind": "swing", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": 60.0},
    {"part": "Tunnelfeld", "kind": "slide", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": RUN},
    {"part": "Tunnelfeld", "kind": "spin", "by": "mark", "axis": [0, 0, 1], "idle": 0, "work": 150},
    {"part": "Tunnelfeld", "kind": "scale", "by": "mark", "axis": [0, 0, 1], "idle": 0.0, "work": 1.0},
    {"part": "Tunnelfeld", "kind": "glow", "by": "mark", "idle": 1.6, "work": 2.8, "pulse_idle": 0.0, "pulse_work": 0.8, "hz_idle": 2.0, "hz_work": 2.0},
    {"part": "Schnittsichel", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 0.0, "work": FLASH},
    {"part": "Schnittsichel", "kind": "glow", "by": "shot", "idle": 2.0, "work": 4.5},
    {"part": "Prisma", "kind": "spin", "by": "mark", "axis": [0, 0, 1], "idle": 45, "work": 720},
    {"part": "Prisma", "kind": "spin", "by": "shot", "axis": [0, 0, 1], "idle": 0, "work": 1200},
    {"part": "Prisma", "kind": "glow", "by": "mark", "idle": 1.8, "work": 4.0, "pulse_idle": 0.4, "pulse_work": 0.0, "hz_idle": 0.25, "hz_work": 0.25},
    {"part": "Iris_1", "kind": "swing", "by": "mark", "axis": [0, 0, 1], "idle": 1.5, "work": 15.0, "pulse_idle": 1.5, "pulse_work": 0.0, "hz_idle": 0.25,
     "hz_work": 0.25},
    {"part": "Iris_2", "kind": "swing", "by": "mark", "axis": [0, 0, -1], "idle": 1.5, "work": 15.0, "pulse_idle": 1.5, "pulse_work": 0.0, "hz_idle": 0.25,
     "hz_work": 0.25},
]
for _i in range(3):                 # light runs from the iris forward, faster while a tunnel is being laid out
    RIG.append({"part": f"Ader_{_i + 1}", "kind": "glow", "by": "mark", "idle": 1.6, "work": 3.2, "pulse_idle": 0.7, "pulse_work": 1.3,
                "hz_idle": 0.25, "hz_work": 2.5, "phase": round(-0.2 * _i, 5)})

IDLE_FRAMES, AIM_FRAMES, AFTER_FRAMES = 192, 24, 42     # 8 s idle: two breaths, one turn of the prism
STRIKE = 1 + IDLE_FRAMES + AIM_FRAMES
AIM = 1 + IDLE_FRAMES
AUDIT_GROUPS = (
    {"name": "Anvisieren und Schnitt", "poses": tuple({"frame": f} for f in (
        1, 30, 60, AIM + 1, AIM + 2, AIM + 3, AIM + 4, AIM + 5, AIM + 6, AIM + 8, STRIKE - 1, STRIKE, STRIKE + 1, STRIKE + 2, STRIKE + 3, STRIKE + 4, STRIKE + 6,
        STRIKE + 10, STRIKE + 14, STRIKE + 18, STRIKE + 22, STRIKE + 26, STRIKE + 29))},
)

# review cameras (tag, yaw, pitch)
VIEWS = (("1_vorne-schraeg", 142.0, 18.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 26.0, 30.0))
SHOTS = (("oben", dict(yaw=0, pitch=80, frame=1)), ("vorne", dict(yaw=180, pitch=4, frame=1)), ("hinten", dict(yaw=2, pitch=10, frame=1)),
         ("anvisieren", dict(yaw=40, pitch=26, frame=STRIKE - 1)), ("schnitt", dict(yaw=142, pitch=18, frame=STRIKE + 2)),
         ("schnitt_hinten", dict(yaw=26, pitch=30, frame=STRIKE + 4)), ("heimweg", dict(yaw=60, pitch=16, frame=STRIKE + 15)))
NEAR = ((20, 28, (0, .10, .02), .36), (30, 50, (0, .10, .24), .36), (140, 18, (0, .09, .40), .36), (100, 6, (0, .06, .10), .5))


def polar(r, deg, z):
    a = math.radians(deg)
    return Vector((r * math.cos(a), AY + r * math.sin(a), z))


# ------------------------------------------------------------------ seed: body, iris, keel
SEED = [(-0.0440, 0.0330), (-0.0300, 0.0362), (-0.0100, 0.0352), (0.0150, 0.0300), (0.0450, 0.0215), (0.0700, 0.0158), (0.0880, 0.0132)]


def seed(body, light):
    m = Matrix.Translation(AXIS)
    zs = pick([-0.0440 + 0.0110 * i for i in range(12)] + [0.0860], [-0.0440, -0.025, -0.002, 0.024, 0.050, 0.072, 0.086], [-0.0440, -0.005, 0.040, 0.086])
    profile = [(0.0, -0.0262), (0.0288, -0.0262), (0.0294, -0.0280), (0.0302, -0.0430), (0.0318, -0.0462), (0.0340, -0.0462)] + \
              [(curve(SEED, z), z) for z in zs] + [(0.0, 0.0905)]
    if Detail.lod == 2:
        profile = [(0.0, -0.0262), (0.0300, -0.0262), (0.0318, -0.0462)] + [(curve(SEED, z), z) for z in zs] + [(0.0, 0.0905)]
    body.lathe(m, profile, "ps_petrol", n=pick(40, 36, 27))
    # the light behind the iris
    light.lathe(m, [(0.0, -0.0314), (0.0120, -0.0311), (0.0235, -0.0296), (0.0258, -0.0255), (0.0, -0.0248)], "glow_mint_hell", n=pick(30, 26, 20))
    # leaves of shell wind round the seed, light and dark petrol show between them
    count = pick(5, 5, 5)
    lift = pick(0.0024, 0.0030, 0.0058)
    for i in range(count):
        if Detail.lod == 2 and i == 3:
            continue                        # lies on the root of the grip, nobody sees it from afar
        mid = math.radians(90 + 360 * i / count)

        def surf(u, v, mid=mid):
            x = 2 * u - 1
            z = lin(-0.0395, 0.0830, v + pick(0.06, 0.06, 0.0) * (1 - 2 * v) * abs(x) ** 2.2)
            half = math.pi / count * (0.34 + 0.52 * hump(0.16 + 0.84 * v) ** 0.8)
            a = mid - 1.25 * v + x * half
            r = curve(SEED, z) + lift + 0.0030 * hump(v) * (1 - x) / 2
            return Vector((r * math.cos(a), AY + r * math.sin(a), z))
        body.add(geo_shell(surf, pick(10, 4, 2), pick(16, 6, 3), 0.0026), None, "ps_perl" if i % 2 == 0 else "ps_perl_tief")
        if Detail.lod < 1:
            def groove(t, s, h, mid=mid):
                v, z = lin(0.10, 0.90, t), lin(-0.0395, 0.0830, lin(0.10, 0.90, t))
                rad = curve(SEED, z)
                a = mid + math.pi / count - 1.25 * v + s / rad
                return Vector(((rad + h) * math.cos(a), AY + (rad + h) * math.sin(a), z))
            light.add(geo_inlay(groove, lambda t: 0.0005 + 0.0005 * hump(t), 18, 0.0009, 0.0014), None, "glow_mint_mitte")
    # rim round the iris
    body.add(geo_band(0.0322, lambda a: 0.0028, lambda a: 0.0030, pick(44, 22, 12), pick(8, 5, 4), 2.2), m @ Matrix.Translation((0, 0, -0.0458)), "ps_bein")


def iris_leaf(part, z, turn, color):
    """Rosette with six leaves and six windows of the same width."""
    poly = []
    for i in range(6):
        a = math.radians(60 * i + turn)
        for r, d in ((0.0050, -14.0), (0.0120, -13.6), (0.0262, -13.6), (0.0272, -7.0), (0.0275, 0.0), (0.0272, 7.0), (0.0262, 13.6), (0.0120, 13.6), (0.0050, 14.0)):
            if Detail.lod and abs(d) in (7.0, 13.6) and r != 0.0262:
                continue
            poly.append((r * math.cos(a + math.radians(d)), r * math.sin(a + math.radians(d))))
    part.prism(Matrix.Translation(AXIS + Vector((0, 0, z))), poly, -0.0010, 0.0010, color, bevel=0.0004)


KEEL = even([(0, AY - 0.0150, 0.0700), (0, AY - 0.0150, 0.1400), (0, AY - 0.0150, 0.2400), (0, AY - 0.0165, 0.3300), (0, AY - 0.0230, 0.3900)])


def keel(body, veins):
    """Backbone between the blades; the light on its crest runs in three stretches to the prism."""
    def path(t):
        return curve(KEEL, t)

    def high(t):
        return 0.0100 * (1 - 0.45 * t ** 3)
    body.add(geo_limb(path, lambda t: Vector((0, 1, 0)), lambda t: 0.0115 * (1 - 0.55 * t ** 2), high, lambda t: 0.0125 * (1 - 0.55 * t ** 2), rows=pick(22, 9, 5),
                      n=pick(14, 7, 5), e0=0.03, e1=0.05, box=2.3), None, "ps_nacht")
    if Detail.lod < 2:
        for i, (a, b) in enumerate(((0.12, 0.36), (0.39, 0.62), (0.65, 0.88))):
            def on(t, s, h, a=a, b=b):
                u = lin(a, b, t)
                return path(u) + Vector((s, high(u) + h, 0))
            veins[i].add(geo_inlay(on, lambda t: 0.0036 * (1 - 0.25 * t), pick(8, 4, 2), 0.0010, 0.0030), None, "glow_mint_hell" if i % 2 else "glow_mint_mitte")
        # ribs of bone cross the light, one below every lamella
        for i in range(LAMELLAE if Detail.lod == 0 else 0):
            z = LZ0 + LPITCH * (i - 0.5)
            u = (z - 0.0700) / 0.3200
            c = path(u)
            body.add(geo_limb(lambda t: Vector((0.0130 * math.cos(math.pi * t), c.y - 0.0010 + (high(u) + 0.0025) * math.sin(math.pi * t), z)),
                              lambda t: Vector((math.cos(math.pi * t), math.sin(math.pi * t), 0)), lambda t: 0.0016, lambda t: 0.0013, rows=12, n=6, e0=0.04, e1=0.04),
                     None, "ps_bein")


# ------------------------------------------------------------------ blades in slices
def section(z, side, scale=1.0):
    """Cross section of a blade at z: a flat face to the slot, cut facets outside."""
    w, h, y0 = curve(WIDE, z), curve(HIGH, z), curve(DROP, z)
    pts = ((0.0, -0.70), (0.0, 0.62), (0.34, 1.0), (0.78, 0.62), (1.0, 0.06), (0.74, -0.52), (0.30, -1.0))
    cx, cy = 0.42, -0.04
    return [(side * (SLOT + w * (cx + (x - cx) * scale)), AY + y0 + h * (cy + (y - cy) * scale)) for x, y in pts]


def slab(z0, z1, side, rim=0.0014):
    """One slice between two leaning cuts with a fine bevel round both faces."""
    rings = []
    inset = 0.90
    for z, scale in ((z0, inset), (z0 + rim, 1.0), (z1 - rim, 1.0), (z1, inset)) if Detail.lod < 1 else ((z0, 1.0), (z1, 1.0)):
        rings.append([Vector((x, y, z + LEAN * (y - AY))) for x, y in section(z, side, scale)])
    return geo_skin(rings)


def blade(part, light, side, offset):
    """offset = start of the pattern; both blades have the same outline, only the cuts differ."""
    if Detail.lod == 2:                 # from afar one body in the mean colour of the pattern
        part.add(geo_skin([[Vector((x, y, z + LEAN * (y - AY) * k)) for x, y in section(z, side)] for z, k in
                           ((Z0, 1.0), (0.150, 1.0), (0.230, 1.0), (0.330, 1.0), (0.430, 0.6), (Z1, 0.0))]), None, "ps_perl_tief")
        return
    c, i = Z0 + offset - (PEARL + DARK + 2 * CUT), 0
    while c < TIP:
        long = (PEARL, DARK)[i % 2]
        a, b, color = max(c, Z0), c + long, ("ps_perl", "ps_klinge")[i % 2]
        c, i = b + CUT, i + 1
        if b - a < 0.007:
            continue
        if c < TIP:
            part.add(slab(a, b, side), None, color)
            continue
        # the point: one long slice that runs out to an edge
        rings = [[Vector((x, y, zz + LEAN * (y - AY) * (1 - t) + LEAN * curve(DROP, a) * t)) for x, y in section(zz, side, s)]
                 for zz, s, t in ((a, 0.90, 0.0), (a + 0.0014, 1.0, 0.0), (lin(a, Z1, 0.4), 1.0, 0.3), (lin(a, Z1, 0.75), 1.0, 0.65), (Z1, 1.0, 1.0))]
        part.add(geo_skin(rings), None, color)
    # light inside, it stands in the cuts
    zs = pick((0.120, 0.140, 0.170, 0.210, 0.260, 0.310, 0.360, 0.400, 0.425, 0.440), (0.120, 0.150, 0.185, 0.240, 0.310, 0.380, 0.435), ())
    light.add(geo_skin([[Vector((x, y, z + LEAN * (y - AY))) for x, y in section(z, side, 0.74)] for z in zs]), None, "glow_mint_hell")


# ------------------------------------------------------------------ shutter, prism, sickle
def lamella(part, i):
    z0 = LZ0 + LPITCH * i

    def surf(u, v):
        x = 2 * u - 1
        s = lin(-1, 1, v)
        half = 0.0196 * (1 - 0.16 * abs(s) ** 3)
        length = 0.0158 * (1 - 0.10 * x * x)
        return Vector((x * half, LY + 0.0030 * (1 - x * x) - 0.0012 * s * s, z0 + s * length))
    part.add(geo_shell(surf, pick(10, 5, 2), pick(8, 3, 2), 0.0024), None, "ps_perl" if i % 2 == 0 else "ps_perl_tief")
    if Detail.lod == 2:
        return
    # its axle: a slim dark spindle with a drop of light at both ends
    m = frame_m((0, LY - 0.0010, z0), (0, 0, 1), (0, 1, 0), (-1, 0, 0))
    part.lathe(m, [(0.0, -0.0196), (0.0016, -0.0190), (0.0030, -0.0100), (0.0034, 0.0), (0.0030, 0.0100), (0.0016, 0.0190), (0.0, 0.0196)], "ps_petrol", n=pick(10, 10, 14))
    if Detail.lod < 1:
        def edge(t, s, h):
            x = lin(-0.72, 0.72, t)
            return surf((x + 1) / 2, 0.80) + Vector((0, 0.0012 + h, s))
        part.add(geo_inlay(edge, lambda t: 0.0006 + 0.0010 * hump(t, 0.5), 8, 0.0008, 0.0012), None, "glow_mint_mitte")


def prism(part):
    part.add(geo_shard(0.0330, 0.0230, 0.0120, 6, 1.0, 0.20, 0.35), Matrix.Translation(PRISMA), "glow_mint_hell")
    if Detail.lod < 2:
        part.add(geo_band(0.0142, lambda a: 0.0011, lambda a: 0.0016 + 0.0010 * math.cos(3 * a), pick(30, 14, 8), pick(6, 4, 4), 2.0),
                 Matrix.Translation(PRISMA + Vector((0, 0, 0.0010))), "glow_mint_mitte")


def sickle(part):
    """The cut itself: a crescent of light that stands upright between the tips."""
    def path(t):
        a = math.radians(lin(-78, 78, t))
        return SICHEL + Vector((0, 0.0400 * math.sin(a), 0.0100 + 0.0420 * math.cos(a) - 0.0100))
    part.add(geo_limb(path, lambda t: path(t) - SICHEL, lambda t: 0.0006 + 0.0022 * hump(t), lambda t: 0.0006 + 0.0070 * hump(t), lambda t: 0.0006 + 0.0190 * hump(t, 1.4),
                      rows=pick(26, 12, 6), n=pick(10, 6, 4), e0=0.02, e1=0.02, box=1.7), None, "glow_mint_hell")


# ------------------------------------------------------------------ portals and the tunnel between them
def portal(part, z, R, thick, count, reach, ahead):
    """Ring round the blades with leaves that lie along the way it goes: those of the start point forward, those of the end back."""
    m = Matrix.Translation((0, AY, z))
    part.add(geo_band(R, lambda a: thick, lambda a: 0.0058 + 0.0016 * math.cos(count * a), pick(72, 30, 18), pick(10, 6, 4), 2.5), m, "ps_bein")
    if Detail.lod < 2:
        part.add(geo_torus(R - thick, 0.0013, 0.0018, pick(72, 30, 18), pick(6, 4, 4)), m, "glow_mint_hell")
    for i in range(count):
        deg = 360 * i / count
        line = [(t, polar(R + q, deg, z + ahead * w)) for t, q, w in reach]
        side = polar(1, deg + 90, 0) - polar(0, 0, 0)
        out = polar(1, deg, 0) - polar(0, 0, 0)

        def path(t):
            return curve(line, t)

        def up(t):
            d = (path(min(1.0, t + 0.01)) - path(max(0.0, t - 0.01))).normalized()
            return (out - d * out.dot(d)).normalized()

        def half(t):
            return 0.0010 + 0.0105 * hump(0.20 + 0.80 * t, 0.9)

        def high(t):
            return 0.0007 + 0.0015 * (1 - t) ** 0.6
        part.add(geo_limb(path, up, half, high, lambda t: high(t) * 0.8, rows=pick(16, 6, 3), n=pick(12, 6, 4), e0=0.05, e1=0.02, box=2.1, keel=0.30), None,
                 "ps_perl" if ahead < 0 else "ps_perl_tief")
        if Detail.lod < 1:
            part.add(geo_inlay(lambda t, s, h: path(lin(0.42, 0.88, t)) + up(lin(0.42, 0.88, t)) * (high(lin(0.42, 0.88, t)) + h) + side * s,
                               lambda t: 0.0006 + 0.0010 * hump(t, 0.6), 7, 0.0008, 0.0016), None, "glow_mint_mitte")


def tunnel(part):
    """The tunnel in small: eight twisted threads and hoops, as long as the way between the armed portals."""
    z0, z1 = ZA + 0.0040, ZE + RUN - 0.0040
    if Detail.lod == 2:
        return                          # too fine to see from that far
    threads = 8
    for i in range(threads):
        part.add(geo_cord(lambda t: polar(FIELD_R, 360 * i / threads + 70 * t, lin(z0, z1, t)), 0.0011, pick(26, 10, 5), pick(5, 3, 3), 0.5), None,
                 "glow_mint_mitte" if i % 2 else "glow_mint_hell")
    for i in range(pick(6, 4, 2)):
        z = lin(z0, z1, (i + 0.5) / pick(6, 4, 2))
        part.add(geo_torus(FIELD_R + pick(0.0, -0.0014, 0.0), 0.0016, 0.0009, pick(48, 20, 10), pick(5, 3, 3)), Matrix.Translation((0, AY, z)), "glow_mint_tief")


# ------------------------------------------------------------------ grip
HANDLE = even([(0, 0.0760, 0.0240), (0, 0.0420, 0.0140), (0, 0.0050, 0.0015), (0, -0.0420, -0.0150), (0, -0.0850, -0.0320)])


def grip(body, light):
    def path(t):
        return curve(HANDLE, t)
    back = Vector((0, 0.38, -1)).normalized()

    def swell(t):
        return 0.78 + 0.22 * min(1.0, t / 0.38) + 0.06 * math.sin(math.pi * t)

    def fingers(t):
        return 1 + 0.045 * math.cos(2 * math.pi * 4 * (t - 0.20)) * min(1.0, max(0.0, (t - 0.25) * 6))
    body.add(geo_limb(path, lambda t: back, lambda t: 0.0198 * swell(t), lambda t: 0.0210 * swell(t), lambda t: 0.0230 * swell(t) * fingers(t), rows=pick(28, 10, 6),
                      n=pick(18, 8, 6), e0=0.03, e1=0.08, box=2.3), None, "ps_nacht")
    # slices again: five narrow shells down the back, cut at the slant of the blades
    count = pick(5, 5, 2)
    for i in range(count):
        t0 = lin(0.29, 0.95, i / count)
        t1 = t0 + 0.66 / count - 0.020

        def plate(u, v, a=t0, b=t1):
            x = 2 * u - 1
            t = lin(a, b, v) + 0.045 * x                 # the cuts run askew
            r, w = swell(t), x * (0.92 - 0.07 * i * pick(1, 1, 2))
            lift = 0.0034
            return path(t) + Vector((1, 0, 0)) * (math.sin(w) * (0.0198 * r + lift)) + back * (math.cos(w) * (0.0210 * r + lift))
        body.add(geo_shell(plate, pick(10, 4, 2), pick(5, 2, 2), 0.0030), None,
                 ("ps_perl", "ps_perl_tief", "ps_perl_tief", "ps_klinge", "ps_klinge")[i])
    # butt: two half shells out of step with a crystal between them
    end, d = path(1.0), (path(1.0) - path(0.96)).normalized()
    m = frame_m(end, (1, 0, 0), d.cross(Vector((1, 0, 0))), d)
    light.add(geo_shard(0.0150, 0.0100, 0.0095, 6), m @ Matrix.Translation((0, 0, 0.0050)), "glow_mint_hell")
    for s in (-1, 1) if Detail.lod < 2 else ():
        body.add(geo_limb(lambda t: m @ Vector((s * 0.0155 * math.cos(math.radians(lin(-70, 70, t))), 0.0165 * math.sin(math.radians(lin(-70, 70, t))), 0.0010 + 0.0040 * s)),
                          lambda t: (m.to_3x3() @ Vector((s * math.cos(math.radians(lin(-70, 70, t))), math.sin(math.radians(lin(-70, 70, t))), 0))),
                          lambda t: 0.0030 + 0.0040 * hump(t), lambda t: 0.0030, rows=pick(12, 6, 3), n=pick(10, 5, 4), e0=0.05, e1=0.05), None,
                 "ps_perl" if s > 0 else "ps_perl_tief")


# ------------------------------------------------------------------ build / animate
def shape(t):
    Detail.lod = t.lod
    body = t.part("Gehaeuse")
    veins = [t.part(f"Ader_{i + 1}", p) for i, p in enumerate(((0, AY, -0.018), (0, AY, 0.23), (0, AY, 0.32)))]
    seed(body, veins[0])
    keel(body, veins)
    grip(body, veins[0])
    iris_leaf(t.part("Iris_1", (0, AY, -0.0390)), -0.0390, 0.0, "ps_perl")
    iris_leaf(t.part("Iris_2", (0, AY, -0.0350)), -0.0350, 30.0, "ps_petrol")
    for name, side, offset in (("L", -1, 0.0), ("R", 1, 2 * SHIFT)):
        k = t.part("Klinge_" + name, (side * (SLOT + 0.010), AY, 0.30))
        blade(k, t.part("Phasenlicht_" + name, (side * (SLOT + 0.010), AY, 0.30), parent=k), side, offset)
    for i in range(LAMELLAE):
        lamella(t.part(f"Lamelle_{i + 1}", PIVOTS[f"Lamelle_{i + 1}"]), i)
    portal(t.part("Portal_Start", PIVOTS["Portal_Start"]), ZA, R_START, 0.0030, 6, ((0.0, pick(-0.0004, 0.0, 0.0), 0.001), (0.5, pick(-0.0003, 0.0010, 0.0010), 0.0190), (1.0, 0.0002, 0.0370)), 1)
    portal(t.part("Portal_Ende", PIVOTS["Portal_Ende"]), ZE, R_END, 0.0034, 6, ((0.0, 0.0, 0.001), (0.45, 0.0035, 0.0190), (1.0, 0.0140, 0.0410)), -1)
    tunnel(t.part("Tunnelfeld", PIVOTS["Tunnelfeld"]))
    prism(t.part("Prisma", PIVOTS["Prisma"]))
    sickle(t.part("Schnittsichel", PIVOTS["Schnittsichel"]))


def build():
    t = K.Tool(NAME, CATEGORY, "Phasen-Zerleger (Alien) v5: zwei gegenphasig geschnittene Klingen, Start- und Endportal mit dem Tunnel als Lichtkaefig "
                               "dazwischen, Lamellenverschluss, Iris zum Spieler. Pivot = Griffmitte, +Z = Arbeitsrichtung.")
    t.build_levels(shape, BUDGET)
    animate(t)
    return t


def animate(t):
    play(t, RIG, PROFILE, RECHARGE, IDLE_FRAMES, AIM_FRAMES, AFTER_FRAMES, effects=("Tunnelfeld", "Schnittsichel"))
    t.name_actions("PhasenZerleger")
