"""Objective quality check of a captured shot (folder of numbered JPGs 00000.jpg, 00001.jpg, ...).

    qc.py SHOT_DIR [--out REPORT_DIR] [--fps 60] [--static] [--ignore 40-60,120] [thresholds ...]

Prints one PASS/WARN/FAIL line (exit code 0/1/2) and writes REPORT_DIR/<shot>.json, <shot>_motion.png and, for the
top findings, <shot>_<frame>.jpg. A finding at `frame` n is the TRANSITION n -> n+1: n is the last good frame.
Only `uniform` and `shader-*` name the bad frame itself. `rect` and `tile` are x, y, width, height in full-size pixels.

How it works
------------
Frames are analysed at 480 px width ("analysis pixels") in blocks of 16 px (64 px of a 1080p frame, 128 px of 4K).

Motion. For every transition each block gets a sub-pixel motion vector: block matching (up to 20 analysis px, i.e. 80 px
at 1080p) refined by Lucas-Kanade. This replaces a single phase correlation, which cannot describe a dolly or an orbit.

Stutter. Each block's vector is compared with the median vector of the same block over the 3 transitions before and
after. The weighted median over all textured moving blocks of (actual / expected step) is the STEP RATIO: 1 = even
motion, 0 = the camera stood still for a frame, 2 = a double step. Easing and curves keep it at 1 because the
expectation is local. When the blocks disagree about the ratio (high spread) it is not the camera but a part of the
picture (kind `partial-jump`, never more than WARN; e.g. a sky that snaps). Motion that keeps reversing is reported once
per stretch as `shake`. Exact duplicates are found by their pixel difference.

Pops. What tells a pop from fast legitimate motion is not the SIZE of the change but whether it can be EXPLAINED:
  1. Explained by motion: a pixel of n+1 is explained if its colour lies within the 3x3 colour range of frame n at the
     motion-compensated place (any vector of the 3x3 neighbouring blocks, or zero, may explain it). This is also run
     backwards, so vanished things count like new ones. Moving, turning and sub-pixel shimmering things leave nearly no
     residual; a new object, LOD swap, shadow edge or hole does.
  2. Explained by habit: uncovered background, particles, water, waving grass leave residual in EVERY transition. The
     block's residual must therefore stick out of the 70th percentile of its 3x3 block surroundings over the 5
     transitions before and after. The surroundings matter: a thing flying through dirties the neighbour block just
     before or after, a pop does not.
  score = (residual - habit) / (1.5 + 0.5 habit + 0.3 local speed);  about 1 is noise, 3 visible if you look for it,
  6+ plain to see. Touching blocks form one finding, findings in consecutive transitions one event (`frames`).
Content entering at the picture border has no source in the previous frame and is not judged.

Kind guesses: `pop` (swap), `appear`, `vanish`, `shadow` (brightness changed, texture stayed), `hole` (new flat, dark area),
`flicker` (gone again one frame later), `burst` (large area and still changing afterwards: explosion, flash), `activity`
(the same place keeps changing over more than half a second: digging, time lapse), `jump` (whole picture replaced in one
transition: cut, teleport), `mover` (small thing that jumped a little further with the same colour: spark, debris), `enter` (only in the outermost blocks: probably something fast coming into the picture).
`burst`, `activity`, `mover` and `enter` are never more than WARN, nor are pops right at a failed camera step, which may be its echo.

Broken frames. Nearly uniform picture, flat areas of missing-shader magenta / compiling-shader cyan, and brightness or
colour jumps shared by the whole picture: `flicker` (reverts at once), `flash` (decays), `light-switch` (stays).
"""
import argparse
import json
import os
import sys
import time
from multiprocessing import Pool
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi

sys.dont_write_bytecode = True                 # no __pycache__ in the repository
from sheet import frames, label  # noqa: E402

B = 16                                        # block size in analysis pixels
REACH = 10                                    # block matching radius at half analysis size
AROUND = [(0, 0)] + [(y, x) for y in (-1, 0, 1) for x in (-1, 0, 1) if y or x]
LUMA = np.array([.299, .587, .114], np.float32)


# ---------------------------------------------------------------- per transition (worker processes)

def load(path, width):
    img = Image.open(path)
    size = width, round(width * img.height / img.width)
    img.draft("RGB", size)
    img = img.convert("RGB")
    return np.asarray(img if img.size == size else img.resize(size, Image.BOX))


