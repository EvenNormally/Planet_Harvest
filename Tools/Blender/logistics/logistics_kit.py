"""Planet Harvest · logistics kit (Blender 5.1, headless), a thin layer on Tools/Blender/pumpen/pump_kit.py.

The logistics buildings of ENTSCHEIDUNGEN.md #238 and #240 (merger, sorter, drone sender, drone receiver) are grid
buildings with moving parts, so they use the pump kit unchanged: origin = footprint centre at the foot, +z = operating
side, three levels of detail in one FBX, "COL_Box_*" collider proxies, anchors, "Statuslampe", "Stufe1..n". Only the
output folders differ (blend/ and manifest/ next to this file); Editor/RobotModelImport reads manifest/ as well.

------------------------------------------------------------------ MOTION CONTRACT (Assets/_Game/Buildings/LogisticsRig.cs)
Unity space: metres, x right, y up, z forward. All parts are optional; i counts from 0.

  Trommel            collecting drum of the merger, spins about y while material passes
  Einlassklappe{i}   inlet flaps of the merger (one per inlet), open by RIG["flap"] degrees about their hinge while material
                     passes; hinge = horizontal axis across the chute = cross(y, radial direction of the flap's pivot)
  Waehlkopf          selector head of the sorter, yaws about y to the outlet that hands out (rest = outlet A, -x side;
                     outlet B (-z) = -90 degrees, outlet C (+x) = 180 degrees, Unity rotation sense)
  Klappe{i}          outlet gates of the sorter A/B/C, lift along y by RIG["gate"] while open
  Warnleuchte        beacon reflector, spins about y while the building works
  Landeklammer{i}    landing clamps on the pad at +z, +x, -z, -x (i = 0..3), close inwards by RIG["clamp"] degrees about
                     the horizontal axis across their radial direction (cross(y, radial)) while a drone is docked
  Ladearm            loading arm from the +x/+z roof corner over the pad, lowers by RIG["arm"] degrees about the horizontal
                     axis (-1, 0, 1)/sqrt(2) while a drone loads or unloads
  Fuellstand         column in the sight glass, pivot at its foot, scaled along y by the store's fill
  Zeiger{i}          gauge needle facing +z, turns about z (as in the pump kit: +120 = empty, -120 = full)

RIG numbers go into the manifest; LogisticsRig carries the same table and an EditMode test compares both.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "pumpen")))

import pump_kit as P  # noqa: E402
from pump_kit import K, R  # noqa: E402,F401

K.PALETTE.update({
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
})


class Station(P.Pump):
    """One logistics building; writes into this kit's folders."""

    def write(self, module, rig):
        old_robot, old_pump = R.HERE, P.HERE
        R.HERE = P.HERE = HERE
        try:
            fbx = R.Robot.write(self, module)
        finally:
            R.HERE, P.HERE = old_robot, old_pump
        path = os.path.join(HERE, "manifest", self.name + ".json")
        with open(path, encoding="utf-8") as fh:
            entry = json.load(fh)
        entry["footprint"] = list(self.footprint)
        entry["height"] = self.height
        entry["rig"] = rig
        entry["parts"] = {k: v for k, v in entry["parts"].items() if not self._proxy(k)}
        entry["colliders"] = [p.name for p in self.parts if self._proxy(p.name)]
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(entry, fh, indent=1, ensure_ascii=False)
            fh.write("\n")
        return fbx


def check(r, mod):
    """Contract of a logistics building: the pump checks plus the ports this kind needs."""
    return P.check(r, mod)


# ------------------------------------------------------------------ shared pieces

