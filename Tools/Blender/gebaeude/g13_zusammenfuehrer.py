"""g13 Zusammenfuehrer (Building_Merger): 4 x 4 m, joins up to four chains into one (ENTSCHEIDUNGEN.md #238).

Unity space, metres, +z = operating side, origin = footprint centre at the foot. Replaces Tools/Blender/logistics/l01_zusammenfuehrer
(same file name, footprint, ports, code-driven parts). The incoming beams end above the inlet lens on top (Port_In). Four
inlet hoppers on posts at the diagonals, each with a lid (Einlassklappe0..3, opens while its chain delivers), slide the
material down short chutes into the central funnel; below it the collecting drum (Trommel) turns in an open cage and hands
everything to the outlet on +x (lens, Port_Out).

Code-driven parts (LogisticsRig, see g_hilfe_logistik): Trommel (spin about y), Einlassklappe0..3 (turn RIG["flap"] about
cross(up, radial)), Warnleuchte (spin y), Fuellstand (scale y), Zeiger0 (+120 empty .. -120 full about z).
Every other moving part is declared with r.moving(...) for the motion table.
"""
import math

from mathutils import Vector

from gebaeude_kit import Pen, X, Y, Z, bone_frame, cut_rect
import g_hilfe_logistik as L
from g_hilfe_logistik import coded, plan, sector

NAME = "Building_Merger"
DESCRIPTION = ("Zusammenfuehrer 4 x 4 m: Einlasslinse ueber dem Mitteltrichter (Port_In), vier Einlasstrichter mit Deckeln "
               "(Einlassklappe0..3) und Schurren mit Durchflussraedern, Sammeltrommel (Trommel) im offenen Kaefig, Auslass mit "
               "Strahllinse auf +x (Port_Out), Verdichter, Luefter, Antenne, Pult mit Hologramm. Bewegte Teile siehe moving, "
               "Code-Teile siehe logistics_rig.")
SIZE = 4.2
FOOTPRINT = (4.0, 4.0)
HEIGHT = 3.2
LEVELS = 2
PARTS = ("Trommel", "Einlassklappe0", "Einlassklappe1", "Einlassklappe2", "Einlassklappe3", "Fuellstand", "Zeiger0", "Warnleuchte")
ANCHORS = ("Port_In",)
RIG = {"gate": 0.0, "clamp": 0.0, "arm": 0.0, "flap": 70.0}
AO_REACH = 0.3

DECK = 0.24
H_R = 1.2                  # housing of the drum
DRUM_Y = 0.63              # pivot of the drum (as before)
DRUM_R = 0.95
CAGE = (0.6, 1.62)         # open cage band, the drum turns inside
RING = (1.62, 1.74)        # upper ring with the guide ring outside
RIM_Y = 2.4                # rim of the central funnel
RIM_R = 0.95
FLAP_R = 1.5               # radial place of the lid hinges (pivots as before)
FLAP_Y = 2.98
HOP = (1.16, 1.52, 2.62, 2.96)   # hopper: radial in, out, bottom, top
POST_R = 1.55              # radial place of the hopper posts
SPOUT_Y = 1.0
LENS_TOP = (0.0, 2.9, 0.0)
INLET_COLOURS = ("outlet_a", "outlet_b", "outlet_c", "hazard")
BEACON = (-1.65, -1.65)
FAN_BLOCK = (1.52, -1.52)
SKID_X = -1.62

CLEAR = (
    ("beam into the inlet lens", (-0.16, 2.95, -0.16), (0.16, 3.9, 0.16), ()),
    ("beam out of the outlet", (1.92, 0.9, -0.08), (2.4, 1.1, 0.08), ()),
    ("place in front of the console", (-0.6, DECK + 0.05, 2.05), (0.6, 2.0, 2.6), ()),
)
# The hologram is light, not a body.
UNCOVERED_OK = ("Hologramm",)

VIEWS = (
    ("vorne", (-5.0, 3.1, 6.4), (0.0, 1.45, 0.2), 36, (1.65, 0, 2.8, 205)),
    ("hinten", (5.6, 3.8, -6.0), (0.0, 1.45, -0.1), 36, (-2.5, 0, -2.2, 30)),
    ("oben", (-2.6, 10.0, 4.4), (0.0, 1.2, 0.0), 40, None),
    ("nah", (3.2, 3.6, 2.4), (0.7, 2.2, 0.4), 38, None),
    ("seite", (7.0, 2.4, 1.4), (0.0, 1.5, 0.0), 34, (2.7, 0, 1.6, 250)),
)
WORK_VIEWS = (("vorne", (-5.0, 3.1, 6.4), (0.0, 1.45, 0.2), 36, (1.65, 0, 2.8, 205)),)
WORK = {"power": 1, "working": 1, "progress": 0.5, "swing": 0.7, "fill": 0.6}
WORK_SECONDS = 1.1


