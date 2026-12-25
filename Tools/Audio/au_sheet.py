"""Planet Harvest · sound kit: the control sheet. One tile per file: its number, the waveform, the spectrogram
(40 Hz … 20 kHz, logarithmic, 80 dB of range). A loop is shown turned by half its length, so its seam sits in the
middle under the white marks: a seam you can see is a seam you will hear. The .txt beside the sheet lists the numbers.
"""
import numpy as np
import au_core as au
import au_io

SR = au.SR
W, WAVE, SPEC, HEAD, GAP, COLS = 300, 46, 104, 12, 6, 4
DIGITS = {
    "0": "111101101101111", "1": "010110010010111", "2": "111001111100111", "3": "111001111001111", "4": "101101111001001",
    "5": "111100111001111", "6": "111100111101111", "7": "111001001001001", "8": "111101111101111", "9": "111101111001111",
    "L": "100100100100111", "!": "010010010000010", " ": "000000000000000",
}
STOPS = np.array([[8, 8, 20], [30, 20, 110], [120, 30, 140], [215, 80, 60], [250, 190, 60], [255, 255, 235]], dtype=float)


def _text(tile, text, x, y, colour):
    for ch in text:
        glyph = DIGITS.get(ch, DIGITS[" "])
        for i, bit in enumerate(glyph):
            if bit == "1":
                tile[y + (i // 3) * 2: y + (i // 3) * 2 + 2, x + (i % 3) * 2: x + (i % 3) * 2 + 2] = colour
        x += 8


def _colour(share):
    position = np.clip(share, 0, 1) * (len(STOPS) - 1)
    index = np.clip(position.astype(int), 0, len(STOPS) - 2)
    part = (position - index)[..., None]
    return (STOPS[index] * (1 - part) + STOPS[index + 1] * part).astype(np.uint8)


def spectrogram(m, width=W, height=SPEC):
    size = 1024 if len(m) >= 4096 else 256
    hop = max(16, (len(m) - size) // (width * 2) if len(m) > size else 16)
    padded = np.concatenate([np.zeros(size // 2), m, np.zeros(size)])
    count = max(2, (len(m) + size // 2) // hop)
    index = np.arange(size)[None, :] + (np.arange(count) * hop)[:, None]
    index = index[index[:, -1] < len(padded)]
    power = np.abs(np.fft.rfft(padded[index] * np.hanning(size), axis=1)) / (size / 4)
    level = 20 * np.log10(np.maximum(power, 1e-6))
    f = np.fft.rfftfreq(size, 1 / SR)
    rows = 40.0 * (20000.0 / 40.0) ** (np.arange(height) / (height - 1))
    picked = np.stack([np.interp(rows, f, frame) for frame in level])
    columns = np.clip((np.arange(width) / width * len(picked)).astype(int), 0, len(picked) - 1)
    return _colour((picked[columns].T[::-1] + 80) / 80)


def tile(x, number, loop, bad):
    m = au.mono(x)
    if loop:
        m = np.roll(m, len(m) // 2)
    out = np.full((HEAD + WAVE + SPEC, W, 3), 16, dtype=np.uint8)
    _text(out, str(number) + (" L" if loop else "") + (" !" if bad else ""), 2, 1, (255, 90, 80) if bad else (230, 230, 230))
    edges = np.linspace(0, len(m), W + 1).astype(int)
    top = max(np.abs(m).max(), 1e-9)
    mid = HEAD + WAVE // 2
    for col in range(W):
        part = m[edges[col]: max(edges[col + 1], edges[col] + 1)]
        if len(part) == 0:
            continue
        a = int(mid - part.max() / top * (WAVE // 2 - 1))
        b = int(mid - part.min() / top * (WAVE // 2 - 1))
        out[a:b + 1, col] = (120, 220, 160)
    out[HEAD + WAVE:, :] = spectrogram(m)
    if loop:
        out[HEAD: HEAD + 4, W // 2] = 255
        out[-4:, W // 2] = 255
    return out


def write(path, items):
    """items = [(signal, loop, bad, line_for_the_legend)] → PNG at `path` and the legend at path with .txt."""
    if not items:
        return
    rows = (len(items) + COLS - 1) // COLS
    high = HEAD + WAVE + SPEC
    sheet = np.full((rows * (high + GAP) + GAP, COLS * (W + GAP) + GAP, 3), 40, dtype=np.uint8)
    legend = []
    for k, (x, loop, bad, text) in enumerate(items):
        r, c = divmod(k, COLS)
        y, x0 = GAP + r * (high + GAP), GAP + c * (W + GAP)
        sheet[y:y + high, x0:x0 + W] = tile(x, k + 1, loop, bad)
        legend.append(f"{k + 1:3d}  {text}")
    au_io.write_png(path, sheet)
    with open(path[:-4] + ".txt", "w", encoding="utf-8") as fh:
        fh.write("\n".join(legend) + "\n")
