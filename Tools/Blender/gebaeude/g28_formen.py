"""Shapes shared by the two game tables g28_airhockey and g29_tischkicker (on top of gebaeude_kit and the pen of g04_formen).

The game moves puck, mallets, ball and rods itself, by the rules of the game and not by a signal of BuildingRig. They are therefore
plain parts (r.part) without a row in the motion table, manifest_to_cs.py has nothing to say about them; AUDIT_MOVES of the modules names
their ways, so the audit moves them all the same.

What a table needs that a building does not: small round things looked at from 1 m (turn() takes the number of sides, the kit gives a
4 cm puck six), a playing surface whose shade does not come from its hidden rim (sheet() has points of its own just inside the rim) and
printed marks (their top IS the height of the playing surface, the plate lies PRINT below: puck and ball rest on the print).

Side A is orange, side B is blue, on both tables. The game draws Building_* with the worn finish, whose colour table repaints the painted
and metal classes (Art/IndustrialPalette: grey and white become steel, blue fades, the player's palette decides). Whatever tells the sides
apart or belongs to the game carries a class the table leaves alone: JOINT for plastic and print, CRYSTAL for the enamel of the pieces.
"""
import math

import gebaeude_kit as G
import g04_formen as F4
from g04_formen import K, X, Y, Z, axis_frame, bone_frame, cut_rect, hexc  # noqa: F401
from mathutils import Matrix, Vector

K.PALETTE.update({
    "mint": (hexc("#4FC9A0"), K.PAINTED),
    # plastic and print: dull, keeps its colour in the game
    "side_a": (hexc("#F2761B"), K.JOINT),
    "side_a_dark": (hexc("#C95A12"), K.JOINT),
    "side_b": (hexc("#1FA3DC"), K.JOINT),
    "side_b_dark": (hexc("#16749E"), K.JOINT),
    "ice": (hexc("#EDF2F0"), K.JOINT),
    "ice_dot": (hexc("#93A5A8"), K.JOINT),
    "ice_red": (hexc("#CF4330"), K.JOINT),
    "pitch": (hexc("#4C9C5C"), K.JOINT),
    "chalk": (hexc("#F6F4EA"), K.JOINT),
    # enamel of the playing pieces: glossy, without the dents of the worn finish
    "enamel_a": (hexc("#F2761B"), K.CRYSTAL),
    "enamel_a_dark": (hexc("#C95A12"), K.CRYSTAL),
    "enamel_b": (hexc("#1FA3DC"), K.CRYSTAL),
    "enamel_b_dark": (hexc("#16749E"), K.CRYSTAL),
    "enamel_white": (hexc("#F6F4EA"), K.CRYSTAL),
    "enamel_dark": (hexc("#2B2F35"), K.CRYSTAL),
    "enamel_yellow": (hexc("#F7C531"), K.CRYSTAL),
    "enamel_face": (hexc("#F2D3AE"), K.CRYSTAL),
})
PRINT = 0.002                       # how far the marks stand proud of the plate
SIDES = {"A": ("side_a", "side_a_dark", 1), "B": ("side_b", "side_b_dark", -1)}