def pad(r, body, y, w, d, clamps=4):
    """Landing pad on the roof at height y: deck plate, glowing circle, corner lights and Landeklammer0..3."""
    P.bx(body, (0, y - 0.09, 0), (w, 0.18, d), "pad", b=0.03, keep=True)
    P.bx(body, (0, y + 0.005, 0), (w - 0.3, 0.02, d - 0.3), "graphite_dark", b=0.0, keep=True)
    P.rg(body, (0, y + 0.01, 0), P.Y, 1.45, 1.6, 0.03, "glow_amber", 32, keep=True)
    P.rg(body, (0, y + 0.01, 0), P.Y, 0.55, 0.65, 0.03, "hazard", 24)
    if body.tool.lod == 0:
        # "H"-like landing mark of three bars
        P.bx(body, (-0.45, y + 0.02, 0), (0.14, 0.02, 1.0), "hazard", b=0.0)
        P.bx(body, (0.45, y + 0.02, 0), (0.14, 0.02, 1.0), "hazard", b=0.0)
        P.bx(body, (0, y + 0.02, 0), (0.9, 0.02, 0.14), "hazard", b=0.0)
    for sx in (-1, 1):
        for sz in (-1, 1):
            P.cy(body, (sx * (w / 2 - 0.2), y, sz * (d / 2 - 0.2)), P.Y, 0.09, 0.1, "glow_amber", 10, keep=True)
    points = ((0, 1.05), (1.05, 0), (0, -1.05), (-1.05, 0))
    for i, (x, z) in enumerate(points[:clamps]):
        c = r.part(f"Landeklammer{i}", pivot=(x, y + 0.06, z), parent=body)
        yaw = 0 if x == 0 else 90
        P.bx(c, (x, y + 0.08, z), (0.5, 0.12, 0.16), "safety", rot=(0, yaw, 0), b=0.02, keep=True)
        P.bx(c, (x * 0.92, y + 0.2, z * 0.92), (0.4, 0.22, 0.08), "safety_dark", rot=(0, yaw, 0), b=0.01)


def store_window(r, body, foot, height, radius=0.07):
    """Sight glass with the fill column Fuellstand on the operating side."""
    level = r.part("Fuellstand", pivot=(foot[0], foot[1] + 0.08, foot[2]), parent=body)
    P.sight_glass(body, level, foot, height, radius)
    return level


def gauge_with_needle(r, body, centre, radius=0.18, index=0):
    P.gauge(body, centre, radius)
    n = r.part(f"Zeiger{index}", pivot=centre, parent=body)
    P.needle(n, centre, radius)


