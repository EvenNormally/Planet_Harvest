"""Planet Harvest · joint check of the construction kit: puts the parts together the way the game's grid does and looks at the joints.

    blender --background --factory-startup --python Tools/Blender/konstruktion/build_konstruktion.py -- --joints DIR

All parts are built first (without shade; inserts stand in no case, see k_einsatz.py), then every case of CASES is set up on all three levels of detail. Findings:

  zfight   faces of two parts that look the same way and lie on each other (closer than 0.2 mm) where somebody can see them
  near     the same, closer than NEAR
  graze    faces of two parts that look the same way (within 15 degrees) and cut each other where somebody can see it
  gap      a joint is not closed: two parts that have to touch do not (touch), an edge has no neighbour within its tolerance (edge) or
           light passes through the seam (light)
  proud    a part reaches over the module line into its neighbour (apart)

The overlap of two triangles is computed exactly (clipped polygon, from 1 mm2 on), not probed. Every open finding blocks the export of all
parts and --install. An exception stands in the module of one of the two parts, with its reason, like AUDIT_ALLOW:

    JOINT_ALLOW = (
        (kind, part, other, where, radius, "reason"),        # part, other: model names; where: place in the case or None
    )

A case is a dict: parts = [(model, (x, y, z), turns)] with turns = quarter turns like Unity's yaw (90 degrees: +z -> +x), and what has to
hold there:
    touch   [(i, j, least area in m2, {axis: (lo, hi)})]   parts i and j have a common face that reaches over this range
    edge    [(i, j, (point, point), tolerance)]             along this line both parts are closer than the tolerance
    light   [(point, point, direction, length)]            no ray along `direction` passes the seam between the two points
    apart   [(i, j, axis)]                                  i ends on this axis before j begins
"""
import hashlib
import json
import math
import os

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

import mesh_audit as A

NEAR = 0.0012                       # the band of mesh_audit for an 8 m part
AREA = 1e-6
KINDS = ("zfight", "near", "graze", "gap", "proud")
DIRS = A._sphere(48)

F, PL, ST, RA, W, D, G, C, PW, PR = ("Kit_Floor", "Kit_Platform", "Kit_Stairs", "Kit_Ramp", "Kit_Wall", "Kit_DoorFrame", "Kit_Railing", "Kit_Corner",
                                     "Kit_Post_Wall", "Kit_Post_Rail")
T, V = "Kit_GateFrame", "Kit_Window"
O = (0, 0, 0)
RIDGES = (-0.0205, -0.2795)         # the two contact lines on the flank of a plate


def plate_edge(i, j, a, b):
    """Two plates touch along both ridges from a to b (x, z)."""
    return [(i, j, ((a[0], y, a[1]), (b[0], y, b[1])), 0.0001) for y in RIDGES]


def wall_touch(i, j, x, z=0.0):
    return (i, j, 0.9, {"y": (-0.0175, 3.992), "z": (z - 0.15, z + 0.15)})


def corner(kind, a, b, post=None):
    """Two edge parts that meet in the node (2, 0, 2): one along x at z = 2 (turned by a), one along z at x = 2 (turned by b)."""
    parts = [(kind, (0, 0, 2), a), (kind, (2, 0, 0), b)]
    return parts + ([(post, (2, 0, 2), 0)] if post else [])


