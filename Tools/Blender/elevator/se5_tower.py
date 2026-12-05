"""Planet Harvest · Space Elevator v5: tower foot with the cabin portal, shaft segments, crown, crown ring, tether,
cabin and gate (Unity space, see se5_kit)."""
import math

from mathutils import Matrix, Vector

import se5_kit as K
from se5_kit import polar, rframe, trs, chamfer_rect, poly_inset
import se5_layout as Lo

D = Lo.DECK
W = Lo.WALK
BUTTRESS = (70, 125, 160, 200, 235, 290)
SCREENS = (52, -52)
HATCHES = (142, 218)
VENTS = (110, 250)
CHUTE = 90.0
PORTAL_X = 2.95          # half clear width of the cabin portal
PORTAL_TOP = 7.9         # clear height top (y)
FRAME_X = 3.95           # outer edge of the orange portal frame
FRAME_Z = 6.85           # front face of the portal frame
REVEAL_Z = 3.2           # where the reveal meets the shaft wall


def _intervals(a0, a1, blocked, half):
    """Angular intervals in [a0, a1] without +-half around the blocked angles."""
    cuts = sorted(b % 360 for b in blocked)
    out, start = [], a0
    for b in cuts:
        if a0 < b < a1:
            if b - half > start + 0.5:
                out.append((start, b - half))
            start = b + half
    if a1 > start + 0.5:
        out.append((start, a1))
    return out


