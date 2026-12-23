"""Shapes the five beam devices s01..s05 share: the drawing pen, the aiming head with its fork or gimbal ring, the field
vortex and the level budget. Not a model of its own.

Family ("Strahlgeraete"): cast iron and worn steel, octagonal housings, orange where something moves or must be found, cyan
where the device works, violet only for the beam core itself.

THE AIMING HEAD is the family's face. Its middle is the beam core (Strahlkern), a point the game knows, so it can turn about
two axes through that point without moving the beam:
    Schwenkgabel / Schwenkring   yaws about y           (0 = the emitter looks along +z)
    Strahlkopf                   pitches about x        (positive = down, like Quaternion.AngleAxis(+a, right))
Both rest unrotated. Code turns them (AUDIT_MOVES with the ranges); without that code the head simply looks to the front of
the node. The emitter side (+z) carries focus rings on three guide rods, the receiving side (-z) three catch claws.
"""
import math

from mathutils import Vector

import gebaeude_kit as G
import mesh_audit
import s_hilfe as S
from s_hilfe import K, X, Y, Z, at, axis_frame, bone_frame, cut_rect, move  # noqa: F401

BACK = (0, 0, -1)
FLASH = 1.67                        # largest scale the game gives the core: breathing 12 % + cargo flash 55 %

# ------------------------------------------------------------------ budget per level
_check = G.check


def check(r, mod):
    """s_hilfe only knows BUDGET = (least, most) for level 0; LEVEL_BUDGET adds the limits of all three levels."""
    bad = _check(r, mod)
    if getattr(mod, "LEVEL_BUDGET", None):
        bad += mesh_audit.budget_problems(r.level_triangles(), mod.LEVEL_BUDGET)
    return bad


G.check = check


