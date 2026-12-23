"""Planet Harvest · Orbital cannon: the twelve container templates SE_Capsule_<Kind>, one per material (Unity space).

Contract (Logistics/StageCapsule clones, scales and tints them):
  * pivot at the foot, 3.0 m high, nothing beyond r 0.85, the claws close around the neck (r 0.35) below its collar;
  * the front looks along local +z (ph_slot_angle 0): the game turns the container so that it faces away from the barrel;
  * <name>_Fill  loose content (class bulk, white, tinted): pivot on its floor, local y is scaled with the load. Every
    content is a straight column, so a partly filled one never pokes through the walls. Bodies are closed only where the
    window rows leave the column visible from all sides;
  * <name>_Glass optional clear shell (slot SE_Field), <name>_Lamp status ring (slot SE_Glow).
Every template is drawn around its foot: T(p) moves the shapes of a part to the plot the template stands on."""
import math

from mathutils import Matrix, Vector

import k_kit as K
from k_kit import polar, rframe, trs, chamfer_rect, circle
import k_layout as Lo

UP = Vector((0, 1, 0))
SWAP = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))     # outline (x, z), extruded along y
H = Lo.CAP_H
SHOULDER = 2.44            # the claws reach down to y 2.64: above the shoulder there is only the neck


def V(x, y, z):
    return Vector((x, y, z))


def hexagon(r, n=6, start=0.0):
    return circle(r, n, start)


def moved(p, foot):
    """Lets a part draw in template coordinates (foot = origin)."""
    T = Matrix.Translation(foot)
    add, rivets = p.add, p.rivets

    def add_at(geo, m, color, *a, **k):
        return add(geo, T @ (m if m is not None else Matrix.Identity(4)), color, *a, **k)

    def rivets_at(items, *a, **k):
        return rivets([(foot + Vector(q), n) for q, n in items], *a, **k)
    p.add, p.rivets = add_at, rivets_at
    return p


class Template:
    def __init__(self, m, kind, foot, role):
        self.m, self.foot, self.name = m, Vector(foot), "SE_Capsule_" + kind
        self.body = moved(m.part(self.name, "CAPS", tuple(foot), {"ph_length": H, "ph_slot_angle": 0.0, "ph_ring_radius": Lo.CAP_R,
                          "ph_role": "container template: " + role + "; cloned, scaled and tinted by the game; front = local +z"}), self.foot)

    def child(self, tail, y, props):
        p = self.m.part(self.name + tail, "CAPS", tuple(self.foot + UP * y), {"ph_follows": self.name, **props})
        return moved(p, self.foot)

    def fill(self, y, h):
        return self.child("_Fill", y, {"ph_tint": True, "ph_lit": True, "ph_length": round(h, 3),
                                       "ph_role": "content: white loose material, tinted; pivot on its floor, scale local y with the fill level"})

    def glass(self, y):
        return self.child("_Glass", y, {"ph_role": "clear shell (see-through slot SE_Field)"})

    def lamp(self, r, y, w=0.055, h=0.06, n=28, color="cyan"):
        p = self.child("_Lamp", y, {"ph_role": "status ring (emissive slot SE_Glow, colour set in Unity)"})
        p.lathe([(r - w, y - h / 2), (r, y - h / 2), (r, y + h / 2), (r - w, y + h / 2)], color, n=n, closed=True)
        return p


def heap(p, r, y, h, n=20):
    """Round content with a slightly heaped top."""
    p.lathe([(0, y), (r, y), (r, y + h - 0.1), (r * 0.6, y + h - 0.02), (0, y + h)], "bulk", n=n)


def shard(p, x, z, y, h, r, n=6, turn=0.0, color="bulk"):
    """Upright crystal with a pointed tip."""
    p.lathe([(0, y), (r, y), (r, y + h * 0.8), (r * 0.2, y + h), (0, y + h)], color, pos=(0, 0, 0), n=n, m=Matrix.Translation((x, 0, z)) @
            Matrix.Rotation(math.radians(turn), 4, 'Y'))


def neck(p, y=SHOULDER, color="steel"):
    r = Lo.NECK_R
    p.lathe([(0, y - 0.06), (r, y - 0.06), (r, H - 0.18), (0.46, H - 0.15), (0.46, H - 0.03), (0.42, H), (0, H)], color, n=20, wear=0.7)


def around(p, r, y, count, size=0.045, h=0.035, start=0.0, color="steel", n=5):
    p.rivets([(polar(r, start + 360 * k / count, y), polar(1, start + 360 * k / count)) for k in range(count)], size, h, color, n)


def hoop(p, r, y, h, color="red", n=28, t=0.035, d=0, wear=0.55):
    p.lathe([(r - 0.05, y - h / 2), (r + t, y - h / 2), (r + t, y + h / 2), (r - 0.05, y + h / 2)], color, n=n, closed=True, d=d, wear=wear)


def wheel(p, centre, normal, r, color="red", spokes=2, n=10, rim=0.11, d=0):
    """Spoked hand wheel around `normal`."""
    m = K.axis_matrix(centre, normal)
    nrm = Vector(normal).normalized()
    p.sweep([m @ V(r * c, 0, r * s) for c, s in circle(1.0, K.seg(n))], circle(r * rim, 4), color, closed=True, caps=False, up=normal, d=d, wear=0.6)
    for k in range(spokes):
        a = math.pi * k / spokes
        v = m.to_3x3() @ V(r * math.cos(a), 0, r * math.sin(a))
        lift = nrm * (0.004 * k)
        p.beam(Vector(centre) - v + lift, Vector(centre) + v + lift, r * 0.14, r * 0.12, color, up=normal, bev=0, d=d, wear=0.5)
    p.rod(Vector(centre) - nrm * r * 0.3, Vector(centre) + nrm * r * 0.2, r * 0.2, "steel", n=8, d=d)


def square(half, c=0.0):
    return chamfer_rect(2 * half, 2 * half, max(c, 0.001)) if c else [(half, -half), (half, half), (-half, half), (-half, -half)]


def side(k):
    """Frame of face k of a square body: local x to the right, y up, z out of the face (k = 0 looks along +z)."""
    return Matrix.Rotation(math.radians(90 * k), 4, 'Y')


def thread(p, x, z, r, y0, y1, pitch=0.17, n=8):
    """Screw spindle: ridged rod."""
    prof, y = [(0, y0), (r * 0.8, y0)], y0
    steps = max(2, int((y1 - y0) / pitch)) if K.CUR_LOD == 0 else 1
    for k in range(steps):
        a = y0 + (y1 - y0) * k / steps
        b = y0 + (y1 - y0) * (k + 1) / steps
        prof += [(r, (a + b) / 2), (r * 0.8, b)]
    p.lathe(prof + [(0, y1)], "steel", pos=(x, 0, z), n=n, wear=0.7)