# ------------------------------------------------------------------ tower foot
def build_base(m):
    p = m.part("SE_Tower_Base", "TOWER", (0, D, 0), {"ph_role": "tower foot on the deck, cabin portal faces +z"})
    a0, a1 = Lo.PORTAL_HALF, 360 - Lo.PORTAL_HALF
    # load-bearing core body (visible in the panel seams)
    p.lathe([(Lo.SHAFT_IN, D), (6.0, D), (6.0, 9.3), (5.6, 9.8), (Lo.SHAFT_IN, 9.8)], "graphite_dark", n=72, closed=True,
            a0=a0, a1=a1)
    # plinth with chamfered top, foot ring on the deck
    p.lathe([(5.9, D), (6.5, D), (6.5, D + 0.28), (6.32, D + 0.46), (5.9, D + 0.46)], "graphite", n=72, closed=True,
            a0=a0 - 2, a1=a1 + 2, bev=0.02, wear=0.5)
    p.lathe([(6.25, D), (6.62, D), (6.62, W + 0.01), (6.25, W + 0.01)], "steel_dark", n=72, closed=True, a0=a0 - 4,
            a1=a1 + 4, d=1, wear=0.6)
    # ivory cladding: two tiers of proud panels between the buttresses, separated by fine seams
    feats = list(BUTTRESS) + [CHUTE] + list(HATCHES)
    for (y0, y1) in ((D + 0.52, 5.95), (6.55, 8.95)):
        for (b0, b1) in _intervals(a0 + 6.5, a1 - 6.5, feats, 4.2):
            steps = max(1, int(round((b1 - b0) / 16.0)))
            for k in range(steps):
                c0 = b0 + (b1 - b0) * k / steps + 0.22
                c1 = b0 + (b1 - b0) * (k + 1) / steps - 0.22
                p.lathe([(6.0, y0), (6.13, y0), (6.19, y0 + 0.06), (6.19, y1 - 0.06), (6.13, y1), (6.0, y1)], "ivory",
                        n=72, closed=True, a0=c0, a1=c1, wear=0.15)
    # orange protective band between the tiers, with clamp blocks
    p.lathe([(6.0, 6.0), (6.22, 6.0), (6.27, 6.06), (6.27, 6.44), (6.22, 6.5), (6.0, 6.5)], "orange", n=72, closed=True,
            a0=a0 + 6, a1=a1 - 6, wear=0.35)
    for a in range(int(a0) + 14, int(a1) - 8, 18):
        if any(K.polar(1, a).dot(K.polar(1, b)) > math.cos(math.radians(5)) for b in feats):
            continue
        p.box(polar(6.3, a, 6.25), (0.34, 0.62, 0.12), "graphite", rot=(0, a, 0), bev=0.02, d=1)
        p.bolt(polar(6.36, a, 6.42), polar(1, a), d=2)
        p.bolt(polar(6.36, a, 6.08), polar(1, a), d=2)
    # top collar and cap over the first segment flange
    p.lathe([(5.35, 8.98), (6.24, 8.98), (6.33, 9.08), (6.33, 9.7), (6.22, 9.82), (5.35, 9.82)], "graphite", n=72,
            closed=True, a0=0, a1=360, bev=0.02)
    p.lathe([(4.85, 9.8), (6.42, 9.8), (6.42, 10.02), (5.62, 10.84), (4.85, 10.84)], "ivory", n=72, closed=True, bev=0.03,
            wear=0.2)
    p.lathe([(6.42, 9.84), (6.5, 9.86), (6.5, 9.98), (6.42, 10.0)], "orange", n=72, closed=True, d=1)
    # cast buttresses with lightening holes, orange load caps, bolted foot plates
    for a in BUTTRESS:
        F = rframe(a, 6.0, D)
        outline = [(0.0, 0.0), (2.0, 0.0), (2.0, 0.36), (0.0, 4.75)]
        hole = [(0.3, 0.42), (1.55, 0.42), (1.55, 0.55), (0.3, 3.42)]
        p.frame_prism(outline, hole, -0.36, 0.36, "ivory", m=F, bev=0.04, wear=0.2)
        p.prism(hole, -0.16, 0.16, "graphite_dark", m=F, d=1)
        # orange cap strip along the sloped back
        top0, top1 = F @ Vector((1.92, 0.42, 0)), F @ Vector((0.08, 4.72, 0))
        p.beam(top0, top1, 0.8, 0.12, "orange", up=polar(1, a), bev=0.03, wear=0.5)
        p.box(F @ Vector((1.15, 0.06, 0)), (0.9, 0.12, 2.6), "graphite", m=Matrix.Identity(4), rot=(0, a, 0), bev=0.03,
              wear=0.4)
        p.box(polar(7.45, a, D + 0.06), (1.0, 0.12, 1.1), "graphite", rot=(0, a, 0), bev=0.03, wear=0.4)
        for dx in (-0.36, 0.36):
            for dr in (6.9, 7.8):
                q = polar(dr, a, D + 0.12) + polar(1, a + 90) * dx
                p.bolt(q, (0, 1, 0), d=2)
    # maintenance hatches (framed, recessed door, handle, warning light)
    for a in HATCHES:
        F = rframe(a, 6.05, D)
        p.prism(chamfer_rect(2.0, 2.9, 0.18), -0.95, 0.0, "orange", m=F @ trs((0.22, 1.95, 0), (0, 90, 0)), bev=0.02,
                wear=0.4)
        p.prism(chamfer_rect(1.6, 2.5, 0.12), -0.8, 0.0, "ivory_dark", m=F @ trs((0.16, 1.95, 0), (0, 90, 0)), d=1)
        p.box((0.36, 1.95, 0.55), (0.06, 0.45, 0.06), "steel", m=F, bev=0.01, d=2)
        p.box((0.32, 3.55, 0), (0.08, 0.12, 0.5), "warn", m=F, bev=0, d=2)
    # ventilation louvres
    for a in VENTS:
        F = rframe(a, 6.12, D)
        p.box((0.06, 6.95, 0), (0.18, 0.9, 2.1), "graphite", m=F, bev=0.03)
        for k in range(5):
            p.box((0.16, 6.62 + k * 0.17, 0), (0.06, 0.05, 1.9), "graphite_dark", m=F, rot=(0, 0, 25), bev=0, d=2)
    # intake chute towards the hopper (+x)
    F = rframe(CHUTE, 6.0, D)
    p.prism(chamfer_rect(1.3, 1.3, 0.15), 0.0, 0.5, "orange", m=F @ trs((0.25, 1.35, 0), (0, 90, 0)), bev=0.03, wear=0.5)
    p.prism(chamfer_rect(0.95, 0.95, 0.1), -0.1, 0.48, "graphite_dark", m=F @ trs((0.25, 1.35, 0), (0, 90, 0)), d=1)
    p.beam(F @ Vector((0.55, 0.78, 0)), F @ Vector((1.0, 0.62, 0)), 1.0, 0.06, "steel", up=(0, 1, 0), bev=0.01, d=1, wear=0.6)
    build_portal(p)
    return p


