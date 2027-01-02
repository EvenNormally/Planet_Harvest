"""Planet Harvest · station kit (Blender 5.x, headless), a layer on Tools/Blender/gebaeude/gebaeude_kit.py.

Same conventions as the grid buildings: Unity space in the scripts, three levels of detail in ONE FBX ("<Part>__L1", "__L2" below
the part), vertex colours "Col" with the baked occlusion in alpha, UV sets "UVMap" and "Surface", at most two slots per part
(PH_finish, PH_glow_light), "COL_Box_*" collider proxies on level 0, anchors as empties, every moving part an object of its own
with rest rotation identity and its origin on the joint. The FBX rules of Editor/RobotModelImport and BuildingModelImport fit.

What is different here
  * Pen         detail limits for a 96 m model that is also walked through, room frames, wall frames, curved hull plates, plates
                with a hole of any outline, lettering; quiet walls: no rivets, and indoors no bolts, grips and letters below the sizes
                of LEAST (the game draws an ink line round every step);
  * anchors     carry a direction: +z of the empty looks along `forward` (into the room), +y is up. The manifest lists point,
                forward and the Unity quaternion;
  * one skin    every part is fused before it is painted (../common/mesh_fuse.py): shapes that are sunk into each other become one
                closed surface without hidden halves. Doors, frames and passages are drawn as single bodies from the start
                (Pen.relief, Pen.portal);
  * moving(...) any name for the signal; the axis is that of the part (= the model's, all rest rotations are identity);
  * check()     station contract: st_contract.json, free floor, door openings, a walk over the colliders from the arrival node to
                every anchor, no way out;
  * pictures    space, sun, planet and lamps in every room instead of the green field.
"""
import json
import math
import os
import random
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
KITS = os.path.dirname(HERE)
for folder in ("common", "pumpen", "gebaeude"):
    sys.path.insert(0, os.path.join(KITS, folder))

import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Quaternion, Vector  # noqa: E402
from mathutils.geometry import delaunay_2d_cdt  # noqa: E402

import gebaeude_audit  # noqa: E402
import gebaeude_kit as G  # noqa: E402
import mesh_audit as A  # noqa: E402
import mesh_clean  # noqa: E402
import mesh_fuse  # noqa: E402
import station_layout as L  # noqa: E402

K, P, X, Y, Z = G.K, G.P, G.X, G.Y, G.Z
trs, axis_frame, hexc, bone_frame, rounded_path = G.trs, G.axis_frame, G.hexc, G.bone_frame, G.rounded_path
CATEGORY = "Station"
CONTRACT = os.path.join(HERE, "st_contract.json")

# findings name the files of this kit (this Blender process only)
G.SRC.modules = re.compile(r"^sta_\w+\.py$")
G.SRC.helpers = re.compile(r"^station_kit\.py$")

# Surface classes of the station (UV set "Surface", x = class + 1): they choose the tiling detail texture in the game's shader.
# 0-6 and 10 belong to werkzeug_kit. Whether a face lights up does not depend on the class but on the key: glow_* -> PH_glow_light.
ST_PANEL, ST_FLOOR, ST_FABRIC, ST_SOLAR, ST_FOIL, ST_SCREEN, ST_HAZARD, ST_PLAN, ST_CURVES, ST_DIALS, ST_DOOR = range(13, 24)
PREVIEW = {ST_PANEL: K.PAINTED, ST_FLOOR: K.PAINTED, ST_FABRIC: K.PAINTED, ST_SOLAR: K.PAINTED, ST_FOIL: K.METAL, ST_SCREEN: K.PAINTED, ST_HAZARD: K.PAINTED,
           ST_PLAN: K.PAINTED, ST_CURVES: K.PAINTED, ST_DIALS: K.PAINTED, ST_DOOR: K.PAINTED}    # class the pictures treat them as

# The station's own colours. In the game they are the plain vertex colour under the station finish (Resources/FieldFinishStation):
# white stays white, with ink lines, a quarter of the wear of the ground equipment and the dark steel skeleton (st_frame) in sight.
K.PALETTE.update({
    "st_white": (hexc("#F5F6F4"), ST_PANEL),
    "st_shell": (hexc("#E4E7E8"), ST_PANEL),
    "st_shade": (hexc("#C4C9CD"), ST_PANEL),
    "st_seam": (hexc("#8E959C"), K.PAINTED),
    "st_door": (hexc("#F1F3F2"), ST_DOOR),           # leaves of the sliding doors: a drawing of their own (rubbed paint, flush bolts, stencils)
    "st_door_rim": (hexc("#C9CED2"), ST_DOOR),
    "st_floor": (hexc("#9AA0A6"), ST_FLOOR),
    "st_floor_light": (hexc("#AEB4B9"), ST_FLOOR),
    "st_floor_dark": (hexc("#6C737A"), ST_FLOOR),
    "st_dark": (hexc("#484E56"), K.PAINTED),
    "st_black": (hexc("#22262B"), K.PAINTED),
    "st_metal": (hexc("#B9BFC5"), K.METAL),
    "st_foil": (hexc("#D8A33C"), ST_FOIL),
    "st_foil_dark": (hexc("#AE7B26"), ST_FOIL),
    "st_solar": (hexc("#16245A"), ST_SOLAR),
    "st_solar_dark": (hexc("#101A44"), ST_SOLAR),
    "st_solar_line": (hexc("#93A0BC"), ST_SOLAR),
    "st_frame": (hexc("#3A3F46"), K.PAINTED),        # steel skeleton: ribs, plinths, door frames, necks, struts
    "st_band": (hexc("#A8482A"), K.PAINTED),         # rust orange edge bands and module rings
    "st_petrol": (hexc("#3F7774"), K.PAINTED),       # second colour of the company
    "st_hazard": (hexc("#D9A62E"), ST_HAZARD),       # warning stripes: the game's texture lays the black bars on it
    "st_orange": (hexc("#F2761B"), K.PAINTED),
    "st_red": (hexc("#CF2A1E"), K.PAINTED),          # only the switch of the cupola shutters
    "st_mint": (hexc("#58AD9B"), K.PAINTED),          # small marks: between the light of the lamps and the petrol of the company
    "st_cloth": (hexc("#DADCD8"), ST_FABRIC),
    "st_cloth_dark": (hexc("#7D848C"), ST_FABRIC),
    "st_cloth_petrol": (hexc("#3F7774"), ST_FABRIC),
    "st_screen": (hexc("#0F222A"), ST_SCREEN),
    "glow_panel": (hexc("#F4FAFF"), K.CRYSTAL),
    "glow_lamp": (hexc("#FFFFFF"), K.CRYSTAL),
    "glow_mint": (hexc("#7CF0CB"), K.CRYSTAL),
    "glow_orange": (hexc("#FF9A3C"), K.CRYSTAL),
    "glow_screen": (hexc("#58D6D8"), ST_SCREEN),
    "glow_plan": (hexc("#6FE3D2"), ST_PLAN),         # lit screens with a picture of the game's texture on them
    "glow_curves": (hexc("#7FE0A8"), ST_CURVES),
    "glow_dials": (hexc("#F2B25A"), ST_DIALS),
    "glow_warm": (hexc("#FFD9A0"), K.CRYSTAL),       # lamps of the quarters
    "st_soot": (hexc("#2B2926"), K.PAINTED),         # nozzles and what they blacken
})

