"""Planet Harvest · Orbital cannon kit (Blender 5.x, stand-alone, headless, no image textures, no reference FBX).

Derived from the space elevator kit (se5_kit.py, removed with the cannon; see the git history); the conventions are unchanged, so Logistics/SpaceElevatorRig and
Editor/SpaceElevatorImport read the cannon like the elevator:

  * every number is UNITY space: metres, x right, y up, z forward (main ramp side), origin = planet surface on the
    barrel axis. B() maps it to Blender (-x, -z, y); the FBX export (-Z forward, Y up, apply transform) turns it back;
  * a flat hierarchy: every part is a direct child of PH_SpaceElevator, ph_follows names the part it rides on;
  * colliders are COL_* proxies (boxes / convex cylinders) without material;
  * vertex colour "Col" (sRGB, alpha = baked ambient occlusion) plus the UV set "Surface" (u = Field Finish class + 1,
    v = edge / wear mask) carry the whole look; the Blender materials only imitate the worn shader of the game
    (Art/IndustrialPalette.Map + Art/Shaders/FieldFinish.hlsl) for the review renders;
  * emissive slots are named SE_Glow_*, see-through slots SE_Field_*, tinted parts SE_PortTint.
"""
import colorsys
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(HERE, "out")
UNITY_MODELS = os.path.join(PROJECT, "Assets", "_Game", "Art", "Models", "Base")
UNITY_NAME = "OrbitalCannon_v1"

# ------------------------------------------------------------------ Field Finish classes (uv1.x = class + 1)
JOINT, METAL, GLASS, CRYSTAL = 3, 4, 5, 6
WORN_PAINT, ANTI_SLIP = 11, 12
MATTE = 0                  # grainy and dull, takes neither the palette nor wear: loose material


def hexc(h):
    return tuple(int(h[i:i + 2], 16) / 255 for i in (1, 3, 5))


# key: (material name, sRGB colour, class, roughness, metallic). In the game the table of Art/IndustrialPalette repaints
# the metal and paint classes: greys turn to iron / steel by brightness, strong blue and red stay as faded paint,
# the brown primer turns to a rusty ochre.
PALETTE = {
    "blue": ("SE_BarrelBlue", hexc("#4470AC"), WORN_PAINT, 0.55, 0.0),
    "blue_dark": ("SE_BarrelBlueDark", hexc("#33568A"), WORN_PAINT, 0.6, 0.0),
    "blue_pale": ("SE_BarrelBluePale", hexc("#5C86BE"), WORN_PAINT, 0.55, 0.0),
    "gun": ("SE_GunMetal", hexc("#5B626C"), METAL, 0.5, 0.8),
    "gun_light": ("SE_GunMetalLight", hexc("#7D858F"), METAL, 0.45, 0.8),
    "primer": ("SE_Primer", hexc("#6B3A26"), WORN_PAINT, 0.8, 0.0),
    "red": ("SE_WornRed", hexc("#C0241C"), WORN_PAINT, 0.5, 0.0),
    "red_dark": ("SE_WornRedDark", hexc("#8E1C16"), WORN_PAINT, 0.55, 0.0),
    "graphite": ("SE_CastIron", hexc("#41464E"), WORN_PAINT, 0.6, 0.3),
    "graphite_dark": ("SE_CastIronDark", hexc("#2B2F35"), WORN_PAINT, 0.7, 0.3),
    "soot": ("SE_Soot", hexc("#15161A"), JOINT, 0.9, 0.0),
    "deck": ("SE_AntiSlipDeck", hexc("#565B63"), ANTI_SLIP, 0.88, 0.0),
    "deck_dark": ("SE_AntiSlipDeckDark", hexc("#434850"), ANTI_SLIP, 0.9, 0.0),
    "steel": ("SE_BrushedSteel", hexc("#AEB2B7"), METAL, 0.35, 1.0),
    "steel_dark": ("SE_SteelDark", hexc("#7C8187"), METAL, 0.42, 1.0),
    "rubber": ("SE_Rubber", hexc("#1F2125"), JOINT, 0.8, 0.0),
    "water": ("SE_WaterBand", hexc("#3E7E9C"), GLASS, 0.2, 0.0),
    "screen": ("SE_ScreenBlack", hexc("#0E1A22"), GLASS, 0.12, 0.0),
    "hazard": ("SE_WarningPaint", hexc("#F7C531"), WORN_PAINT, 0.5, 0.0),
    "stencil": ("SE_Stencil", hexc("#D8D3C6"), WORN_PAINT, 0.6, 0.0),
    "white": ("SE_PortTint", (0.96, 0.96, 0.96), WORN_PAINT, 0.4, 0.0),
    "bulk": ("SE_Bulk", (0.96, 0.96, 0.96), MATTE, 0.9, 0.0),
    "brass": ("SE_Brass", hexc("#C08A35"), WORN_PAINT, 0.4, 0.4),
    "copper": ("SE_Copper", hexc("#A0452F"), WORN_PAINT, 0.4, 0.4),
    "green": ("SE_TankGreen", hexc("#4E8A3C"), WORN_PAINT, 0.55, 0.0),
    "violet": ("SE_AlienViolet", hexc("#6A47A8"), WORN_PAINT, 0.45, 0.2),
    "cyan": ("SE_Glow_Cyan", hexc("#22DDF0"), CRYSTAL, 0.3, 0.0),
    "cyan_soft": ("SE_Glow_CyanSoft", hexc("#5FC9D6"), CRYSTAL, 0.3, 0.0),
    "warn": ("SE_Glow_Warning", hexc("#FFC24A"), CRYSTAL, 0.3, 0.0),
    "field": ("SE_Field_Cyan", hexc("#5CEBFF"), GLASS, 0.1, 0.0),
    "glass": ("SE_Field_Glass", hexc("#A9D3DE"), GLASS, 0.05, 0.0),
}
# Highest wear mask per colour: above about 0.45 the worn shader strips the paint completely (cover 0.7 for red and
# blue, 0.5 for the warning yellow), so painted parts keep patches of paint even on edges and thin tubes.
MASK_CAP = {"red": 0.4, "red_dark": 0.4, "blue": 0.5, "blue_dark": 0.5, "blue_pale": 0.5, "hazard": 0.12, "primer": 0.15, "brass": 0.15, "copper": 0.3, "green": 0.4,
            "violet": 0.4}
