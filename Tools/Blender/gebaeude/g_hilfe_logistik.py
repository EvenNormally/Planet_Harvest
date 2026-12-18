"""Planet Harvest · shared pieces of the detailed logistics buildings g12..g15 (sorter, merger, drone sender, drone receiver).

Drawn with gebaeude_kit (Pen, moving(), audits, review pictures). The four models replace Tools/Blender/logistics and stay
drop-in compatible with it:

  * root part "Rumpf" (LogisticsRigTests looks it up), "Statuslampe", "Stufe1..n", anchor "Bedienpult", the beam ports
    ("Port_In", "Port_Out", "Port_Out_A..C") and the drone pad "Start" on static parts, "COL_Box_*" proxies;
  * the parts Assets/_Game/Buildings/LogisticsRig.cs drives by code keep their names and conventions (see the
    logistics_kit MOTION CONTRACT): Trommel, Einlassklappe{i}, Waehlkopf, Klappe{i}, Warnleuchte, Landeklammer{i},
    Ladearm, Fuellstand, Zeiger{i}. They are NOT declared with r.moving(): the motion table (BuildingRig) must not fight
    LogisticsRig over them. Their numbers go into the manifest as "rig" (LogisticsRig.GeometryOf), as before;
  * every further moving part is declared with r.moving(...) for the motion table of gebaeude_kit.

Signals: the kit knows always, power, working, door, gate, progress, swing (= BuildingRig.Reach). BuildingRig also has
Fill (0..1, the store's fill); it is added here as "fill" so the moving parts can name it.
"""
import json
import math

from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import K, PLAN, Pen, X, Y, Z, axis_frame, bone_frame, cut_rect, trs
import pump_kit as P

# ------------------------------------------------------------------ kit extensions (this process only, the kit file stays)
if "fill" not in G.SIGNALS:
    G.SIGNALS = G.SIGNALS + ("fill",)

_write_to = G.Building.write_to


def _write_with_rig(self, module, out=None):
    """The kit's write_to plus the LogisticsRig numbers ("rig") and the list of code-driven parts."""
    fbx, path = _write_to(self, module, out)
    rig = getattr(self, "rig", None)
    if rig is not None:
        with open(path, encoding="utf-8") as fh:
            entry = json.load(fh)
        entry["rig"] = rig
        entry["logistics_rig"] = [n for n in getattr(self, "coded", ()) if n in entry["parts"]]
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(entry, fh, indent=1, ensure_ascii=False)
            fh.write("\n")
    return fbx, path


if getattr(G.Building.write_to, "__name__", "") != "_write_with_rig":
    G.Building.write_to = _write_with_rig

K.PALETTE.update({
    # the colours of Tools/Blender/logistics/logistics_kit.py, unchanged
    "merge": (P.hexc("#3E9CC4"), K.PAINTED),
    "merge_dark": (P.hexc("#2A6F8E"), K.PAINTED),
    "sort": (P.hexc("#8C5CC9"), K.PAINTED),
    "sort_dark": (P.hexc("#62408F"), K.PAINTED),
    "send": (P.hexc("#EB8E33"), K.PAINTED),
    "receive": (P.hexc("#4CB884"), K.PAINTED),
    "receive_dark": (P.hexc("#337E5A"), K.PAINTED),
    "pad": (P.hexc("#4A4F57"), K.PAINTED),
    "outlet_a": (P.hexc("#F2761B"), K.PAINTED),
    "outlet_b": (P.hexc("#22B8E0"), K.PAINTED),
    "outlet_c": (P.hexc("#B6E04A"), K.PAINTED),
    # lighter / darker companions
    "sort_light": (P.hexc("#B293E0"), K.PAINTED),
    "merge_light": (P.hexc("#7CC3E0"), K.PAINTED),
    "send_dark": (P.hexc("#B8661F"), K.PAINTED),
    "send_light": (P.hexc("#F5B36E"), K.PAINTED),
    "receive_light": (P.hexc("#8BD9B0"), K.PAINTED),
    "glow_violet": (P.hexc("#C58CFF"), K.CRYSTAL),
    "glow_green": (P.hexc("#7CF2A2"), K.CRYSTAL),
    "glow_orange": (P.hexc("#FF9B42"), K.CRYSTAL),
    "glow_lime": (P.hexc("#D6FF6A"), K.CRYSTAL),
})

