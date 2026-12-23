"""Planet Harvest · Orbital cannon: platform (load-bearing ring body, plate division, profiled rim, readable
underside), railing, intake grates, beam ports, intake hopper, telescopic legs, core anchor, deck details, beacons
and the ramp modules (Unity space, see k_kit)."""
import math

from mathutils import Matrix, Vector

import k_kit as K
from k_kit import polar, rframe, trs, chamfer_rect, circle
import k_layout as Lo

D = Lo.DECK
W = Lo.WALK
SWAP_YZ = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
ZYX = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))     # outline (z, y), extruded along x


def walk_wear(a, r):
    """Authored wear of the walking plates: main traffic ramp -> breech, rear ramp, intake and teleporter."""
    w = 0.08
    for o, k in ((0.0, 0.85), (180.0, 0.6), (90.0, 0.55)):
        da = Lo.adiff(a, o)
        if da < 30:
            w = max(w, k * (1 - da / 30))
    return w


def spans(r, step, gap_fn, a_start=0.0):
    """Angular spans of `step` degrees around the ring, cut where gap_fn(a) is true."""
    out = []
    n = int(round(360 / step))
    for i in range(n):
        a0 = a_start + i * step
        a1 = a0 + step
        mid = (a0 + a1) / 2
        if gap_fn(mid):
            continue
        out.append((a0, a1))
    return out


def arcs_without(gap_fn, r, res=0.5):
    """Continuous arcs of the full circle where gap_fn(a) is false."""
    out, start = [], None
    n = int(360 / res)
    first_gap = None
    for i in range(n + 1):
        a = i * res
        free = not gap_fn(a)
        if free and start is None:
            start = a
        if (not free or i == n) and start is not None:
            out.append((start, a))
            start = None
    # join the arc crossing 0 deg
    if len(out) > 1 and out[0][0] == 0 and out[-1][1] >= 360:
        a0, _ = out.pop()
        out[0] = (a0 - 360, out[0][1])
    return out


# ------------------------------------------------------------------ platform
def build_platform(m):
    p = m.part("SE_Platform", "PLAT", (0, D, 0), {"ph_role": "walkable deck, top at local y=0.05",
                                                  "ph_platform_radius": Lo.PR, "ph_ring_radius": Lo.RING_C,
                                                  "ph_tower_foot": Lo.TOWER_FOOT})
    n = 80
    # --- load-bearing body: core hub over the anchor pillar, radial girders, leg girder ring, rim beam, top slab
    p.lathe([(0, Lo.UNDER), (7.0, Lo.UNDER), (7.6, 1.0), (7.6, 2.62), (3.85, 2.62), (3.85, 2.38), (0, 2.38)], "graphite",
            n=64, bev=0.03)
    p.lathe([(3.85, 2.62), (16.3, 2.62), (16.3, D), (3.85, D)], "graphite_dark", n=n, closed=True)
    p.lathe([(14.4, 1.35), (14.7, Lo.LEG_TOP_Y), (15.95, Lo.LEG_TOP_Y), (16.25, 0.75), (16.25, 2.62), (14.4, 2.62)], "graphite",
            n=n, closed=True, bev=0.03)
    # stiffener rings under the slab (visible from below)
    for r in (9.6, 12.2):
        p.lathe([(r - 0.12, 2.3), (r + 0.12, 2.3), (r + 0.12, 2.64), (r - 0.12, 2.64)], "graphite", n=n, closed=True, d=1)
    # radial girders: tapering webs with cut-outs between flanges (blue flanges, graphite webs, red stiffeners)
    for k in range(24):
        a = 7.5 + 15 * k
        F = rframe(a, 0, 0)
        bays = [(7.6, 9.8), (9.8, 12.2), (12.2, 14.4)]
        for (r0, r1) in bays:
            def bot(r):
                return 0.55 + (r - 7.6) / (14.4 - 7.6) * (1.35 - 0.55)
            outline = [(r0 + 0.004, bot(r0 + 0.004)), (r1 - 0.004, bot(r1 - 0.004)), (r1 - 0.004, 2.63), (r0 + 0.004, 2.63)]
            hole = [(r0 + 0.32, bot(r0) + 0.28), (r1 - 0.32, bot(r1 - 0.32) + 0.28), (r1 - 0.32, 2.34), (r0 + 0.32, 2.34)]
            p.frame_prism(outline, hole, -0.12, 0.12, "graphite", m=F, bev=0.0)
            p.box((r1, (bot(r1) + 0.03 + 2.65) / 2, 0), (0.12, 2.62 - bot(r1), 0.5), "red", m=F, bev=0.02, d=1, wear=0.3)
        p.beam(F @ Vector((7.6, 0.5, 0)), F @ Vector((14.4, 1.3, 0)), 0.56, 0.12, "gun", up=(0, 1, 0), bev=0.02)
    # outer rim beam: graphite body, blue fascia with a light groove, red protective edge on the walking level
    p.lathe([(16.25, 1.45), (16.8, 1.45), (17.15, 1.8), (17.15, 2.62), (16.25, 2.62)], "graphite", n=n, closed=True, bev=0.03)
    p.lathe([(17.1, 1.86), (17.34, 1.95), (17.46, 2.1), (17.46, 2.18), (17.4, 2.2), (17.4, 2.38), (17.46, 2.4),
             (17.46, 2.52), (17.34, 2.64), (17.1, 2.64)], "blue", n=n, closed=True, wear=0.2)
    for i in range(48):
        a = i * 7.5 + 2.0
        p.lathe([(17.38, 2.22), (17.425, 2.22), (17.425, 2.36), (17.38, 2.36)], "cyan", n=n, closed=True, a0=a, a1=a + 3.5,
                d=1)

    def curb_gap(a):
        return Lo.in_ramp(a, 0.05, 17.3) or Lo.in_balcony_neck(a, 0.0, 17.3)
    for (a0, a1) in arcs_without(curb_gap, 17.3):
        p.lathe([(16.95, 2.62), (17.36, 2.64), (17.52, 2.76), (17.52, W - 0.02), (17.42, W + 0.06), (16.95, W + 0.06)],
                "red", n=n, closed=True, a0=a0, a1=a1, bev=0.012, wear=0.55)
    # --- walking plates: inner walkway, container band, outer walkway (radial plate division, fine seams)
    zones = [(6.45, 9.4, 16, "deck"), (9.48, 12.3, 16, "deck"), (12.42, 14.9, 36, "deck_dark"), (15.0, 16.95, 48, "deck")]
    for (r0, r1, count, col) in zones:
        step = 360.0 / count
        for i in range(count):
            a0 = i * step + (step / 2 if r0 > 12 else 0)
            a1 = a0 + step
            mid = (a0 + a1) / 2
            rr1 = r1
            if r0 >= 15 and Lo.in_ramp(mid, 0.0, 16.0):
                rr1 = 17.32
            gap = 0.55 if r0 > 12 else 0.35
            prof = [(r0, D), (rr1, D), (rr1, W - 0.015), (rr1 - 0.02, W), (r0 + 0.02, W), (r0, W - 0.015)]
            p.lathe(prof, col, n=n, closed=True, a0=a0 + gap / 2, a1=a1 - gap / 2, wear=walk_wear(mid, (r0 + rr1) / 2))
    # zone dividers: flush brushed-steel strips with recessed cyan guide lights
    for r in (9.44, 12.36, 14.95):
        p.add(K.geo_lathe([(r + 0.04, W - 0.06), (r + 0.04, W - 0.008), (r - 0.04, W - 0.008), (r - 0.04, W - 0.06)], K.seg(n), caps=False), None, "steel_dark", d=1,
              outward=lambda q: K.B((0, 1, 0)))
    # (coarse levels: strip and light sag differently, so the light only rests on the strip there)
    hw, low = (0.022, 0.012) if K.CUR_LOD == 0 else (0.03, 0.0078)
    for r in (12.36, 14.95):
        for i in range(72):
            a = i * 5
            if Lo.in_ramp(a + 2.5, 0.4, r):
                continue
            p.lathe([(r - hw, W - low), (r + hw, W - low), (r + hw, W - 0.003), (r - hw, W - 0.003)], "cyan",
                    n=n, closed=True, a0=a + 1.0, a1=a + 3.6, d=1)
    # ramp entrances: hazard thresholds and arrows
    for o in Lo.RAMPS:
        dz = polar(1, o)
        side = Vector((dz.z, 0, -dz.x))
        c0 = polar(16.6, o, W)
        p.hazard(c0 - side * Lo.RAMP_HALF, c0 + side * Lo.RAMP_HALF, 0.42, 12, y=0.01)
    # service hatches (steel tread, handles)
    for a in (28, 152, 208, 332):
        F = rframe(a, 8.0, W)
        p.box((0, 0.006, 0), (1.3, 0.02, 1.0), "steel_dark", m=F, bev=0.01, d=1, wear=0.5)
        p.box((0.5, 0.02, 0), (0.06, 0.02, 0.3), "steel", m=F, bev=0, d=2)
    return p