def build_portal(p):
    """Cabin portal at +z: deep reveal with gate guide channels, a heavy steel threshold, orange portal frame and a
    lintel with the gate housing. Clear opening 2 x PORTAL_X wide, up to PORTAL_TOP."""
    Y = K.yflip_frame()
    for s in (-1, 1):
        # reveal block: inner face at |x| = PORTAL_X, from the shaft wall to the frame front
        xi, xo = PORTAL_X, FRAME_X
        outline = [(xi, REVEAL_Z), (xo, 4.62), (xo, FRAME_Z - 0.22), (xo - 0.22, FRAME_Z), (xi, FRAME_Z)]
        if s < 0:
            outline = [(-x, z) for x, z in reversed(outline)]
        p.prism(outline, D, 9.8, "graphite", m=Y, bev=0.03, wear=0.25)
        # orange portal pilaster on the front (load frame), chamfered
        pil = [(xi - 0.02, FRAME_Z - 0.55), (xo + 0.12, FRAME_Z - 0.55), (xo + 0.12, FRAME_Z - 0.1), (xo - 0.06, FRAME_Z + 0.12),
               (xi + 0.16, FRAME_Z + 0.12), (xi - 0.02, FRAME_Z - 0.06)]
        if s < 0:
            pil = [(-x, z) for x, z in reversed(pil)]
        p.prism(pil, D + 0.42, PORTAL_TOP + 0.05, "orange", m=Y, bev=0.03, wear=0.45)
        # pilaster foot shoe (graphite, bolted) and impact guard
        p.box((s * (xi + 0.5), D + 0.22, FRAME_Z - 0.2), (1.25, 0.44, 0.95), "graphite", bev=0.04, wear=0.7)
        p.box((s * (xi + 0.04), D + 0.5, FRAME_Z - 0.32), (0.12, 0.9, 0.5), "hazard", bev=0.02, d=1, wear=0.8)
        for k in range(2):
            p.bolt((s * (xi + 0.25 + 0.55 * k), D + 0.45, FRAME_Z + 0.18), (0, 0, 1), d=2)
        # gate guide channels on the reveal face (two C-profiles: outer shutter, inner cabin gate)
        for zc in (4.15, 6.0):
            x0 = s * xi
            sec = [(0.0, -0.16), (0.12, -0.16), (0.12, -0.1), (0.04, -0.1), (0.04, 0.1), (0.12, 0.1), (0.12, 0.16), (0.0, 0.16)]
            pts = [Vector((x0, D + 0.02, zc)), Vector((x0, PORTAL_TOP - 0.05, zc))]
            sec_s = [(u if s > 0 else -u, v) for u, v in sec]
            p.sweep(pts, sec_s, "steel", up=(0, 0, 1), d=0, wear=0.3)
            for y in (D + 0.9, D + 2.6, D + 4.3):
                p.bolt((s * (xi - 0.0), y, zc + 0.24), (-s, 0, 0), d=2)
        # roller block at the top of the outer guide
        p.box((s * (xi - 0.12), PORTAL_TOP - 0.25, 6.0), (0.3, 0.4, 0.5), "graphite", bev=0.03, d=1)
        p.cyl((s * (xi - 0.28), PORTAL_TOP - 0.25, 6.0), 0.12, 0.1, "steel", n=12, rot=(0, 0, 90), d=2)
        # cyan clearance light strip in the reveal
        p.box((s * (xi + 0.01), D + 3.2, 5.1), (0.04, 2.6, 0.08), "cyan", bev=0, d=1)
    # lintel: orange header beam with chamfers over a graphite gate housing
    lint = [(-FRAME_X - 0.12, FRAME_Z - 0.55), (FRAME_X + 0.12, FRAME_Z - 0.55), (FRAME_X + 0.12, FRAME_Z - 0.1),
            (FRAME_X - 0.06, FRAME_Z + 0.12), (-FRAME_X + 0.06, FRAME_Z + 0.12), (-FRAME_X - 0.12, FRAME_Z - 0.1)]
    p.prism(lint, PORTAL_TOP + 0.05, 9.05, "orange", m=Y, bev=0.04, wear=0.3)
    p.prism([(-PORTAL_X, REVEAL_Z), (PORTAL_X, REVEAL_Z), (PORTAL_X, FRAME_Z - 0.55), (-PORTAL_X, FRAME_Z - 0.55)],
            PORTAL_TOP + 0.05, 9.75, "graphite", m=Y, bev=0.02)
    # shutter housing with ribs (the lifted shutter lives in it)
    p.box((0, PORTAL_TOP - 0.18, 5.95), (2 * PORTAL_X - 0.1, 0.36, 0.55), "graphite_dark", bev=0.03)
    for k in range(9):
        x = -PORTAL_X + 0.4 + k * (2 * PORTAL_X - 0.8) / 8
        p.box((x, PORTAL_TOP - 0.2, 6.24), (0.08, 0.3, 0.06), "steel_dark", bev=0, d=2)
    p.box((0, PORTAL_TOP - 0.42, 6.22), (2 * PORTAL_X - 0.4, 0.06, 0.05), "hazard", bev=0, d=1)
    # heavy threshold: steel sill plate from the cabin rim to the portal front, ribbed, hazard edge
    arc = [(3.55 * math.sin(math.radians(t)), 3.55 * math.cos(math.radians(t))) for t in range(-56, 57, 8)]
    arc = [(x, z) for x, z in arc if abs(x) <= PORTAL_X]
    sill = [(PORTAL_X, 6.95), (-PORTAL_X, 6.95), (-PORTAL_X, arc[0][1])] + arc + [(PORTAL_X, arc[-1][1])]
    sill = list(reversed(sill))
    p.prism(sill, D - 0.12, W + 0.015, "steel_dark", m=Y, bev=0.015, wear=0.8)
    for k in range(10):
        z = 4.0 + k * 0.28
        p.box((0, W + 0.025, z), (2 * PORTAL_X - 0.3, 0.02, 0.06), "steel", bev=0, d=2, wear=0.9)
    p.hazard((-PORTAL_X + 0.1, W, 6.72), (PORTAL_X - 0.1, W, 6.72), 0.32, 10, y=0.022, d=1)
    p.box((0, W - 0.03, 3.62), (2 * PORTAL_X - 0.6, 0.12, 0.22), "orange", bev=0.02, d=1, wear=0.9)


