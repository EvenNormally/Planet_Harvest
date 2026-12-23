"""Clean building blocks of the rebuilt water buildings g09 Saugturm and g11 Kugeltank (gebaeude kit).

Own helper of these two modules (the shared g_hilfe_pumpe.py stays as it is for g07, g08 and g10; only its picture and manifest
hooks and its plain pens are used from here). Every shape follows the contact rules of ENTSCHEIDUNGEN #315-#322:

  * a body is closed (solid, shell, pipe) or its open foot sits deep inside the body that carries it;
  * whatever stands on something reaches SINK into it, layers on one plate are at least 3 mm apart;
  * crossing round bars have clearly different radii, so that they never cut each other at a grazing angle;
  * moving parts run clear of everything (GAP), nothing turns inside a solid body.

Findings of the mesh audit in this file are named together with the line of the module that called it.
"""
import math
import re

from mathutils import Matrix, Quaternion, Vector

import g_hilfe_pumpe as H
from g_hilfe_pumpe import G, K, Pen, X, Y, Z, axis_frame, beam, bone_frame, outline, trs  # noqa: F401

import bpy

G.SRC.modules = re.compile(r"^(?!g09_bauteile)[gs]\d\d_\w+\.py$")
G.SRC.helpers = re.compile(r"^(g_hilfe_\w+|s_hilfe|pump_kit|g09_bauteile)\.py$")

SINK, GAP = 0.02, 0.006


# ------------------------------------------------------------------ frames
def polar(c, r, deg):
    """Point (x, z) at distance r from c = (x, z); 0 degrees = +x, 90 = +z."""
    a = math.radians(deg)
    return c[0] + math.cos(a) * r, c[1] + math.sin(a) * r


def wall(part, origin, out):
    """Pen on an upright face: u to the right seen from outside, v up, w out of the face."""
    w = Vector(out).normalized()
    return Pen(part, bone_frame(origin, Vector(Y).cross(w), Y, w))


# ------------------------------------------------------------------ bodies
def solid(pen, c, axis, profile, color, n=24, lv=None):
    """Turned body that is always closed: open ends of the profile get their end face."""
    prof = list(profile)
    if prof[0][0] > 0:
        prof.insert(0, (0, prof[0][1]))
    if prof[-1][0] > 0:
        prof.append((0, prof[-1][1]))
    pen.lathe(c, axis, prof, color, n, lv)


def shell(pen, c, axis, profile, color, n=24, lv=None):
    """Turned body around a hole: the profile is a closed loop of (radius, height) points."""
    count = pen.p._n(G.segments(n, max(q[0] for q in profile)))
    pen.put(K.geo_lathe_z(profile, count, closed=True), axis_frame(pen.at(c), pen.turn @ Vector(axis)), color, lv=lv)


def pipe(pen, pts, r, color="aqua", bend=None, lv=2, n=14):
    H.pipe(pen, pts, r, color, bend, flanges=False, lv=lv, n=n)


def strut(pen, a, b, r, color="graphite", lv=1, n=6):
    pen.tube(tuple(a), tuple(b), r, color, n, chamfer=0, lv=lv)


def joint(pen, c, axis, r, color="graphite", lv=1, bolts=5, wide=1.6):
    """Flange pair around a pipe of radius r: two discs with a groove between them, bolts on both faces of the larger ones."""
    a, c = Vector(axis).normalized(), Vector(c)
    t, R = max(0.022, r * 0.26), r * wide
    prof = [(R, -t), (R, -0.005), (R * 0.88, -0.005), (R * 0.88, 0.005), (R, 0.005), (R, t)] if pen.lod == 0 else [(R, -t), (R, t)]
    solid(pen, tuple(c), axis, prof, color, 14, lv)
    for s in (-1, 1) if r >= 0.055 else ():
        pen.screws(tuple(c + a * s * t), tuple(a * s), (r + R * 0.92) / 2, bolts, max(0.007, r * 0.10))


def sleeve(pen, c, axis, r, width, color="safety", lv=1, proud=0.014, n=20):
    """Band around a pipe or column of radius r."""
    a = Vector(axis).normalized()
    shell(pen, tuple(Vector(c) - a * width / 2), axis, [(r - 0.012, 0), (r + proud, 0), (r + proud, width), (r - 0.012, width)], color, n, lv)


