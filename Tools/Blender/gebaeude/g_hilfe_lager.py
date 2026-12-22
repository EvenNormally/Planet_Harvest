"""Planet Harvest · shared pieces of the store and dock buildings g16..g19 (silo, great store, cargo dock, collector station).

Drawn with gebaeude_kit (Pen, moving(), audits, review pictures) and the logistics helpers (g_hilfe_logistik: lens, pips,
beacon, mast, console, lamp). Everything that moves is declared with r.moving(...) for the motion table (BuildingRig); none of
these kinds has code-driven LogisticsRig parts.

  * armoured drums (the buffer's look: panels between ribs in tiers, orange collars), round any centre;
  * telescoping fill gauges (Pegel<tag>_<k>, Slide y with the fill signal) and the intake funnel with its rotor and
    beam catcher ring (Port_In above it);
  * beam outlets: a housing out of a wall, flange, turning lens ring (Linse<i>), pips sign (A = 1 ... D = 4) and the named
    port point 0.3 m outside the footprint edge, where Buildings/BuildingModels.StoreOutlet / AddLogisticsPorts expect it;
  * ladders with a cage, round deck rails.

Outlet colours follow the kit (outlet_a orange, outlet_b cyan, outlet_c lime as on the sorter) plus outlet_d (yellow, the
game's OutletColor(3)).
"""
import math

from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import K, Pen, X, Y, Z, bone_frame, cut_rect
import g_hilfe_logistik as L
import pump_kit as P

K.PALETTE.update({
    "violet_dark": (P.hexc("#5A3F9E"), K.PAINTED),
    "outlet_d": (P.hexc("#F5C542"), K.PAINTED),
    "glow_yellow": (P.hexc("#FFE07A"), K.CRYSTAL),
})
OUTLET_COLOURS = ("outlet_a", "outlet_b", "outlet_c", "outlet_d")
GLOW_OF = dict(L.GLOW_OF, outlet_d="glow_yellow")


# ------------------------------------------------------------------ round frames (angle a in degrees from +z towards +x)
def at(a, r0, y=0.0, c=(0.0, 0.0)):
    a = math.radians(a)
    return (c[0] + r0 * math.sin(a), y, c[1] + r0 * math.cos(a))


def normal(a):
    a = math.radians(a)
    return (math.sin(a), 0.0, math.cos(a))


def tangent(a):
    a = math.radians(a)
    return (math.cos(a), 0.0, -math.sin(a))


def surf(part, a, r0, y=0.0, c=(0.0, 0.0), inside=False):
    """Pen on a drum wall at angle a: u = along the circumference, v = up, w = outwards from radius r0."""
    return Pen(part, bone_frame(at(a, r0, y, c), tangent(a), Y, normal(a)), inside)


def arc(pen, r0, r1, a0, a1, y0, y1, colour, bevel=0.0, lv=None, step=3.0, c=(0.0, 0.0)):
    """Curved slab round the vertical axis through c: radius r0..r1, angle a0..a1, height y0..y1."""
    n = max(1, int(math.ceil(abs(a1 - a0) / step)))
    verts, faces = [], []
    for i in range(n + 1):
        a = a0 + (a1 - a0) * i / n
        for rr, y in ((r0, y0), (r1, y0), (r1, y1), (r0, y1)):
            verts.append(at(a, rr, y, c))
    for i in range(n):
        for k in range(4):
            faces.append((4 * i + k, 4 * i + (k + 1) % 4, 4 * (i + 1) + (k + 1) % 4, 4 * (i + 1) + k))
    faces += [(0, 1, 2, 3), (4 * n + 3, 4 * n + 2, 4 * n + 1, 4 * n)]
    pen.put((verts, faces), Matrix.Identity(4), colour, bevel, lv=lv)


def free(a0, a1, gaps):
    """Splits a0..a1 at the openings (centre, half width); returns the closed pieces."""
    pieces = [(a0, a1)]
    for cc, h in gaps:
        out = []
        for p0, p1 in pieces:
            for shift in (-360, 0, 360):
                g0, g1 = cc - h + shift, cc + h + shift
                if g0 < p1 and g1 > p0:
                    if p0 < g0:
                        out.append((p0, g0))
                    p0 = max(p0, g1)
            if p0 < p1:
                out.append((p0, p1))
        pieces = out
    return [p for p in pieces if p[1] - p[0] > 1.0]


def in_gap(a, gaps, extra=0.0):
    return any(abs((a - cc + 180) % 360 - 180) < h + extra for cc, h in gaps)


