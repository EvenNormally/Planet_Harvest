"""OrbitalStation: big human space station, white hull, walkable rooms. Puts the parts together, colliders and pictures."""
import station_layout as L
import station_motion as M
import sta_ankunft
import sta_ausbau
import sta_huelle
import sta_kuppel
import sta_quartier
import sta_traeger
import sta_tuer
import sta_werkzeug

NAME = "OrbitalStation"
DESCRIPTION = "Menschliche Raumstation: 96-m-Gittertraeger mit acht Solarfluegeln, fuenf begehbare Raeume auf einer Ebene, verglaste Kuppel aus sieben grossen Scheiben zum Planeten."
SIZE = 14.0             # scale of the audit thresholds and of the detail limits: the size of a room, not the 96 m of the truss
AO_REACH = 0.8
BUDGET = (600000, 140000, 20000)
COLLIDERS = 160

ARMS_AT_WORK = M.both(*M.READY)                          # "ready": both tips stand beside the piece; degrees about the axes of the manifest
PAD_RINGS = tuple(f"ST_PadRing_{i:02d}" for i in range(1, 4))


def lift(*heights):
    """Slides of the three rings of the teleporter."""
    return {n: (0, h, 0) for n, h in zip(PAD_RINGS, heights)}


def gears(table):
    """Turntable and the pinion that drives it."""
    return {"ST_Turntable_Top": table, "ST_Turntable_Pinion": -table * L.GEAR_TEETH / L.PINION_TEETH}


def jaws(way):
    """Slides of the clamping jaws, in the frame of the table."""
    return {f"ST_Jaw_{i + 1:02d}": tuple(round(c * way, 6) for c in L.turn(L.UPGRADES, *d)) for i, d in enumerate(((-1, 0, 0), (0, 0, 1), (1, 0, 0), (0, 0, -1)))}


def lid(name, open_):
    """The cupola at open_ (0 shut .. 1 open)."""
    def pose(b):
        b.pose({n: (b.motion[n]["axis"], a) for n, a in M.shutters(open_, {n: m["amount"] for n, m in b.motion.items()}).items()})
        b.slide({})
    pose.__name__ = name
    return pose


def grip(angle):
    return {f"ST_ArmA_Finger_{i + 1}": angle for i in range(L.FINGERS)}


# places the arms go to at the piece: (distance of the tip from the axis of the table, height, pitch)
OVER_TABLE = ((0.30, 0.95, 50), (0.35, 1.40, 50), (0.60, 0.72, 50), (0.62, 1.70, 50), (0.95, 0.45, 50), (0.95, 1.00, 50), (1.04, 0.62, 40), (1.06, 1.88, 50), (1.05, 0.44, 40))
AUDIT_ALLOW = ()
AUDIT_MOVES = tuple((f"ST_Arm{a}_{j}", "turn", (0, 1, 0) if j in ("Base", "Head") else (1, 0, 0), *sorted((0.0, d * (1 if a == "A" or j in ("Base", "Head") else -1))))
                    for a in "AB" for j, d in (("Base", -100.0), ("Wrist", -12.0), ("Head", -180.0)))        # the other half of joints that go both ways