def support(pen, foot, c, axis, r, color="graphite", lv=1, width=0.07):
    """Pipe stand: foot plate, post into the pipe, clamp band."""
    f, c = Vector(foot), Vector(c)
    beam(pen, f + Vector((0, -SINK, 0)), c, width, width * 0.8, color, lv=lv)
    pen.box((f.x, f.y + 0.012, f.z), (width * 2.4, 0.034, width * 2.2), "graphite_dark", bevel=0, lv=0)
    sleeve(pen, c, axis, r, 0.05, color, lv=0, proud=0.012)


def torus(pen, c, axis, R, r, color, n=28, k=6, lv=2):
    pen.put(K.geo_torus(R, r, pen.p._n(G.segments(n, R)), k if pen.lod == 0 else 4), axis_frame(pen.at(c), pen.turn @ Vector(axis)), color, lv=lv)


def flap_frame(pen, u, v, w0, color="hull_dark", lv=0, bar="iron"):
    """Maintenance flap on a face: raised lid with a dark seam, hinges, two latches."""
    pen.span((u[0] - 0.018, u[1] + 0.018), (v[0] - 0.018, v[1] + 0.018), (w0 - SINK, w0 + 0.006), "graphite_dark", 0, lv=lv)
    pen.span(u, v, (w0 - SINK * 0.5, w0 + 0.018), color, 0.006, lv=lv)
    for k in (0.22, 0.78):
        y = v[0] + (v[1] - v[0]) * k
        pen.tube((u[0] + 0.004, y - 0.03, w0 + 0.016), (u[0] + 0.004, y + 0.03, w0 + 0.016), 0.012, bar, 6, chamfer=0, lv=0)
        pen.box((u[1] - 0.045, y, w0 + 0.02), (0.05, 0.022, 0.018), bar, bevel=0, lv=0)


def grille(pen, u, v, w0, count, lv=0, frame="hull_dark", blade="graphite", depth=0.05):
    """Louvre grille on a face: dark back, frame bars that cut into each other end on, slanted blades."""
    t = 0.045
    pen.span((u[0] + 0.01, u[1] - 0.01), (v[0] + 0.01, v[1] - 0.01), (w0 - SINK, w0 + 0.008), "graphite_dark", 0, lv=lv)
    for a, b in ((v[0], v[0] + t), (v[1] - t, v[1])):
        pen.span(u, (a, b), (w0 - 0.012, w0 + depth), frame, 0, lv=lv)
    for a, b in ((u[0] + 0.004, u[0] + t), (u[1] - t, u[1] - 0.004)):
        pen.span((a, b), (v[0] + t * 0.5, v[1] - t * 0.5), (w0 - 0.012, w0 + depth - 0.006), frame, 0, lv=lv)
    step = (v[1] - v[0] - 2 * t) / count
    for i in range(count):
        pen.box(((u[0] + u[1]) / 2, v[0] + t + step * (i + 0.5), w0 + depth * 0.5), (u[1] - u[0] - t, 0.012, depth * 0.9), blade, (32, 0, 0), 0, lv=lv)


def stripes(pen, u, v, w0, count, lv=1):
    """Warning stripes on a dark plate on a face."""
    pen.span(u, v, (w0 - SINK, w0 + 0.006), "graphite_dark", 0, lv=lv)
    h, step = v[1] - v[0], (u[1] - u[0] - (v[1] - v[0]) * 0.6) / count
    for i in range(count):
        a = u[0] + 0.012 + step * i
        pen.plate([(a, v[0] + 0.008), (a + step * 0.5, v[0] + 0.008), (a + step * 0.5 + h * 0.5, v[1] - 0.008), (a + h * 0.5, v[1] - 0.008)],
                  w0 - 0.004, w0 + 0.012, "hazard", 0, lv=lv)