# ------------------------------------------------------------------ drawing
class Stift(S.Pen):
    """Device pen with closed rings of any profile and shapes with a fixed number of corners."""

    def sub(self, m):
        return Stift(self.p, self.m @ m, self.inside)

    def frame(self, origin, u, v, w):
        return self.sub(bone_frame(tuple(origin), tuple(u), tuple(v), tuple(w)))

    def reif(self, c, axis, profile, color, n=32, lv=None):
        """Closed ring: `profile` is a loop of (radius, distance along the axis)."""
        n = self.p._n(S.segments(n, max(q[0] for q in profile)))
        self.put(K.geo_lathe_z(profile, n, closed=True), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def eck(self, c, axis, profile, color, n=8, lv=None, closed=False):
        """Turned body with n flat sides on every level (flats face the axes of the model)."""
        self.put(K.geo_lathe_z(profile, n, closed=closed), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def stab(self, a, b, r, color, n=8, lv=0):
        """Plain round bar without chamfers."""
        self.tube(tuple(a), tuple(b), r, color, n, chamfer=0, lv=lv)

    def punkte(self, points, axis, r=0.008, color="iron"):
        for q in points:
            self.screw(tuple(q), axis, r, color)


def kanal(r_in, r_out, z0, z1, e=0.006):
    """Profile of a ring with chamfered edges."""
    return [(r_in + e, z0), (r_out - e, z0), (r_out, z0 + e), (r_out, z1 - e), (r_out - e, z1), (r_in + e, z1), (r_in, z1 - e), (r_in, z0 + e)]


def schlicht(r_in, r_out, z0, z1):
    return [(r_in, z0), (r_out, z0), (r_out, z1), (r_in, z1)]


def aussen(r_in, r_out, z0, z1, e=0.006):
    """Ring whose outer edges are chamfered only (cheaper)."""
    return [(r_in, z0), (r_out - e, z0), (r_out, z0 + e), (r_out, z1 - e), (r_out - e, z1), (r_in, z1)]


def profil(pen, r_in, r_out, z0, z1, e=0.006, form=kanal):
    return form(r_in, r_out, z0, z1, e) if pen.lod == 0 else schlicht(r_in, r_out, z0, z1)


def rund_z(count, phase=0.0):
    """(index, angle, radial, tangent) for places around the z axis; a positive Turn about the tangent opens a part that
    points to -z outwards."""
    out = []
    for i in range(count):
        a = math.radians(phase + 360.0 * i / count)
        rad = Vector((math.cos(a), math.sin(a), 0))
        out.append((i, a, rad, tuple(round(c, 5) + 0.0 for c in Vector(BACK).cross(rad))))
    return out


# ------------------------------------------------------------------ the aiming head
def strahlkern(r, parent, core, radius, hoch=1.15):
    """The core: a cut crystal in a white belt. The game scales it about its middle (FLASH)."""
    part = r.part("Strahlkern", pivot=core, parent=parent)
    q = Stift(part)
    q.gem(core, radius, "glow_violet", 10, hoch, lv=2)
    q.ring(core, Y, radius * 0.86, radius * 1.06, -radius * 0.09, radius * 0.09, "glow_white", 20, 0.0, lv=1)
    return part


def strahlkopf(r, parent, core, ring, linsen, maul, stangen, klauen, zapfen, hub=0.010, takt=1.6, kamera=True, fein=1.0):
    """Pitching head around the core.
    ring     (r_in, r_out, half depth) of the main ring about z
    linsen   [(z, r_in, r_out, width)] focus rings on the guide rods, from the core outwards
    maul     (z0, z1, r_in, r_out) front bezel; stangen = (circle radius, rod radius)
    klauen   (hinge radius, hinge z, length, lean, opening angle)
    zapfen   (x0, x1, radius) trunnions on both sides; fein scales the number of segments"""
    def seg(n):
        return round(n * fein)

    c = Vector(core)
    head = r.part("Strahlkopf", pivot=core, parent=parent)
    b = Stift(head)
    r_in, r_out, half = ring
    b.reif(core, Z, profil(b, r_in, r_out, -half, half, 0.010, kanal if fein >= 1 else aussen), "hull_shade", seg(40), lv=2)
    b.reif(core, Z, schlicht(r_out - 0.012, r_out + 0.009, -half * 0.42, half * 0.42), "graphite", seg(40), lv=1)
    mid = (r_in + r_out) / 2
    b.reif(core, Z, schlicht(mid - 0.009, mid + 0.009, half - 0.004, half + 0.005), "glow_cyan", seg(40), lv=1)
    # magnet shoes on the rim between the trunnions
    for i, a, rad, tan in rund_z(8, 22.5):
        f = b.frame(c + rad * (r_out + 0.004), tan, Z, rad)
        f.box((0, 0, 0.004), (0.058, half * 1.45, 0.022), "graphite_dark", bevel=0.004, lv=0)
        f.box((0, 0, 0.014), (0.030, half * 0.8, 0.012), "safety", bevel=0, lv=0)
    for s in (-1, 1):
        b.tube(tuple(c + Vector((s * zapfen[0], 0, 0))), tuple(c + Vector((s * zapfen[1], 0, 0))), zapfen[2], "chrome", seg(16), chamfer=0.004 if fein >= 1 else 0, lv=1)
    # guide rods with the front bezel
    z0, z1, m_in, m_out = maul
    R, rr = stangen
    for i, a, rad, tan in rund_z(3, 90):
        b.stab(c + rad * R + Vector((0, 0, half * 0.5)), c + rad * R + Vector((0, 0, z0 + (z1 - z0) * 0.5)), rr, "chrome", 8, lv=2)
        b.tube(tuple(c + rad * R + Vector((0, 0, half - 0.014))), tuple(c + rad * R + Vector((0, 0, half + 0.012))), rr * 1.45, "graphite", 8, chamfer=0, lv=0)
    b.reif(core, Z, profil(b, m_in, m_out, z0, z1, 0.007, aussen), "safety", seg(36), lv=2)
    b.reif(core, Z, schlicht(m_in - 0.006, m_in + 0.010, z0 + 0.006, z1 + 0.004), "graphite_dark", seg(36), lv=0)
    for i, a, rad, tan in rund_z(3, 30):
        b.screw(tuple(c + rad * ((m_in + m_out) / 2 + 0.006) + Vector((0, 0, z1))), Z, 0.009)
    if kamera:
        f = b.frame(c + Vector((0, r_out, 0)), X, Y, Z)
        f.box((0, 0.018, 0.0), (0.056, 0.040, half * 1.5), "graphite", bevel=0.006, lv=1)
        f.tube((0, 0.020, half * 0.70), (0, 0.020, half * 0.95), 0.014, "iron", 10, chamfer=0, lv=0)
        f.lathe((0, 0.020, half * 0.94), Z, [(0, 0), (0.009, 0), (0.006, 0.004), (0, 0.005)], "glow_cyan", 8, lv=0)
    # focus rings: they pump along the beam one after the other
    for i, (z, l_in, l_out, w) in enumerate(linsen):
        p = tuple(c + Vector((0, 0, z)))
        lens = move(r, f"Fokusring{i}", p, head, "Bob", Z, hub, "working", "focus ring pumps along the guide rods while cargo runs, a wave from the core outwards",
                    ease=3, rate=takt, delay=-0.28)
        q = Stift(lens)
        q.reif(p, Z, profil(q, l_in, l_out, -w / 2, w / 2, 0.006, aussen) if fein >= 1 else schlicht(l_in, l_out, -w / 2, w / 2), "graphite", seg(32), lv=1)
        q.reif(p, Z, schlicht(l_in - 0.005, l_in + 0.008, -w * 0.28, w * 0.28), "glow_cyan", seg(32), lv=0)
        for j, a, rad, tan in rund_z(3, 90):
            f = q.frame(Vector(p) + rad * ((l_out + R) / 2), rad, tan, Z)
            f.box((0.004, 0, 0), (R - l_out + 0.036, 0.034, w * 0.62), "hull_dark", bevel=0.003, lv=0)
    # catch claws on the receiving side
    if klauen:
        h_r, h_z, length, lean, weit = klauen
        t = math.tan(math.radians(lean))
        for i, a, rad, tan in rund_z(3, 30):
            hinge = c + rad * h_r + Vector((0, 0, h_z))
            f = b.frame(hinge, rad, BACK, tan)
            for s in (-1, 1):
                f.box((0, -0.004, s * 0.031), (0.034, 0.040, 0.014), "graphite", bevel=0.003, lv=0)
            claw = move(r, f"Fangklaue{i}", tuple(hinge), head, "Turn", tan, weit, "working", "catch claw opens for the cargo arriving from the last mast", ease=5)
            q = Stift(claw).frame(hinge, rad, BACK, tan)
            q.tube((0, 0, -0.021), (0, 0, 0.021), 0.015, "safety", 10, chamfer=0, lv=0)
            l = length
            q.plate([(0.010, 0.0), (0.012 - t * l * 0.35, l * 0.42), (0.002 - t * l, l), (-0.012 - t * l, l * 0.97), (-0.016 - t * l * 0.42, l * 0.42), (-0.011, 0.004)],
                    -0.016, 0.016, "hull_shade", 0.004, lv=1)
            q.plate([(0.004 - t * l * 0.96, l * 0.86), (0.006 - t * l * 1.0, l * 1.02), (-0.016 - t * l * 1.04, l * 0.985), (-0.018 - t * l * 0.9, l * 0.84)],
                    -0.020, 0.020, "safety", 0, lv=0)
    return head


def schwenkgabel(r, parent, core, foot, half, dick=0.045, kabel=True):
    """Yaw fork: bearing disc at height `foot`, arms at x = -half .. half, bearings at the core's height."""
    x, y, z = core
    fork = r.part("Schwenkgabel", pivot=(x, foot, z), parent=parent)
    b = Stift(fork)
    b.lathe((x, foot, z), Y, [(0, -0.06), (0.125, -0.06), (0.145, -0.045), (0.145, -0.012), (0.118, 0.006), (0, 0.006)], "graphite", 28, lv=1)
    i, o = half - 0.070, half
    f = b.frame((x, 0, z), X, Y, Z)
    low = foot - 0.030
    f.plate([(-0.29, low), (0.29, low), (o, low + 0.13), (o, y - 0.02), (o - 0.012, y + 0.052), (i + 0.012, y + 0.052), (i, y - 0.02), (i, low + 0.165), (0.262, low + 0.088),
             (-0.262, low + 0.088), (-i, low + 0.165), (-i, y - 0.02), (-i - 0.012, y + 0.052), (-o + 0.012, y + 0.052), (-o, y - 0.02), (-o, low + 0.13)],
            -dick, dick, "hull_dark", 0.009, lv=2)
    for s in (-1, 1):
        # light strip in front, the motor cable runs up the back
        g = b.frame((s * (half - 0.035), 0, z + dick), X, Y, Z)
        g.plate(cut_rect(-0.020, 0.020, low + 0.215, y - 0.105, 0.010), -0.004, 0.007, "graphite", 0, lv=0)
        g.span((-0.007, 0.007), (low + 0.235, y - 0.125), (0.003, 0.011), "glow_cyan", 0, lv=1)
        # bearing housing with cap
        b.tube((s * (half - 0.082), y, z), (s * (half + 0.012), y, z), 0.066, "graphite", 20 if kabel else 16, chamfer=0.006 if kabel else 0, lv=1)
        b.tube((s * (half + 0.008), y, z), (s * (half + 0.026), y, z), 0.047, "safety", 16, chamfer=0.004 if kabel else 0, lv=1)
        b.tube((s * (half + 0.022), y, z), (s * (half + 0.034), y, z), 0.016, "iron", 6, chamfer=0, lv=0)
        if kabel:
            b.screws((s * (half + 0.026), y, z), (s, 0, 0), 0.033, 5, 0.006)
        # pitch motor at the foot of the arm, its cable runs up the arm
        b.tube((s * 0.215, low + 0.050, z - dick + 0.004), (s * 0.215, low + 0.050, z - dick - 0.050), 0.030, "graphite", 12, chamfer=0.012 if kabel else 0, lv=0)
        if not kabel:
            continue
        b.hose([(s * 0.215, low + 0.050, z - dick - 0.045), (s * 0.235, low + 0.075, z - dick - 0.066), (s * (half - 0.035), low + 0.190, z - dick - 0.022),
                (s * (half - 0.035), y - 0.050, z - dick + 0.010)], 0.008, "hose", 0.04, 5, lv=0)
    return fork


def feldwirbel(r, parent, spitze, oben, weit, drehung, straenge=3, dick=0.010, name="Feld", farbe="glow_cyan"):
    """Field vortex: helical strands from a ring at `oben` (radius `weit`) down into one tip at `spitze`; turning it reads as
    a downward stream. One connected body group, so nothing of it hangs loose."""
    part = move(r, name, (0, 0, 0), parent, "Spin", Y, 40, "always", "field vortex under the lift ring: the strands turn, so the field seems to stream down")
    q = Stift(part)
    q.torus((0, oben, 0), Y, weit, dick * 1.7, farbe, 24, 4, lv=2)
    q.gem((0, spitze + 0.035, 0), 0.026, "glow_white", 8, 1.2, lv=1)
    steps = {0: 14, 1: 7, 2: 4}[q.lod]
    for k in range(straenge):
        pts = []
        for i in range(steps + 1):
            f = i / steps
            rr = weit * (1 - f) ** 0.85 + 0.010 * f
            a = 2 * math.pi * k / straenge + math.radians(drehung) * f ** 1.3
            pts.append((rr * math.cos(a), oben + (spitze + 0.035 - oben) * f, rr * math.sin(a)))
        n, turn = {0: (5, 0.0), 1: (4, 0.45), 2: (3, 0.45)}[q.lod]        # the outline must not lie flush with the faces of the ring
        outline = [(dick * math.cos(turn + 2 * math.pi * i / n), dick * math.sin(turn + 2 * math.pi * i / n)) for i in range(n)]
        q.p.add(K.geo_sweep(pts, outline), None, farbe, keep=True)
    return part


# ------------------------------------------------------------------ shapes of the two hoppers
C8 = math.cos(math.pi / 8)          # flat to corner of an octagon


def schwenkring(r, parent, core, r_in, r_out, half, lager):
    """Yaw ring of the gimbal: turns about y inside a fixed hoop and carries the trunnions of the head at x = -lager, lager."""
    ring = r.part("Schwenkring", pivot=core, parent=parent)
    b = Stift(ring)
    c = Vector(core)
    b.reif(core, Y, profil(b, r_in, r_out, -half, half, 0.006, aussen), "hull_dark", 40, lv=2)
    b.reif(core, Y, schlicht((r_in + r_out) / 2 - 0.006, (r_in + r_out) / 2 + 0.006, half - 0.004, half + 0.004), "glow_cyan", 40, lv=0)
    for s in (-1, 1):
        b.box(tuple(c + Vector((s * (lager + r_in + 0.012) / 2, 0, 0))), (r_in + 0.012 - lager, 0.078, 0.078), "graphite", bevel=0.010, lv=1)
        b.box(tuple(c + Vector((s * (r_in + 0.010), 0, 0))), (0.014, 0.096, 0.110), "safety", bevel=0.005, lv=1)
    return ring


def tragreif(b, core, r_in, r_out, half, winkel):
    """Fixed hoop around the yaw ring with guide shoes at the given angles."""
    b.reif(core, Y, profil(b, r_in, r_out, -half, half, 0.006, aussen), "hull_shade", 40, lv=2)
    for w in winkel:
        rad = Vector((math.cos(math.radians(w)), 0, math.sin(math.radians(w))))
        tan = Vector(Y).cross(rad)
        f = b.frame(Vector(core), rad, Y, tan)
        for s in (-1, 1):
            f.box((r_in - 0.004, s * (half + 0.014), 0), (0.058, 0.018, 0.070), "safety", bevel=0.004, lv=0)
            f.box((r_in + 0.0215, s * (half + 0.003), 0), (0.015, 0.012, 0.054), "graphite", bevel=0, lv=0)


def irisblende(r, parent, y, count, r_piv, r_in, r_out, weite, abstand, farbe="hull_dark"):
    """Iris: crescent blades on `count` pivots, every blade in a layer of its own, so none of them ever meets another.
    Rest pose = shut; a positive Turn about y by `weite` degrees swings a blade back into the ring r_in .. r_out."""
    steps = 7 if r.lod == 0 else 4
    for i in range(count):
        a0 = 2 * math.pi * i / count
        piv = Vector((r_piv * math.cos(a0), y + i * abstand, r_piv * math.sin(a0)))
        blade = move(r, f"Irisblatt{i}", tuple(piv), parent, "Turn", Y, weite, "working", "iris blade swings aside: the throat swallows the lumps", ease=3)
        span = math.radians(weite * 1.16)
        pts = [(r_out - 0.004, -0.10), (r_out, 0.0)]
        outer = [(r_out - 0.030 * (k / steps) ** 2, span * k / steps) for k in range(steps + 1)]
        inner = [(r_in + 0.022 * (k / steps) ** 2, span * k / steps) for k in range(steps + 1)]
        pts = [(r_piv + 0.012, -0.12)] + outer + inner[::-1] + [(r_piv - 0.030, -0.09)]
        cs, sn = math.cos(math.radians(weite)), math.sin(math.radians(weite))
        poly = []
        for rr, da in pts:
            dx, dz = rr * math.cos(a0 + da) - piv.x, rr * math.sin(a0 + da) - piv.z
            poly.append((dx * cs - dz * sn, dx * sn + dz * cs))
        t = min(0.003, abstand * 0.36)
        q = Stift(blade).frame(piv, X, Z, Y)
        q.plate(poly, -t, t, farbe, 0, lv=1)


def rundinstrument(b, c, axis, radius):
    """Large dial: housing, face, marks from empty to full over 240 degrees. The needle is a part of its own (zeiger)."""
    c, ax = Vector(c), Vector(axis).normalized()
    b.tube(tuple(c - ax * 0.060), tuple(c), radius * 1.10, "graphite", 28, lv=1)
    b.lathe(tuple(c - ax * 0.004), ax, [(0, 0), (radius, 0), (radius, 0.007), (0, 0.007)], "dial", 28, lv=1)
    b.reif(tuple(c), ax, profil(b, radius * 0.96, radius * 1.16, -0.012, 0.026, 0.006, aussen), "hull_dark", 28, lv=1)
    m = b.frame(c, X, Vector(ax).cross(Vector(X)), ax)
    for k in range(13):
        a = math.radians(-30 + 20 * k)
        big = k % 3 == 0
        d = Vector((math.cos(a), math.sin(a), 0))
        col = "safety" if k >= 10 else "graphite_dark"
        g = m.frame((0, 0, 0), d, Vector((-d.y, d.x, 0)), Z)
        g.box((radius * (0.79 if big else 0.83), 0, 0.005), (radius * (0.24 if big else 0.14), radius * (0.075 if big else 0.045), 0.008), col, bevel=0, lv=0)
    return m


def zeiger(r, parent, c, axis, radius, hint):
    c, ax = Vector(c), Vector(axis).normalized()
    part = move(r, "Fuellzeiger", tuple(c), parent, "Turn", tuple(ax), 240, "fill", hint)
    q = Stift(part).frame(c, X, ax.cross(Vector(X)), ax)
    a = math.radians(-30)
    d = Vector((math.cos(a), math.sin(a), 0))
    g = q.frame((0, 0, 0), d, Vector((-d.y, d.x, 0)), Z)
    g.plate([(-radius * 0.22, -radius * 0.07), (radius * 0.55, -radius * 0.055), (radius * 0.80, 0), (radius * 0.55, radius * 0.055), (-radius * 0.22, radius * 0.07)],
            0.0125, 0.0175, "safety", 0, lv=1)
    g.tube((0, 0, 0.0145), (0, 0, 0.0235), radius * 0.13, "graphite", 12, chamfer=0, lv=0)
    return part


def wirbelscheibe(r, parent, y, radius=0.300):
    """Vortex disc below an iris: a flat turning disc of `radius` at height y with six curved glowing vanes."""
    w = move(r, "Wirbel", (0, y + 0.017, 0), parent, "Spin", Y, 300, "working", "vortex disc below the iris draws the lumps down")
    q = Stift(w)
    q.lathe((0, 0, 0), Y, [(0, y), (radius, y), (radius, y + 0.009), (0.060, y + 0.017), (0.040, y + 0.052), (0, y + 0.059)], "graphite_dark", 28, lv=0)
    k = (radius - 0.050) / 0.250
    for i, a, rad, tan in S.around(6, 0):
        rad, tan = Vector(rad), Vector(tan)
        pts = [rad * (0.050 + 0.205 * k * f) + tan * (0.110 * k * f * f) + Vector((0, y + 0.0205, 0)) for f in (0.0, 0.25, 0.5, 0.75, 1.0)]
        secs = []
        for n, c in enumerate(pts):
            t = pts[min(n + 1, 4)] - pts[max(n - 1, 0)]
            s = Vector(Y).cross(t).normalized() * (0.011 + 0.004 * n)
            low, top = Vector((0, -0.016, 0)), Vector((0, 0.022, 0))
            secs.append([tuple(c - s + low), tuple(c + s + low), tuple(c + s * 0.7 + top), tuple(c - s * 0.7 + top)])
        q.loft(secs, "glow_cyan", 0, lv=0)
    return w


# ------------------------------------------------------------------ lift pods of the hovering versions
def hubtriebwerk(r, parent, i, rad, tan, weg, hoehe, r_in, r_out, nabe, schwenk=5.0):
    """Ducted lift pod `Triebwerk{i}` at distance `weg` along `rad`, height `hoehe`. It trims about the arm axis (Sway) and
    carries a rotor `Hubrotor{i}`; neighbours turn against each other, so the body itself does not turn. `nabe` = distance at
    which the bearing sleeve starts (the arm of the body ends inside the sleeve)."""
    rad, tan = Vector(rad), Vector(tan)
    c = rad * weg + Vector((0, hoehe, 0))
    pod = move(r, f"Triebwerk{i}", tuple(c), parent, "Sway", tuple(round(v, 5) + 0.0 for v in rad), schwenk, "always",
               "lift pod trims about its arm and balances the body; neighbours a quarter cycle apart", rate=0.22, delay=0.25)
    b = Stift(pod)
    duct = [(r_in, -0.080), (r_out - 0.022, -0.080), (r_out, -0.045), (r_out, 0.050), (r_out - 0.018, 0.085), (r_in, 0.085)]
    b.reif(tuple(c), Y, duct if b.lod == 0 else schlicht(r_in, r_out, -0.080, 0.085), "hull_shade", 20, lv=2)
    b.reif(tuple(c), Y, schlicht(r_out - 0.010, r_out + 0.006, -0.020, 0.024), "safety", 20, lv=1)
    b.reif(tuple(c), Y, schlicht(r_in + 0.008, r_in + 0.022, -0.086, -0.072), "glow_cyan", 20, lv=0)
    b.tube(tuple(rad * nabe + Vector((0, hoehe, 0))), tuple(rad * (weg - r_in - 0.012) + Vector((0, hoehe, 0))), 0.050, "graphite", 10, chamfer=0, lv=1)
    # guard cross with the rotor bearing below the blades
    f = b.frame(c, rad, Y, tan)
    b.tube(tuple(c + Vector((0, -0.066, 0))), tuple(c + Vector((0, -0.026, 0))), 0.036, "graphite", 8, chamfer=0, lv=0)
    for k in range(3):
        a = math.radians(60 + 120 * k)
        d = Vector((math.cos(a), 0, math.sin(a)))
        g = f.frame((0, 0, 0), d, Y, d.cross(Vector(Y)))
        g.box(((0.028 + r_in + 0.010) / 2, -0.046, 0), (r_in + 0.010 - 0.028, 0.026, 0.014), "graphite", bevel=0, lv=1 if b.lod == 0 else 0)
    way = 1 if i % 2 == 0 else -1
    rotor = move(r, f"Hubrotor{i}", tuple(c), pod, "Spin", Y, 540 * way, "always", "lift rotor; neighbouring pods turn against each other")
    q = Stift(rotor)
    q.lathe(tuple(c), Y, [(0, -0.030), (0.030, -0.030), (0.032, 0.020), (0.018, 0.044), (0, 0.048)], "safety", 8, lv=1)
    reach = r_in - 0.014
    for k in range(5 if q.lod == 0 else 3):
        a = 2 * math.pi * k / (5 if q.lod == 0 else 3)
        d = Vector((math.cos(a), 0, math.sin(a)))
        g = q.frame(c, d, Y, d.cross(Vector(Y)) * way)
        secs = []
        for u, half, twist in ((0.022, 0.018, 32), (reach * 0.55, 0.030, 20), (reach, 0.022, 12)):
            cs, sn = math.cos(math.radians(twist)), math.sin(math.radians(twist))
            secs.append([(u, 0.004 + e * half * sn + h * cs, e * half * cs - h * sn) for e, h in ((-1, -0.0025), (1, -0.0025), (1, 0.0025), (-1, 0.0025))])
        g.loft(secs, "graphite", 0, lv=1)
    return pod


def speichenring(q, y, r_in, r_out, half, nabe, speichen, phase=0.0, lv=2):
    """Stabiliser ring: rim with light strip, hub on the column, spokes."""
    c = (0, y, 0)
    q.reif(c, Y, profil(q, r_in, r_out, -half, half, 0.008, aussen), "hull_shade", 28, lv=lv)
    q.reif(c, Y, schlicht(r_out - 0.010, r_out + 0.006, -half * 0.36, half * 0.36), "glow_cyan", 28, lv=1)
    q.reif(c, Y, schlicht(0.072, nabe, -half * 0.9, half * 0.9), "graphite", 12, lv=1)
    for i, a, rad, tan in S.around(speichen, phase):
        f = q.frame(c, rad, Y, tan)
        f.box(((nabe - 0.006 + r_in + 0.010) / 2, 0, 0), (r_in + 0.016 - nabe, half * 0.9, 0.026), "graphite", bevel=0, lv=1)
        f.box(((r_in + r_out) / 2 + 0.003, 0, 0), (r_out - r_in + 0.022, half * 2 + 0.014, 0.060), "safety", bevel=0.005, lv=0)


def feldkissen(r, parent, innen, y_innen, aussen_r, y_aussen, drehung, arme=5, dick=0.009, name="Feld", farbe="glow_cyan"):
    """Field cushion of a low hovering device: spiral arms from a small ring under the nozzle out to a wide ring just above
    the ground."""
    part = move(r, name, (0, 0, 0), parent, "Spin", Y, 40, "always", "field cushion between nozzle and ground: the spiral arms turn, so the field seems to stream outwards")
    q = Stift(part)
    q.torus((0, y_innen, 0), Y, innen, dick * 1.7, farbe, 16, 4, lv=1)
    q.torus((0, y_aussen, 0), Y, aussen_r, dick * 1.5, farbe, 32, 4, lv=2)
    steps = 9 if q.lod == 0 else 5
    n, turn = 4, 0.45
    outline = [(dick * math.cos(turn + 2 * math.pi * i / n), dick * math.sin(turn + 2 * math.pi * i / n)) for i in range(n)]
    for k in range(arme if q.lod < 2 else 0):
        pts = []
        for i in range(steps + 1):
            f = i / steps
            rr = innen + (aussen_r - innen) * f
            a = 2 * math.pi * k / arme + math.radians(drehung) * math.sin(f * math.pi / 2) * (1 - 0.25 * f)
            pts.append((rr * math.cos(a), y_innen + (y_aussen - y_innen) * f ** 0.6, rr * math.sin(a)))
        q.p.add(K.geo_sweep(pts, outline), None, farbe, keep=True)
    return part


def kardan(r, parent, core, streben, kamera=True, fein=1.0):
    """Gimbal over the mouth of a hopper: three struts from the lip to a fixed hoop, yaw ring, head, core. streben =
    [(angle, shift of the strut foot outwards)]; the foot reaches from core y - 0.355 up over the lip."""
    y = core[1] - 1.25
    b = Stift(parent)
    tragreif(b, core, 0.394, 0.432, 0.020, [w for w, _ in streben])
    for w, d in streben:
        rad = Vector((math.cos(math.radians(w)), 0, math.sin(math.radians(w))))
        f = b.frame((0, y, 0), rad, Y, rad.cross(Vector(Y)))
        f.plate([(0.850 + d, 0.895), (0.932 + d, 0.895), (0.932 + d, 1.062), (0.896 + d, 1.092), (0.424, 1.264), (0.424, 1.232), (0.850 + d, 1.060)], -0.017, 0.017,
                "hull_dark", 0.005 if b.lod == 0 else 0, lv=2)
        f.plate([(0.838 + d, 0.897), (0.944 + d, 0.897), (0.944 + d, 1.010), (0.838 + d, 1.010)], -0.032, 0.032, "safety", 0.005, lv=1)
        for s in (-1, 1):
            if fein >= 1:
                f.screw((0.916 + d, 0.990, s * 0.032), (0, 0, s), 0.010)
            f.screw((0.916 + d, 0.920, s * 0.032), (0, 0, s), 0.010)
    ring = schwenkring(r, parent, core, 0.334, 0.374, 0.020, 0.307)
    head = strahlkopf(r, ring, core, ring=(0.200, 0.250, 0.045), linsen=((0.166, 0.136, 0.184, 0.024),), maul=(0.196, 0.214, 0.148, 0.224),
                      stangen=(0.2165, 0.009), klauen=(0.224, -0.060, 0.165, 27, 34), zapfen=(0.243, 0.312, 0.028), hub=0.008, kamera=kamera, fein=fein)
    strahlkern(r, head, core, 0.105, 1.05)
    return ring, head
