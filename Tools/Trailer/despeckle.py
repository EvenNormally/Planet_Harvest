#!/usr/bin/env python3
"""Finds and mends points of light that exist for one single picture of a take.

A single pixel far above everything the game lights (a glint on a leaf under MSAA) grows through the bloom into a ball of
light that is there for one picture and gone in the next. The camera tools clamp the bloom since; this mends takes shot
before, and is the net under every new one.

    despeckle.py SHOT_DIR [SHOT_DIR ...] [--sheet OUT.jpg] [--dry] [--rise N]
    despeckle.py SHOT_DIR --only FRAME:X,Y [FRAME:X,Y ...]      mend exactly these places (pixels of the full picture)
    despeckle.py SHOT_DIR --calm FROM-TO [--circle X,Y,R] [--tol N]   no pixel brighter than its place a picture before and after

Lumps of dug ground, sparks and beams also come and go within one picture, so the search only proposes: run it with
--dry and --sheet, look at the sheet, then mend the confirmed places with --only.

A spot counts when it is much brighter than the same place in the picture before AND the one after, when those two agree
with each other there, when it is small, and when the picture has at most a few of them (an explosion has many: left
alone). The spot is replaced by the mean of its neighbours in time under a soft mask. The untouched picture is kept in
SHOT_DIR/../_speckle/<shot>/, so a second run starts from the originals and changes nothing twice.

--calm is for a planet seen small from far: its glowing plants are smaller than a pixel, hit in one picture and missed in
the next, and the whole ball twinkles. Inside the circle (or the whole picture) a light counts when the softened picture is
brighter there than both the one before and the one after by more than --tol; with its glow it gives way to the mean of the
two neighbours, never brighter than it was. What stays for two pictures is untouched.
"""
import argparse
import os
import shutil
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

SMALL = 4            # detection works on a quarter of the size
RISE = 120           # brighter than both neighbours by this much (of 255) at its middle
AGREE = 30           # the neighbours differ from each other by less than this there
MOST_SPOTS = 3       # more spots in one picture: an effect, not a fault
MOST_SIZE = 70       # bounding box of a spot in small pixels
GROW = 14            # small pixels the mask reaches beyond the spot