def build_status_display(m):
    disp = m.part("SE_StatusDisplay", "DETAIL", (0, D, 0), {"ph_role": "emissive status screens (tinted with the state)"})
    for a in SCREENS:
        F = rframe(a, 6.2, D)
        disp.prism(chamfer_rect(2.1, 1.45, 0.18), -0.12, 0.1, "graphite", m=F @ trs((0.08, 3.15, 0), (0, 90, 0)), bev=0.02)
        disp.prism(chamfer_rect(1.8, 1.15, 0.12), 0.08, 0.13, "cyan", m=F @ trs((0.08, 3.15, 0), (0, 90, 0)))
        disp.box((0.2, 2.3, 0), (0.12, 0.14, 1.4), "orange", m=F, bev=0.02, d=1)
    disp.box((0, 8.5, FRAME_Z + 0.14), (3.4, 0.38, 0.05), "cyan", bev=0)
    for s in (-1, 1):
        disp.box((s * 2.25, 8.5, FRAME_Z + 0.15), (0.7, 0.24, 0.05), "cyan_soft", bev=0, d=1)


# ------------------------------------------------------------------ shaft segments
def segment_geo(s, y0, var):
    n = 48
    top = y0 + Lo.SEG_H
    # profiled segment flange with an orange locking band and bolts
    s.lathe([(Lo.SHAFT_IN, y0), (5.24, y0), (5.38, y0 + 0.1), (5.38, y0 + 0.6), (5.24, y0 + 0.7), (Lo.SHAFT_IN, y0 + 0.7)],
            "ivory", n=n, closed=True, bev=0.02, wear=0.25)
    s.lathe([(5.38, y0 + 0.2), (5.44, y0 + 0.23), (5.44, y0 + 0.47), (5.38, y0 + 0.5)], "orange", n=n, closed=True, d=0,
            wear=0.3)
    for k in range(8):
        s.bolt(polar(5.45, k * 45 + 22.5, y0 + 0.35), polar(1, k * 45 + 22.5), r=0.07, h=0.05, d=2)
    # shaft wall (dark), glazing over the front so the cabin shows, mullions
    s.lathe([(Lo.SHAFT_IN, y0 + 0.7), (Lo.SHAFT_OUT, y0 + 0.7), (Lo.SHAFT_OUT, top), (Lo.SHAFT_IN, top)], "graphite_dark",
            n=n, closed=True, a0=48, a1=312)
    s.lathe([(4.5, y0 + 0.7), (4.6, y0 + 0.7), (4.6, top), (4.5, top)], "glass", n=n, closed=True, a0=-48, a1=48)
    for a in (-24, 0, 24):
        s.box(polar(4.62, a, (y0 + 0.7 + top) / 2), (0.14, Lo.SEG_H - 0.7, 0.12), "graphite", rot=(0, a, 0), bev=0.02)
    s.lathe([(4.5, y0 + 4.28), (4.68, y0 + 4.28), (4.68, y0 + 4.42), (4.5, y0 + 4.42)], "graphite", n=n, closed=True, a0=-48,
            a1=48)
    # cabin guide rails inside (steel T-rails on graphite brackets), visible through the glazing
    for k in range(4):
        a = 45 + 90 * k
        F = rframe(a, 0, 0)
        tee = [(-0.04, -0.13), (0.04, -0.13), (0.04, -0.03), (0.16, -0.03), (0.16, 0.03), (-0.16, 0.03), (-0.16, -0.03),
               (-0.04, -0.03)]
        pts = [polar(Lo.GUIDE_R + 0.13, a, y0), polar(Lo.GUIDE_R + 0.13, a, top)]
        s.sweep(pts, [(v, u) for u, v in tee], "steel", up=polar(1, a), d=0)
        for yy in (y0 + 1.2, y0 + 4.9):
            s.beam(polar(Lo.GUIDE_R + 0.15, a, yy), polar(Lo.SHAFT_IN + 0.02, a, yy), 0.32, 0.36, "graphite", bev=0.02, d=1)
    # ribs: two big ones flank the glazing (recessed outer guide channels), five small ones around the back
    for a in (-52, 52, 100, 145, 180, 215, 260):
        big = abs(a) == 52
        w = 1.08 if big else 0.76
        F = rframe(a, 0, 0)
        sec = [(Lo.SHAFT_OUT - 0.02, -w / 2), (5.12, -w / 2), (5.3, -w / 2 + 0.12), (Lo.RIB_R, -w / 2 + 0.24),
               (Lo.RIB_R, w / 2 - 0.24), (5.3, w / 2 - 0.12), (5.12, w / 2), (Lo.SHAFT_OUT - 0.02, w / 2)]
        s.prism(sec, y0 + 0.7, top, "ivory", m=F @ Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1))),
                bev=0.025, wear=0.2)
        # recessed light channel on the rib nose
        s.box((Lo.RIB_R - 0.01, (y0 + 0.7 + top) / 2 + 0.2, 0), (0.05, Lo.SEG_H - 2.4, 0.22 if big else 0.16), "graphite_dark",
              m=F, bev=0, d=1)
        if big or a in (145, 215):
            s.box((Lo.RIB_R + 0.005, (y0 + 0.7 + top) / 2 + 0.2, 0), (0.04, Lo.SEG_H - 2.8, 0.1), "cyan", m=F, bev=0, d=1)
        # orange load brackets at the rib foot
        s.prism([(Lo.SHAFT_OUT, 0), (Lo.RIB_R + 0.1, 0), (Lo.RIB_R + 0.1, 0.36), (Lo.RIB_R - 0.05, 0.62), (Lo.SHAFT_OUT, 0.62)],
                -w / 2 - 0.06, w / 2 + 0.06, "orange", m=F @ trs((0, y0 + 0.7, 0)), bev=0.025, wear=0.45)
        if big:
            # recessed outer guide rail between the rib and the glazing
            side = -1 if a > 0 else 1
            ga = a + side * 4.2
            s.sweep([polar(4.72, ga, y0 + 0.7), polar(4.72, ga, top)], chamfer_rect(0.12, 0.16, 0.03), "steel",
                    up=polar(1, ga), d=1)
    # ivory cladding panels between the small ribs (two rows, fine seams), cable tray on the back rib
    for (b0, b1) in ((56.5, 95.5), (104.5, 140.5), (149.5, 175.5), (184.5, 210.5), (219.5, 255.5), (264.5, 303.5)):
        for (ya, yb) in ((y0 + 0.76, y0 + 4.32), (y0 + 4.4, top - 0.04)):
            s.lathe([(Lo.SHAFT_OUT, ya), (4.9, ya), (4.94, ya + 0.04), (4.94, yb - 0.04), (4.9, yb), (Lo.SHAFT_OUT, yb)],
                    "ivory_dark" if (ya > y0 + 4) else "ivory", n=n, closed=True, a0=b0 + 0.3, a1=b1 - 0.3, wear=0.12)
    s.box(polar(5.42, 180, y0 + 4.35), (0.42, Lo.SEG_H - 1.6, 0.16), "graphite", rot=(0, 180, 0), bev=0.02, d=1)
    for k in range(4):
        s.box(polar(5.5, 180, y0 + 1.6 + k * 1.85), (0.52, 0.08, 0.06), "steel", rot=(0, 180, 0), bev=0, d=2)
    if var == "B":
        build_service_ring(s, y0)