EMISSION = {"cyan": 3.0, "cyan_soft": 1.6, "warn": 3.0, "field": 1.2}

CUR_LOD = 0
SUFFIX = ""
BEVEL = True               # k_build switches bevels off for the deck groups (triangle budget)


def set_lod(lod):
    global CUR_LOD, SUFFIX
    CUR_LOD = lod
    SUFFIX = "" if lod == 0 else "_LOD%d" % lod


def seg(n):
    """Segment count of a round shape for the current LOD."""
    if CUR_LOD == 0:
        return n
    return max(6, int(round(n * (0.5 if CUR_LOD == 1 else 0.28))))


def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


# ------------------------------------------------------------------ Unity <-> Blender
def B(v):
    """Unity (x, y, z) -> Blender (-x, -z, y), as ph_lib.B of the v4 pipeline."""
    return Vector((-v[0], -v[2], v[1]))


def U(v):
    """Blender -> Unity, the inverse of B()."""
    return Vector((-v[0], v[2], -v[1]))


def polar(r, a, y=0.0):
    """Point at radius r, angle a (degrees from +z towards +x), height y."""
    a = math.radians(a)
    return Vector((r * math.sin(a), y, r * math.cos(a)))


def trs(pos=(0, 0, 0), rot=(0, 0, 0), size=(1, 1, 1)):
    """Unity-style TRS (Euler applied Z, X, Y like Unity)."""
    r = Euler(tuple(math.radians(a) for a in rot), 'ZXY').to_matrix().to_4x4()
    return Matrix.Translation(Vector(pos)) @ r @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))


def frame(origin, x_axis, y_axis):
    """Matrix with local x along x_axis, local y as close to y_axis as possible (z = x cross y... right-handed)."""
    x = Vector(x_axis).normalized()
    y = Vector(y_axis)
    y = (y - x * y.dot(x)).normalized()
    z = x.cross(y)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def radial(a, origin):
    """Frame at `origin` whose local +z points away from the tower axis at angle a, +y up, +x tangential."""
    out = polar(1, a)
    side = Vector((out.z, 0, -out.x))      # local +x (to the right when looking outward... a + 90 deg)
    return frame(origin, -side, (0, 1, 0))


# ------------------------------------------------------------------ geometry (Unity local)
def geo_box():
    v = [(x, y, z) for x in (-.5, .5) for y in (-.5, .5) for z in (-.5, .5)]
    f = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    return v, f


def geo_lathe(profile, n=24, closed=False, a0=0.0, a1=360.0, caps=True):
    """Revolves (r, y) points around Unity Y. Partial sweeps (a1 - a0 < 360) get end caps when the profile is closed."""
    full = (a1 - a0) >= 359.999
    count = n if full else n + 1
    verts, faces, rings = [], [], []
    for r, y in profile:
        ring = []
        if r <= 1e-7:
            verts.append((0.0, y, 0.0))
            ring = [len(verts) - 1] * count
        else:
            for k in range(count):
                a = math.radians(a0 + (a1 - a0) * k / n)
                verts.append((r * math.sin(a), y, r * math.cos(a)))
                ring.append(len(verts) - 1)
        rings.append(ring)
    pairs = [(i, i + 1) for i in range(len(rings) - 1)] + ([(len(rings) - 1, 0)] if closed else [])
    for ia, ib in pairs:
        ra, rb = rings[ia], rings[ib]
        for k in range(n):
            k2 = (k + 1) % count
            quad = [ra[k], ra[k2], rb[k2], rb[k]]
            uniq = []
            for q in quad:
                if q not in uniq:
                    uniq.append(q)
            if len(uniq) >= 3:
                faces.append(tuple(uniq))
    if not full and closed and caps and len(profile) >= 3:
        faces.append(tuple(r[0] for r in rings))
        faces.append(tuple(reversed([r[count - 1] for r in rings])))
    if full and not closed and caps:
        if profile[0][0] > 1e-7:
            faces.append(tuple(reversed(rings[0][:n])))
        if profile[-1][0] > 1e-7:
            faces.append(tuple(rings[-1][:n]))
    return verts, faces


