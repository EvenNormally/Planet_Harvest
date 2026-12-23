"""g15 Drohnenempfaenger (Building_DroneReceiver): 6 x 6 m, 4.2 m tall. Courier drones deliver here; counterpart of g14.

Concept. An hourglass between four columns: the round pad is the lid of a funnel, the funnel feeds an unloading drum, the drum
feeds the round store at the bottom, the store lets the goods out low on the left (Port_Out, 1.0 m). The middle is open, so one
sees the goods go down. Where the sender is a closed tower with orange arrows up, the receiver is an open frame with green
arrows down.

    silhouette   funnel and drum in an open frame · low round store with ribs · outlet snout with shutter low on the left
    front        desk with hologram, fill column, dials, level marks on a cross girder, arrow board (into the tray)
    right        two fans, ladder to the pad     back   store hatch with hand wheel, vent pipes, knockers on the funnel
    pad          as at the sender, chevrons point inwards, suction hood instead of the beam projector

    movement                                                        signal
    Landeklammer0..3   docking arms rise and hold the drone         LogisticsRig, docked (55 degrees)
    Ladearm            suction hood lowers over the rim             LogisticsRig, docked (28 degrees)
    Warnleuchte        turns slowly, fast while a drone is docked   LogisticsRig
    Trommel            unloading drum turns the goods down          LogisticsRig, works or docked
    Fuellstand, Zeiger0  store level                                LogisticsRig, fill
    Auslassschieber    shutter in front of the outlet lens rises    Work     content changes
    Linse0, Hubstrahllinse   beam lenses turn                       Work
    Klopfer0/1         knockers shake the funnel free               Work
    Landelicht0..3     landing lights rise                          Power
    Luefter0/1, Radar, Messzeiger0, Hologramm                       Power
    Antenne, Antennenschuessel, Windsack                            Reach    sway while the station works
    Landelichtring     ring of light round the well                 Always

Shared geometry: g14_station; helpers: g05_formen.
"""
import math

from mathutils import Matrix, Vector

import g05_formen as F
import g14_station as S
from g05_formen import Form, X, Y, Z, at, bone_frame, cut_rect, moving, radial, wall
from g_hilfe_logistik import coded
from g14_station import (AUDIT_GROUPS, RIG, UNCOVERED_OK, VIEWS, WORK, WORK_SECONDS, WORK_VIEWS)  # noqa: F401

NAME = "Building_DroneReceiver"
DESCRIPTION = ("Drohnenempfaenger 6 x 6 m: runder Landeplatz (Start) als Deckel eines Trichters, Entladetrommel (Trommel), runder Vorrat, "
               "vier Andockarme (Landeklammer0..3), Saughaube (Ladearm), Auslasslinse mit Schieber auf -x (Port_Out), Klopfer, Warnleuchte, "
               "Landelichter, Radar, Windsack, Antenne, Pult mit Hologramm. Bewegte Teile siehe moving, Code-Teile siehe logistics_rig.")
SIZE = 6.2
FOOTPRINT = (6.0, 6.0)
HEIGHT = 4.2
LEVELS = 3
PARTS = S.CODED + ("Trommel",)
ANCHORS = ("Port_Out", "Start")
NO_PORT = True
AO_REACH = 0.35
BUDGET = (34000, 11900, 2720)
CLEAR = S.CLEAR
AUDIT_MOVES = S.AUDIT_MOVES + (("Trommel", "spin", (0, 1, 0), 0, 360),)
AUDIT_ALLOW = ()

STORE_R, STORE_TOP = 1.95, 1.68
DRUM = (1.752, 2.365)          # unloading drum: bottom, top
NECK = 2.42                    # lower rim of the funnel
OUT_Y = 1.0


def store(r, b, s):
    b.lathe((0, 0, 0), Y, [(STORE_R, S.FL - 0.02), (STORE_R, 1.28), (1.80, 1.45), (1.16, 1.60), (1.16, STORE_TOP), (0, STORE_TOP)], "steel", 40, lv=2)
    b.ring((0, 0, 0), Y, STORE_R - 0.03, STORE_R + 0.055, S.FL - 0.015, 0.40, "graphite", 40, 0.0, lv=1)
    b.ring((0, 0, 0), Y, STORE_R - 0.03, STORE_R + 0.05, 1.16, 1.27, s.main, 40, 0.0, lv=2)
    b.ring((0, 0, 0), Y, 0.96, 1.10, STORE_TOP - 0.02, STORE_TOP + 0.045, "graphite", 36, lv=1)
    for k in range(16):
        a = 11.25 + 22.5 * k
        c, e = math.cos(math.radians(a)), math.sin(math.radians(a))
        if abs(e) < 0.25:
            continue                                                                         # outlet and service wall
        m = radial(b.p, (c, 0, e))
        m.plate([(STORE_R - 0.03, 0.38), (STORE_R + 0.085, 0.38), (STORE_R + 0.085, 1.31), (1.84, 1.475), (1.40, 1.58), (1.40, 1.51), (1.78, 1.40)], -0.035, 0.035, "graphite", lv=1)
    for k in range(32):
        a = math.radians(5.625 + 11.25 * k)
        b.screw(((STORE_R + 0.047) * math.cos(a), 1.215, (STORE_R + 0.047) * math.sin(a)), (math.cos(a), 0, math.sin(a)), 0.014)
    # level lamps between the ribs of the front: the store is lit from inside
    for a in (67.5, 90, 112.5, 247.5, 292.5):
        m = radial(b.p, (math.cos(math.radians(a)), 0, math.sin(math.radians(a))))
        for k in range(4):
            m.span((STORE_R - 0.05, STORE_R + 0.018), (0.52 + 0.15 * k, 0.60 + 0.15 * k), (-0.12, 0.12), s.glow if k < 3 else "graphite_dark", lv=0)


