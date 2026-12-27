"""g20 Bank (Building_Bench): two seats, 1.8 m wide. Wooden planks on two cast steel side frames, two mint cushions, back to -z.

Unity space, metres, +z = the way one looks when sitting, origin = middle of the base at the foot.
"""
import math

import g20_formen as M
from g20_formen import X, Y, Z

NAME = "Building_Bench"
DESCRIPTION = "Bank 1,8 x 0,6 m: Holzplanken auf zwei genieteten Stahlwangen, zwei Sitzkissen, Lehne an -z. Anker Sitz1, Sitz2 (+z = Blickrichtung)."
FURNITURE = True
SIZE = 1.8
FOOTPRINT = (2.0, 2.0)
HEIGHT = 0.9
LEVELS = 1
PARTS = ("Koerper",)
ANCHORS = ("Sitz1", "Sitz2")
BUDGET = (6000, 2100, 480)
AO_REACH = 0.22
SHADE = M.lift_buried
VIEWS = (
    ("vorne", (1.5, 1.35, 2.5), (0, 0.42, 0), 32, None),
    ("hinten", (-1.6, 1.2, -2.3), (0, 0.42, 0), 32, None),
    ("figur", (2.2, 1.5, 3.4), (0.2, 0.75, 0), 34, (1.25, 0, 0.1, 0)),
)
SEAT, LEAN = 0.45, 13
WANGE = 0.66                                # middle of the side frames
# outline of a side frame (z, y): leg, seat rail, back post, leg
OUTLINE = [(0.272, 0.0), (0.236, 0.30), (0.262, 0.335), (0.262, 0.364), (-0.122, 0.364), (-0.232, 0.835), (-0.268, 0.835), (-0.196, 0.36), (-0.288, 0.0),
           (-0.212, 0.0), (-0.142, 0.275), (-0.105, 0.31), (0.135, 0.31), (0.168, 0.275), (0.196, 0.0)]


def build(r):
    body = r.part("Koerper")
    p, lod = M.pen(body), r.lod
    for s in (-1, 1):
        f = M.side(body, s * WANGE, s)
        if lod < 2:
            f.plate(OUTLINE, -0.032, 0.032, "frame", 0.007, lv=1)
        else:
            f.plate([(0.272, 0.0), (0.262, 0.364), (-0.122, 0.364), (-0.232, 0.835), (-0.268, 0.835), (-0.196, 0.36), (-0.288, 0.0)], -0.03, 0.03, "frame", lv=2)
        for z in (0.234, -0.250):                                                        # shoes
            p.span((s * WANGE - 0.05, s * WANGE + 0.05), (0.0, 0.05), (z - 0.052, z + 0.052), "safety", 0.008, lv=1)
        for z, y in ((0.215, 0.335), (0.05, 0.335), (-0.105, 0.335), (0.216, 0.13), (-0.226, 0.13)):
            f.rivet((z, y, 0.032), Z, 0.013)
        f.plate([(0.196, 0.215), (0.196, 0.322), (0.085, 0.322)], -0.012, 0.012, "steel_mid", 0.003)      # gusset
    # stretcher between the frames
    p.tube((-WANGE, 0.20, -0.0), (WANGE, 0.20, -0.0), 0.021, "steel_mid", 10, lv=1)
    p.span((-0.03, 0.03), (0.30, 0.363), (-0.12, 0.25), "frame", 0.005)
    # the rail the stretcher ends in
    for s in (-1, 1):
        p.span((s * WANGE - 0.026, s * WANGE + 0.026), (0.165, 0.235), (-0.182, 0.222), "frame", 0.006, lv=1)
        p.tube((s * (WANGE - 0.055), 0.20, 0), (s * (WANGE - 0.02), 0.20, 0), 0.034, "safety", 12)

    # seat planks
    if lod < 2:
        tones = ("wood", "wood_light", "wood", "wood_light")
        for i in range(4):
            z = 0.243 - 0.112 * i
            p.box((0, 0.3755, z), (1.8 - 0.012 * (i % 2), 0.037, 0.101), tones[i], bevel=0.009, seg=2 if i == 0 else 1, lv=1)
            for s in (-1, 1):
                for d in (-0.018, 0.018):
                    p.rivet((s * (0.845 + d * 0.4), 0.394, z + d), Y, 0.0075, "steel_mid")
        # steel strap round the ends of the planks
        for s in (-1, 1):
            p.span((s * 0.79 - 0.017, s * 0.79 + 0.017), (0.349, 0.400), (-0.150, 0.3), "frame", 0.004)
    else:
        p.span((-0.9, 0.9), (0.350, 0.394), (-0.145, 0.295), "wood", lv=2)
    # seat cushions, top at SEAT
    c = M.plan(body, 0.388)
    for s in (-1, 1):
        c.cushion((s * 0.408, 0.082, 0), (0.75, 0.415, SEAT - 0.388), "cloth", 0.065, 0.02, "cloth_orange", lv=2)
        for u in (-0.17, 0.17):
            c.button((s * 0.408 + u, 0.082, SEAT - 0.3945), 0.014)

    # back: three planks on the leaning posts
    q = M.lean(body, 0.385, -0.128, LEAN)
    if lod < 2:
        for i, (v, h, tone) in enumerate(((0.140, 0.108, "wood_light"), (0.262, 0.108, "wood"), (0.413, 0.166, "wood_light"))):
            if i < 2:
                q.box((0, v, 0.013), (1.8 - 0.012 * (i % 2), h, 0.034), tone, bevel=0.008, lv=1)
            else:
                q.plate(M.cut_rect(-0.9, 0.9, v - h / 2, v + h / 2, 0.05, "cd"), -0.004, 0.030, tone, 0.008, lv=1)
            for s in (-1, 1):
                for d in (-0.026, 0.026):
                    q.rivet((s * WANGE, v + d, 0.030), Z, 0.011)
        for s in (-1, 1):                                                                 # orange clips over the top plank
            q.span((s * WANGE - 0.040, s * WANGE + 0.040), (0.470, 0.507), (-0.014, 0.041), "safety", 0.006, lv=1)
    else:
        q.box((0, 0.29, 0.013), (1.8, 0.41, 0.034), "wood_light", lv=2)
    # small mint name plate in the middle of the top plank
    q.plate(M.cut_rect(-0.15, 0.15, 0.372, 0.452, 0.018), 0.024, 0.037, "mint", 0.003)
    for u in (-0.125, 0.125):
        q.rivet((u, 0.412, 0.037), Z, 0.0075)
    q.plate([(0.0 + 0.026 * math.cos(math.radians(a)), 0.412 + 0.026 * math.sin(math.radians(a))) for a in range(0, 360, 45)], 0.030, 0.043, "safety", 0.0)

    r.anchor("Sitz1", (-0.45, SEAT, 0.05), body)
    r.anchor("Sitz2", (0.45, SEAT, 0.05), body)
    r.collider("Sitz", (0, 0.225, 0.02), (1.8, 0.45, 0.56))
    r.collider("Lehne", (0, 0.675, -0.215), (1.8, 0.45, 0.13))