CASES = {
    # plates
    "Platte | Platte x": dict(parts=[(F, O, 0), (F, (4, 0, 0), 0)], apart=[(0, 1, "x")], edge=plate_edge(0, 1, (2, -2), (2, 2)), light=[((2, 1, -1.99), (2, 1, 1.99), (0, -1, 0), 2)]),
    "Platte | Platte z": dict(parts=[(F, O, 0), (F, (0, 0, 4), 1)], edge=plate_edge(0, 1, (-2, 2), (2, 2)), apart=[(0, 1, "z")],
                              light=[((-1.99, 1, 2), (1.99, 1, 2), (0, -1, 0), 2)]),
    "vier Platten": dict(parts=[(F, (x, 0, z), t) for t, (x, z) in enumerate(((-2, -2), (2, -2), (2, 2), (-2, 2)))]),
    "Plattform | Platten x": dict(parts=[(PL, O, 0), (F, (6, 0, -2), 0), (F, (6, 0, 2), 0)], edge=plate_edge(0, 1, (4, -4), (4, 0)) + plate_edge(0, 2, (4, 0), (4, 4)),
                                  apart=[(0, 1, "x"), (0, 2, "x")]),
    "Plattform | Platten z": dict(parts=[(PL, O, 1), (F, (-2, 0, 6), 0), (F, (2, 0, 6), 0)], edge=plate_edge(0, 1, (-4, 4), (0, 4)) + plate_edge(0, 2, (0, 4), (4, 4)),
                                  apart=[(0, 1, "z"), (0, 2, "z")]),
    "Plattform | Plattform": dict(parts=[(PL, O, 0), (PL, (8, 0, 0), 0)], edge=plate_edge(0, 1, (4, -4), (4, 4)), apart=[(0, 1, "x")]),
    "Platte ueber Platte": dict(parts=[(F, O, 0), (F, (0, 4, 0), 0)], apart=[(0, 1, "y")]),
    # walls
    "Wand | Wand": dict(parts=[(W, O, 0), (W, (4, 0, 0), 0)], touch=[wall_touch(0, 1, 2)], apart=[(0, 1, "x")],
                        light=[((2, 0.02, 1), (2, 3.97, 1), (0, 0, -1), 2)]),
    "Wand | gewendete Wand": dict(parts=[(W, O, 0), (W, (4, 0, 0), 2)], touch=[wall_touch(0, 1, 2)], apart=[(0, 1, "x")]),
    "Tuerrahmen | Wand": dict(parts=[(D, O, 0), (W, (4, 0, 0), 0), (W, (-4, 0, 0), 2)], touch=[wall_touch(0, 1, 2), wall_touch(0, 2, -2)],
                              apart=[(0, 1, "x"), (2, 0, "x")], light=[((2, 0.02, 1), (2, 3.97, 1), (0, 0, -1), 2)]),
    "Tuerrahmen | Tuerrahmen": dict(parts=[(D, O, 0), (D, (4, 0, 0), 2)], touch=[wall_touch(0, 1, 2)], apart=[(0, 1, "x")]),
    **{f"Wand ueber Eck {a}{b}": dict(parts=corner(W, a, b)) for a in (0, 2) for b in (1, 3)},
    **{f"Wand ueber Eck {a}{b} mit Pfosten": dict(parts=corner(W, a, b, PW), edge=[(0, 2, ((1.83, 0.3, 2.132), (1.83, 3.7, 2.132)), 0.006), (1, 2, ((2.132, 0.3, 1.83), (2.132, 3.7, 1.83)), 0.006)])
       for a in (0, 2) for b in (1, 3)},
    "Tuerrahmen ueber Eck mit Pfosten": dict(parts=[(D, (0, 0, 2), 0), (W, (2, 0, 0), 1), (PW, (2, 0, 2), 0)]),
    "Waende im T": dict(parts=[(W, (0, 0, 2), 0), (W, (4, 0, 2), 0), (W, (2, 0, 0), 1)]),
    "Waende im Kreuz mit Pfosten": dict(parts=[(W, (0, 0, 2), 0), (W, (4, 0, 2), 2), (W, (2, 0, 0), 1), (W, (2, 0, 4), 3), (PW, (2, 0, 2), 0)]),
    "Waende im Kreuz": dict(parts=[(W, (0, 0, 2), 0), (W, (4, 0, 2), 2), (W, (2, 0, 0), 1), (W, (2, 0, 4), 3)]),
    "Wandstoss mit Pfosten": dict(parts=[(W, O, 0), (W, (4, 0, 0), 0), (PW, (2, 0, 0), 0)]),
    # storeys
    "Wand auf Plattenkante, Platte darueber": dict(parts=[(F, O, 0), (W, (0, 0, 2), 0), (F, (0, 4, 0), 0)], edge=[(0, 1, ((-1.9, 0, 1.85), (1.9, 0, 1.85)), 0.002), (1, 2, ((-1.9, 4, 1.99), (1.9, 4, 1.99)), 0.012)],
                                                   light=[((-1.9, 0.004, 3), (1.9, 0.004, 3), (0, 0, -1), 1.2), ((-1.9, 3.96, 3), (1.9, 3.96, 3), (0, 0, -1), 1.2)]),
    "Wand zwischen Platten, Platten darueber": dict(parts=[(F, O, 0), (F, (0, 0, 4), 0), (W, (0, 0, 2), 2), (F, (0, 4, 0), 0), (F, (0, 4, 4), 0)]),
    "Tuerrahmen auf Plattenkante, Platte darueber": dict(parts=[(F, O, 0), (F, (0, 0, 4), 0), (D, (0, 0, 2), 0), (F, (0, 4, 0), 0)]),
    "Wand auf Wand": dict(parts=[(W, O, 0), (W, (0, 4, 0), 0)], touch=[(0, 1, 1.1, {"x": (-2, 2), "z": (-0.15, 0.15)})],
                          light=[((-1.9, 3.985, 1), (1.9, 3.985, 1), (0, 0, -1), 2)]),
    "Tuerrahmen auf Wand, gewendet": dict(parts=[(W, O, 0), (D, (0, 4, 0), 2)]),
    "Pfosten auf Pfosten": dict(parts=[(PW, O, 0), (PW, (0, 4, 0), 0)], touch=[(0, 1, 0.07, {"x": (-0.139, 0.139), "z": (-0.139, 0.139)})]),
    "Hausecke, zwei Geschosse": dict(parts=[(F, O, 0), (F, (0, 4, 0), 0), (F, (0, 8, 0), 0)] + corner(W, 0, 1, PW) + [(W, (0, 4, 2), 0), (W, (2, 4, 0), 1), (PW, (2, 4, 2), 0)]),
    "Hausecke ohne Pfosten": dict(parts=[(F, O, 0), (F, (0, 4, 0), 0)] + corner(W, 0, 1)),
    # railings
    "Gelaender | Gelaender": dict(parts=[(G, O, 0), (G, (4, 0, 0), 0)], touch=[(0, 1, 0.008, {"y": (0.03, 1.08)})], apart=[(0, 1, "x")]),
    "Gelaender | gewendetes Gelaender": dict(parts=[(G, O, 0), (G, (4, 0, 0), 2)], touch=[(0, 1, 0.008, {"y": (0.03, 1.08)})], apart=[(0, 1, "x")]),
    **{f"Gelaender ueber Eck {a}{b}{n}": dict(parts=corner(G, a, b, q)) for a in (0, 2) for b in (1, 3) for n, q in (("", None), (" mit Pfosten", PR), (" mit Eckteil", C))},
    "Gelaenderstoss mit Pfosten": dict(parts=[(G, O, 0), (G, (4, 0, 0), 0), (PR, (2, 0, 0), 0)]),
    "Pfosten und Eckteil im selben Knoten": dict(parts=corner(G, 0, 1, PR) + [(C, (2, 0, 2), 0)]),
    "Gelaender auf Plattenkante mit Pfosten": dict(parts=[(F, O, 0)] + corner(G, 0, 1, PR)),
    "Gelaender auf Dach ueber Wand": dict(parts=[(F, (0, 4, 0), 0)] + corner(W, 0, 1, PW) + [(G, (0, 4, 2), 0), (G, (2, 4, 0), 1), (PR, (2, 4, 2), 0)]),
    "Eckteil auf Wandpfosten": dict(parts=[(F, (0, 4, 0), 0), (PW, (2, 0, 2), 0), (C, (2, 4, 2), 0)]),
    # stairs and ramp
    "Treppe an Platte unten und oben": dict(parts=[(ST, O, 0), (F, (0, 0, -5), 0), (F, (0, 4, 5), 0)], apart=[(1, 0, "z"), (0, 2, "z")],
                                            edge=[(0, 1, ((-0.99, 0, -3), (0.99, 0, -3)), 0.0115), (0, 2, ((-0.87, 4, 3), (0.87, 4, 3)), 0.0115)],
                                            light=[((-0.87, 5, 3), (0.87, 5, 3), (0, -1, 0), 2)]),
    "Treppe auf Platten": dict(parts=[(ST, O, 0), (F, (1, 0, -1), 0), (F, (1, 0, 3), 0)]),
    "Treppe | Treppe": dict(parts=[(ST, O, 0), (ST, (2, 0, 0), 0)], apart=[(0, 1, "x")]),
    "Treppe neben Wand und Platte": dict(parts=[(ST, O, 0), (W, (1, 0, -1), 1), (F, (-3, 4, 1), 0)]),
    "Rampe an Platte unten und oben": dict(parts=[(RA, O, 0), (F, (0, 0, -6), 0), (F, (0, 4, 6), 0)], apart=[(1, 0, "z"), (0, 2, "z")],
                                           edge=[(0, 1, ((-1.85, 0, -4), (1.85, 0, -4)), 0.0115), (0, 2, ((-1.85, 4, 4), (1.85, 4, 4)), 0.0115)],
                                           light=[((-1.85, 5, 4), (1.85, 5, 4), (0, -1, 0), 2)]),
    "Rampe auf Platten": dict(parts=[(RA, O, 0), (F, (0, 0, -2), 0), (F, (0, 0, 2), 0)]),
    "Rampe | Rampe": dict(parts=[(RA, O, 0), (RA, (4, 0, 0), 0)], apart=[(0, 1, "x")]),
    "Rampe neben Wand": dict(parts=[(RA, O, 0), (W, (2, 0, -2), 1), (W, (2, 0, 2), 1)]),
}


