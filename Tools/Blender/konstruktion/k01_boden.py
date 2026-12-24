"""k01 Bodenplatte (Kit_Floor): 4 x 4 m, top at y = 0, body down to -0.3. Edge beam as a channel with full flanges on the module line,
trapezoid sheet on three joists, four tread panels with lozenges, orange gussets in the corners."""
from k_formen import deck, pen

CONSTRUCTION = True
NAME = "Kit_Floor"
DESCRIPTION = "Bodenplatte 4 x 4 m, 0,3 m stark, Oberseite bei y = 0: Randtraeger, Trapezblech auf drei Traegern, vier Riffelblechfelder."
SIZE = 4.0
LO, HI = (-2.0, -0.3, -2.0), (2.0, 0.0, 2.0)
EXACT = {"x": (-2.0, 2.0), "y": (-0.3, 0.0), "z": (-2.0, 2.0)}
COLLIDERS = ("Platte",)
BUDGET = (1500, 525, 120)
LIFT = 0.9
VIEWS = (
    ("oben", (3.6, 4.6, 5.2), (0, 0.55, 0), 38, (-0.9, 0.9, -0.6, 200)),
    ("unten", (3.4, -0.9 + 1.0, 4.4), (0, 0.75, 0), 44, None),
)


def build(r):
    p = r.part("Platte")
    deck(pen(p), 0, 0)
    r.collider("Platte", (0, -0.15, 0), (4, 0.3, 4))
