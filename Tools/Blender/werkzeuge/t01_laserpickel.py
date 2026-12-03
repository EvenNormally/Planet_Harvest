"""01 Laserpickel (LaserPick) after Werkzeuge/bilder_neu/01_Laserpickel_*.png.

Chunky laser pistol: crowned emitter head (six prongs) with a cyan lens deep inside, cream barrel with two orange
rings, dark bolted flange, orange body with a cream side plate, a three-bar display and rear vents, a glass prism in
a socket on top under its steel guard cage (protective stirrup), round rear cap with a cream disc and two cyan light
arcs, pistol grip (dark rubber, cream side strip, orange trigger and pommel).

Unity space, metres, +Z = working direction (the beam leaves the lens along +Z), pivot = centre of the grip.
Dimensions are read off the side view: px() maps reference pixels (1 px = 0.00061 m, overall length 0.42 m) to
model space; widths come from the two oblique views.

Moving / lit parts (everything else is the static Gehaeuse):
  Prisma               glass prism on top; glimmers while held, drains at every cut and builds up again (charge)
  Anzeige_1..3         the three display bars, rear to front; a light chase runs towards the lens while cutting
  Emitter              the front lens (beam exit), flashes at every cut
  Fokus                light cone in front of the lens: flat at rest, stretches along +Z to a focal point per cut
  Endlicht             the two cyan arcs of the rear cap, a little brighter while working
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "LaserPick"
CATEGORY = "Tools"

# ---- reference mapping (side view 01_Laserpickel_2_seite.png, barrel to the left)
S = 0.00061              # metres per reference pixel
GX, GY = 685.0, 490.0    # grip centre in the side view


def px(x, y):
    """Side-view pixel -> (z, y) in model space."""
    return ((GX - x) * S, (GY - y) * S)


def pz(x):
    return (GX - x) * S


def py(y):
    return (GY - y) * S


AXY = 0.0995             # height of the barrel / rear cap axis
LENS_Z = 0.3075          # front of the lens (Emitter pivot), just behind the crown notches
CUT = 0.46               # seconds between two cuts while the button is held (MiningTools)

# extra colours of this tool (glow_* become the emissive Field Finish in Unity)
K.PALETTE.update({
    "glow_prisma": ((0.58, 0.86, 1.00), K.CRYSTAL),
    "crown_silver": ((0.80, 0.77, 0.72), K.METAL),
    "glow_linse": ((0.10, 0.86, 1.00), K.CRYSTAL),
    "glow_fokus": ((0.72, 0.97, 1.00), K.CRYSTAL),
    "glow_balken_1": ((0.10, 0.86, 1.00), K.CRYSTAL),
    "glow_balken_2": ((0.10, 0.86, 1.00), K.CRYSTAL),
    "glow_balken_3": ((0.10, 0.86, 1.00), K.CRYSTAL),
    "glow_heck": ((0.10, 0.86, 1.00), K.CRYSTAL),
})

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
GAME_MODEL = "LaserPick"
# A cut every 0.46 s while held: drive holds work for 0.65 s after the last cut; one shot envelope per cut.
PROFILE = {"spin_up": 0.15, "spin_down": 0.6, "hold": 0.65, "shot_rise": 0.05, "shot_fall": 0.32}
# Old LaserPick hand scale 1.1 for a model about 0.42 m long: same apparent size in the hand.
HAND = {"scale": 1.1}
VIEWS = (("1_vorne-schraeg", 140.0, 18.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 30.0, 30.0))
CHASE_HZ = 24 / 11       # light chase over the display bars, about one run per cut (11 frames at 24 fps)
RIG = [
    # Prism: charged (weight 1) at rest and glimmering slowly; drained right after a cut, builds up over the cooldown.
    {"part": "Prisma", "kind": "glow", "by": "charge", "idle": 1.0, "work": 1.9, "pulse_idle": 0.0,
     "pulse_work": 0.45, "hz_idle": 0.5, "hz_work": 0.5},
    # Display bars rear -> front: faint at rest, a chase towards the lens while cutting (larger phase peaks earlier).
    {"part": "Anzeige_1", "kind": "glow", "idle": 1.6, "work": 2.3, "pulse_idle": 0.12, "pulse_work": 1.3,
     "hz_idle": 0.5, "hz_work": CHASE_HZ, "phase": 0.30},
    {"part": "Anzeige_2", "kind": "glow", "idle": 1.6, "work": 2.3, "pulse_idle": 0.12, "pulse_work": 1.3,
     "hz_idle": 0.5, "hz_work": CHASE_HZ, "phase": 0.15},
    {"part": "Anzeige_3", "kind": "glow", "idle": 1.6, "work": 2.3, "pulse_idle": 0.12, "pulse_work": 1.3,
     "hz_idle": 0.5, "hz_work": CHASE_HZ, "phase": 0.0},
    # Lens: steady glow, brightest at the cut.
    {"part": "Emitter", "kind": "glow", "by": "shot", "idle": 1.8, "work": 4.2, "pulse_idle": 0.15,
     "pulse_work": 0.0, "hz_idle": 0.5, "hz_work": 0.5},
    # Focus cone: a flat glowing disc on the lens at rest, stretched along +Z into a cone of light per cut.
    {"part": "Fokus", "kind": "scale", "by": "shot", "axis": [0, 0, 1], "idle": 1.0, "work": 6.0},
    {"part": "Fokus", "kind": "glow", "by": "shot", "idle": 2.0, "work": 4.5},
    {"part": "Endlicht", "kind": "glow", "idle": 1.8, "work": 2.6},
]

SWAP_UVW = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))  # (u, v, w) -> (x=w, y=v, z=u)


# ------------------------------------------------------------------ local geometry helpers
def side_plate(part, poly_px, x0, x1, color, bevel=0.003):
    """Plate drawn in side-view pixels and extruded across x from x0 to x1."""
    poly = [px(a, b) for a, b in poly_px]
    part.add(K.geo_prism(poly, min(x0, x1), max(x0, x1)), SWAP_UVW, color, bevel)


def both_sides(part, poly_px, inner, outer, color, bevel=0.003):
    for s in (-1, 1):
        side_plate(part, poly_px, s * inner, s * outer, color, bevel)


def bolt(part, pos, axis, radius=0.0042, height=0.0030, color="steel", n=12):
    m = K.axis_frame(pos, axis)
    part.lathe(m, [(0, -0.002), (radius, -0.002), (radius, height * 0.55), (radius * 0.72, height), (0, height)],
               color, n=n)


def rounded_rect2(w, h, rt, rb, steps=4):
    """Closed outline (x, y) of a rectangle centred on the origin with top radius rt and bottom radius rb."""
    pts = []
    for cx, cy, r, a0 in ((w / 2 - rt, h / 2 - rt, rt, 0), (-w / 2 + rt, h / 2 - rt, rt, 90),
                          (-w / 2 + rb, -h / 2 + rb, rb, 180), (w / 2 - rb, -h / 2 + rb, rb, 270)):
        for i in range(steps + 1):
            a = math.radians(a0 + 90 * i / steps)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def geo_sector(r_in, r_out, z0, z1, a0, a1, n=8):
    """Annular block between angles a0..a1 (degrees, from +X towards +Y) around the local Z axis."""
    verts, faces = [], []
    for k in range(n + 1):
        a = math.radians(a0 + (a1 - a0) * k / n)
        c, s = math.cos(a), math.sin(a)
        verts += [(r_in * c, r_in * s, z0), (r_out * c, r_out * s, z0), (r_out * c, r_out * s, z1),
                  (r_in * c, r_in * s, z1)]
    for k in range(n):
        b, e = 4 * k, 4 * (k + 1)
        for i in range(4):
            faces.append((b + i, b + (i + 1) % 4, e + (i + 1) % 4, e + i))
    faces.append((3, 2, 1, 0))
    faces.append((4 * n, 4 * n + 1, 4 * n + 2, 4 * n + 3))
    return verts, faces


def geo_crown(z0, z_tip, notch, r_out, r_in, lobes=6, first=0.0, n=96, rows=8):
    """Crenellated emitter crown: a shell from z0 to the rim, the rim cut by `lobes` rounded notches of depth
    `notch` between the prongs (first prong at angle `first`). r_out / r_in: radius as a function of z."""
    centre = math.radians(first + 180.0 / lobes)
    verts, faces = [], []

    def tip(a):
        c = math.cos(lobes * (a - centre))
        g = ((1 + c) / 2) ** 1.6
        return z_tip - notch * g

    for surface in (r_out, r_in):
        for j in range(rows + 1):
            for k in range(n):
                a = 2 * math.pi * k / n
                z = z0 + (tip(a) - z0) * j / rows
                r = surface(z)
                verts.append((r * math.cos(a), r * math.sin(a), z))
    base_in = (rows + 1) * n

    def o(j, k):
        return j * n + k % n

    def i_(j, k):
        return base_in + j * n + k % n

    for j in range(rows):
        for k in range(n):
            faces.append((o(j, k), o(j, k + 1), o(j + 1, k + 1), o(j + 1, k)))
            faces.append((i_(j, k), i_(j + 1, k), i_(j + 1, k + 1), i_(j, k + 1)))
    for k in range(n):
        faces.append((o(rows, k), o(rows, k + 1), i_(rows, k + 1), i_(rows, k)))
        faces.append((o(0, k), i_(0, k), i_(0, k + 1), o(0, k + 1)))
    return verts, faces


def geo_gem(rings, half_w, half_l, apex, sides=8):
    """Faceted crystal: stacked polygons (scale, y) of an elongated `sides`-gon (half width x, half length z),
    closed by a pole at height `apex` on top and a flat bottom."""
    verts, faces = [], []
    for scale, y in rings:
        for k in range(sides):
            a = 2 * math.pi * (k + 0.5) / sides
            verts.append((half_w * scale * math.cos(a), y, half_l * scale * math.sin(a)))
    for j in range(len(rings) - 1):
        for k in range(sides):
            b, e = j * sides, (j + 1) * sides
            faces.append((b + k, b + (k + 1) % sides, e + (k + 1) % sides, e + k))
    top = len(verts)
    verts.append((0.0, apex, 0.0))
    last = (len(rings) - 1) * sides
    for k in range(sides):
        faces.append((last + k, last + (k + 1) % sides, top))
    faces.append(tuple(reversed(range(sides))))
    return verts, faces


def radial_frame(angle_deg, r, z, tilt=0.0):
    """Frame on the barrel axis at `angle` (from +X towards +Y): x tangent, y radial (tilted forward by `tilt` rad
    towards +Z), z along the axis."""
    a = math.radians(angle_deg)
    radial = Vector((math.cos(a), math.sin(a), 0.0))
    tang = Vector((-math.sin(a), math.cos(a), 0.0))
    up = (radial * math.cos(tilt) + Vector((0, 0, 1)) * math.sin(tilt)).normalized()
    zed = tang.cross(up).normalized()
    m = Matrix((tang, up, zed)).transposed().to_4x4()
    m.translation = Vector((0, AXY, 0)) + radial * r + Vector((0, 0, z))
    return m


AX = Matrix.Translation((0, AXY, 0))   # barrel / cap axis frame (local Z = model Z)


# ------------------------------------------------------------------ assemblies
def emitter_head(body, lens, focus):
    """Crowned emitter head: base cone with six ribs, crenellated crown, bezel, lens (Emitter), focus cone."""
    z_base = pz(245)
    body.lathe(AX, [(0, z_base), (0.0228, z_base), (0.0258, 0.2765), (0.0306, 0.2912), (0, 0.2912)], "crown_silver",
               n=48, bevel=0.0008)
    for k in range(6):
        a = 60 * k
        slope = math.atan2(0.0306 - 0.0258, 0.2912 - 0.2765)
        m = radial_frame(a, 0.0282, 0.2838, -slope) @ Matrix.Translation((0, 0.0012, 0))
        body.box((0, 0, 0), (0.0062, 0.0034, 0.0165), "crown_silver", bevel=0.0012, matrix=m)
    body.add(geo_crown(0.2905, pz(169), 0.0110, lambda z: 0.0306 + (z - 0.2905) * 0.26,
                       lambda z: 0.0226 + (z - 0.2905) * 0.16), AX, "crown_silver", bevel=0.0006)
    # bezel and the dark seat ring of the lens
    body.ring(AX, 0.0180, 0.0247, 0.2905, 0.3040, "steel_dark", n=40)
    body.ring(AX, 0.0176, 0.0202, 0.3040, 0.3056, "frame_dark", n=40, bevel=0.0005)
    # lens dome (beam exit)
    lens.lathe(AX, [(0, 0.2985), (0.0185, 0.2985), (0.0185, 0.3027), (0.0150, 0.3053), (0.0085, 0.3069),
                    (0, LENS_Z)], "glow_linse", n=40)
    # focus cone: 1.6 mm at rest, the game stretches it along +Z per cut
    focus.lathe(AX, [(0, LENS_Z + 0.0002), (0.0085, LENS_Z + 0.0002), (0.0, LENS_Z + 0.0018)], "glow_fokus", n=32)


def barrel(body):
    body.lathe(AX, [(0.020, pz(430)), (0.0286, pz(430)), (0.0290, pz(426)), (0.0290, pz(406)), (0.0286, pz(402)),
                    (0.020, pz(402))], "cream", n=48, closed=True, bevel=0.0)
    body.lathe(AX, [(0.020, pz(402)), (0.0276, pz(402)), (0.0280, pz(399)), (0.0280, pz(390)), (0.0276, pz(387)),
                    (0.020, pz(387))], "orange", n=48, closed=True)
    body.lathe(AX, [(0.0, pz(387)), (0.0254, pz(387)), (0.0254, pz(380)), (0.0246, pz(262)), (0.0240, pz(257)),
                    (0.0, pz(257))], "cream", n=48, bevel=0.0)
    body.lathe(AX, [(0.018, pz(257)), (0.0232, pz(257)), (0.0236, pz(254)), (0.0236, pz(248)), (0.0230, pz(245)),
                    (0.018, pz(245))], "orange", n=48, closed=True)
    # engraved line and the double slash on both flanks
    for s in (-1, 1):
        r = 0.0249
        y = py(333)
        z0, z1 = pz(355), pz(272)
        body.box((s * r, y, (z0 + z1) / 2), (0.0016, 0.0011, z1 - z0), "gunmetal_dark", bevel=0.0004)
        for x_px in (336, 344):
            body.box((s * r, y, pz(x_px)), (0.0016, 0.0085, 0.0012), "gunmetal_dark", rot=(-28, 0, 0),
                     bevel=0.0004)


def flange(body):
    """Dark bolted flange between barrel and body: thick disc with a stepped rim, eight hex nuts on its face."""
    zf, zm, zb = pz(430), pz(468), pz(500)
    body.lathe(AX, [(0.024, zf), (0.0400, zf), (0.0428, zf - 0.0025), (0.0428, zm), (0.0478, zm - 0.0010),
                    (0.0490, zm - 0.0030), (0.0490, zb + 0.0020), (0.0470, zb), (0.024, zb)], "gunmetal_dark",
               n=48, closed=True)
    body.ring(AX, 0.0300, 0.0330, zf - 0.0004, zf + 0.0010, "steel_dark", n=40, bevel=0.0004)
    body.ring(AX, 0.0405, 0.0432, zf - 0.0030, zf + 0.0006, "gunmetal", n=48, bevel=0.0008)
    body.ring(AX, 0.0484, 0.0497, zm - 0.0110, zm - 0.0070, "steel", n=48, bevel=0.0003)
    for k in range(8):
        a = math.radians(22.5 + 45 * k)
        pos = (math.cos(a) * 0.0360, AXY + math.sin(a) * 0.0360, zf)
        bolt(body, pos, (0, 0, 1), 0.0068, 0.0070, "steel", n=6)
        bolt(body, (pos[0], pos[1], zf + 0.0070), (0, 0, 1), 0.0030, 0.0012, "steel_dark", n=10)


BODY_W = 0.084
BODY_TOP, BODY_BOTTOM = py(257), 0.0680


def housing(body):
    """Orange main body, dark belly, top slab with the four ears that carry the guard cage."""
    z0, z1 = pz(800), pz(497)
    h = BODY_TOP - BODY_BOTTOM
    m = Matrix.Translation((0, BODY_BOTTOM + h / 2, 0))
    body.add(K.geo_prism(rounded_rect2(BODY_W, h, 0.0240, 0.0060, 6), z0, z1), m, "orange", 0.0050)
    # dark belly below the orange shell
    hb = 0.0290
    m = Matrix.Translation((0, py(407) + hb / 2, 0))
    body.add(K.geo_prism(rounded_rect2(0.078, hb, 0.004, 0.008, 3), pz(760), pz(498)), m, "gunmetal_dark", 0.0035)
    # panel seam around the body behind the flange
    body.box((0, BODY_TOP - 0.0005, pz(520)), (0.0560, 0.0012, 0.0016), "orange_dark", bevel=0.0004)
    # top slab and the four ears (front pair, rear pair) holding the cage
    side_plate(body, [(497, 262), (507, 245), (745, 245), (754, 262)], -0.0400, 0.0400, "orange", 0.0035)
    for s in (-1, 1):
        side_plate(body, [(496, 262), (525, 206), (553, 206), (553, 262)], s * 0.0285, s * 0.0425, "orange",
                   0.0032)
        side_plate(body, [(700, 262), (700, 206), (728, 206), (753, 262)], s * 0.0285, s * 0.0425, "orange",
                   0.0032)
        bolt(body, (s * 0.0425, py(236), pz(537)), (s, 0, 0), 0.0036, 0.0022, "steel_dark")
        bolt(body, (s * 0.0425, py(229), pz(720)), (s, 0, 0), 0.0036, 0.0022, "steel_dark")
    # prism socket between the ears with a steel rim
    body.box((0, py(239), pz(626)), (0.0560, 0.0110, pz(553) - pz(700)), "gunmetal_dark", bevel=0.0025)
    rim = [(x, py(233), z + pz(630)) for x, z in K.rounded_rect(0.0500, 0.0800, 0.0090, 3)]
    body.add(K.geo_sweep(rim, K.rounded_rect(0.0045, 0.0035, 0.0012, 2), caps=False, closed=True), None, "steel",
             0.0)
    # vents on the sloped top in front of the rear cap
    for i in range(3):
        body.box((0, BODY_TOP - 0.0008, pz(762) - i * 0.0075), (0.032, 0.0030, 0.0034), "vent", bevel=0.0012)


def cage(body):
    """Steel guard (protective stirrup) over the prism: top frame, four legs into the ears, rear centre post, and a
    side rod through the ears on each flank with collars."""
    section = K.rounded_rect(0.0082, 0.0082, 0.0030, 2)
    top_y = py(150)
    zf, zr = pz(576), pz(690)
    zc = (zf + zr) / 2
    loop = [(x, top_y, z + zc) for x, z in K.rounded_rect(0.054, zf - zr, 0.0090, 4)]
    body.add(K.geo_sweep(loop, section, caps=False, closed=True), None, "steel", 0.0)
    for s in (-1, 1):
        for z_top, z_foot in ((zf - 0.0030, pz(552)), (zr + 0.0030, pz(715))):
            pts = [(s * 0.0245, top_y - 0.0012, z_top), (s * 0.0355, py(208), z_foot)]
            body.sweep(pts, section, "steel")
        # side rod with collars at the inner faces of the ears
        m = K.axis_frame((s * 0.0360, py(220), 0), (0, 0, 1))
        body.cyl(m, 0.0031, pz(706), pz(547), "steel", n=16, bevel=0.0)
        for za, zb in ((pz(553), pz(563)), (pz(690), pz(700))):
            body.cyl(m, 0.0054, min(za, zb), max(za, zb), "steel_dark", n=16, bevel=0.0012)
    body.sweep([(0, top_y - 0.0010, zr + 0.0008), (0, py(232), zr - 0.0030)], section, "steel")


def prism(part):
    zc = pz(629)
    geo = geo_gem([(0.75, py(244)), (1.0, py(233)), (1.0, py(226)), (0.50, py(192))], 0.0260, 0.0370, py(170))
    part.add(geo, Matrix.Translation((0, 0, zc)), "glow_prisma", 0.0)


PLATE = [(660, 297), (757, 297), (757, 368), (742, 383), (622, 383), (607, 368)]
DISPLAY = [(540, 324), (549, 306), (608, 306), (616, 324), (608, 342), (549, 342)]


def side_details(body, bars):
    """Cream side plate with slots, the bar display, rear vents, the long top slot and screws (both flanks)."""
    x_side = BODY_W / 2
    both_sides(body, PLATE, x_side - 0.0020, x_side + 0.0028, "cream", 0.0016)
    both_sides(body, DISPLAY, x_side - 0.0020, x_side + 0.0034, "frame_dark", 0.0014)
    both_sides(body, [(545, 324), (552, 311), (605, 311), (611, 324), (605, 337), (552, 337)], x_side + 0.0020,
               x_side + 0.0040, "screen", 0.0006)
    for s in (-1, 1):
        x = s * (x_side + 0.0028)
        for i, x_px in enumerate((670, 688, 706)):
            body.box((x, py(337), pz(x_px + 9)), (0.0018, 0.0215, 0.0052), "vent", rot=(-32, 0, 0), bevel=0.0012)
        for x_px, y_px in ((632, 372), (727, 374), (746, 307)):
            bolt(body, (s * (x_side + 0.0028), py(y_px), pz(x_px)), (s, 0, 0), 0.0030, 0.0018, "steel")
        bolt(body, (s * x_side, py(350), pz(516)), (s, 0, 0), 0.0032, 0.0020, "steel_dark")
        bolt(body, (s * x_side, py(282), pz(778)), (s, 0, 0), 0.0030, 0.0020, "steel_dark")
        # two vertical vents behind the plate, set in a darker frame
        for x_px in (771, 785):
            body.box((s * (x_side - 0.0006), py(325), pz(x_px)), (0.0026, 0.0360, 0.0052), "vent", bevel=0.0012)
        # long slot along the upper flank
        body.box((s * (x_side - 0.0038), py(278), pz(690)), (0.0030, 0.0078, 0.0520), "vent", rot=(0, 0, s * 28),
                 bevel=0.0018)
    # three display bars per flank (one glow part each, rear to front)
    for i, x_px in enumerate((594, 576, 558)):
        for s in (-1, 1):
            bars[i].box((s * (x_side + 0.0044), py(324), pz(x_px)), (0.0016, 0.0145, 0.0042), "glow_balken_%d" % (i + 1),
                        rot=(-14, 0, 0), bevel=0.0012)


def rear_cap(body, light):
    """Round rear cap: orange collar, dark ring, cream disc with four screws, two cyan light arcs."""
    z_c = pz(800)
    body.ring(AX, 0.030, 0.0452, pz(807), z_c + 0.0010, "orange", n=48, bevel=0.0010)
    # dark ring with a raised rear lip around a recessed face
    zf, zl = pz(847), pz(853)
    body.lathe(AX, [(0, pz(807)), (0.0446, pz(807)), (0.0458, pz(811)), (0.0458, pz(842)), (0.0448, pz(850)),
                    (0.0430, zl), (0.0405, zl), (0.0398, zf), (0, zf)], "gunmetal", n=56, bevel=0.0008)
    body.lathe(AX, [(0, zf + 0.0005), (0.0305, zf + 0.0005), (0.0305, zl + 0.0012), (0.0290, zl),
                    (0, zl)], "cream", n=56, bevel=0.0008)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        pos = (math.cos(a) * 0.0215, AXY + math.sin(a) * 0.0215, zl)
        bolt(body, pos, (0, 0, -1), 0.0042, 0.0016, "steel_dark")
        bolt(body, pos, (0, 0, -1), 0.0016, 0.0017, "vent", n=6)
        a = math.radians(90 * k)
        body.box((math.cos(a) * 0.0298, AXY + math.sin(a) * 0.0298, zl + 0.0006), (0.0045, 0.0045, 0.0020),
                 "frame_dark", rot=(0, 0, 90 * k), bevel=0.0006)
    # light arcs: in a dark track on the recessed face and on the outer rim, glowing strip inside (Endlicht)
    for centre, span in ((75.0, 52.0), (182.0, 44.0)):
        a0, a1 = centre - span / 2, centre + span / 2
        body.add(geo_sector(0.0311, 0.0400, zf - 0.0006, zf + 0.0004, a0 - 4, a1 + 4, 10), AX, "frame_dark", 0.0005)
        body.add(geo_sector(0.0446, 0.0463, pz(842), pz(823), a0 - 3, a1 + 3, 10), AX, "frame_dark", 0.0006)
        light.add(geo_sector(0.0320, 0.0391, zf - 0.0014, zf + 0.0002, a0, a1, 10), AX, "glow_heck", 0.0005)
        light.add(geo_sector(0.0452, 0.0467, pz(839), pz(826), a0, a1, 10), AX, "glow_heck", 0.0004)
    # orange tabs on the ring (at the left end of the top arc and underneath)
    for a, size in ((128.0, (0.0080, 0.0050, 0.0110)), (270.0, (0.0140, 0.0050, 0.0120))):
        m = radial_frame(a, 0.0462, pz(826))
        body.box((0, 0, 0), size, "orange", bevel=0.0014, matrix=m)


# grip outline measured in the side view (pixels): front with three finger scallops, rear with the bulge
GRIP_FRONT_BASE = [(590, 404), (589, 470), (600, 486), (613, 500), (621, 530), (627, 560), (629, 600)]
GRIP_BACK = [(758, 404), (749, 422), (743, 443), (745, 468), (754, 494), (759, 520), (761, 545), (763, 565),
             (765, 600)]
GRIP_HALF = 0.0225
# extra backward lean of the grip (pixels per pixel below the body), on top of the measured outline: the grip reads
# about 14 degrees back like the reference's impression
LEAN = 0.09


def sh(y_px):
    return (y_px - 404) * LEAN if y_px > 404 else 0.0


def shear(poly):
    return [(a + sh(b), b) for a, b in poly]


def edge_point(edge, y_px):
    """Pixel x of an edge polyline at height y_px."""
    pts = sorted(edge, key=lambda p: p[1])
    for (xa, ya), (xb, yb) in zip(pts, pts[1:]):
        if ya <= y_px <= yb:
            t = (y_px - ya) / max(1e-6, yb - ya)
            return xa + (xb - xa) * t
    return pts[0][0] if y_px < pts[0][1] else pts[-1][0]


def grip_front(y_px):
    """Front edge with the finger scallops (bulges at the three front ribs)."""
    x = edge_point(GRIP_FRONT_BASE, y_px)
    if 488 <= y_px <= 566:
        x -= 2.6 * max(0.0, math.cos(2 * math.pi * (y_px - 500) / 26.5)) ** 2
    return x


def geo_loft(rows, n=4.0, seg=28):
    """Grip body: rounded-box sections (superellipse of order n in x / z) stacked along y.
    rows = [(y, z_front, z_back, half_width), ...] from top to bottom, model space."""
    verts, faces = [], []
    for y, zf, zb, hw in rows:
        zc, hz = (zf + zb) / 2, (zf - zb) / 2
        for k in range(seg):
            t = 2 * math.pi * k / seg
            c, s_ = math.cos(t), math.sin(t)
            x = hw * math.copysign(abs(c) ** (2 / n), c)
            z = zc + hz * math.copysign(abs(s_) ** (2 / n), s_)
            verts.append((x, y, z))
    for j in range(len(rows) - 1):
        for k in range(seg):
            a, b = j * seg, (j + 1) * seg
            faces.append((a + k, a + (k + 1) % seg, b + (k + 1) % seg, b + k))
    faces.append(tuple(range(seg - 1, -1, -1)))
    last = (len(rows) - 1) * seg
    faces.append(tuple(range(last, last + seg)))
    return verts, faces


def grip(body):
    """Pistol grip after the side view: rounded rubber body leaning back with finger scallops at the front and a
    bulged back, cream S-strip on both flanks and a cream band above the pommel, cross ribs, hooked orange trigger,
    slim orange pommel following the grip's lean."""
    rows = []
    for i in range(34):
        y_px = 404 + i * 6
        rows.append((py(y_px), pz(grip_front(y_px) + sh(y_px)), pz(edge_point(GRIP_BACK, y_px) + sh(y_px)), GRIP_HALF))
    body.add(geo_loft(rows), None, "rubber_light", 0.0)
    # cream S-strip on both flanks (measured), band above the pommel wrapping round
    strip = [(630, 404), (647, 443), (658, 473), (667, 507), (668, 540), (664, 566), (693, 560), (688, 523),
             (683, 490), (673, 457), (657, 423), (653, 404)]
    both_sides(body, shear(strip), GRIP_HALF - 0.0030, GRIP_HALF + 0.0011, "cream", 0.0010)
    side_plate(body, shear([(621, 576), (665, 567), (763, 556), (767, 571), (684, 583), (618, 597)]), -0.0242, 0.0242,
               "cream", 0.0028)
    # band under the body where the grip meets it
    side_plate(body, [(547, 396), (757, 396), (757, 411), (590, 411), (560, 408)], -0.0330, 0.0330, "cream",
               0.0030)
    for s in (-1, 1):
        x = s * (GRIP_HALF + 0.0003)
        # front ribs (in the scallops' bulges) and rear cross ribs, slightly tilted like the reference
        for y_px in (500, 526.5, 553):
            x0 = grip_front(y_px) + 9
            x1 = edge_point(strip[:6], y_px) - 5
            body.box((x, py(y_px), pz((x0 + x1) / 2 + sh(y_px))), (0.0016, 0.0034, (x1 - x0) * S), "rubber", rot=(5, 0, 0),
                     bevel=0.0010)
        for y_px in (458, 487, 516, 548):
            x0 = edge_point(strip[6:], y_px) + 8
            x1 = edge_point(GRIP_BACK, y_px) - 12
            body.box((x, py(y_px), pz((x0 + x1) / 2 + sh(y_px))), (0.0016, 0.0036, (x1 - x0) * S), "rubber", rot=(-6, 0, 0),
                     bevel=0.0010)
        bolt(body, (s * (GRIP_HALF + 0.0002), py(452), pz(605 + sh(452))), (s, 0, 0), 0.0035, 0.0012, "rubber")
    # ribs across the back strap, following the bulge of the back
    for y_px in (432, 457, 482, 507, 532, 556):
        xb = edge_point(GRIP_BACK, y_px) + sh(y_px)
        slope = math.degrees(math.atan2(edge_point(GRIP_BACK, y_px + 4) - edge_point(GRIP_BACK, y_px - 4) + 8 * LEAN, 8))
        body.box((0, py(y_px), pz(xb) + 0.0019), (0.0360, 0.0040, 0.0050), "rubber", rot=(-slope, 0, 0),
                 bevel=0.0017)
    # hooked trigger
    side_plate(body, [(597, 410), (556, 410), (552, 421), (551, 437), (549, 451), (545, 464), (546, 474),
                      (556, 479), (597, 479)], -0.0100, 0.0100, "orange", 0.0040)
    # slim pommel, its top edge leaning with the grip
    pommel = [px(a, b) for a, b in shear([(615, 597), (683, 581), (765, 566), (772, 573), (770, 615), (755, 624),
                                    (625, 622), (614, 612)])]
    body.add(K.geo_prism(pommel, -0.0255, 0.0255), SWAP_UVW, "orange", 0.0060, segments=3)
    for s in (-1, 1):
        bolt(body, (s * 0.0255, py(601), pz(723 + sh(601))), (s, 0, 0), 0.0058, 0.0028, "steel")
        bolt(body, (s * 0.0255, py(601), pz(723 + sh(601))), (s, 0, 0), 0.0028, 0.0040, "steel_dark", n=6)