# ------------------------------------------------------------------ armoured drum
def drum(b, c, core, armour, y0, y1, tiers, colour_of, gaps=(), ribs=12, rib_phase=15.0, collars=(), hidden=None, step=3.0,
         far="hull", far_bands=(), bevel=0.012, bolts=True):
    """Round store drum round c (x, z): dark core (core radius, y0..y1) seen in the seams, armour panels between `ribs` ribs
    in `tiers` ((y from, y to), ...); colour_of(tier, panel) gives the panel colour. `collars` = (y0, y1, colour, proud),
    `hidden` = (a0, a1) angle span facing a neighbour: no bolts, ribs or marks there. Level 2 draws one plain drum instead."""
    hid = (lambda a: hidden is not None and in_gap(a, (((hidden[0] + hidden[1]) / 2, (hidden[1] - hidden[0]) / 2),)))
    if b.lod < 2:
        b.lathe((c[0], y0, c[1]), Y, [(0, 0), (core, 0), (core, y1 - y0), (0, y1 - y0)], "graphite", 48, lv=1)
    else:
        b.lathe((c[0], y0, c[1]), Y, [(0, 0), (armour, 0), (armour, y1 - y0), (0, y1 - y0)], far, 20, lv=2)
        for f0, f1, colour in far_bands:
            b.ring((c[0], f0, c[1]), Y, armour - 0.01, armour + 0.05, 0, f1 - f0, colour, 20, 0, lv=2)
    step = step * (1.0 if b.lod == 0 else 2.5)            # level 1: coarser arcs
    rib_angles = [rib_phase + 360.0 * k / ribs for k in range(ribs)]
    span = 360.0 / ribs
    for t, (t0, t1) in enumerate(tiers):
        for k, ra in enumerate(rib_angles):
            a0, a1 = ra - span + 1.4, ra - 1.4
            colour = colour_of(t, k)
            for p0, p1 in free(a0, a1, gaps):
                arc(b, core - 0.01, armour, p0, p1, t0, t1, colour, bevel, lv=1, step=step, c=c)
                m = (p0 + p1) / 2
                if bolts and p1 - p0 > 14 and not hid(m):
                    for e in (-1, 1):
                        b.screw(at(m + e * span * 0.3, armour, t0 + 0.1, c), normal(m + e * span * 0.3), 0.022)
                        b.screw(at(m + e * span * 0.3, armour, t1 - 0.1, c), normal(m + e * span * 0.3), 0.022)
    for k0, k1, colour, ext in collars:
        for p0, p1 in free(-180, 180, gaps):
            arc(b, core - 0.01, armour + ext, p0, p1, k0, k1, colour, 0.01 if ext > 0.05 else 0.0, lv=1 if ext > 0.03 else 0, step=step, c=c)
    for ra in rib_angles:
        if in_gap(ra, gaps, 1.6) or hid(ra):
            continue
        f = surf(b.p, ra, armour, 0.0, c)
        f.span((-0.035, 0.035), (tiers[0][0], tiers[-1][1]), (-0.02, 0.035), "graphite", 0.01, lv=1)
        for t0, t1 in tiers:
            y = (t0 + t1) / 2
            f.span((-0.05, 0.05), (y - 0.06, y + 0.06), (0.0, 0.05), "safety", 0.006, lv=0)
            f.screw((0, y, 0.05), Z, 0.016)