def geo_prism(poly, w0, w1):
    """Polygon (x, y) extruded along z from w0 to w1."""
    n = len(poly)
    verts = [(u, v, w0) for u, v in poly] + [(u, v, w1) for u, v in poly]
    faces = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))]
    faces += [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    return verts, faces


def poly_inset(poly, d):
    """Inset of a counter-clockwise polygon by distance d (mitred corners)."""
    n = len(poly)
    out = []
    for i in range(n):
        p0, p1, p2 = Vector(poly[i - 1]), Vector(poly[i]), Vector(poly[(i + 1) % n])
        e0, e1 = (p1 - p0).normalized(), (p2 - p1).normalized()
        n0, n1 = Vector((-e0.y, e0.x)), Vector((-e1.y, e1.x))
        bis = (n0 + n1)
        if bis.length < 1e-6:
            bis = n0
        bis.normalize()
        k = d / max(0.3, bis.dot(n0))
        q = p1 + bis * k
        out.append((q.x, q.y))
    return out


def geo_frame_prism(outer, inner, w0, w1):
    """Plate with a cut-out: outer and inner outlines (same vertex count, counter-clockwise) extruded along z."""
    n = len(outer)
    assert len(inner) == n
    verts = []
    for w in (w0, w1):
        verts += [(u, v, w) for u, v in outer]
        verts += [(u, v, w) for u, v in inner]
    o0, i0, o1, i1 = 0, n, 2 * n, 3 * n
    faces = []
    for k in range(n):
        k2 = (k + 1) % n
        faces.append((o0 + k, i0 + k, i0 + k2, o0 + k2))          # back face ring
        faces.append((o1 + k, o1 + k2, i1 + k2, i1 + k))          # front face ring
        faces.append((o0 + k, o0 + k2, o1 + k2, o1 + k))          # outer wall
        faces.append((i0 + k, i1 + k, i1 + k2, i0 + k2))          # inner wall (hole)
    return verts, faces


def geo_sweep(points, section, caps=True, closed=False, up=(0, 1, 0), scales=None):
    """Sweeps a 2D section (x, y) along a polyline (Unity space). The section's y follows `up` where possible.
    `scales` (optional, one (sx, sy) per point) changes the cross-section along the path."""
    pts = [Vector(p) for p in points]
    n = len(section)
    verts, faces, rings = [], [], []
    upv = Vector(up)
    for i, p in enumerate(pts):
        if closed:
            t = (pts[(i + 1) % len(pts)] - pts[i - 1]).normalized()
        elif i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            t = (pts[i] - pts[i - 1]).normalized()
        else:
            t = ((p - pts[i - 1]).normalized() + (pts[i + 1] - p).normalized()).normalized()
        ref = upv if abs(t.dot(upv)) < 0.97 else Vector((1, 0, 0))
        x = ref.cross(t).normalized()
        y = t.cross(x).normalized()
        # mitre: keep the section width across sharp corners
        mitre = 1.0
        if 0 < i < len(pts) - 1 and not closed:
            d0 = (p - pts[i - 1]).normalized()
            mitre = 1.0 / max(0.5, d0.dot(t))
        sx, sy = scales[i] if scales else (1.0, 1.0)
        ring = []
        for u, v in section:
            verts.append(tuple(p + x * (u * sx * mitre) + y * (v * sy)))
            ring.append(len(verts) - 1)
        rings.append(ring)
    links = list(zip(rings, rings[1:])) + ([(rings[-1], rings[0])] if closed else [])
    for a, b in links:
        faces += [(a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]) for k in range(n)]
    if caps and not closed:
        faces.append(tuple(reversed(rings[0])))
        faces.append(tuple(rings[-1]))
    return verts, faces


def rounded_rect(w, h, r, steps=3):
    """Closed outline (counter-clockwise) of a rounded rectangle centred on the origin."""
    r = min(r, w / 2 - 1e-4, h / 2 - 1e-4)
    pts = []
    for cx, cy, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180),
                       (w / 2 - r, -h / 2 + r, 270)):
        for i in range(steps + 1):
            a = math.radians(a0 + 90 * i / steps)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def chamfer_rect(w, h, c):
    """Octagon-like outline: rectangle with chamfered corners (counter-clockwise)."""
    c = min(c, w / 2 - 1e-4, h / 2 - 1e-4)
    x, y = w / 2, h / 2
    return [(x, -y + c), (x, y - c), (x - c, y), (-x + c, y), (-x, y - c), (-x, -y + c), (-x + c, -y), (x - c, -y)]


def circle(r, n=16, start=0.0):
    return [(r * math.cos(2 * math.pi * (k + start) / n), r * math.sin(2 * math.pi * (k + start) / n)) for k in range(n)]


def bezier(p0, p1, p2, p3, steps):
    p0, p1, p2, p3 = Vector(p0), Vector(p1), Vector(p2), Vector(p3)
    out = []
    for i in range(steps + 1):
        t = i / steps
        out.append((1 - t) ** 3 * p0 + 3 * (1 - t) ** 2 * t * p1 + 3 * (1 - t) * t * t * p2 + t ** 3 * p3)
    return out


def arc_points(r, a0, a1, y, n):
    return [polar(r, a0 + (a1 - a0) * i / n, y) for i in range(n + 1)]


# ------------------------------------------------------------------ parts
SRC = {}                        # number in the face layer "src" -> "k_deck:125 < k_deck:300" (k_audit names it)
_src = {}


def source():
    """Number of the place in the k_* modules that draws the current shape."""
    f, at = sys._getframe(2), []
    while f and len(at) < 3:
        file = os.path.basename(f.f_code.co_filename)
        if file.startswith("k_") and file not in ("k_kit.py", "k_build.py") and f.f_code.co_name not in ("add", "add_at", "rivets_at", "<lambda>"):
            at.append("%s:%d" % (file[:-3], f.f_lineno))
        f = f.f_back
    text = " < ".join(at)
    if text not in _src:
        _src[text] = len(_src) + 1
        SRC[_src[text]] = text
    return _src[text]


def barrel_out(p):
    """Away from the barrel axis at Unity point p."""
    return B((p.x, 0, p.z))


