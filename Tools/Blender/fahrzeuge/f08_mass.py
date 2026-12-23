"""Measures and drawing tools of the transport drone (f08_towdrone.py). Not a vehicle module.

Unity space, metres, z = flight direction, origin = body centre. Numbers of rows: 0 front left, 1 front right, 2 rear left,
3 rear right (rotors, legs); claw fingers 0 front, 1 right, 2 rear, 3 left.
"""
import math

from mathutils import Matrix, Vector

from fahrzeug_kit import K, Pen, X, Y, Z, bone_frame  # noqa: F401

SIDE = bone_frame((0, 0, 0), Z, Y, X)                   # plates in the z-y plane, thickness along x
PLAN = bone_frame((0, 0, 0), X, Z, Y)                   # plates lying flat, thickness along y
UP = Vector(Y)

# ------------------------------------------------------------------ rotors, booms
ROTORS = (Vector((-0.82, 0.12, 0.72)), Vector((0.82, 0.12, 0.72)), Vector((-0.82, 0.12, -0.72)), Vector((0.82, 0.12, -0.72)))
DUCT_IN, DUCT_OUT = 0.258, 0.318
TILT = 22.0                                             # nacelles tip forward by this much at full speed
BOOM_ROOT, BOOM_KNEE, BOOM_END = Vector((0.170, 0.075, 0.270)), Vector((0.400, 0.115, 0.460)), Vector((0.415, 0.120, 0.720))

# ------------------------------------------------------------------ winch, cable, hook
DRUM_R = 0.060                                          # radius the cable lies on
WINCH = Vector((0, 0.300, -DRUM_R - 0.002))             # the cable leaves the drum in front and falls straight through the shaft
FAIRLEAD = Vector((0, 0.055, 0))                        # pivot of the pendulum: here the cable leaves the ceiling of the shaft
HOOK = Vector((0, -0.980, 0))                           # eye of the hook at rest
CABLE = FAIRLEAD.y - HOOK.y
REEL = 0.920                                            # loaded: hook up in the shaft, clear of the cargo box (top at y -0.30)
PAYOUT = 0.180                                          # working: this much more cable
WIND = math.degrees(REEL / DRUM_R)                      # drum turn for the full reel
SHAFT = 0.085                                           # half width of the shaft through the body

# ------------------------------------------------------------------ claw: drawn CLOSED round the cargo box, modelled OPEN
CARGO = Vector((0, -0.55, 0))                           # where CourierViews hangs its box (0.8 x 0.5 x 0.8)
CLAW_P, CLAW_Q = Vector((0.430, -0.215, 0)), Vector((0.520, -0.420, 0))     # hinge and knuckle (radius, y) when closed
OPEN_P, OPEN_Q = 16.0, 30.0                             # finger and claw stand open by this much at rest
CLAW_DIRS = (Vector(Z), Vector(X), Vector((0, 0, -1)), Vector((-1, 0, 0)))

# ------------------------------------------------------------------ landing legs
LEG_FOLD, LEG_LEN, LEG_EXT = 65.0, 0.600, 0.525
FOOT_H = 0.0655                                         # foot joint above the sole: soles at y -1.200 when docked

# ------------------------------------------------------------------ head, arm, lights
EYE = Vector((0, 0.055, 0.555))
ARM = Vector((0.205, -0.050, 0.415))                    # shoulder of the welding arm
ARM_L, FORE_L = 0.300, 0.280
ARM_A, FORE_A = 5.0, 202.0                              # folded: directions in the z-y plane (0 = forward, 90 = up)
ARM_DOWN, FORE_OUT = 30.0, 128.0                        # working: shoulder tips down, forearm swings out like a pocket knife
FLAME_IN = 0.050                                        # foot of the flame below the mouth of the torch
FLAME_OUT = 0.060                                       # all rows of the flame share one ease: it has left the nozzle before it swells
BEACON = Vector((0, 0.264, -0.280))
LAMP = Vector((0, 0.276, 0.400))
AERIAL = Vector((-0.045, 0.192, -0.455))
FAN = Vector((0, 0.030, -0.544))
FLAP = Vector((0.257, 0.045, 0.150))                    # hinge line of the right cooling flap (vertical)


def zy(angle, length=1.0):
    a = math.radians(angle)
    return Vector((0, math.sin(a) * length, math.cos(a) * length))


ELBOW = ARM + zy(ARM_A, ARM_L)
FORE_D = zy(FORE_A)
MOUTH = ELBOW + FORE_D * FORE_L
TORCH = MOUTH - FORE_D * FLAME_IN


def side(i):
    """(sx, sz) of rotor / leg i."""
    return (1 if i % 2 else -1), (1 if i < 2 else -1)


def corner(v, i):
    sx, sz = side(i)
    return Vector((v[0] * sx, v[1], v[2] * sz))


def hip(i):
    return corner((0.368, -0.115, 0.432), i)