def wall_like(title, X):
    """The cases of a part that stands in line with the wall: beside, over the corner, between plates, on another storey."""
    lights = [((2, 0.02, 1), (2, 3.97, 1), (0, 0, -1), 2)]
    under = 1.1 if X == V else 0.18                       # common face of its foot with the wall below
    span = {"z": (-0.15, 0.15), "x": (-2, 2)}
    return {
        f"{title} | Wand": dict(parts=[(X, O, 0), (W, (4, 0, 0), 0), (W, (-4, 0, 0), 2)], touch=[wall_touch(0, 1, 2), wall_touch(0, 2, -2)],
                                apart=[(0, 1, "x"), (2, 0, "x")], light=lights),
        f"{title} | gewendet": dict(parts=[(X, O, 0), (X, (4, 0, 0), 2)], touch=[wall_touch(0, 1, 2)], apart=[(0, 1, "x")], light=lights),
        f"{title} | {title}": dict(parts=[(X, O, 0), (X, (4, 0, 0), 0)], touch=[wall_touch(0, 1, 2)], apart=[(0, 1, "x")], light=lights),
        f"{title} | Tuerrahmen": dict(parts=[(X, O, 0), (D, (4, 0, 0), 0)], touch=[wall_touch(0, 1, 2)], apart=[(0, 1, "x")], light=lights),
        **{f"{title} ueber Eck {a}{b}{n}": dict(parts=[(X, (0, 0, 2), a), (W, (2, 0, 0), b)] + q)
           for a in (0, 2) for b in (1, 3) for n, q in (("", []), (" mit Pfosten", [(PW, (2, 0, 2), 0)]))},
        f"{title} ueber Eck mit {title}": dict(parts=corner(X, 0, 1)),
        f"{title} im Kreuz mit Pfosten": dict(parts=[(X, (0, 0, 2), 0), (W, (4, 0, 2), 2), (X, (2, 0, 0), 1), (W, (2, 0, 4), 3), (PW, (2, 0, 2), 0)]),
        f"{title}, Stoss mit Pfosten": dict(parts=[(X, O, 0), (W, (4, 0, 0), 0), (PW, (2, 0, 0), 0)]),
        f"{title} | Gelaender mit Pfosten": dict(parts=[(X, O, 0), (G, (4, 0, 0), 0), (PW, (2, 0, 0), 0)]),
        f"{title} | Gelaender": dict(parts=[(X, O, 0), (G, (4, 0, 0), 0)]),
        f"{title} zwischen Platten, Platten darueber": dict(parts=[(F, O, 0), (F, (0, 0, 4), 0), (X, (0, 0, 2), 0), (F, (0, 4, 0), 0), (F, (0, 4, 4), 0)],
                                                            edge=[(2, 3, ((-1.9, 4, 1.99), (1.9, 4, 1.99)), 0.012)], light=[((-1.9, 3.96, 3), (1.9, 3.96, 3), (0, 0, -1), 1.2)]),
        f"{title} auf Plattformkante": dict(parts=[(PL, O, 0), (X, (2, 0, 4), 2)]),
        f"{title} auf Wand": dict(parts=[(W, O, 0), (X, (0, 4, 0), 0)], touch=[(0, 1, under, span)]),
        f"{title} auf Wand, gewendet": dict(parts=[(W, O, 0), (X, (0, 4, 0), 2)]),
        f"Wand auf {title}": dict(parts=[(X, O, 0), (W, (0, 4, 0), 0)], touch=[(0, 1, 1.1, span)], light=[((-1.9, 3.985, 1), (1.9, 3.985, 1), (0, 0, -1), 2)]),
        f"{title} vor Rampe": dict(parts=[(X, (0, 0, -4), 2), (RA, O, 0), (F, (0, 0, -6), 0)]),
        f"{title} neben Rampe": dict(parts=[(RA, O, 0), (X, (2, 0, -2), 1), (X, (2, 0, 2), 1)]),
        f"{title} neben Treppe": dict(parts=[(ST, O, 0), (X, (1, 0, -1), 1)]),
        f"Gelaender auf Dach ueber {title}": dict(parts=[(F, (0, 4, 0), 0), (X, (0, 0, 2), 0), (G, (0, 4, 2), 0)]),
    }