def build_slot_markings(m):
    """Container plots SE_Slot_XX (ph_slot = reservation order, ph_slot_angle): a framed floor field around the cradle
    SE_Bay_XX with the feed line from the beam port outside and the flush channel to the ring main inside. The intake
    plot keeps its dark frame under the hopper. Pivots on the deck."""
    slots, intake = Lo.all_slots()
    for i, a in enumerate(slots + [intake]):
        name = "SE_Slot_%02d" % (i + 1) if i < len(slots) else "SE_Slot_Intake"
        props = {"ph_slot": i + 1, "ph_slot_angle": round(Lo.signed(a), 3),
                 "ph_role": "container plot on the deck: pivot = plot centre, local +z points away from the barrel"}
        if i >= len(slots):
            props = {"ph_slot": 0, "ph_slot_angle": round(a, 3), "ph_role": "intake hopper plot"}
        centre = polar(Lo.RING_C, a, D)
        s = m.part(name, "DETAIL", tuple(centre), props)
        F = Matrix.Translation(Vector((centre.x, W, centre.z))) @ Matrix.Rotation(math.radians(a), 4, 'Y')
        hw, hd = (1.08, 1.0) if i >= len(slots) else (1.72, 1.72)
        if i >= len(slots):
            s.box((0, 0.004, 0), (2 * hw, 0.012, 2 * hd), "soot", m=F, bev=0)
        # frame around the plot: chamfered corners, bolts
        c = 0.0 if i >= len(slots) else 0.62
        for e in (-1, 1):
            s.box((e * hw, 0.02, 0), (0.16, 0.05, 2 * (hd - c) + 0.16), "gun", m=F, bev=0.012, wear=0.8)
            s.box((0, 0.02, e * hd), (2 * (hw - c) - (0.16 if c == 0 else 0), 0.05, 0.16), "gun", m=F, bev=0.012, wear=0.8)
            for f in (-1, 1):
                if c:
                    s.box((e * (hw - c / 2), 0.026, f * (hd - c / 2)), (c * 1.414, 0.05, 0.16), "hazard", rot=(0, e * f * 45, 0), m=F, bev=0, wear=0.6)
                s.bolt(F @ Vector((e * hw, 0.045, f * (hd - c))), (0, 1, 0), r=0.045, h=0.02, d=2)
        if i >= len(slots):
            continue
        # feed line from the port over the rim to the cradle, valve block, flush channel to the ring main
        s.box((0, 0.05, 2.52), (0.5, 0.12, 1.5), "gun", m=F, bev=0, wear=0.8)
        for k in range(4):
            s.box((0, 0.118, 2.0 + 0.36 * k), (0.56, 0.03, 0.08), "red_dark", m=F, bev=0, d=1, wear=0.7)
        s.box((0, 0.16, 3.36), (0.78, 0.34, 0.4), "graphite", m=F, bev=0.03, wear=0.6)
        s.box((0, 0.2, 3.155), (0.5, 0.1, 0.02), "cyan", m=F, bev=0, d=1)


def build_railing(m):
    p = m.part("SE_Platform_Railing", "PLAT", (0, D, 0))
    r = Lo.RAIL_R
    top_y = W + 1.1

    def gap(a):
        return Lo.rail_gap(a)
    for (a0, a1) in arcs_without(gap, r):
        steps = max(2, int((a1 - a0) / 3.0))
        p.sweep(K.arc_points(r, a0, a1, top_y, steps), circle(0.055, 6), "red", d=0, wear=0.35)
        p.sweep(K.arc_points(r, a0, a1, W + 0.62, steps), circle(0.026, 4), "steel", d=1)
        p.sweep(K.arc_points(r, a0, a1, W + 0.32, steps), circle(0.022, 4), "steel", d=2)
        p.lathe([(r - 0.025, W - 0.01), (r + 0.025, W - 0.01), (r + 0.025, W + 0.15), (r - 0.025, W + 0.15)], "graphite", n=96, closed=True,
                a0=a0 + 0.15, a1=a1 - 0.15, d=1)
        # posts every ~2.2 m, heavier red end posts at the openings
        count = max(1, int(round((a1 - a0) / 7.5)))
        for k in range(count + 1):
            a = a0 + (a1 - a0) * k / count
            end = k in (0, count)
            F = rframe(a, r, W)
            if end:
                p.box((0, 0.585, 0), (0.2, 1.15, 0.2), "red", m=F, bev=0.03, wear=0.5)
                p.box((0, 1.19, 0), (0.26, 0.06, 0.26), "graphite", m=F, bev=0.015, d=1)
            else:
                p.prism(chamfer_rect(0.09, 0.07, 0.02), 0.04, 1.08, "blue", m=F @ SWAP_YZ, d=0, wear=0.2)
            p.box((0, 0.02, 0), (0.24, 0.04, 0.24), "graphite", m=F, bev=0.01, d=1)
            p.bolt(F @ Vector((0.08, 0.04, 0.06)), (0, 1, 0), r=0.025, h=0.02, d=2)
            p.bolt(F @ Vector((-0.08, 0.04, -0.06)), (0, 1, 0), r=0.025, h=0.02, d=2)
    return p