GLOW_OF = {"outlet_a": "glow_orange", "outlet_b": "glow_cyan", "outlet_c": "glow_lime"}


def coded(r, name, pivot, parent):
    """A part LogisticsRig moves by code: plain part (rest rotation identity), remembered for the manifest."""
    if r.lod == 0:
        r.coded = getattr(r, "coded", [])
        if name not in r.coded:
            r.coded.append(name)
    return r.part(name, pivot, parent)


def plan(part, y=0.0):
    """Pen with u = x, v = z, w = height above y."""
    return Pen(part, Matrix.Translation((0, y, 0)) @ PLAN)


def sector(b, r_in, r_out, a0, a1, y0, y1, colour, bevel=0.0, lv=1, centre=(0, 0), step=7.5):
    """Curved slab (annular sector) around the y axis through `centre` (x, z): angles in degrees from +x towards +z."""
    n = max(2, int(math.ceil(abs(a1 - a0) / step)))
    cx, cz = centre
    outer = [(cx + r_out * math.cos(math.radians(a0 + (a1 - a0) * k / n)), cz + r_out * math.sin(math.radians(a0 + (a1 - a0) * k / n))) for k in range(n + 1)]
    inner = [(cx + r_in * math.cos(math.radians(a0 + (a1 - a0) * k / n)), cz + r_in * math.sin(math.radians(a0 + (a1 - a0) * k / n))) for k in range(n, -1, -1)]
    plan(b).plate(outer + inner, y0, y1, colour, bevel, lv=lv)


def polar(r0, a, y=0.0):
    """Point at radius r0, angle a (degrees from +x towards +z), height y."""
    return (r0 * math.cos(math.radians(a)), y, r0 * math.sin(math.radians(a)))


def radial_frame(c, d):
    """Frame at c with u = tangent, v = up, w = d (horizontal, pointing outwards)."""
    d = Vector(d).normalized()
    t = Vector((0, 1, 0)).cross(d)
    return bone_frame(c, t, Y, d)


# ------------------------------------------------------------------ foundation
def deck(r, b, w, d, h=0.24, cut=0.32, rim="safety", front_hazard=True):
    """Foundation slab with cut corners: dark foot, deck plates with seams, orange rim, bolts, hazard edge at +z."""
    hx, hz = w / 2, d / 2
    q = plan(b)
    q.plate(cut_rect(-hx, hx, -hz, hz, cut), 0.0, h - 0.05, "graphite", 0.04, lv=2)
    q.plate(cut_rect(-hx + 0.04, hx - 0.04, -hz + 0.04, hz - 0.04, cut - 0.02), h - 0.06, h - 0.035, rim, 0.0, lv=1)
    if r.lod == 2:
        q.plate(cut_rect(-hx + 0.08, hx - 0.08, -hz + 0.08, hz - 0.08, cut - 0.04), h - 0.05, h, "deck", 0, lv=2)
    else:
        n = max(2, int(round(w / 1.0)))
        m = max(2, int(round(d / 1.0)))
        xs = [-hx + 0.1 + (w - 0.2) * i / n for i in range(n + 1)]
        zs = [-hz + 0.1 + (d - 0.2) * i / m for i in range(m + 1)]
        for i, (x0, x1) in enumerate(zip(xs, xs[1:])):
            for k, (z0, z1) in enumerate(zip(zs, zs[1:])):
                corners = ""
                if i == 0 and k == 0:
                    corners = "a"
                elif i == n - 1 and k == 0:
                    corners = "b"
                elif i == n - 1 and k == m - 1:
                    corners = "c"
                elif i == 0 and k == m - 1:
                    corners = "d"
                q.plate(cut_rect(x0 + 0.012, x1 - 0.012, z0 + 0.012, z1 - 0.012, cut - 0.1 if corners else 0, corners), h - 0.05, h,
                        "deck" if (i + k) % 2 else "floor", 0.0, lv=1)
    # hazard edge on the operating side, bolts in the corners
    if front_hazard:
        f = Pen(b)
        f.hazard((0, h * 0.45, hz + 0.004), (w - 2 * cut - 0.2, h * 0.42, 0.02), int((w - 2 * cut) / 0.28), lv=0)
    for sx in (-1, 1):
        for sz in (-1, 1):
            Pen(b).screw((sx * (hx - cut * 0.55 - 0.06), h, sz * (hz - 0.16)), Y, 0.035)
            Pen(b).screw((sx * (hx - 0.16), h, sz * (hz - cut * 0.55 - 0.06)), Y, 0.035)