def build():
    t = K.Tool(NAME, CATEGORY, "Laserpickel (T1) v3: Kronen-Emitter, Prisma unter Schutzbuegel, Pivot = Griff, +Z. "
                               "Prisma, Anzeige_1-3, Emitter, Fokus und Endlicht leuchten im Takt der Schnitte.")
    body = t.part("Gehaeuse")
    barrel(body)
    flange(body)
    housing(body)
    cage(body)
    grip(body)
    prism_part = t.part("Prisma", (0.0, py(230), pz(629)))
    prism(prism_part)
    bars = [t.part("Anzeige_%d" % (i + 1), (0.0, py(324), pz(x))) for i, x in enumerate((594, 576, 558))]
    side_details(body, bars)
    light = t.part("Endlicht", (0.0, AXY, pz(847)))
    rear_cap(body, light)
    lens = t.part("Emitter", (0.0, AXY, LENS_Z))
    focus = t.part("Fokus", (0.0, AXY, LENS_Z + 0.0002))
    emitter_head(body, lens, focus)
    t.build()
    animate(t)
    return t


# ------------------------------------------------------------------ preview take (same envelopes as ToolRig.cs)
def ease(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def shot_weight(since):
    rise, fall = PROFILE["shot_rise"], PROFILE["shot_fall"]
    if since < rise:
        return ease(since / rise)
    return ease(1 - (since - rise) / fall)


GLOW_PREVIEW = 0.28
GLOWS = ("glow_prisma", "glow_balken_1", "glow_balken_2", "glow_balken_3", "glow_linse", "glow_fokus", "glow_heck")


def key_glow(t, color, frame, value):
    """Emission of a glow material in the preview (the game drives _Glow per renderer; 2.4 there ~ 0.7 here). The
    preview material's base colour is darkened so the emission, not the lit colour, carries the light (Blender only;
    Unity takes the colour from the vertex colours and replaces every material)."""
    bsdf = t.material(color).node_tree.nodes["Principled BSDF"]
    if frame == 0:
        rgb = bsdf.inputs["Base Color"].default_value
        bsdf.inputs["Base Color"].default_value = (rgb[0] * 0.15, rgb[1] * 0.15, rgb[2] * 0.15, 1.0)
        bsdf.inputs["Specular IOR Level"].default_value = 0.15
    socket = bsdf.inputs["Emission Strength"]
    socket.default_value = value * GLOW_PREVIEW
    socket.keyframe_insert("default_value", frame=frame)


def key_stretch(t, name, frame, factor):
    """Scale of a part along model Z only (Blender Y)."""
    obj = t.obj(name)
    obj.scale = (1.0, factor, 1.0)
    obj.keyframe_insert("scale", frame=frame)


def animate(t):
    """Idle 0-48 (prism glimmer, one period), Anlauf 48-52, Betrieb 52-74 (two cuts 11 frames apart, loops),
    Auslauf 74-94 (hold 0.65 s after the last cut, then 0.6 s down)."""
    fps = K.FPS
    last = 94
    strikes = (52.5, 63.5)
    hold_end = strikes[-1] + PROFILE["hold"] * fps
    acc = 0.0
    for f in range(last + 1):
        # drive envelope
        if f < 48:
            d_raw = 0.0
        elif f <= 74:
            d_raw = min(1.0, (f - 48) / (PROFILE["spin_up"] * fps))
        else:
            d_raw = 1.0 - max(0.0, (f - hold_end) / (PROFILE["spin_down"] * fps))
        d = ease(d_raw)
        # time since the last cut (frame 52 sees the virtual cut 11 frames earlier, so the loop is seamless)
        if f < 52:
            since = None
        elif f == 52:
            since = 11 - 0.5
        else:
            since = f - max(s for s in strikes if s < f)
        shot = shot_weight(since / fps) if since is not None else 0.0
        charge = ease(since / fps / CUT) if since is not None else 1.0
        glimmer = math.sin(2 * math.pi * f / 48.0) * (1 - d)
        # prism: drained at the cut, builds up again, glimmers slowly at rest
        key_glow(t, "glow_prisma", f, 1.0 + 0.9 * charge + 0.45 * charge * glimmer)
        # display bars: chase rear -> front at about one run per cut while working
        if f > 0:
            acc += (0.5 + (CHASE_HZ - 0.5) * d) / fps
        if f == 48:
            acc = 1.0
        for i, phase in enumerate((0.30, 0.15, 0.0)):
            v = 1.6 + 0.7 * d + (0.12 + 1.18 * d) * math.sin(2 * math.pi * (acc + phase))
            key_glow(t, "glow_balken_%d" % (i + 1), f, v)
        key_glow(t, "glow_linse", f, 1.8 + 2.4 * shot + 0.15 * (1 - shot) * glimmer)
        key_glow(t, "glow_fokus", f, 2.0 + 2.5 * shot)
        key_glow(t, "glow_heck", f, 1.8 + 0.8 * d)
        key_stretch(t, "Fokus", f, 1.0 + 5.0 * shot)
    t.section("Idle", 0, True)
    t.section("Anlauf", 48, False)
    t.section("Betrieb", 52, True)
    t.section("Auslauf", 74, False)
    t.end(last)
    t.name_actions("Laserpickel")
    for color in GLOWS:
        ad = t.material(color).node_tree.animation_data
        if ad and ad.action:
            ad.action.name = "Laserpickel_" + color
            ad.action.use_fake_user = True