class Part:
    """One exported object. d = detail level (0 silhouette, 1 secondary, 2 fine); LODn keeps d <= 2 - n."""

    def __init__(self, model, name, coll, pivot=(0, 0, 0), props=None, collider=False):
        self.model, self.name, self.coll = model, name + SUFFIX, coll
        self.pivot = Vector(pivot)
        self.props = dict(props or {})
        self.collider = collider
        self.bm = bmesh.new()
        self.wear = self.bm.faces.layers.float.new("wear")
        self.src = self.bm.faces.layers.int.new("src")
        self.colors = []
        self.obj = None
        self.mesh_transform = None
        model.parts.append(self)

    def _slot(self, c):
        if c not in PALETTE:
            raise KeyError("unknown colour " + c)
        if c not in self.colors:
            self.colors.append(c)
        return self.colors.index(c)

    def add(self, geo, m, color, bev=0.0, d=0, wear=0.0, angle=40.0, segments=1, outward=None):
        """outward: for open strips, a function Unity point -> Blender direction the faces must look to."""
        if d > 2 - CUR_LOD:
            return self
        verts, faces = geo
        bm = self.bm
        mm = m if m is not None else Matrix.Identity(4)
        new = [bm.verts.new(B(mm @ Vector(v))) for v in verts]
        slot, src = self._slot(color), source()
        made = []
        for f in faces:
            try:
                face = bm.faces.new([new[i] for i in f])
            except ValueError:
                continue
            face.material_index = slot
            face[self.wear] = wear
            face[self.src] = src
            made.append(face)
        if made:
            bmesh.ops.recalc_face_normals(bm, faces=made)
            if outward is not None:
                for face in made:
                    face.normal_update()
                if sum(f.normal.dot(outward(U(f.calc_center_median()))) for f in made) < 0:
                    bmesh.ops.reverse_faces(bm, faces=made)
        if bev > 0 and BEVEL and CUR_LOD == 0 and d < 2 and made and not self.collider:
            bm.normal_update()
            edges = {e for f in made for e in f.edges}
            sharp = [e for e in edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(angle)]
            if sharp:
                bmesh.ops.bevel(bm, geom=sharp, offset=bev, offset_type='OFFSET', segments=segments if CUR_LOD == 0 else 1,
                                profile=0.5, affect='EDGES', clamp_overlap=True, material=slot)
        return self

    # shapes (Unity space) ----------------------------------------------
    def box(self, pos, size, color, rot=(0, 0, 0), bev=None, d=0, m=None, wear=0.0, segments=1):
        bev = auto_bev(size) if bev is None else bev
        M = (m if m is not None else Matrix.Identity(4)) @ trs(pos, rot, size)
        return self.add(geo_box(), M, color, bev, d, wear, segments=segments)

    def beam(self, p0, p1, w, h, color, up=(0, 1, 0), bev=None, d=0, wear=0.0):
        bev = auto_bev((w, h)) if bev is None else bev
        return self.add(geo_box(), beam_matrix(p0, p1, w, h, up), color, bev, d, wear)

    def cyl(self, pos, r, h, color, n=16, rot=(0, 0, 0), r_top=None, bev=0.0, d=0, m=None, wear=0.0):
        rt = r if r_top is None else r_top
        prof = [(0, -h / 2), (r, -h / 2), (rt, h / 2), (0, h / 2)]
        M = (m if m is not None else Matrix.Identity(4)) @ trs(pos, rot)
        return self.add(geo_lathe(prof, seg(n)), M, color, bev, d, wear)

    def rod(self, p0, p1, r, color, n=8, bev=0.0, d=0, wear=0.0):
        p0, p1 = Vector(p0), Vector(p1)
        ln = (p1 - p0).length
        prof = [(0, 0), (r, 0), (r, ln), (0, ln)]
        return self.add(geo_lathe(prof, seg(n)), axis_matrix(p0, p1 - p0), color, bev, d, wear)

    def lathe(self, profile, color, pos=(0, 0, 0), n=24, closed=False, a0=0.0, a1=360.0, bev=0.0, d=0, m=None, wear=0.0,
              caps=True):
        k = n if (a1 - a0) >= 359.999 else max(1, int(round(n * (a1 - a0) / 360.0)))
        M = (m if m is not None else Matrix.Identity(4)) @ Matrix.Translation(Vector(pos))
        return self.add(geo_lathe(profile, seg(k) if (a1 - a0) >= 359.999 else max(1, int(round(seg(n) * (a1 - a0) / 360.0))),
                                  closed, a0, a1, caps), M, color, bev, d, wear)

    def ring(self, r0, r1, y0, y1, color, n=32, a0=0.0, a1=360.0, pos=(0, 0, 0), bev=0.0, d=0, wear=0.0, m=None):
        prof = [(r0, y0), (r1, y0), (r1, y1), (r0, y1)]
        return self.lathe(prof, color, pos, n, True, a0, a1, bev, d, m, wear)

    def prism(self, poly, w0, w1, color, m=None, bev=0.0, d=0, wear=0.0, segments=1):
        return self.add(geo_prism(poly, w0, w1), m, color, bev, d, wear, segments=segments)

    def frame_prism(self, outer, inset, w0, w1, color, m=None, bev=0.0, d=0, wear=0.0):
        """Plate with a real cut-out (lightening hole): outline `outer`, hole = outline inset by `inset`."""
        if CUR_LOD == 2:
            return self.prism(outer, w0, w1, color, m, 0, d, wear)
        inner = list(inset) if isinstance(inset, (list, tuple)) else poly_inset(outer, inset)
        return self.add(geo_frame_prism(outer, inner, w0, w1), m, color, bev, d, wear)

    def sweep(self, points, section, color, caps=True, closed=False, up=(0, 1, 0), bev=0.0, d=0, wear=0.0, scales=None):
        return self.add(geo_sweep(points, section, caps, closed, up, scales), None, color, bev, d, wear)

    def bolt(self, pos, normal, color="steel", r=0.05, h=0.04, d=2):
        """Hex bolt head on a surface (Unity space)."""
        return self.rivets([(pos, normal)], r, h, color, 6, d, 0.3)

    def rivets(self, items, r=0.06, h=0.045, color="steel_dark", n=5, d=2, wear=0.4):
        """Batch of domed rivet heads: items = [(position, outward normal)]. Open at the base, no operator per head.
        n = 4 gives the cheap head for places nobody stands next to: a flat five-sided cone (5 triangles)."""
        cone, n = n == 4, 5 if n == 4 else n
        if d > 2 - CUR_LOD or not items:
            return self
        bm, slot, src = self.bm, self._slot(color), source()
        for pos, normal in items:
            m = axis_matrix(Vector(pos) - Vector(normal).normalized() * 0.016, normal)
            low = [bm.verts.new(B(m @ Vector((r * c, 0, r * s)))) for c, s in circle(1.0, n)]
            if cone:
                tip = bm.verts.new(B(m @ Vector((0, h + 0.012, 0))))
                faces = [bm.faces.new([low[k], low[(k + 1) % n], tip]) for k in range(n)]
            top = [] if cone else [bm.verts.new(B(m @ Vector((r * 0.62 * c, h + 0.012, r * 0.62 * s)))) for c, s in circle(1.0, n)]
            if not cone:
                faces = [bm.faces.new([low[k], low[(k + 1) % n], top[(k + 1) % n], top[k]]) for k in range(n)]
                faces.append(bm.faces.new(top))
            faces[-1].normal_update()
            flip = faces[-1].normal.dot(B(Vector(normal))) < 0
            for f in faces:
                if flip:
                    f.normal_flip()
                f.material_index = slot
                f[self.wear] = wear
                f[self.src] = src
        return self

    def skin(self, profile, color, n=48, d=0, wear=0.2):
        """Open lathe strip for shapes whose inner side is buried (no faces where nobody looks)."""
        return self.add(geo_lathe(profile, seg(n), False, caps=False), None, color, 0, d, wear, outward=barrel_out)

    def hazard(self, p0, p1, w, n, y=0.03, d=1, m=None):
        """Alternating yellow / graphite stripes painted on a surface between two points."""
        p0, p1 = Vector(p0), Vector(p1)
        for i in range(n):
            a, b = p0.lerp(p1, i / n), p0.lerp(p1, (i + 1) / n)
            self.beam(a + Vector((0, y, 0)), b + Vector((0, y, 0)), w, 0.03, "hazard" if i % 2 == 0 else "graphite_dark",
                      bev=0, d=d, wear=0.5)
        return self

    # output ---------------------------------------------------------------
    def finish(self, root):
        bm = self.bm
        if not bm.verts:
            bm.free()
            return None
        if self.mesh_transform is not None:
            bm.transform(self.mesh_transform)
        bmesh.ops.dissolve_degenerate(bm, edges=list(bm.edges), dist=0.00005)
        loose = [v for v in bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(bm, geom=loose, context='VERTS')
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4], quad_method='BEAUTY', ngon_method='BEAUTY')
        piv = B(self.pivot)
        bmesh.ops.translate(bm, verts=bm.verts, vec=-piv)
        wear_faces = [f[self.wear] for f in bm.faces]
        if not self.collider:
            uv = bm.loops.layers.uv.new("UVMap")
            bm.normal_update()
            for f in bm.faces:
                n = f.normal
                ax = max(range(3), key=lambda i: abs(n[i]))
                for lp in f.loops:
                    c = lp.vert.co + piv
                    lp[uv].uv = (c.y, c.z) if ax == 0 else ((c.x, c.z) if ax == 1 else (c.x, c.y))
        mesh = bpy.data.meshes.new(self.name)
        bm.to_mesh(mesh)
        bm.free()
        obj = bpy.data.objects.new(self.name, mesh)
        self.coll.objects.link(obj)
        if self.collider:
            obj.display_type = 'WIRE'
            obj.hide_render = True
            obj["ph_collider"] = True
        else:
            for p in mesh.polygons:
                p.use_smooth = True
            mesh.set_sharp_from_angle(angle=math.radians(36))
            for c in self.colors:
                mesh.materials.append(material(c))
            attr = mesh.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
            cols = []
            for p in mesh.polygons:
                rgb = PALETTE[self.colors[p.material_index]][1]
                cols.extend((rgb[0], rgb[1], rgb[2], 1.0) * p.loop_total)
            attr.data.foreach_set("color_srgb", cols)
            mesh.color_attributes.active_color = attr
            mesh.color_attributes.render_color_index = 0
            fw = mesh.attributes.new("wear", 'FLOAT', 'FACE')
            fw.data.foreach_set("value", wear_faces)
        obj.parent = root
        obj.location = piv
        for k, v in self.props.items():
            obj[k] = v
        self.obj = obj
        return obj


