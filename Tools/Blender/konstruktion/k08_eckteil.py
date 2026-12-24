"""k08 Kit_Corner: end post of railings on a grid node; it stays 6 mm inside k10, so both may share a node. Origin = foot, centre of the grid node."""
from k_formen import pen, post

CONSTRUCTION = True
NAME = "Kit_Corner"
DESCRIPTION = "Eckteil 0,3 x 0,3 x 1,1 m auf einem Rasterknoten, traegt zwei Gelaender ueber Eck."
SIZE = 1.1
FOOT = -0.0015                     # 2.5 mm above the foot of k10 in the same node
LO, HI = (-0.15, FOOT, -0.15), (0.15, 1.094, 0.15)
EXACT = {"x": (-0.15, 0.15), "y": (FOOT, 1.094), "z": (-0.15, 0.15)}
COLLIDERS = ("Pfosten",)
BUDGET = (600, 210, 48)
VIEWS = (
    ("ganz", (1.3, 1.5, 1.9), (0, 0.52, 0), 40, None),
)


def build(r):
    part = r.part("Pfosten")
    post(pen(part), 0.15, 1.094, "steel_deep", 0.14, 0.12, 4, FOOT)
    r.collider("Pfosten", (0, 1.1 / 2, 0), (0.3, 1.1, 0.3))