def d2(a):
    return math.cos(math.radians(a)), math.sin(math.radians(a))


def inlet_angle(i):
    return 45 + 90 * i


# ------------------------------------------------------------------ housing and funnel
def housing(r, b):
    p = Pen(b)
    # lower shell with armour between ribs
    p.lathe((0, DECK, 0), Y, [(0, 0), (1.32, 0), (1.32, 0.05), (H_R + 0.04, 0.08), (H_R + 0.02, 0.1), (H_R + 0.02, 0.32), (H_R - 0.02, 0.36),
                              (0, 0.36)], "merge_dark", 64, lv=2)
    p.ring((0, DECK, 0), Y, 1.26, 1.33, 0.0, 0.06, "graphite", 64, 0.01, lv=1)
    for k in range(8):
        a0 = 22.5 + 45 * k
        sector(b, H_R, H_R + 0.06, a0 + 4, a0 + 41, DECK + 0.1, DECK + 0.3, "merge_light" if k % 2 else "hull", 0.012, lv=1)
        sector(b, H_R, H_R + 0.075, a0 - 1.5, a0 + 1.5, DECK + 0.06, DECK + 0.34, "graphite", 0.0, lv=1)
        x, z = d2(a0)
        p.screw((x * (H_R + 0.075), DECK + 0.28, z * (H_R + 0.075)), (x, 0, z), 0.018)
        p.screw((x * (H_R + 0.075), DECK + 0.12, z * (H_R + 0.075)), (x, 0, z), 0.018)
    for a in (90, 135, 180, 225, 270):
        x, z = d2(a + 22.5)
        f = Pen(b, L.radial_frame((x * (H_R + 0.06), 0, z * (H_R + 0.06)), (x, 0, z)))
        f.span((-0.16, 0.16), (DECK + 0.19, DECK + 0.22), (-0.01, 0.012), "glow_cyan", 0, lv=0)
    # floor of the cage, sill and lintel rings, eight posts (the outlet leaves between two of them)
    p.ring((0, CAGE[0], 0), Y, 1.0, H_R + 0.06, 0.0, 0.07, "safety", 64, 0.008, lv=1)
    for k in range(24):
        a = 7.5 + 15 * k
        if abs((a + 180) % 360 - 180) < 14:
            continue
        x, z = d2(a)
        p.screw((x * (H_R + 0.03), CAGE[0] + 0.07, z * (H_R + 0.03)), Y, 0.016)
    p.ring((0, CAGE[1] - 0.07, 0), Y, 1.02, H_R + 0.04, 0.0, 0.07, "graphite", 64, 0.006, lv=1)
    for k in range(8):
        a = 22.5 + 45 * k
        x, z = d2(a)
        f = Pen(b, L.radial_frame((x * 1.1, 0, z * 1.1), (x, 0, z)))
        f.plate(cut_rect(-0.08, 0.08, CAGE[0] + 0.06, CAGE[1] - 0.06, 0.0), -0.05, 0.07, "graphite", 0.012, lv=1)
        f.span((-0.024, 0.024), (CAGE[0] + 0.16, CAGE[1] - 0.16), (0.07, 0.09), "glow_cyan", 0, lv=0)
        f.screw((0, CAGE[0] + 0.11, 0.07), Z, 0.015)
        f.screw((0, CAGE[1] - 0.11, 0.07), Z, 0.015)
    # cross braces between every second pair of posts (the drum shows through the open bays)
    for k in (1, 3, 5):
        a0, a1 = 22.5 + 45 * k, 22.5 + 45 * (k + 1)
        x0, z0 = d2(a0)
        x1, z1 = d2(a1)
        p.tube((x0 * 1.14, CAGE[0] + 0.12, z0 * 1.14), (x1 * 1.14, CAGE[1] - 0.12, z1 * 1.14), 0.018, "chrome", 6, chamfer=0, lv=0)
    # upper ring and the lid of the cage
    p.lathe((0, RING[0], 0), Y, [(1.02, 0), (H_R + 0.02, 0), (H_R + 0.02, RING[1] - RING[0] - 0.02), (H_R - 0.02, RING[1] - RING[0]),
                                 (1.02, RING[1] - RING[0])], "merge", 64, lv=2)
    p.lathe((0, RING[1], 0), Y, [(H_R - 0.02, 0), (1.05, 0.06), (0.62, 0.1), (0.36, 0.1), (0.36, 0)], "merge_dark", 64, lv=2)
    p.lathe((0, RING[0], 0), Y, [(0.36, 0.12), (1.02, 0.0)], "graphite_dark", 48, lv=1)
    for k in range(8):
        a = 45 * k
        x, z = d2(a)
        f = Pen(b, bone_frame((0, 0, 0), (x, 0, z), Y, (-z, 0, x)))
        f.plate([(0.5, RING[1] + 0.09), (1.04, RING[1] + 0.05), (1.04, RING[1] + 0.09), (0.56, RING[1] + 0.14)], -0.022, 0.022, "graphite", 0.0, lv=0)
    # funnel: outer shell, inner face, glowing rim, throat down to the drum
    y0 = RING[1] + 0.1

    def cone(y):
        return 0.36 + (RIM_R - 0.36) * (y - y0) / (RIM_Y - y0)
    p.lathe((0, y0, 0), Y, [(0.36, 0), (cone(y0 + 0.3), 0.3)], "merge_light", 56, lv=2)
    p.lathe((0, y0, 0), Y, [(cone(y0 + 0.3), 0.3), (RIM_R, RIM_Y - y0), (RIM_R + 0.04, RIM_Y - y0 + 0.02), (RIM_R + 0.02, RIM_Y - y0 + 0.05),
                            (RIM_R - 0.06, RIM_Y - y0 + 0.05)], "hull", 56, lv=2)
    p.lathe((0, y0, 0), Y, [(RIM_R - 0.06, RIM_Y - y0 + 0.05), (0.3, 0.1), (0.3, -0.2), (0, -0.2)], "merge_dark", 56, lv=2)
    p.ring((0, RIM_Y + 0.05, 0), Y, RIM_R - 0.05, RIM_R + 0.03, 0.0, 0.012, "glow_cyan", 56, 0, lv=1)
    for zz, colour in ((0.27, "safety"),):
        yy = y0 + zz
        p.lathe((0, yy, 0), Y, [(cone(yy) - 0.004, -0.03), (cone(yy) + 0.018, -0.022), (cone(yy + 0.03) + 0.018, 0.022), (cone(yy + 0.03) - 0.004, 0.03)],
                colour, 56, lv=1)
    for k in range(16):
        x, z = d2(11.25 + 22.5 * k)
        p.screw((x * (RIM_R + 0.035), RIM_Y + 0.035, z * (RIM_R + 0.035)), (x * 0.6, 0.8, z * 0.6), 0.016)
    p.ring((0, RING[0] - 0.02, 0), Y, 0.16, 0.3, 0.0, 0.04, "safety", 20, 0, lv=1)