# ------------------------------------------------------------------ the twelve
def press_tub(t):
    """Soil: open tub with slotted walls, platen on a central spindle, two side screws."""
    p = t.body
    p.prism(chamfer_rect(1.34, 1.34, 0.36), 0.0, 0.24, "graphite", m=SWAP, bev=0.02, wear=0.6)
    p.prism(chamfer_rect(1.24, 1.24, 0.33), 0.22, 0.36, "gun", m=SWAP, wear=0.6)
    for k in range(4):
        S = side(k)
        p.frame_prism([(-0.36, 0.3), (0.36, 0.3), (0.36, 1.62), (-0.36, 1.62)], [(-0.24, 0.48), (0.24, 0.48), (0.24, 1.46), (-0.24, 1.46)], 0.56, 0.627, "primer",
                      m=S, bev=0.01, wear=0.5)
        for x in (-0.08, 0.08):
            p.box((x, 0.97, 0.59), (0.05, 1.0, 0.04), "gun", m=S, bev=0, d=1, wear=0.7)
        p.box((0, 0.97, 0.63), (0.56, 0.07, 0.03), "gun", m=S, bev=0, d=1, wear=0.7)
        p.rivets([(S @ V(x, y, 0.62), S.to_3x3() @ V(0, 0, 1)) for x in (-0.3, 0.3) for y in (0.4, 0.97, 1.54)], 0.036, 0.03, "steel", 5)
        C = Matrix.Rotation(math.radians(45 + 90 * k), 4, 'Y')
        p.box((0, 0.96, 0.67), (0.42, 1.32, 0.06), "primer", m=C, bev=0.01, wear=0.5)
        p.box((0, 0.96, 0.705), (0.16, 1.3, 0.04), "red_dark", m=C, bev=0, d=1, wear=0.6)
        p.box((0, 0.0925, 0.7), (0.4, 0.175, 0.12), "red", m=C, bev=0.02, wear=0.6)
    p.frame_prism(chamfer_rect(1.4, 1.4, 0.4), chamfer_rect(1.1, 1.1, 0.31), 1.58, 1.72, "red", m=SWAP, bev=0.015, wear=0.6)
    # press: two screws, cross head, platen
    for e in (-1, 1):
        thread(p, e * 0.71, 0, 0.075, 0.24, 2.44)
        for y, c in ((1.8, "graphite"), (2.12, "graphite"), (2.46, "red")):
            p.cyl((e * 0.71, y, 0), 0.125, 0.09, c, n=6, d=0 if c == "red" else 1, wear=0.6)
        p.box((e * 0.71, 0.32, 0), (0.24, 0.2, 0.3), "graphite", bev=0.02, wear=0.6)
    p.prism([(-0.82, 2.18), (0.82, 2.18), (0.82, 2.36), (0.5, 2.46), (-0.5, 2.46), (-0.82, 2.36)], -0.15, 0.15, "red", bev=0.02, wear=0.6)
    for e in (-1, 1):
        p.rivets([(V(x, 2.28, e * 0.15), V(0, 0, e)) for x in (-0.5, -0.3, 0.3, 0.5)], 0.045, 0.04, "steel", 6)
        for k in range(5):
            p.box((-0.16 + 0.08 * k, 2.28, e * 0.152), (0.08, 0.12, 0.012), "hazard" if k % 2 == 0 else "graphite_dark", bev=0, d=1)
    thread(p, 0, 0, 0.12, 1.86, 2.2, 0.11, 10)
    p.prism(chamfer_rect(1.06, 1.06, 0.3), 1.78, 1.88, "gun_light", m=SWAP, bev=0.015, wear=0.7)
    for k in range(2):
        p.box((0, 1.91 + 0.006 * k, 0), (0.96, 0.07, 0.1), "gun", rot=(0, 45 + 90 * k, 0), bev=0, d=1, wear=0.7)
    neck(p)
    f = t.fill(0.364, 1.2)
    q = chamfer_rect(1.09, 1.09, 0.3)
    f.add(K.geo_sweep([(0, 0.364, 0), (0, 1.464, 0), (0, 1.564, 0)], q, up=(0, 0, 1), scales=[(1, 1), (1, 1), (0.55, 0.55)]), None, "bulk")
    t.lamp(0.54, 2.5)


def barrel(t):
    """Stone: bellied stave barrel with riveted hoops; every third stave is a window."""
    p = t.body
    ys = (0.2, 0.7, 1.25, 1.8, 2.24)
    rs = (0.67, 0.75, 0.775, 0.75, 0.67)
    p.lathe([(0, 0), (0.7, 0), (0.74, 0.05), (0.74, 0.18), (0.66, 0.26), (0, 0.26)], "graphite", n=28, bev=0.01, wear=0.6)
    for k in range(12):
        if k % 3 == 0:
            continue
        a = 30 * k
        r0 = 0.012 * (k % 2)
        prof = [(r - r0, y) for r, y in zip(rs, ys)] + [(r - 0.07, y) for r, y in reversed(list(zip(rs, ys)))]
        p.add(K.geo_lathe(prof, (3, 2, 1)[K.CUR_LOD], True, a - 14.2, a + 14.2), None, "primer" if k % 2 else "gun", 0, 0, 0.35)
    for y, r, h in ((0.36, 0.7, 0.16), (0.92, 0.768, 0.12), (1.58, 0.768, 0.12), (2.13, 0.695, 0.16)):
        hoop(p, r, y, h, "red", n=24)
        around(p, r + 0.035, y, 12, 0.04, 0.03, 15)
    for k in range(4):
        F = rframe(90 * k + 45, 0, 0)
        p.box((0.8, 1.25, 0), (0.05, 1.9, 0.12), "graphite", m=F, bev=0, wear=0.6)
        p.box((0.79, 0.12, 0), (0.1, 0.24, 0.26), "red_dark", m=F, bev=0.015, wear=0.6)
    # window bars between the hoops, tap in front, lid with a bolted flange
    for k in range(4):
        a = 90 * k
        for e in (-1, 1):
            p.box(tuple(polar(0.735, a + e * 5.2, 1.25)), (0.03, 0.6, 0.03), "steel_dark", rot=(0, a, 0), bev=0, d=1, wear=0.8)
    p.lathe([(0, 2.2), (0.7, 2.2), (0.72, 2.24), (0.72, 2.3), (0.62, 2.36), (0.42, SHOULDER), (0, SHOULDER)], "gun", n=24, bev=0.01, wear=0.5)
    p.rivets([(polar(0.6, 30 * k, 2.37), polar(0.35, 30 * k, 1)) for k in range(12)], 0.045, 0.04, "steel", 5)
    p.rod(V(0, 0.36, 0.7), V(0, 0.36, 0.8), 0.09, "graphite", n=12, wear=0.5)
    p.rod(V(0, 0.36, 0.8), V(0, 0.36, 0.83), 0.055, "brass", n=10)
    neck(p)
    g = t.glass(0.26)
    g.lathe([(r - 0.078, y) for r, y in zip(rs, (0.27, 0.7, 1.25, 1.8, 2.19))], "glass", n=24, caps=False)
    heap(t.fill(0.264, 1.9), 0.58, 0.264, 1.9)
    t.lamp(0.56, 2.43)