# Smallest (largest extent, middle extent) that a shape without an explicit level keeps on level 1 and 2.
KEEP = {1: (0.7, 0.10), 2: (2.4, 0.5)}
KEEP_INSIDE = {1: (1.0, 0.30)}
# Smallest detail inside the rooms: radius of a bolt, radius of a bar that stays a grab rail (thinner ones are flat grips), height of letters.
LEAST = {"screw": 0.02, "handle": 0.015, "text": 0.10}


class Pen(G.Pen):
    """Pen of the buildings with the limits of the station. `inside` shapes are never on level 2 (nobody sees them from there)."""

    def sub(self, m):
        return Pen(self.p, self.m @ m, self.inside)

    def move(self, u=0.0, v=0.0, w=0.0, rot=(0, 0, 0)):
        return self.sub(trs((u, v, w), rot))

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        if self.lod:
            if self.inside and self.lod == 2:
                return
            if lv is None:
                pts = [m @ Vector(v) for v in geo[0]] if m is not None else [Vector(v) for v in geo[0]]
                ext = sorted((max(q[i] for q in pts) - min(q[i] for q in pts) for i in range(3)), reverse=True)
                least = (KEEP_INSIDE if self.inside else KEEP)[self.lod]
                lv = self.lod if ext[0] >= least[0] and ext[1] >= least[1] else -1
            bevel = 0.0
        super().put(geo, m, color, bevel, angle, seg, 2 if lv is None else lv)

    # ---- curved hull: angles in degrees round the local z axis, 0 = +x, 90 = +y
    def sector(self, profile, a0, a1, color, n=2, bevel=0.0, lv=None):
        """Slice of a turned ring; profile = closed outline of (radius, z)."""
        n = n if not self.lod else max(1, n // 2)
        c = len(profile)
        verts, faces = [], []
        for i in range(n + 1):
            a = math.radians(a0 + (a1 - a0) * i / n)
            verts += [(r * math.cos(a), r * math.sin(a), h) for r, h in profile]
        for i in range(n):
            faces += [(i * c + k, i * c + (k + 1) % c, (i + 1) * c + (k + 1) % c, (i + 1) * c + k) for k in range(c)]
        faces += [tuple(range(c))[::-1], tuple(range(n * c, (n + 1) * c))]
        self.put((verts, faces), self.m, color, bevel, 50.0, 1, lv)

    def turned(self, profile, color, n=48, closed=False, lv=None):
        """Turned body round the local z axis; closed = the profile is the outline of a ring."""
        n = max(8, int(n * (1, 0.625, 0.375)[self.lod]))
        self.put(K.geo_lathe_z(profile, n, closed=closed), self.m, color, lv=lv)

    def hoop(self, c, axis, r_in, r_out, z0, z1, color, n=36, chamfer=0.0, lv=None):
        """Ring as Pen.ring, but with all the segments asked for (window frames are looked at from half a metre)."""
        e = 0.0 if self.lod else chamfer
        prof = [(r_out, z0), (r_out, z1 - e), (r_out - e, z1), (r_in, z1), (r_in, z0)] if e else [(r_out, z0), (r_out, z1), (r_in, z1), (r_in, z0)]
        self.put(K.geo_lathe_z(prof, n if self.lod == 0 else n // 2, closed=True), self.m @ axis_frame(c, axis), color, lv=lv)

    def louvre(self, u, v, w, count, color="st_seam", frame="st_shade", back="st_black", lv=0):
        """Vent: one plate with a few broad slots along its longer side, at most three whatever `count` says; w = (foot, front)."""
        self.span(u, v, (w[0], w[1] - 0.004), frame, 0.0, lv=lv)
        upright = v[1] - v[0] > u[1] - u[0]
        long, short = (v, u) if upright else (u, v)
        across = short[1] - short[0]
        n = min(count, 3, max(1, round(across / 0.09)))
        for i in range(n):
            m, t = short[0] + across * (i + 1) / (n + 1), across * 0.18 / n
            slot = (long[0] + 0.03, long[1] - 0.03), (m - t, m + t)
            self.span(*(slot[::-1] if upright else slot), (w[1] - 0.010, w[1]), color, 0.0, lv=lv)

    # ---- plates
    def panel(self, u, v, w, color, cut=0.0, corners="abcd", bevel=0.02, seg=1, lv=None, gap=0.008, rivets=False):
        """Cladding panel with a fine joint around it. `rivets` draws nothing here: the game's material has them."""
        super().panel(u, v, w, color, cut, corners, bevel, seg, lv, gap, False)

    def pierced(self, outer, centre, hole, w0, w1, color, n=24, lv=None, bevel=0.0):
        """Convex plate (outline u, v counter-clockwise) with a hole round `centre`: a radius or a convex outline. One closed body."""
        cu, cv = centre
        full = 2 * math.pi

        def corners(poly):
            return [math.atan2(v - cv, u - cu) % full for u, v in poly]

        def reach(poly, a):
            c, s = math.cos(a), math.sin(a)
            best = 1e9
            for (x0, y0), (x1, y1) in zip(poly, poly[1:] + poly[:1]):
                ex, ey = x1 - x0, y1 - y0
                d = c * ey - s * ex
                if abs(d) > 1e-9:
                    t = ((x0 - cu) * ey - (y0 - cv) * ex) / d
                    q = ((x0 - cu) * s - (y0 - cv) * c) / d
                    if t > 0 and -1e-6 <= q <= 1 + 1e-6:
                        best = min(best, t)
            return best
        outer = [tuple(q) for q in outer]
        angles = corners(outer)
        if isinstance(hole, (int, float)):
            n = {0: n, 1: max(12, n // 2), 2: 12}[self.lod]
            step = full / n
            angles += [a for a in (step * (k + 0.5) for k in range(n)) if all(abs((a - b + math.pi) % full - math.pi) > step * 0.3 for b in angles)]
        else:
            hole = [tuple(q) for q in hole]
            angles += [a for a in corners(hole) if all(abs((a - b + math.pi) % full - math.pi) > 1e-4 for b in angles)]
        angles.sort()
        n = len(angles)
        rim = [hole if isinstance(hole, (int, float)) else reach(hole, a) for a in angles]
        rim = [(cu + r * math.cos(a), cv + r * math.sin(a)) for r, a in zip(rim, angles)]
        edge = [(cu + reach(outer, a) * math.cos(a), cv + reach(outer, a) * math.sin(a)) for a in angles]
        verts = [(u, v, w0) for u, v in rim + edge] + [(u, v, w1) for u, v in rim + edge]
        m, faces = 2 * n, []
        for k in range(n):
            j = (k + 1) % n
            faces += [(k, j, n + j, n + k), (m + k, m + n + k, m + n + j, m + j), (k, m + k, m + j, j), (n + k, n + j, m + n + j, m + n + k)]
        self.put((verts, faces), self.m, color, bevel, 40.0, 1, lv)

    def beam_box(self, a, b, thick, color, lv=None):
        """Square bar from a to b."""
        a, b = Vector(a), Vector(b)
        self.put(K.geo_box(), self.m @ axis_frame(a, b - a) @ trs((0, 0, (b - a).length / 2), (0, 0, 0), (thick, thick, (b - a).length)), color, 0.0, lv=lv)

    def tile(self, u, v, w, color, gap=0.008, bevel=0.008, lv=None):
        self.span((u[0] + gap, u[1] - gap), (v[0] + gap, v[1] - gap), w, color, bevel, lv=lv)

    def plate_side(self, poly, x0, x1, color, bevel=0.0, lv=None):
        """Outline (z, y) stretched along x from x0 to x1: profiles of desks, canopies, brackets."""
        self.put(K.geo_prism(poly, x0, x1), self.m @ bone_frame((0, 0, 0), Z, Y, X), color, min(bevel, abs(x1 - x0) * 0.35), 33.0, 1, lv)

    def plate_top(self, poly, y0, y1, color, bevel=0.0, lv=None):
        """Outline (x, z) stretched along y: table tops, floor marks."""
        self.put(K.geo_prism(poly, y0, y1), self.m @ bone_frame((0, 0, 0), X, Z, Y), color, min(bevel, abs(y1 - y0) * 0.35), 33.0, 1, lv)

    # ---- single bodies with several colours
    def solid(self, verts, faces, colors):
        """One closed body whose faces may differ in colour: faces[i] in colors[i]."""
        if self.inside and self.lod == 2:
            return
        m = self.m
        with mesh_clean.Scratch(self.p, G.SRC):
            bm = self.p.bm
            new = [bm.verts.new(K.B(m @ Vector(v))) for v in verts]
            made = []
            for f, color in zip(faces, colors):
                g = bm.faces.new([new[i] for i in f])
                g.material_index, g.smooth = self.p._slot(color), True
                made.append(g)
            bmesh.ops.recalc_face_normals(bm, faces=made)

    def relief(self, outline, half, rim, fields, color, back=None):
        """Plate modelled from both sides as ONE body. outline = (x, y) counter-clockwise; half = half its thickness; rim = (width, drop) of
        the soft outer edge. fields = [(loop, z, color or None = a hole through the plate), ...]: inside `loop` the surface lies at height z
        over the middle plane and has that colour, until the next loop inside it. Between two loops of different height the surface slopes,
        so a step is drawn as two loops (see `dish`). back = fields of the far side (default: the same)."""
        w, drop = rim
        inner = inset(outline, w)
        sides = []
        for s, mine in ((1, fields), (-1, fields if back is None else back)):
            loops = [(outline, half - drop, color), (inner, half, color), *mine]
            pts, edges, high = [], [], []
            for loop, z, _ in loops:
                n = len(pts)
                pts += [Vector(q) for q in loop]
                edges += [(n + k, n + (k + 1) % len(loop)) for k in range(len(loop))]
                high += [half - drop if z is None else z] * len(loop)
            out, _, tris, origin, _, _ = delaunay_2d_cdt(pts, edges, [], 0, 1e-7)
            if len(out) != len(pts) or any(len(o) != 1 for o in origin):
                raise ValueError("loops of a relief touch or cross each other")
            z_of = [high[o[0]] for o in origin]
            at = {o[0]: k for k, o in enumerate(origin)}
            keep, colors = [], []
            for t in tris:
                c = sum((out[i] for i in t), Vector((0, 0))) / 3
                hit = [k for k, (loop, _, _) in enumerate(loops) if inside(loop, c)]
                if not hit:
                    continue
                shade = loops[hit[-1]][2]
                if shade is not None:
                    keep.append(t)
                    colors.append(shade)
            sides.append((out, z_of, at, keep, colors, loops))
        verts, faces, colors = [], [], []
        for s, (out, z_of, at, keep, cols, loops) in zip((1, -1), sides):
            n = len(verts)
            verts += [(q.x, q.y, s * z) for q, z in zip(out, z_of)]
            faces += [tuple(n + i for i in t) for t in keep]
            colors += cols
        (a, _, at0, *_), (_, _, at1, *_) = sides
        shift, loops0, loops1 = len(a), sides[0][5], sides[1][5]
        first0, first1 = starts(loops0), starts(loops1)
        rings = [(0, 0)] + list(zip([k for k, l in enumerate(loops0) if l[2] is None], [k for k, l in enumerate(loops1) if l[2] is None]))
        for i, j in rings:                                   # the outer edge and the walls of the holes
            c = len(loops0[i][0])
            shade = color if i == 0 else loops0[i - 1][2] or color
            for k in range(c):
                q = (k + 1) % c
                faces.append((at0[first0[i] + k], at0[first0[i] + q], shift + at1[first1[j] + q], shift + at1[first1[j] + k]))
                colors.append(shade)
        used = sorted({i for f in faces for i in f})
        place = {i: k for k, i in enumerate(used)}
        self.solid([verts[i] for i in used], [tuple(place[i] for i in f) for f in faces], colors)

    def portal(self, half, high, profile, colors, foot=0.0, top=1.0):
        """Frame round an opening `half` to each side and `high`, drawn as ONE body with mitred corners: profile = closed outline of
        (out, w), out = away from the opening, w = along the pen's z; colors[i] = colour of the strip from point i to i + 1; top = share of its
        width the profile keeps above the opening."""
        n = len(profile)
        verts = []
        for side, above in ((-1, False), (-1, True), (1, True), (1, False)):
            verts += [(side * (half + o), high + o * top if above else foot, w) for o, w in profile]
        faces, cols = [], []
        for r in range(3):
            for k in range(n):
                j = (k + 1) % n
                faces.append((r * n + k, r * n + j, (r + 1) * n + j, (r + 1) * n + k))
                cols.append(colors[k])
        faces += [tuple(range(n)), tuple(range(3 * n, 4 * n))]
        cols += [colors[0], colors[0]]
        self.solid(verts, faces, cols)

    # ---- small things
    def screw(self, pos, axis, r=0.022, color="iron"):
        """Bolt; indoors only the large ones."""
        if not self.inside or r >= LEAST["screw"]:
            super().screw(pos, axis, r, color)

    def grip(self, a, b, out, color="st_metal", lv=0):
        """Flat bar from a to b on a front that looks along `out`: 12 mm proud, 32 mm high."""
        a, b = Vector(a), Vector(b)
        x = (b - a).normalized()
        z = Vector(out)
        z = (z - x * z.dot(x)).normalized()
        self.sub(bone_frame((a + b) / 2, x, z.cross(x), z)).box((0, 0, 0.003), ((b - a).length + 0.03, 0.032, 0.018), color, bevel=0, lv=lv)

    def rail(self, points, r=0.019, color="st_metal", bend=0.05, n=6, lv=0):
        """Hand rail, pipe or cable through the points with short round corners."""
        if self.lod > lv or self.inside and self.lod == 2:
            return
        path = rounded_path([tuple(self.at(p)) for p in points], bend, 2 if self.lod == 0 else 1)
        self.p.add(K.geo_sweep(path, K.circle(r, n if self.lod == 0 else 4)), None, color, keep=True)

    def handle(self, a, b, out=(0, 0, 0.07), r=0.016, color="st_metal"):
        """Grab rail from a to b on a surface; `out` = how it stands off. Feet reach 1 cm into the surface. Indoors a thin one (handle of a
        drawer or door) is a flat grip."""
        if self.inside and r < LEAST["handle"]:
            return self.grip(a, b, out, color)
        a, b, o = Vector(a), Vector(b), Vector(out)
        s = o.normalized() * 0.01
        self.rail([a - s, a + o, b + o, b - s], r, color, 0.04)

    def text(self, words, height, color, depth=0.012, sink=0.004, at=(0, 0, 0), wrap=None, lv=0):
        """Lettering on a wall frame (seen from z the local x runs to the left), centred, `depth` proud; wrap = function (x, y, z) -> point of the pen frame.
        Indoors small print is left out."""
        if self.lod > lv or self.inside and (self.lod == 2 or height < LEAST["text"]):
            return
        verts, faces = letters(words)
        out = []
        for x, y, z in verts:
            q = (at[0] + (x if wrap else -x) * height, at[1] + y * height, at[2] + (depth if z > 0 else -sink))
            out.append(tuple(self.at(wrap(*q) if wrap else q)))
        self.p.add((out, faces), None, color, keep=True)


# ------------------------------------------------------------------ outlines
def inset(loop, d):
    """The outline moved inwards by d (counter-clockwise; d < 0: outwards), corner by corner."""
    out, n = [], len(loop)
    for i in range(n):
        p, a, b = Vector(loop[i]), Vector(loop[i - 1]), Vector(loop[(i + 1) % n])
        e0, e1 = (p - a).normalized(), (b - p).normalized()
        n0, n1 = Vector((-e0.y, e0.x)), Vector((-e1.y, e1.x))
        out.append(tuple(p + (n0 + n1) * (d / max(0.2, 1 + n0.dot(n1)))))
    return out


def inside(loop, p):
    hit = False
    for i in range(len(loop)):
        (x0, y0), (x1, y1) = loop[i - 1], loop[i]
        if (y0 > p[1]) != (y1 > p[1]) and p[0] < (x1 - x0) * (p[1] - y0) / (y1 - y0) + x0:
            hit = not hit
    return hit


def starts(loops):
    out, n = [], 0
    for loop, *_ in loops:
        out.append(n)
        n += len(loop)
    return out


def arc(c, r, a0, a1, n):
    return [(c[0] + r * math.cos(math.radians(a0 + (a1 - a0) * k / n)), c[1] + r * math.sin(math.radians(a0 + (a1 - a0) * k / n))) for k in range(n + 1)]


def soft(loop, r, n=3, least=20.0):
    """The outline with every corner sharper than `least` degrees rounded to about the radius r."""
    out, c = [], len(loop)
    for i in range(c):
        p, a, b = Vector(loop[i]), Vector(loop[i - 1]), Vector(loop[(i + 1) % c])
        u, v = (a - p), (b - p)
        bend = math.pi - u.angle(v)
        if math.degrees(bend) < least:
            out.append(tuple(p))
            continue
        t = min(r * math.tan(bend / 2), u.length * 0.45, v.length * 0.45)
        s, e = p + u.normalized() * t, p + v.normalized() * t
        out += [tuple((1 - k / n) ** 2 * s + 2 * (1 - k / n) * (k / n) * p + (k / n) ** 2 * e) for k in range(n + 1)]
    return out


def dish(loop, z0, z1, width, color, edge, n=2):
    """Fields of one modelled step from height z0 down (or up) to z1: a rounded slope of `width` in the colour `edge`, `color` inside."""
    if width <= 0 or n < 1:
        return [(loop, z0, edge), (inset(loop, 0.002), z1, color)]
    out = []
    for k in range(n + 1):
        t = k / n
        out.append((inset(loop, width * t), z0 + (z1 - z0) * (1 - math.cos(math.pi * t)) / 2 if n > 1 else z0 + (z1 - z0) * t, color if k == n else edge))
    return out


_TEXT = {}


def letters(words):
    """Mesh of a line of text, capital height 1, centred on the origin, z = 0 (back) and 1 (front)."""
    if words not in _TEXT:
        curve = bpy.data.curves.new("Text", 'FONT')
        curve.body = words
        curve.align_x, curve.align_y = 'CENTER', 'CENTER'
        curve.resolution_u, curve.extrude, curve.fill_mode = 3, 0.5, 'BOTH'
        curve.space_character = 1.08
        o = bpy.data.objects.new("Text", curve)
        bpy.context.scene.collection.objects.link(o)
        bpy.context.view_layer.update()
        me = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        pts = [tuple(v.co) for v in me.vertices]
        faces = [tuple(f.vertices) for f in me.polygons]
        o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh_clear()
        bpy.data.objects.remove(o)
        bpy.data.curves.remove(curve)
        lo, hi = min(p[1] for p in pts), max(p[1] for p in pts)
        mid = (min(p[0] for p in pts) + max(p[0] for p in pts)) / 2
        k = 1 / (hi - lo)
        # one point per place: the letter is a closed body
        index, new, remap = {}, [], []
        for x, y, z in pts:
            q = (round((x - mid) * k, 5), round((y - (lo + hi) / 2) * k, 5), 1.0 if z > 0 else 0.0)
            if q not in index:
                index[q] = len(new)
                new.append(q)
            remap.append(index[q])
        solid = []
        for f in faces:
            g = []
            for i in f:
                if not g or remap[i] != g[-1]:
                    g.append(remap[i])
            if len(g) > 1 and g[0] == g[-1]:
                g.pop()
            if len(set(g)) == len(g) and len(g) > 2:
                solid.append(tuple(g))
        _TEXT[words] = (new, solid)
    return _TEXT[words]


# ------------------------------------------------------------------ frames
def room_pen(part, room, inside=True):
    """u across, v up, w away from the arrival node."""
    return Pen(part, bone_frame((0, 0, 0), L.side(room), Y, room.out), inside)


def wall_pen(part, room, s, w, inside=True, off=0.0):
    """Frame on the side wall u = s * half at w: x along the wall, y up, z into the room."""
    n = Vector(L.turn(room, -s, 0, 0))
    return Pen(part, bone_frame(L.place(room, s * (room.half - off), 0, w), Vector(Y).cross(n), Y, n), inside)


def end_pen(part, room, w, back, inside=True):
    """Frame on a wall across the room: z looks to the arrival node (back = True) or away from it."""
    n = Vector(L.turn(room, 0, 0, -1 if back else 1))
    return Pen(part, bone_frame(L.place(room, 0, 0, w), Vector(Y).cross(n), Y, n), inside)


# ------------------------------------------------------------------ the station
class StationPart(G.BuildingPart):
    """Part whose shapes become one skin before it is painted."""
    left_open = pierced = 0

    def finish(self):
        if not self.name.startswith("COL_") and len(self.bm.faces):
            self.left_open = mesh_fuse.fuse(self.bm)
            self.pierced = len(mesh_fuse.pierced(self.bm))
        return super().finish()


class Station(G.Building):
    def __init__(self, mod):
        mod.FOOTPRINT, mod.HEIGHT = (0, 0), 0      # the building class wants these, this kit has no footprint
        super().__init__(mod)
        self.mod, self.category = mod, CATEGORY
        self.aim = {}

    def material(self, color):
        """Pictures only: the surface classes of the station look like the paint or the metal they are made of."""
        new = color not in self._materials
        mat = super().material(color)
        like = PREVIEW.get(K.PALETTE[color][1])
        if new and like is not None:
            bsdf = mat.node_tree.nodes["Principled BSDF"]
            bsdf.inputs["Roughness"].default_value = 0.32 if like == K.METAL else 0.5
            bsdf.inputs["Metallic"].default_value = 0.85 if like == K.METAL else 0.0
        return mat

    def part(self, name, pivot=(0, 0, 0), parent=None):
        if isinstance(parent, str):
            parent = next(p for p in self.parts if p.name == parent)
        p = StationPart(self, name, pivot, parent)
        self.parts.append(p)
        return p

    def anchor(self, name, point, parent, forward=(0, 0, 1)):
        """+z of the empty looks along `forward`, +y as far up as possible."""
        super().anchor(name, point, parent)
        if self.lod == 0:
            z = Vector(forward).normalized()
            x = Vector(Y).cross(z).normalized()
            self.aim[name] = Matrix((x, z.cross(x), z)).transposed()

    def moving(self, name, pivot, parent, move, axis, amount, signal, hint, both=False, bright=False):
        if self.lod == 0:
            self.motion[name] = {"move": move, "axis": list(axis), "amount": amount, "unit": {"Spin": "deg/s", "Turn": "deg", "Slide": "m"}[move],
                                 "signal": signal, "rest": 0.0, "range": None if move == "Spin" else sorted((-amount if both else 0.0, amount)),
                                 "animation": hint}
        return self.part(name, pivot, parent)

    def build_levels(self, build):
        super().build_levels(build)
        if self.bake:
            self.lighten()
        for name, turn in self.aim.items():
            swap = Matrix(((1, 0, 0), (0, 0, 1), (0, 1, 0)))
            o = self.collection.objects[name]
            o.rotation_mode = 'QUATERNION'
            o.rotation_quaternion = (swap @ turn @ swap).to_quaternion()
        bpy.context.view_layer.update()
        return self

    def lighten(self, lowest=0.72, near=0.45):
        """White stays white: the occlusion is baked per corner, and the corners of the large plain faces sit inside their neighbours,
        so whole walls came out grey. The longer the edges of a face, the less its corners count; nothing gets darker than `lowest`."""
        for o in self.collection.objects:
            col = o.data.color_attributes.get("Col") if o.type == 'MESH' else None
            if col is None:
                continue
            me, pts = o.data, [v.co for v in o.data.vertices]
            data = [0.0] * (len(col.data) * 4)
            col.data.foreach_get("color_srgb", data)
            for f in me.polygons:
                ids = f.vertices
                long = max((pts[ids[i]] - pts[ids[i - 1]]).length for i in range(len(ids)))
                fade = min(1.0, near / long) if long > 0 else 1.0
                for li in f.loop_indices:
                    data[li * 4 + 3] = max(lowest, 1 - (1 - data[li * 4 + 3]) * fade)
            col.data.foreach_set("color_srgb", data)

    def write_to(self, module, out=None):
        fbx, path = super().write_to(module, out)
        with open(path, encoding="utf-8") as fh:
            entry = json.load(fh)
        for key in ("footprint", "height"):
            entry.pop(key, None)
        for name, a in entry["anchors"].items():
            q = self.aim[name].to_quaternion()
            a["forward"] = tidy(self.aim[name].col[2])
            a["rotation"] = tidy((q.x, q.y, q.z, q.w))
            a["yaw"] = round(math.degrees(math.atan2(self.aim[name].col[2][0], self.aim[name].col[2][2])), 3) + 0.0
        entry["collider_count"] = len(self.boxes)
        entry["poses"] = {"arms_at_work": self.mod.ARMS_AT_WORK}
        entry["rooms"] = rooms()
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(entry, fh, indent=1, ensure_ascii=False)
            fh.write("\n")
        return fbx, path


def tidy(values, digits=4):
    return [round(float(v), digits) + 0.0 for v in values]


def rooms():
    """Clear inner space of every room in the model frame."""
    out = {"Arrival": {"lo": [-L.NODE_HALF, 0, -L.NODE_HALF], "hi": [L.NODE_HALF, L.NODE_HIGH, L.NODE_HALF]}}
    for r in L.ROOMS:
        a, b = L.place(r, -r.half, 0, r.a), L.place(r, r.half, r.high, r.b)
        out[r.name] = {"lo": tidy(min(p, q) for p, q in zip(a, b)), "hi": tidy(max(p, q) for p, q in zip(a, b))}
    return out


# ------------------------------------------------------------------ contract
def measures(r):
    """What the Unity side is built against."""
    parents = {p.name: p.parent.name if p.parent else None for p in r.parts}
    pivots = {p.name: tidy(p.pivot) for p in r.parts}
    return {
        "name": r.name, "space": "Unity metres: x right, y up, gravity -y, -z to the planet; origin = middle of the arrival node on the floor",
        "door": {"width": L.DOOR_W, "height": L.DOOR_H}, "pad_radius": L.PAD_RADIUS, "truss_length": 2 * L.TRUSS_LONG, "rooms": rooms(),
        "anchors": {n: {"point": tidy(p), "forward": tidy(r.aim[n].col[2]), "parent": o} for n, p, o in r.anchors},
        "moving": {n: {"parent": parents[n], "pivot": pivots[n], "move": m["move"], "axis": m["axis"], "range": m["range"]} for n, m in r.motion.items()},
        "parts": sorted(n for n in parents if not r._proxy(n)),
    }


def differences(a, b, at=""):
    if isinstance(a, dict) and isinstance(b, dict):
        return [d for k in sorted({*a, *b}) for d in (differences(a[k], b[k], f"{at}/{k}") if k in a and k in b
                else [f"{at}/{k} only in the {'contract' if k in a else 'model'}"])]
    if isinstance(a, list) and isinstance(b, list) and len(a) == len(b):
        return [d for i, (x, y) in enumerate(zip(a, b)) for d in differences(x, y, f"{at}[{i}]")]
    if isinstance(a, float) or isinstance(b, float):
        return [] if a is not None and b is not None and abs(a - b) < 6e-4 else [f"{at}: contract {a}, model {b}"]
    return [] if a == b else [f"{at}: contract {a}, model {b}"]


def record(r):
    with open(CONTRACT, "w", encoding="utf-8") as fh:
        json.dump(measures(r), fh, indent=1, ensure_ascii=False)
        fh.write("\n")


NAMES = {                                                       # names the game looks up, whatever st_contract.json says
    "anchors": ["ST_Pad", "ST_Turntable", "ST_BeamFrom", "ST_BeamTo", "ST_Holo", "ST_Status", "ST_Arcade_01", "ST_Arcade_02", "ST_Wardrobe", "ST_Switch", "ST_Crew_01", "ST_Crew_02",
                *[f"ST_Tool_{i:02d}" for i in range(1, 15)], *[f"ST_Window_{i:02d}" for i in range(1, 8)],
                *["ST_Desk_" + n for n in ("Tools", "Pack", "Vehicles", "Machines", "Beam")],
                *["ST_Sign_" + n for n in ("Arrival", "Tools", "Upgrades", "Cupola", "Quarters")],
                *[f"ST_ArmA_Tip_{i}" for i in range(1, 4)], "ST_ArmB_Tip", "ST_Turntable_Contact", *[f"ST_ShutterEdge_{i:02d}" for i in range(1, 8)]],
    "moving": [*[f"ST_SolarWing_{i:02d}" for i in range(1, 9)], "ST_Dish", "ST_Turntable_Top", "ST_BeamEmitter",
               *[f"ST_Arm{a}_{n}" for a in "AB" for n in ("Base", "Shoulder", "Elbow", "Wrist", "Head")],
               *[f"ST_Clamp_{i:02d}" for i in range(1, 15)],
               *[f"ST_ArmA_Finger_{i}" for i in range(1, 4)], *[f"ST_Jaw_{i:02d}" for i in range(1, 5)], "ST_Turntable_Pinion",
               *[f"ST_Shutter_{i:02d}" for i in range(1, 8)], "ST_Switch_Lever"],
    "parts": [*[f"ST_Lamp_{i:02d}" for i in range(1, 15)], *["ST_DoorLamp_" + n for n in ("Tools", "Upgrades", "Cupola", "Quarters")],
              *["ST_DeskScreen_" + n for n in ("Tools", "Pack", "Vehicles", "Machines", "Beam")]],
}
BODY, STEP = 0.40, 0.10                                          # capsule radius of the player, grid of the walk


def walk(r):
    """Grid points (x, z) a standing player (radius BODY, 1.8 m high) reaches from the pad between the colliders."""
    solid = [(lo, hi) for lo, hi in r.boxes.values() if hi[1] > 0.12 and lo[1] < 1.8]
    floor = [(lo, hi) for lo, hi in r.boxes.values() if abs(hi[1]) < 1e-3]

    def free(x, z):
        for lo, hi in solid:
            dx, dz = max(lo[0] - x, 0, x - hi[0]), max(lo[2] - z, 0, z - hi[2])
            if dx * dx + dz * dz < BODY * BODY - 1e-9:
                return False
        return True
    seen, todo, off = {(0, 0)}, [(0, 0)], []
    while todo and len(seen) < 60000:
        i, k = todo.pop()
        x, z = i * STEP, k * STEP
        if not any(lo[0] - 1e-6 <= x <= hi[0] + 1e-6 and lo[2] - 1e-6 <= z <= hi[2] + 1e-6 for lo, hi in floor):
            off.append((round(x, 1), round(z, 1)))
            if len(off) > 50:
                break
            continue
        for q in ((i + 1, k), (i - 1, k), (i, k + 1), (i, k - 1)):
            if q not in seen and free(q[0] * STEP, q[1] * STEP):
                seen.add(q)
                todo.append(q)
    return {(i * STEP, k * STEP) for i, k in seen}, off


def stands(name, point, forward):
    """Where the player stands to use an anchor and how far away he may be; None = nobody walks there (tools of the arms, shutters)."""
    if name.startswith(("ST_Arm", "ST_Shutter")):
        return None
    if name.startswith(("ST_Pad", "ST_Crew", "ST_Turntable", "ST_Sign", "ST_Holo", "ST_Beam")):
        return point, {"ST_Pad": 0.1, "ST_Crew": 0.2}.get(name[:7].rstrip("_"), 2.4)
    out = 0.9 if not name.startswith("ST_Window") else -0.9
    return tuple(p + f * out for p, f in zip(point, forward)), 0.75


def check(r, mod):
    """Contract violations (empty = fine)."""
    bad = []
    names = [p.name for p in r.parts]
    if len(set(names)) < len(names):
        bad.append(f"part names used twice: {sorted({n for n in names if names.count(n) > 1})}")
    anchors = {n: (p, o) for n, p, o in r.anchors}
    for n in NAMES["anchors"]:
        if n not in anchors:
            bad.append(f"anchor {n} missing")
    for n in NAMES["moving"]:
        if n not in names or n not in r.motion:
            bad.append(f"moving part {n} missing")
    for n in NAMES["parts"]:
        if n not in names:
            bad.append(f"part {n} missing")
        elif not any(m.name.startswith("PH_glow") for m in r.obj(n).data.materials):
            bad.append(f"{n} has no glow slot")
    for level, parts in enumerate(r.levels):                 # one skin per part: nothing is left open or sunk into a neighbour
        for p in parts:
            if p.left_open:
                bad.append(f"L{level} {p.name}: {p.left_open} bodies are open and could not be joined")
            if p.pierced:
                bad.append(f"L{level} {p.name}: {p.pierced} pairs of bodies still reach into each other")
    for p in r.parts:
        if p.obj.rotation_quaternion.angle > 1e-6 or tuple(p.obj.scale) != (1, 1, 1):
            bad.append(f"{p.name} does not rest with identity rotation and scale")
    for a in "AB":
        for child, parent in (("Shoulder", "Base"), ("Elbow", "Shoulder"), ("Wrist", "Elbow"), ("Head", "Wrist")):
            p = next((p for p in r.parts if p.name == f"ST_Arm{a}_{child}"), None)
            if p and (p.parent is None or p.parent.name != f"ST_Arm{a}_{parent}"):
                bad.append(f"ST_Arm{a}_{child} must hang below ST_Arm{a}_{parent}")
    bad += ready(r, mod)
    # the clear spaces
    moved = tuple(r.motion)
    e, d = 0.02, L.DOOR_W / 2 - 0.005
    clear = [("pad", (-1.5, 0.02, -1.5), (1.5, 2.4, 1.5), ())]
    for room in L.ROOMS:
        lo, hi = L.place(room, -d, e, 1.6), L.place(room, d, L.DOOR_H - 0.016, room.a + 0.3)
        clear.append((f"door {room.name}", tuple(map(min, lo, hi)), tuple(map(max, lo, hi)), ()))
        # aisle: at least 2.4 m wide over the whole length, except where furniture stands in the middle
        if room.name in ("Tools",):
            lo, hi = L.place(room, -1.2, e, room.a + 0.4), L.place(room, 1.2, 2.3, room.b - 0.35)
            clear.append((f"aisle {room.name}", tuple(map(min, lo, hi)), tuple(map(max, lo, hi)), ()))
    for w in L.ARCADES:
        # the machine is part of the quarters and stays inside 1.1 x 1.9 x 0.7 m; round that box its place is empty
        u = L.ARCADE_U
        for (u0, u1), (v0, v1), (w0, w1), ignore in (
                ((u - 0.5, u + 0.5), (e, 1.95), (w - 0.6, w + 0.6), ("ST_In_Quarters",)),
                ((u - 0.5, u - 0.35), (e, 1.95), (w - 0.6, w + 0.6), ()), ((u + 0.35, u + 0.5), (e, 1.95), (w - 0.6, w + 0.6), ()),
                ((u - 0.5, u + 0.5), (e, 1.95), (w - 0.6, w - 0.55), ()), ((u - 0.5, u + 0.5), (e, 1.95), (w + 0.55, w + 0.6), ()),
                ((u - 0.5, u + 0.5), (1.9, 1.95), (w - 0.6, w + 0.6), ())):
            lo, hi = L.place(L.QUARTERS, u0, v0, w0), L.place(L.QUARTERS, u1, v1, w1)
            clear.append(("arcade place", tuple(map(min, lo, hi)), tuple(map(max, lo, hi)), ignore))
    for title, lo, hi, ignore in clear:
        for name, where in r.clear_volume(lo, hi, ignore):
            bad.append(f"{title}: {name} reaches into it at {where}")
    # walk
    reached, off = walk(r)
    if off:
        bad.append(f"the walk leaves the floor at {off[:5]}")
    for n, (point, _) in anchors.items():
        place = stands(n, point, r.aim[n].col[2])
        if place is None:
            continue
        spot, reach = place
        near = min(math.hypot(x - spot[0], z - spot[2]) for x, z in reached)
        if near > reach:
            bad.append(f"anchor {n}: the player gets only {near:.2f} m close, {reach} m wanted")
    for name, box in rooms().items():
        if not any(box["lo"][0] < x < box["hi"][0] and box["lo"][2] < z < box["hi"][2] for x, z in reached):
            bad.append(f"room {name} cannot be reached")
    # what stands in the way without a collider: places the capsule can stand in although a shape is there
    for name, where in blocked(r, reached, moved).items():
        bad.append(f"{name}: no collider at {sorted(where)[:5]} ({len(where)} places)")
    # colliders
    if len(r.boxes) > mod.COLLIDERS:
        bad.append(f"{len(r.boxes)} collider boxes, at most {mod.COLLIDERS}")
    for i, (count, most) in enumerate(zip(r.level_triangles(), mod.BUDGET)):
        if count > most:
            bad.append(f"LOD{i}: {count} triangles, budget {most}")
    for p in r.parts:
        slots = {("PH_glow" if m.name.startswith("PH_glow") else "PH_finish") for m in p.obj.data.materials}
        if len(slots) > 2:
            bad.append(f"{p.name} needs {len(slots)} material slots")
    if not os.path.isfile(CONTRACT):
        bad.append("st_contract.json is missing, record it with --record")
    else:
        with open(CONTRACT, encoding="utf-8") as fh:
            bad += ["st_contract.json " + t for t in differences(json.load(fh), json.loads(json.dumps(measures(r))))]
    return bad


def ready(r, mod, near=1.2):
    """The working pose of the manifest: the tips of both arms over the turntable, outside the free cylinder, tools leaning inwards."""
    bad, table = [], Vector(next(p for n, p, _ in r.anchors if n == "ST_Turntable"))
    subject = gebaeude_audit.Building(r, mod)
    subject.apply(dict(turns=mod.ARMS_AT_WORK))
    for name in ("ST_ArmA_Tip_1", "ST_ArmB_Tip"):
        o = r.collection.objects.get(name)
        if o is None:
            continue
        at = o.matrix_world.translation
        at = Vector((at.x, at.z, at.y))
        away = math.hypot(at.x - table.x, at.z - table.z)
        if not 1.0 < away <= near or not 0.2 < at.y - table.y < 2.0:
            bad.append(f"{name}: at work {away:.2f} m from the axis of the turntable and {at.y - table.y:.2f} m over it")
        up = o.matrix_world.to_3x3() @ Vector((0, 0, 1))                    # Unity +y of the anchor; the tool points along -y
        inwards = Vector((table.x - at.x, table.z - at.z)).normalized().dot(Vector((-up.x, -up.y)))
        if inwards < 0.4 or up.z < 0.3:
            bad.append(f"{name}: does not point down at the piece at work")
    subject.pose()
    return bad


def blocked(r, reached, ignore=(), slack=0.16):
    """Visible points between 0.25 and 1.8 m height deeper than `slack` inside the space the player can stand in: {part: places}."""
    cells = {}
    for x, z in reached:
        cells.setdefault((round(x / 0.5), round(z / 0.5)), []).append((x, z))
    out = {}
    for p in r.parts:
        if r._proxy(p.name) or p.name in ignore or not p.obj.data.polygons:
            continue
        pts, polys = r._world(p)
        for q in pts + [sum((pts[i] for i in f), Vector()) / len(f) for f in polys]:
            if not 0.25 < q.y < 1.8:
                continue
            i, k = round(q.x / 0.5), round(q.z / 0.5)
            if any(math.hypot(x - q.x, z - q.z) < BODY - slack for a in (-1, 0, 1) for b in (-1, 0, 1) for x, z in cells.get((i + a, k + b), ())):
                out.setdefault(p.name, set()).add((round(q.x, 1), round(q.y, 1), round(q.z, 1)))
    return out


def weights(r, count=30):
    """Lines of the kit that cost the most triangles on level 0."""
    n = {}
    for p in r.parts:
        layer = p.obj.data.attributes.get("src")
        for f in p.obj.data.polygons if layer else ():
            n[layer.data[f.index].value] = n.get(layer.data[f.index].value, 0) + len(f.vertices) - 2
    return [(k, G.SRC.line(i), G.SRC.text(i)) for i, k in sorted(n.items(), key=lambda q: -q[1])[:count]]


def audit(r, mod, folder, shots=False):
    subject = gebaeude_audit.Building(r, mod)
    subject.ground = None                       # it flies: every side counts as visible
    return A.run(subject, folder, shots)


# ------------------------------------------------------------------ pictures
def _emission(name, color, strength):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    b = mat.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = 0.9
    b.inputs["Emission Color"].default_value = (*color, 1)
    b.inputs["Emission Strength"].default_value = strength
    return mat


def _planet(scene):
    """Only for the pictures: a green and blue ball far below the cupola."""
    bpy.ops.mesh.primitive_uv_sphere_add(segments=96, ring_count=48, radius=420, location=K.B((60, -120, -900)))
    ball = bpy.context.active_object
    for f in ball.data.polygons:
        f.use_smooth = True
    mat = bpy.data.materials.new("Planet")
    mat.use_nodes = True
    nt = mat.node_tree
    noise, ramp = nt.nodes.new("ShaderNodeTexNoise"), nt.nodes.new("ShaderNodeValToRGB")
    noise.inputs["Scale"].default_value = 3.2
    noise.inputs["Detail"].default_value = 8
    ramp.color_ramp.interpolation = 'CONSTANT'
    e = ramp.color_ramp.elements
    e[0].color, e[1].position, e[1].color = (0.03, 0.16, 0.34, 1), 0.5, (0.10, 0.24, 0.06, 1)
    more = e.new(0.64)
    more.color = (0.36, 0.30, 0.16, 1)
    nt.links.new(noise.outputs[0], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], nt.nodes["Principled BSDF"].inputs["Base Color"])
    nt.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1
    ball.data.materials.append(mat)
    return ball


def lamps(scene):
    """Soft light in every room, as the game will have it (pictures only)."""
    # Around the ceiling projector of the teleporter, not inside its housing.
    spots = [((x, 2.4, z), 14) for x, z in ((1.75, 0), (-1.75, 0), (0, 1.75), (0, -1.75))]
    for room in L.ROOMS:
        n = max(2, int((room.b - room.a) / 2.6))
        for i in range(n):
            spots.append((L.place(room, 0, room.high - 0.22, room.a + (room.b - room.a) * (i + 0.5) / n), 50 if room.half < 3 else 95))
    for at, power in spots:
        data = bpy.data.lights.new("Raumlicht", 'AREA')
        data.energy, data.size = power, 1.3
        o = bpy.data.objects.new("Raumlicht", data)
        o.location = K.B(at)
        scene.collection.objects.link(o)


def shots(r, folder, views, size=(1280, 720), tag=""):
    """views: (name, eye, target, vertical fov[, figures ((x, y, z, yaw), ...)[, pose as in AUDIT_GROUPS]]) in Unity space; removes
    everything it added."""
    os.makedirs(folder, exist_ok=True)
    scene = r.scene
    before = set(bpy.data.objects)
    K.setup_lighting(scene)
    nodes = scene.world.node_tree.nodes
    nodes["Background"].inputs[0].default_value = (0.004, 0.006, 0.012, 1)
    nodes["Ambient"].inputs[0].default_value = (0.20, 0.23, 0.28, 1)
    for n, e, rot in (("Key", 4.2, (52, 0, 150)), ("Fill", 0.55, (65, 0, -40)), ("Rim", 0.3, (110, 0, 60))):
        o = bpy.data.objects[n]
        o.data.energy, o.rotation_euler = e, tuple(math.radians(a) for a in rot)
    _planet(scene)
    lamps(scene)
    cam_data = bpy.data.cameras.new("Shot")
    cam_data.sensor_fit, cam_data.clip_start, cam_data.clip_end = 'VERTICAL', 0.05, 3000
    cam = bpy.data.objects.new("Shot", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    G.set_engine(scene)
    scene.view_settings.view_transform = 'Standard'
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.image_settings.file_format = 'PNG'
    out = []
    for view in views:
        name, eye, target, fov = view[:4]
        figures = [o for f in (view[4] if len(view) > 4 else ()) for o in G._figure(scene, f[:3], f[3])]
        cam_data.angle_y = math.radians(fov)
        cam.location = K.B(eye)
        cam.rotation_euler = (K.B(target) - K.B(eye)).to_track_quat('-Z', 'Y').to_euler()
        path = os.path.join(folder, f"{r.name}_{tag}{name}.png")
        scene.render.filepath = path
        if len(view) > 5:
            gebaeude_audit.Building(r, r.mod).apply(view[5])
        bpy.ops.render.render(write_still=True)
        out.append(path)
        if len(view) > 5:
            gebaeude_audit.Building(r, r.mod).pose()
        for o in figures:
            bpy.data.objects.remove(o)
    for o in list(bpy.data.objects):
        if o not in before:
            bpy.data.objects.remove(o)
    for m in [m for m in bpy.data.materials if m.name.startswith(("Fig_", "Planet"))]:
        bpy.data.materials.remove(m)
    return out


def dice(*key):
    """Random numbers that are the same in every run and on every level of detail."""
    return random.Random("|".join(map(str, key)))