# ------------------------------------------------------------------ beam ports
def build_ports(m):
    slots, _ = Lo.all_slots()
    for i, a in enumerate(slots):
        idx = i + 1
        centre = polar(Lo.PORT_R, a, Lo.PORT_Y)
        base = m.part("SE_Port_%02d" % idx, "PORT", tuple(centre), {"ph_port": idx, "ph_slot": idx,
                      "ph_role": "beam receiver of container plot %d; local +z points away from the tower" % idx})
        F = rframe(a, 0, 0)
        # cantilever bracket from the rim fascia to the receiver mast (red frame with a cut-out) + graphite arm
        outline = [(17.4, 1.7), (Lo.PORT_R + 0.2, 2.45), (Lo.PORT_R + 0.2, 2.95), (17.4, 2.95)]
        hole = [(17.62, 2.06), (Lo.PORT_R - 0.12, 2.5), (Lo.PORT_R - 0.12, 2.75), (17.62, 2.75)]
        base.frame_prism(outline, hole, -0.16, 0.16, "red", m=F, bev=0.02, wear=0.4)
        base.box((17.44, 2.3, 0), (0.1, 1.1, 0.7), "graphite", m=F, bev=0.02, d=1)
        for dz in (-0.22, 0.22):
            for y in (1.95, 2.65):
                base.bolt(F @ Vector((17.48, y, dz)), polar(1, a), d=2)
        base.cyl(tuple(polar(Lo.PORT_R, a, 3.02)), 0.24, 0.14, "graphite", n=12, bev=0.02)
        base.rod(polar(Lo.PORT_R, a, 3.0), polar(Lo.PORT_R, a, Lo.PORT_Y - 0.72), 0.12, "steel", n=12)
        base.cyl(tuple(polar(Lo.PORT_R, a, Lo.PORT_Y - 0.72)), 0.3, 0.22, "red", n=12, bev=0.03, d=0, wear=0.4)
        base.box(F @ Vector((Lo.PORT_R + 0.13, 3.7, 0)), (0.05, 0.8, 0.12), "cyan", rot=(0, a, 0), bev=0, d=1)
        # sign above the ring (frame dark, face cyan glow; the game writes material name and icon on it)
        sign = m.part("SE_Port_%02d_Sign" % idx, "PORT", tuple(polar(Lo.PORT_R, a, Lo.PORT_Y + 1.25)),
                      {"ph_follows": "SE_Port_%02d" % idx, "ph_role": "sign face for the material name and icon, faces outward"})
        S = Matrix.Translation(polar(Lo.PORT_R, a, Lo.PORT_Y + 1.25)) @ Matrix.Rotation(math.radians(a), 4, 'Y')
        sign.prism(chamfer_rect(1.72, 0.76, 0.1), -0.07, 0.06, "graphite", m=S, bev=0.015)
        sign.prism(chamfer_rect(1.52, 0.58, 0.07), 0.06, 0.075, "cyan", m=S)
        sign.rod(polar(Lo.PORT_R, a, Lo.PORT_Y + 0.55), polar(Lo.PORT_R, a, Lo.PORT_Y + 0.88), 0.05, "steel", n=6, d=1)
        # receiver ring, vertex colour white, tinted with the material colour in the game
        ring = m.part("SE_Port_%02d_Ring" % idx, "PORT", tuple(centre), {"ph_follows": "SE_Port_%02d" % idx, "ph_tint": True,
                      "ph_role": "receiver ring, white, tinted with the material colour"})
        out = polar(1, a)
        side = Vector((out.z, 0, -out.x))
        pts = [centre + side * (0.6 * math.cos(2 * math.pi * k / 16)) + Vector((0, 0.6 * math.sin(2 * math.pi * k / 16), 0))
               for k in range(16)]
        ring.sweep(pts, circle(0.105, 6), "white", closed=True, caps=False, up=out)
        for k in range(4):
            t = 2 * math.pi * (k + 0.5) / 4
            q = centre + side * (0.68 * math.cos(t)) + Vector((0, 0.68 * math.sin(t), 0))
            ring.box(tuple(q), (0.16, 0.16, 0.26), "white", rot=(0, a, math.degrees(t)), bev=0.03, d=1)
        light = m.part("SE_Port_%02d_Light" % idx, "PORT", tuple(centre), {"ph_follows": "SE_Port_%02d" % idx,
                       "ph_role": "status light: off / pulsing (preview) / on (linked); emission set in Unity"})
        sphere = [(0, -0.3)] + [(0.3 * math.cos(math.radians(t)), 0.3 * math.sin(math.radians(t))) for t in range(-60, 90, 30)] \
            + [(0, 0.3)]
        light.lathe(sphere, "cyan", pos=tuple(centre), n=10)
        light.cyl(tuple(centre + out * 0.32), 0.05, 0.08, "cyan", n=6, rot=(90, a, 0), d=2)