def drum(r, b):
    """The collecting drum: hub, eight swept vanes between a floor disc and a top ring (code: spins about y)."""
    d = coded(r, "Trommel", (0, DRUM_Y, 0), b)
    q = Pen(d)
    top = CAGE[1] - 0.04
    q.tube((0, DRUM_Y + 0.01, 0), (0, top, 0), 0.16, "chrome", 16, lv=2)
    q.lathe((0, DRUM_Y + 0.01, 0), Y, [(0, 0), (DRUM_R, 0), (DRUM_R, 0.05), (DRUM_R - 0.03, 0.07), (0, 0.07)], "safety_dark", 48, lv=2)
    q.ring((0, top - 0.08, 0), Y, DRUM_R - 0.13, DRUM_R, 0.0, 0.08, "safety", 48, 0.008, lv=1)
    q.ring((0, top - 0.004, 0), Y, DRUM_R - 0.1, DRUM_R - 0.03, 0.0, 0.006, "glow_cyan", 48, 0, lv=0)
    q.ring((0, 1.08, 0), Y, DRUM_R - 0.05, DRUM_R, 0.0, 0.06, "merge_light", 48, 0, lv=1)
    q.lathe((0, top - 0.06, 0), Y, [(0.16, 0), (0.2, 0.0), (0.2, 0.04), (0, 0.06)], "graphite", 16, lv=1)
    for k in range(8):
        a0 = 45 * k
        edge_a, edge_b = [], []
        for j in range(7):
            rr = 0.17 + (DRUM_R - 0.06 - 0.17) * j / 6
            a = math.radians(a0 + 28 * j / 6)
            dt = 0.022
            n = Vector((-math.sin(a), 0, math.cos(a)))
            c = Vector((math.cos(a) * rr, 0, math.sin(a) * rr))
            edge_a.append(((c + n * dt).x, (c + n * dt).z))
            edge_b.append(((c - n * dt).x, (c - n * dt).z))
        plan(d, DRUM_Y + 0.08).plate(edge_a + edge_b[::-1], 0.0, top - 0.08 - DRUM_Y - 0.08, "hull" if k % 2 else "merge_light", 0.0, lv=1 if k % 2 == 0 else 2)
        tip = Vector((math.cos(math.radians(a0 + 28)) * (DRUM_R - 0.07), 0, math.sin(math.radians(a0 + 28)) * (DRUM_R - 0.07)))
        q.tube((tip.x, DRUM_Y + 0.2, tip.z), (tip.x, top - 0.2, tip.z), 0.018, "glow_cyan", 6, chamfer=0, lv=0)