CASES.update({**wall_like("Tor", T), **wall_like("Fenster", V)})
CASES["Tor | Fenster"] = dict(parts=[(T, O, 0), (V, (4, 0, 0), 0)], touch=[wall_touch(0, 1, 2)], apart=[(0, 1, "x")])

# the little house of the pictures: every part at least once
HOUSE = [(F, (x, 0, z), 0) for x in (-2, 2) for z in (-2, 2)] + [(PL, (0, 4, 0), 0)] + \
        [(D, (-2, 0, 4), 0), (W, (2, 0, 4), 0), (W, (-2, 0, -4), 2), (W, (2, 0, -4), 2), (W, (4, 0, 2), 1), (W, (4, 0, -2), 1), (W, (-4, 0, 2), 3), (W, (-4, 0, -2), 3)] + \
        [(PW, (x, 0, z), 0) for x in (-4, 0, 4) for z in (-4, 0, 4) if x or z] + \
        [(ST, (7, 0, 3), 3), (RA, (-2, 0, -8), 0), (F, (-2, 0, -14), 0)] + \
        [(F, (x, 0, z), 0) for x in (12, 16) for z in (2, -2)] + [(PL, (14, 0, -8), 0)] + \
        [(G, (-2, 4, 4), 0), (G, (2, 4, 4), 0), (G, (2, 4, -4), 2), (G, (4, 4, -2), 1), (G, (-4, 4, 2), 3), (G, (-4, 4, -2), 3)] + \
        [(PR, (-4, 4, 4), 0), (PR, (0, 4, 4), 0), (PR, (4, 4, 4), 0), (PR, (4, 4, -4), 0), (PR, (-4, 4, 0), 0), (C, (4, 4, 0), 0), (C, (0, 4, -4), 0), (C, (-4, 4, -4), 0)]