# ------------------------------------------------------------------ water connection (v5.1)
def build_water_port(m):
    """SE_WaterPort: one standpipe receiver for every water beam (SpaceElevatorRig.UseWaterPort), with sign, tinted
    ring and status light like the material ports; a feed pipe runs under the deck to the tower and a riser climbs it."""
    a, r = Lo.WATER_PORT_ANGLE, Lo.PORT_R
    centre = polar(r, a, Lo.PORT_Y)
    base = m.part("SE_WaterPort", "PORT", tuple(centre), {"ph_water_port": True,
                  "ph_role": "receiver of every water beam; water is delivered at once (no container); local +z points away"})
    F = rframe(a, 0, 0)
    outline = [(17.4, 1.7), (r + 0.2, 2.45), (r + 0.2, 2.95), (17.4, 2.95)]
    hole = [(17.62, 2.06), (r - 0.12, 2.5), (r - 0.12, 2.75), (17.62, 2.75)]
    base.frame_prism(outline, hole, -0.16, 0.16, "red", m=F, bev=0.02, wear=0.4)
    base.box((17.42, 2.3, 0), (0.1, 1.1, 0.7), "graphite", m=F, bev=0.02, d=1)
    for dz in (-0.22, 0.22):
        for y in (1.95, 2.65):
            base.bolt(F @ Vector((17.48, y, dz)), polar(1, a), d=2)
    # standpipe from below the slab up to the intake funnel, blue bands every metre
    base.rod(polar(r, a, Lo.UNDER - 0.25), polar(r, a, Lo.PORT_Y - 0.78), 0.2, "steel", n=14, wear=0.2)
    for y in (1.2, 2.2, 3.2, 4.2):
        base.cyl(tuple(polar(r, a, y)), 0.235, 0.16, "water", n=14, d=1)
    base.cyl(tuple(polar(r, a, 3.02)), 0.3, 0.14, "graphite", n=14, bev=0.02)
    base.lathe([(0.2, 0), (0.24, 0), (0.62, 0.5), (0.68, 0.56), (0.6, 0.56), (0.18, 0.06)], "blue",
               pos=tuple(polar(r, a, Lo.PORT_Y - 0.8)), n=20)
    base.cyl(tuple(polar(r, a, Lo.PORT_Y - 0.26)), 0.6, 0.04, "cyan", n=20, d=1)
    # sign (the game writes "Wasser" and the icon on it)
    sign = m.part("SE_WaterPort_Sign", "PORT", tuple(polar(r, a, Lo.PORT_Y + 1.25)),
                  {"ph_follows": "SE_WaterPort", "ph_role": "sign face for the material name and icon, faces outward"})
    S = Matrix.Translation(polar(r, a, Lo.PORT_Y + 1.25)) @ Matrix.Rotation(math.radians(a), 4, 'Y')
    sign.prism(chamfer_rect(1.72, 0.76, 0.1), -0.07, 0.06, "graphite", m=S, bev=0.015)
    sign.prism(chamfer_rect(1.52, 0.58, 0.07), 0.06, 0.075, "cyan", m=S)
    sign.rod(polar(r, a, Lo.PORT_Y + 0.55), polar(r, a, Lo.PORT_Y + 0.88), 0.05, "steel", n=6, d=1)
    # receiver ring (white, tinted with the water colour) above the funnel, facing outward, three spray nozzles
    ring = m.part("SE_WaterPort_Ring", "PORT", tuple(centre), {"ph_follows": "SE_WaterPort", "ph_tint": True,
                  "ph_role": "receiver ring, white, tinted with the material colour"})
    out = polar(1, a)
    side = Vector((out.z, 0, -out.x))
    pts = [centre + side * (0.6 * math.cos(2 * math.pi * k / 16)) + Vector((0, 0.6 * math.sin(2 * math.pi * k / 16), 0))
           for k in range(16)]
    ring.sweep(pts, circle(0.105, 6), "white", closed=True, caps=False, up=out)
    for k in range(3):
        t = 2 * math.pi * k / 3 + math.pi / 2
        q = centre + side * (0.68 * math.cos(t)) + Vector((0, 0.68 * math.sin(t), 0))
        ring.cyl(tuple(q), 0.09, 0.22, "white", n=8, rot=(90, a, math.degrees(t)), d=1)
    light = m.part("SE_WaterPort_Light", "PORT", tuple(centre), {"ph_follows": "SE_WaterPort",
                   "ph_role": "status light: off / pulsing (preview) / on (linked); emission set in Unity"})
    sphere = [(0, -0.3)] + [(0.3 * math.cos(math.radians(t)), 0.3 * math.sin(math.radians(t))) for t in range(-60, 90, 30)] \
        + [(0, 0.3)]
    light.lathe(sphere, "cyan", pos=tuple(centre), n=10)

    # feed pipe under the slab to the tower, an arc to the riser angle, the riser up the tower base and the shaft
    pipe = m.part("SE_WaterRiser", "DETAIL", tuple(polar(7.0, Lo.WATER_RISER_ANGLE, 0.2)),
                  {"ph_role": "water feed: under the deck from the water port to the tower, riser up the shaft"})
    low = Lo.UNDER - 0.25
    path = [polar(r, a, low), polar(7.0, a, low)] + K.arc_points(7.0, a, Lo.WATER_RISER_ANGLE, low, 10)[1:]
    pipe.sweep(path, circle(0.16, 10), "steel", up=(0, 1, 0), wear=0.2)
    ra = Lo.WATER_RISER_ANGLE
    rise = [polar(7.0, ra, low), polar(6.62, ra, low + 0.4), polar(6.62, ra, 7.5), polar(Lo.RISER_PIPE_R, ra, 8.5),
            polar(Lo.RISER_PIPE_R, ra, Lo.BASE_TOP + 2 * Lo.SEG_H - 0.6)]
    pipe.sweep(rise, circle(0.16, 10), "steel", up=(1, 0, 0), wear=0.2)
    for y in [Lo.DECK + 0.9 + 1.6 * k for k in range(3)] + list(Lo.RISER_CLAMPS):
        rr = 6.62 if y < Lo.BASE_TOP else Lo.RISER_PIPE_R
        pipe.cyl(tuple(polar(rr, ra, y)), 0.2, 0.12, "water", n=10, d=1)
        if y > Lo.BASE_TOP:
            continue                       # beside the barrel, which recoils: its shoes are k_barrel.pipe_shoes
        pipe.box(tuple(polar((rr + 5.6) / 2, ra, y + 0.06)), (rr - 5.6 + 0.1, 0.08, 0.16), "graphite", rot=(0, ra, 0), d=1)
        # strut from the clamp to the breech (x of a turned box runs along the wall, z away from it)
        pipe.box(tuple(polar((rr + 5.6) / 2, ra, y + 0.045)), (0.12, 0.14, rr - 5.6 + 0.1), "graphite", rot=(0, ra, 0), d=1)
    # saddle on the collar of the breech: from here up the riser stands on its own beside the barrel
    pipe.box(tuple(polar(5.76, ra, 9.9)), (1.5303, 0.14, 0.16), "graphite", rot=(0, ra, 0), d=1)
    top = polar(Lo.RISER_PIPE_R, ra, Lo.BASE_TOP + 2 * Lo.SEG_H - 0.6)
    pipe.cyl(tuple(top), 0.26, 0.3, "red", n=12, bev=0.02)
    pipe.cyl(tuple(top + Vector((0, 0.3, 0))), 0.2, 0.04, "cyan", n=12, d=1)