def lid_and_chute(r, b, i):
    a = inlet_angle(i)
    x, z = d2(a)
    D = Vector((x, 0, z))
    T = Vector((-z, 0, x))
    f = Pen(b, bone_frame((0, 0, 0), T, Y, D))                    # u = tangent, v = up, w = radial
    r_in, r_out, y_lo, y_hi = HOP
    hw = 0.24
    # hopper: four walls and a dark sloping floor
    f.span((-hw - 0.03, hw + 0.03), (y_lo, y_hi), (r_out - 0.04, r_out), "merge", 0.01, lv=2)
    f.span((-hw - 0.03, hw + 0.03), (y_lo + 0.1, y_hi), (r_in, r_in + 0.04), "merge", 0.01, lv=2)
    for s in (-1, 1):
        f.span(tuple(sorted((s * hw, s * (hw + 0.03)))), (y_lo, y_hi), (r_in, r_out - 0.04), "merge_light", 0.006, lv=2)
        f.span(tuple(sorted((s * (hw + 0.03), s * (hw + 0.045)))), (y_hi - 0.08, y_hi - 0.03), (r_in + 0.03, r_out - 0.07), "safety", 0.0, lv=0)
    f.plate([(r_in + 0.04, y_lo + 0.1), (r_out - 0.04, y_lo + 0.22), (r_out - 0.04, y_lo + 0.18), (r_in + 0.04, y_lo + 0.06)], -hw, hw, "graphite_dark", 0.0, lv=1)
    f.span((-hw, hw), (y_lo, y_lo + 0.03), (r_in + 0.04, r_out - 0.04), "merge_dark", 0.0, lv=1)
    f.span((-hw - 0.035, hw + 0.035), (y_hi - 0.03, y_hi), (r_out - 0.045, r_out + 0.005), "safety", 0.0, lv=0)
    # stiffening ribs on the side walls and the outer wall, light strip under the rim
    for s in (-1, 1):
        for w in (r_in + 0.1, r_out - 0.12):
            f.span(tuple(sorted((s * (hw + 0.03), s * (hw + 0.055)))), (y_lo + 0.02, y_hi - 0.09), (w - 0.02, w + 0.02), "merge_dark", 0.004, lv=0)
        f.span((s * 0.2 - 0.02, s * 0.2 + 0.02), (y_lo + 0.02, y_hi - 0.04), (r_out, r_out + 0.025), "merge_dark", 0.004, lv=0)
    f.span((-0.17, 0.17), (y_hi - 0.075, y_hi - 0.055), (r_out, r_out + 0.01), "glow_cyan", 0.0, lv=0)
    # number plate on the outer wall: 1..4 pips in the inlet's colour
    colour = INLET_COLOURS[i]
    f.span((-0.16, 0.16), (y_lo + 0.06, y_lo + 0.2), (r_out, r_out + 0.012), "graphite_dark", 0.0, lv=1)
    for k in range(i + 1):
        u = (k - i / 2) * 0.07
        f.box((u, y_lo + 0.13, r_out + 0.016), (0.045, 0.07, 0.01), colour, bevel=0, lv=0)
    # hinge knuckles on the outer wall
    for s in (-1, 1):
        f.span(tuple(sorted((s * 0.27, s * 0.3))), (y_hi - 0.04, FLAP_Y + 0.02), (FLAP_R - 0.03, FLAP_R + 0.03), "graphite", 0.0, lv=1)
    # chute from the hopper's mouth down into the funnel
    o = D * (r_in + 0.03) + Vector((0, y_lo + 0.03, 0))
    e = D * (RIM_R - 0.12) + Vector((0, RIM_Y + 0.05, 0))
    s_dir = (e - o).normalized()
    n = T.cross(s_dir).normalized()
    if n.y < 0:
        n = -n
    length = (e - o).length
    c = Pen(b, bone_frame(tuple(o), T, n, s_dir))
    c.span((-hw, hw), (-0.03, 0.0), (0.0, length), "merge_dark", 0.0, lv=2)
    c.span((-hw * 0.6, hw * 0.6), (0.0, 0.006), (0.05, length - 0.05), "glow_cyan", 0.0, lv=0)
    for s in (-1, 1):
        c.span(tuple(sorted((s * hw, s * (hw + 0.03)))), (-0.03, 0.14), (0.0, length), "merge", 0.006, lv=2)
    # post under the hopper, brace to the ring
    post = D * POST_R
    p = Pen(b)
    L.mast(b, (post.x, DECK, post.z), y_lo, 0.06, "graphite", collars=True)
    p.box((post.x, y_lo - 0.03, post.z), (0.2, 0.06, 0.2), "graphite", rot=(0, -a, 0), bevel=0.01, lv=1)
    p.tube(tuple(post + Vector((0, 1.95, 0)) - D * 0.05), tuple(D * 1.1 + Vector((0, RING[1] + 0.05, 0))), 0.028, "graphite", 8, lv=1)
    # flow meter on the chute's side: its rotor turns while material slides past
    mid = o + s_dir * length * 0.5 + n * 0.06
    side = mid + T * (hw + 0.03)
    p.ring(tuple(side), T, 0.0, 0.12, 0.0, 0.03, "graphite", 18, 0.004, lv=1)
    p.ring(tuple(side + T * 0.03), T, 0.1, 0.12, 0.0, 0.02, colour, 18, 0, lv=0)
    rotor = r.moving(f"Durchflussrad{i}", tuple(side + T * 0.032), b, "Spin", tuple(round(v, 6) for v in T), 300, "working",
                     f"flow meter on chute {i} spins while material slides down")
    q = Pen(rotor)
    q.ring(tuple(side + T * 0.032), T, 0.0, 0.03, 0.0, 0.03, "chrome", 10, 0, lv=0)
    for k in range(4):
        ang = k * 90
        rad = math.radians(ang)
        dvec = s_dir * math.cos(rad) + n * math.sin(rad)
        q.tube(tuple(side + T * 0.045 + dvec * 0.02), tuple(side + T * 0.045 + dvec * 0.085), 0.013, "safety", 6, chamfer=0, lv=0)
    # the lid (code: turns RIG["flap"] about cross(up, radial) and lifts its inner edge)
    lid = coded(r, f"Einlassklappe{i}", tuple(D * FLAP_R + Vector((0, FLAP_Y, 0))), b)
    g = Pen(lid, bone_frame((0, 0, 0), T, Y, D))
    g.span((-0.27, 0.27), (FLAP_Y - 0.012, FLAP_Y + 0.02), (r_in - 0.03, FLAP_R - 0.03), "merge_light", 0.008, lv=2)
    g.span((-0.2, 0.2), (FLAP_Y + 0.02, FLAP_Y + 0.03), (r_in + 0.02, r_in + 0.08), "safety", 0.0, lv=1)
    g.tube((-0.265, FLAP_Y, FLAP_R), (0.265, FLAP_Y, FLAP_R), 0.017, "chrome", 10, lv=1)
    g.span((-0.12, 0.12), (FLAP_Y + 0.02, FLAP_Y + 0.05), (r_in - 0.05, r_in - 0.02), "graphite", 0.0, lv=0)
    for k in range(i + 1):
        u = (k - i / 2) * 0.08
        g.lathe((u, FLAP_Y + 0.02, (r_in + FLAP_R) / 2 + 0.02), Y, [(0.03, 0), (0.024, 0.012), (0, 0.014)], colour, 10, lv=0)


