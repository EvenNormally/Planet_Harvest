"""g02 Vermessungsstation (Building_Survey): 4 x 4 m survey station, an open steel frame around a probe shaft with a telescopic mast.

Unity space, metres, +z = front (console), 5.7 m high with the mast run out. What it does in play: it searches the ground around it for
the ores of the current program all the time it runs; at the console the player asks for the nearest find.

CONCEPT  The station shows the way of a sounding. In the middle of the open ground floor a probe hangs in its shaft: a wide emitter
bell on a telescopic stem that rides down through the plinth to the soil and up again, drawn by an endless rope over a winch. On the
console stands what it finds: a block model of the ground, whose layers rise one after the other, with a scan frame that travels
through it in step with the probe. Above the deck a scan boom carries two sounding pods around the mast; on top a dish tracks.
Silhouette: heavy square frame, pyramid of raked legs, long boom, big dish.
Materials: dark cast frame, worn light steel, orange on everything that carries or moves, cyan where it radiates.

MOVEMENTS (signal: parts)
    power    Stuetzfuss0..3 press onto the ground, Mastrohr0/1 run out (off = transport pose), Mastkranz slews, fans, Hologramm(ring)
    work     Sondenkopf, Impulsring0..2, Probenkarussell with Pruefkopf, Papierwalze, Peilantenne, Abtastbalken
    reach    one sweep: Sonde0/1, Sondenwinde, Umlenkrolle, Scanrahmen, Schreibstift, Schuessel, Satschuessel, Kamera
    progress Schicht0..4 (share of the running search; at 0 the block model is folded up and still readable)
    door     Klappe of the instrument racks
    always   Radar, Laserkopf, Windmesser, Windfahne, Peitschenantenne0/1

Files: g02_gestell (plinth, frame, probe, power unit, cabinet, colliders), g02_mast (deck, mast), g02_pult (console), g02_formen (shapes).
"""
import g02_gestell as S
import g02_mast as M
import g02_pult as C

NAME = "Building_Survey"
DESCRIPTION = ("Vermessungsstation 4 x 4 m: offener Stahlrahmen um einen Sondenschacht mit Emitterglocke und Endloswinde, Bohrkernlager, "
               "Messschrank mit Schreiber, Teleskopmast mit Abtastbalken und Parabolschuessel, Pult mit Blockmodell des Untergrunds.")
SIZE = 5.7
FOOTPRINT = (4.0, 4.0)
HEIGHT = 5.7
LEVELS = 3
PARTS = ()
NO_PORT = True
AO_REACH = 0.34
BUDGET = (44000, 15400, 3520)

PL = S.PL
CLEAR = (
    ("walkway right", (1.44, PL + 0.06, -1.5), (1.8, 2.0, 0.72), ("Klappe",)),
    ("walkway left", (-1.8, PL + 0.06, -1.5), (-1.44, 2.0, 0.72), ()),
    ("walkway back", (-1.55, PL + 0.06, -1.8), (1.55, 2.0, -1.69), ()),
    ("beside the console", (-1.8, PL + 0.06, 0.86), (-0.78, 2.0, 1.55), ()),
    ("beside the console ", (0.78, PL + 0.06, 0.86), (1.8, 2.0, 1.55), ()),
    ("player at the console", (-0.6, 0.2, 1.82), (0.6, 2.1, 2.7), ()),
)
# The hatch swings into the walkway (no collider, like a door); the block model is light, not a body.
UNCOVERED_OK = ("Klappe", "Hologramm", "Hologrammring", "Scanrahmen") + tuple(f"Schicht{i}" for i in range(5))

SWEEP = tuple(dict(signals={"always": 1, "power": 1, "working": 1, "progress": p, "swing": s, "door": d}, seconds=t)
              for p, s, d, t in ((0.0, -1.0, 0.0, 0.7), (0.3, -0.5, 0.5, 1.9), (0.6, 0.5, 1.0, 3.3), (1.0, 1.0, 1.0, 4.6), (1.0, -1.0, 0.0, 6.1), (0.5, 1.0, 0.0, 8.2),
                                 (0.0, 1.0, 1.0, 9.9), (1.0, 0.0, 0.0, 12.4)))
AUDIT_GROUPS = (
    {"name": "Betrieb", "poses": SWEEP},
    {"name": "Anlauf", "poses": tuple(dict(signals={"always": 1, "power": p, "working": p, "swing": s}, seconds=2.0) for p in (0.35, 0.7) for s in (-1, 1))},
)
AUDIT_ALLOW = ()

VIEWS = (
    ("vorne", (5.6, 3.3, 7.4), (0.0, 2.55, 0.0), 40, (1.3, 0, 2.7, 200)),
    ("vorne_links", (-6.6, 2.6, 6.0), (0.0, 2.5, 0.0), 40, None),
    ("hinten", (-6.0, 4.0, -6.6), (0.0, 2.5, -0.3), 40, (-1.4, 0, -2.6, 20)),
    ("rechts", (8.6, 2.4, -1.6), (0.0, 2.5, -0.3), 38, None),
    ("deck", (3.0, 5.6, 4.2), (0.0, 2.7, -0.4), 42, None),
    ("schacht", (-3.3, 1.7, 1.7), (-0.35, 1.05, -0.4), 44, None),
    ("pult", (1.0, 1.95, 3.5), (0.0, 1.2, 1.2), 40, None),
    ("kopf", (2.1, 5.3, 1.9), (0.0, 4.5, -0.4), 44, None),
    ("spieler", (0.35, 1.7, 2.75), (0.0, 1.35, 0.6), 62, None),
    ("fern", (8.5, 6.5, 12.5), (0.0, 2.4, 0.0), 32, None),
)
WORK = {"always": 1, "power": 1, "working": 1, "progress": 1.0, "swing": -0.9, "door": 1}
WORK_SECONDS = 3.2
WORK_VIEWS = (
    ("vorne", (5.6, 3.3, 7.4), (0.0, 2.75, 0.0), 41, (1.3, 0, 2.7, 200)),
    ("schacht", (-3.3, 1.7, 1.7), (-0.35, 1.05, -0.4), 44, None),
    ("pult", (1.0, 1.95, 3.5), (0.0, 1.3, 1.2), 40, None),
    ("schrank", (3.4, 1.7, 1.0), (1.0, 1.2, -0.4), 46, None),
)


def build(r):
    S.colliders(r)
    S.plinth(r)
    body = S.frame(r)
    S.probe(r, body)
    S.cores(r, body)
    S.power_unit(r, body)
    S.cabinet(r, body)
    M.mast(r, M.deck(r))
    C.console(r)
