"""Title layer of the trailer (Pillow): text -> premultiplied RGBA crop that render.py lays over the picture.

    titles.py --lang de --out DIR [--edl FILE]        write every title as PNG on grey, for looking at

All sizes are given for a 2160 px high picture and scale with it, so the 1080p preview has identical proportions.
Titles do not move; only their opacity changes (cut.Title.opacity).
"""
import argparse
import sys
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import gaussian_filter

sys.dont_write_bytecode = True
from cut import ROOT, Cut  # noqa: E402

FONT = ROOT / "Assets/_Game/Art/Fonts/Fredoka.ttf"           # the game's own typeface
WHITE, ACCENT, SHADE = (255, 250, 238), (255, 176, 46), (0, 0, 0)
MAX_WIDTH = .86                                               # of the picture width; wider lines are set smaller
# size, tracking (share of the size), line height, y of the block's centre
STYLES = {
    "gross": dict(size=270, track=.035, line=1.08, y=.80),
    "klein": dict(size=112, track=.02, line=1.2, y=.89),
    "logo": dict(size=560, track=.045, line=.92, y=.42),
}
SUB = dict(size=122, track=.012, gap=150)
# soft backing: (blur, opacity, grow) at 2160 px; a tight one for the edge, a wide one for the busy picture behind
SHADOWS = [(9, .70, 5), (34, .50, 16), (110, .42, 40)]


@lru_cache(maxsize=64)
def font(size, weight):
    f = ImageFont.truetype(str(FONT), size)
    f.set_variation_by_axes([weight, 100])
    return f


def advance(line, f, track):
    """x of every glyph and the total width, with kerning and tracking, in sub-pixels."""
    xs, x = [], 0.0
    for i, ch in enumerate(line):
        xs.append(x)
        pair = line[i:i + 2]
        x += (f.getlength(pair) - f.getlength(pair[1]) if len(pair) == 2 else f.getlength(ch)) + track
    return xs, x - track


def runs(text):
    """Lines of (character, accent?) pairs."""
    lines, accent = [[]], False
    for ch in text:
        if ch in "{}":
            accent = ch == "{"
        elif ch == "\n":
            lines.append([])
        else:
            lines[-1].append((ch, accent))
    return lines


class Layer:
    """box = (x0, y0, x1, y1) in the picture; colour is premultiplied (0 … 255), alpha 0 … 1, both float32."""

    def __init__(self, title, width, height):
        s, style = height / 2160, STYLES[title.style]
        rows = []                                             # (glyphs, font, tracking, line height)
        for line in runs(title.text):
            rows.append(self._fit(line, style["size"] * title.size * s, style["track"], 700, width) + (style["line"],))
        heights = [r[1].size * r[3] for r in rows]
        block = sum(heights)
        cy = (title.y if title.y is not None else style["y"]) * height
        if title.sub:
            row = self._fit([(c, False) for c in title.sub], SUB["size"] * s, SUB["track"], 500, width)
            rows.append(row + (1.0,)); heights.append(row[1].size + SUB["gap"] * s)
        glyphs, y = [], cy - block / 2
        for (line, f, track, _), h in zip(rows, heights):
            xs, w = advance("".join(c for c, _ in line), f, track)
            baseline = y + h - f.size * .5 + f.size * .36     # capitals of Fredoka are about .7 em high
            glyphs += [(width / 2 - w / 2 + x, baseline, c, f, accent) for x, (c, accent) in zip(xs, line)]
            y += h
        pad = int(max(b * 3 + g for b, _, g in SHADOWS) * s)
        x0 = max(0, int(min(g[0] for g in glyphs)) - pad)
        x1 = min(width, int(max(g[0] + g[3].size for g in glyphs)) + pad)
        y0 = max(0, int(min(g[1] - g[3].size for g in glyphs)) - pad)
        y1 = min(height, int(max(g[1] + g[3].size * .3 for g in glyphs)) + pad)
        self.box = (x0, y0, x1, y1)
        masks = []
        for wanted in (False, True):
            m = Image.new("L", (x1 - x0, y1 - y0), 0)
            d = ImageDraw.Draw(m)
            for x, y, c, f, accent in glyphs:
                if accent == wanted:
                    d.text((x - x0, y - y0), c, font=f, fill=255, anchor="ls")
            masks.append(np.asarray(m, np.float32) / 255)
        text = np.clip(masks[0] + masks[1], 0, 1)
        clear = np.ones_like(text)
        for blur, strength, grow in SHADOWS:
            # a blurred mask, gained up so that `grow` widens it, then softly saturated
            soft = gaussian_filter(text, blur * s, truncate=3) * (1 + grow / blur)
            clear *= 1 - strength * (1 - np.exp(-1.6 * soft))
        shade = 1 - clear
        self.alpha = (text + shade * (1 - text))[..., None].astype(np.float32)
        colour = (masks[0][..., None] * np.float32(WHITE) + masks[1][..., None] * np.float32(ACCENT)
                  + (shade * (1 - text))[..., None] * np.float32(SHADE))
        self.colour = colour.astype(np.float32)

    @staticmethod
    def _fit(line, size, track, weight, width):
        size = round(size)
        while True:
            f = font(size, weight)
            if size < 12 or advance("".join(c for c, _ in line), f, track * size)[1] <= MAX_WIDTH * width:
                return line, f, track * size
            size = int(size * .98)

    def over(self, picture, opacity):
        """Lay this title over a uint8 picture, in place."""
        x0, y0, x1, y1 = self.box
        part = picture[y0:y1, x0:x1]
        part[:] = (part * (1 - opacity * self.alpha) + opacity * self.colour + .5).astype(np.uint8)


def main():
    parser = argparse.ArgumentParser(description="Titel als Kontrollbilder schreiben")
    parser.add_argument("--edl"); parser.add_argument("--lang", default="de"); parser.add_argument("--out", required=True)
    args = parser.parse_args()
    Path(args.out).mkdir(parents=True, exist_ok=True)
    for i, title in enumerate(Cut(args.edl).titles[args.lang]):
        picture = np.full((1080, 1920, 3), 128, np.uint8)
        Layer(title, 1920, 1080).over(picture, 1.0)
        Image.fromarray(picture).save(Path(args.out) / f"titel_{args.lang}_{i + 1:02d}.png")


if __name__ == "__main__":
    main()