def build_service_ring(s, y0):
    """Segment B: maintenance gallery around the shaft on cast brackets (frames with lightening holes)."""
    ym = y0 + 4.2
    s.lathe([(5.2, ym - 0.55), (6.85, ym - 0.3), (7.0, ym - 0.18), (7.0, ym + 0.32), (6.88, ym + 0.42), (5.2, ym + 0.42)],
            "ivory", n=72, closed=True, bev=0.03, wear=0.2)
    s.lathe([(5.4, ym + 0.42), (6.82, ym + 0.42), (6.82, ym + 0.46), (5.4, ym + 0.46)], "deck_dark", n=72, closed=True, d=1,
            wear=0.3)
    s.lathe([(7.0, ym - 0.12), (7.07, ym - 0.08), (7.07, ym + 0.26), (7.0, ym + 0.3)], "orange", n=72, closed=True, wear=0.4)
    for k in range(16):
        a = k * 22.5 + 11.25
        s.box(polar(7.075, a, ym + 0.09), (0.8, 0.12, 0.04), "cyan", rot=(0, a, 0), bev=0, d=1)
    for a in (-52, 52, 100, 145, 180, 215, 260):
        F = rframe(a, 0, 0)
        outline = [(Lo.RIB_R - 0.02, ym - 2.4), (6.7, ym - 0.62), (6.7, ym - 0.32), (Lo.RIB_R - 0.02, ym - 0.32)]
        hole = [(5.6, ym - 1.72), (6.3, ym - 0.75), (6.3, ym - 0.54), (5.6, ym - 0.54)]
        s.frame_prism(outline, hole, -0.2, 0.2, "orange", m=F, bev=0.02, wear=0.45)
    # gallery railing
    for k in range(16):
        a = k * 22.5
        s.rod(polar(6.85, a, ym + 0.46), polar(6.85, a, ym + 1.5), 0.035, "steel", n=6, d=1)
    s.sweep(K.arc_points(6.85, 0, 360, ym + 1.5, 72)[:-1], K.circle(0.05, 8), "orange", closed=True, caps=False, d=1)
    s.sweep(K.arc_points(6.85, 0, 360, ym + 1.0, 72)[:-1], K.circle(0.025, 6), "steel", closed=True, caps=False, d=2)


