"""Orbital hub station and teleporter pad (Paket 4 Raumstation-Hub, 29.11.2026).

Unity space, metres, floor of the station deck at y = 0, front = +Z. The dome is open between its ribs on purpose:
the game renders every model opaque (shared vertex-colour finish), so the panorama "windows" are real gaps and the
player looks through them at the live voxel planet.
"""
import math

from ph_lib import Model, model
from models_machines import beam

R = 8.0          # deck radius
DOME = 7.8       # dome sphere radius around (0, 1, 0)


@model("Station")
def SpaceStation():
    m = Model("SpaceStation", "Station",
              "Orbitale Hub-Station (Ø 16 m Deck, offene Panoramakuppel): Teleporter, Upgrade-Bank, Globussockel, "
              "Andockstelle. Boden bei y=0. Ring dreht um Y.")
    deck = m.group("Deck", (0, 0, 0))
    deck.cyl((0, -0.2, 0), (2 * R, 0.4, 2 * R), "beige", n=24)
    deck.cyl((0, 0.01, 0), (11.0, 0.02, 11.0), "purple_dark", n=24)
    deck.cyl((0, 0.02, 0), (5.0, 0.02, 5.0), "frame", n=24)
    for k in range(8):
        a = k * 45
        deck.box((0, 0.025, 0), (0.12, 0.02, 10.6), "teal", rot=(0, a, 0))
    deck.lathe([(R, -0.4), (7.6, -1.4), (6.0, -2.6), (3.5, -3.6), (1.2, -4.2), (0, -4.4)], (0, 0, 0), "graphite", n=24)
    deck.lathe([(7.7, -1.1), (7.9, -1.1), (7.7, -1.5), (7.5, -1.5)], (0, 0, 0), "purple", n=24, closed=True)
    deck.torus((0, -2.6, 0), 12.2, 0.14, "glow_cyan", n=24, m=4)
    deck.cyl((0, -4.6, 0), (1.0, 0.6, 1.0), "orange", n=12)
    deck.sphere((0, -5.0, 0), (0.5, 0.4, 0.5), "glow_orange", n=10)
    # parapet (eye height of the player is ~1.8 m: the planet is visible over it)
    deck.lathe([(R - 0.4, 0), (R, 0), (R, 1.0), (R - 0.4, 1.0)], (0, 0, 0), "frame", n=24, closed=True)
    deck.torus((0, 1.0, 0), 2 * R - 0.2, 0.18, "mint", n=24, m=4)
    deck.torus((0, 0.45, 0), 2 * R - 0.75, 0.06, "glow_mint", n=24, m=4)
    # dome ribs and rings
    top = math.radians(72)
    for k in range(12):
        a = math.radians(k * 30 + 15)
        pts = []
        for i in range(10):
            t = top * i / 9
            r = DOME * math.cos(t)
            pts.append((r * math.sin(a), 1.0 + DOME * math.sin(t), r * math.cos(a)))
        deck.tube(pts, 0.13, "frame", sides=8)
    mid = math.radians(42)
    deck.torus((0, 1.0 + DOME * math.sin(mid), 0), 2 * DOME * math.cos(mid), 0.16, "frame", n=24, m=4)
    crown_y = 1.0 + DOME * math.sin(top)
    crown_d = 2 * DOME * math.cos(top)
    deck.torus((0, crown_y, 0), crown_d + 0.2, 0.34, "graphite", n=20, m=4)
    deck.cyl((0, crown_y + 0.05, 0), (crown_d, 0.3, crown_d), "beige", n=20)
    deck.sphere((0, crown_y - 0.2, 0), (0.7, 0.3, 0.7), "glow_yellow", n=10)
    deck.cyl((0, crown_y + 0.6, 0), (0.12, 1.2, 0.12), "steel", n=8)
    deck.sphere((0, crown_y + 1.25, 0), (0.25, 0.25, 0.25), "glow_red", n=8)
    # benches for the crew
    for s in (-1, 1):
        deck.box((s * 5.2, 0.25, 1.5), (0.7, 0.5, 2.2), "purple", rot=(0, s * 20, 0), bevel=0.12)
        deck.box((s * 5.2, 0.52, 1.5), (0.6, 0.06, 2.0), "beige", rot=(0, s * 20, 0))

    # rotating outer ring deck
    ring = m.group("Ring", (0, 0, 0))
    ring.torus((0, -0.6, 0), 21.0, 0.8, "purple", n=32, m=6)
    ring.torus((0, -0.6, 0), 21.0, 0.3, "glow_cyan", n=32, m=4, rot=(0, 0, 0))
    for k in range(6):
        a = math.radians(k * 60)
        p0 = (R * 0.95 * math.sin(a), -0.6, R * 0.95 * math.cos(a))
        p1 = (10.3 * math.sin(a), -0.6, 10.3 * math.cos(a))
        beam(ring, p0, p1, 0.35, 0.35, "frame")
        ring.sphere((10.5 * math.sin(a + 0.26), -0.15, 10.5 * math.cos(a + 0.26)), (0.25, 0.25, 0.25), "glow_mint", n=8)

    # teleporter platform (south, -Z)
    tz = -5.0
    tele = m.group("Teleporter", (0, 0, tz))
    tele.cyl((0, 0.1, tz), (2.9, 0.2, 2.9), "graphite", n=20)
    tele.cyl((0, 0.22, tz), (2.4, 0.06, 2.4), "teal", n=20)
    tele.torus((0, 0.26, tz), 2.55, 0.1, "glow_cyan", n=20, m=4)
    for k in range(3):
        a = math.radians(k * 120 + 60)
        x, z = 1.5 * math.sin(a), tz + 1.5 * math.cos(a)
        tele.box((x, 1.1, z), (0.22, 2.2, 0.22), "frame", rot=(0, math.degrees(a), 0))
        tele.sphere((x, 2.3, z), (0.24, 0.24, 0.24), "glow_cyan", n=8)
    hover = m.group("TeleporterRing", (0, 1.6, tz), parent=tele)
    hover.torus((0, 1.6, tz), 2.2, 0.09, "glow_violet", n=20, m=4)
    hover.torus((0, 1.6, tz), 2.45, 0.05, "steel", n=20, m=4)

    # upgrade bank (north, +Z, operator faces +Z)
    bz = 5.0
    bank = m.group("Upgradebank", (0, 0, bz))
    bank.box((0, 0.5, bz + 0.2), (3.2, 1.0, 1.0), "beige", bevel=0.12)
    bank.box((0, 1.05, bz), (3.4, 0.12, 1.3), "graphite", rot=(-12, 0, 0))
    bank.box((0, 1.12, bz - 0.1), (2.6, 0.04, 0.8), "teal", rot=(-12, 0, 0))
    bank.box((0, 2.05, bz + 0.65), (3.1, 1.6, 0.18), "dark", bevel=0.08)
    bank.box((0, 2.05, bz + 0.55), (2.8, 1.35, 0.03), "purple_dark")
    for s in (-1, 1):
        bank.box((s * 1.42, 2.05, bz + 0.52), (0.05, 1.35, 0.03), "glow_cyan")
        bank.box((s * 1.75, 1.3, bz + 0.2), (0.3, 2.6, 0.5), "frame", bevel=0.08)
        bank.sphere((s * 1.75, 2.7, bz + 0.2), (0.3, 0.3, 0.3), "orange", n=8)
    for k in range(4):
        bank.box((-0.9 + k * 0.6, 1.16, bz - 0.25), (0.32, 0.05, 0.22), ("mint", "yellow", "orange", "purple")[k], rot=(-12, 0, 0))
    bank.box((0, 2.8, bz + 0.55), (2.8, 0.06, 0.03), "glow_mint")
    holo = m.group("Hologramm", (0, 1.75, bz - 0.2), parent=bank)
    holo.crystal((0, 1.55, bz - 0.2), 0.5, 0.16, "glow_mint", n=6)
    lamp = m.group("Statusleuchte", (1.3, 1.25, bz - 0.4), parent=bank)
    lamp.sphere((1.3, 1.25, bz - 0.4), (0.14, 0.14, 0.14), "glow_mint", n=8)

    # globe pedestal (centre): the game draws the live hologram globe above it
    ped = m.group("Globussockel", (0, 0, 0))
    ped.cyl((0, 0.4, 0), (1.5, 0.8, 1.5), "frame", n=16)
    ped.cyl((0, 0.85, 0), (1.1, 0.1, 1.1), "teal", n=16)
    ped.torus((0, 0.84, 0), 1.6, 0.1, "glow_cyan", n=16, m=4)
    for k in range(3):
        a = math.radians(k * 120)
        ped.box((0.62 * math.sin(a), 1.05, 0.62 * math.cos(a)), (0.08, 0.35, 0.08), "steel", rot=(0, math.degrees(a), 0))

    # docking port (+X) and solar wings (-X)
    dock = m.group("Andockstelle", (R, -0.3, 0))
    beam(dock, (R - 0.2, -0.3, 0), (12.2, -0.3, 0), 0.9, 0.9, "graphite")
    dock.torus((12.5, -0.3, 0), 2.3, 0.32, "orange", rot=(0, 0, 90), n=16, m=6)
    dock.torus((12.6, -0.3, 0), 1.7, 0.1, "glow_yellow", rot=(0, 0, 90), n=16, m=4)
    dock.hazard((11.0, 0.18, 0), 1.6, 0.3, rot=(-90, 90, 0), stripes=5)
    solar = m.group("Solarflügel", (-R, -0.6, 0))
    beam(solar, (-R + 0.2, -0.6, 0), (-17.5, -0.6, 0), 0.3, 0.3, "steel")
    for s in (-1, 1):
        for k in range(2):
            x = -12.0 - k * 3.4
            solar.box((x, -0.6, s * 1.9), (3.1, 0.08, 3.0), "purple", bevel=0.03)
            solar.box((x, -0.55, s * 1.9), (2.9, 0.02, 0.06), "teal")
            solar.box((x, -0.55, s * 1.9), (0.06, 0.02, 2.8), "teal")
    m.build()
    m.begin_clip("Work", 240)
    m.spin("Ring", (0, 1, 0), 1, steps_per_turn=12)
    m.spin("TeleporterRing", (0, 1, 0), 4, steps_per_turn=8)
    m.bob("Hologramm", (0, 0.08, 0), cycles=4)
    return m


