"""k10 Kit_Post_Rail: hides the corners and joints of railings. Origin = foot, centre of the grid node."""
from k_formen import HIGH, pen, post

CONSTRUCTION = True
NAME = "Kit_Post_Rail"
DESCRIPTION = "Pfosten 0,34 x 0,34 x 1,1 m auf einem Rasterknoten, verdeckt Ecken und Stoesse von Gelaendern."
SIZE = 1.1
LO, HI = (-0.17, HIGH / 2, -0.17), (0.17, 1.1, 0.17)
EXACT = {"x": (-0.17, 0.17), "y": (HIGH / 2, 1.1), "z": (-0.17, 0.17)}
COLLIDERS = ("Pfosten",)
BUDGET = (600, 210, 48)
VIEWS = (
    ("ganz", (1.3, 1.5, 1.9), (0, 0.52, 0), 40, None),
)


def build(r):
    part = r.part("Pfosten")
    post(pen(part), 0.17, 1.1, "steel_deep", 0.14, 0.12, 4)
    r.collider("Pfosten", (0, 1.1 / 2, 0), (0.34, 1.1, 0.34))