def magnetic_bin(t):
    """Iron: open basket of bars inside three copper coils, pole shoes that hold the ore."""
    p = t.body
    p.lathe([(0, 0), (0.74, 0), (0.78, 0.05), (0.78, 0.24), (0.68, 0.32), (0, 0.32)], "graphite", n=28, bev=0.01, wear=0.6)
    p.lathe([(0, 2.1), (0.72, 2.1), (0.78, 2.15), (0.78, 2.26), (0.66, 2.34), (0.42, SHOULDER), (0, SHOULDER)], "gun", n=28, bev=0.01, wear=0.5)
    for k in range(12):
        p.box(tuple(polar(0.64, 30 * k + 15, 1.21)), (0.05, 1.82, 0.05), "steel_dark", rot=(0, 30 * k + 60, 0), bev=0, wear=0.7)
    for i, y in enumerate((0.62, 1.21, 1.8)):
        prof = [(0.665, y - 0.13)]
        turns = 3 if K.CUR_LOD == 0 else 1
        for k in range(turns):
            a = y - 0.13 + 0.26 * k / turns
            prof += [(0.72, a + 0.006), (0.758, a + 0.13 / turns)] + ([(0.72, a + 0.254)] if k == turns - 1 and turns == 1 else [])
        prof += [(0.72, y + 0.124), (0.665, y + 0.13)]
        p.lathe(prof, "copper", n=20, closed=True, wear=0.25)
        for e in (-1, 1):
            p.lathe([(0.66, y + e * 0.155 - 0.02), (0.785, y + e * 0.155 - 0.02), (0.785, y + e * 0.155 + 0.02), (0.66, y + e * 0.155 + 0.02)], "graphite", n=20, closed=True, wear=0.5, d=1)
    # horseshoe pole shoes with bare tips, field cables
    for k in range(4):
        F = rframe(45 + 90 * k, 0, 0)
        p.box((0.79, 1.21, 0), (0.1, 1.56, 0.17), "red", m=F, bev=0.015, wear=0.55)
        for y in (0.42, 2.0):
            p.box((0.753, y, 0), (0.166, 0.14, 0.18), "steel", m=F, bev=0, wear=0.8)
        p.rivets([(F @ V(0.84, y, 0), F.to_3x3() @ V(1, 0, 0)) for y in (0.75, 1.21, 1.67)], 0.04, 0.012, "steel", 6)
        G = rframe(90 * k + 12, 0, 0)
        p.sweep([G @ V(0.76, 0.24, 0), G @ V(0.81, 0.4, 0.02), G @ V(0.74, 0.56, 0.03)], circle(0.028, 4), "rubber", d=1)
    # switch box in front
    p.box((0, 0.17, 0.77), (0.34, 0.22, 0.12), "blue_dark", bev=0.015, wear=0.4)
    p.box((-0.07, 0.19, 0.833), (0.1, 0.08, 0.012), "warn", bev=0, d=1)
    neck(p)
    f = t.fill(0.324, 1.76)
    heap(f, 0.585, 0.324, 1.76)
    t.lamp(0.56, 2.43)


def ore_hopper(t):
    """Copper: square ore bunker on legs with slotted walls, funnel and chute with a slide gate."""
    p = t.body
    w = 0.52
    p.frame_prism(square(0.58, 0.08), square(0.44, 0.03), 0.0, 0.14, "graphite", m=SWAP, bev=0.015, wear=0.6)
    for k in range(4):
        C = Matrix.Rotation(math.radians(45 + 90 * k), 4, 'Y')
        S = side(k)
        p.box((0, 1.12, w * 1.414 + 0.02), (0.15, 2.06, 0.09), "red", m=C, bev=0.012, wear=0.55)
        p.box((0, 0.076, w * 1.414 + 0.02), (0.28, 0.144, 0.16), "red_dark", m=C, bev=0.015, wear=0.6)
        # wall with a high window behind slats
        v = w - 0.05 * (k % 2)              # every other wall ends at the inner face of its neighbours
        p.frame_prism([(-v, 0.84), (v, 0.84), (v, 2.12), (-v, 2.12)], [(-0.36, 1.0), (0.36, 1.0), (0.36, 1.96), (-0.36, 1.96)], w - 0.05, w, "copper", m=S, bev=0, wear=0.4)
        for y in (1.24, 1.48, 1.72):
            p.box((0, y, w - 0.015), (0.76, 0.055, 0.05), "gun", m=S, rot=(24, 0, 0), bev=0, d=1, wear=0.6)
        for x in (-0.44, 0.44):
            p.rivets([(S @ V(x, y, w), S.to_3x3() @ V(0, 0, 1)) for y in (0.94, 1.2, 1.48, 1.76, 2.02)], 0.036, 0.032, "steel", 5)
        p.box((0, 2.095, w + 0.02), (1.0, 0.1, 0.06), "red", m=S, bev=0, wear=0.55)
        p.box((0, 0.88, w + 0.02), (1.0, 0.1, 0.06), "red", m=S, bev=0, wear=0.55)
        if k:
            p.beam(S @ V(-0.5, 0.18, w - 0.02), S @ V(0.5, 0.8, w - 0.02), 0.05, 0.05, "gun", bev=0, d=1, wear=0.6)
            p.beam(S @ V(0.5, 0.18, w - 0.03), S @ V(-0.5, 0.8, w - 0.03), 0.05, 0.05, "gun", bev=0, d=1, wear=0.6)
    # funnel, ribs, chute towards the front with gate and lever
    p.add(K.geo_sweep([(0, 0.34, 0), (0, 0.86, 0)], square(w - 0.03), up=(0, 0, 1), scales=[(0.4, 0.4), (1, 1)]), None, "gun", 0, 0, 0.45)
    p.beam(V(0, 0.42, 0.05), V(0, 0.2, 0.62), 0.38, 0.24, "gun_light", bev=0.012, wear=0.6)
    p.frame_prism([(-0.25, -0.18), (0.25, -0.18), (0.25, 0.2), (-0.25, 0.2)], [(-0.16, -0.1), (0.16, -0.1), (0.16, 0.1), (-0.16, 0.1)], -0.03, 0.03, "red",
                  m=trs((0, 0.23, 0.6), (21, 0, 0)), wear=0.6)
    p.box((0, 0.36, 0.585), (0.28, 0.3, 0.03), "steel", rot=(21, 0, 0), bev=0, d=0, wear=0.8)
    wheel(p, V(0.0, 0.58, 0.59), V(0, 0.35, 1), 0.12, "hazard", d=1)
    # vibrator on the side of the funnel, hip roof
    p.rod(V(-0.42, 0.6, -0.12), V(-0.42, 0.6, 0.16), 0.1, "blue", n=12, d=1)
    p.add(K.geo_sweep([(0, 2.12, 0), (0, 2.2, 0), (0, SHOULDER, 0)], square(w + 0.03), up=(0, 0, 1), scales=[(1, 1), (1, 1), (0.66, 0.66)]), None, "gun", 0, 0, 0.5)
    for k in range(4):
        S = side(k)
        p.rivets([(S @ V(x, 2.16, w + 0.03), S.to_3x3() @ V(0, 0, 1)) for x in (-0.36, -0.12, 0.12, 0.36)], 0.036, 0.03, "steel", 5)
    neck(p)
    f = t.fill(0.9, 1.18)
    f.add(K.geo_sweep([(0, 0.9, 0), (0, 1.98, 0), (0, 2.08, 0)], square(w - 0.06), up=(0, 0, 1), scales=[(1, 1), (1, 1), (0.55, 0.55)]), None, "bulk")
    t.lamp(0.55, 2.48)