CASES["Haus"] = dict(parts=HOUSE)


# ------------------------------------------------------------------ the parts
class Shape:
    """Triangles of one part on three levels, Unity space."""

    def __init__(self, b, module, sources):
        self.name, self.module, self.levels = b.name, module, []
        self.allow = tuple(getattr(b.mod, "JOINT_ALLOW", ()))
        for parts in b.levels:
            pts, tris, src = [], [], []
            for p in parts:
                try:
                    o = p.obj
                    if b._proxy(o.name):
                        continue
                except ReferenceError:
                    continue
                me, base = o.data, len(pts)
                pts += [(q.x, q.z, q.y) for q in (o.matrix_world @ v.co for v in me.vertices)]
                layer = me.attributes.get("src")
                for f in me.polygons:
                    n = f.normal
                    v = [base + i for i in f.vertices]
                    for i in range(1, len(v) - 1):
                        tris.append((v[0], v[i], v[i + 1]))
                        src.append((layer.data[f.index].value if layer else 0, (n.x, n.z, n.y)))
            t = np.array(pts, float)[np.array(tris, int)]
            self.levels.append((t, np.array([s[1] for s in src], float), [f"{sources.line(s[0])} ({sources.text(s[0])})" for s in src]))
        h = hashlib.sha256()
        for t, _, _ in self.levels:
            h.update(np.round(t * 1e5).astype(np.int64).tobytes())
        self.hash = h.hexdigest()[:16]