def inlet_lens(r, b):
    p = Pen(b)
    c = Vector(LENS_TOP)
    base = c.y - 0.16
    for a in (0, 90, 180, 270):
        x, z = d2(a)
        p.tube((x * (RIM_R - 0.02), RIM_Y + 0.05, z * (RIM_R - 0.02)), (x * 0.3, base + 0.04, z * 0.3), 0.03, "graphite", 8, lv=1)
        p.box((x * (RIM_R - 0.02), RIM_Y + 0.06, z * (RIM_R - 0.02)), (0.1, 0.04, 0.1), "safety", rot=(0, -a, 0), bevel=0.0, lv=0)
    L.lens(r, b, "Einlasslinse", tuple(c), Y, 0.26, "merge", "working", 90, "inlet lens turns while beams deliver", glow="glow_cyan", closed=False)
    r.anchor("Port_In", (0, HEIGHT + 0.6, 0), b)


# ------------------------------------------------------------------ outlet on +x
def outlet(r, b):
    p = Pen(b)
    y = SPOUT_Y
    p.tube((1.0, y, 0), (1.3, y, 0), 0.17, "merge_dark", 20, lv=2)
    p.ring((1.04, y, 0), X, 0.165, 0.215, 0.0, 0.06, "graphite", 20, 0, lv=1)
    # valve body with its hand wheel
    p.box((1.38, y, 0), (0.18, 0.44, 0.44), "merge", bevel=0.04, lv=2)
    p.box((1.38, y + 0.22, 0), (0.12, 0.06, 0.12), "graphite", bevel=0.0, lv=1)
    p.tube((1.38, y + 0.25, 0), (1.38, y + 0.33, 0), 0.025, "chrome", 8, lv=1)
    wheel = r.moving("Ventilrad0", (1.38, y + 0.34, 0), b, "Turn", Y, 90, "power", "hand wheel of the outlet valve turns open when the merger gets power")
    q = Pen(wheel)
    q.ring((1.38, y + 0.34, 0), Y, 0.1, 0.13, 0.0, 0.025, "red", 18, 0.006, lv=1)
    q.ring((1.38, y + 0.34, 0), Y, 0.0, 0.035, 0.0, 0.035, "graphite", 10, 0, lv=0)
    for k in range(3):
        a = 120 * k
        x, z = d2(a)
        q.tube((1.38 + x * 0.03, y + 0.355, z * 0.03), (1.38 + x * 0.105, y + 0.355, z * 0.105), 0.012, "red", 6, chamfer=0, lv=0)
    p.ring((1.47, y, 0), X, 0.165, 0.22, 0.0, 0.05, "graphite", 20, 0, lv=1)
    p.tube((1.52, y, 0), (1.74, y, 0), 0.17, "merge_dark", 20, lv=2)
    p.ring((1.58, y, 0), X, 0.168, 0.19, 0.0, 0.05, "safety", 20, 0, lv=0)
    for k in range(8):
        ang = 2 * math.pi * (k + 0.5) / 8
        p.screw((1.52, y + math.cos(ang) * 0.195, math.sin(ang) * 0.195), X, 0.015)
        p.screw((1.04, y + math.cos(ang) * 0.19, math.sin(ang) * 0.19), (-1, 0, 0), 0.015)
    L.lens(r, b, "Linse0", (1.9, y, 0), X, 0.22, "merge", "working", 140, "lens ring of the outlet turns while the merger hands out")
    L.pips(b, (1.62, y + 0.48, 0), X, 1, "merge")
    p.tube((1.62, y + 0.18, 0), (1.62, y + 0.3, 0), 0.03, "graphite", 8, lv=0)
    p.tube((1.62, DECK, 0), (1.62, y - 0.15, 0), 0.06, "graphite", 12, lv=1)
    f = Pen(b, bone_frame((0, 0, 0), (0, 0, -1), Y, (1, 0, 0)))
    f.span((-0.14, 0.14), (y - 0.2, y - 0.14), (1.52, 1.72), "graphite", 0.0, lv=1)
    f.span((-0.16, 0.16), (DECK, DECK + 0.04), (1.5, 1.74), "graphite_dark", 0.0, lv=1)
    r.anchor("Port_Out", (2.3, y, 0), b)


