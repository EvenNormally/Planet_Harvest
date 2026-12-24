"""k09 Kit_Post_Wall: hides the corners and joints of walls and door frames. Origin = foot, centre of the grid node."""
from k_formen import HIGH, pen, post

CONSTRUCTION = True
NAME = "Kit_Post_Wall"
DESCRIPTION = "Pfosten 0,34 x 0,34 x 4 m auf einem Rasterknoten, verdeckt Ecken und Stoesse von Wand und Tuerrahmen."
SIZE = 4.0
LO, HI = (-0.17, HIGH / 2, -0.17), (0.17, 3.996, 0.17)
EXACT = {"x": (-0.17, 0.17), "y": (HIGH / 2, 3.996), "z": (-0.17, 0.17)}
COLLIDERS = ("Pfosten",)
BUDGET = (600, 210, 48)
VIEWS = (
    ("ganz", (3.6, 2.6, 5.0), (0, 1.95, 0), 46, (-0.8, 0, 0, 200)),
    ("kopf", (0.9, 4.6, 1.3), (0, 3.75, 0), 40, None),
)


def build(r):
    part = r.part("Pfosten")
    post(pen(part), 0.17, 3.996, "steel_deep", 0.30, 0.26, 5)
    r.collider("Pfosten", (0, 4 / 2, 0), (0.34, 4, 0.34))