def prism_box(t):
    """Quartz: hexagonal glass case with padded steel edges, latches, and a cluster of crystals inside."""
    p = t.body
    R = 0.76
    h0 = hexagon(R)
    p.prism(hexagon(0.8), 0.0, 0.1, "graphite", m=SWAP, wear=0.6)
    p.add(K.geo_sweep([(0, 0.08, 0), (0, 0.3, 0)], hexagon(1.0), up=(0, 0, 1), scales=[(0.7, 0.7), (R, R)]), None, "blue_dark", 0, 0, 0.45)
    p.prism(h0, 0.29, 0.44, "gun", m=SWAP, bev=0.012, wear=0.5)
    p.frame_prism(h0, hexagon(0.62), 2.0, 2.14, "gun", m=SWAP, bev=0.012, wear=0.5)
    p.frame_prism(hexagon(0.75), hexagon(0.66), 1.18, 1.25, "gun_light", m=SWAP, wear=0.5, d=1)
    p.add(K.geo_sweep([(0, 2.13, 0), (0, 2.2, 0), (0, SHOULDER, 0)], hexagon(1.0), up=(0, 0, 1), scales=[(R - 0.012, R - 0.012), (R - 0.012, R - 0.012), (0.44, 0.44)]), None, "blue", 0, 0, 0.4)
    ap = 0.866                                     # apothem of the unit hexagon
    for k in range(6):
        a = 60 * k + 30                             # corners at polar 90 + 60 k
        c = polar(R - 0.035, a, 0)
        p.beam(c + UP * 0.42, c + UP * 2.02, 0.09, 0.09, "gun_light", up=polar(1, a), wear=0.6)
        for y in (0.36, 2.07):
            p.box(tuple(polar(R - 0.005, a, y)), (0.17, 0.19, 0.1), "rubber", rot=(0, a, 0), bev=0.012)
        # faces: rivets, latches on every other one, edge light
        b = 60 * k
        p.rivets([(polar(R * ap, b, y) + polar(1, b + 90) * x, polar(1, b)) for x in (-0.24, 0.24) for y in (0.365, 2.07)], 0.036, 0.03, "steel", 6)
        if k % 2 == 0:
            p.box(tuple(polar(R * ap + 0.03, b, 2.12)), (0.17, 0.26, 0.07), "red", rot=(0, b, 0), bev=0.012, wear=0.6)
            p.box(tuple(polar(R * ap + 0.075, b, 2.08)), (0.07, 0.14, 0.03), "steel", rot=(0, b, 0), bev=0, d=1, wear=0.8)
        else:
            p.box(tuple(polar(R * ap + 0.008, b, 0.365)), (0.22, 0.05, 0.02), "cyan_soft", rot=(0, b, 0), bev=0, d=1)
        p.beam(polar(R * 0.99, a, 2.205), polar(0.45, a, SHOULDER + 0.005), 0.05, 0.05, "gun_light", bev=0, d=1, wear=0.6)
    neck(p)
    g = t.glass(0.44)
    g.add(K.geo_sweep([(0, 0.45, 0), (0, 1.99, 0)], hexagon(0.69), caps=False, up=(0, 0, 1)), None, "glass")
    f = t.fill(0.444, 1.5)
    shard(f, 0, 0, 0.444, 1.5, 0.235, turn=10)
    for k, hh in enumerate((1.2, 0.95, 1.32, 1.05, 1.4, 0.88)):
        c = polar(0.355, 60 * k + 8, 0)
        shard(f, c.x, c.z, 0.444, hh, 0.17 + 0.02 * (k % 2), turn=23 * k)
    t.lamp(0.55, 2.47)