def leg_dir(i):
    """Folded leg: level, diagonally outwards below the duct."""
    sx, sz = side(i)
    return Vector((sx, 0, sz)).normalized()


def leg_axis(i):
    """Turn axis of leg i: + swings the folded leg down (d x -y)."""
    d = leg_dir(i)
    return Vector((d.z, 0, -d.x))


def foot(i):
    return hip(i) + leg_dir(i) * LEG_LEN


def claw_axis(k):
    """+ closes finger k (its tip moves inwards): y x e."""
    return UP.cross(CLAW_DIRS[k])


def _about(p, axis, degrees):
    return Matrix.Translation(p) @ Matrix.Rotation(math.radians(degrees), 4, axis) @ Matrix.Translation(-p)


def claw_frames(k):
    """(frame of the finger, frame of the claw) at rest; both take points (radius, y, across) of the CLOSED claw."""
    e, t = CLAW_DIRS[k], claw_axis(k)
    plane = bone_frame((0, 0, 0), e, Y, -t)
    p, q = plane @ CLAW_P, plane @ CLAW_Q
    finger = _about(p, t, -OPEN_P)
    return finger @ plane, finger @ _about(q, t, -OPEN_Q) @ plane


# ------------------------------------------------------------------ pen
class Stift(Pen):
    """Pen of this model: bevels only on shapes from 9 cm, angular girders, bent pipes, plates with a hole."""
    FINE = 0.090

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        if bevel and not self.lod:
            pts = [m @ Vector(v) for v in geo[0]]
            if max(max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3)) < self.FINE:
                bevel = 0.0
        super().put(geo, m, color, bevel, angle, seg, lv)

    def tube(self, a, b, r, color, n=14, r1=None, chamfer=0.003, open=0, lv=None):
        super().tube(a, b, r, color, n, r1, chamfer if r > 0.030 else 0, open, lv)

    def girder(self, rows, color, up=Y, cut=0.26, lv=2):
        """Angular beam through rows (x, y, z, width across, height along `up`), rectangle with cut corners."""
        if self.lod > lv:
            return
        verts, faces, rings = [], [], []
        pts = [Vector(p[:3]) for p in rows]
        for i, p in enumerate(rows):
            d0 = (pts[i] - pts[i - 1]).normalized() if i else (pts[1] - pts[0]).normalized()
            d1 = (pts[i + 1] - pts[i]).normalized() if i < len(pts) - 1 else d0
            t = (d0 + d1).normalized()
            across = t.cross(Vector(up)).normalized()
            top = across.cross(t)
            w, h, c = p[3] / 2, p[4] / 2, min(p[3], p[4]) * cut
            sec = [(w, h - c), (w - c, h), (c - w, h), (-w, h - c), (-w, c - h), (c - w, -h), (w - c, -h), (w, c - h)] \
                if self.lod == 0 and cut else [(w, h), (-w, h), (-w, -h), (w, -h)]
            rings.append([len(verts) + k for k in range(len(sec))])
            verts += [tuple(self.at(pts[i] + across * u + top * v)) for u, v in sec]
        m = len(rings[0])
        for a, b in zip(rings, rings[1:]):
            faces += [(a[k], a[(k + 1) % m], b[(k + 1) % m], b[k]) for k in range(m)]
        faces += [tuple(reversed(rings[0])), tuple(rings[-1])]
        self.p.add((verts, faces), None, color, keep=True)

    def pipe(self, points, r, color="iron", bend=0.05, n=7, lv=1, steps=3):
        """Bent bar with round corners."""
        if self.lod > lv:
            return
        pts = [tuple(self.at(p)) for p in points]
        if self.lod < 2 and len(pts) > 2:
            pts = K.rounded_path(pts, bend, steps if self.lod == 0 else 1)
        self.p.add(K.geo_sweep(pts, K.circle(r, (n, 4, 3)[self.lod])), None, color, keep=True)

    def nut(self, pos, axis, r=0.011, h=0.008, color="iron", lv=0):
        """Hexagon head with its foot sunk into the plate it sits on."""
        if self.lod <= lv:
            self.tube(Vector(pos) - Vector(axis).normalized() * 0.006, Vector(pos) + Vector(axis).normalized() * h, r, color, 6, r * 0.88, open=1, lv=lv)

    def lamp(self, pos, size, color="glow_cyan", rot=(0, 0, 0), frame="graphite_dark", rim=0.008, lv=1):
        """Light bar in a dark frame in the local x-y plane, looking along z; its back is sunk by one thickness."""
        q = Stift(self.p, self.m @ K.trs(pos, rot))
        w, h, t = size
        q.box((0, 0, 0), (w + 2 * rim, h + 2 * rim, t * 2), frame, bevel=0, lv=min(lv, 1))
        q.box((0, 0, t * 0.85), (w, h, t * 1.3), color, bevel=0, lv=lv)


def yaw_of(d):
    return math.degrees(math.atan2(d.x, d.z))
