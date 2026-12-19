"""Shared helpers of g02_vermessung, g03_teleporter and g04_depot (on top of gebaeude_kit, which stays untouched).

  * moving()      r.moving() for every row the game's motion table knows (Art/PartMotion.cs): besides Spin, Turn and Slide
                  also Sway, Bob and Swell, and the signals of BuildingRig (always, power, work, door, gate, progress, fill,
                  reach). The kit's preview only knows the first three moves; the others are written to the manifest as they
                  are and rest (or barely turn) in the working picture;
  * frames        plan / side / face pens (u, v, w) for the usual building planes;
  * small units   status lamp, level marks, beacon, framed fan, torus, glow strips, cable runs, screens.
"""
import math

from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import K, PLAN, Pen, X, Y, Z, axis_frame, bone_frame, trs  # noqa: F401

K.PALETTE.update({
    "glow_violet": (G.hexc("#B48CFF"), K.CRYSTAL),
    "glow_mint": (G.hexc("#7DFFD0"), K.CRYSTAL),
    "glow_green": (G.hexc("#8CF55A"), K.CRYSTAL),
    "teal": (G.hexc("#2AA7A4"), K.PAINTED),
    "teal_dark": (G.hexc("#1B6F70"), K.PAINTED),
    "navy": (G.hexc("#2E3F6E"), K.PAINTED),
    "lilac": (G.hexc("#8C79C9"), K.PAINTED),
})

SIGNAL = {"always": "always", "power": "power", "work": "working", "working": "working", "door": "door", "gate": "gate",
          "progress": "progress", "fill": "fill", "reach": "swing", "swing": "swing"}
UNIT = {"Spin": "deg/s", "Turn": "deg", "Slide": "m", "Sway": "deg", "Bob": "m", "Swell": "share"}


def moving(r, name, pivot, parent, move, axis, amount, signal, hint, bright=False):
    """r.moving() with the full motion table (see the module text). Returns the part."""
    sig = SIGNAL[signal]
    kit_move = move if move in ("Spin", "Turn", "Slide") else "Turn"
    kit_sig = sig if sig in G.SIGNALS else "progress"
    part = r.moving(name, pivot, parent, kit_move, axis, amount if kit_move == move else 0.0, kit_sig, hint, bright)
    if r.lod == 0 and (kit_move != move or kit_sig != sig):
        m = r.motion[name]
        m.update(move=move, signal=sig, amount=amount, unit=UNIT[move])
        m["range"] = None if move == "Spin" else sorted((-amount, amount)) if move in ("Sway", "Bob") or sig == "swing" \
            else sorted((0.0, amount))
    return part


# ------------------------------------------------------------------ pens
def plan(part, y=0.0, inside=False, m=None):
    """u = x, v = z, w = height above y."""
    return Pen(part, Matrix.Translation((0, y, 0)) @ PLAN @ (m or Matrix.Identity(4)), inside)


def side(part, x=0.0, inside=False):
    """u = z, v = y, w = x measured from x."""
    return Pen(part, bone_frame((x, 0, 0), Z, Y, X), inside)


def face(part, z=0.0, inside=False, back=False):
    """u = x, v = y, w = outward from the plane z (back: outward = -z, u = -x)."""
    return Pen(part, bone_frame((0, 0, z), (-1, 0, 0), Y, (0, 0, -1)) if back else bone_frame((0, 0, z), X, Y, Z), inside)


# ------------------------------------------------------------------ shapes
def torus(pen, c, axis, R, r, color, n=48, m=10, lv=None):
    """Closed ring tube around `axis` through c (local coordinates of the pen)."""
    lod = pen.lod
    n = max(12, int(n * (1, 0.5, 0.3)[lod]))
    m = max(4, int(m * (1, 0.6, 0.5)[lod]))
    frame = axis_frame(pen.at(c), pen.turn @ Vector(axis))
    path = [tuple(frame @ Vector((R * math.cos(2 * math.pi * k / n), R * math.sin(2 * math.pi * k / n), 0))) for k in range(n)]
    pen.put(K.geo_sweep(path, K.circle(r, m), caps=False, closed=True), Matrix.Identity(4), color, 0.0, lv=lv)


def arc_tube(pen, c, axis, R, r, a0, a1, color, n=24, m=8, lv=None):
    """Open part of a torus from angle a0 to a1 (degrees, in the frame of axis_frame)."""
    lod = pen.lod
    n = max(4, int(n * (1, 0.5, 0.3)[lod]))
    frame = axis_frame(pen.at(c), pen.turn @ Vector(axis))
    path = [tuple(frame @ Vector((R * math.cos(math.radians(a0 + (a1 - a0) * k / n)), R * math.sin(math.radians(a0 + (a1 - a0) * k / n)), 0)))
            for k in range(n + 1)]
    pen.put(K.geo_sweep(path, K.circle(r, max(4, int(m * (1, 0.6, 0.5)[lod]))), caps=True), Matrix.Identity(4), color, 0.0, lv=lv)


