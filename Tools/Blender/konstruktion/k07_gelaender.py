"""k07 Gelaender (Kit_Railing): 4 m along x, 1.1 m high. Hand rail, knee rail and toe board run on the module line (they meet those of a
turned neighbour), the posts stand on the outside (+z) at a pitch of 1 m that runs on over the joints."""
import math

from k_formen import HALF, Y, Z, along_x, front, pen, tube_of, upright

CONSTRUCTION = True
NAME = "Kit_Railing"
DESCRIPTION = "Gelaender 4 x 1,1 m an einer Kante, Aussenseite +z: vier Pfosten mit Strebe, Handlauf mit Stossmuffen, Knieleiste, Fussleiste."
SIZE = 4.0
LO, HI = (-2.0, -0.012, -0.15), (2.0, 1.1, 0.15)
EXACT = {"x": (-2.0, 2.0)}
COLLIDERS = ("Gelaender",)
BUDGET = (600, 210, 48)
VIEWS = (
    ("aussen", (2.6, 1.7, 3.6), (0, 0.55, 0), 36, None),
    ("innen", (2.6, 1.7, -3.6), (0, 0.55, 0), 36, (-1.0, 0, -0.9, 0)),
)
RAIL, KNEE = 1.045, 0.56


def ring(y, r, n):
    """Round section with a point on top: two rails over a corner cross there like a mitre."""
    return [(r * math.sin(2 * math.pi * k / n), y + r * math.cos(2 * math.pi * k / n)) for k in range(n)]


def build(r):
    part = r.part("Gelaender")
    p, lod = pen(part), r.lod
    end = 1.95 if lod == 0 else HALF
    # level 2: three sided and tilted, so no face is level (corner)
    along_x(p, ring(RAIL, 0.036, (8, 6)[lod]) if lod < 2 else [(0, 1.081), (0.032, 1.033), (-0.022, 1.012)], -end, end, "safety", lv=2)
    if lod == 0:
        for s in (-1, 1):                                   # half a coupling at every end
            along_x(p, ring(RAIL, 0.045, 8), *sorted((s * 1.88, s * HALF)), "frame")
    if lod < 2:
        along_x(p, ring(KNEE, 0.022, (6, 4)[lod]), -HALF, HALF, "steel_mid", lv=1)
        along_x(p, [(-0.012, 0.02), (0, 0.014), (0.012, 0.02), (0.012, 0.135), (0, 0.141), (-0.012, 0.135)], -HALF, HALF, "steel_deep", lv=1)
    else:
        along_x(p, [(-0.014, 0.03), (0.012, 0.014), (0, 0.141)], -HALF, HALF, "steel_deep", lv=2)
    for x in (-1.5, -0.5, 0.5, 1.5):
        if lod == 2:
            upright(p, [(x + 0.035, 0.026), (x - 0.035, 0.026), (x, -0.01)], -0.01, 1.033, "frame", caps=(True, False), lv=2)
            continue
        post = [(0.006, -0.01), (0.07, -0.01), (0.07, 0.95), (0.035, 1.03), (0.006, 1.03)]
        tube_of(p, [(x - 0.028, y, z) for z, y in post], [(x + 0.028, y, z) for z, y in post], "frame", (True, True), lv=1)
        if lod == 0:
            p.span((x - 0.075, x + 0.075), (-0.012, 0.011), (-0.055, 0.146), "steel_mid")
            brace = [(0.06, 0.0), (0.137, 0.0), (0.06, 0.27)]
            tube_of(p, [(x - 0.007, y, z) for z, y in brace], [(x + 0.007, y, z) for z, y in brace], "frame", (True, True))
            for d in (-0.05, 0.05):
                for z in (0.11, -0.035):
                    p.screw((x + d, 0.011, z), Y, 0.014)
            front(part).screw((x, KNEE, 0.07), Z, 0.016)
    r.collider("Gelaender", (0, 0.55, 0), (4, 1.1, 0.2))