# ------------------------------------------------------------------ fill gauge
def gauge_column(r, part, a, core, armour, tag, y_base, seg, rise, count=4, c=(0.0, 0.0), top=None, glow="glow_violet", channel="violet_dark"):
    """Open channel in the armour (keep a gap there) with a telescoping column that rises with the fill: `count` nested
    segments of height `seg`, each rises `rise` at full fill (Pegel<tag>_<k>, Slide y, signal fill)."""
    top = top if top is not None else y_base + seg + count * rise + 0.1
    f = surf(part, a, core, 0.0, c)
    f.span((-0.16, 0.16), (y_base, top), (-0.01, 0.02), channel, 0, lv=1)
    n = int((top - y_base - 0.7) / 0.105)
    for k in range(n):
        y = y_base + 0.65 + k * 0.105
        f.span((-0.07, 0.07) if k % 5 == 4 else (-0.035, 0.035), (y - 0.008, y + 0.008), (0.02, 0.026), "hull", 0, lv=0)
    for s in (-1, 1):
        f.span(sorted((s * 0.115, s * 0.175)), (y_base - 0.02, top + 0.02), (0.0, armour - core + 0.02), "graphite", 0.01, lv=1)
        f.span(sorted((s * 0.112, s * 0.118)), (y_base + 0.6, top - 0.06), (0.04, 0.08), glow, 0, lv=0)
        for k in range(1, count + 1):
            y = y_base + seg + k * rise - 0.05
            f.span(sorted((s * 0.13, s * 0.2)), (y - 0.012, y + 0.012), (0.06, 0.105), "safety" if k == count else "hull", 0, lv=0)
    # base housing that hides the retracted column, cap at the top
    f.plate(cut_rect(-0.19, 0.19, y_base - 0.08, y_base + seg + 0.04, 0.05, "cd"), 0.0, 0.16, "hull", 0.015, lv=1)
    f.span((-0.15, 0.15), (y_base + seg + 0.01, y_base + seg + 0.04), (0.02, 0.13), "graphite_dark", 0, lv=0)
    f.span((-0.14, 0.14), (y_base + 0.15, y_base + 0.22), (0.155, 0.165), "safety", 0, lv=0)
    f.span((-0.19, 0.19), (top, top + 0.08), (0.0, 0.13), "safety", 0.01, lv=1)
    parent = part
    pen = f
    for k in range(count):
        half = 0.085 - k * 0.012
        depth = (0.025 + k * 0.006, 0.12 - k * 0.006)
        piv = pen.at((0, y_base + seg, (depth[0] + depth[1]) / 2))
        p = r.moving(f"Pegel{tag}_{k}", tuple(piv), parent, "Slide", Y, rise, "fill",
                     f"fill gauge segment {k + 1} of {count}: rises {rise} m at full fill (the column is nested, the segments add up)", bright=True)
        q = surf(p, a, core, 0.0, c)
        q.span((-half, half), (y_base, y_base + seg), depth, "graphite", 0.008, lv=1)
        q.span((-half + 0.015, half - 0.015), (y_base + 0.04, y_base + seg - 0.05), (depth[1] - 0.004, depth[1] + 0.004), glow, 0, lv=1)
        q.span((-half - 0.008, half + 0.008), (y_base + seg - 0.04, y_base + seg), (depth[0] - 0.006, depth[1] + 0.006), "safety", 0.004, lv=1)
        parent = p


# ------------------------------------------------------------------ intake funnel
def funnel(r, body, centre, base, port_y, scale=1.0, colour="safety", glow="glow_violet", name=""):
    """Intake funnel on a deck at `base` (agitator rotor inside, beam catcher ring on its rim); Port_In at port_y."""
    fx, fz = centre
    s = scale
    b = Pen(body)
    b.lathe((fx, base, fz), Y, [(0, 0), (0.34 * s, 0), (0.34 * s, 0.24 * s), (0.86 * s, 0.66 * s), (0.88 * s, 0.68 * s), (0.88 * s, 0.73 * s),
                                 (0.79 * s, 0.73 * s), (0.79 * s, 0.69 * s), (0.31 * s, 0.3 * s), (0, 0.3 * s)], colour, 40, lv=2)
    b.ring((fx, base, fz), Y, 0.3 * s, 0.42 * s, 0.02, 0.12 * s, "graphite", 24, lv=1)
    b.ring((fx, base + 0.13 * s, fz), Y, 0.33 * s, 0.37 * s, 0, 0.03, glow, 20, 0, lv=0)
    for k in range(8):
        a = 22.5 + 45 * k
        g = Pen(body, bone_frame((fx, base, fz), normal(a), Y, tangent(a)))
        g.plate([(0.33 * s, 0.12 * s), (0.37 * s, 0.12 * s), (0.37 * s, 0.25 * s), (0.88 * s, 0.68 * s), (0.84 * s, 0.68 * s), (0.33 * s, 0.25 * s)],
                -0.02, 0.02, "graphite", 0, lv=1)
        b.screw((fx + 0.835 * s * math.sin(math.radians(a)), base + 0.73 * s, fz + 0.835 * s * math.cos(math.radians(a))), Y, 0.016)
    b.ring((fx, base + 0.31 * s, fz), Y, 0.32 * s, 0.35 * s, 0, 0.03, "graphite_dark", 20, 0, lv=0)
    rotor = r.moving("Einlassrotor" + name, (fx, base + 0.3 * s, fz), body, "Spin", Y, 90, "working", "agitator in the intake funnel turns while material arrives")
    q = Pen(rotor)
    q.tube((fx, base + 0.3 * s, fz), (fx, base + 0.58 * s, fz), 0.05, "graphite", 12, lv=1)
    q.lathe((fx, base + 0.58 * s, fz), Y, [(0.07, 0), (0.07, 0.03), (0.04, 0.06), (0, 0.07)], colour, 12, lv=1)
    for k in range(3):
        a = 120 * k
        g = Pen(rotor, bone_frame((fx, base, fz), normal(a), Y, tangent(a)))
        g.plate([(0.04, 0.33 * s), (0.3 * s, 0.33 * s), (0.62 * s, 0.62 * s), (0.04, 0.62 * s)], -0.016, 0.016, "chrome" if k else "hull", 0, lv=1)
        g.span((0.58 * s, 0.62 * s), (0.56 * s, 0.62 * s), (-0.02, 0.02), glow, 0, lv=0)
    ring = r.moving("Strahlring" + name, (fx, base + 0.73 * s, fz), body, "Spin", Y, 40, "power", "beam catcher ring on the funnel rim turns while powered")
    q = Pen(ring)
    q.ring((fx, base + 0.73 * s, fz), Y, 0.8 * s, 0.87 * s, 0, 0.035, "graphite", 40, lv=1)
    q.ring((fx, base + 0.765 * s, fz), Y, 0.81 * s, 0.84 * s, 0, 0.008, glow, 40, 0, lv=0)
    for k in range(3):
        a = 120 * k + 60
        g = Pen(ring, bone_frame((fx, base + 0.73 * s, fz), normal(a), Y, tangent(a)))
        g.plate([(0.8 * s, 0.0), (0.88 * s, 0.0), (0.87 * s, 0.05), (0.8 * s, 0.06)], -0.04, 0.04, "safety", 0, lv=1)
        g.lathe((0.825 * s, 0.055, 0), (-1, 0.5, 0), [(0.02, 0), (0.014, 0.03), (0, 0.04)], glow, 8, lv=0)
    if port_y is not None:
        r.anchor("Port_In", (fx, port_y, fz), body)