def bumper(b, x, z, h=0.24, colour="hazard"):
    """Low corner bollard with a light ring."""
    p = Pen(b)
    p.lathe((x, h, z), Y, [(0.11, 0), (0.11, 0.2), (0.09, 0.24), (0, 0.25)], colour, 16, lv=1)
    p.ring((x, h + 0.15, z), Y, 0.105, 0.118, 0, 0.03, "glow_amber", 16, 0, lv=0)


# ------------------------------------------------------------------ beam ports
def lens(r, body, name, c, axis, radius, collar, signal="working", speed=120.0, hint="", depth=0.16, glow="glow_cyan", closed=True):
    """Tractor beam port: static collar on `body` (housing, coloured ring, glowing throat) and the turning lens ring
    `name` (three prongs, light pips) that spins about `axis` while the signal runs. `c` = centre of the lens face."""
    a = Vector(axis).normalized()
    c = Vector(c)
    s = Pen(body)
    top = depth * 0.84                     # face of the housing (local z from c - depth); the lens ring sits on it
    s.lathe(tuple(c - a * depth), a, [(radius * 0.72, 0), (radius * 1.08, 0.0), (radius * 1.16, depth * 0.35), (radius * 1.16, depth * 0.78),
                                      (radius * 1.06, top), (radius * 0.82, top), (radius * 0.72, depth * 0.6), (radius * 0.72, 0)], "graphite", 28, lv=2)
    s.ring(tuple(c - a * depth * 0.55), a, radius * 1.15, radius * 1.24, 0, depth * 0.3, collar, 28, 0.006, lv=1)
    s.ring(tuple(c - a * depth * 0.62), a, radius * 0.5, radius * 0.74, 0, depth * 0.08, glow, 24, 0, lv=1)
    if closed:
        s.lathe(tuple(c - a * depth * 0.62), a, [(radius * 0.5, 0.0), (0, 0.0)], "graphite_dark", 20, lv=1)
    m = axis_frame(tuple(c), a)
    for k in range(6):
        ang = 2 * math.pi * (k + 0.5) / 6
        pos = m @ Vector((math.cos(ang) * radius * 1.195, math.sin(ang) * radius * 1.195, -depth * 0.25))
        s.screw(tuple(pos), tuple(a), 0.018)
    part = r.moving(name, tuple(c), body, "Spin", tuple(round(v, 6) for v in a), speed, signal, hint or "lens ring of the beam port turns while material passes")
    q = Pen(part)
    lift = depth - top - 0.003             # from just above the housing face (3 mm gap) up to the lens face c
    q.ring(tuple(c - a * lift), a, radius * 0.8, radius * 0.98, 0, lift, "hull", 28, 0.004, lv=1)
    q.ring(tuple(c - a * 0.002), a, radius * 0.84, radius * 0.94, 0, 0.012, glow, 28, 0, lv=1)
    for k in range(3):
        ang = 2 * math.pi * k / 3
        u = Vector((math.cos(ang), math.sin(ang), 0))
        v = Vector((-math.sin(ang), math.cos(ang), 0))
        f = Pen(part, m @ bone_frame((0, 0, 0), u, v, (0, 0, 1)))
        f.plate([(radius * 0.8, -radius * 0.1), (radius * 0.98, -radius * 0.14), (radius * 0.98, radius * 0.14), (radius * 0.8, radius * 0.1),
                 (radius * 0.6, radius * 0.05), (radius * 0.6, -radius * 0.05)], -lift * 0.6, 0.004, collar, 0.0, lv=1)
        f.box((radius * 0.66, 0, -0.002), (0.05, 0.04, 0.02), glow, bevel=0, lv=0)
    return part