def turn(v, quarters):
    x, y, z = v[..., 0], v[..., 1], v[..., 2]
    for _ in range(quarters % 4):
        x, z = z, -x
    return np.stack((x, y, z), -1)


class Placed:
    def __init__(self, shape, level, at, quarters):
        t, n, self.text = shape.levels[level]
        self.name, self.shape = shape.name, shape
        self.t, self.n = turn(t, quarters) + np.array(at, float), turn(n, quarters)
        self.lo, self.hi = self.t.min(1), self.t.max(1)
        self.box = self.lo.min(0), self.hi.max(0)
        self._tree = None

    @property
    def tree(self):
        if self._tree is None:
            self._tree = BVHTree.FromPolygons([tuple(p) for p in self.t.reshape(-1, 3)], [(i, i + 1, i + 2) for i in range(0, len(self.t) * 3, 3)], all_triangles=True)
        return self._tree


# ------------------------------------------------------------------ geometry
def clip(poly, tri):
    """2D polygon clipped by a triangle (either sense of rotation)."""
    a, b, c = tri
    s = 1 if (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]) > 0 else -1
    for p, q in ((a, b), (b, c), (c, a)):
        ex, ey = q[0] - p[0], q[1] - p[1]
        out = []
        for i in range(len(poly)):
            u, v = poly[i - 1], poly[i]
            du, dv = s * (ex * (u[1] - p[1]) - ey * (u[0] - p[0])), s * (ex * (v[1] - p[1]) - ey * (v[0] - p[0]))
            if du >= 0:
                out.append(u)
            if (du >= 0) != (dv >= 0):
                k = du / (du - dv)
                out.append((u[0] + (v[0] - u[0]) * k, u[1] + (v[1] - u[1]) * k))
        poly = out
        if len(poly) < 3:
            return []
    return poly


def overlaps(a, b, facing, band):
    """Pairs of triangles of a and b with normals along (facing > 0) or against (< 0) each other that cover each other when seen along the
    normal: (i, j, area, centre, polygon in space, heights of b over a at its corners)."""
    if np.any(a.box[0] > b.box[1] + band) or np.any(b.box[0] > a.box[1] + band):
        return
    ia = np.nonzero(np.all(a.lo <= b.box[1] + band, 1) & np.all(a.hi >= b.box[0] - band, 1))[0]
    ib = np.nonzero(np.all(b.lo <= a.box[1] + band, 1) & np.all(b.hi >= a.box[0] - band, 1))[0]
    if not len(ia) or not len(ib):
        return
    dots = a.n[ia] @ b.n[ib].T
    hit = dots >= facing if facing > 0 else dots <= facing
    for k in range(3):
        hit &= (a.lo[ia, k][:, None] <= b.hi[ib, k][None] + band) & (a.hi[ia, k][:, None] >= b.lo[ib, k][None] - band)
    for x, y in zip(*np.nonzero(hit)):
        i, j = ia[x], ib[y]
        n, o = a.n[i], a.t[i][0]
        u = np.cross(n, (1.0, 0, 0) if abs(n[0]) < 0.7 else (0, 1.0, 0))
        u /= np.linalg.norm(u)
        w = np.cross(n, u)
        pa = [((q - o) @ u, (q - o) @ w) for q in a.t[i]]
        pb = [((q - o) @ u, (q - o) @ w) for q in b.t[j]]
        poly = clip(pa, pb)
        if not poly:
            continue
        area = abs(sum(poly[k - 1][0] * poly[k][1] - poly[k][0] * poly[k - 1][1] for k in range(len(poly)))) / 2
        if area < AREA:
            continue
        m, d = b.n[j], b.t[j][0] - o
        heights = [(d @ m - (p[0] * (u @ m) + p[1] * (w @ m))) / (n @ m) for p in poly]
        space = [o + u * p[0] + w * p[1] for p in poly]
        yield i, j, area, sum(space) / len(space), space, heights