def block_sum(a, b=B):
    return np.add.reduceat(np.add.reduceat(a, np.arange(0, a.shape[0], b), 0), np.arange(0, a.shape[1], b), 1)


def block_mean(a):
    return block_sum(a.astype(np.float32)) / block_sum(np.ones(a.shape, np.float32))


def flow(g0, g1):
    """Motion (dy, dx) per block, g1(p) = g0(p - v), and texture strength per block (0 = flat, vector meaningless)."""
    h, w = g1.shape
    hh, hw, half = h // 2, w // 2, B // 2
    s0, s1 = (g[:hh * 2, :hw * 2].reshape(hh, 2, hw, 2).mean((1, 3)) for g in (g0, g1))
    pad = np.pad(s0, REACH, mode="edge")
    shifts = sorted(((y, x) for y in range(-REACH, REACH + 1) for x in range(-REACH, REACH + 1)), key=lambda s: s[0] ** 2 + s[1] ** 2)
    best, v = None, None
    for dy, dx in shifts:
        diff = np.abs(s1 - pad[REACH - dy:REACH - dy + hh, REACH - dx:REACH - dx + hw])
        cost = ndi.uniform_filter(block_sum(diff, half), 3, mode="nearest") / half ** 2 + .03 * np.hypot(dy, dx)
        if best is None:
            best, v = cost, np.zeros(cost.shape + (2,), np.float32)
        else:
            better = cost < best
            best[better], v[better] = cost[better], (dy, dx)
    bh, bw = -(-h // B), -(-w // B)
    v = 2 * v[:bh, :bw]
    v = np.pad(v, ((0, bh - v.shape[0]), (0, bw - v.shape[1]), (0, 0)), mode="edge")

    yy, xx = np.mgrid[:h, :w].astype(np.float32)
    by, bx = np.mgrid[:h, :w] // B
    g0, g1 = ndi.gaussian_filter(g0, 1), ndi.gaussian_filter(g1, 1)
    grad = np.gradient(g0)
    total = lambda a: ndi.uniform_filter(block_sum(a), 3, mode="nearest")
    for _ in range(4):
        f = v[by, bx]
        at = [yy - f[..., 0], xx - f[..., 1]]
        warp, gy, gx = (ndi.map_coordinates(a, at, order=1, mode="nearest") for a in (g0, *grad))
        err = np.clip(g1 - warp, -20, 20) * ((at[0] >= 0) & (at[0] < h - 1) & (at[1] >= 0) & (at[1] < w - 1))
        a, b, d, p, q = total(gy * gy) + 30, total(gy * gx), total(gx * gx) + 30, total(gy * err), total(gx * err)
        det = a * d - b * b
        v = v - np.clip(np.stack([(d * p - b * q) / det, (a * q - b * p) / det], -1), -2, 2)
    trace = a + d
    return v, (trace - np.sqrt(np.maximum(trace ** 2 - 4 * det, 0))) / 2 / B ** 2


def unexplained(src, dst, v):
    """Per pixel of dst: distance to the 3x3 colour range of the motion-compensated src, 0 where src has no such place."""
    h, w, _ = dst.shape
    yy, xx = np.mgrid[:h, :w]
    by, bx = yy // B, xx // B
    lo, hi = (f(src, (3, 3, 1)).reshape(-1, 3) for f in (ndi.minimum_filter, ndi.maximum_filter))
    grid = np.pad(np.rint(v).astype(int), ((1, 1), (1, 1), (0, 0)), mode="edge")
    dst, rest, border = dst.astype(np.int16), np.full((h, w), 255, np.int16), np.zeros((h, w), bool)
    for oy, ox in AROUND + [(None, None)]:
        f = 0 if oy is None else grid[1 + oy:1 + oy + v.shape[0], 1 + ox:1 + ox + v.shape[1]][by, bx]
        y, x = (yy, xx) if oy is None else (yy - f[..., 0], xx - f[..., 1])
        border |= (y < 1) | (y >= h - 1) | (x < 1) | (x >= w - 1)
        i = np.clip(y, 0, h - 1) * w + np.clip(x, 0, w - 1)
        rest = np.minimum(rest, np.maximum(np.maximum(lo[i] - dst, dst - hi[i]), 0).max(-1))
    rest[border] = 0
    return rest


def look(img):
    """Whole-picture facts of one frame: 5x8 mean colours, contrast, share of flat magenta / cyan."""
    f = img.astype(np.float32)
    h, w, _ = f.shape
    cells = f[:h // 5 * 5, :w // 8 * 8].reshape(5, h // 5, 8, w // 8, 3).mean((1, 3))
    r, g, b = f[..., 0], f[..., 1], f[..., 2]
    luma = f @ LUMA
    flat = ndi.maximum_filter(luma, 5) - ndi.minimum_filter(luma, 5) < 5
    tint = lambda low, a, c: float((flat & (np.minimum(a, c) > 170) & (low < .2 * np.maximum(a, c)) & (np.abs(a - c) < 25)).mean())
    return cells, float(luma.std()), tint(g, r, b), tint(r, g, b)


def transition(job):
    a, b, width = job
    f0, f1 = load(a, width), load(b, width)
    v, tex = flow(f0 @ LUMA, f1 @ LUMA)
    gone, new = unexplained(f1, f0, -v), unexplained(f0, f1, v)
    rest = [block_mean(np.clip(r - 10, 0, 70)) for r in (new, gone)]
    return v, tex, rest[0], rest[1], float(np.abs(f1.astype(np.float32) - f0).mean()), look(f1)


def readable(path):
    try:
        img = Image.open(path)
        size = img.size
        img.draft("RGB", (64, 64))
        img.load()
        return size
    except Exception:
        return None


# ---------------------------------------------------------------- series analysis

def nearby(n, count, radius):
    return [k for k in range(n - radius, n + radius + 1) if k != n and 0 <= k < count]


def weighted_median(x, w):
    i = np.argsort(x)
    c = np.cumsum(w[i])
    return float(x[i][min(np.searchsorted(c, c[-1] / 2), len(x) - 1)])


def check_motion(v, tex, diff, opt):
    """Speed, step ratio and spread per transition, plus stutter findings."""
    count = len(v)
    speed, ratio, spread, found = np.zeros(count), np.ones(count), np.zeros(count), []
    usual, off, cover = np.zeros(count), np.zeros(count), np.zeros(count)
    size = np.hypot(v[..., 0], v[..., 1])
    for n in range(count):
        good = tex[n] > 3
        if good.sum() < 20:
            continue
        speed[n] = np.median(size[n][good])
        want = np.median(v[nearby(n, count, 3)], 0)
        length = np.hypot(want[..., 0], want[..., 1])
        moving = good & (length > .05)
        usual[n], cover[n] = np.median(length[good]), good.mean()
        off[n] = np.median(np.hypot(*(v[n] - want)[good].T))
        if moving.sum() >= 20:
            r = (v[n] * want).sum(-1)[moving] / length[moving] ** 2
            ratio[n] = weighted_median(r, length[moving])
            spread[n] = weighted_median(np.abs(r - ratio[n]), length[moving])
    dev, shaky = np.abs(ratio - 1), None
    for n in range(count):
        near = nearby(n, count, 6)
        around = np.median(diff[nearby(n, count, 3)])
        text = f"step ratio {ratio[n]:.2f}, off by {off[n] * opt.scale:.1f} px"
        if diff[n] < .02 and around > .15:
            if not (opt.static and usual[n] < opt.min_step):
                found.append(dict(frame=n, kind="duplicate", severity="FAIL", score=10., text="same picture twice while its neighbours move"))
        elif off[n] > max(opt.min_step, usual[n]) or off[n] > opt.min_step and dev[n] > opt.step_warn:
            whole = spread[n] < .4 and cover[n] > .15 and usual[n] >= opt.min_step
            if np.median(dev[near]) > .2 and (ratio[near] < -.2).sum() >= 2:      # to and fro all the time: camera shake
                if shaky and n - shaky["frames"][1] <= 12:
                    shaky["frames"][1] = n
                else:
                    shaky = dict(frame=n, kind="shake", severity="WARN", score=1., text="erratic motion to and fro, fine if it is a camera shake", frames=[n, n])
                    found.append(shaky)
            elif whole:
                kind = "freeze" if ratio[n] < .3 else "short-step" if ratio[n] < 1 else "long-step"
                found.append(dict(frame=n, kind=kind, severity="FAIL" if dev[n] >= opt.step_fail else "WARN", score=round(float(min(dev[n] * 10, 99)), 1), text=text))
            elif off[n] > max(3 * opt.min_step, usual[n]):
                found.append(dict(frame=n, kind="partial-jump", severity="WARN", score=round(float(min(off[n] / max(usual[n], .1), 20)), 1), text=text))
    return speed, ratio, spread, found


def check_pops(new, gone, v, tex, opt):
    """Block scores per transition and the findings: groups of touching blocks, chained over consecutive transitions."""
    count, rest = len(new), np.maximum(new, gone)
    wide = ndi.maximum_filter(rest, (1, 3, 3))
    size = ndi.maximum_filter(np.hypot(v[..., 0], v[..., 1]), (1, 3, 3))
    score = np.zeros_like(rest)
    for n in range(count):
        around = nearby(n, count, 5)
        habit = np.percentile(wide[around], 70, axis=0)
        score[n] = (rest[n] - habit) / (1.5 + .5 * habit + .3 * np.median(size[around], 0))
    hot, events, open_events = score > opt.pop_warn, [], []
    for n in range(count):
        share = (score[n] > opt.pop_warn * .6)[tex[n] > 3].mean() if (tex[n] > 3).sum() > 20 else 0
        marks, parts = ndi.label(score[n] > opt.pop_warn * .6, np.ones((3, 3)))
        now = []
        for k in range(1, parts + 1):
            mask = marks == k
            if not hot[n][mask].any():
                continue
            peak = float(score[n][mask].max())
            old = next((e for e in open_events if (ndi.binary_dilation(e["last"]) & mask).any()), None)
            part = dict(frame=n, score=peak, mask=mask, share=float(share))
            if old and n - old["start"] < 12:
                old["last"], old["end"] = mask, n
                old["parts"].append(part)
                now.append(old)
            else:
                now.append(dict(start=n, end=n, last=mask, parts=[part]))
                events.append(now[-1])
        open_events = now
    found = []
    level = np.array([np.median(rest[n][tex[n] > 3]) if (tex[n] > 3).any() else 0 for n in range(count)])
    busy = np.array([hot[max(0, n - 45):n + 46].any(1).any(1).sum() for n in range(count)])
    for e in events:
        top = max(e["parts"], key=lambda p: p["score"] * p["mask"].sum() ** .5)
        n, mask = top["frame"], top["mask"]
        a, b = max(0, n - 45), n + 46
        seen = np.flatnonzero((ndi.maximum_filter(score[a:b], (1, 3, 3)) > opt.pop_warn)[:, mask].any(1))
        kind = None
        if top["share"] > .35:
            after = level[n + 1:n + 4]
            kind = "burst" if len(after) and np.median(after) > .1 * level[n] + .3 else "jump"
        elif len(seen) >= 5 and seen[-1] - seen[0] > 30 and busy[n] >= 8:
            kind = "activity"
        ys, xs = np.nonzero(mask)
        if e["end"] == e["start"] + 1:      # there and gone again? show the transition where it came
            top = e["parts"][0]
            n, mask = top["frame"], top["mask"]
            ys, xs = np.nonzero(mask)
        found.append(dict(frame=n, kind=kind, score=round(max(p["score"] for p in e["parts"]), 1), tiles=int(mask.sum()), frames=[e["start"], e["end"] + 1],
                          box=[int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1],
                          tile=[int(t) for t in np.unravel_index(np.where(mask, score[n], -1).argmax(), mask.shape)][::-1]))
    return score, found


def merge(pops):
    """One finding per whole-picture event, and one per stretch of continuing activity."""
    out, last = [], {}
    for p in sorted(pops, key=lambda p: p["frame"]):
        old = last.get(p["kind"])
        if old and p["kind"] in ("jump", "burst", "activity") and p["frame"] - old["frames"][1] <= (15 if p["kind"] == "activity" else 0 if p["kind"] == "jump" else 3):
            old["times"] = old.get("times", 1) + 1
            old["box"] = [f(a, b) for f, a, b in zip((min, min, max, max), old["box"], p["box"])]
            old["frames"] = [min(old["frames"][0], p["frames"][0]), max(old["frames"][1], p["frames"][1])]
            if p["score"] > old["score"]:
                old.update({k: p[k] for k in ("frame", "score", "tile", "tiles")})
        else:
            out.append(p)
            last[p["kind"]] = p
    return out


def check_looks(looks, opt, whole):
    """Uniform frames, shader colours, and brightness / colour jumps of the whole picture."""
    found, cells, seen = [], np.array([l[0] for l in looks]), {}
    def once(n, kind, score, text):      # consecutive bad frames are one finding
        if kind in seen and seen[kind]["frames"][1] == n - 1:
            seen[kind]["frames"][1] = n
        else:
            seen[kind] = dict(frame=n, kind=kind, severity="FAIL", score=score, text=text, frames=[n, n])
            found.append(seen[kind])
    for n, (_, std, magenta, cyan) in enumerate(looks):
        if std < 4:
            once(n, "uniform", 10., f"nearly uniform picture, mean {cells[n].mean():.0f}")
        for name, area in (("magenta", magenta), ("cyan", cyan)):
            if area > opt.shader_area:
                once(n, f"shader-{name}", round(area * 1000, 1), f"{area:.1%} flat {name}")
    step = np.diff(cells, axis=0)
    count = len(step)
    if count < 3:
        return found
    jump = np.zeros((count, 3))
    for n in range(count):
        jump[n] = np.median(step[n] - np.median(step[nearby(n, count, 3)], 0), (0, 1))
    size = np.abs(jump).max(1)
    n = 0
    while n < count:
        if size[n] > opt.light:
            c = np.abs(jump[n]).argmax()
            mean = np.median(cells[..., c], (1, 2))
            up = mean[n + 1] - mean[n]
            later = mean[n + 2:n + 31] - mean[n]
            if n + 1 < count and jump[n + 1][c] * jump[n][c] < 0 and abs(later[0]) < .4 * abs(up):
                kind, sev, skip = "flicker", "FAIL", 1
            elif len(later) and np.abs(later / up).min() < .5:
                kind, sev, skip = "flash", "WARN", 10
            else:
                kind, sev, skip = "light-switch", "FAIL", 3
            if n not in whole:
                found.append(dict(frame=n, kind=kind, severity=sev, score=round(float(size[n]), 1), text=f"whole picture {jump[n][c]:+.1f} levels in channel {'RGB'[c]}"))
            n += skip
        n += 1
    return found


# ---------------------------------------------------------------- closer look and pictures

def classify(job):
    """Kind guess of one pop finding from frames n, n+1, n+2."""
    paths, v, v2, box, width = job
    f = [load(p, width) for p in paths]
    x0, y0, x1, y1 = (c * B for c in box)
    cut = lambda a: a[y0:y1, x0:x1]
    fresh, lost = cut(unexplained(f[0], f[1], v)), cut(unexplained(f[1], f[0], -v))
    strength = lambda a: float(np.clip(a - 10, 0, 70).mean())
    n, l = strength(fresh), strength(lost)
    if len(f) == 3 and strength(cut(np.maximum(unexplained(f[0], f[2], v + v2), unexplained(f[2], f[0], -v - v2)))) < .35 * max(n, l):
        return "flicker"
    g0, g1 = f[0] @ LUMA, f[1] @ LUMA
    changed = fresh > 10
    smooth = ndi.maximum_filter(g1, 3) - ndi.minimum_filter(g1, 3) < 10
    marks, parts = ndi.label(changed & cut((f[1].max(-1) < 60) & smooth))
    if parts and np.bincount(marks.ravel())[1:].max() > 100:
        return "hole"
    changed |= lost > 10
    dy, dx = np.rint(np.median(v[box[1]:box[3], box[0]:box[2]], (0, 1))).astype(int)
    old, now = cut(ndi.shift(f[0].astype(np.float32), (dy, dx, 0), order=0, mode="nearest"))[changed], cut(f[1].astype(np.float32))[changed]
    if len(old) > 40:
        # a shadow scales all changed pixels by a similar factor per channel, whatever their colour
        gain = np.log((now + 8) / (old + 8))
        if np.abs(np.median(gain, 0)).max() > .12 and gain.std(0).max() < .09:
            return "shadow"
    # a small thing too fast for the block matching: the same blob, same colour and size, vanished a little further away
    if changed.sum() < 500:
        ax0, ay0, ax1, ay1 = max(0, x0 - 48), max(0, y0 - 48), x1 + 48, y1 + 48
        for here, there, img, other in ((fresh, unexplained(f[1], f[0], -v), f[1], f[0]), (lost, unexplained(f[0], f[1], v), f[0], f[1])):
            mask = here > 25
            if not 4 <= mask.sum() <= 150:
                continue
            colour = np.median(cut(img)[mask].astype(np.float32), 0)
            twin = (there[ay0:ay1, ax0:ax1] > 25) & (np.abs(other[ay0:ay1, ax0:ax1] - colour).max(-1) < 25)
            marks, parts = ndi.label(twin, np.ones((3, 3)))
            at = ndi.center_of_mass(mask)
            for k in range(1, parts + 1):
                blob = marks == k
                cy, cx = ndi.center_of_mass(blob)
                if .4 < blob.sum() / mask.sum() < 2.5 and np.hypot(cy + ay0 - at[0] - y0, cx + ax0 - at[1] - x0) > 5:
                    return "mover"
    rows, cols = v.shape[:2]
    if box[2] <= 1 or box[3] <= 1 or box[0] >= cols - 1 or box[1] >= rows - 1:
        return "enter"
    return "appear" if l < .3 * n else "vanish" if n < .3 * l else "pop"


def strip(job):
    """Frames n-1, n, n+1 with the suspicious place outlined, below it that place at full resolution from n and n+1."""
    out, files, n, rect, text = job
    numbers, width = [k for k in (n - 1, n, n + 1) if k in files], 800
    full = {k: Image.open(files[k]).convert("RGB") for k in numbers}
    w, h = full[n].size
    height = round(width * h / w)
    canvas = Image.new("RGB", (3 * width, height + (600 if rect else 0) + 24), (20, 20, 20))
    for i, k in enumerate(numbers):
        small = full[k].resize((width, height), Image.BILINEAR)
        if rect:
            x, y, rw, rh = (c * width / w for c in rect)
            ImageDraw.Draw(small).rectangle((x - 2, y - 2, x + rw + 2, y + rh + 2), outline=(255, 0, 60), width=3)
        label(small, str(k), 28)
        canvas.paste(small, (i * width, 0))
    if rect:
        cw, ch = min(1190, w), min(590, h)
        cx = min(max(rect[0] + rect[2] // 2 - cw // 2, 0), w - cw)
        cy = min(max(rect[1] + rect[3] // 2 - ch // 2, 0), h - ch)
        for i, k in enumerate(k for k in (n, n + 1) if k in files):
            crop = full[k].crop((cx, cy, cx + cw, cy + ch))
            label(crop, f"{k}  1:1", 28)
            canvas.paste(crop, (i * 1210, height + 8))
    ImageDraw.Draw(canvas).text((6, canvas.height - 18), text, fill="white")
    canvas.save(out, quality=88)
    return str(out)


def plot(path, title, first, panels, marks):
    """Line plots over the frame number, one panel per series; marks = {frame: colour}."""
    w, h, left, top = 1600, 210, 70, 26
    img = Image.new("RGB", (w, h * len(panels) + 20), "white")
    draw = ImageDraw.Draw(img)
    for row, (name, y, limit) in enumerate(panels):
        y0, count = row * h + top, len(y)
        ph, high = h - top - 14, max(limit, float(np.max(y)) if limit < 0 else limit, 1e-3)
        px = lambda n: left + (w - left - 20) * n / max(1, count - 1)
        py = lambda val: y0 + ph * (1 - min(max(val, 0), high) / high)
        draw.text((left, y0 - 18), (title + "   " if row == 0 else "") + name, fill=(20, 20, 20))
        for t in np.linspace(0, high, 5):
            draw.line((left, py(t), w - 20, py(t)), fill=(225, 225, 225))
            draw.text((8, py(t) - 6), f"{t:.2f}", fill=(90, 90, 90))
        for n, colour in marks.items():
            draw.line((px(n), y0, px(n), y0 + ph), fill=colour)
        draw.line([(px(n), py(float(val))) for n, val in enumerate(y)], fill=(25, 90, 170), width=2)
    for n in range(0, count, max(1, count // 20 // 10 * 10 or 5)):
        draw.text((px(n) - 8, img.height - 18), str(first + n), fill=(90, 90, 90))
    img.save(path)


# ---------------------------------------------------------------- main

def parse():
    p = argparse.ArgumentParser(description="Quality check of a captured shot; see the docstring for the heuristics.")
    p.add_argument("shot", type=Path)
    p.add_argument("--out", type=Path, default=Path("qc_report"))
    p.add_argument("--fps", type=float, default=60)
    p.add_argument("--static", action="store_true", help="camera stands still: no motion is fine")
    p.add_argument("--ignore", default="", help="frame ranges whose findings are intended, e.g. 40-60,120")
    p.add_argument("--pop-warn", type=float, default=3, help="block score from which a pop is reported (3)")
    p.add_argument("--pop-fail", type=float, default=6, help="block score from which a pop fails the shot (6)")
    p.add_argument("--step-warn", type=float, default=.25, help="deviation of the step ratio from 1 (0.25)")
    p.add_argument("--step-fail", type=float, default=.5)
    p.add_argument("--min-step", type=float, default=.1, help="ignore motion errors below this, in px at 480 width (0.1)")
    p.add_argument("--light", type=float, default=2.5, help="whole-picture brightness/colour jump in 8-bit levels (2.5)")
    p.add_argument("--shader-area", type=float, default=.005, help="share of flat magenta/cyan (0.005)")
    p.add_argument("--strips", type=int, default=12, help="number of picture strips (12)")
    p.add_argument("--width", type=int, default=480, help="analysis width; 960 finds smaller pops, about 4x slower")
    p.add_argument("--jobs", type=int, default=os.cpu_count())
    return p.parse_args()


def main():
    opt, began = parse(), time.time()
    name, files = opt.shot.resolve().name, frames(opt.shot)
    opt.out.mkdir(parents=True, exist_ok=True)
    for old in opt.out.glob(f"{name}_*.jpg"):
        if old.stem[len(name) + 1:].isdigit():
            old.unlink()
    findings = []
    add = lambda check, items: findings.extend(dict(check=check, **i) for i in items)
    with Pool(opt.jobs) as pool:
        sizes = dict(zip(files, pool.map(readable, files.values(), chunksize=8)))
        bad = [n for n, s in sizes.items() if s is None]
        add("numbering", (dict(frame=n, kind="unreadable", severity="FAIL", score=10., text="broken JPG") for n in bad))
        files = {n: p for n, p in files.items() if n not in bad}
        if len(files) < 3:
            print(f"FAIL {name}: only {len(files)} readable frames")
            return 2
        keys = list(files)
        gaps = [(a, b) for a, b in zip(keys, keys[1:]) if b != a + 1]
        add("numbering", (dict(frame=a, kind="gap", severity="FAIL", score=10., text=f"frames {a + 1}..{b - 1} missing") for a, b in gaps))
        w, h = sizes[keys[0]]
        add("numbering", (dict(frame=n, kind="size", severity="FAIL", score=10., text=f"{sizes[n]} instead of {(w, h)}") for n in keys if sizes[n] != (w, h)))
        opt.scale = w / opt.width
        jobs = [(files[a], files[b], opt.width) for a, b in zip(keys, keys[1:])]
        rows = pool.map(transition, jobs, chunksize=max(1, min(8, len(jobs) // opt.jobs)))
        v, tex, new, gone, diff = (np.array([r[i] for r in rows]) for i in range(5))
        speed, ratio, spread, stutter = check_motion(v, tex, diff, opt)
        score, pops = check_pops(new, gone, v, tex, opt)
        skip = set()
        for part in filter(None, opt.ignore.split(",")):
            a, _, b = part.partition("-")
            skip.update(range(int(a), int(b or a) + 1))
        # everything below indexes transitions; turn them into frame numbers at the end
        todo = [p for p in pops if p["kind"] in (None, "activity")]
        kinds = pool.map(classify, [([files[k] for k in keys[p["frame"]:p["frame"] + 3]], v[p["frame"]], v[min(p["frame"] + 1, len(v) - 1)], p["box"], opt.width) for p in todo])
        for p, kind in zip(todo, kinds):
            p["kind"] = kind if kind == "hole" else p["kind"] or kind
        pops = merge(pops)
        jerks = {s["frame"] + d for s in stutter if s["severity"] == "FAIL" for d in (-1, 0, 1)}
        for p in pops:
            tame = p["kind"] in ("burst", "activity", "enter", "mover") or p["kind"] != "hole" and p["frame"] in jerks
            p["severity"] = "FAIL" if p["kind"] == "jump" or p["score"] >= opt.pop_fail and not tame else "WARN"
            side = B * opt.scale
            to_px = lambda b: [round(b[0] * side), round(b[1] * side), min(w, round(b[2] * side)) - round(b[0] * side), min(h, round(b[3] * side)) - round(b[1] * side)]
            x, y = p.pop("tile")
            p["tile"], p["rect"] = to_px((x, y, x + 1, y + 1)), to_px(p.pop("box"))
            p["frames"] = [keys[k] for k in p["frames"]]
        whole = {k for p in pops if p["kind"] in ("jump", "burst") for k in (p["frame"] - 1, p["frame"], p["frame"] + 1)}
        for s in stutter:
            if "frames" in s:
                s["frames"] = [keys[s["frames"][0]], keys[s["frames"][1] + 1]]
        add("stutter", (s for s in stutter if s["frame"] not in whole or s["kind"] in ("shake", "duplicate", "freeze")))
        add("pop", pops)
        add("broken", check_looks([look(load(files[keys[0]], opt.width))] + [r[5] for r in rows], opt, whole))
        for f in findings:
            if f["check"] == "broken" and "frames" in f:
                f["frames"] = [keys[k] for k in f["frames"]]
            if f["check"] != "numbering":
                f["frame"] = keys[f["frame"]]
        findings = [f for f in findings if f["frame"] not in skip and f["frame"] + 1 not in skip]
        still = np.median(speed) < .02 and diff.max() < .02
        if still and not opt.static:
            findings.append(dict(check="stutter", frame=keys[0], kind="still", severity="WARN", score=1., text="nothing moves at all; use --static if intended"))
        findings.sort(key=lambda f: (f["severity"] != "FAIL", -f["score"] * f.get("tiles", 1) ** .25))
        shown, strips = set(), []
        for f in findings:
            if f["frame"] in shown or f["frame"] not in files or len(strips) >= opt.strips or f["check"] == "numbering":
                continue
            shown.add(f["frame"])
            f["strip"] = str(opt.out / f"{name}_{f['frame']:05d}.jpg")
            strips.append((f["strip"], files, f["frame"], f.get("rect"), f"{name} {f['frame']}->{f['frame'] + 1}  {f['severity']} {f['kind']}  score {f['score']}"))
        pool.map(strip, strips, chunksize=1)

    status = "FAIL" if any(f["severity"] == "FAIL" for f in findings) else "WARN" if findings else "PASS"
    index = {k: i for i, k in enumerate(keys)}
    marks = {index[f["frame"]]: (240, 120, 120) if f["severity"] == "FAIL" else (245, 205, 120) for f in reversed(findings) if f["frame"] in index}
    plot(opt.out / f"{name}_motion.png", f"{name} {status}", keys[0], [
        ("camera speed (median block motion, px per frame at full resolution)", speed * opt.scale, -1),
        ("step ratio (1 = even; 0 = frozen; 2 = double step)", np.where(speed > opt.min_step, ratio, 1), 2),
        ("mean difference to the previous frame (8-bit levels)", diff, -1),
        ("highest pop score (capped at 20)", score.reshape(len(score), -1).max(1), 20)], marks)
    tally = {}
    for f in findings:
        tally.setdefault((f["severity"], f["kind"]), []).append(f["frame"])
    seconds = time.time() - began
    report = dict(shot=str(opt.shot), status=status, frames=len(keys), first=keys[0], last=keys[-1], duration=round(len(keys) / opt.fps, 3), size=[w, h],
                  seconds=round(seconds, 1), options={k: str(x) if isinstance(x, Path) else x for k, x in vars(opt).items()}, findings=findings,
                  series=dict(speed_px=np.round(speed * opt.scale, 3).tolist(), step_ratio=np.round(ratio, 3).tolist(), step_spread=np.round(spread, 3).tolist(),
                              difference=np.round(diff, 3).tolist(), pop_score=np.round(score.reshape(len(score), -1).max(1), 2).tolist()))
    (opt.out / f"{name}.json").write_text(json.dumps(report, indent=1, default=float))
    brief = "; ".join(f"{sev} {kind} x{len(at)} @{','.join(map(str, sorted(at)[:6]))}{'...' if len(at) > 6 else ''}" for (sev, kind), at in sorted(tally.items()))
    print(f"{status} {name}: {len(keys)} frames, {len(keys) / opt.fps:.2f} s, {w}x{h}{' | ' + brief if brief else ''} [{seconds:.1f} s]")
    return {"PASS": 0, "WARN": 1, "FAIL": 2}[status]


if __name__ == "__main__":
    sys.exit(main())