# ------------------------------------------------------------------ small machines
def beacon(r, body, foot, name="Warnleuchte", code=True, hint="", cage=0.28):
    """Warning beacon on a cap at `foot` (top of a mast): reflector + amber lens. Pivot on the axis."""
    x, y, z = foot
    b = Pen(body)
    b.lathe((x, y - 0.12, z), Y, [(0.12, 0), (0.15, 0.04), (0.15, 0.1), (0.12, 0.12), (0, 0.12)], "graphite", 16, lv=1)
    b.ring((x, y - 0.06, z), Y, 0.148, 0.162, 0, 0.04, "safety", 16, 0, lv=0)
    if cage >= 0.27:
        for a in range(0, 360, 90):
            c, s = math.cos(math.radians(a + 45)), math.sin(math.radians(a + 45))
            b.hose([(x + 0.12 * c, y, z + 0.12 * s), (x + 0.12 * c, y + cage - 0.04, z + 0.12 * s), (x, y + cage, z)], 0.009, "graphite", 0.06, 5, lv=0)
        b.lathe((x, y + cage - 0.02, z), Y, [(0.03, 0), (0.03, 0.03), (0, 0.035)], "graphite", 8, lv=0)
    else:
        # low cage: four straight bars and a ring on top (keeps the top down)
        for a in range(0, 360, 90):
            c, s = math.cos(math.radians(a + 45)), math.sin(math.radians(a + 45))
            b.tube((x + 0.12 * c, y, z + 0.12 * s), (x + 0.12 * c, y + cage, z + 0.12 * s), 0.009, "graphite", 5, chamfer=0, lv=0)
        b.ring((x, y + cage, z), Y, 0.11, 0.13, 0, 0.016, "graphite", 16, 0, lv=0)
    if code:
        part = coded(r, name, (x, y + 0.02, z), body)
    else:
        part = r.moving(name, (x, y + 0.02, z), body, "Spin", Y, 200, "working", hint or "beacon reflector turns while the station works")
    q = Pen(part)
    q.lathe((x, y + 0.004, z), Y, [(0, 0), (0.075, 0), (0.08, 0.17), (0.045, 0.2), (0, 0.205)], "glow_amber", 12, lv=2)
    arc = [(0.105 * math.cos(math.radians(a)), 0.105 * math.sin(math.radians(a))) for a in range(-70, 71, 20)]
    arc += [(0.09 * math.cos(math.radians(a)), 0.09 * math.sin(math.radians(a))) for a in range(70, -71, -20)]
    Pen(part, Matrix.Translation((x, y + 0.014, z)) @ PLAN).plate(arc, 0.0, 0.17, "chrome", 0, lv=1)
    return part


def mast(b, foot, top, r0=0.06, colour="graphite", collars=True):
    """Round mast with orange collars and a foot flange."""
    x, y0, z = foot
    p = Pen(b)
    p.tube((x, y0, z), (x, top, z), r0, colour, 12, lv=1)
    p.lathe((x, y0, z), Y, [(r0 * 2.4, 0), (r0 * 2.4, 0.04), (r0 * 1.3, 0.08), (r0 * 1.1, 0.1)], "graphite_dark", 12, lv=1)
    p.screws((x, y0 + 0.04, z), Y, r0 * 1.9, 4, 0.018)
    if collars:
        for y in (y0 + (top - y0) * 0.35, y0 + (top - y0) * 0.8):
            p.ring((x, y, z), Y, r0 * 0.98, r0 * 1.3, 0, 0.06, "safety", 12, 0, lv=0)