def build_tower(m):
    segs = {}
    for var in ("A", "B"):
        idx = Lo.SEG_PATTERN.index(var)
        y0 = Lo.BASE_TOP + idx * Lo.SEG_H
        s = m.part("SE_Tower_Segment" + var, "TOWER", (0, y0, 0),
                   {"ph_role": "modular 8 m shaft segment (%s), stacked along +y; shown as contracts complete" % var})
        segment_geo(s, y0, var)
        segs[var] = s
    return segs


# ------------------------------------------------------------------ crown, ring, tether
def build_crown(m):
    c0 = Lo.CROWN_Y
    c = m.part("SE_Tower_Crown", "TOWER", (0, c0, 0), {"ph_role": "crown on the last built segment"})
    c.lathe([(Lo.SHAFT_IN, c0), (5.24, c0), (5.38, c0 + 0.1), (5.38, c0 + 0.6), (5.24, c0 + 0.7), (Lo.SHAFT_IN, c0 + 0.7)],
            "ivory", n=72, closed=True, bev=0.02, wear=0.25)
    c.lathe([(5.38, c0 + 0.2), (5.44, c0 + 0.23), (5.44, c0 + 0.47), (5.38, c0 + 0.5)], "orange", n=72, closed=True)
    # machine room wall and eight pillars
    c.lathe([(4.0, c0 + 0.7), (4.72, c0 + 0.7), (4.72, c0 + 4.05), (4.0, c0 + 4.05)], "graphite_dark", n=72, closed=True)
    for k in range(8):
        a = 22.5 + 45 * k
        F = rframe(a, 0, 0)
        sec = [(4.7, -0.42), (5.05, -0.42), (5.22, -0.25), (5.22, 0.25), (5.05, 0.42), (4.7, 0.42)]
        c.prism(sec, c0 + 0.7, c0 + 4.1, "ivory", m=F @ Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1))),
                bev=0.03, wear=0.2)
        # gusset brackets: the load path from the pillars into the ring deck (frames with cut-outs)
        outline = [(5.15, c0 + 1.9), (7.05, c0 + 3.78), (7.05, c0 + 4.05), (5.15, c0 + 4.05)]
        hole = [(5.38, c0 + 2.55), (6.6, c0 + 3.75), (6.6, c0 + 3.83), (5.38, c0 + 3.83)]
        c.frame_prism(outline, hole, -0.17, 0.17, "orange", m=F, bev=0.02, wear=0.4)
        c.box((5.24, c0 + 2.4, 0), (0.06, 1.6, 0.14), "cyan", m=F, bev=0, d=1)
    # window band between the pillars
    for k in range(8):
        a0 = 45 * k + 22.5 + 5.5
        c.lathe([(4.72, c0 + 1.6), (4.78, c0 + 1.6), (4.78, c0 + 3.4), (4.72, c0 + 3.4)], "glass", n=72, closed=True, a0=a0,
                a1=a0 + 34, d=1)
    # ring deck with a profiled edge, orange edge band and lights
    c.lathe([(4.4, c0 + 4.0), (7.15, c0 + 4.32), (7.3, c0 + 4.45), (7.3, c0 + 5.0), (7.15, c0 + 5.12), (4.4, c0 + 5.5)],
            "ivory", n=80, closed=True, bev=0.03, wear=0.2)
    c.lathe([(7.3, c0 + 4.52), (7.37, c0 + 4.56), (7.37, c0 + 4.92), (7.3, c0 + 4.96)], "orange", n=80, closed=True)
    for k in range(12):
        a = 30 * k + 15
        c.box(polar(7.375, a, c0 + 4.74), (0.7, 0.18, 0.04), "cyan", rot=(0, a, 0), bev=0, d=1)
    # dome with orange ribs, bearing ring for the spinning crown ring, hub and tether socket
    dome = [(0, c0 + 5.4), (4.62, c0 + 5.4), (4.5, c0 + 6.2), (4.0, c0 + 7.25), (3.05, c0 + 8.1), (1.6, c0 + 8.72), (0, c0 + 8.85)]
    c.lathe(dome, "ivory", n=56, bev=0.02, wear=0.15)
    for k in range(8):
        a = 45 * k
        pts = [polar(r + 0.05, a, y) for r, y in dome[1:-1]]
        c.sweep(pts, chamfer_rect(0.22, 0.14, 0.04), "orange", up=(0, 1, 0), d=1)
    c.lathe([(4.42, c0 + 6.0), (4.62, c0 + 6.0), (4.66, c0 + 6.1), (4.66, c0 + 6.7), (4.62, c0 + 6.8), (4.42, c0 + 6.8)],
            "graphite", n=56, closed=True, d=0)
    c.cyl((0, c0 + 9.35, 0), 1.3, 1.3, "orange", n=24, bev=0.06, wear=0.3)
    c.lathe([(1.3, c0 + 8.75), (1.42, c0 + 8.75), (1.42, c0 + 8.95), (1.3, c0 + 8.95)], "graphite", n=24, closed=True, d=1)
    c.cyl((0, c0 + 10.05, 0), 0.9, 0.1, "steel", n=24, d=1)
    for a in (30, 150, 270):
        c.rod(polar(6.4, a, c0 + 5.1), polar(6.4, a, c0 + 9.6), 0.09, "steel", n=8, d=1)
        c.box(polar(6.4, a, c0 + 5.35), (0.5, 0.5, 0.5), "graphite", bev=0.04, d=1)
        c.beam(polar(6.4, a, c0 + 8.2), polar(2.2, a, c0 + 8.4), 0.08, 0.08, "steel", bev=0, d=2)
    return c