def glass_sphere(t):
    """Water: glass sphere in a brass gimbal on a fork, bowl with pump and drain below."""
    p = t.body
    cy, R = 1.42, 0.7
    p.lathe([(0, 0), (0.72, 0), (0.76, 0.05), (0.76, 0.16), (0.5, 0.26), (0.26, 0.32), (0, 0.32)], "graphite", n=28, bev=0.01, wear=0.55)
    around(p, 0.76, 0.1, 8, 0.045, 0.03)
    p.lathe([(0.16, 0.3), (0.2, 0.3), (0.2, 0.62), (0.34, 0.74), (0.5, 0.88), (0.6, 1.0), (0.56, 1.0), (0.16, 0.7)], "blue", n=24, closed=True, wear=0.35)
    p.lathe([(0.56, 1.0), (0.64, 1.0), (0.64, 1.07), (0.56, 1.07)], "brass", n=24, closed=True)
    # gimbal: horizontal ring in the fork, upright ring around the poles
    ring = lambda r, f, c, q: p.sweep([f(r * x, r * z) for x, z in circle(1.0, K.seg(24))], circle(q, 5), c, closed=True, caps=False, up=(0.01, 1, 0.02), wear=0.35)   # noqa: E731
    ring(0.755, lambda x, z: V(x, cy, z), "brass", 0.036)
    p.sweep([V(0, cy + 0.735 * s, 0.735 * c) for c, s in circle(1.0, K.seg(24))], circle(0.03, 5), "steel", closed=True, caps=False, up=(1, 0, 0), wear=0.5)
    for e in (-1, 1):
        for y0, pts in ((0, [V(e * 0.4, 0.2, 0), V(e * 0.66, 0.46, 0), V(e * 0.795, 0.86, 0), V(e * 0.795, cy, 0)]),
                        (1, [V(e * 0.795, cy, 0), V(e * 0.795, 1.95, 0), V(e * 0.62, 2.24, 0), V(e * 0.3, 2.39, 0)])):
            p.sweep(K.bezier(*pts, (6, 4, 3)[K.CUR_LOD]), chamfer_rect(0.07, 0.16, 0.02), "red", up=(0, 0, 1), wear=0.55)
        p.rod(V(e * 0.7, cy, 0), V(e * 0.842, cy, 0), 0.085, "steel", n=12, wear=0.7)
        p.rod(V(e * 0.706, cy, 0), V(e * 0.75, cy, 0), 0.13, "brass", n=12, d=1)
        # drain with valve wheel, front and back
        p.sweep([V(0, 0.5, e * 0.18), V(0, 0.5, e * 0.46), V(0, 0.42, e * 0.56), V(0, 0.2, e * 0.57)], circle(0.05, 8), "steel", up=(1, 0, 0), d=0, wear=0.4)
        p.rod(V(0, 0.5, e * 0.34), V(0, 0.5, e * 0.4), 0.085, "red", n=10, d=1)
        wheel(p, V(0, 0.62, e * 0.4), V(0, 1, 0), 0.1, "red", d=1)
    # crown cap with vent
    p.lathe([(0, 2.02), (0.32, 2.02), (0.36, 2.06), (0.36, 2.14), (0.26, 2.22), (0.26, 2.34), (0.44, 2.38), (0.44, SHOULDER), (0, SHOULDER)], "gun", n=24, wear=0.5)
    around(p, 0.36, 2.1, 6, 0.04, 0.03)
    p.rod(V(0, 2.28, 0.2), V(0, 2.28, 0.38), 0.05, "brass", n=8, d=1)
    p.box((0, 2.28, 0.4), (0.2, 0.13, 0.04), "water", bev=0.01, d=1)
    neck(p)
    g = t.glass(cy - 0.4)
    arc = [(R * math.cos(math.radians(q)), cy + R * math.sin(math.radians(q))) for q in range(-34, 64, 16)]
    g.lathe(arc, "glass", n=28, caps=False)
    f = t.fill(1.0, 0.88)
    f.lathe([(0, 1.0), (0.535, 1.0), (0.535, 1.85), (0.5, 1.88), (0, 1.88)], "bulk", n=28)
    t.lamp(0.68, 0.225, 0.07, 0.05)


def organic_tank(t):
    """Biomass: fermenter with green ribs, corrugated hoses, breather caps and an air bottle."""
    p = t.body
    p.lathe([(0, 0), (0.7, 0), (0.74, 0.05), (0.74, 0.2), (0.66, 0.36), (0.6, 0.4), (0, 0.4)], "graphite", n=28, wear=0.55)
    p.lathe([(0.55, 0.36), (0.64, 0.36), (0.66, 0.4), (0.66, 0.5), (0.64, 0.54), (0.55, 0.54)], "green", n=26, closed=True, wear=0.4)
    p.lathe([(0.55, 1.88), (0.64, 1.88), (0.66, 1.92), (0.66, 2.02), (0.6, 2.18), (0.48, 2.32), (0.42, SHOULDER), (0, SHOULDER), (0, 1.94), (0.55, 1.94)], "green", n=26, closed=True, wear=0.4)
    hoop(p, 0.6, 1.2, 0.09, "green", t=0.045)
    around(p, 0.66, 0.45, 10, 0.036, 0.03, 8)
    around(p, 0.66, 1.97, 10, 0.036, 0.03, 8)
    for k in range(6):
        F = rframe(60 * k + 30, 0, 0)
        p.sweep([F @ V(0.6, 0.46, 0), F @ V(0.66, 0.8, 0), F @ V(0.67, 1.2, 0), F @ V(0.66, 1.6, 0), F @ V(0.6, 1.96, 0)], chamfer_rect(0.07, 0.05, 0.012), "green", d=0, up=polar(1, 60 * k + 30),
                wear=0.4)
    # corrugated hoses from the pump sump around the tank into the dome
    for s, col in ((0, "rubber"), (1, "copper"), (2, "rubber")):
        n = (14, 7, 5)[K.CUR_LOD]
        pts = [polar(0.735 - 0.07 * (abs(i / n - 0.5) * 2) ** 6, 120 * s + 18 + 95 * i / n, 0.32 + 1.72 * i / n) for i in range(n + 1)]
        scales = [(1.0, 1.0) if i % 2 else (0.78, 0.78) for i in range(n + 1)] if K.CUR_LOD == 0 else None
        p.sweep(pts, circle(0.062, 6), col, scales=scales, wear=0.3)
        for q in (pts[0], pts[-1]):
            a = math.degrees(math.atan2(q.x, q.z))
            p.cyl(tuple(q), 0.085, 0.12, "brass", n=10, rot=(90, a, 0), d=1)
    # breathers on the dome, air bottle, aeration ring
    for k in range(3):
        c = polar(0.5, 120 * k + 75, 0)
        p.cyl((c.x, 2.28, c.z), 0.045, 0.2, "steel", n=8, d=1)
        p.lathe([(0, 2.36), (0.12, 2.36), (0.12, 2.4), (0.05, 2.46), (0, 2.46)], "red", pos=(c.x, 0, c.z), n=12, d=0, wear=0.5)
    for e in (-1, 1):
        c = polar(0.7, 180 + e * 13, 0)
        p.lathe([(0, 0.2), (0.1, 0.24), (0.105, 0.3), (0.105, 0.86), (0.07, 0.96), (0.03, 0.98), (0.03, 1.04), (0, 1.04)], "blue_pale" if e < 0 else "gun_light", pos=(c.x, 0, c.z), n=12, wear=0.3)
    # gauge glass in front
    p.box((0, 0.27, 0.72), (0.3, 0.2, 0.1), "gun", bev=0.015, wear=0.5)
    p.box((0, 0.29, 0.775), (0.18, 0.08, 0.012), "warn", bev=0, d=1)
    neck(p)
    g = t.glass(0.4)
    g.lathe([(0.585, 0.5), (0.585, 1.92)], "glass", n=28, caps=False)
    f = t.fill(0.404, 1.52)
    f.lathe([(0, 0.404), (0.545, 0.404), (0.545, 1.84), (0.44, 1.9), (0.2, 1.924), (0, 1.924)], "bulk", n=20)
    t.lamp(0.57, 2.4, 0.09)