def gauge(r, body, centre, radius=0.16, name="Zeiger0", signal=None, amount=-240.0, hint="", axis=Z):
    """Round dial facing `axis` with its needle (pointing up in the rest pose, pivot = centre of the face). With `signal`
    the needle is a moving part of the motion table, without it a code-driven part (LogisticsRig: Zeiger{i}, +120 = empty,
    -120 = full). The needle runs above the scale marks and inside the bezel, so it never touches the dial."""
    a = Vector(axis).normalized()
    c = Vector(centre)
    m = axis_frame(tuple(c), a)
    rr = radius
    b = Pen(body, m)
    b.lathe((0, 0, -rr * 0.5), Z, [(0, 0), (rr * 1.12, 0), (rr * 1.12, rr * 0.5), (0, rr * 0.5)], "graphite", 20, lv=1)
    b.lathe((0, 0, 0), Z, [(rr * 0.99, 0), (rr * 0.99, rr * 0.04), (0, rr * 0.04)], "dial", 20, lv=1)
    b.ring((0, 0, 0), Z, rr * 0.98, rr * 1.14, 0, rr * 0.16, "brass", 20, 0, lv=1)
    if r.lod == 0:
        for k in range(9):
            ang = math.radians(210 - k * 30)
            d = Vector((math.cos(ang), math.sin(ang), 0))
            q = d * rr * 0.82
            b.box((q.x, q.y, rr * 0.055), (rr * 0.07, rr * 0.07, rr * 0.03), "safety" if k >= 7 else "graphite_dark", rot=(0, 0, math.degrees(ang)), bevel=0, lv=0)
    if signal is None:
        n = coded(r, name, centre, body)
    else:
        n = r.moving(name, centre, body, "Turn", tuple(a), amount, signal, hint)
    q = Pen(n, m)
    q.tube((0, 0, rr * 0.08), (0, 0, rr * 0.18), rr * 0.12, "graphite_dark", 10, lv=0)
    q.box((0, rr * 0.3, rr * 0.13), (rr * 0.07, rr * 1.0, rr * 0.04), "safety", bevel=0, lv=1)
    q.box((0, rr * 0.74, rr * 0.13), (rr * 0.13, rr * 0.12, rr * 0.04), "safety", rot=(0, 0, 45), bevel=0, lv=0)
    return n


def sight_glass(r, body, foot, height, radius=0.07, axis=Z):
    """Sight glass facing `axis`: socket, cap, three rods and a scale plate on `body`; the fill column "Fuellstand"
    (code: scaled along y by the store's fill) stands free in it with its pivot at the foot."""
    a = Vector(axis).normalized()
    side = a.cross(Vector(Y)).normalized()
    f = Vector(foot)
    t = f + Vector((0, height, 0))
    b = Pen(body)
    for y0, colour in ((f.y - 0.06, "graphite"), (t.y - 0.06, "graphite")):
        b.lathe((f.x, y0, f.z), Y, [(0, 0), (radius * 1.75, 0), (radius * 1.75, 0.12), (0, 0.12)], colour, 14, lv=1)
        b.ring((f.x, y0 + 0.04, f.z), Y, radius * 1.74, radius * 1.9, 0, 0.04, "safety", 14, 0, lv=0)
    for ang in (60, 180, 300):
        d = side * math.cos(math.radians(ang)) + a * math.sin(math.radians(ang))
        b.tube(tuple(f + d * radius * 1.45 + Vector((0, 0.05, 0))), tuple(t + d * radius * 1.45 - Vector((0, 0.05, 0))), 0.012, "chrome", 6, chamfer=0, lv=1)
    plate = f - a * radius * 2.0
    m = bone_frame(tuple(plate), side, Y, a)
    q = Pen(body, m)
    q.span((-radius * 1.6, radius * 1.6), (0.0, height), (-0.03, 0.0), "graphite_dark", 0.0, lv=1)
    if r.lod == 0:
        for k in range(1, 8):
            w = radius * (1.2 if k % 2 == 0 else 0.8)
            q.span((radius * 1.6 - w, radius * 1.6), (height * k / 8 - 0.008, height * k / 8 + 0.008), (0.0, 0.006), "safety" if k in (2, 6) else "dial", 0.0, lv=0)
    level = coded(r, "Fuellstand", (f.x, f.y + 0.08, f.z), body)
    Pen(level).tube((f.x, f.y + 0.08, f.z), (f.x, t.y - 0.065, f.z), radius, "glow_cyan", 12, chamfer=0, lv=2)
    return level