def auto_bev(size):
    m = min(abs(s) for s in size)
    return 0.0 if m < 0.15 else min(m * 0.14, 0.09)


def beam_matrix(p0, p1, w, h, up=(0, 1, 0)):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    ln = d.length
    z = d.normalized()
    upv = Vector(up)
    if abs(z.dot(upv.normalized())) > 0.98:
        upv = Vector((1, 0, 0)) if abs(z.x) < 0.9 else Vector((0, 0, 1))
    x = upv.cross(z).normalized()
    y = z.cross(x).normalized()
    mid = (p0 + p1) / 2
    return Matrix(((x.x * w, y.x * h, z.x * ln, mid.x), (x.y * w, y.y * h, z.y * ln, mid.y),
                   (x.z * w, y.z * h, z.z * ln, mid.z), (0, 0, 0, 1)))


def axis_matrix(origin, axis):
    """Frame whose local +Y points along `axis` (lathes revolve around local Y)."""
    yv = Vector(axis).normalized()
    ref = Vector((0, 0, 1)) if abs(yv.z) < 0.9 else Vector((1, 0, 0))
    x = ref.cross(yv).normalized()
    z = x.cross(yv).normalized()
    m = Matrix((x, yv, z)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


class Model:
    def __init__(self, colls, root):
        self.parts, self.empties, self.colls, self.root = [], [], colls, root

    def part(self, name, coll, pivot=(0, 0, 0), props=None):
        return Part(self, name, self.colls[coll], pivot, props)

    def empty(self, name, coll, pivot, props=None):
        """A part without a mesh (marker); written to LOD0 only."""
        if CUR_LOD == 0:
            self.empties.append((name, self.colls[coll], Vector(pivot), dict(props or {})))

    def finish_empties(self):
        for name, coll, pivot, props in self.empties:
            obj = bpy.data.objects.new(name, None)
            obj.empty_display_size = 0.4
            coll.objects.link(obj)
            obj.parent = self.root
            obj.location = B(pivot)
            for k, v in props.items():
                obj[k] = v

    def col(self, name, pivot=(0, 0, 0), props=None):
        return Part(self, name, self.colls["COL"], pivot, props, collider=True)

    def col_box(self, name, pos, size, rot=(0, 0, 0), props=None):
        c = self.col(name, pos, props)
        c.add(geo_box(), trs(pos, rot, size), "graphite")
        return c

    def col_rail(self, name, p, q, high, before=0.0, after=0.0, props=None, thick=0.2):
        """Railing from p to q (its foot line), `high` metres up; upright ends also when it falls, `before` / `after` longer."""
        p, q = Vector(p), Vector(q)
        along = (q - p).normalized()
        p, q = p - along * before, q + along * after
        run = q - p
        across = Vector((run.z, 0, -run.x)).normalized() * thick
        c = self.col(name, tuple((p + q) / 2 + Vector((0, high / 2, 0))), props)
        c.add(geo_box(), Matrix.Translation(c.pivot) @ Matrix((across, (0, high, 0), run)).transposed().to_4x4(), "graphite")
        return c

    def col_cyl(self, name, pos, r, h, n=16, props=None):
        c = self.col(name, pos, props)
        c.add(geo_lathe([(0, -.5), (.5, -.5), (.5, .5), (0, .5)], n), trs(pos, (0, 0, 0), (2 * r, h, 2 * r)), "graphite")
        return c

# ------------------------------------------------------------------ review materials (imitate the worn shader)
ROLES = dict(steel=(.46, .48, .50), iron=(.22, .22, .23), paint=(.26, .42, .42), warn=(.70, .55, .27), rust=(.50, .25, .13))


def _smooth(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def _mix(a, b, t):
    return tuple(p + (q - p) * t for p, q in zip(a, b))


def palette_map(rgb):
    """Port of Art/IndustrialPalette.Map: (sRGB colour in the game, paint left)."""
    h, s, v = colorsys.rgb_to_hsv(*rgb)
    luma = rgb[0] * .3 + rgb[1] * .59 + rgb[2] * .11
    metal = _mix(ROLES["iron"], ROLES["steel"], _smooth(.12, .8, luma))
    metal = tuple(c * (.85 + .15 * min(1, luma / .2)) for c in metal)
    painted = _smooth(.36, .55, s) * _smooth(.1, .22, s * v)
    if painted <= 0:
        return metal, 0.0

    def band(lo, hi, soft):
        return _smooth(0, 1, min(min(1, max(0, (h - lo + soft) / soft)), 1 - min(1, max(0, (h - hi) / soft))))
    faded = colorsys.hsv_to_rgb(h, s * .55, v * .8)
    warm, petrol = band(.045, .17, .03), band(.4, .54, .04)
    pull = max(warm, petrol)
    paint = _mix(faded, ROLES["warn"] if warm >= petrol else ROLES["paint"], pull * .85)
    k = 1 + (min(1.1, max(.45, (v / .9) ** .8)) - 1) * pull
    cover = .7 + ((.5 if warm >= petrol else .55) - .7) * pull
    return _mix(metal, tuple(c * k for c in paint), painted), cover * painted


def material(key):
    name, rgb, cls, rough, metal = PALETTE[key]
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nodes, links = nt.nodes, nt.links
    bsdf = nodes.get("Principled BSDF")
    industrial = cls in (METAL, WORN_PAINT, ANTI_SLIP) and key != "white"
    shown, cover = palette_map(rgb) if industrial else (rgb, 1.0)
    lin = tuple(srgb_to_linear(c) for c in shown)
    mat.diffuse_color = (*lin, 1.0)

    def math_node(op, a, b=None, c=None, clamp=False):
        n = nodes.new("ShaderNodeMath")
        n.operation = op
        n.use_clamp = clamp
        for i, x in enumerate((a, b, c)):
            if x is None:
                continue
            if isinstance(x, (int, float)):
                n.inputs[i].default_value = x
            else:
                links.new(x, n.inputs[i])
        return n.outputs[0]

    def mix(fac, a, b, blend='MIX'):
        n = nodes.new("ShaderNodeMix")
        n.data_type = 'RGBA'
        n.blend_type = blend
        for sock, x in (("Factor", fac), ("A", a), ("B", b)):
            if isinstance(x, (int, float)):
                n.inputs[sock].default_value = x
            elif isinstance(x, tuple):
                n.inputs[sock].default_value = (*x, 1.0)
            else:
                links.new(x, n.inputs[sock])
        return n.outputs["Result"]

    def noise(scale, stretch=None):
        co = nodes.new("ShaderNodeNewGeometry").outputs["Position"]
        if stretch:
            mp = nodes.new("ShaderNodeMapping")
            mp.inputs["Scale"].default_value = stretch
            links.new(co, mp.inputs[0])
            co = mp.outputs[0]
        n = nodes.new("ShaderNodeTexNoise")
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = 5
        links.new(co, n.inputs["Vector"])
        return n.outputs[0]
    col = nodes.new("ShaderNodeVertexColor")
    col.layer_name = "Col"
    ao = math_node('MULTIPLY_ADD', col.outputs["Alpha"], 0.75, 0.25)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal * 0.5
    if industrial:
        surf = nodes.new("ShaderNodeUVMap")
        surf.uv_map = "Surface"
        sep = nodes.new("ShaderNodeSeparateXYZ")
        links.new(surf.outputs[0], sep.inputs[0])
        edge = sep.outputs["Y"]
        grunge = math_node('MULTIPLY_ADD', noise(2.2), 2.2, -0.6, True)
        fine = noise(9.0)
        steel = tuple(srgb_to_linear(c) * 0.82 for c in ROLES["steel"])
        bare = mix(min(1.0, cover * 4), lin, steel)
        bare = mix(math_node('MULTIPLY', edge, 0.35), bare, (0.42, 0.44, 0.47))
        ero = math_node('MULTIPLY', math_node('ADD', math_node('MULTIPLY', edge, 1.05), math_node('MULTIPLY', grunge, 0.75)), 0.75)
        remain = math_node('SMOOTH_MIN', 1.0, math_node('MULTIPLY', math_node('SUBTRACT', cover * 1.35 + 0.22 - 0.46, ero), 12.5), 0.05, True)
        out = mix(remain, bare, lin)
        pits = math_node('MULTIPLY', math_node('SUBTRACT', fine, 0.56), 6.0, None, True)
        streak = math_node('MULTIPLY', math_node('SUBTRACT', noise(1.6, (1.4, 1.4, 0.12)), 0.55), 5.0, None, True)
        cav = math_node('MULTIPLY', math_node('SUBTRACT', 1.0, col.outputs["Alpha"]), 1.2, None, True)
        rust = math_node('MULTIPLY', math_node('ADD', math_node('MULTIPLY', pits, 0.45), math_node('MULTIPLY', streak, 0.4)),
                         math_node('ADD', math_node('MULTIPLY', cav, 0.6), 0.45), None, True)
        out = mix(rust, out, tuple(srgb_to_linear(c) for c in ROLES["rust"]))
        out = mix(1.0, out, math_node('MULTIPLY', ao, math_node('MULTIPLY_ADD', grunge, 0.35, 0.75)), 'MULTIPLY')
        links.new(out, bsdf.inputs["Base Color"])
        bump = nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = 0.25
        bump.inputs["Distance"].default_value = 0.03
        links.new(fine, bump.inputs["Height"])
        links.new(bump.outputs[0], bsdf.inputs["Normal"])
    else:
        links.new(mix(1.0, lin, ao, 'MULTIPLY'), bsdf.inputs["Base Color"])
    if key in EMISSION:
        bsdf.inputs["Emission Color"].default_value = (*lin, 1.0)
        bsdf.inputs["Emission Strength"].default_value = EMISSION[key]
    if key in ("field", "glass"):
        bsdf.inputs["Alpha"].default_value = 0.25
    mat["ph_field_finish_class"] = cls + 1
    return mat


# ------------------------------------------------------------------ surface bake (AO, classes, edge / wear)
def _hemisphere(n):
    dirs = []
    golden = math.pi * (3 - math.sqrt(5))
    for i in range(n):
        z = 1 - (i + 0.5) / n
        r = math.sqrt(max(0, 1 - z * z))
        a = i * golden
        dirs.append(Vector((math.cos(a) * r, math.sin(a) * r, max(0.08, z))).normalized())
    return dirs


def bake_surface(objs, reach=1.2, rays=14, strength=0.85):
    """Vertex AO into the alpha of "Col", class + edge / wear mask into the UV set "Surface". A part with k_tile (metres) is
    stacked along y by the game: it only sees itself and its neighbours in the stack, else the shade of the place where the
    one modelled piece stands would come back in every piece. The mark is taken off again, it is not for the game."""
    meshes = [o for o in objs if o.type == 'MESH' and not o.get("ph_collider")]
    verts, polys = [], []
    for o in meshes:
        mw = o.matrix_world
        base = len(verts)
        verts.extend(mw @ v.co for v in o.data.vertices)
        polys.extend([base + i for i in p.vertices] for p in o.data.polygons)
    bvh = BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=0.0)
    dirs = _hemisphere(rays)
    whole = bvh
    for o in meshes:
        me = o.data
        mw = o.matrix_world
        bvh = whole
        if o.get("k_tile"):
            step = B((0, o["k_tile"], 0))
            del o["k_tile"]
            n = len(me.vertices)
            bvh = BVHTree.FromPolygons([mw @ v.co + step * k for k in (-1, 0, 1) for v in me.vertices],
                                       [[k * n + i for i in p.vertices] for k in range(3) for p in me.polygons], all_triangles=False, epsilon=0.0)
        rot = mw.to_3x3().normalized()
        ao = []
        for v in me.vertices:
            p = mw @ v.co
            n = (rot @ v.normal).normalized()
            t = n.orthogonal().normalized()
            b = n.cross(t)
            hit = 0.0
            origin = p + n * 0.004
            for d in dirs:
                w = t * d.x + b * d.y + n * d.z
                loc, _, _, dist = bvh.ray_cast(origin, w, reach)
                if loc is not None:
                    hit += 1 - (dist / reach) * 0.6
            ao.append(max(0.0, 1 - strength * hit / len(dirs)))
        if o.get("ph_lit"):
            # Contents behind glass: the rays only ever see their own container and would bake them black.
            ao = [1.0] * len(me.vertices)
        bm = bmesh.new()
        bm.from_mesh(me)
        edge = [0.0] * len(bm.verts)
        for e in bm.edges:
            if len(e.link_faces) != 2 or not e.is_convex:
                continue
            k = min(1.0, max(0.0, (e.calc_face_angle(0) - math.radians(20)) / math.radians(45)))
            for v in e.verts:
                edge[v.index] = max(edge[v.index], k)
        bm.free()
        loops = me.loops
        vidx = [0] * len(loops)
        loops.foreach_get("vertex_index", vidx)
        col = me.color_attributes.get("Col")
        data = [0.0] * (len(loops) * 4)
        col.data.foreach_get("color_srgb", data)
        for i, vi in enumerate(vidx):
            data[i * 4 + 3] = ao[vi]
        col.data.foreach_set("color_srgb", data)
        classes, caps = [], []
        for m in me.materials:
            key = next(k for k, v in PALETTE.items() if v[0] == m.name)
            classes.append(PALETTE[key][2])
            caps.append(MASK_CAP.get(key, 1.0))
        wear = [0.0] * len(me.polygons)
        if "wear" in me.attributes:
            me.attributes["wear"].data.foreach_get("value", wear)
        uv = me.uv_layers.new(name="Surface")
        flat = []
        for poly in me.polygons:
            cls = classes[poly.material_index]
            # The mask is interpolated over the face: on a wide face without inner vertices it would wear off all the
            # paint, so only narrow faces (bevels, strips, rivets) carry the full edge value.
            verts_p = [me.vertices[i].co for i in poly.vertices]
            around = sum((verts_p[i] - verts_p[i - 1]).length for i in range(len(verts_p)))
            narrow = min(1.0, 0.09 / max(1e-4, 2 * poly.area / max(1e-4, around)))
            for li in range(poly.loop_start, poly.loop_start + poly.loop_total):
                vi = vidx[li]
                if cls == ANTI_SLIP:
                    mask = wear[poly.index]
                else:
                    e = edge[vi] * narrow
                    mask = min(caps[poly.material_index], e * 0.65 + wear[poly.index] * (0.4 + 0.6 * e))
                flat.extend((cls + 1, mask))
        uv.data.foreach_set("uv", flat)
        me.uv_layers.active = me.uv_layers["UVMap"]


# ------------------------------------------------------------------ scene helpers
def get_coll(name, parent):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        parent.children.link(c)
    return c


def clear_all():
    for coll in (bpy.data.objects, bpy.data.meshes, bpy.data.materials, bpy.data.cameras, bpy.data.lights,
                 bpy.data.images, bpy.data.actions):
        for item in list(coll):
            if coll is bpy.data.images and item.name in ("Render Result", "Viewer Node"):
                continue
            coll.remove(item)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for ng in list(bpy.data.node_groups):
        bpy.data.node_groups.remove(ng)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 1.0


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons) if o.type == 'MESH' else 0