# ------------------------------------------------------------------ access
def ladder(pen, foot, height, width=0.36, axis=Z, color="hull_dark", hoops=(), rung=0.29):
    """Ladder on the floor; hoops = heights of the back guard."""
    a, f = Vector(axis).normalized(), Vector(foot)
    side = a.cross(Vector(Y)).normalized()
    for s in (-1, 1):
        q = f + side * s * width / 2
        pen.tube(tuple(q - Vector((0, SINK * 0.8, 0))), tuple(q + Vector((0, height, 0))), 0.024, color, 8, chamfer=0, lv=1)
    n = int((height - 0.1) / rung)
    for k in range(1, n + 1):
        q = f + Vector((0, rung * k, 0))
        strut(pen, q - side * width / 2, q + side * width / 2, 0.014, "chrome", lv=1)
    if hoops:
        def arc(y, t):
            return f + Vector((0, y, 0)) + side * (width / 2) * math.cos(t) + a * 0.36 * math.sin(t)
        for y in hoops:
            pen.put(K.geo_sweep([tuple(arc(y, math.pi * i / 8)) for i in range(9)], K.circle(0.016, 6)), pen.m, "safety", lv=1)
        for t in (0.25, 0.5, 0.75):
            strut(pen, arc(hoops[0] - 0.03, math.pi * t), arc(hoops[-1] + 0.03, math.pi * t), 0.010, "safety", lv=0)


def railing(pen, pts, height=1.0, color="safety", posts=0.9, lv=1, closed=False, toe=None):
    """Hand rail along floor points: posts with feet, hand rail, knee rail. Posts end inside the hand rail."""
    P = [Vector(q) for q in pts]
    up = Vector((0, height, 0))
    pipe(pen, [tuple(q + up) for q in P], 0.026, color, 0.1, lv=lv, n=8)
    pipe(pen, [tuple(q + up * 0.52) for q in P], 0.014, "hull_dark", 0.1, lv=0, n=6)
    length, at = 0.0, []
    for a, b in zip(P, P[1:]):
        at.append((length, a, b))
        length += (b - a).length
    n = max(1, round(length / posts))
    for k in range(n + 1):
        d = min(length * k / n, length - 1e-6)
        s, a, b = [q for q in at if q[0] <= d + 1e-9][-1]
        q = a + (b - a).normalized() * (d - s)
        # the first and last post stand a little inside the ends of the rail
        q = q + (b - a).normalized() * (0.055 if k == 0 else -0.055 if k == n else 0)
        pen.tube(tuple(q - Vector((0, SINK, 0))), tuple(q + up), 0.021, color, 8, chamfer=0, lv=lv)
        solid(pen, tuple(q - Vector((0, 0.01, 0))), Y, [(0.046, 0), (0.046, 0.026), (0.03, 0.04)], "graphite_dark", 8, lv=0)


# ------------------------------------------------------------------ valves and wheels
def handwheel(r, name, c, R, parent, axis=Z, color="safety", moving=None, spokes=5):
    """Hand wheel facing `axis` (pivot = c); its back is GAP in front of whatever ends at c - axis * R * 0.2."""
    a, c = Vector(axis).normalized(), Vector(c)
    p = r.moving(name, tuple(c), parent, *moving) if moving else r.part(name, pivot=tuple(c), parent=parent)
    q = Pen(p)
    torus(q, tuple(c), axis, R * 0.92, R * 0.085, color, 26, 6, lv=1)
    solid(q, tuple(c - a * R * 0.18), axis, [(R * 0.2, 0), (R * 0.2, R * 0.28), (R * 0.12, R * 0.36)], "graphite", 10, lv=1)
    m = axis_frame(c, a).to_3x3()
    for k in range(spokes):
        t = 2 * math.pi * k / spokes + 0.3
        d = m @ Vector((math.cos(t), math.sin(t), 0))
        strut(q, c + d * R * 0.1, c + d * R * 0.9, R * 0.05, color, lv=1)
    t = 0.3 + math.pi / spokes
    d = m @ Vector((math.cos(t), math.sin(t), 0))
    q.tube(tuple(c + d * R * 0.92), tuple(c + d * R * 0.92 + a * R * 0.42), R * 0.075, "hazard", 8, chamfer=0, lv=0)
    return p