# ------------------------------------------------------------------ intake hopper
def build_resource_dock(m):
    _, a = Lo.all_slots()
    c = polar(Lo.RING_C, a, 0)
    d = m.part("SE_ResourceDock", "DOCK", (c.x, D, c.z), {"ph_role": "intake hopper on the deck ring: drop target"})
    F = Matrix.Translation(Vector((c.x, W, c.z))) @ Matrix.Rotation(math.radians(a), 4, 'Y')
    d.box((0, 0.785, 0), (2.4, 1.55, 2.4), "graphite", m=F, bev=0.06, segments=2, wear=0.3)
    d.box((0, 0.1, 0), (2.5, 0.2, 2.5), "graphite_dark", m=F, bev=0.03, wear=0.6)
    for sx in (-1, 1):
        for sz in (-1, 1):
            d.box((sx * 1.22, 0.85, sz * 1.03), (0.04, 1.3, 0.36), "red", m=F, bev=0.01, d=1, wear=0.6)
            d.box((sx * 1.03, 0.85, sz * 1.22), (0.36, 1.3, 0.04), "red", m=F, bev=0.01, d=1, wear=0.6)
    for k in range(8):
        d.box((-1.05 + k * 0.3, 0.32, 1.218), (0.3, 0.16, 0.03), "hazard" if k % 2 == 0 else "graphite_dark", m=F, bev=0,
              d=1, wear=0.6)
    d.box((0, 1.15, -1.21), (1.2, 0.12, 0.03), "cyan", m=F, bev=0, d=1)
    d.box((0, 1.3, 1.215), (1.6, 0.5, 0.04), "steel_dark", m=F, bev=0.01, d=1, wear=0.7)
    # thin-walled funnel with a rolled steel lip, blue stiffener ribs, warning lamps
    y = W + 1.56
    d.lathe([(0.52, y), (0.78, y), (1.72, y + 1.45), (1.8, y + 1.8), (1.62, y + 1.82), (0.6, y + 0.36), (0.52, y + 0.3)],
            "red", pos=(c.x, 0, c.z), n=32, closed=True, bev=0.01, wear=0.35)
    d.lathe([(1.58, y + 1.76), (1.86, y + 1.76), (1.9, y + 1.86), (1.86, y + 1.96), (1.58, y + 1.96)], "steel", pos=(c.x, 0, c.z),
            n=32, closed=True, wear=0.6)
    for k in range(4):
        aa = a + 45 + 90 * k
        G = Matrix.Translation(Vector((c.x, 0, c.z))) @ rframe(aa, 0, 0)
        d.prism([(0.75, y), (1.12, y), (1.82, y + 1.5), (1.74, y + 1.5)], -0.06, 0.06, "blue", m=G, bev=0.01, d=1)
    for s in (-1, 1):
        q = polar(1.85, a + 90 * s, y + 2.05) + Vector((c.x, 0, c.z))
        d.cyl(tuple(q), 0.13, 0.22, "warn", n=8, d=1)
        d.cyl(tuple(q - Vector((0, 0.14, 0))), 0.16, 0.08, "graphite", n=8, d=1)
    return d


# ------------------------------------------------------------------ telescopic legs
def build_legs(m):
    """Cast mount with clevis and joint pin under the girder ring, blue sleeve with an red locking collar and a
    wiper seal; the steel inner tube (pivot at its top) is stretched in the game, the cast foot follows its end."""
    for i, a in enumerate(Lo.LEG_ANGLES):
        idx = i + 1
        top = polar(Lo.LEG_R, a, Lo.LEG_TOP_Y)
        sl = m.part("SE_Leg_%02d" % idx, "SUP", tuple(top), {"ph_leg": idx, "ph_role": "telescopic leg sleeve"})
        F = Matrix.Translation(top) @ Matrix.Rotation(math.radians(a), 4, 'Y')
        # mount plate (octagon) bolted under the girder ring, four radiating gussets
        sl.prism(chamfer_rect(1.5, 1.5, 0.42), 0.0, 0.16, "graphite", m=F @ trs((0, 0, 0), (90, 0, 0)), bev=0.02)
        for k in range(4):
            q = F @ Vector((0.6 * math.cos(math.pi * k / 2 + 0.79), -0.17, 0.6 * math.sin(math.pi * k / 2 + 0.79)))
            sl.bolt(q, (0, -1, 0), d=2)
        for k in range(4):
            G = F @ Matrix.Rotation(math.radians(45 + 90 * k), 4, 'Y')
            sl.prism([(0.3, 0), (0.7, 0), (0.3, -0.62)], -0.05, 0.05, "red", m=G @ Matrix.Translation((0, -0.16, 0)),
                     bev=0.01, d=1)
        # clevis cheeks and joint pin (tangential axis), knuckle of the sleeve between them
        for s in (-1, 1):
            sl.prism(K.rounded_rect(0.62, 0.78, 0.3, 3), -0.06, 0.06, "red",
                     m=F @ trs((0, -0.5, s * 0.34)), bev=0.012, wear=0.4)
        sl.cyl(tuple(F @ Vector((0, -0.62, 0))), 0.14, 0.86, "steel", n=10, rot=(90, a, 0), bev=0.01)
        for s in (-1, 1):
            sl.cyl(tuple(F @ Vector((0, -0.62, s * 0.43))), 0.2, 0.06, "graphite", n=10, rot=(90, a, 0), d=1)
        sl.lathe([(0, -0.93), (0.27, -0.93), (0.27, -0.62), (0.22, -0.4), (0, -0.4)], "graphite", pos=tuple(top), n=10, bev=0.01)
        # sleeve housing with chamfers, locking collar with bolts, wiper seal
        sl.lathe([(0.4, -1.86), (0.5, -1.86), (0.56, -1.78), (0.56, -0.98), (0.5, -0.9), (0.24, -0.9), (0.3, -0.96), (0.3, -1.86)], "blue",
                 pos=tuple(top), n=10, closed=True, bev=0.01, wear=0.25)
        sl.lathe([(0.5, -1.62), (0.62, -1.6), (0.64, -1.55), (0.64, -1.4), (0.62, -1.36), (0.5, -1.34)], "red",
                 pos=tuple(top), n=10, closed=True, wear=0.5)
        for k in range(3):
            # on the flat of the ten-sided collar, not on its circle
            t = a + 30 + 120 * k
            off = t % 36 - 18
            sl.bolt(top + polar(0.64 * math.cos(math.radians(18)) / math.cos(math.radians(off)), t, -1.48), polar(1, t - off), r=0.04, h=0.04, d=2)
        sl.lathe([(0.39, -1.92), (0.47, -1.92), (0.47, -1.84), (0.39, -1.84)], "rubber", pos=tuple(top), n=10, closed=True, d=1)
        sl.box(tuple(top + polar(0.57, a, -1.2)), (0.12, 0.5, 0.03), "cyan", rot=(0, a, 0), bev=0, d=1)
        inner_top = Lo.LEG_TOP_Y - 1.8
        length = inner_top - Lo.LEG_FOOT_Y
        inner = m.part("SE_Leg_%02d_Inner" % idx, "SUP", (top.x, inner_top, top.z), {"ph_follows": "SE_Leg_%02d" % idx,
                       "ph_telescope": True, "ph_length": round(length, 3),
                       "ph_role": "inner tube (piston), pivot at the top; scale local Y to reach the ground"})
        inner.cyl((top.x, inner_top - length / 2, top.z), 0.38, length, "steel", n=10)
        foot = m.part("SE_Leg_%02d_Foot" % idx, "SUP", (top.x, Lo.LEG_FOOT_Y, top.z), {"ph_follows": "SE_Leg_%02d_Inner" % idx,
                      "ph_role": "cast foot at the end of the inner tube (sits 0.3 m into the ground)"})
        fy = Lo.LEG_FOOT_Y
        foot.lathe([(0, fy - 0.005), (1.0, fy - 0.005), (1.0, fy + 0.18), (0.86, fy + 0.32), (0.56, fy + 0.4), (0, fy + 0.4)], "graphite",
                   pos=(top.x, 0, top.z), n=8, bev=0.02, wear=0.45)
        foot.lathe([(0.0, fy + 0.4), (0.48, fy + 0.4), (0.48, fy + 0.5), (0.42, fy + 0.62), (0, fy + 0.62)], "red",
                   pos=(top.x, 0, top.z), n=10, bev=0.01, wear=0.5)
        foot.lathe([(0.0, fy + 0.62), (0.4, fy + 0.62), (0.4, fy + 0.68), (0, fy + 0.68)], "steel_dark", pos=(top.x, 0, top.z),
                   n=10, d=1)
        for k in range(4):
            q = Vector((top.x, fy + 0.2, top.z)) + polar(0.82, a + 45 + 90 * k, 0.05)
            foot.bolt(q, (0, 1, 0), r=0.05, h=0.05, d=2)