def drone_station(r, sender, levels, height):
    """Drone sender (sender=True) or receiver: hall 6 x 6 m with the landing pad on its roof (anchor "Start"),
    clamps, loading arm, beacon; the sender takes chains through a hopper on -x (Port_In), the receiver hands out
    through a spout on -x (Port_Out)."""
    colour, dark = ("send", "safety_dark") if sender else ("receive", "receive_dark")
    b = r.part("Rumpf")
    P.plinth(b, 5.9, 5.9)
    roof = height - 0.9
    # ---- hall: walls with pilasters, window band, roof slab
    P.bx(b, (0, 0.24 + (roof - 0.24) / 2, 0), (4.8, roof - 0.24, 4.8), colour, b=0.05, keep=True)
    P.bx(b, (0, roof - 0.55, 0), (4.86, 0.42, 4.86), "glass", b=0.02, keep=True)
    for sx in (-1, 1):
        for sz in (-1, 1):
            P.bx(b, (sx * 2.35, 0.24 + (roof - 0.24) / 2, sz * 2.35), (0.32, roof - 0.24, 0.32), "graphite", b=0.03, keep=True)
    if b.tool.lod == 0:
        for k in range(-1, 2):
            P.bx(b, (k * 1.2, roof - 0.55, 2.44), (0.08, 0.42, 0.04), "graphite", b=0.0)
            P.bx(b, (2.44, roof - 0.55, k * 1.2), (0.04, 0.42, 0.08), "graphite", b=0.0)
        b.stripes((0, 0.55, 2.42), (4.2, 0.22, 0.012), 14)
    # roll-up door on the operating side
    P.bx(b, (1.2, 1.25, 2.41), (1.8, 2.0, 0.05), "hull_shade", b=0.01, keep=True)
    if b.tool.lod < 2:
        for k in range(8):
            P.bx(b, (1.2, 0.35 + k * 0.24, 2.44), (1.78, 0.03, 0.02), "hull_dark", b=0.0)
    # ---- roof with the pad
    P.bx(b, (0, roof - 0.17, 0), (5.2, 0.16, 5.2), "graphite", b=0.03, keep=True)
    pad(r, b, roof + 0.18, 4.4, 4.4)
    r.anchor("Start", (0, roof + 0.2, 0), b)
    # rails around the pad (gap at the loading arm)
    if b.tool.lod < 2:
        P.railing(b, [(-2.5, roof, 2.5), (-2.5, roof, -2.5), (2.5, roof, -2.5), (2.5, roof, 0.9)], 0.45, "safety")
    # ---- loading arm: post at the +x/+z corner, arm over the pad, pitches down about x
    P.cy(b, (2.2, roof, 2.2), P.Y, 0.16, 0.5, "graphite", 12, keep=True)
    arm = r.part("Ladearm", pivot=(2.2, roof + 0.55, 2.2), parent=b)
    P.cy(arm, (2.2, roof + 0.45, 2.2), P.Y, 0.2, 0.2, dark, 14, keep=True)
    P.beam(arm, (2.2, roof + 0.55, 2.2), (0.7, roof + 0.55, 0.7), 0.16, 0.2, "safety", keep=True)
    P.cy(arm, (0.7, roof + 0.25, 0.7), P.Y, 0.18, 0.3, "graphite", 14, keep=True)
    P.rg(arm, (0.7, roof + 0.22, 0.7), P.Y, 0.12, 0.2, 0.04, "glow_cyan", 14)
    # ---- beacon mast at the back corner
    P.bar(b, (-2.2, roof, -2.2), (-2.2, height - 0.28, -2.2), 0.06, "chrome", 8, keep=True)
    w = r.part("Warnleuchte", pivot=(-2.2, height - 0.16, -2.2), parent=b)
    P.lathe(w, (-2.2, height - 0.28, -2.2), P.Y, [(0, 0), (0.13, 0), (0.13, 0.2), (0.09, 0.26), (0, 0.27)], "glow_amber", 12, keep=True)
    P.bx(w, (-2.2, height - 0.16, -2.12), (0.18, 0.12, 0.03), "chrome", b=0.0)
    # antenna dish next to the beacon
    P.bar(b, (-2.2, height - 0.7, -2.2), (-1.85, height - 0.55, -1.95), 0.03, "chrome", 6)
    P.lathe(b, (-1.85, height - 0.55, -1.95), (0.5, 0.6, 0.6), [(0, 0), (0.22, 0.06), (0.26, 0.12), (0, 0.04)], "hull", 16)
    # ---- chain side (-x)
    if sender:
        P.lathe(b, (-2.45, 1.0, 0), P.Y, [(0.16, 0), (0.22, 0), (0.5, 0.62), (0.55, 0.68), (0.47, 0.66), (0.18, 0.05)], "hull", 22, keep=True)
        P.rg(b, (-2.45, 1.66, 0), P.Y, 0.46, 0.55, 0.05, "glow_cyan", 22, keep=True)
        P.bar(b, (-2.45, 0.24, 0), (-2.45, 0.95, 0), 0.08, "graphite", 8, keep=True)
        r.anchor("Port_In", (-2.9, 2.2, 0), b)
    else:
        P.pipe(b, [(-2.4, 1.0, 0), (-2.75, 1.0, 0)], 0.17, dark)
        P.lathe(b, (-2.75, 1.0, 0), (-1, 0, 0), [(0, 0), (0.2, 0), (0.27, 0.08), (0.27, 0.12), (0, 0.1)], "safety", 18, keep=True)
        P.rg(b, (-2.83, 1.0, 0), (-1, 0, 0), 0.18, 0.24, 0.03, "glow_cyan", 18)
        P.bar(b, (-2.6, 0.24, 0), (-2.6, 0.82, 0), 0.06, "graphite", 8, keep=True)
        r.anchor("Port_Out", (-3.0, 1.0, 0), b)
    # ---- operating side (+z): console, store window, gauge, level marks, lamp
    P.console(r, b, (-1.2, 0.95, 2.72))
    store_window(r, b, (-2.15, 0.3, 2.7), 1.9)
    P.bx(b, (2.3, 0.9, 2.72), (0.1, 1.3, 0.1), "graphite", keep=True)
    P.bx(b, (2.3, 1.45, 2.76), (0.5, 0.5, 0.08), "hull", b=0.03, keep=True)
    gauge_with_needle(r, b, (2.3, 1.45, 2.81), 0.18)
    P.level_marks(r, b, (-0.4, 2.2, 2.47), levels)
    P.lamp(r, b, (2.75, 2.0, 2.75), post_from=0.24)
    r.collider("Sockel", (0, 0.12, 0), (5.9, 0.24, 5.9))
    r.collider("Halle", (0, roof / 2 + 0.1, 0), (5.0, roof, 5.0))
    r.collider("Pult", (-1.2, 0.7, 2.67), (1.0, 1.0, 0.5))
    return b