class Form(F4.Form):
    def sub(self, m):
        return Form(self.p, self.m @ m, self.inside)

    def raw(self, verts, faces, color, lv=None):
        self.put((verts, faces), self.m, color, lv=lv)

    def turn_(self, c, axis, profile, color, sides, lv=None):
        """Closed body of revolution from (radius, distance) rows with exactly `sides` = (level 0, 1, 2) sides."""
        prof = list(profile)
        if prof[0][0] > 1e-6:
            prof.insert(0, (0, prof[0][1]))
        if prof[-1][0] > 1e-6:
            prof.append((0, prof[-1][1]))
        self.put(K.geo_lathe_z(prof, sides[self.lod]), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def ball(self, c, r, color, sides=(14, 8, 6), rows=(8, 5, 3), lv=2):
        n = rows[self.lod]
        prof = [(0, -r)] + [(r * math.sin(math.pi * i / n), -r * math.cos(math.pi * i / n)) for i in range(1, n)] + [(0, r)]
        self.turn_(c, Y, prof, color, sides, lv)

    def sheet(self, u, v, top, foot, nu, nv, color, margin=0.05, lv=2):
        """Playing surface: plate with a skirt down to `foot` (open there), a grid on top whose outer row of points stands `margin`
        inside the rim, so the shade of the rim stays at the rim."""
        def steps(a, b, n):
            if self.lod == 2:
                return [a, a + margin * 2, b - margin * 2, b]
            n = n if self.lod == 0 else max(2, n // 2)
            return [a] + [a + margin + (b - a - 2 * margin) * i / n for i in range(n + 1)] + [b]
        us, vs = steps(*u, nu), steps(*v, nv)
        m = len(us)
        verts = [(x, top, z) for z in vs for x in us]
        faces = [(j * m + i, j * m + i + 1, (j + 1) * m + i + 1, (j + 1) * m + i) for j in range(len(vs) - 1) for i in range(m - 1)]
        rim = [i for i in range(m)] + [j * m + m - 1 for j in range(1, len(vs))] + [(len(vs) - 1) * m + i for i in range(m - 2, -1, -1)] + \
              [j * m for j in range(len(vs) - 2, 0, -1)]
        base = len(verts)
        verts += [(verts[i][0], foot, verts[i][2]) for i in rim]
        n = len(rim)
        faces += [(rim[i], rim[(i + 1) % n], base + (i + 1) % n, base + i) for i in range(n)]
        self.raw(verts, faces, color, lv)

    def arc(self, c, r0, r1, a0, a1, y0, y1, color, n, lv=1):
        """Flat printed ring or bow round c = (x, z) between two angles (degrees from +x towards +z); r0 = 0 makes a disc or a sector."""
        n = max(4, n // (1, 2, 4)[self.lod])
        whole = abs(a1 - a0) >= 360
        angles = [math.radians(a0 + (a1 - a0) * i / n) for i in range(n if whole else n + 1)]
        outer = [(c[0] + r1 * math.cos(a), c[1] + r1 * math.sin(a)) for a in angles]
        f = F4.plan(self.p)
        if r0 <= 0:
            f.plate(outer, y0, y1, color, lv=lv)
        elif whole:
            f.band(outer, [(c[0] + r0 * math.cos(a), c[1] + r0 * math.sin(a)) for a in angles], y0, y1, color, lv=lv)
        else:
            f.plate(outer + [(c[0] + r0 * math.cos(a), c[1] + r0 * math.sin(a)) for a in angles[::-1]], y0, y1, color, lv=lv)

    def block(self, poly, y0, y1, color, chamfer=0.0, lv=2, foot=0.0, cuts=()):
        """Upright block over the convex outline poly (x, z); chamfer of the upper (foot: lower) edge, drawn and not left to the size limit.
        cuts = heights with a row of points of their own: a wall whose rims are hidden takes its shade from there."""
        k = chamfer if self.lod == 0 else 0.0
        rows = [(poly, y0)] if not foot or self.lod else [(inset(poly, foot), y0), (poly, y0 + foot)]
        rows += [(poly, y) for y in cuts if self.lod < 2]
        rows += [(poly, y1 - k), (inset(poly, k), y1)] if k else [(poly, y1)]
        self.loft([[(x, y, z) for x, z in q] for q, y in rows], color, lv=lv)

    def intake(self, u, v, w, count, bar=0.02, color="steel_deep", frame="graphite", lv=0):
        """Small louvre: frame on the surface w, dark back, slanted blades whose ends lie inside the frame."""
        d = 0.022
        self.frame(u, v, (w - 0.006, w + d), bar, frame, lv=1)
        self.span((u[0] + bar * 0.3, u[1] - bar * 0.3), (v[0] + bar * 0.3, v[1] - bar * 0.3), (w - 0.01, w + 0.003), "graphite_dark", lv=1)
        step = (v[1] - v[0] - 2 * bar) / count
        for i in range(count):
            self.box(((u[0] + u[1]) / 2, v[0] + bar + step * (i + 0.5), w + 0.011), (u[1] - u[0] - bar, 0.004, 0.016), color, (35, 0, 0), lv=lv)

    def pipe_(self, points, r, color, bend, n, lv=0):
        """Bent hose through the points, both ends closed."""
        if self.lod <= lv:
            path = G.rounded_path([tuple(self.at(q)) for q in points], bend, 4 if self.lod == 0 else 1)
            self.p.add(K.geo_sweep(path, K.circle(r, n if self.lod == 0 else 5)), None, color, keep=True)

    def slab(self, x, y, z, color, chamfer=0.0, lv=2, foot=0.0, cuts=()):
        self.block([(x[0], z[0]), (x[1], z[0]), (x[1], z[1]), (x[0], z[1])], y[0], y[1], color, chamfer, lv, foot, cuts)


def inset(poly, d):
    """Convex outline moved inwards by d (either sense of rotation)."""
    n = len(poly)
    area = sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n))
    s = 1 if area > 0 else -1
    lines, out = [], []
    for i in range(n):
        (ax, ay), (bx, by) = poly[i], poly[(i + 1) % n]
        dx, dy = bx - ax, by - ay
        length = math.hypot(dx, dy)
        nx, ny = -dy / length * s, dx / length * s
        lines.append((nx, ny, nx * ax + ny * ay + d))
    for i in range(n):
        (a, b, c), (e, f, g) = lines[i - 1], lines[i]
        det = a * f - b * e
        out.append(((c * f - b * g) / det, (a * g - c * e) / det))
    return out


def pen(part):
    return Form(part)


def side(part, x=0.0, s=1):
    """Looking at a wall with the normal s * x: u = z, v = y, w = outward."""
    return Form(part, bone_frame((x, 0, 0), Z, Y, (s, 0, 0)))


def front(part, z=0.0, s=1):
    """Looking at a wall with the normal s * z: u = x, v = y, w = outward."""
    return Form(part, bone_frame((0, 0, z), X, Y, (0, 0, s)))


# ------------------------------------------------------------------ units
def leg(p, x, z, top, half, collar, brace=None):
    """Heavy square leg on a foot plate; `collar` = colour of the side it stands on."""
    p.slab((x - half, x + half), (0.03 if p.lod < 2 else 0.0, top), (z - half, z + half), "graphite", lv=2)
    p.slab((x - half - 0.035, x + half + 0.035), (0.0, 0.032), (z - half - 0.035, z + half + 0.035), "steel_deep", 0.008, lv=1)
    p.slab((x - half - 0.007, x + half + 0.007), (0.075, 0.135), (z - half - 0.007, z + half + 0.007), collar, 0.006, lv=1, foot=0.006)
    p.slab((x - half - 0.012, x + half + 0.012), (top - 0.07, top - 0.006), (z - half - 0.012, z + half + 0.012), "steel_mid", 0.0, lv=1, foot=0.01)
    for a in (-1, 1):
        for b in (-1, 1):
            p.screw((x + a * (half + 0.018), 0.032, z + b * (half + 0.018)), Y, 0.0095)
    if p.lod == 0:                                              # reinforcing plate with rivets on both outer faces
        for f, u in ((side(p.p, x + math.copysign(half, x), math.copysign(1, x)), z), (front(p.p, z + math.copysign(half, z), math.copysign(1, z)), x)):
            f.span((u - half * 0.62, u + half * 0.62), (0.19, top - 0.12), (-0.004, 0.006), "steel_deep")
            for v in (0.215, top - 0.145):
                f.screw((u - half * 0.36, v, 0.006), Z, 0.007, "steel_light")
                f.screw((u + half * 0.36, v, 0.006), Z, 0.007, "steel_light")