def build_core(m):
    c = m.part("SE_CoreAnchor", "SUP", (0, 0, 0), {"ph_non_minable": True,
               "ph_role": "core anchor pillar: terrain inside COL_CoreAnchor_Keepout stays"})
    c.lathe([(0, Lo.ANCHOR_TIP), (Lo.PILLAR_R * .5, Lo.ANCHOR_TIP + 2.0), (Lo.PILLAR_R, Lo.ANCHOR_TIP + 4.0),
             (Lo.PILLAR_R, Lo.UNDER + 0.1), (0, Lo.UNDER + 0.1)], "graphite", n=24, bev=0.04)
    for k in range(6):
        a = 30 + 60 * k
        c.box(polar(Lo.PILLAR_R + 0.08, a, (Lo.ANCHOR_TIP + 4 + Lo.UNDER) / 2), (0.42, Lo.UNDER - Lo.ANCHOR_TIP - 4.2, 0.3),
              "gun", rot=(0, a, 0), bev=0.04)
    for y in range(-4, int(Lo.ANCHOR_TIP) + 4, -5):
        c.ring(Lo.PILLAR_R + 0.02, Lo.PILLAR_R + 0.2, y - 0.15, y + 0.15, "cyan", n=24, d=1)
    return c


def build_details(m):
    """Lane to the breech, warning ring of the loading arm, ring main with feeders to the plots and the breech,
    and the beacons on the deck, the lower barrel and the muzzle ring."""
    dt = m.part("SE_Details", "DETAIL", (0, D, 0))
    z0, z1, w = 7.6, 12.06, 2.7
    for s in (-1, 1):
        dt.hazard((s * w, W, z0), (s * w, W, z1), 0.26, 8, y=0.006)
    for k in range(2):
        z = z1 - 1.0 - k * 1.35
        dt.prism([(-0.7, 0), (0, 0.55), (0.7, 0), (0.45, 0), (0, 0.32), (-0.45, 0)], 0.0, 0.012, "hazard",
                 m=Matrix.Translation(Vector((0, W + 0.004, z))) @ Matrix.Rotation(math.radians(90), 4, 'X') @
                 Matrix.Rotation(math.radians(180), 4, 'Z'), d=1, wear=0.8)
    # warning ring under the path of the loading arm: hazard dashes between the lane markings
    for k in range(72):
        a = 5.0 * k
        if Lo.in_ramp(a + 1.25, 0.0, 11.6) or Lo.adiff(a + 1.25, Lo.INTAKE_SLOT_ANGLE) < 8:
            continue
        dt.lathe([(11.5, W + 0.001), (11.72, W + 0.001), (11.72, W + 0.012), (11.5, W + 0.012)], "hazard", n=144, closed=True, a0=a, a1=a + 2.5, d=1, wear=0.7)
    # switch mark on the deck below the change to the vertical rail
    F = rframe(Lo.RAIL_A, 0, W)
    for k in range(3):
        dt.prism([(8.3 + 0.7 * k, -0.6), (8.6 + 0.7 * k, -0.6), (8.2 + 0.7 * k, 0), (8.6 + 0.7 * k, 0.6), (8.3 + 0.7 * k, 0.6), (7.9 + 0.7 * k, 0)], 0.0, 0.012,
                 "hazard", m=F @ SWAP_YZ, d=1, wear=0.7)
    # ring main (flush cover plates) with feeders to the plots and to the breech
    for k in range(24):
        a0 = 15 * k + 0.4
        if Lo.in_ramp(a0 + 7.1, 0.3, 12.0):
            continue
        dt.lathe([(10.9, W - 0.02), (11.3, W - 0.02), (11.3, W + 0.014), (10.9, W + 0.014)], "gun", n=96, closed=True, a0=a0,
                 a1=a0 + 14.2, wear=0.8)
        for f in (1.2, 13.0):
            dt.bolt(polar(11.1, a0 + f, W + 0.02), (0, 1, 0), r=0.05, h=0.02, d=2)
    for a in Lo.SLOT_ANGLES:
        dt.box((11.62, 0.0, 0), (0.66, 0.04, 0.62), "gun", m=rframe(a, 0, W), bev=0, wear=0.8)
    for a in (62, 118, 160, 200, 298):
        F = rframe(a, 0, W)
        dt.box((8.8, -0.004, 0), (4.2, 0.031, 0.62), "gun", m=F, bev=0, wear=0.8)
        for k in range(9):
            dt.box((7.0 + 0.44 * k, 0.018, 0), (0.05, 0.014, 0.5), "steel_dark", m=F, bev=0, d=1, wear=0.9)
    bc = m.part("SE_Beacons", "DETAIL", (0, D, 0), {"ph_anim": "blink emission"})
    for a in (37.5, 142.5, 217.5, 322.5):             # in the gaps between the plots
        x, _, z = polar(Lo.RAIL_R - 0.42, a, 0)
        bc.cyl((x, W + 0.605, z), 0.11, 1.19, "graphite", n=10, d=0)
        bc.cyl((x, W + 0.04, z), 0.22, 0.08, "graphite", n=10, d=1)
        bc.cyl((x, W + 1.36, z), 0.24, 0.34, "warn", n=12)
        bc.cyl((x, W + 1.56, z), 0.27, 0.06, "graphite", n=12, d=1)
        for k in range(4):
            q = Vector((x, 0, z)) + polar(0.27, 45 + 90 * k, 0)
            bc.rod((q.x, W + 1.18, q.z), (q.x, W + 1.55, q.z), 0.015, "steel", n=4, d=2)
    for y, r in ((Lo.BASE_TOP + 2 * Lo.SEG_H, 5.24), (Lo.MUZZLE_Y - 0.72, Lo.MUZZLE_R)):
        for a in (30, 150, 210, 330):
            bc.box(polar(r - 0.06, a, y), (0.36, 0.4, 0.44), "graphite", rot=(0, a, 0), bev=0.02, d=1)
            bc.cyl(tuple(polar(r + 0.16, a, y)), 0.13, 0.22, "warn", n=10, rot=(90, a, 0))
    return dt