# ------------------------------------------------------------------ machines around the housing
def guide_ring(r, b):
    ring = r.moving("Leitring", (0, RING[0] + 0.02, 0), b, "Spin", Y, -45, "power", "guide ring with its light pips circles the drum housing while powered")
    q = Pen(ring)
    y = RING[0] + 0.02
    q.ring((0, y, 0), Y, H_R + 0.035, H_R + 0.1, 0.0, 0.08, "hull_dark", 64, 0.006, lv=1)
    q.ring((0, y + 0.03, 0), Y, H_R + 0.098, H_R + 0.11, 0.0, 0.02, "graphite", 64, 0, lv=0)
    for k in range(12):
        a = 30 * k
        x, z = d2(a)
        f = Pen(ring, L.radial_frame((x * (H_R + 0.1), 0, z * (H_R + 0.1)), (x, 0, z)))
        f.box((0, y + 0.04, 0.012), (0.08, 0.03, 0.02), "glow_cyan" if k % 3 else "glow_amber", bevel=0, lv=0)


def compressor(r, b):
    """Skid on the -x side: two pump cylinders whose pistons go up and down, fan between them."""
    p = Pen(b)
    x0 = SKID_X
    q = plan(b)
    q.plate(cut_rect(x0 - 0.24, x0 + 0.24, -0.78, 0.78, 0.06), DECK, 0.56, "hull", 0.02, lv=2)
    q.plate(cut_rect(x0 - 0.26, x0 + 0.26, -0.8, 0.8, 0.07), 0.53, 0.58, "graphite", 0.0, lv=1)
    f = Pen(b, bone_frame((x0 - 0.24, 0, 0), (0, 0, -1), Y, (-1, 0, 0)))
    f.louvre((-0.62, -0.3), (0.3, 0.5), (-0.02, 0.012), 4)
    f.louvre((0.3, 0.62), (0.3, 0.5), (-0.02, 0.012), 4)
    f.span((-0.12, 0.12), (0.3, 0.5), (0.0, 0.012), "merge", 0.0, lv=0)
    f.hazard((0, 0.27, 0.006), (0.4, 0.04, 0.01), 3, lv=0)
    L.fan(r, b, "Luefter1", (x0, 0.65, 0), Y, 0.16, "power", 380, "fan of the compressor skid")
    for i, z in enumerate((-0.52, 0.52)):
        p.lathe((x0, 0.58, z), Y, [(0, 0), (0.14, 0), (0.14, 0.04), (0.12, 0.06), (0.12, 0.5), (0.135, 0.52), (0.135, 0.56), (0.07, 0.58), (0.05, 0.58), (0.05, 0.3), (0, 0.3)],
                "merge", 20, lv=2)
        p.ring((x0, 0.84, z), Y, 0.118, 0.135, 0.0, 0.06, "safety", 20, 0, lv=0)
        for k in range(4):
            p.ring((x0, 0.68 + k * 0.035, z), Y, 0.118, 0.128, 0.0, 0.014, "graphite", 20, 0, lv=0)
        piston = r.moving(f"Verdichter{i}", (x0, 1.14, z), b, "Slide", Y, 0.09 if i == 0 else -0.09, "swing",
                          f"piston {i} of the compressor goes up and down while the merger works")
        g = Pen(piston)
        g.tube((x0, 1.03, z), (x0, 1.26, z), 0.035, "chrome", 10, lv=1)
        g.lathe((x0, 1.26, z), Y, [(0, 0), (0.08, 0), (0.08, 0.06), (0.05, 0.08), (0, 0.08)], "graphite", 14, lv=1)
        g.ring((x0, 1.29, z), Y, 0.079, 0.088, 0.0, 0.02, "safety", 14, 0, lv=0)
    # air lines from the cylinders into the housing
    for z in (-0.52, 0.52):
        p.hose([(x0 + 0.13, 1.0, z), (x0 + 0.28, 1.0, z), (-1.3, 0.9, z * 0.8), (-H_R - 0.02, 0.48, z * 0.62)], 0.026, "hose", 0.1, 7, lv=0)
    p.hose([(x0 + 0.24, 0.4, 0.2), (-1.28, 0.4, 0.16), (-H_R - 0.02, 0.38, 0.12)], 0.022, "safety", 0.08, 6, lv=0)