def build_crown_ring(m):
    c0 = Lo.CROWN_Y
    ring = m.part("SE_Tower_CrownRing", "TOWER", (0, c0 + 6.4, 0), {"ph_anim": "spin around local Y"})
    ring.lathe([(5.4, c0 + 6.18), (5.52, c0 + 6.1), (5.52, c0 + 6.7), (5.4, c0 + 6.62)], "graphite", n=64, closed=True)
    ring.lathe([(5.52, c0 + 6.12), (6.05, c0 + 6.12), (6.15, c0 + 6.22), (6.15, c0 + 6.58), (6.05, c0 + 6.68), (5.52, c0 + 6.68)],
               "cyan", n=64, closed=True)
    for a in (0, 120, 240):
        ring.beam(polar(4.62, a, c0 + 6.4), polar(5.45, a, c0 + 6.4), 0.3, 0.32, "graphite", bev=0.03)
        ring.box(polar(6.18, a, c0 + 6.4), (0.5, 0.5, 0.2), "orange", rot=(0, a, 0), bev=0.04, d=1)
    return ring


def build_tether(m):
    c0 = Lo.CROWN_Y
    ty = c0 + Lo.CROWN_H
    t = m.part("SE_Tether", "TOWER", (0, ty, 0), {"ph_role": "space tether, scale local Y to reach into space",
                                                  "ph_length": Lo.TETHER_L})
    t.cyl((0, ty + Lo.TETHER_L / 2, 0), 0.32, Lo.TETHER_L, "cyan", n=10)
    for k in range(3):
        a = 120 * k
        t.rod(polar(0.85, a, ty), polar(0.85, a, ty + Lo.TETHER_L), 0.12, "steel_dark", n=6, d=1)
    for k in range(5):
        t.ring(0.4, 1.1, ty + 4 + k * 8, ty + 4.45 + k * 8, "graphite", n=12, d=1)
    return t