def glow_prism(t):
    """Crystal: faceted glass lantern between claw feet, light strips on its edges, resonator coils above and below."""
    p = t.body
    prof = ((0.5, 0.42), (0.74, 1.1), (0.7, 1.5), (0.42, 2.16))
    p.add(K.geo_sweep([(0, 0, 0), (0, 0.14, 0), (0, 0.32, 0)], hexagon(1.0), up=(0, 0, 1), scales=[(0.78, 0.78), (0.78, 0.78), (0.56, 0.56)]), None, "graphite", 0, 0, 0.55)
    p.lathe([(0, 0.3), (0.52, 0.3), (0.52, 0.42), (0, 0.42)], "gun", n=24, wear=0.5)
    for y in (0.33, 0.39, 2.2, 2.27, 2.34):
        p.lathe([(0.4, y - 0.022), (0.535, y - 0.022), (0.55, y), (0.535, y + 0.022), (0.4, y + 0.022)], "brass", n=24, closed=True, d=1, wear=0.3)
    p.lathe([(0, 2.14), (0.46, 2.14), (0.46, 2.38), (0.42, SHOULDER), (0, SHOULDER)], "gun", n=24, wear=0.5)
    for k in range(6):
        a = 60 * k + 30
        pts = [polar(r, a, y) for r, y in prof]
        for q0, q1 in zip(pts, pts[1:]):
            p.beam(q0, q1, 0.085, 0.07, "gun_light", up=polar(1, a), bev=0, wear=0.5)
            if k % 2 == 0:
                o = polar(0.04, a)
                p.beam(q0.lerp(q1, 0.08) + o, q0.lerp(q1, 0.92) + o, 0.03, 0.02, "cyan_soft", up=polar(1, a), bev=0, d=1)
        for q in pts[1:3]:
            p.box(tuple(q + polar(0.01, a)), (0.13, 0.13, 0.11), "steel", rot=(0, a, 0), bev=0.015, d=1, wear=0.7)
        if k % 2:
            # claw feet that grip the lantern
            F = rframe(a, 0, 0)
            p.prism([(0.45, 0.02), (0.82, 0.02), (0.83, 0.26), (0.8, 0.72), (0.72, 1.0), (0.69, 0.98), (0.7, 0.72), (0.62, 0.42), (0.45, 0.3)], -0.075, 0.075, "red", m=F, bev=0.012, wear=0.55)
            p.rivets([(F @ V(0.6, 0.18, e * 0.075), F.to_3x3() @ V(0, 0, e)) for e in (-1, 1)], 0.05, 0.035, "steel", 6)
            p.prism([(0.42, 2.38), (0.42, 2.22), (0.6, 2.16), (0.68, 1.72), (0.72, 1.74), (0.66, 2.24), (0.5, 2.42)], -0.06, 0.06, "red", m=F, wear=0.55)
    neck(p)
    g = t.glass(0.42)
    g.add(K.geo_sweep([(0, y, 0) for _, y in prof], hexagon(1.0), caps=False, up=(0, 0, 1), scales=[(r - 0.03, r - 0.03) for r, _ in prof]), None, "glass")
    f = t.fill(0.424, 1.66)
    shard(f, 0, 0, 0.424, 1.66, 0.2, turn=15)
    for k, hh in enumerate((1.3, 0.9, 1.45, 1.05, 1.2)):
        c = polar(0.265, 72 * k + 20, 0)
        shard(f, c.x, c.z, 0.424, hh, 0.115, turn=31 * k)
    t.lamp(0.54, 2.43, 0.1, 0.05)


def gold_vault(t):
    """Gold: armoured safe with brass trim, a round door with spoked wheel in front and slit windows."""
    p = t.body
    w = 0.57
    p.prism(square(0.6, 0.06), 0.0, 0.16, "graphite", m=SWAP, bev=0.02, wear=0.55)
    p.prism(square(w, 0.06), 0.15, 0.42, "gun", m=SWAP, bev=0.015, wear=0.5)
    p.prism(square(w, 0.06), 1.98, 2.22, "gun", m=SWAP, bev=0.015, wear=0.5)
    p.add(K.geo_sweep([(0, 2.21, 0), (0, 2.27, 0), (0, SHOULDER, 0)], square(0.54), up=(0, 0, 1), scales=[(1, 1), (1, 1), (0.72, 0.72)]), None, "graphite", 0, 0, 0.5)
    for y in (0.4, 1.93):
        p.frame_prism(square(w + 0.025, 0.07), square(w - 0.08, 0.02), y, y + 0.075, "brass", m=SWAP, bev=0.01, wear=0.3)
    for k in range(4):
        S = side(k)
        C = Matrix.Rotation(math.radians(45 + 90 * k), 4, 'Y')
        p.box((0, 1.2, 0.71), (0.2, 1.58, 0.14), "gun", m=C, bev=0.02, wear=0.5)
        p.box((0, 1.2, 0.795), (0.1, 1.5, 0.03), "brass", m=C, bev=0, d=1, wear=0.3)
        for y in (0.3, 2.1):
            p.box((0, y, 0.74), (0.22, 0.2, 0.14), "red_dark", m=C, bev=0.015, wear=0.5)
        # armour panel between two slits, frame bolts
        p.box((0, 1.2, 0.5), (0.48 if k else 0.62, 1.58, 0.1), "blue_dark" if k else "gun", m=S, bev=0.015, wear=0.45)
        nrm = S.to_3x3() @ V(0, 0, 1)
        p.rivets([(S @ V(x, y, w), nrm) for x in (-0.36, 0, 0.36) for y in (0.29, 2.1)], 0.045, 0.035, "brass", 5)
        if k:
            p.box((0, 1.2, 0.56), (0.36, 1.1, 0.03), "graphite", m=S, bev=0.01, d=1, wear=0.5)
            p.rivets([(S @ V(x, y, 0.55), nrm) for x in (-0.2, 0.2) for y in (0.56, 1.2, 1.84)], 0.036, 0.03, "steel", 5)
            p.box((0, 1.2, 0.58), (0.14, 0.32, 0.03), "brass", m=S, bev=0, d=1, wear=0.3)
    # door: seat ring, disc, six locking bolts, wheel, dial, hinge
    M = trs((0, 1.2, 0.54), (90, 0, 0))
    p.lathe([(0.34, 0), (0.43, 0), (0.43, 0.06), (0.4, 0.09), (0.34, 0.09)], "brass", m=M, n=24, closed=True, wear=0.3)
    p.lathe([(0, 0.0), (0.345, 0.0), (0.345, 0.08), (0.28, 0.12), (0, 0.12)], "gun_light", m=M, n=24, wear=0.5)
    for k in range(6):
        q = polar(0.36, 60 * k + 30, 0)
        p.rod(M @ V(q.x, 0.1, q.z), M @ V(q.x * 0.62, 0.1, q.z * 0.62), 0.032, "steel", n=8, d=1, wear=0.7)
    wheel(p, V(0, 1.2, 0.755), V(0, 0, 1), 0.21, "red", 3, 16)
    p.rod(V(0, 1.2, 0.62), V(0, 1.2, 0.74), 0.06, "steel", n=10)
    p.rod(V(0.42, 0.94, 0.6), V(0.42, 1.46, 0.6), 0.04, "steel", n=8, d=1)
    p.box((0, 0.58, 0.56), (0.22, 0.15, 0.05), "graphite", bev=0.01, d=1)
    for k in range(3):
        p.box((-0.06 + 0.06 * k, 0.58, 0.588), (0.035, 0.08, 0.012), "warn", bev=0, d=1)
    neck(p, color="brass")
    f = t.fill(0.424, 1.54)
    f.prism(square(0.44), 0.424, 1.964, "bulk", m=SWAP)
    g = t.glass(0.42)
    for k in range(4):
        for e in (-1, 1):
            g.box((e * 0.355, 1.2, 0.475), (0.22, 1.54, 0.012), "glass", m=side(k), bev=0)
    t.lamp(0.5, 2.475, 0.17, 0.065)