def fan_block(r, b):
    p = Pen(b)
    bx_, bz = FAN_BLOCK
    q = plan(b)
    q.plate(cut_rect(bx_ - 0.3, bx_ + 0.3, bz - 0.3, bz + 0.3, 0.16, "b"), DECK, 0.56, "hull_shade", 0.02, lv=2)
    q.plate(cut_rect(bx_ - 0.32, bx_ + 0.32, bz - 0.32, bz + 0.32, 0.17, "b"), 0.53, 0.58, "graphite", 0.0, lv=1)
    f = Pen(b, bone_frame((bx_ - 0.3, 0, bz), (0, 0, 1), Y, (-1, 0, 0)))
    f.louvre((-0.22, 0.22), (0.3, 0.5), (-0.02, 0.012), 4)
    f = Pen(b, bone_frame((bx_, 0, bz + 0.3), (1, 0, 0), Y, (0, 0, 1)))
    f.louvre((-0.22, 0.22), (0.3, 0.5), (-0.02, 0.012), 4)
    L.fan(r, b, "Luefter0", (bx_, 0.65, bz), Y, 0.2, "power", 420, "radiator fan of the merger")
    for k, colour in enumerate(("hose", "petrol")):
        p.hose([(bx_ - 0.3, 0.42 + 0.08 * k, bz + 0.1 - 0.12 * k), (bx_ - 0.42, 0.42 + 0.08 * k, bz + 0.1 - 0.12 * k),
                (0.92 - 0.05 * k, 0.4, -0.82 + 0.05 * k)], 0.026, colour, 0.08, 6, lv=0)


def beacon_corner(r, b):
    x, z = BEACON
    p = Pen(b)
    L.mast(b, (x, DECK, z), 2.58, 0.06)
    L.beacon(r, b, (x, 2.70, z))
    # dish on a bracket off the mast
    p.tube((x, 1.66, z), (-1.55, 1.66, -1.12), 0.032, "graphite", 8, lv=1)
    p.box((-1.55, 1.67, -1.12), (0.18, 0.05, 0.18), "graphite", bevel=0.0, lv=1)
    p.tube((-1.55, 1.42, -1.12), (-1.55, 1.645, -1.12), 0.03, "graphite", 8, lv=1)
    p.tube((x, 1.4, z), (-1.55, 1.42, -1.12), 0.024, "graphite", 8, lv=0)
    L.dish(r, b, (-1.55, 1.695, -1.12), 0.24)
    p.hose([(x + 0.05, 1.2, z + 0.05), (-1.4, 0.9, -1.4), (-1.08, 0.45, -1.08)], 0.024, "hose", 0.12, 7, lv=0)