AUDIT_GROUPS = (
    {"name": "Fluegel", "poses": tuple(dict(name=f"alle {a}", turns={f"ST_SolarWing_{i:02d}": a for i in range(1, 9)}) for a in (-60, 45, 90, 180))},
    {"name": "Arme", "poses": (
        dict(name="bereit", turns=ARMS_AT_WORK),
        *(dict(name=f"Anfahrt {q}", turns=M.both(*M.READY, a=q, b=q)) for q in (0.15, 0.25, 0.4, 0.5, 0.6, 0.75, 0.9)),
        *(dict(name=f"Anfahrt mit Werkzeug {t}, {q}", turns=M.both(*M.READY, tool=t, a=q, b=q)) for t in (2, 3) for q in (0.25, 0.5, 0.75)),
        *(dict(name=f"Anfahrt versetzt {a} {b}", turns=M.both(*M.READY, a=a, b=b)) for a, b in ((0.6, 0.35), (0.85, 0.6))),
        *(dict(name=f"Anfahrt {place} {q}", turns=M.both(*place, a=q, b=q)) for place in (OVER_TABLE[0], OVER_TABLE[4], OVER_TABLE[7]) for q in (0.5, 0.75)),
        *(dict(name=f"am Teil {place}", turns={**M.both(*place), **grip(26.0 * (i % 3) / 2)}) for i, place in enumerate(OVER_TABLE)))},
    {"name": "Backe unter dem Werkzeug", "poses": tuple(dict(name=f"{a} Grad, Backen {k}", turns={**M.both(1.05, 0.44, 40), **gears(a)}, slides=jaws(L.JAW_IN * k)) for a in (30, 36, 42) for k in (0.0, 0.3))},
    {"name": "Revolver", "poses": (
        *(dict(name=f"bereit, Kopf {a}", turns={**ARMS_AT_WORK, "ST_ArmA_Head": a}) for a in (-150, -120, -60, 60, 120, 180)),
        *(dict(name=f"am Teil, Werkzeug {t} {place}", turns=M.both(*place, tool=t)) for t in (2, 3) for place in (OVER_TABLE[1], OVER_TABLE[5], OVER_TABLE[7])))},
    {"name": "Greifer", "poses": tuple(dict(name=f"Finger {a}", turns=grip(a)) for a in (6, 13, 26))},
    {"name": "Drehteller", "poses": (
        *(dict(name=f"{a} Grad", turns=gears(a)) for a in (0.75, 1.5, 2.25, 40.0, 131.0)),
        *(dict(name=f"Backen {k}, {a} Grad, Arme bereit", slides=jaws(L.JAW_IN * k), turns={**ARMS_AT_WORK, **gears(a)}) for k, a in ((0.1, 0.0), (0.5, 45.5), (1.0, 200.0))))},
    {"name": "Riegel", "poses": tuple(dict(name=f"{a} Grad", turns={f"ST_Clamp_{i:02d}": a for i in range(1, 15)}) for a in (-3, 93))},   # latch and swing (ToolMountRules)
    {"name": "Klappen", "poses": tuple(lid(f"Kuppel {k} offen", k) for k in (0.0, 0.08, 0.2, 0.35, 0.5, 0.65, 0.8, 0.9))},
    {"name": "Kuppelschalter", "poses": tuple(dict(name=f"{a} Grad", turns={"ST_Switch_Lever": a}) for a in (20, 40, 60, 80))},
    {"name": "Teleporter", "poses": (
        *(dict(name=f"Anteil {k}", slides=lift(1.9 * k, 1.3 * k, 0.7 * k)) for k in (0, 0.02, 0.05, 0.5, 1)),
        *(dict(name=f"Anteil {k} gedreht", slides=lift(1.9 * k, 1.3 * k, 0.7 * k), turns=dict(zip(PAD_RINGS, (25, -52, 77)), ST_PadIris=60)) for k in (0, 0.02, 0.05, 0.5, 1)),
        *(dict(name=f"alle auf {h}", slides=lift(h, h, h), turns=dict(zip(PAD_RINGS, (11, -40, 68)), ST_PadIris=-60)) for h in (0.95, 1.9)),
        dict(name="gestaffelt ab", slides=lift(0.0, 0.95, 1.9), turns=dict(zip(PAD_RINGS, (90, 45, -19)), ST_PadIris=30)),
        dict(name="Blende", turns={"ST_PadIris": 37}))},
    {"name": "Tueren", "poses": tuple(sta_tuer.pose(*k) for k in ((0.1, 0), (0.5, 0), (0.96, 0), (1.0, 0), (1.0, 0.5), (1.0, 1.0)))},
    {"name": "Schuessel", "poses": (dict(name="nickt vor", turns={"ST_Dish": ((1, 0, 0), 8.0)}), dict(name="nickt zurueck", turns={"ST_Dish": ((1, 0, 0), -5.0)}))},
    {"name": "Luefter", "poses": tuple(dict(name=f"alle {a}", turns={f"ST_Fan_{i:02d}": a for i in range(1, 5)}) for a in (25, 70))},
)