def funnel(r, b, s):
    prof = [(0.60, NECK), (0.80, NECK), (0.80, 2.54), (2.02, 3.12), (2.02, 3.31), (1.90, 3.31), (0.60, 2.70), (0.60, NECK)]
    b.lathe((0, 0, 0), Y, prof, "steel_dark", 40, lv=2)
    b.ring((0, 0, 0), Y, 0.77, 0.87, NECK + 0.015, NECK + 0.095, s.main, 32, 0.0, lv=1)
    b.ring((0, 0, 0), Y, 1.98, 2.075, 3.13, 3.20, s.main, 40, 0.0, lv=1)
    for k in range(24):
        a = math.radians(7.5 + 15 * k)
        b.screw((2.068 * math.cos(a), 3.165, 2.068 * math.sin(a)), (math.cos(a), 0, math.sin(a)), 0.015)
    for k in range(12):
        a = math.radians(15 + 30 * k)
        d = Vector((math.cos(a), 0, math.sin(a)))
        m = radial(b.p, d)
        m.plate([(0.78, 2.50), (0.845, 2.50), (2.05, 3.075), (2.05, 3.16), (1.98, 3.16)], -0.03, 0.03, "graphite", lv=0)
        # chevrons on the cone run down to the drum
        e = math.radians(30 * k)
        d = Vector((math.cos(e), 0, math.sin(e)))
        up = (d * 1.22 + Vector((0, 0.58, 0))).normalized()
        side = Vector(Y).cross(d).normalized()
        f = b.sub(bone_frame(tuple(d * 0.80 * math.cos(math.pi / 40) + Vector((0, 2.54, 0))), side, up, side.cross(up)))
        for j, v in enumerate((0.36, 0.62, 0.88)):
            h = 0.07 + 0.035 * j
            f.plate([(-h, v + 0.14), (-h, v + 0.05), (0, v - 0.05), (h, v + 0.05), (h, v + 0.14), (0, v + 0.04)], -0.03, 0.017, s.main if j else s.glow, lv=1 if j == 2 and k % 2 == 0 else 0)
    # struts that carry the neck
    for k in range(4):
        a = math.radians(45 + 90 * k)
        m = radial(b.p, (math.cos(a), 0, math.sin(a)))
        m.span((1.045, 1.125), (STORE_TOP - 0.03, 2.72), (-0.045, 0.045), "graphite", lv=1)
        m.span((1.03, 1.14), (STORE_TOP + 0.03, STORE_TOP + 0.14), (-0.06, 0.06), s.main, lv=0)


def drum(r, b, s):
    """Trommel: cell wheel under the funnel neck, every cell takes a lump down into the store."""
    y0, y1 = DRUM
    p = coded(r, "Trommel", (0, y0, 0), b.p)
    f = Form(p)
    f.lathe((0, 0, 0), Y, [(0, y0), (0.90, y0), (0.94, y0 + 0.03), (0.94, y0 + 0.085), (0.88, y0 + 0.11), (0.36, y0 + 0.16), (0.36, y1 - 0.10), (0, y1 - 0.10)], "steel_dark", 36, lv=2)
    f.ring((0, 0, 0), Y, 0.66, 0.92, y1 - 0.06, y1, s.main, 36, 0.0, lv=1)
    f.ring((0, 0, 0), Y, 0.335, 0.385, y0 + 0.22, y0 + 0.30, s.glow, 24, lv=0)
    for k in range(8):
        a = math.radians(45 * k)
        m = radial(p, (math.cos(a), 0, math.sin(a)))
        m.plate([(0.33, y0 + 0.12), (0.87, y0 + 0.08), (0.90, y1 - 0.03), (0.68, y1 - 0.03), (0.33, y1 - 0.13)], -0.016, 0.016, "steel", lv=1)
        m.span((0.878, 0.936), (y0 + 0.095, y1 - 0.02), (-0.03, 0.03), s.dark, lv=0)
        c = math.radians(45 * k + 22.5)
        S.lump(f, (0.62 * math.cos(c), y0 + 0.235, 0.62 * math.sin(c)), 0.14 + 0.02 * (k % 3), k, 0)
        if k % 2:
            S.lump(f, (0.75 * math.cos(c + 0.1), y0 + 0.17, 0.75 * math.sin(c + 0.1)), 0.075, k + 3, 0)