def fan(r, body, name, c, axis, radius, signal="power", speed=360.0, hint="", housing="hull", collar="safety"):
    """Cooling fan: ring housing and guard on `body`, the rotor as the moving part (pivot = hub). The hub must stand at
    least 0.07 m in front of the surface it is mounted on (the housing sinks 0.05 m into it)."""
    a = Vector(axis).normalized()
    c = Vector(c)
    b = Pen(body)
    b.ring(tuple(c - a * 0.12), a, radius + 0.01, radius + 0.07, 0, 0.22, housing, 24, 0.008, lv=1)
    b.ring(tuple(c + a * 0.07), a, radius + 0.02, radius + 0.085, 0, 0.03, collar, 24, 0, lv=0)
    b.lathe(tuple(c - a * 0.11), a, [(radius + 0.02, 0), (0, 0.002)], "graphite_dark", 20, lv=1)
    m = axis_frame(tuple(c + a * 0.095), a)
    for k in range(2):
        rr = radius * (0.45 + 0.4 * k)
        b.ring(tuple(c + a * 0.09), a, rr, rr + 0.012, 0, 0.012, "iron", 16, 0, lv=0)
    for k in range(3):
        ang = math.radians(30 + 60 * k)
        d = m.to_3x3() @ Vector((math.cos(ang), math.sin(ang), 0))
        b.tube(tuple(c + a * 0.096 - d * (radius + 0.03)), tuple(c + a * 0.096 + d * (radius + 0.03)), 0.009, "iron", 5, chamfer=0, lv=0)
    part = r.moving(name, tuple(c), body, "Spin", tuple(round(v, 6) for v in a), speed, signal, hint or "cooling fan runs while the building has power")
    Pen(part).fan(tuple(c), tuple(a), radius - 0.01, 5, "hull_shade", "safety", 0.08, lv=1)
    return part


def dish(r, body, foot, size=0.32, hint=""):
    """Small dish antenna on a turning fork: Antenne (yaw about y) and Antennenschuessel (nod about x). The fork is wider
    than the dish and the bowl clears the crossbar over the whole nod, the trunnions stop short of the cheeks."""
    x, y, z = foot
    b = Pen(body)
    b.lathe((x, y, z), Y, [(0, 0), (0.13, 0), (0.13, 0.03), (0.08, 0.06), (0, 0.06)], "graphite", 14, lv=1)
    b.ring((x, y + 0.03, z), Y, 0.13, 0.15, 0, 0.025, "safety", 14, 0, lv=0)
    fork = r.moving("Antenne", (x, y + 0.063, z), body, "Turn", Y, 60, "swing", hint or "dish looks to and fro while the building works")
    q = Pen(fork)
    hy = y + 0.33
    cheek = size + 0.06
    q.tube((x, y + 0.063, z), (x, y + 0.093, z), 0.1, "hull_dark", 14, lv=1)
    q.box((x, y + 0.078, z), (2 * cheek + 0.05, 0.03, 0.09), "safety", bevel=0.0, lv=1)
    for s in (-1, 1):
        q.box((x + s * (cheek + 0.0175), (y + 0.063 + hy + 0.06) / 2, z), (0.035, hy + 0.06 - y - 0.063, 0.08), "safety", bevel=0.0, lv=1)
        q.tube((x + s * cheek, hy, z), (x + s * (cheek + 0.05), hy, z), 0.03, "graphite", 10, lv=0)
    plate = r.moving("Antennenschuessel", (x, hy, z), fork, "Turn", X, 12, "swing", "dish nods with its swing")
    q = Pen(plate, axis_frame((x, hy, z), (0, 0.8, 0.6)))
    o = -0.09
    q.lathe((0, 0, o), Z, [(0, -0.03), (size * 0.3, -0.025), (size * 0.75, 0.02), (size, 0.08), (size * 1.03, 0.09), (size * 1.0, 0.1),
                           (size * 0.72, 0.045), (size * 0.28, 0.0), (0, -0.005)], "hull", 24, lv=1)
    q.ring((0, 0, o + 0.055), Z, size * 0.97, size * 1.05, 0, 0.03, "safety", 24, 0, lv=0)
    q.tube((0, 0, o - 0.03), (0, 0, o + size * 0.55), 0.012, "chrome", 6, lv=0)
    q.lathe((0, 0, o + size * 0.55), Z, [(0, 0), (0.028, 0.01), (0.028, 0.04), (0, 0.05)], "glow_cyan", 8, lv=0)
    for s in (-1, 1):
        q.tube((s * size * 0.98, 0, 0), (s * (cheek - 0.004), 0, 0), 0.022, "iron", 8, lv=0)
    return fork, plate