W, B, T = L.TOOLS, L.CUPOLA, L.UPGRADES
VIEWS = (
    ("aussen_vorn", (50, 26, -84), (4, 6, 4), 46),
    ("aussen_hinten", (-52, 42, 86), (-2, 5, 6), 46),
    ("aussen_module", (20, 13, -23), (0.5, 1.5, 2.5), 42),
    ("aussen_unten", (-18, -11, -20), (-2, 1.5, 3), 46),
    ("innen_ankunft", (2.0, 1.75, -2.0), (-1.6, 1.15, 1.9), 72),
    ("innen_tuer_zu", (0.25, 1.62, -0.6), (0.05, 1.35, 2.75), 62, (), sta_tuer.pose(1.0, 1.0)),
    ("innen_tuer_halb", (-0.9, 1.62, -0.3), (0.15, 1.3, 2.75), 62, (), sta_tuer.pose(0.55)),
    ("innen_tuer_schloss", (0.45, 1.5, 1.35), (0.02, 1.2, 2.75), 52, (), sta_tuer.pose(1.0, 1.0)),
    ("innen_tuer_raum", (-4.9, 1.7, 1.1), (-3.0, 1.35, -0.1), 74, (), sta_tuer.pose(0.9)),
    ("innen_teleporter", (1.55, 1.95, 1.75), (-0.35, 0.55, -1.1), 78),
    ("innen_teleporter_boden", (0.0, 2.35, 1.15), (0.0, 0.0, -0.45), 74),
    ("innen_projektor", (-0.9, 1.35, 1.3), (0.25, 2.9, -0.35), 74),
    ("innen_werkzeug", (-0.75, 1.75, 4.9), (0.5, 1.25, 12), 66, ((0.35, 0, 11.6, 200),)),
    ("innen_werkzeug_halter", (-0.1, 1.6, 9.0), (-2.2, 1.35, 9.6), 60),
    ("innen_ausbau", (-4.6, 2.3, -2.7), (-10.6, 1.15, 0.5), 68, ((-6.9, 0, 1.6, 0),)),
    ("innen_ausbau_buehne", (-6.5, 1.75, 0.35), (-9.7, 0.35, 0.0), 64),
    ("innen_ausbau_arbeit", (-6.1, 1.75, 0.2), (-9.6, 1.15, 0.0), 62, (), dict(turns={**M.both(0.60, 1.05, 50), **gears(20)}, slides=jaws(0.3))),
    ("innen_ausbau_arbeit_seite", (-7.6, 1.5, -2.6), (-9.6, 1.2, 0.3), 66, (), dict(turns=ARMS_AT_WORK)),
    ("innen_ausbau_revolver", (-8.7, 1.45, -0.9), (-9.3, 1.5, 0.75), 46, (), dict(turns={**ARMS_AT_WORK, **grip(18)})),
    ("innen_ausbau_ritzel", (-7.35, 0.85, 0.35), (-8.25, 0.12, 1.15), 48),
    ("innen_ausbau_decke", (-6.6, 1.3, -1.4), (-10.0, 2.95, 1.6), 72),
    ("innen_ausbau_pult", (-8.4, 1.65, 1.2), (-7.4, 1.25, 3.6), 70),
    ("innen_ausbau_strahl", (-12.6, 1.8, 2.9), (-14.6, 1.1, -2.6), 64),
    ("innen_kuppel", (-1.3, 1.8, -4.6), (0.25, 1.45, -10.2), 66),
    ("innen_kuppel_schalter", (0.35, 1.66, -8.75), (0.68, 1.03, -9.75), 42),
    ("innen_kuppel_zu", (-0.7, 1.7, -7.2), (0.1, 1.6, -10.4), 70, (), lid("zu", 0.0)),
    ("aussen_kuppel_offen", (4.6, 3.6, -16.5), (0, 1.8, -10.6), 34),
    ("aussen_kuppel_halb", (4.6, 3.6, -16.5), (0, 1.8, -10.6), 34, (), lid("halb", 0.45)),
    ("aussen_kuppel_zu", (4.6, 3.6, -16.5), (0, 1.8, -10.6), 34, (), lid("zu", 0.0)),
    ("innen_quartier", (4.6, 1.8, 0.8), (11, 1.1, -0.35), 68, ((10.1, 0, 0.95, 160),)),
    ("innen_quartier_zurueck", (13.7, 1.8, 0.2), (6.5, 1.2, 0.3), 68),
    ("innen_arcade", (5.35, 1.62, -0.55), (7.0, 0.98, 1.70), 56),
    ("innen_kleiderspind", (11.75, 1.62, 0.55), (13.35, 1.15, -2.1), 70),
    ("fenster_blick", (0.0, 1.62, -9.55), (0.0, 1.45, -20), 62),
)