# ------------------------------------------------------------------ beam outlet
def outlet(r, body, i, face, D, colour, port, count=None, wide=0.74, high=0.84, housing="hull", stripe="graphite", lens_r=0.2, anchor_out=0.3,
           y=1.0, depth=0.26, hint=""):
    """Beam outlet i on a wall: `face` = point on the wall at the outlet's height, D = outward normal (horizontal). A housing
    `depth` deep, flange, turning lens ring Linse<i> (pips sign above: i + 1 pips), Port point `anchor_out` m beyond the
    lens face (footprint edge + 0.3). Returns the lens face position."""
    D = Vector(D).normalized()
    T = Vector((0, 1, 0)).cross(D)
    o = Vector(face)
    f = Pen(body, bone_frame(tuple(o), tuple(T), Y, tuple(D)))      # u = along the wall, v = up (0 = outlet axis), w = outwards
    hw, hh = wide / 2, high / 2
    f.plate(cut_rect(-hw, hw, -hh, hh, 0.1), -0.02, depth, housing, 0.02, lv=2)
    f.plate(cut_rect(-hw + 0.05, hw - 0.05, -hh + 0.05, hh - 0.05, 0.08), depth, depth + 0.03, "graphite", 0.008, lv=1)
    for s in (-1, 1):
        f.span(sorted((s * hw, s * (hw + 0.04))), (-hh + 0.04, hh - 0.04), (0.0, depth - 0.02), colour, 0.008, lv=1)
    f.span((-hw + 0.08, hw - 0.08), (-hh - 0.03, -hh + 0.02), (0.02, depth - 0.02), stripe, 0, lv=1)
    for k in range(3):
        f.screw((-0.22 + k * 0.22, hh - 0.08, depth + 0.03), Z, 0.016)
        f.screw((-0.22 + k * 0.22, -hh + 0.08, depth + 0.03), Z, 0.016)
    lens_c = o + D * (depth + 0.03 + 0.17)
    L.lens(r, body, f"Linse{i}", tuple(lens_c), tuple(D), lens_r, colour, "working", 140, hint or f"lens ring of outlet {'ABCD'[i]} turns while it hands out",
           depth=0.16, glow=GLOW_OF.get(colour, "glow_cyan"))
    L.pips(body, tuple(o + D * (depth + 0.03) + Vector((0, hh + 0.24, 0))), tuple(D), (count or i + 1), colour, r0=0.04, gap=0.1)
    f.span((-0.05, 0.05), (hh - 0.02, hh + 0.04), (depth - 0.06, depth), "graphite", 0, lv=0)
    r.anchor(port, tuple(lens_c + D * anchor_out), body)
    return lens_c