def seen(tree, p, n, lift):
    free = 0
    p, n = Vector(p), Vector(n)
    for d in DIRS:
        if d.dot(n) > 0.12 and tree.ray_cast(p + n * lift, d)[0] is None:
            free += 1
            if free >= 2:
                return True
    return False


# ------------------------------------------------------------------ one case
def look(case, shapes, level):
    placed = [Placed(shapes[n], level, at, q) for n, at, q in case["parts"]]
    pts = np.concatenate([p.t.reshape(-1, 3) for p in placed])
    tree = BVHTree.FromPolygons([tuple(p) for p in pts], [(i, i + 1, i + 2) for i in range(0, len(pts), 3)], all_triangles=True)
    found = []

    def note(kind, i, j, place, size, text, ta=None, tb=None):
        found.append({"kind": kind, "parts": [placed[i].name, placed[j].name], "at": [round(float(c), 4) for c in place], "size": size, "text": text,
                      "lines": [placed[i].text[ta] if ta is not None else "", placed[j].text[tb] if tb is not None else ""]})
    for i in range(len(placed)):
        for j in range(i + 1, len(placed)):
            a, b = placed[i], placed[j]
            for ta, tb, area, centre, space, heights in overlaps(a, b, A.GRAZE, NEAR):
                far, near = max(heights), min(heights)
                if max(abs(far), abs(near)) < NEAR:
                    kind = "zfight" if max(abs(far), abs(near)) < A.COINCIDENT else "near"
                    places = [centre]
                elif far > 0 > near:
                    kind = "graze"
                    places = [p for p, h in zip(space, heights) if abs(h) < NEAR]           # the cut runs between the corners
                    for k in range(len(space)):
                        h0, h1 = heights[k - 1], heights[k]
                        if h0 * h1 < 0:
                            places.append(space[k - 1] + (space[k] - space[k - 1]) * (h0 / (h0 - h1)))
                    places = [sum(places) / len(places)] if places else [centre]
                else:
                    continue
                if any(seen(tree, p, a.n[ta], 2.2 * NEAR) for p in places):
                    note(kind, i, j, places[0], area, f"{area * 1e4:.2f} cm2", ta, tb)
    for i, j, axis in case.get("apart", ()):
        k = "xyz".index(axis)
        over = placed[i].box[1][k] - placed[j].box[0][k]
        if over > 1e-4:
            note("proud", i, j, (placed[i].box[1] + placed[j].box[0]) / 2, over, f"{over * 1000:.2f} mm over the module line on {axis}")
    for i, j, least, reach in case.get("touch", ()) if level < 2 else ():
        area, lo, hi = 0.0, np.full(3, 1e9), np.full(3, -1e9)
        for _, _, part, _, space, heights in overlaps(placed[i], placed[j], -0.98, 0.00015):
            if max(abs(h) for h in heights) < 0.00015:
                area += part
                lo, hi = np.minimum(lo, np.min(space, 0)), np.maximum(hi, np.max(space, 0))
        if area < least * (1 if level == 0 else 0.6):
            note("gap", i, j, (0, 0, 0), least - area, f"common face {area:.4f} m2, {least:.4f} needed")
        elif level == 0:
            for axis, (a, b) in reach.items():
                k = "xyz".index(axis)
                if lo[k] > a + 0.002 or hi[k] < b - 0.002:
                    note("gap", i, j, (lo + hi) / 2, 0, f"common face reaches {axis} {lo[k]:.4f}..{hi[k]:.4f}, needed {a}..{b}")
    for i, j, (p, q), most in case.get("edge", ()) if level < 2 else ():
        for step in range(21):
            at = Vector(p).lerp(Vector(q), step / 20)
            for k in (i, j):
                _, _, _, dist = placed[k].tree.find_nearest(at)
                if dist > most:
                    note("gap", i, j, at, dist, f"{placed[k].name} is {dist * 1000:.1f} mm away from the seam, at most {most * 1000:.1f}")
    for p, q, d, length in case.get("light", ()) if level < 2 else ():
        d = Vector(d)
        along = (Vector(q) - Vector(p)).normalized()
        cross = along.cross(d).normalized()
        for step in range(161):
            for off in (-0.0004, 0.0004):
                at = Vector(p).lerp(Vector(q), step / 160) + cross * off
                if tree.ray_cast(at, d, length)[0] is None:
                    note("gap", 0, min(1, len(placed) - 1), at, 0, "light passes through the seam")
    return found