def colliders(r):
    """Boxes along the axes: floors, walls with door openings, ceilings, furniture. Windows and hatches are shut."""
    def box(name, room, u, v, w):
        a, b = L.place(room, u[0], v[0], w[0]), L.place(room, u[1], v[1], w[1])
        lo, hi = [min(p, q) for p, q in zip(a, b)], [max(p, q) for p, q in zip(a, b)]
        r.collider(name, tuple((p + q) / 2 for p, q in zip(lo, hi)), tuple(q - p for p, q in zip(lo, hi)))
    e, h, d, t = L.NODE_HALF, L.NODE_HIGH, L.DOOR_W / 2, 0.30
    m = L.TOOLS
    box("Arrival_Floor", m, (-e, e), (-t, 0), (-e, e))
    box("Arrival_Ceiling", m, (-e, e), (h, h + t), (-e, e))
    for room in L.ROOMS:
        n, a, b, hw, top = room.name, room.a, room.b, room.half, room.high
        # wall of the node with its racks, passage, wall of the room
        for k, s in (("L", -1), ("R", 1)):
            box(f"Arrival_{n}_{k}", room, sorted((s * d, s * e)), (0, h), (e - 0.24, a))
            box(f"{n}_Door_{k}", room, sorted((s * d, s * hw)), (0, top), (a - 0.1, a + 0.04))
        box(f"{n}_Lintel", room, (-d, d), (L.DOOR_H, top), (e - 0.05, a + 0.05))
        box(f"{n}_Passage_Floor", room, (-d, d), (-t, 0), (e, a))
        box(f"{n}_Floor", room, (-hw, hw), (-t, 0), (a, b))
        box(f"{n}_Ceiling", room, (-hw, hw), (top, top + t), (a, b))
        box(f"{n}_End", room, (-hw, hw), (0, top), (b - (0.10 if room is not B else 0.0), b + t))
        for k, s in (("L", -1), ("R", 1)):
            deep = {"Tools": 0.72, "Upgrades": 0.30, "Cupola": 0.30, "Quarters": 0.30}[n]
            if room is L.QUARTERS and s < 0:                    # free places of the arcade machines
                a0, a1 = L.ARCADES[0] - 0.80, L.ARCADES[1] + 0.80
                box(f"{n}_Wall_{k}1", room, (s * hw, s * (hw - deep)), (0, top), (a, a0 - 0.02))
                box(f"{n}_Wall_{k}2", room, (s * (hw + t), s * (hw - 0.01)), (0, top), (a0 - 0.02, a1 + 0.02))
                box(f"{n}_Wall_{k}3", room, (s * hw, s * (hw - deep)), (0, top), (a1 + 0.02, b))
            elif room is L.TOOLS:
                a0 = L.TOOL_FIRST - L.TOOL_PITCH / 2
                a1 = a0 + 7 * L.TOOL_PITCH
                box(f"{n}_Wall_{k}1", room, (s * hw, s * (hw - 0.30)), (0, top), (a, a0))
                box(f"{n}_Wall_{k}2", room, (s * hw, s * (hw - deep)), (0, top), (a0, a1))
                box(f"{n}_Wall_{k}3", room, (s * hw, s * (hw - 0.30)), (0, top), (a1, b))
            else:
                box(f"{n}_Wall_{k}", room, (s * (hw + t), s * (hw - deep)), (0, top), (a, b))
    for k, (sx, sz) in enumerate(((-1, -1), (1, -1), (-1, 1), (1, 1))):
        box(f"Pylon_{k + 1:02d}", m, sorted((sx * (L.PYLON - 0.14), sx * (L.PYLON + 0.14))), (0, h), sorted((sz * (L.PYLON - 0.14), sz * (L.PYLON + 0.14))))
    box("Pad_Console", L.CUPOLA, (-2.01, -1.13), (0, 1.1), (e - 0.47, e))      # see KINDS in sta_ankunft.py
    u = L.UPGRADES
    for i, (name, (s, w)) in enumerate(L.DESKS.items()):
        box("Desk_" + name[8:], u, sorted((s * u.half, s * (u.half - 0.78))), (0, 1.12), (w - 0.78, w + 0.78))
    R = L.TABLE_RADIUS + 0.10
    box("Turntable_A", u, (-R, R), (0, L.TABLE_Y), (L.TABLE_W - 1.0, L.TABLE_W + 1.0))
    box("Turntable_B", u, (-1.0, 1.0), (0, L.TABLE_Y), (L.TABLE_W - R, L.TABLE_W + R))
    box("Level_Bank", u, (-0.86, 0.86), (0, 0.12), (L.TABLE_W - 1.80, L.TABLE_W - R))
    box("PackRack", u, (u.half - 0.52, u.half), (0, 2.4), (L.PACK_RACK_W - 0.97, L.PACK_RACK_W + 0.97))
    box("Beam_Emitter", u, (-L.BEAM_U - 0.40, -L.BEAM_U + 0.50), (0, 1.6), (L.BEAM_W - 0.38, L.BEAM_W + 0.38))
    box("Beam_Target", u, (L.BEAM_U - 0.32, L.BEAM_U + 0.36), (0, 1.92), (L.BEAM_W - 0.52, L.BEAM_W + 0.52))
    c = L.CUPOLA
    box("Rail", c, (-c.half, c.half), (0, 1.02), (L.RAIL_W - 0.05, L.RAIL_W + 0.05))
    box("Switch", c, (-L.SWITCH_X - 0.14, -L.SWITCH_X + 0.14), (0.84, 1.20), (L.RAIL_W - 0.27, L.RAIL_W))      # u of the cupola = -x
    box("Holo", c, (-0.42, 0.42), (0, 0.95), (L.HOLO_W - 0.42, L.HOLO_W + 0.42))
    for k, s in (("L", -1), ("R", 1)):
        box(f"Bench_{k}", c, sorted((s * c.half, s * (c.half - 0.48))), (0, 0.52), (6.95, 9.65))
    q = L.QUARTERS
    box("Table", q, (-0.47, 0.47), (0, 0.78), (L.TABLE2_W - 1.10, L.TABLE2_W + 1.10))
    box("Galley", q, (q.half - 0.48, q.half), (0, 0.95), (8.95, 10.85))
    for i, w in enumerate(L.ARCADES):                           # same box as the one the game puts there
        box(f"Arcade_{i + 1:02d}", q, (L.ARCADE_U - 0.35, L.ARCADE_U + 0.35), (0, 1.6), (w - 0.55, w + 0.55))
    box("Cabins", q, (-q.half, -(q.half - 0.63)), (0, 2.36), (9.91, 13.29))


def build(r):
    hull = r.part("ST_Hull")
    sta_huelle.hull(r, hull)
    sta_huelle.shutters(r, hull)
    sta_traeger.build(r)
    sta_ankunft.build(r)
    sta_werkzeug.build(r)
    sta_ausbau.build(r)
    sta_kuppel.build(r)
    sta_quartier.build(r)
    sta_ausbau.door_lamps(r)
    colliders(r)