def gate_valve(r, body, name, c, line, r_pipe, R, axis=Z, stem=0.2, color="safety", moving=None, bonnet="hull_dark", swivel=True):
    """Valve body on a pipe running along `line` through c, bonnet and stem along `axis`, hand wheel part at its end."""
    a, w, c = Vector(axis).normalized(), Vector(line).normalized(), Vector(c)
    pen = Pen(body)
    b = r_pipe * 1.55
    solid(pen, tuple(c - w * b * 1.25), line, [(b * 0.72, 0), (b, b * 0.5), (b, b * 2.0), (b * 0.72, b * 2.5)], bonnet, 16, lv=2)
    for s in (-1, 1):
        joint(pen, c + w * s * b * 1.35, line, r_pipe, lv=1, bolts=5)
    solid(pen, tuple(c), axis, [(b * 0.62, 0), (b * 0.62, b * 1.12), (b * 0.9, b * 1.16), (b * 0.9, b * 1.4), (b * 0.36, b * 1.62)], "graphite", 12, lv=1)
    pen.screws(tuple(c + a * b * 1.4), axis, b * 0.72, 5, 0.009)
    end = b * 1.62 + stem
    side = a.cross(w).normalized()
    for s in (-1, 1):
        strut(pen, c + a * b * 1.3 + w * s * b * 0.5, c + a * (end - 0.05) + w * s * b * 0.22, 0.010, "iron", lv=0)
    pen.box(tuple(c + a * (end - 0.045)), tuple(abs(x) for x in (w * b * 0.75 + side * 0.035 + a * 0.02)), "iron", bevel=0, lv=0)
    strut(pen, c + a * b * 1.2, c + a * end, max(0.012, R * 0.07), "chrome", lv=1, n=8)
    return handwheel(r, name, c + a * (end + GAP + R * 0.18), R, body, axis, color, moving)


def flow_eye(r, name, body, c, axis, R, front, amount, hint, signal="working"):
    """Sight glass on a pipe: housing from the pipe centre c to `front` along `axis`, a paddle wheel before the dark glass."""
    a, c = Vector(axis).normalized(), Vector(c)
    pen = Pen(body)
    solid(pen, tuple(c), axis, [(R * 0.95, 0), (R * 0.95, front - 0.03), (R * 1.26, front - 0.03), (R * 1.26, front)], "graphite", 18, lv=1)
    shell(pen, tuple(c), axis, [(R * 0.86, front - 0.01), (R * 1.18, front - 0.01), (R * 1.18, front + 0.034), (R * 0.86, front + 0.034)], "brass", 18, lv=1)
    pen.screws(tuple(c + a * (front + 0.034)), tuple(a), R * 1.02, 6, R * 0.065)
    solid(pen, tuple(c), axis, [(R * 0.89, front - 0.012), (R * 0.89, front + 0.004)], "water_dark", 18, lv=0)
    hub = c + a * (front + 0.018)
    p = r.moving(name, tuple(hub), body, "Spin", axis, amount, signal, hint)
    q = Pen(p)
    m = axis_frame(hub, a).to_3x3()
    solid(q, tuple(hub - a * 0.013), axis, [(R * 0.2, 0), (R * 0.2, 0.027)], "safety", 10, lv=1)
    for k in range(6):
        t = 2 * math.pi * k / 6
        d = m @ Vector((math.cos(t), math.sin(t), 0))
        beam(q, hub + d * R * 0.1, hub + d * R * 0.76, R * 0.16, 0.012, "glow_water" if k % 2 else "hull", lv=0)
    return p


# ------------------------------------------------------------------ instruments
def dial(pen, c, R, axis=Z, rim="brass", lv=1):
    """Round gauge: case, bezel, face with coloured sectors and ticks. c = middle of the face, needles run from + 0.018."""
    a, c = Vector(axis).normalized(), Vector(c)
    solid(pen, tuple(c - a * 0.05), axis, [(R * 1.02, 0), (R * 1.02, 0.045)], "graphite", 24, lv=lv)
    shell(pen, tuple(c), axis, [(R * 0.93, -0.03), (R * 1.13, -0.03), (R * 1.13, 0.022), (R * 1.0, 0.036), (R * 0.93, 0.036)], rim, 24, lv=lv)
    solid(pen, tuple(c - a * 0.02), axis, [(R * 0.96, 0), (R * 0.96, 0.02)], "dial", 24, lv=lv)
    if pen.lod:
        return
    f = Pen(pen.p, pen.m @ axis_frame(c, a))
    for col, a0, a1 in (("dial_green", 209, 122), ("hazard", 118, 2), ("dial_red", -2, -29)):
        f.plate(H.arc((0, 0), R * 0.88, a0, a1, 6) + H.arc((0, 0), R * 0.77, a1, a0, 6), -0.008, 0.005, col, 0, lv=0)
    for k in range(9):
        t = math.radians(210 - k * 30)
        f.box((math.cos(t) * R * 0.66, math.sin(t) * R * 0.66, 0), (R * 0.04, R * 0.14, 0.018), "graphite_dark", (0, 0, math.degrees(t) - 90), 0, lv=0)