# ------------------------------------------------------------------ all cases
class Exceptions:
    """JOINT_ALLOW of all modules; entries are checked like those of mesh_audit.Allow."""

    def __init__(self, shapes):
        self.entries, self.used, self.wrong = [], {}, []
        for s in shapes.values():
            for e in s.allow:
                if len(e) != 6 or e[0] not in KINDS or not isinstance(e[5], str) or len(e[5].strip()) < 12 or s.name not in (e[1], e[2]) or "*" in (e[1], e[2]):
                    self.wrong.append(f"{s.module}: {e[:3]} needs (kind, part, other, where, radius, reason), one of the two parts is {s.name}, no wildcard")
                else:
                    self.entries.append(tuple(e))

    def covers(self, f):
        for i, (kind, a, b, where, radius, _) in enumerate(self.entries):
            if kind == f["kind"] and sorted((a, b)) == sorted(f["parts"]) and (where is None or (Vector(where) - Vector(f["at"])).length <= radius):
                self.used[i] = self.used.get(i, 0) + 1
                return True
        return False


def run(shapes, folder, only=None):
    """Checks every case; writes Fugen.txt and Fugen.json into `folder` and returns the report (report["defects"] == 0 = clean)."""
    os.makedirs(folder, exist_ok=True)
    allow = Exceptions(shapes)
    rows, lines, defects = [], [], 0
    lines.append(f"joints: zfight < {A.COINCIDENT * 1000:.1f} mm, near < {NEAR * 1000:.1f} mm, overlap from {AREA * 1e6:.0f} mm2")
    lines.append(f"{'case':48s} level  parts  " + "  ".join(f"{k:>6s}" for k in KINDS) + "  allowed")
    details = []
    for title, case in CASES.items():
        if only and only not in title:
            continue
        for level in range(3):
            open_, spared = [], 0
            for f in look(case, shapes, level):
                if allow.covers(f):
                    spared += 1
                else:
                    open_.append(f)
            count = {k: sum(f["kind"] == k for f in open_) for k in KINDS}
            defects += len(open_)
            rows.append({"case": title, "level": level, "parts": len(case["parts"]), **count, "allowed": spared, "findings": open_[:200]})
            lines.append(f"{title:48s} L{level}    {len(case['parts']):5d}  " + "  ".join(f"{count[k]:6d}" for k in KINDS) + f"  {spared:7d}")
            for f in sorted(open_, key=lambda f: -f["size"]):
                details.append(f"L{level} {title}: {f['kind']} {f['parts'][0]} {f['lines'][0]} x {f['parts'][1]} {f['lines'][1]} at {tuple(f['at'])}: {f['text']}")
    defects += len(allow.wrong)
    notes = [f"DECLARATION {w}" for w in allow.wrong] + [f"note: JOINT_ALLOW {e[:3]} covers nothing, remove it if it is outdated" for i, e in enumerate(allow.entries) if i not in allow.used]
    report = {"defects": defects, "parts": {n: s.hash for n, s in shapes.items()}, "cases": rows, "notes": notes}
    with open(os.path.join(folder, "Fugen.txt"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines + [""] + details + notes) + f"\n{defects} open findings\n")
    with open(os.path.join(folder, "Fugen.json"), "w", encoding="utf-8") as fh:
        json.dump(report, fh, indent=1, ensure_ascii=False)
        fh.write("\n")
    for text in lines + details[:40] + notes:
        print("[fugen]", text)
    print(f"[fugen] {len(rows) // 3} cases on 3 levels: {defects} open findings -> {os.path.join(folder, 'Fugen.txt')}")
    return report