@model("Station")
def TeleportPad():
    m = Model("TeleportPad", "Station",
              "Teleporter-Pad (Ø 2.9 m) an der Basis und in der Station. Ring schwebt und dreht um Y.")
    pad = m.group("Plattform", (0, 0, 0))
    pad.cyl((0, 0.1, 0), (2.9, 0.2, 2.9), "graphite", n=20)
    pad.cyl((0, 0.22, 0), (2.4, 0.06, 2.4), "teal", n=20)
    pad.cyl((0, 0.25, 0), (1.2, 0.02, 1.2), "purple_dark", n=20)
    pad.torus((0, 0.26, 0), 2.55, 0.1, "glow_cyan", n=20, m=4)
    for k in range(3):
        a = math.radians(k * 120 + 60)
        x, z = 1.5 * math.sin(a), 1.5 * math.cos(a)
        pad.box((x, 1.1, z), (0.22, 2.2, 0.22), "frame", rot=(0, math.degrees(a), 0))
        pad.box((x, 0.5, z), (0.34, 0.3, 0.34), "orange", rot=(0, math.degrees(a), 0))
        pad.sphere((x, 2.3, z), (0.24, 0.24, 0.24), "glow_cyan", n=8)
    pad.hazard((0, 0.13, 1.47), 1.2, 0.18, stripes=4)
    ring = m.group("Ring", (0, 1.6, 0))
    ring.torus((0, 1.6, 0), 2.2, 0.09, "glow_violet", n=20, m=4)
    ring.torus((0, 1.6, 0), 2.45, 0.05, "steel", n=20, m=4)
    lamp = m.group("Statusleuchte", (0, 2.6, -1.5))
    lamp.sphere((0, 2.6, -1.5), (0.18, 0.18, 0.18), "glow_mint", n=8)
    m.build()
    m.begin_clip("Work", 48)
    m.spin("Ring", (0, 1, 0), 1, steps_per_turn=8)
    m.bob("Ring", (0, 0.1, 0))
    return m


@model("Station")
def FoundationBlock():
    m = Model("FoundationBlock", "Station",
              "Fundament-Sockel, 1 × 1 × 1 m, Pivot = Oberkante Mitte (y=0), reicht bis y=-1. Wird im Spiel auf "
              "Grundfläche und Tiefe skaliert, damit Gebäude auf gekrümmtem Gelände nirgends schweben.")
    g = m.group("Sockel", (0, 0, 0))
    g.box((0, -0.5, 0), (1.0, 1.0, 1.0), "stone_dark", bevel=0.04)
    g.box((0, -0.04, 0), (1.02, 0.08, 1.02), "graphite", bevel=0.02)
    for s in (-1, 1):
        g.box((s * 0.505, -0.22, 0), (0.01, 0.05, 0.8), "frame")
        g.box((0, -0.22, s * 0.505), (0.8, 0.05, 0.01), "frame")
    m.build()
    return m