def needle(r, name, c, R, parent, axis=Z, color="dial_red", moving=None, rest=90.0):
    """Needle of a dial, pivot = c; rest = direction in the rest pose (degrees, 90 = up, the scale runs 210 .. -30)."""
    a, c = Vector(axis).normalized(), Vector(c)
    p = r.moving(name, tuple(c), parent, *moving) if moving else r.part(name, pivot=tuple(c), parent=parent)
    q = Pen(p, axis_frame(c, a) @ Matrix.Rotation(math.radians(rest - 90), 4, 'Z'))
    q.plate([(-R * 0.05, -R * 0.2), (R * 0.05, -R * 0.2), (R * 0.016, R * 0.84), (-R * 0.016, R * 0.84)], 0.016, 0.024, color, 0, lv=1)
    solid(q, (0, 0, 0.013), Z, [(R * 0.12, 0), (R * 0.12, 0.012), (R * 0.07, 0.02)], "graphite_dark", 10, lv=1)
    return p


def level_slot(body, water, m, height, half, bars=7, color="graphite", lip="safety", depth=0.075):
    """Tall sight window in the local frame m (u right, v up, w out; origin = foot of the water): dark back plate, frame, cross
    bars; the water column stands free in it (part `water`, pivot = foot, scaled along y by the fill)."""
    f = Pen(body, m)
    e = half + 0.05
    f.span((-e + 0.01, e - 0.01), (-0.05, height + 0.05), (-0.05, 0), "graphite_dark", 0, lv=2)
    for s in (-1, 1):
        f.span((s * (half + GAP), s * e), (-0.055, height + 0.055), (-0.06, depth), color, 0.008, lv=2)
        f.span((s * (e - 0.012), s * (e + 0.014)), (-0.02, height + 0.02), (depth - 0.03, depth + 0.012), lip, 0, lv=1)
    f.span((-e - 0.02, e + 0.02), (-0.13, -GAP), (-0.048, depth + 0.02), color, 0.012, lv=1)
    f.span((-e - 0.02, e + 0.02), (height + GAP, height + 0.13), (-0.048, depth + 0.02), color, 0.012, lv=1)
    for k in range(1, bars + 1):
        v = height * k / (bars + 1)
        f.span((-half - 0.03, half + 0.03), (v - 0.009, v + 0.009), (depth - 0.024, depth - 0.006), "hazard" if k in (2, bars - 1) else "iron", 0, lv=0)
    Pen(water, m).span((-half, half), (0, height), (GAP, depth - 0.032), "glow_water", 0, lv=2)


def status_lamp(r, body, pos, base=True):
    """Status lamp (white, tinted by the game); its foot is a cup on `body` right below pos."""
    x, y, z = pos
    solid(Pen(body), (x, y - 0.24, z), Y, [(0.09, 0), (0.15, 0.05), (0.15, 0.09)], "graphite", 14, lv=2)
    p = r.part("Statuslampe", pivot=pos, parent=body)
    solid(Pen(p), (x, y - 0.145, z), Y, [(0.13, 0), (0.15, 0.03), (0.15, 0.17), (0.12, 0.25), (0.05, 0.29)], "lamp", 16, lv=2)
    return p


def level_marks(r, body, pos, count, step=0.3):
    """Stufe1..n: orange plates with a yellow diamond in a dark holder, side by side along x, facing +z."""
    x, y, z = pos
    pen = Pen(body)
    pen.box((x + (count - 1) * step / 2, y, z - 0.03), (count * step + 0.1, 0.32, 0.06), "graphite_dark", bevel=0.01, lv=1)
    for i in range(count):
        c = x + i * step
        q = Pen(r.part(f"Stufe{i + 1}", pivot=(c, y, z), parent=body))
        q.box((c, y, z + 0.018), (0.21, 0.21, 0.045), "safety", bevel=0.012, lv=2)
        q.box((c, y, z + 0.04), (0.1, 0.1, 0.02), "hazard", (0, 0, 45), 0, lv=1)