def heavy_duty(t):
    """Titanium: octagonal armoured canister, thick belts and posts, rubber bumpers, barred port holes."""
    p = t.body
    oct_ = lambda r: [(x, z) for x, z in circle(r / math.cos(math.pi / 8), 8, 0.5)]         # noqa: E731  r = apothem
    p.prism(oct_(0.7), 0.0, 0.12, "rubber", m=SWAP, bev=0.02)
    p.prism(oct_(0.72), 0.1, 0.46, "gun_light", m=SWAP, bev=0.03, wear=0.45)
    p.prism(oct_(0.72), 1.9, 2.2, "gun_light", m=SWAP, bev=0.03, wear=0.45)
    p.add(K.geo_sweep([(0, 2.19, 0), (0, 2.26, 0), (0, SHOULDER, 0)], oct_(1.0), up=(0, 0, 1), scales=[(0.68, 0.68), (0.68, 0.68), (0.42, 0.42)]), None, "blue", 0, 0, 0.4)
    p.frame_prism(oct_(0.7), oct_(0.58), 1.08, 1.28, "gun_light", m=SWAP, bev=0.02, wear=0.45)
    for y in (0.28, 2.05):
        p.frame_prism(oct_(0.755), oct_(0.7), y - 0.05, y + 0.05, "rubber", m=SWAP)
    for k in range(8):
        a = 45 * k
        F = rframe(a, 0, 0)
        G = rframe(a + 22.5, 0, 0)
        # corner post with hex bolts, port holes in every face
        p.prism([(0.6, -0.1), (0.72, -0.13), (0.78, -0.05), (0.78, 0.05), (0.72, 0.13), (0.6, 0.1)], 0.44, 1.92, "blue" if k % 2 else "blue_dark", m=G @ SWAP, wear=0.45)
        p.rivets([(G @ V(0.78, y, 0), polar(1, a + 22.5)) for y in (0.56, 0.96, 1.4, 1.8)], 0.045, 0.035, "steel", 6)
        for y in (0.6, 0.77, 0.94, 1.42, 1.59, 1.76):
            p.box((0.64, y, 0), (0.05, 0.045, 0.34), "steel_dark", m=F, bev=0, d=1, wear=0.7)
        p.box((0.725, 1.18, 0), (0.05, 0.14, 0.3), "graphite" if k % 2 else "hazard", m=F, bev=0.01, d=1, wear=0.4)
        if k % 2 == 0:
            p.box((0.735, 2.05, 0), (0.2, 0.2, 0.16), "red", m=F, bev=0.02, wear=0.55)
            p.rod(F @ V(0.77, 2.05, -0.14), F @ V(0.77, 2.05, 0.14), 0.04, "steel", n=8, d=1, wear=0.7)
            p.box((0.74, 0.2, 0), (0.18, 0.28, 0.2), "red", m=F, bev=0.02, wear=0.55)
    # roll cage on the lid
    for k in range(4):
        a = 45 + 90 * k
        p.sweep([polar(0.68, a, 2.18), polar(0.66, a, 2.34), polar(0.5, a, 2.47), polar(0.33, a, 2.47)], circle(0.04, 7), "red", up=polar(1, a + 90), wear=0.55)
    neck(p)
    g = t.glass(0.46)
    g.add(K.geo_sweep([(0, 0.46, 0), (0, 1.9, 0)], oct_(0.6), caps=False, up=(0, 0, 1)), None, "glass")
    f = t.fill(0.464, 1.42)
    f.prism(oct_(0.54), 0.464, 1.884, "bulk", m=SWAP)
    t.lamp(0.57, 2.395, 0.09)