def console(r, body, x, z, width=1.0, desk=0.95, hint="", colour="petrol", anchor=(0, 1.05, 1.7), holo="glow_cyan"):
    """Slanted operating desk facing +z with screen, keys and a hologram emitter; the hologram turns (power).
    `z` = front face of the desk, `anchor` = where the game puts the player's console point (Bedienpult)."""
    p = Pen(body)
    f = Pen(body, bone_frame((x, 0, 0), Z, Y, X))
    hw = width / 2
    body_poly = [(z - 0.42, 0.24), (z, 0.24), (z, 0.34), (z + 0.04, 0.42), (z + 0.04, desk - 0.12), (z - 0.12, desk + 0.08), (z - 0.42, desk + 0.08)]
    f.plate(body_poly, -hw, hw, "hull", 0.025, lv=2)
    cheek = [(z - 0.45, 0.24), (z + 0.06, 0.24), (z + 0.06, desk - 0.1), (z - 0.1, desk + 0.12), (z - 0.45, desk + 0.12)]
    for s in (-1, 1):
        f.plate(cheek, *sorted((s * (hw - 0.01), s * (hw + 0.05))), "safety", 0.015, lv=1)
    front = Pen(body, bone_frame((x, 0, z + 0.04), X, Y, Z))
    front.panel((-hw + 0.06, hw - 0.06), (0.44, desk - 0.18), (-0.01, 0.012), colour, 0.06, bevel=0.006, rivets=False, lv=1)
    front.span((-hw * 0.6, hw * 0.6), (0.68, 0.71), (0.008, 0.02), "glow_cyan", 0, lv=0)
    front.span((-hw + 0.02, hw - 0.02), (0.24, 0.32), (-0.05, -0.02), "graphite_dark", 0, lv=0)
    # slanted desk top, on the slope of the body outline
    lo_pt, hi_pt = Vector((0, desk - 0.12, z + 0.04)), Vector((0, desk + 0.08, z - 0.12))
    vdir = (hi_pt - lo_pt).normalized()
    nrm = Vector((0, -vdir.z, vdir.y)) if vdir.z < 0 else Vector((0, vdir.z, -vdir.y))
    if nrm.y < 0:
        nrm = -nrm
    dl = (hi_pt - lo_pt).length
    d = Pen(body, bone_frame((x, lo_pt.y, lo_pt.z), X, vdir, nrm))
    d.span((-hw + 0.04, hw - 0.04), (0.012, dl - 0.012), (-0.004, 0.012), "graphite", 0.004, lv=1)
    d.span((-hw * 0.5, hw * 0.25), (0.03, dl - 0.04), (0.01, 0.024), "graphite_dark", 0.003, lv=0)
    d.span((-hw * 0.47, hw * 0.22), (0.045, dl - 0.055), (0.02, 0.028), "screen", 0, lv=0)
    for k in range(4):
        h = (0.05, 0.09, 0.07, 0.11)[k]
        d.span((-hw * 0.42 + k * 0.05, -hw * 0.42 + k * 0.05 + 0.03), (0.06, 0.06 + h), (0.024, 0.032), "glow_cyan" if k != 2 else "glow_amber", 0, lv=0)
    for k in range(6):
        d.box((hw * 0.36 + (k % 3) * 0.055, 0.07 + (k // 3) * 0.07, 0.02), (0.04, 0.045, 0.025),
              ("safety", "hull", "hazard", "hull", "red", "petrol")[k], bevel=0.0, lv=0)
    # hologram emitter at the rear edge
    hx, hy, hz = x - hw * 0.62, desk + 0.08, z - 0.28
    p.lathe((hx, hy, hz), Y, [(0.11, 0), (0.11, 0.03), (0.08, 0.05), (0, 0.05)], "graphite", 16, lv=0)
    p.ring((hx, hy + 0.035, hz), Y, 0.05, 0.075, 0, 0.02, holo, 16, 0, lv=0)
    holo_part = r.moving("Hologramm", (hx, hy + 0.2, hz), body, "Spin", Y, 30, "power", hint or "hologram of the building turns over the desk")
    q = Pen(holo_part)
    q.lathe((hx, hy + 0.13, hz), Y, [(0, 0), (0.07, 0.04), (0.04, 0.1), (0.07, 0.16), (0, 0.2)], holo, 8, lv=0)
    q.ring((hx, hy + 0.2, hz), Y, 0.1, 0.112, -0.004, 0.004, holo, 16, 0, lv=0)
    r.anchor("Bedienpult", anchor, body)
    return holo_part


def lamp(r, body, pos, post_from=None):
    """Status lamp (white, tinted by the game) on a post with a collar."""
    x, y, z = pos
    if post_from is not None:
        mast(body, (x, post_from, z), y - 0.2, 0.045, "graphite", collars=False)
        Pen(body).lathe((x, y - 0.22, z), Y, [(0.05, 0), (0.15, 0.03), (0.16, 0.07), (0, 0.08)], "graphite", 14, lv=1)
    p = r.part("Statuslampe", pivot=pos, parent=body)
    Pen(p).lathe((x, y - 0.14, z), Y, [(0.13, 0), (0.15, 0.02), (0.16, 0.14), (0.12, 0.25), (0, 0.29)], "lamp", 16, lv=2)
    return p


def marks(r, body, pos, count, step=0.3, face=Z):
    """Level marks Stufe1..n (the kit's chevron plates)."""
    P.level_marks(r, body, pos, count, step)


def pips(b, c, axis, count, colour, r0=0.045, gap=0.13):
    """Outlet sign: 1..3 round pips on a dark disc, facing `axis` (A = 1, B = 2, C = 3)."""
    a = Vector(axis).normalized()
    m = axis_frame(tuple(c), a)
    p = Pen(b)
    p.lathe(tuple(c), a, [(0, -0.03), (0.2, -0.03), (0.2, 0.0), (0.18, 0.02), (0, 0.02)], "graphite_dark", 20, lv=1)
    p.ring(tuple(c), a, 0.19, 0.22, -0.03, 0.015, colour, 20, 0, lv=1)
    for k in range(count):
        off = (k - (count - 1) / 2) * gap
        q = m @ Vector((off, 0, 0.02))
        p.lathe(tuple(q), a, [(r0, 0), (r0 * 0.8, 0.015), (0, 0.018)], colour, 10, lv=0)


def hoses(b, runs, r=0.03, colour="hose"):
    for pts in runs:
        Pen(b).hose(pts, r, colour, 0.12, 7, lv=0)


# ------------------------------------------------------------------ preview of the code-driven parts
def coded_pose(r, turns=None, shifts=None, scales=None, signals=None, seconds=1.0):
    """Poses the model as the game would: motion table parts from `signals` (gebaeude_kit MOTION TABLE), plus the parts
    LogisticsRig drives: turns {part: (axis, degrees)}, shifts {part: (dx, dy, dz)}, scales {part: factor along y}."""
    turn, shift = {}, {}
    for name, m in (r.motion.items() if signals else ()):
        v = signals.get(m["signal"], 1.0 if m["signal"] == "always" else 0.0)
        if m["move"] == "Slide":
            shift[name] = tuple(c * m["amount"] * v for c in m["axis"])
        else:
            turn[name] = (tuple(m["axis"]), m["amount"] * v * (seconds if m["move"] == "Spin" else 1.0))
    turn.update(turns or {})
    shift.update(shifts or {})
    r.pose(turn)
    r.slide(shift)
    for p in r.parts:
        p.obj.scale = (1, 1, 1)
    for name, f in (scales or {}).items():
        r.stretch(name, f)


def hinge(r, name):
    """LogisticsRig hinge of a flap or clamp: cross(up, radial part of its rest position in the parent)."""
    p = next(q for q in r.parts if q.name == name)
    par = p.parent.pivot if p.parent else (0, 0, 0)
    rx, rz = p.pivot[0] - par[0], p.pivot[2] - par[2]
    v = Vector((0, 1, 0)).cross(Vector((rx, 0, rz)))
    return tuple(v.normalized()) if v.length > 1e-6 else (1, 0, 0)