# ------------------------------------------------------------------ ramp modules (local: start z = 0, deck top y = 0)
def _deck(p, Lz, drop=0.0, lantern=True, cleats=False):
    def yy(z):
        return -drop * z / Lz

    def P(x, y, z):
        return Vector((x, yy(z) + y, z))
    # deck slab and anti-slip driving surface in 2-m panels with fine seams
    p.beam(P(0, -0.18, 0), P(0, -0.18, Lz), 6.1, 0.36, "graphite_dark", bev=0.02)
    nseg = max(2, int(round(Lz / 2.0)))
    for i in range(nseg):
        z0, z1 = Lz * i / nseg + 0.03, Lz * (i + 1) / nseg - 0.03
        p.beam(P(0, 0.02, z0), P(0, 0.02, z1), 5.6, 0.06, "deck", bev=0.01, wear=0.7)
    if cleats:
        k = int(Lz / 0.45)
        for i in range(1, k):
            z = Lz * i / k
            p.beam(P(-2.6, 0.058, z), P(2.6, 0.058, z), 0.06, 0.03, "steel_dark", up=(0, 1, 0), bev=0, d=1, wear=0.9)
    for s in (-1, 1):
        # hazard edge lines and red curbs (protective edge)
        p.beam(P(2.55 * s, 0.054, 0.05), P(2.55 * s, 0.054, Lz - 0.05), 0.12, 0.01, "hazard", bev=0, d=1, wear=0.5)
        p.sweep([P(2.95 * s, 0.0, 0), P(2.95 * s, 0.0, Lz)],
                [(-0.15, 0.0), (0.12, 0.0), (0.12, 0.16), (0.06, 0.22), (-0.15, 0.22)] if s > 0 else
                [(-0.12, 0.0), (0.15, 0.0), (0.15, 0.22), (-0.06, 0.22), (-0.12, 0.16)], "red", up=(0, 1, 0), wear=0.5)
        # side girder: I-profile (blue flanges + graphite web as one section)
        # the girder of the pitched ramp is a little slimmer: it reaches into the module before it and between its own gussets
        t = 0.006 if drop else 0.0
        ib = [(-0.3, -1.65), (0.3, -1.65), (0.3, -1.53), (0.07, -1.53), (0.07, -0.33), (0.3, -0.33), (0.3, -0.2),
              (-0.3, -0.2), (-0.3, -0.33), (-0.07, -0.33), (-0.07, -1.53), (-0.3, -1.53)]
        ib = [(math.copysign(abs(x) - t, x), y) for x, y in ib]
        p.sweep([P(3.12 * s, 0, 0.008), P(3.12 * s, 0, Lz - 0.008)], ib, "gun", up=(0, 1, 0), bev=0.0)
        p.sweep([P(3.12 * s, 0, 0.02), P(3.12 * s, 0, Lz - 0.02)], [(-0.075 + t, -1.5), (0.075 - t, -1.5), (0.075 - t, -0.36), (-0.075 + t, -0.36)],
                "graphite", up=(0, 1, 0), d=1)
        for f in (0.25, 0.75):
            p.beam(P(3.21 * s, -0.95, Lz * f - 0.7), P(3.21 * s, -0.95, Lz * f + 0.7), 0.04, 0.2, "cyan", bev=0, d=1)
        # web stiffeners
        for i in range(1, nseg):
            z = Lz * i / nseg
            p.box(tuple(P(3.12 * s, -0.93, z)), (0.5, 1.2, 0.08), "red", bev=0.01, d=2)
        # railing: posts, red top rail, steel mid rail
        p.sweep([P(3.0 * s, 1.08, 0), P(3.0 * s, 1.08, Lz)], circle(0.055, 10), "red", up=(0, 1, 0), wear=0.35)
        p.sweep([P(3.0 * s, 0.6, 0), P(3.0 * s, 0.6, Lz)], circle(0.026, 6), "steel", up=(0, 1, 0), d=1)
        n = max(2, int(round(Lz / 2.0)))
        for i in range(n + 1):
            z = min(max(Lz * i / n, 0.1), Lz - 0.1)
            p.rod(P(3.0 * s, 0.24, z), P(3.0 * s, 1.08, z), 0.045, "blue", n=8, d=0)
            p.box(tuple(P(3.0 * s, 0.24, z)), (0.18, 0.04, 0.18), "graphite", bev=0.01, d=1)
        # lower truss chord and diagonals (keeps the v4 silhouette under the bridge)
        p.sweep([P(2.6 * s, -2.5, 0.6), P(2.6 * s, -2.5, Lz - 0.6)], chamfer_rect(0.34, 0.34, 0.06), "gun", up=(0, 1, 0))
        k = max(2, int(round(Lz / 2.0)))
        for i in range(k):
            z0, z1 = 0.6 + (Lz - 1.2) * i / k, 0.6 + (Lz - 1.2) * (i + 1) / k
            a, b = (P(3.0 * s, -1.62, z0), P(2.6 * s, -2.45, z1)) if i % 2 == 0 else (P(2.6 * s, -2.45, z0), P(3.0 * s, -1.62, z1))
            p.rod(a, b, 0.1, "steel_dark", n=8, d=1)
    for i in range(max(2, int(round(Lz / 2.0))) + 1):
        z = 0.6 + (Lz - 1.2) * i / max(2, int(round(Lz / 2.0)))
        p.beam(P(-2.85, -0.5875, z), P(2.85, -0.5875, z), 0.22, 0.485, "graphite", bev=0.02, d=0)
        p.beam(P(-2.6, -2.5, z), P(2.6, -2.5, z), 0.22, 0.22, "graphite", bev=0.02, d=1)
    if lantern:
        z = Lz / 2
        p.rod(P(-3.0, 0.2, z), P(-3.0, 3.25, z), 0.08, "graphite", n=8, d=1)
        p.box(tuple(P(-2.78, 3.32, z)), (0.7, 0.18, 0.36), "graphite", bev=0.03, d=1)
        p.box(tuple(P(-2.7, 3.21, z)), (0.46, 0.05, 0.26), "warn", bev=0, d=1)


def _hinge_lugs(p, z, ydrop=0.0):
    """Hinge receivers at the module end: profiled lugs with a steel pin and bushing caps."""
    for s in (-1, 1):
        x = 2.2 * s
        lug = [(-0.42, -0.35), (0.0, -0.35), (0.44, -0.05), (0.44, 0.05), (0.0, 0.35), (-0.42, 0.35)]
        p.prism(lug, -0.16, 0.16, "red", m=Matrix.Translation(Vector((x, -1.0 - ydrop, z))) @ ZYX, bev=0.02, wear=0.5)
        p.cyl((x, -1.0 - ydrop, z), 0.19, 0.52, "steel", n=14, rot=(0, 0, 90), bev=0.01)
        for e in (-1, 1):
            p.cyl((x + e * 0.27, -1.0 - ydrop, z), 0.24, 0.04, "graphite", n=14, rot=(0, 0, 90), d=1)