def random_seed(k):
    random.seed(k)


def rframe(a, r=0.0, y=0.0):
    """Frame at polar(r, a, y): local x points away from the tower, y up, z tangential (x cross y)."""
    return frame(polar(r, a, y), polar(1, a), (0, 1, 0))


def yflip_frame(origin=(0, 0, 0)):
    """Maps a prism outline drawn in (x, z) and extruded along local z onto world (x, z) extruded along y."""
    m = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    m.translation = Vector(origin)
    return m


def unity_rotation_y(deg):
    """A rotation about Unity Y as the equivalent matrix in Blender space (for mesh_transform)."""
    ex, ey, ez = B((1, 0, 0)), B((0, 1, 0)), B((0, 0, 1))
    C = Matrix(((ex.x, ey.x, ez.x, 0), (ex.y, ey.y, ez.y, 0), (ex.z, ey.z, ez.z, 0), (0, 0, 0, 1)))
    R = Matrix.Rotation(math.radians(deg), 4, 'Y')
    return C @ R @ C.inverted()


def path_frames(points, up=(0, 1, 0)):
    """(point, tangent, x, y) along a polyline, the same frames geo_sweep uses (x = up cross t, y = t cross x)."""
    pts = [Vector(p) for p in points]
    upv = Vector(up)
    out = []
    for i, p in enumerate(pts):
        if i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            t = (pts[i] - pts[i - 1]).normalized()
        else:
            t = ((p - pts[i - 1]).normalized() + (pts[i + 1] - p).normalized()).normalized()
        ref = upv if abs(t.dot(upv)) < 0.97 else Vector((1, 0, 0))
        x = ref.cross(t).normalized()
        y = t.cross(x).normalized()
        out.append((p, t, x, y))
    return out


