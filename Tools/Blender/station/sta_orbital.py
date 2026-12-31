"""OrbitalStation: big human space station, white hull, walkable rooms. Puts the parts together, colliders and pictures."""
import station_layout as L
import sta_ankunft
import sta_ausbau
import sta_huelle
import sta_kuppel
import sta_quartier
import sta_traeger
import sta_werkzeug

NAME = "OrbitalStation"
DESCRIPTION = "Menschliche Raumstation: 96-m-Gittertraeger mit acht Solarfluegeln, fuenf begehbare Raeume auf einer Ebene, verglaste Kuppel aus sieben grossen Scheiben zum Planeten."
SIZE = 14.0             # scale of the audit thresholds and of the detail limits: the size of a room, not the 96 m of the truss
AO_REACH = 0.8
BUDGET = (600000, 140000, 20000)
COLLIDERS = 160

ARMS_AT_WORK = {"ST_ArmA_Base": -36.0, "ST_ArmA_Shoulder": 68.0, "ST_ArmA_Elbow": -73.0, "ST_ArmA_Wrist": 5.0,
                "ST_ArmB_Base": -36.0, "ST_ArmB_Shoulder": -68.0, "ST_ArmB_Elbow": 73.0, "ST_ArmB_Wrist": -5.0}     # degrees about the axes of the manifest
PAD_RINGS = tuple(f"ST_PadRing_{i:02d}" for i in range(1, 4))


def lift(*heights):
    """Slides of the three rings of the teleporter."""
    return {n: (0, h, 0) for n, h in zip(PAD_RINGS, heights)}


AUDIT_ALLOW = ()
AUDIT_GROUPS = (
    {"name": "Fluegel", "poses": tuple(dict(name=f"alle {a}", turns={f"ST_SolarWing_{i:02d}": a for i in range(1, 9)}) for a in (-60, 45, 90, 180))},
    {"name": "Arme", "poses": (
        dict(name="Arbeit", turns=ARMS_AT_WORK),
        dict(name="halb", turns={n: a / 2 for n, a in ARMS_AT_WORK.items()}))},
    {"name": "Teleporter", "poses": (
        *(dict(name=f"Anteil {k}", slides=lift(1.9 * k, 1.3 * k, 0.7 * k)) for k in (0, 0.02, 0.05, 0.5, 1)),
        *(dict(name=f"Anteil {k} gedreht", slides=lift(1.9 * k, 1.3 * k, 0.7 * k), turns=dict(zip(PAD_RINGS, (25, -52, 77)), ST_PadIris=60)) for k in (0, 0.02, 0.05, 0.5, 1)),
        *(dict(name=f"alle auf {h}", slides=lift(h, h, h), turns=dict(zip(PAD_RINGS, (11, -40, 68)), ST_PadIris=-60)) for h in (0.95, 1.9)),
        dict(name="gestaffelt ab", slides=lift(0.0, 0.95, 1.9), turns=dict(zip(PAD_RINGS, (90, 45, -19)), ST_PadIris=30)),
        dict(name="Blende", turns={"ST_PadIris": 37}))},
    {"name": "Tueren", "poses": tuple(dict(name=f"zu {k}", slides={f"ST_Door_{o.name}_{n}": tuple(c * L.DOOR_SLIDE * k for c in L.turn(o, -s, 0, 0))
                                                                  for o in L.ROOMS for n, s in (("L", -1), ("R", 1))}) for k in (0.1, 0.5, 1.0))},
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
    ("innen_teleporter", (1.55, 1.95, 1.75), (-0.35, 0.55, -1.1), 78),
    ("innen_teleporter_boden", (0.0, 2.35, 1.15), (0.0, 0.0, -0.45), 74),
    ("innen_projektor", (-0.9, 1.35, 1.3), (0.25, 2.9, -0.35), 74),
    ("innen_werkzeug", (-0.75, 1.75, 4.9), (0.5, 1.25, 12), 66, ((0.35, 0, 11.6, 200),)),
    ("innen_werkzeug_halter", (-0.1, 1.6, 9.0), (-2.2, 1.35, 9.6), 60),
    ("innen_ausbau", (-4.6, 2.3, -2.7), (-10.6, 1.15, 0.5), 68, ((-6.9, 0, 1.6, 0),)),
    ("innen_ausbau_buehne", (-6.5, 1.75, 0.35), (-9.7, 0.35, 0.0), 64),
    ("innen_ausbau_decke", (-6.6, 1.3, -1.4), (-10.0, 2.95, 1.6), 72),
    ("innen_ausbau_pult", (-8.4, 1.65, 1.2), (-7.4, 1.25, 3.6), 70),
    ("innen_ausbau_strahl", (-12.6, 1.8, 2.9), (-14.6, 1.1, -2.6), 64),
    ("innen_kuppel", (-1.3, 1.8, -4.6), (0.25, 1.45, -10.2), 66),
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
    sta_huelle.hull(r, r.part("ST_Hull"))
    sta_traeger.build(r)
    sta_ankunft.build(r)
    sta_werkzeug.build(r)
    sta_ausbau.build(r)
    sta_kuppel.build(r)
    sta_quartier.build(r)
    colliders(r)
