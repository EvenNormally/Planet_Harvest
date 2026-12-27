"""Contact sheet of a captured shot, with frame numbers burnt in.

sheet.py OUT.jpg COLS WIDTH SHOT_DIR [N]                      N evenly spaced frames (default 12)
sheet.py --range OUT.jpg COLS WIDTH SHOT_DIR START END STEP   every STEP-th frame number of START..END (inclusive)

WIDTH is the width of the whole sheet in pixels.
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


def frames(shot):
    """{frame number: path} of all numbered JPGs, sorted."""
    return dict(sorted((int(p.stem), p) for p in Path(shot).glob("*.jpg") if p.stem.isdigit()))


def label(img, text, size=None):
    draw = ImageDraw.Draw(img)
    size = size or max(12, img.width // 16)
    draw.text((5, 3), text, font=ImageFont.load_default(size), fill="white", stroke_width=max(1, size // 10), stroke_fill="black")


def sheet(out, cols, width, files, numbers):
    cols = max(1, min(cols, len(numbers)))
    cell_w, gap = (width - 2 * (cols - 1)) // cols, 2
    cells = []
    for n in numbers:
        img = Image.open(files[n])
        img.draft("RGB", (cell_w, 1))
        img = img.convert("RGB").resize((cell_w, round(cell_w * img.height / img.width)), Image.LANCZOS)
        label(img, str(n))
        cells.append(img)
    cell_h = max(c.height for c in cells)
    rows = -(-len(cells) // cols)
    canvas = Image.new("RGB", (cols * (cell_w + gap) - gap, rows * (cell_h + gap) - gap), (20, 20, 20))
    for i, c in enumerate(cells):
        canvas.paste(c, (i % cols * (cell_w + gap), i // cols * (cell_h + gap)))
    Path(out).parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out, quality=90)


def main(argv):
    ranged = argv[:1] == ["--range"]
    argv = argv[ranged:]
    if len(argv) != 7 if ranged else len(argv) not in (4, 5):
        sys.exit(__doc__)
    out, cols, width, shot = argv[0], int(argv[1]), int(argv[2]), argv[3]
    files = frames(shot)
    if not files:
        sys.exit(f"no numbered JPGs in {shot}")
    if ranged:
        start, end, step = map(int, argv[4:])
        numbers = [n for n in range(start, end + 1, step) if n in files]
        if not numbers:
            sys.exit(f"no frames of {shot} in {start}..{end}")
    else:
        keys, count = list(files), int(argv[4]) if len(argv) == 5 else 12
        count = max(1, min(count, len(keys)))
        numbers = [keys[round(i * (len(keys) - 1) / max(1, count - 1))] for i in range(count)]
    sheet(out, cols, width, files, numbers)
    print(out, f"{len(numbers)} frames")


if __name__ == "__main__":
    main(sys.argv[1:])