def stasis_ring(t):
    """Alien alloy: a gem column floats between two emitters inside tilted rings on three curved arms."""
    p = t.body
    p.lathe([(0, 0), (0.7, 0), (0.76, 0.08), (0.7, 0.2), (0.46, 0.3), (0.42, 0.44), (0, 0.44)], "violet", n=28, wear=0.35)
    p.lathe([(0, 2.06), (0.36, 2.06), (0.42, 2.14), (0.42, 2.26), (0.52, 2.34), (0.5, SHOULDER), (0, SHOULDER)], "violet", n=28, wear=0.35)
    for y, r in ((0.45, 0.36), (2.05, 0.32)):
        p.lathe([(0, y - 0.03), (r, y - 0.03), (r, y + 0.03), (0, y + 0.03)], "gun_light", n=20)
        p.lathe([(r - 0.12, y - 0.042), (r - 0.05, y - 0.042), (r - 0.05, y + 0.042), (r - 0.12, y + 0.042)], "cyan", n=20, closed=True, d=0)
    around(p, 0.742, 0.08, 9, 0.05, 0.043, 20, "steel", 6)
    for k in range(3):
        a = 120 * k + 60
        F = rframe(a, 0, 0)
        pts = K.bezier(F @ V(0.6, 0.16, 0), F @ V(0.86, 0.62, 0), F @ V(0.86, 1.88, 0), F @ V(0.44, 2.34, 0), (10, 6, 4)[K.CUR_LOD])
        n = len(pts) - 1
        p.sweep(pts, chamfer_rect(0.15, 0.09, 0.025), "violet", up=polar(1, a), wear=0.35, scales=[(1.35 - 0.7 * math.sin(math.pi * i / n), 1.2 - 0.3 * math.sin(math.pi * i / n)) for i in range(n + 1)])
        p.sweep([q + polar(0.045, a) for q in (pts[2:-2] if n > 6 else pts[1:-1])], [(-0.02, -0.012), (0.02, -0.012), (0.02, 0.012), (-0.02, 0.012)], "cyan_soft", up=polar(1, a), d=1)
        p.box((0.635, 0.14, 0), (0.27, 0.2, 0.26), "graphite", m=F, bev=0.02, wear=0.5)
    # stasis rings: one level with segments, two tilted
    c = V(0, 1.25, 0)
    for tilt, turn, r, col, q in ((0, 0, 0.7, "gun_light", 0.045), (24, 0, 0.62, "brass", 0.028), (-24, 60, 0.62, "brass", 0.028)):
        M = Matrix.Translation(c) @ Matrix.Rotation(math.radians(turn), 4, 'Y') @ Matrix.Rotation(math.radians(tilt), 4, 'X')
        p.sweep([M @ V(r * x, 0, r * z) for x, z in circle(1.0, K.seg(24))], square(1.4 * q) if not tilt else circle(q, 5), col, closed=True, caps=False,
                up=M.to_3x3() @ UP, wear=0.4)
        for k in range(6 if not tilt else 0):
            a = 60 * k
            p.box(tuple(M @ polar(r, a, 0)), (0.15, 0.2, 0.15), "violet", rot=(0, a, 0), bev=0.02, wear=0.4)
            p.box(tuple(M @ polar(r + 0.078, a, 0)), (0.08, 0.1, 0.012), "cyan", rot=(0, a, 0), bev=0, d=1)
    neck(p)
    g = t.glass(0.5)
    g.lathe([(0.42, 0.5), (0.46, 0.9), (0.47, 1.25), (0.46, 1.6), (0.4, 2.0)], "glass", n=24, caps=False)
    f = t.fill(0.56, 1.38)
    q = [(0, 0.56), (0.2, 0.56), (0.31, 0.72), (0.31, 1.7), (0.2, 1.9), (0.06, 1.94), (0, 1.94)]
    f.lathe(q, "bulk", n=8)
    t.lamp(0.6, 0.27, 0.12, 0.05)


def core_field(t):
    """Core material: containment cage of six thick ribs, three field coils, cooling fins and hazard bands."""
    p = t.body
    p.lathe([(0, 0), (0.74, 0), (0.78, 0.06), (0.78, 0.2), (0.6, 0.34), (0.6, 0.46), (0, 0.46)], "graphite", n=28, wear=0.55)
    p.lathe([(0, 1.98), (0.58, 1.98), (0.58, 2.1), (0.66, 2.18), (0.62, 2.3), (0.44, SHOULDER), (0, SHOULDER)], "graphite", n=28, wear=0.55)
    for k in range(12):
        p.add(K.geo_lathe([(0.77, 0.08), (0.795, 0.08), (0.795, 0.18), (0.77, 0.18)], 2, True, 30 * k, 30 * k + 15), None, "hazard", 0, 1, 0.3)
    for k in range(12):
        p.box(tuple(polar(0.6, 30 * k + 15, 0.4)), (0.02, 0.13, 0.14), "gun_light", rot=(0, 30 * k + 15, 0), bev=0, d=1, wear=0.5)
        p.box(tuple(polar(0.6, 30 * k + 15, 2.04)), (0.02, 0.11, 0.12), "gun_light", rot=(0, 30 * k + 15, 0), bev=0, d=1, wear=0.5)
    for k in range(6):
        a = 60 * k + 30
        F = rframe(a, 0, 0)
        p.prism([(0.56, 0.24), (0.76, 0.24), (0.83, 0.6), (0.84, 1.22), (0.83, 1.84), (0.72, 2.22), (0.56, 2.26), (0.56, 2.12), (0.68, 2.02), (0.73, 1.76), (0.74, 1.22), (0.73, 0.68),
                 (0.68, 0.46), (0.56, 0.4)], -0.07, 0.07, "red", m=F, bev=0, wear=0.55)
        p.rivets([(F @ V(0.775, y, e * 0.07), F.to_3x3() @ V(0, 0, e)) for e in (-1, 1) for y in (0.66, 1.78)], 0.04, 0.03, "steel", 5)
        p.box((0.745, 1.22, 0), (0.1, 0.34, 0.2), "gun", m=F, bev=0.015, d=1, wear=0.5)
    # field coils with glowing gaps
    for y in (0.72, 1.22, 1.72):
        p.lathe([(0.52, y - 0.06), (0.66, y - 0.06), (0.69, y - 0.03), (0.69, y + 0.03), (0.66, y + 0.06), (0.52, y + 0.06)], "brass", n=24, closed=True, wear=0.3)
        p.lathe([(0.68, y - 0.014), (0.702, y - 0.014), (0.702, y + 0.014), (0.68, y + 0.014)], "warn", n=24, closed=True, d=0)
    neck(p)
    g = t.glass(0.46)
    g.lathe([(0.49, 0.47), (0.49, 1.97)], "glass", n=24, caps=False)
    f = t.fill(0.464, 1.5)
    f.lathe([(0, 0.464), (0.42, 0.464), (0.42, 1.88), (0.3, 1.964), (0, 1.964)], "bulk", n=12)
    t.lamp(0.6, 2.36, 0.12, 0.05, color="cyan")


BUILDERS = {
    "PressTub": (press_tub, "press tub with spindles (soil)"),
    "Barrel": (barrel, "riveted stave barrel (stone)"),
    "MagneticBin": (magnetic_bin, "magnetic basket with coils (iron)"),
    "OreHopper": (ore_hopper, "ore bunker with chute (copper)"),
    "PrismBox": (prism_box, "faceted crystal case (quartz)"),
    "GlassSphere": (glass_sphere, "glass sphere in a gimbal (water)"),
    "OrganicTank": (organic_tank, "fermenter with hoses and breathers (biomass)"),
    "GlowPrism": (glow_prism, "glowing prism lantern (crystal)"),
    "GoldVault": (gold_vault, "safe with wheel lock (gold)"),
    "HeavyDuty": (heavy_duty, "armoured canister (titanium)"),
    "StasisRing": (stasis_ring, "stasis rings with a floating core (alien alloy)"),
    "CoreField": (core_field, "containment cage (core material)"),
}


def build_containers(m):
    """Template k stands on cradle k (order of the freight programme), unturned."""
    for k, kind in enumerate(Lo.KINDS):
        make, role = BUILDERS[kind]
        make(Template(m, kind, Lo.bay_point(k), role))