def beacon(r, body, name, foot, moving=None, R=0.075, h=0.2):
    """Warning light: base cup, cage and cap on `body`, turning lamp with a reflector as part `name` (pivot = its foot)."""
    x, y, z = foot
    pen = Pen(body)
    solid(pen, (x, y - 0.075, z), Y, [(R * 2.0, 0), (R * 2.0, 0.045), (R * 1.75, 0.065)], "graphite", 14, lv=1)
    solid(pen, (x, y + h + 0.008, z), Y, [(R * 1.9, 0), (R * 1.9, 0.02), (R * 0.8, 0.05)], "graphite", 14, lv=1)
    for k in range(4):
        dx, dz = polar((0, 0), R * 1.55, 45 + k * 90)
        strut(pen, (x + dx, y - 0.04, z + dz), (x + dx, y + h + 0.02, z + dz), 0.007, "iron", lv=0)
    p = r.moving(name, tuple(foot), body, *moving) if moving else r.part(name, pivot=tuple(foot), parent=body)
    q = Pen(p)
    solid(q, tuple(foot), Y, [(R, 0), (R, h)], "glow_amber", 12, lv=1)
    q.box((x, y + h * 0.5, z - R * 0.9), (R * 1.2, h * 0.86, R * 0.26), "chrome", bevel=0, lv=0)
    return p


def governor(r, body, foot, height=0.46, arm=0.2):
    """Flyball governor (PumpRig: Regler spins about y, Reglerarm0 on -x and Reglerarm1 on +x swing out about z)."""
    x, y, z = foot
    solid(Pen(body), (x, y - SINK, z), Y, [(0.085, 0), (0.085, 0.05), (0.045, 0.08), (0.045, 0.13)], "graphite", 12, lv=1)
    y0 = y - SINK + 0.13 + GAP
    g = r.part("Regler", pivot=(x, y0, z), parent=body)
    q = Pen(g)
    q.tube((x, y0, z), (x, y + height, z), 0.02, "chrome", 8, chamfer=0, lv=1)
    solid(q, (x, y + height - 0.05, z), Y, [(0.05, 0), (0.05, 0.05), (0.03, 0.075)], "safety", 12, lv=1)
    solid(q, (x, y + height + 0.01, z), Y, [(0.02, 0), (0.034, 0.025), (0.034, 0.045), (0.015, 0.07)], "brass", 10, lv=0)
    shell(q, (x, y0 + 0.02, z), Y, [(0.015, 0), (0.055, 0), (0.055, 0.03), (0.015, 0.03)], "graphite", 12, lv=0)
    for i, s in enumerate((-1, 1)):
        h = Vector((x + s * 0.078, y + height - 0.025, z))
        for e in (-1, 1):
            q.box((x + s * 0.064, h.y, z + e * 0.024), (0.056, 0.036, 0.012), "safety", bevel=0, lv=0)
        qa = Pen(r.part(f"Reglerarm{i}", pivot=tuple(h), parent=g))
        end = h + Vector((s * 0.025, -arm, 0))
        strut(qa, h + Vector((0, 0.012, 0)), end, 0.011, "chrome", lv=1)
        solid(qa, tuple(end - Vector((0, 0.055, 0))), Y, [(0.03, 0.006), (0.052, 0.035), (0.052, 0.075), (0.03, 0.104)], "brass", 12, lv=1)
    return g


def ventilator(r, name, c, parent, body, R=0.17, h=0.2, moving=("Spin", Y, 160, "always", "roof ventilator turns in the wind")):
    """Turbine ventilator on a neck: vanes between a ring and a cap, turns about y. c = middle of the seat on the roof."""
    x, y, z = c
    solid(Pen(body), (x, y - SINK, z), Y, [(R * 0.8, 0), (R * 0.8, SINK + 0.05), (R * 0.6, SINK + 0.07)], "graphite", 14, lv=1)
    y0 = y + 0.07 + GAP
    q = Pen(r.moving(name, (x, y0, z), parent, *moving))
    solid(q, (x, y0, z), Y, [(R, 0), (R, 0.022)], "graphite", 16, lv=1)
    solid(q, (x, y0 + h - 0.02, z), Y, [(R * 0.98, 0), (R * 1.02, 0.02), (R * 0.6, 0.065)], "hull", 16, lv=1)
    for k in range(10):
        m = Matrix.Translation((x, y0 + h / 2, z)) @ Matrix.Rotation(math.radians(36 * k), 4, 'Y') @ Matrix.Translation((R * 0.82, 0, 0)) @ \
            Matrix.Rotation(math.radians(38), 4, 'Y')
        q.put(K.geo_box(), m @ Matrix.Diagonal((0.01, h * 0.94, R * 0.42, 1)), "safety" if k % 5 == 0 else "hull_shade", 0, lv=1)