def front(r, b):
    p = Pen(b)
    L.console(r, b, 0.0, 1.88, 1.0, 0.95, "the merger's four inlets flow together as a hologram over the desk", "merge", (0, 1.05, 1.7))
    L.sight_glass(r, b, (-1.15, 0.3, 1.55), 1.6)
    p.box((-1.15, 0.27, 1.43), (0.34, 0.06, 0.3), "graphite", bevel=0.0, lv=1)
    # instrument post: fill dial (code) and pressure dial (power)
    p.box((1.15, 1.0, 1.56), (0.1, 1.52, 0.1), "graphite", bevel=0.01, lv=1)
    p.box((1.15, 1.25, 1.64), (0.46, 0.86, 0.06), "hull", bevel=0.02, lv=1)
    p.box((1.15, 1.7, 1.64), (0.48, 0.06, 0.08), "merge", bevel=0.0, lv=0)
    p.box((1.15, 0.8, 1.64), (0.48, 0.05, 0.08), "merge", bevel=0.0, lv=0)
    L.gauge(r, b, (1.15, 1.45, 1.71), 0.15)
    L.gauge(r, b, (1.15, 1.03, 1.71), 0.11, "Messzeiger0", "power", -150, "pressure dial: the merger's air builds up when it is switched on")
    p.box((1.15, 0.26, 1.56), (0.3, 0.04, 0.3), "graphite_dark", bevel=0.0, lv=0)
    L.marks(r, b, (-0.15, 0.44, 1.955), LEVELS)
    L.lamp(r, b, (1.6, 2.4, 1.6), post_from=DECK)
    L.bumper(b, -1.62, 1.72)
    p.hose([(-0.3, 0.3, 1.44), (-0.3, 0.3, 1.32), (-0.55, 0.3, 1.18)], 0.03, "hose", 0.1, 7, lv=0)
    # tread plate on the walkways
    for (x0, x1, z0, z1) in ((0.55, 0.95, 1.3, 1.86), (-0.95, -0.6, 1.36, 1.86), (0.3, 1.0, -1.86, -1.4), (-1.0, -0.3, -1.86, -1.45)):
        nx, nz = int((x1 - x0) / 0.07), int((z1 - z0) / 0.07)
        for i in range(nx):
            for j in range(nz):
                p.box((x0 + (i + 0.5) * (x1 - x0) / nx, DECK + 0.004, z0 + (j + 0.5) * (z1 - z0) / nz), (0.04, 0.008, 0.012), "hull_shade",
                      rot=(0, 45 if (i + j) % 2 else -45, 0), bevel=0, lv=0)
    # tie-down eyes
    for x, z in ((1.75, 0.6), (1.75, -0.6), (-0.6, -1.75), (0.6, 1.75)):
        p.ring((x, DECK + 0.03, z), X if abs(z) > 1 else Z, 0.03, 0.05, -0.012, 0.012, "safety", 10, 0, lv=0)
        p.box((x, DECK + 0.01, z), (0.1, 0.02, 0.1), "graphite", bevel=0, lv=0)


def colliders(r):
    r.collider("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9))
    r.collider("Trommel", (0, 1.04, 0), (2.62, 1.6, 2.62))
    r.collider("Trichter", (0, 2.12, 0), (2.0, 0.56, 2.0))
    r.collider("Pult", (0.0, 0.72, 1.66), (1.2, 0.96, 0.52))
    r.collider("Auslass", (1.6, 1.2, 0), (0.62, 1.1, 0.62))
    for i in range(4):
        x, z = d2(inlet_angle(i))
        r.collider(f"Einlass{i}", (x * 1.36, 2.79, z * 1.36), (0.62, 0.36, 0.62))
        r.collider(f"Stuetze{i}", (x * POST_R, 1.43, z * POST_R), (0.2, 2.38, 0.2))
    r.collider("Verdichter", (SKID_X, 0.76, 0), (0.52, 1.04, 1.6))
    r.collider("Luefter", (FAN_BLOCK[0] - 0.12, 0.45, FAN_BLOCK[1]), (0.88, 0.42, 0.64))
    r.collider("Mast", (BEACON[0], 1.5, BEACON[1]), (0.3, 2.5, 0.3))
    r.collider("Antenne", (-1.55, 1.75, -1.12), (0.7, 0.72, 0.5))
    r.collider("Schauglas", (-1.15, 1.08, 1.5), (0.34, 1.7, 0.34))
    r.collider("Instrumente", (1.15, 1.02, 1.62), (0.52, 1.56, 0.26))
    r.collider("Lampe", (1.6, 1.3, 1.6), (0.3, 2.2, 0.3))
    r.collider("Poller", (-1.62, 0.37, 1.72), (0.26, 0.26, 0.26))


def build(r):
    r.rig = RIG
    b = r.part("Rumpf")
    L.deck(r, b, 3.9, 3.9)
    housing(r, b)
    drum(r, b)
    for i in range(4):
        lid_and_chute(r, b, i)
    inlet_lens(r, b)
    outlet(r, b)
    guide_ring(r, b)
    compressor(r, b)
    fan_block(r, b)
    beacon_corner(r, b)
    front(r, b)
    colliders(r)


def logistics_pose(r, inlets=4, fill=0.6, t=1.0, flap=None):
    """What LogisticsRig shows while `inlets` chains deliver (preview only)."""
    turns = {"Trommel": (Y, 140 * t), "Warnleuchte": (Y, 220 * t), "Zeiger0": (Z, 120 - 240 * fill)}
    for i in range(inlets):
        turns[f"Einlassklappe{i}"] = (L.hinge(r, f"Einlassklappe{i}"), RIG["flap"] if flap is None else flap)
    return turns, {}, {"Fuellstand": fill}


# scratch checks (clash sweep): all lids open, half open, and closed
CLASH_OUTLETS = [dict(inlets=4), dict(inlets=4, flap=35.0), dict(inlets=0)]