def outlet(r, b, s):
    """Snout of the store on the left: beam lens behind a shutter that rises while goods leave."""
    f = wall(b.p, "left", 0)
    c = f.shift(0, OUT_Y, 0)
    c.pierced(F.square(0.46, 0.13), 0.385, 1.86, 2.60, "graphite", 28, bevel=0.0, lv=2)
    c.lathe((0, 0, 0), Z, [(0.42, 2.10), (0.42, 2.16), (0, 2.16)], "graphite_dark", 28, lv=2)
    c.annulus(F.square(0.485, 0.14), F.square(0.44, 0.12), 2.42, 2.50, s.main, lv=2)
    c.annulus(F.square(0.485, 0.14), F.square(0.44, 0.12), 2.16, 2.21, "steel", lv=0)
    f.span((-0.34, 0.34), (S.FL - 0.02, 0.60), (1.75, 2.52), "graphite_dark", lv=1)
    F.wave_lens(r, b.p, "Linse0", (-2.74, OUT_Y, 0), (-1, 0, 0), 0.30, s.main, 140, "outlet lens turns while goods leave", glow=s.glow, back=0.595)
    for e in (-1, 1):
        # guide rails of the shutter and their stays
        f.plate([(e * 0.392, 0.585), (e * 0.455, 0.585), (e * 0.455, 2.03), (e * 0.392, 2.03)], 2.57, 2.785, "steel_dark", lv=2)
        f.span(sorted((e * 0.30, e * 0.463)), (0.578, 2.036), (2.838, 2.868), "steel_dark", lv=1)
        f.span(sorted((e * 0.400, e * 0.447)), (0.592, 2.024), (2.77, 2.85), "graphite", lv=1)
        f.beam((e * 0.415, 1.90, 2.62), (e * 0.415, 1.90, 2.18), 0.05, 0.05, "graphite", Y, 1)
        for v in (0.74, 1.30, 1.82):
            f.screw((e * 0.41, v, 2.868), Z, 0.014)
    f.span((-0.48, 0.48), (2.02, 2.10), (2.60, 2.88), "graphite", lv=1)
    f.span((-0.24, 0.24), (2.045, 2.075), (2.86, 2.895), s.glow, lv=0)
    f.tube((-2.06, 1.90, 2.20), (2.06, 1.90, 2.20), 0.035, "graphite", 10, lv=1)
    p = moving(r, "Auslassschieber", (-2.81, 0.66, 0), b.p, "Slide", Y, 0.68, "working", "shutter before the outlet lens rises while goods leave", 3)
    q = wall(p, "left", 0)
    q.span((-0.355, 0.355), (0.655, 1.315), (2.797, 2.826), "steel", lv=2)
    q.stripes((-0.28, 0.28), (0.68, 0.78), (2.81, 2.832), 4)
    q.plate([(-0.17, 1.20), (-0.17, 1.08), (0, 0.92), (0.17, 1.08), (0.17, 1.20), (0, 1.04)], 2.81, 2.838, s.main, lv=2)
    q.span((-0.28, 0.28), (1.25, 1.29), (2.81, 2.838), "graphite")
    r.anchor("Port_Out", (-3.0, OUT_Y, 0), b.p)


def knocker(r, b, s, i):
    """Klopfer{i}: ram on the back of the funnel that shakes the goods loose."""
    a = math.radians(-90 + (-30 if i == 0 else 30))
    d = Vector((math.cos(a), 0, math.sin(a)))
    up = (d * 1.22 + Vector((0, 0.58, 0))).normalized()
    side = Vector(Y).cross(d).normalized()
    foot = d * 1.62 + Vector((0, 2.54 + (1.62 - 0.80) * 0.58 / 1.22, 0))
    m = bone_frame(tuple(foot), side, up, side.cross(up))
    f = Form(b.p, m)
    f.span((-0.13, 0.13), (-0.13, 0.13), (-0.03, 0.03), "graphite", lv=1)
    for e in (-1, 1):
        f.tube((e * 0.095, 0, 0.02), (e * 0.095, 0, 0.27), 0.014, "chrome", 8)
    f.span((-0.125, 0.125), (-0.05, 0.05), (0.255, 0.30), s.main, lv=0)
    n = tuple(side.cross(up))
    p = moving(r, f"Klopfer{i}", tuple(foot + Vector(n) * 0.14), b.p, "Bob", n, 0.03, "working", "knocker shakes the goods loose in the funnel", 3, rate=2.2, delay=0.5)
    g = Form(p, m)
    g.tube((0, 0, 0.075), (0, 0, 0.205), 0.062, "steel", 14, lv=1)
    g.ring((0, 0, 0), Z, 0.055, 0.074, 0.12, 0.155, "hazard", 14)