# ------------------------------------------------------------------ ladders and rails
def ladder(b, x, z0, z_wall, y0, y1, cage_from=2.3, colour="safety", d=(0, 0, -1), wall_from=0.0, cage_r=0.3):
    """Ladder on a wall. d = outward normal of the wall (horizontal); (x, z0) = foot of the ladder's middle line, z_wall =
    distance of the wall from that line along -d (stand-offs end there, from wall_from up). Rails +-0.22 m, rungs every
    0.3 m, a hoop cage of radius cage_r from cage_from up. The names x / z0 are kept for the -z wall case."""
    D = Vector(d).normalized()
    T = Vector((0, 1, 0)).cross(D)
    if abs(D.z) > 0.5 and abs(D.x) < 1e-6:
        foot = Vector((x, 0, z0))
        gap = abs(z0 - z_wall)
    else:
        foot = Vector((x, 0, z0))
        gap = z_wall
    def pt(u, y, w):
        q = foot + T * u + D * w
        return (q.x, y, q.z)
    for s in (-1, 1):
        b.tube(pt(s * 0.22, y0 + 0.01, 0), pt(s * 0.22, y1, 0), 0.026, colour, 8, lv=1)
        k = max(y0 + 0.5, wall_from)
        while k < y1 - 0.2:
            b.tube(pt(s * 0.22, k, 0), pt(s * 0.22, k, -gap), 0.018, "graphite", 6, chamfer=0, lv=0)
            k += 1.3
    for k in range(int((y1 - y0 - 0.3) / 0.3)):
        y = y0 + 0.3 + k * 0.3
        b.tube(pt(-0.22, y, 0), pt(0.22, y, 0), 0.016, "chrome", 6, chamfer=0, lv=0)
    y = cage_from
    hoops = []
    while y < y1 - 0.1:
        hoops.append(y)
        y += 0.6
    for y in hoops:
        pts = [pt(cage_r * math.cos(math.radians(a)), y, cage_r * math.sin(math.radians(a))) for a in range(0, 181, 30)]
        b.hose([pt(0.22, y, 0)] + pts + [pt(-0.22, y, 0)], 0.014, "graphite", 0.04, 5, lv=0)
    if hoops:
        for a in (40, 90, 140):
            uu, ww = cage_r * math.cos(math.radians(a)), cage_r * math.sin(math.radians(a))
            b.tube(pt(uu, hoops[0], ww), pt(uu, hoops[-1], ww), 0.012, "graphite", 5, chamfer=0, lv=0)


def round_rail(b, radius, y, a0=-150, a1=150, c=(0.0, 0.0), height=0.3, step=30):
    """Low guard rail round a deck, open between a1 and a0 (the ladder arrives there)."""
    for a in range(a0, a1 + 1, step):
        b.tube(at(a, radius, y, c), at(a, radius, y + height, c), 0.02, "graphite", 6, chamfer=0, lv=0)
        b.lathe(at(a, radius, y, c), Y, [(0.04, 0), (0.04, 0.02), (0, 0.025)], "graphite_dark", 8, lv=0)
    for yy, colour in ((y + height, "safety"), (y + height * 0.53, "graphite")):
        pts = [at(a, radius, yy, c) for a in range(a0, a1 + 1, 10)]
        b.hose(pts, 0.018, colour, 0.0, 6, lv=0)


def rail(b, points, y, height=0.95, colour="safety", posts=1.2):
    """Straight hand rail along a polyline (x, z) at deck height y: posts, top and knee rail."""
    for (x0, z0), (x1, z1) in zip(points, points[1:]):
        n = max(1, int(math.ceil(math.hypot(x1 - x0, z1 - z0) / posts)))
        for k in range(n + (1 if (x1, z1) == points[-1] else 0)):
            t = k / n
            x, z = x0 + (x1 - x0) * t, z0 + (z1 - z0) * t
            b.tube((x, y, z), (x, y + height, z), 0.022, "graphite", 6, chamfer=0, lv=0)
    b.hose([(x, y + height, z) for x, z in points], 0.024, colour, 0.06, 6, lv=0)
    b.hose([(x, y + height * 0.5, z) for x, z in points], 0.018, "graphite", 0.06, 6, lv=0)