def small(path):
    image = Image.open(path)
    image.draft('RGB', (image.width // SMALL, image.height // SMALL))
    image = image.convert('RGB')
    if image.width != 960:
        image = image.resize((960, 540), Image.BILINEAR)
    return np.asarray(image, dtype=np.int16)


def spots(before, now, after, least=RISE):
    """Boxes (in small pixels) of the lights that only this picture has."""
    rise = (now - np.maximum(before, after)).max(axis=2)
    apart = np.abs(before - after).max(axis=2)
    core = (rise > least) & (ndimage.maximum_filter(apart, 5) < AGREE)
    if not core.any():
        return []
    # The glow round the core belongs to it.
    glow = (rise > least // 4) & (apart < AGREE)
    labels, count = ndimage.label(glow | core)
    found = []
    for index, box in enumerate(ndimage.find_objects(labels), 1):
        part = labels[box] == index
        if not (core[box] & part).any():
            continue
        high, wide = box[0].stop - box[0].start, box[1].stop - box[1].start
        if high > MOST_SIZE or wide > MOST_SIZE or part.sum() < 4:
            continue
        found.append((box[1].start, box[0].start, box[1].stop, box[0].stop, int(rise[box][part].max())))
    return found if len(found) <= MOST_SPOTS else []


def shift_of(neighbour, now, hole, reach=48):
    """Whole pixels the neighbour has to move to lie on this picture (the camera travels), judged outside the spot."""
    def grey(image):
        return image.mean(axis=2)
    a, b, weight = grey(neighbour), grey(now), 1 - hole
    best, at = None, (0, 0)
    for step, span, centre in ((4, reach, (0, 0)), (1, 4, None)):
        centre = centre or at
        for dy in range(centre[0] - span, centre[0] + span + 1, step):
            for dx in range(centre[1] - span, centre[1] + span + 1, step):
                moved = np.roll(a, (dy, dx), axis=(0, 1))
                inner = (slice(reach + 4, -reach - 4), slice(reach + 4, -reach - 4))
                error = (np.abs(moved - b)[inner] * weight[inner]).sum()
                if best is None or error < best:
                    best, at = error, (dy, dx)
    return at


def mend(folder, name, boxes, keep):
    index = int(name[:5])
    path = os.path.join(folder, name)
    os.makedirs(keep, exist_ok=True)
    original = os.path.join(keep, name)
    if not os.path.exists(original):
        shutil.copy2(path, original)
    now = np.asarray(Image.open(original).convert('RGB'), dtype=np.float32)
    around = [np.asarray(Image.open(os.path.join(folder, '%05d.jpg' % i)).convert('RGB'), dtype=np.float32)
              for i in (index - 1, index + 1)]
    out = now.copy()
    for x0, y0, x1, y1, _ in boxes:
        # A window round the spot, wide enough to follow the travel of the camera between two pictures.
        pad = (GROW + 40) * SMALL
        top, left = max(0, y0 * SMALL - pad), max(0, x0 * SMALL - pad)
        bottom, right = min(now.shape[0], y1 * SMALL + pad), min(now.shape[1], x1 * SMALL + pad)
        window = (slice(top, bottom), slice(left, right))
        mask = np.zeros((bottom - top, right - left), dtype=np.float32)
        mask[max(0, (y0 - GROW) * SMALL - top):(y1 + GROW) * SMALL - top, max(0, (x0 - GROW) * SMALL - left):(x1 + GROW) * SMALL - left] = 1
        hole = mask.copy()
        mask = np.clip(ndimage.gaussian_filter(mask, GROW * SMALL / 3.0) * 1.6, 0, 1)[..., None]
        moved = []
        for neighbour in around:
            dy, dx = shift_of(neighbour[window], now[window], hole)
            moved.append(np.roll(neighbour[window], (dy, dx), axis=(0, 1)))
        mean = (moved[0] + moved[1]) * .5
        out[window] = out[window] * (1 - mask) + mean * mask
    Image.fromarray(np.clip(out + .5, 0, 255).astype(np.uint8)).save(path, quality=97, subsampling=0)
    return original


def calm(folder, keep, first, last, circle, tol, blur=2.0, grow=9):
    """Takes the lights out of the pictures first..last that their place neither has a picture before nor a picture after."""
    def source(index):
        name = '%05d.jpg' % index
        original = os.path.join(keep, name)
        return original if os.path.exists(original) else os.path.join(folder, name)
    probe = Image.open(source(first))
    if circle:
        x, y, r = circle
        left, top, right, bottom = max(0, x - r), max(0, y - r), min(probe.width, x + r), min(probe.height, y + r)
        yy, xx = np.mgrid[top:bottom, left:right]
        # Full inside, a soft edge over the last sixth of the radius.
        weight = np.clip((r - np.hypot(xx - x, yy - y)) / (r / 6.0), 0, 1).astype(np.float32)
    else:
        left, top, right, bottom = 0, 0, probe.width, probe.height
        weight = np.ones((bottom - top, right - left), dtype=np.float32)
    def part(index):
        image = np.asarray(Image.open(source(index)).convert('RGB').crop((left, top, right, bottom)), dtype=np.float32)
        # The ball is full of bright dots of a pixel: a light with its glow is larger, so it is judged on a soft picture.
        return image, ndimage.gaussian_filter(image, (blur, blur, 0))
    changed = 0
    before, now = part(first - 1), part(first)
    os.makedirs(keep, exist_ok=True)
    for index in range(first, last + 1):
        after = part(index + 1)
        rise = (now[1] - np.maximum(before[1], after[1])).max(axis=2)
        mask = (rise > tol) & (weight > 0)
        if mask.any():
            # The glow round the light goes with it; a soft edge so nothing is cut out.
            mask = ndimage.binary_dilation(mask, iterations=grow).astype(np.float32)
            mask = (np.clip(ndimage.gaussian_filter(mask, grow / 3.0) * 1.5, 0, 1) * weight)[..., None]
            name = '%05d.jpg' % index
            original = os.path.join(keep, name)
            if not os.path.exists(original):
                shutil.copy2(os.path.join(folder, name), original)
            whole = np.asarray(Image.open(original).convert('RGB'), dtype=np.float32)
            # Its place as the pictures before and after show it, never brighter than this picture was.
            held = np.minimum(now[0], (before[0] + after[0]) * .5)
            whole[top:bottom, left:right] = now[0] * (1 - mask) + held * mask
            Image.fromarray(np.clip(whole + .5, 0, 255).astype(np.uint8)).save(os.path.join(folder, name), quality=97, subsampling=0)
            changed += 1
        before, now = now, after
    return changed


def crop(path, box, size=300):
    x = (box[0] + box[2]) // 2 * SMALL
    y = (box[1] + box[3]) // 2 * SMALL
    image = Image.open(path).convert('RGB')
    left = min(max(0, x - size), image.width - 2 * size)
    top = min(max(0, y - size), image.height - 2 * size)
    return image.crop((left, top, left + 2 * size, top + 2 * size)).resize((size, size), Image.LANCZOS)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('shots', nargs='+')
    parser.add_argument('--sheet')
    parser.add_argument('--dry', action='store_true')
    parser.add_argument('--rise', type=int, default=RISE)
    parser.add_argument('--only', nargs='+')
    parser.add_argument('--calm', help='FROM-TO, pictures to calm')
    parser.add_argument('--circle', help='X,Y,R in pixels of the full picture; without it the whole picture')
    parser.add_argument('--tol', type=int, default=12)
    args = parser.parse_args()
    rows = []
    if args.calm:
        folder = args.shots[0].rstrip('/')
        shot = os.path.basename(folder)
        first, last = (int(v) for v in args.calm.split('-'))
        circle = tuple(int(v) for v in args.circle.split(',')) if args.circle else None
        count = calm(folder, os.path.join(os.path.dirname(folder), '_speckle', shot), first, last, circle, args.tol)
        print('%s: %d of %d pictures calmed' % (shot, count, last - first + 1))
        return
    if args.only:
        folder = args.shots[0].rstrip('/')
        shot = os.path.basename(folder)
        keep = os.path.join(os.path.dirname(folder), '_speckle', shot)
        for place in args.only:
            frame, at = place.split(':')
            x, y = (int(v) // SMALL for v in at.split(','))
            name = '%05d.jpg' % int(frame)
            box = (x - 6, y - 6, x + 6, y + 6, 0)
            before = mend(folder, name, [box], keep)
            rows.append(('%s %s' % (shot, name[:5]), crop(before, box), crop(os.path.join(folder, name), box)))
            print('%s %s: mended at %s' % (shot, name[:5], at))
        args.shots = []
    for folder in args.shots:
        folder = folder.rstrip('/')
        shot = os.path.basename(folder)
        keep = os.path.join(os.path.dirname(folder), '_speckle', shot)
        names = sorted(n for n in os.listdir(folder) if n.endswith('.jpg') and n[:5].isdigit())
        # Always judge the originals: a mended picture must not hide or make a fault next to it.
        def source(name):
            original = os.path.join(keep, name)
            return original if os.path.exists(original) else os.path.join(folder, name)
        if len(names) < 3:
            continue
        before_small, now_small = small(source(names[0])), small(source(names[1]))
        hits = 0
        for i in range(1, len(names) - 1):
            after_small = small(source(names[i + 1]))
            found = spots(before_small, now_small, after_small, args.rise)
            before_small, now_small = now_small, after_small
            if not found:
                continue
            hits += 1
            where = ', '.join('(%d,%d) +%d' % ((b[0] + b[2]) // 2 * SMALL, (b[1] + b[3]) // 2 * SMALL, b[4]) for b in found)
            print('%s %s: %s' % (shot, names[i][:5], where))
            before = source(names[i])
            if not args.dry:
                before = mend(folder, names[i], found, keep)
            for box in found:
                rows.append(('%s %s' % (shot, names[i][:5]), crop(before, box), crop(os.path.join(folder, names[i]), box)))
        print('%s: %d of %d pictures %s' % (shot, hits, len(names), 'found' if args.dry else 'mended'))
    if args.sheet and rows:
        rows = rows[:60]
        columns = 5
        sheet = Image.new('RGB', (columns * 604, ((len(rows) + columns - 1) // columns) * 322), (20, 20, 20))
        draw = ImageDraw.Draw(sheet)
        for n, (label, before, after) in enumerate(rows):
            x, y = (n % columns) * 604, (n // columns) * 322
            sheet.paste(before, (x, y + 20))
            sheet.paste(after, (x + 302, y + 20))
            draw.text((x + 4, y + 4), label + '   before | after', fill=(255, 255, 255))
        sheet.save(args.sheet, quality=88)
    return 0


if __name__ == '__main__':
    sys.exit(main())