def basis(origin, x, y, z):
    """Matrix with the given column vectors (not necessarily right-handed) and translation."""
    m = Matrix((Vector(x), Vector(y), Vector(z))).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


EXPORT_SLOTS = ("SE_Finish", "SE_Glow", "SE_Field", "SE_PortTint")


def export_slot(mat_name):
    """Material slot of the exported FBX: the game shades everything from vertex colour + class UV, so all opaque
    paint shares one slot (one draw call per part); emissive, see-through and tinted parts keep their own."""
    if mat_name.startswith("SE_Glow"):
        return "SE_Glow"
    if mat_name.startswith("SE_Field"):
        return "SE_Field"
    if mat_name == "SE_PortTint":
        return "SE_PortTint"
    return "SE_Finish"


def collapse_for_export(objs):
    """Swaps each mesh to a copy with merged export slots; returns the list to restore afterwards."""
    slot_mats = {}
    for n in EXPORT_SLOTS:
        m = bpy.data.materials.get(n) or bpy.data.materials.new(n)
        m["ph_export_slot"] = True
        slot_mats[n] = m
    restore = []
    for o in objs:
        if o.type != 'MESH' or not o.data.materials:
            continue
        src = o.data
        new_names = []
        for m in src.materials:
            n = export_slot(m.name if m else "")
            if n not in new_names:
                new_names.append(n)
        remap = [new_names.index(export_slot(m.name if m else "")) for m in src.materials]
        me = src.copy()
        # Read the indices first: clearing the material list resets every face to slot 0.
        idx = [0] * len(src.polygons)
        src.polygons.foreach_get("material_index", idx)
        me.materials.clear()
        for n in new_names:
            me.materials.append(slot_mats[n])
        me.polygons.foreach_set("material_index", [remap[i] for i in idx])
        restore.append((o, src))
        o.data = me
    return restore


def restore_after_export(restore):
    for o, src in restore:
        tmp = o.data
        o.data = src
        bpy.data.meshes.remove(tmp)
    for n in EXPORT_SLOTS:
        m = bpy.data.materials.get(n)
        if m and m.users == 0:
            bpy.data.materials.remove(m)