def _hinge_fork(p):
    """Fork at the module start: two cheeks around the previous module's lug."""
    for s in (-1, 1):
        for o in (-0.3, 0.3):
            x = 2.2 * s + o
            p.prism(K.rounded_rect(1.05, 0.8, 0.34, 3), -0.06, 0.06, "red_dark",
                    m=Matrix.Translation(Vector((x, -1.0, 0.12))) @ ZYX, bev=0.012, wear=0.5)
        p.box((2.2 * s, -1.0, 0.45), (0.76, 0.6, 0.12), "graphite", bev=0.02, d=1)


def build_bridge_module(m, kind, prefix, yaw):
    start = Vector((0, D, Lo.BRIDGE_STARTS.get(kind, Lo.BRIDGE_STARTS["ramp"])))
    name = {"connector": "_Connector", "straight": "_Straight", "ramp": "_Ramp", "support": "_Support"}[kind]
    props = {"ph_module": kind, "ph_ramp": 1 if yaw == 0 else 2}
    p = m.part(prefix + name, "BRIDGE", tuple(start), props)
    T = Matrix.Translation(start)
    # build in module space, then move to the start (as se_build.py: p.M = translation)
    p_add = p.add

    def add(geo, mm, color, bev=0.0, d=0, wear=0.0, angle=40.0, segments=1):
        return p_add(geo, T @ (mm if mm is not None else Matrix.Identity(4)), color, bev, d, wear, angle, segments)
    p.add = add
    if kind == "connector":
        Lz = Lo.BRIDGE_LEN["connector"]
        p.props.update(ph_length=Lz, ph_note="clamps onto the platform rim at local z<0; hinge at z=+%.1f" % Lz)
        _deck(p, Lz, lantern=False)
        # rim clamp: graphite saddle with red jaws and bolts
        p.box((0, -1.26, -0.55), (6.6, 2.08, 1.5), "graphite", bev=0.06, segments=2)
        for s in (-1, 1):
            p.box((2.55 * s, -1.05, -1.35), (0.9, 1.6, 1.3), "red", bev=0.06, wear=0.4)
            for y in (-0.6, -1.5):
                p.bolt((2.55 * s, y, -2.0), (0, 0, -1), d=2)
            p.box((3.22 * s, 0.92, 0.12), (0.26, 1.84, 0.26), "red", bev=0.03, d=0, wear=0.4)
            p.box((3.22 * s, 1.86, 0.12), (0.32, 0.06, 0.32), "graphite", bev=0.01, d=1)
        _hinge_lugs(p, Lz)
    elif kind == "straight":
        Lz = Lo.BRIDGE_LEN["straight"]
        p.props.update(ph_length=Lz, ph_note="hinge joints at both ends allow +-20 deg pitch to follow the planet curvature")
        _hinge_fork(p)
        _deck(p, Lz)
        _hinge_lugs(p, Lz)
    elif kind == "ramp":
        Lz, drop = Lo.BRIDGE_LEN["ramp"], Lo.RAMP_DROP
        p.props.update(ph_length=Lz, ph_drop=drop)
        _hinge_fork(p)
        _deck(p, Lz, drop=drop, lantern=True, cleats=True)
        # ramp lip: chamfered steel plate on the ground, hazard edge, side gussets
        lip = [(-3.4, -0.25), (3.4, -0.25), (3.4, 0.12), (3.2, 0.25), (-3.2, 0.25), (-3.4, 0.12)]
        p.prism([(x, y) for x, y in lip], 0.0, 1.8, "graphite", m=Matrix.Translation(Vector((0, -drop - 0.35, Lz - 0.5))),
                bev=0.03, wear=0.7)
        p.prism([(-2.9, 0.25), (2.9, 0.25), (2.9, 0.31), (-2.9, 0.31)], 0.1, 1.3, "steel_dark",
                m=Matrix.Translation(Vector((0, -drop - 0.35, Lz - 0.4))), d=1, wear=0.9)
        p.hazard((-2.8, -drop - 0.04, Lz + 1.0), (2.8, -drop - 0.04, Lz + 1.0), 0.3, 10, y=0.0)
        for s in (-1, 1):
            p.prism([(0, 0), (1.6, 0), (0, 1.3)], -0.12, 0.12, "red",
                    m=Matrix.Translation(Vector((3.3 * s, -drop - 0.6, Lz - 1.05))) @
                    Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (-1, 0, 0, 0), (0, 0, 0, 1))), bev=0.02, d=1)
    elif kind == "support":
        leg = Lo.SUPPORT_LEG
        p.props.update(ph_leg=leg, ph_note="sits under a hinge joint; scaled along local -y to reach the ground")
        p.box((0, -2.95, 0), (7.6, 0.9, 1.8), "blue", bev=0.08, segments=2, wear=0.2)
        p.box((0, -2.46, 0), (5.4, 0.12, 1.4), "red", bev=0.02, d=1)
        for s in (-1, 1):
            p.box((2.2 * s, -2.1, 0), (0.7, 0.8, 1.2), "graphite", bev=0.04, d=1)
            top, bot = Vector((2.8 * s, -3.3, 0)), Vector((3.5 * s, -3.3 - leg, 0))
            p.sweep([top, bot], chamfer_rect(0.9, 0.9, 0.2), "blue", up=(0, 0, 1), wear=0.2)
            p.sweep([top.lerp(bot, 0.1), top.lerp(bot, 0.2)], chamfer_rect(1.04, 1.04, 0.24), "red", up=(0, 0, 1), wear=0.4)
            p.beam(top.lerp(bot, 0.35) + Vector((0, 0, 0.46)), top.lerp(bot, 0.75) + Vector((0, 0, 0.46)), 0.22, 0.06, "cyan",
                   up=(0, 0, 1), bev=0)
            p.box(tuple(bot + Vector((0, -0.3, 0))), (1.9, 0.6, 1.9), "graphite", bev=0.08, wear=0.5)
        p.beam((-2.9, -3.8 - leg * 0.15, 0.02), (3.2, -3.3 - leg * 0.75, 0.02), 0.26, 0.26, "graphite", up=(0, 0, 1), bev=0.02, d=1)
        p.beam((2.9, -3.8 - leg * 0.15, -0.02), (-3.2, -3.3 - leg * 0.75, -0.02), 0.26, 0.26, "graphite", up=(0, 0, 1), bev=0.02, d=1)
    p.add = p_add
    if yaw:
        p.mesh_transform = K.unity_rotation_y(yaw)
        p.pivot = Matrix.Rotation(math.radians(yaw), 4, 'Y') @ p.pivot
    return p
