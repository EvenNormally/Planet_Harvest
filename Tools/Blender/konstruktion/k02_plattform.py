"""k02 Plattform (Kit_Platform): 8 x 8 m, drawn from four modules of the floor plate, so joints and pattern run on next to single
plates. EVEN_CELL gives the four modules the shade of a single plate."""
from k_formen import deck, pen

CONSTRUCTION = True
NAME = "Kit_Platform"
DESCRIPTION = "Plattform 8 x 8 m, 0,3 m stark, Oberseite bei y = 0: vier Module der Bodenplatte mit gleichem Fugenbild."
SIZE = 8.0
LO, HI = (-4.0, -0.3, -4.0), (4.0, 0.0, 4.0)
EXACT = {"x": (-4.0, 4.0), "y": (-0.3, 0.0), "z": (-4.0, 4.0)}
COLLIDERS = ("Platte",)
BUDGET = (4000, 1400, 320)
EVEN_CELL = 4.0
LIFT = 0.9
VIEWS = (
    ("oben", (6.6, 6.6, 9.0), (0, 0.5, 0), 38, (-0.9, 0.9, -0.6, 200)),
    ("unten", (6.4, 0.12, 8.0), (0, 0.75, 0), 44, None),
)


def build(r):
    p = r.part("Platte")
    for x in (-2, 2):
        for z in (-2, 2):
            deck(pen(p), x, z)
    r.collider("Platte", (0, -0.15, 0), (8, 0.3, 8))