# ------------------------------------------------------------------ cabin and gate
def build_cabin(m):
    c = m.part("SE_Cabin", "CABIN", (0, D, 0), {"ph_anim": "translate along local Y inside the shaft",
                                               "ph_travel_min": 0.0, "ph_travel_max": Lo.CAB_TRAVEL})
    R = Lo.CAB_R
    top_floor = D + 0.04
    c.lathe([(0, D - 0.56), (R - 0.12, D - 0.56), (R, D - 0.44), (R, D), (0, D)], "graphite", n=48, closed=False, bev=0.02)
    c.lathe([(0, D), (R - 0.32, D), (R - 0.32, top_floor), (0, top_floor)], "deck", n=48, closed=True, wear=0.6)
    # kick plate ring (open in the doorway), threshold strip in the doorway
    c.lathe([(R - 0.32, D), (R + 0.05, D), (R + 0.05, D + 0.3), (R - 0.02, D + 0.36), (R - 0.32, D + 0.36)], "orange", n=48,
            closed=True, a0=30, a1=330, bev=0.015, wear=0.5)
    c.lathe([(R - 0.32, D), (R + 0.05, D), (R + 0.05, top_floor), (R - 0.32, top_floor)], "steel_dark", n=48, closed=True,
            a0=-30, a1=30, wear=0.9)
    # posts, glazing, handrail, top ring
    for k in range(6):
        a = 30 + 60 * k
        F = rframe(a, 0, 0)
        sec = [(3.18, -0.2), (3.42, -0.2), (3.52, -0.1), (3.52, 0.1), (3.42, 0.2), (3.18, 0.2)]
        c.prism(sec, D + 0.36, D + 3.62, "orange", m=F @ Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1))),
                bev=0.02, wear=0.4)
        c.box((3.53, D + 2.0, 0), (0.04, 2.2, 0.07), "cyan", m=F, bev=0, d=1)
    for k in range(5):
        a0 = 30 + 60 * k + 3.4
        c.lathe([(3.27, D + 0.36), (3.33, D + 0.36), (3.33, D + 3.62), (3.27, D + 3.62)], "glass", n=48, closed=True, a0=a0,
                a1=a0 + 60 - 6.8)
    c.sweep(K.arc_points(3.12, 32, 328, D + 1.1, 40), K.circle(0.035, 6), "steel", d=1)
    c.lathe([(3.12, D + 3.62), (3.52, D + 3.62), (3.55, D + 3.7), (3.55, D + 3.95), (3.45, D + 4.02), (3.12, D + 4.02)],
            "orange", n=48, closed=True, bev=0.015, wear=0.3)
    # roof: ivory hood, cross beams, winch housing, sheave and beacon
    c.lathe([(0, D + 4.0), (3.45, D + 4.0), (3.3, D + 4.18), (2.2, D + 4.38), (0, D + 4.42)], "ivory", n=48, wear=0.15)
    for a in (45, 135):
        c.beam(polar(3.3, a, D + 4.32), polar(3.3, a + 180, D + 4.32), 0.36, 0.3, "graphite", bev=0.03)
    c.cyl((0, D + 4.5, 0), 0.82, 0.32, "orange", n=20, bev=0.04)
    c.cyl((0, D + 4.5, 0), 0.5, 0.48, "steel_dark", n=20, rot=(0, 0, 90), d=1)
    c.cyl((0, D + 4.6, 0), 0.24, 0.12, "warn", n=10, d=1)
    c.lathe([(0, D + 3.95), (1.4, D + 3.95), (1.4, D + 3.98), (0, D + 3.98)], "cyan_soft", n=24, d=1)
    # guide shoes: graphite housings with steel rollers against the T-rails
    for k in range(4):
        a = 45 + 90 * k
        for y in (D + 0.15, D + 3.75):
            c.box(polar(3.6, a, y), (0.72, 0.5, 0.36), "graphite", rot=(0, a, 0), bev=0.04)
            for dz in (-0.16, 0.16):
                q = polar(3.8, a, y) + polar(1, a + 90) * dz
                c.cyl(q, 0.1, 0.12, "steel", n=10, rot=(0, a, 90), d=1)
    # container plots in the cabin floor
    for (x, z) in ((-1.45, -1.0), (1.45, -1.0), (0.0, 1.45)):
        for sx in (-1, 1):
            for sz in (-1, 1):
                c.box((x + sx * 1.0, top_floor + 0.004, z + sz * 1.15), (0.5, 0.01, 0.1), "hazard", bev=0, d=1)
                c.box((x + sx * 1.2, top_floor + 0.004, z + sz * 0.95), (0.1, 0.01, 0.5), "hazard", bev=0, d=1)
    # control panel on the right door post
    F = rframe(30, 3.1, D)
    c.box((0, 1.2, 0), (0.1, 0.6, 0.36), "graphite", m=F, bev=0.02, d=1)
    c.box((-0.06, 1.25, 0), (0.02, 0.4, 0.26), "cyan_soft", m=F, bev=0, d=2)
    gp = polar(Lo.GATE_R, -30, D + 1.15)
    g = m.part("SE_Cabin_Gate", "CABIN", tuple(gp), {"ph_anim": "rotate around local Z (hinge at the left post) to open",
                                                     "ph_follows": "SE_Cabin"})
    p0, p1 = Vector(gp), Vector(polar(Lo.GATE_R, 30, D + 1.15))
    for i in range(7):
        g.beam(p0.lerp(p1, i / 7), p0.lerp(p1, (i + 1) / 7), 0.16, 0.2, "hazard" if i % 2 == 0 else "graphite", bev=0.02,
               wear=0.5)
    g.cyl(tuple(p0 + Vector((0, 0, 0.0))), 0.2, 0.46, "graphite", n=12, bev=0.03)
    g.cyl(tuple(p0), 0.09, 0.56, "steel", n=10, d=1)
    g.box(tuple(p1 - Vector((0.08, 0, 0))), (0.16, 0.26, 0.24), "rubber", bev=0.03, d=1)
    return c