def ball(pen, c, r, color, n=16, squash=1.0, lv=None):
    rows = max(4, n // 2)
    prof = [(0, -r * squash)] + [(r * math.sin(math.pi * k / rows), -r * squash * math.cos(math.pi * k / rows)) for k in range(1, rows)] + [(0, r * squash)]
    pen.lathe(c, Y, prof, color, n, lv=lv)


def glow_strip(pen, u, v, w, color="glow_cyan", back="graphite_dark", lv=0):
    """Light strip in a dark channel (pen plane)."""
    du, dv = u[1] - u[0], v[1] - v[0]
    e = 0.025
    pen.span((u[0] - e, u[1] + e) if du > dv else (u[0] - e, u[1] + e), (v[0] - e, v[1] + e), (w, w + 0.02), back, 0.0, lv=lv)
    pen.span(u, v, (w + 0.01, w + 0.032), color, 0.0, lv=lv)


def screen_bars(pen, u0, v0, w, cols, colors=("glow_cyan",), width=0.045, gap=0.03, height=0.25, lv=0):
    """Little bar diagram on a screen (pen plane, standing on (u0, v0))."""
    for k in range(cols):
        h = height * (0.35 + 0.65 * abs(math.sin(k * 1.7 + 0.4)))
        pen.span((u0 + k * (width + gap), u0 + k * (width + gap) + width), (v0, v0 + h), (w, w + 0.01), colors[k % len(colors)], 0.0, lv=lv)


def cable_run(pen, points, r=0.018, colors=("hose", "safety", "sky"), spacing=0.045, lv=0):
    """Bundle of parallel cables, offset sideways (local x of each segment's plane is approximated by world x/z)."""
    for k, c in enumerate(colors):
        off = (k - (len(colors) - 1) / 2) * spacing
        pen.hose([(p[0] + off, p[1], p[2]) for p in points], r, c, 0.08, 6, lv=lv)


# ------------------------------------------------------------------ units
def status_lamp(r, body, pos, post_from=None, cage=True):
    """Statuslampe (white, tinted by the game) on a collar; optional post from y = post_from below it."""
    x, y, z = pos
    b = Pen(body)
    if post_from is not None:
        b.tube((x, post_from, z), (x, y - 0.2, z), 0.05, "chrome", 10, lv=1)
        for t in (0.3, 0.7):
            yy = post_from + (y - 0.2 - post_from) * t
            b.ring((x, yy, z), Y, 0.05, 0.07, -0.03, 0.03, "safety", 10, lv=0)
    b.lathe((x, y - 0.26, z), Y, [(0.06, 0), (0.16, 0.02), (0.17, 0.08), (0.15, 0.1), (0, 0.11)], "graphite", 16, lv=1)
    b.ring((x, y - 0.18, z), Y, 0.13, 0.175, 0.0, 0.035, "safety", 16, lv=0)
    if cage:
        for k in range(4):
            a = math.radians(45 + k * 90)
            c, s = math.cos(a) * 0.17, math.sin(a) * 0.17
            b.hose([(x + c, y - 0.16, z + s), (x + c, y + 0.1, z + s), (x, y + 0.2, z)], 0.011, "graphite", 0.07, 5, lv=0)
    p = r.part("Statuslampe", pivot=pos, parent=body)
    Pen(p).lathe((x, y - 0.16, z), Y, [(0, 0), (0.13, 0.0), (0.145, 0.06), (0.145, 0.2), (0.11, 0.29), (0.05, 0.33), (0, 0.34)], "lamp", 18, lv=2)
    return p


def level_marks(r, body, pos, step, count=3):
    """Stufe1..n on a dark holder facing +z (part origin = centre of the mark)."""
    x, y, z = pos
    b = Pen(body)
    b.box((x, y, z - 0.035), (count * step + 0.1, 0.2, 0.03), "graphite_dark", bevel=0.008, lv=1)
    for i in range(count):
        px = x + (i - (count - 1) / 2) * step
        p = r.part(f"Stufe{i + 1}", pivot=(px, y, z), parent=body)
        q = Pen(p)
        q.box((px, y, z), (step * 0.8, 0.13, 0.05), "safety", bevel=0.01, lv=1)
        q.plate([(px - 0.06, y - 0.03), (px, y + 0.035), (px + 0.06, y - 0.03), (px + 0.035, y - 0.03), (px, y + 0.005), (px - 0.035, y - 0.03)],
                z + 0.025, z + 0.034, "hazard", 0, lv=0)


def beacon(r, body, name, foot, signal="power", speed=180, color="glow_amber"):
    """Rotating warning beacon: dark foot on `body`, the reflector `name` turns about y."""
    x, y, z = foot
    b = Pen(body)
    b.lathe((x, y, z), Y, [(0.1, 0), (0.12, 0.02), (0.12, 0.08), (0.09, 0.1), (0, 0.1)], "graphite", 14, lv=1)
    b.ring((x, y + 0.07, z), Y, 0.1, 0.13, 0, 0.03, "safety", 14, lv=0)
    for a in range(0, 360, 90):
        c, s = math.cos(math.radians(a + 45)), math.sin(math.radians(a + 45))
        b.hose([(x + 0.1 * c, y + 0.1, z + 0.1 * s), (x + 0.1 * c, y + 0.3, z + 0.1 * s), (x, y + 0.33, z)], 0.008, "graphite", 0.06, 5, lv=0)
    part = moving(r, name, (x, y + 0.1, z), body, "Spin", Y, speed, signal, "beacon reflector turns")
    q = Pen(part)
    q.lathe((x, y + 0.1, z), Y, [(0.065, 0), (0.07, 0.17), (0.035, 0.2), (0, 0.205)], color, 12, lv=2)
    arc = [(0.085 * math.cos(math.radians(a)), 0.085 * math.sin(math.radians(a))) for a in range(-70, 71, 35)]
    arc += [(0.072 * math.cos(math.radians(a)), 0.072 * math.sin(math.radians(a))) for a in range(70, -71, -35)]
    Pen(part, Matrix.Translation((x, y + 0.11, z)) @ PLAN).plate(arc, 0.0, 0.16, "chrome", 0, lv=1)
    return part


def fan_unit(r, body, name, c, axis, radius, blades=6, signal="power", speed=300, depth=0.16, hint="fan"):
    """Framed fan: housing ring and grille on `body`, rotor `name` (pivot = c) spinning about `axis`."""
    ax = Vector(axis).normalized()
    b = Pen(body)
    b.ring(c, ax, radius + 0.01, radius + 0.08, -depth, depth * 0.8, "hull_dark", 28, lv=1)
    b.ring(c, ax, radius + 0.03, radius + 0.1, depth * 0.6, depth * 0.9, "safety", 28, lv=1)
    b.lathe(tuple(Vector(c) - ax * depth * 0.9), ax, [(radius + 0.02, 0), (0, 0.002)], "graphite_dark", 24, lv=1)
    m = axis_frame(Vector(c), ax)
    for k in range(3):
        g = Pen(body, m @ Matrix.Rotation(math.radians(30 + k * 60), 4, 'Z'))
        g.box((0, 0, depth * 0.8), (2 * radius + 0.06, 0.02, 0.016), "iron", bevel=0, lv=0)
    for q in (0.45, 0.8):
        b.ring(tuple(Vector(c) + ax * depth * 0.8), ax, radius * q - 0.01, radius * q + 0.01, -0.008, 0.008, "iron", 20, 0, lv=0)
    part = moving(r, name, tuple(c), body, "Spin", tuple(round(v, 6) for v in ax), speed, signal, hint)
    Pen(part).fan(c, ax, radius * 0.97, blades, "hull_shade", "safety", depth * 0.8)
    return part


def plaque(pen, u, v, w, color="petrol", glow="glow_cyan", lv=0):
    """Small sign with cut corners and a light line."""
    pen.plate(G.cut_rect(u[0], u[1], v[0], v[1], min(0.06, (v[1] - v[0]) * 0.3)), w, w + 0.025, color, 0.006, lv=lv)
    mid = (v[0] + v[1]) / 2
    pen.span((u[0] + 0.06, u[1] - 0.06), (mid - 0.012, mid + 0.012), (w + 0.02, w + 0.034), glow, 0, lv=lv)


def grate(pen, u, v, w, count, color="graphite", frame="graphite_dark", lv=0):
    """Floor grating: frame plus bars along v."""
    pen.span(u, v, (w, w + 0.015), frame, 0, lv=lv)
    step = (u[1] - u[0]) / count
    for k in range(count):
        a = u[0] + step * (k + 0.2)
        pen.span((a, a + step * 0.6), (v[0] + 0.02, v[1] - 0.02), (w + 0.012, w + 0.024), color, 0, lv=lv)