def frame(r, b, s):
    """Cross girder with level marks and arrow board, braces, guard rails, back of the store."""
    f = wall(b.p, "front", 0)
    f.girder((-2.08, 2.20, 2.215), (2.08, 2.20, 2.215), Y, 0.17, 0.15, "graphite", lv=2)
    f.span((-0.60, 0.40), (2.02, 2.38), (2.27, 2.425), "graphite", lv=1)
    f.span((-0.62, 0.42), (2.365, 2.41), (2.26, 2.46), s.main, lv=0)
    S.sign(b, s, 2.25)
    for u in (-1.72, -0.98):
        f.span((u - 0.03, u + 0.03), (2.85, 3.14), (2.215, 2.285), "graphite", lv=1)
    # guard rail before the store
    for v in (0.72, 1.10):
        f.tube((-2.06, v, 2.22), (2.06, v, 2.22), 0.022, "chrome", 8, lv=1)
    for u in (-0.45, 0.55, 1.45):
        f.tube((u, S.FL - 0.02, 2.22), (u, 1.135, 2.22), 0.027, "chrome", 8, lv=1)
        f.box((u, S.FL + 0.004, 2.22), (0.10, 0.03, 0.10), "graphite")
    g = wall(b.p, "back", 0)
    for side in ("front", "back", "left"):
        w = wall(b.p, side, 0)
        for e in (-1, 1):
            w.beam((e * 2.12, 2.52, 2.20), (e * 1.42, 3.12, 2.20), 0.075, 0.09, "graphite", Z, 1)
            w.span(sorted((e * 1.99, e * 2.06)), (2.44, 2.62), (2.10, 2.30), s.main, lv=0)
    # store hatch with hand wheel
    g.span((-0.52, 0.52), (0.44, 1.14), (1.70, 2.06), "steel_dark", 0.015, lv=1)
    g.plate(cut_rect(-0.42, 0.42, 0.50, 1.08, 0.10), 2.04, 2.10, s.main, 0.0, lv=1)
    g.plate(cut_rect(-0.36, 0.36, 0.56, 1.02, 0.08), 2.08, 2.115, "steel", 0.0, lv=0)
    g.tube((0, 0.79, 2.10), (0, 0.79, 2.22), 0.03, "graphite", 10)
    g.ring((0, 0.79, 2.19), Z, 0.135, 0.17, 0, 0.035, "hazard", 20)
    for k in range(3):
        a = math.radians(90 + 120 * k)
        g.beam((0, 0.79, 2.2075), (0.15 * math.cos(a), 0.79 + 0.15 * math.sin(a), 2.2075), 0.026, 0.02, "graphite", Z)
    for e in (-1, 1):
        g.box((e * 0.40, 0.79, 2.115), (0.09, 0.14, 0.05), "iron")
        # vent pipes from the store up to the pad beam
        g.line([(e * 1.38, 1.35, 1.30), (e * 1.38, 1.98, 1.30), (e * 1.38, 2.10, 2.02), (e * 1.38, 2.36, 2.20), (e * 1.38, 3.10, 2.20)], 0.055, "steel", 0.14, 12, lv=1)
        g.ring((e * 1.38, 2.62, 2.20), Y, 0.045, 0.075, 0, 0.07, s.main, 14)
        g.ring((e * 1.38, 1.62, 1.30), Y, 0.045, 0.08, 0, 0.05, "graphite", 14)
    for v in (0.72, 1.10):
        g.tube((-2.06, v + 0.004, 2.30), (-0.64, v + 0.004, 2.30), 0.02, "chrome", 8, lv=1)
        g.tube((0.64, v + 0.004, 2.30), (2.06, v + 0.004, 2.30), 0.02, "chrome", 8, lv=1)
    for u in (-0.66, 0.66):
        g.tube((u, S.FL - 0.02, 2.30), (u, 1.135, 2.30), 0.026, "chrome", 8, lv=1)


def build(r):
    s = S.RECEIVE
    b = S.frame(r, s)
    store(r, b, s)
    funnel(r, b, s)
    drum(r, b, s)
    outlet(r, b, s)
    for i in range(2):
        knocker(r, b, s, i)
    frame(r, b, s)
    r.collider("Auslass", (-2.64, 1.0, 0.0), (0.5, 0.86, 0.9))
    r.collider("Schieber", (-2.70, 1.77, 0.0), (0.42, 0.72, 1.0))