# ------------------------------------------------------------------ console
def console(r, body, anchor, base, width=0.8, monitor=True, lever=True):
    """Control desk in front of the operator (+z). `anchor` = Bedienpult; the desk leans towards it."""
    x, _, za = anchor
    side = H.side_pen(body, x)
    hw = width / 2
    body_ = [(za - 0.30, base - SINK), (za + 0.02, base - SINK), (za + 0.02, base + 0.09), (za - 0.05, base + 0.16), (za - 0.05, 0.70), (za + 0.05, 0.81),
             (za + 0.05, 0.875), (za - 0.30, 1.07)]
    side.plate(body_, -hw + 0.03, hw - 0.03, "hull_dark", 0.012, lv=2)
    cheek = [(za - 0.32, base - SINK * 0.6), (za + 0.045, base - SINK * 0.6), (za + 0.045, base + 0.10), (za - 0.02, base + 0.17), (za - 0.02, 0.69),
             (za + 0.075, 0.795), (za + 0.075, 0.895), (za - 0.32, 1.12)]
    for s in (-1, 1):
        side.plate(cheek, *sorted((s * (hw - 0.045), s * hw)), "safety", 0.006, lv=1)
    front = Pen(body, bone_frame((x, 0, za - 0.05), X, Y, Z))
    flap_frame(front, (-hw + 0.1, hw - 0.1), (base + 0.22, 0.64), 0.0, "hull_shade")
    for k in range(3):
        front.span((-0.09, 0.09), (0.56 - k * 0.04, 0.575 - k * 0.04), (0.012, 0.024), "graphite_dark", 0, lv=0)
    up = Vector((0, 0.195, -0.35)).normalized()
    mid = Vector((x, 0.9725, za - 0.125))
    d = Pen(body, bone_frame(mid, X, up, Vector(X).cross(up)))
    if d.turn.col[2].y < 0:
        d = Pen(body, bone_frame(mid, X, up, -Vector(X).cross(up)))
    d.span((-hw + 0.055, hw - 0.055), (-0.17, 0.17), (-SINK, 0.010), "graphite", 0, lv=1)
    d.span((-hw + 0.08, 0.05), (-0.13, 0.14), (0, 0.018), "screen", 0, lv=1)
    if d.lod == 0:
        u0, u1 = -hw + 0.10, 0.03
        for k in range(6):
            w = (u1 - u0) / 6
            h = (0.09, 0.15, 0.12, 0.2, 0.17, 0.08)[k]
            d.span((u0 + w * k + 0.004, u0 + w * (k + 1) - 0.004), (-0.11, -0.11 + h), (0.01, 0.023), "glow_cyan" if k != 3 else "glow_amber", 0, lv=0)
        for k in range(6):
            d.box((0.10 + (k % 2) * 0.065, 0.10 - (k // 2) * 0.075, 0.014), (0.045, 0.045, 0.03),
                  ("mint", "hull", "hazard", "hull", "safety", "glow_amber")[k], bevel=0.005, lv=0)
        solid(d, (hw - 0.105, -0.10, 0), Z, [(0.038, 0), (0.038, 0.018)], "hazard", 12, lv=0)
        solid(d, (hw - 0.105, -0.10, 0.012), Z, [(0.018, 0), (0.018, 0.012), (0.03, 0.02), (0.026, 0.036)], "red", 12, lv=0)
    if lever:
        # quadrant with a slot: two cheeks, the lever stands free between them
        u, v = hw - 0.105, 0.065
        for s in (-1, 1):
            d.span((u + s * 0.018, u + s * 0.032), (v - 0.07, v + 0.07), (-0.01, 0.036), "chrome", 0, lv=0)
        pivot = d.at((u, v, 0.02))
        q = Pen(r.moving("Fahrhebel", tuple(pivot), body, "Turn", X, 26, "working", "throttle lever on the desk leans forward while the pump runs"), d.m)
        q.tube((u - 0.012, v, 0.02), (u + 0.012, v, 0.02), 0.008, "chrome", 6, lv=0)
        strut(q, (u, v, 0.02), (u, v + 0.02, 0.14), 0.0075, "chrome", lv=0)
        solid(q, (u, v + 0.02, 0.13), Z, [(0.014, 0), (0.024, 0.02), (0.018, 0.045)], "red", 10, lv=0)
    r.anchor("Bedienpult", anchor, body)
    if not monitor:
        return
    # monitor on two arms behind the desk
    zs, ys = za - 0.27, 1.26
    pen = Pen(body)
    for s in (-1, 1):
        beam(pen, (x + s * 0.17, 1.02, zs - 0.005), (x + s * 0.17, ys + 0.03, zs - 0.005), 0.035, 0.03, "graphite", lv=1)
        pen.tube((x + s * 0.145, ys, zs), (x + s * 0.195, ys, zs), 0.031, "safety", 10, chamfer=0, lv=0)
    hs = hw * 0.76
    q = Pen(r.moving("Schirm", (x, ys, zs), body, "Turn", X, -14, "power", "monitor over the desk folds up when the pump has power"), Matrix.Translation((x, ys, zs)))
    q.tube((-0.138, 0, 0), (0.138, 0, 0), 0.016, "chrome", 8, chamfer=0, lv=0)
    q.box((0, 0.05, 0), (0.2, 0.1, 0.03), "graphite", bevel=0, lv=1)
    q.box((0, 0.24, 0.004), (hs * 2, 0.31, 0.05), "graphite", bevel=0.012, lv=1)
    q.box((0, 0.24, 0.026), (hs * 2 - 0.05, 0.26, 0.016), "screen", bevel=0, lv=1)
    if q.lod == 0:
        pts = [(-0.24, 0.17), (-0.16, 0.25), (-0.08, 0.21), (0.0, 0.30), (0.08, 0.24), (0.16, 0.32), (0.24, 0.29)]
        for k, ((a0, b0), (a1, b1)) in enumerate(zip(pts, pts[1:])):
            e = Vector((a1 - a0, b1 - b0))
            q.box(((a0 + a1) / 2 * hs / 0.3, (b0 + b1) / 2, 0.034 + 0.003 * (k % 2)), (e.length * hs / 0.3, 0.012, 0.01), "glow_water",
                  (0, 0, math.degrees(math.atan2(e.y, e.x * hs / 0.3))), 0, lv=0)
        q.box((-hs * 0.45, 0.14, 0.034), (hs * 0.7, 0.02, 0.01), "glow_amber", bevel=0, lv=0)
        q.box((hs * 0.45, 0.14, 0.034), (hs * 0.6, 0.02, 0.01), "glow_cyan", bevel=0, lv=0)


# ------------------------------------------------------------------ poses of the code driven parts
def pose_rig(r, turns=None, slides=None, scales=None):
    """Adds rotations {part: (axis, degrees)}, offsets {part: (x, y, z)} and y scales {part: factor} to the current pose."""
    for name, (axis, deg) in (turns or {}).items():
        o = r.obj(name)
        o.rotation_quaternion = o.rotation_quaternion @ Quaternion(K.B_axis(axis), math.radians(-deg))
    for name, d in (slides or {}).items():
        o = r.obj(name)
        o.location = o.location + K.B(d)
    for name, f in (scales or {}).items():
        r.obj(name).scale = (1, 1, f)
    bpy.context.view_layer.update()


def crank_pose(rig, pistons, degrees, flywheel="Schwungrad0"):
    """(turns, slides) of the crank drive at a crank angle, the same numbers as PumpRig.PistonOffset."""
    c, l = rig["crank"], rig["rod"]
    turns, slides = {flywheel: (X, degrees)}, {}
    for i in range(pistons):
        odd = i % 2 == 1
        a = math.radians(degrees + (180 if odd else 0))
        side = c * math.sin(a)
        turns[f"Pleuel{i}"] = (X, -math.degrees(math.asin(side / l)))
        slides[f"Kolben{i}"] = (0, c * math.cos(a) + math.sqrt(l * l - side * side) - ((-c if odd else c) + l), 0)
    return turns, slides


def named(title, fn):
    fn.__name__ = title
    return fn
