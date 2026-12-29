"""The four miners: build, colours, gear and temperament. Shapes are modelled once at the size of Orange and then stretched to
the build: W width, D depth, G gloves, BOOT boots, H helmet, PACK container."""
from types import SimpleNamespace

FIGURES = {
    "Orange": dict(suit="#EE781F", stitch="#FFC98A", edge="#FFB26B", light=(1.28, 1.42, 1.50), dark=(.62, .46, .50), glow="#38E8F2",
                   W=1.07, D=1.04, G=1.08, BOOT=1.07, H=1.06, PACK=1.0, gear=("headlamp",),
                   second="#DB6A17", mark="#FFC696", hard=True,
                   swing=1.0, sway=1.0, bounce=1.0, lean=0.0, out=4.0, walk=(28, 17, 1.15), run=(20, 7, 4.2), breath=3, seed=0),
    "Blau": dict(suit="#7DA5C8", stitch="#D6E8F5", edge="#C2DDF0", light=(1.35, 1.24, 1.14), dark=(.52, .54, .66), glow="#38E8F2",
                 W=1.0, D=.98, G=1.02, BOOT=1.02, H=1.04, PACK=.96, gear=("stripe", "comm", "lightbar"),
                 second="#6F97BB", mark="#D3E4F0", hard=True,
                 swing=1.12, sway=.8, bounce=1.2, lean=-1.0, out=4.0, walk=(26, 16, 1.2), run=(20, 7, 4.2), breath=3, seed=1),
    "Gelb": dict(suit="#F2AE1C", stitch="#FFE3A0", edge="#FFD983", light=(1.12, 1.22, 1.50), dark=(.66, .52, .46), glow="#FFD21E",
                 W=1.32, D=1.18, G=1.27, BOOT=1.18, H=1.14, PACK=1.10, gear=("stripe", "armour", "floodlights"),
                 second="#E09D12", mark="#FFE7AC", hard=True,
                 swing=.80, sway=1.7, bounce=.75, lean=2.0, out=7.0, walk=(32, 20, 1.1), run=(22, 8, 3.9), breath=2, seed=2),
    "Gruen": dict(suit="#869954", stitch="#DCE6B4", edge="#C6D490", light=(1.26, 1.24, 1.30), dark=(.55, .56, .62), glow="#5CF08A",
                  W=.95, D=.95, G=.98, BOOT=.98, H=1.03, PACK=.94, gear=("stripe", "filter", "goggles"),
                  second="#7A8C4A", mark="#D0DAA8", hard=True,
                  swing=1.05, sway=.7, bounce=1.05, lean=2.0, out=3.0, walk=(26, 16, 1.2), run=(18, 6, 4.4), breath=4, seed=3),
    # hard shell (panzer.py): plates instead of cloth
    "Rot": dict(suit="#C2242A", second="#AD1E26", mark="#E89B86", glow="#FFB21E", W=1.15, D=1.08, G=1.16, BOOT=1.14, H=1.17, PACK=1.03, gear=("cap", "rings"), hard=True,
                visor=(1.592, .214, .150, .122), swing=.95, sway=1.2, bounce=.95, lean=.5, out=5.0, walk=(28, 17, 1.15), run=(20, 7, 4.1), breath=3, seed=0),
}
HARD = dict(hard=False, visor=(1.660, .216, .142, .158))
FACES = {
    "Orange": ["", "", ".....#....#.....", ".....#....#.....", ".....#....#.....", "", "....#......#....", ".....#....#.....", "......####......", ""],
    "Blau": ["", "", ".....#..........", ".....#...###....", ".....#..........", "", ".....#....#.....", "......####......", "", ""],
    "Gelb": ["", "", "...#........#...", "...##......##...", "....##....##....", "", "......####......", "", "", ""],
    "Rot": ["", "....#......#....", "...#.#....#.#...", "..#...#..#...#..", "", ".....######.....", ".....#....#.....", "......####......", "", ""],
    "Gruen": ["", "", "....#......#....", "...#.#....#.#...", "..#...#..#...#..", "", ".....#....#.....", "......####......", "", ""],
}
P = SimpleNamespace()


def choose(name):
    P.__dict__.update({**HARD, **FIGURES[name]}, name=name, face=[row.ljust(16, ".") for row in FACES[name]])
    return P


choose("Orange")
