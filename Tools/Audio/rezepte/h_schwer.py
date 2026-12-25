"""Planet Harvest · sound recipes: helpers of the heavy vehicles (group `schwer`).

Loops here are periodic by construction instead of being cross-faded: every event that rings past the end of the loop is
laid over its start (`put(…, loop=True)`), every tone holds a whole number of periods (`tone`, `snap`), and filters and
rooms run over three copies of the loop of which the middle one is kept (`cyc`). So nothing at the seam can be heard.

Levels: `la` sets a layer by how loud it is heard (A-weighted), `lr` by its energy. Bass layers go by `lr`, else the
A curve would ask for far too much of them.
"""
from au_core import *

BREAK = "rubberduck_break/bfh1_%s.ogg"
THINGS = "rubberduck_100a/%s.ogg"
MORE = "rubberduck_100b/sfx100v2_%s.ogg"


# ------------------------------------------------------------------ levels and loops


def la(x, level):
    """Layer at this heard loudness (dB)."""
    return x * db(level - loudness(x))


def lr(x, level):
    """Layer at this RMS level (dB)."""
    return x * db(level - rms_db(x))


def cyc(x, work):
    """`work` applied to a loop as if it had always been running (filters, rooms, limiters)."""
    n = len(x)
    return work(np.concatenate([x, x, x]))[n:2 * n]


def cyc_sweep(x, kind, hertz, q=0.71, steps=16):
    """A moving filter on a loop; `hertz` = one value per sample of the loop."""
    curve = np.interp(np.arange(len(x)), np.linspace(0, len(x) - 1, len(hertz)), hertz) if len(hertz) != len(x) else hertz
    return cyc(x, lambda y: sweep(y, kind, np.tile(curve, 3), q, steps))


def put(out, x, at, level=1.0, loop=True):
    """Adds x at `at` seconds. In a loop, what reaches past the end goes on at the start; else it is cut off."""
    n = len(out)
    start = int(round(at * SR))
    if not loop:
        if start < n:
            k = min(len(x), n - start)
            out[start:start + k] += x[:k] * level
        return
    start %= n
    done = 0
    while done < len(x):
        k = min(len(x) - done, n - start)
        out[start:start + k] += x[done:done + k] * level
        done, start = done + k, 0


def drift(seconds, rnd, speed=4, loop=True):
    """A slowly wandering value, -1 … 1, periodic over the loop; `speed` = the fastest wave in it, per loop."""
    t = np.linspace(0, 1, n_of(seconds), endpoint=False) * (1.0 if loop else 0.83)
    out = np.zeros(len(t))
    for k in range(1, speed + 1):
        out += np.sin(2 * np.pi * (k * t + rnd.random())) * rnd.uniform(0.5, 1.0) / k ** 0.6
    return out / np.abs(out).max()


def whole(freq):
    """A frequency curve of a loop, corrected by a hair so that it holds a whole number of periods."""
    cycles = np.sum(freq) / SR
    return freq * max(1, round(cycles)) / cycles


def tone(freq, amounts, rnd=None):
    """Harmonics on a frequency curve (Hz per sample): amounts[k] = level of harmonic k + 1, number or curve."""
    phase = 2 * np.pi * np.concatenate([[0.0], np.cumsum(freq[:-1])]) / SR
    out = np.zeros(len(freq))
    for k, amount in enumerate(amounts):
        if np.isscalar(amount) and amount == 0:
            continue
        start = rnd.uniform(0, 2 * np.pi) if rnd is not None else 0.0
        out += amount * np.where(freq * (k + 1) < SR * 0.42, np.sin(phase * (k + 1) + start), 0.0)
    return out


def flat(seconds, value):
    return np.full(n_of(seconds), float(value))


def hiss(seconds, rnd, points):
    """Noise with a drawn spectrum, which keeps falling (18 dB an octave) above the last point. It is periodic over its
    length, so it loops as it is."""
    last, level = points[-1]
    return shaped_noise(seconds, rnd, list(points) + [(last * 4, level - 36)])


def finish_loop(x, rnd, room=0.12, seconds=0.9, bright=0.35, push=1.2, ceiling=-3.0):
    """The end of every loop recipe: a little room, soft saturation, peaks held."""
    x = normalize(x, -4)
    if room:
        answer = impulse(rnd, seconds, bright, 0.4, 1.6)
        wet = np.zeros(len(x))
        put(wet, convolve(x, answer), 0.014)
        x = x * (1 - room * 0.4) + wet * room * 2.0
    x = drive(normalize(x, -3), push) if push else x
    x = normalize(x, 0)
    return cyc(x, lambda y: limit(y, ceiling, 0.004, 0.09)) if ceiling is not None else x


def finish_shot(x, rnd, room=0.18, seconds=1.1, bright=0.35, push=1.5, ceiling=-4.0, end=None, out=0.25):
    """The end of every single sound: room, saturation, peaks held, and a clean way out at `end` seconds."""
    x = normalize(x, -4)
    if room:
        x = reverb(x, rnd, seconds, room, bright, 0.014, 0.4, 1.6)
    x = limit(normalize(drive(normalize(x, -2), push), 0), ceiling, 0.004, 0.1)
    if end is not None:
        x = fit(x, end)
    return fade(x, 0, out)


# ------------------------------------------------------------------ recordings as material


def take(path, floor=-42.0):
    """A recording, trimmed and at a common level."""
    return normalize(trim(source(path), floor), -3)


def at_once(x, under=-9.0):
    """A recording cut so that it begins with its first hard blow, not with what leads up to it."""
    level = np.abs(x)
    first = int(np.argmax(level > level.max() * db(under)))
    return fade(x[max(first - n_of(0.0015), 0):], 0.001, 0)


def rocks():
    """Rock breaking and falling, the material of every grinding bed."""
    names = ("rock_breaking_01", "rock_falling_01", "rock_falling_02", "falling_04", "falling_05", "breaking_01", "breaking_03")
    cave = take("oga_cave_in/cave_in_-_starninjas.ogg", -30)
    return [cave, cave, cave] + [take(BREAK % name) for name in names]


def gravel(material, seconds, rnd, grain=0.14, density=30.0, low=-12.0, high=-4.0, flow=None, loop=True, uneven=0.6, bite=0.15):
    """A bed of broken pieces: short cuts of the recordings, `density` a second, played `low` … `high` semitones lower or
    higher, each with a quick start and a slower end. `flow` (0 … 1 per sample) thins them out over time; `uneven`
    spreads their loudness; `bite` = how much of a piece is its attack."""
    out = np.zeros(n_of(seconds))
    for _ in range(int(seconds * density)):
        at = rnd.random()
        chance = rnd.random()
        x = material[rnd.integers(len(material))]
        ratio = 2 ** (rnd.uniform(low, high) / 12)
        size = min(int(grain * rnd.uniform(0.6, 1.7) * SR), int((len(x) - 4) / ratio))
        need = int(size * ratio) + 2
        if flow is not None and chance > flow[int(at * (len(flow) - 1))]:
            continue
        typical = np.sqrt(np.mean(x ** 2))
        for _ in range(8):
            start = rnd.integers(0, max(len(x) - need, 1))
            piece = x[start:start + need]
            power = np.sqrt(np.mean(piece ** 2))
            if power > 0.35 * typical:
                break
        u = np.linspace(0, 1, size)
        window = np.minimum(u / bite, 1.0) ** 1.2 * np.minimum((1 - u) / (1 - bite), 1.0) ** 1.6
        piece = np.interp(np.arange(size) * ratio, np.arange(len(piece)), piece) * window
        put(out, piece / max(power, 0.6 * typical), at * seconds, 0.1 * np.exp(rnd.normal(0, uneven)), loop)   # quiet passages stay quiet
    soft = lambda y: lowpass(y, 6500)
    return cyc(out, soft) if loop else soft(out)


def struck(modes, rnd, seconds=0.6, hard=0.004, spread=0.02, colour=(300, 6000)):
    """Something struck: the modes [(hertz, half-life, level)] rung by a short noise burst of `hard` seconds, whose
    spectrum (`colour`) says how hard the hammer is."""
    blow = noise(hard * 3, rnd) * decay(hard * 3, hard * 0.4)
    blow = lowpass(blow, colour[1])
    ring_ = [(hertz * (1 + rnd.uniform(-spread, spread)), half, level) for hertz, half, level in modes]
    return normalize(modal(seconds, ring_, blow), -3)


def thud(rnd, hertz=60.0, seconds=0.5, drop=1.7, half=0.06, dirt=0.35):
    """The weight of a big thing landing: a low tone falling into place, and the dull noise of the ground under it."""
    f = hertz * (1 + (drop - 1) * np.exp(-times(seconds) / 0.018))
    body = np.sin(2 * np.pi * np.cumsum(f) / SR) * decay(seconds, half)
    second = np.sin(2 * np.pi * np.cumsum(f * 2.31) / SR) * decay(seconds, half * 0.5) * 0.45
    ground = hiss(seconds, rnd, [(40, -8), (120, 0), (400, -4), (1200, -16), (4000, -34)]) * decay(seconds, half * 0.45) * 3
    return fade(body + second + ground * dirt, 0.001, 0.05)


STEEL = [(74, 0.09, 0.9), (127, 0.08, 1.0), (203, 0.075, 0.9), (318, 0.06, 0.8), (467, 0.05, 0.6), (731, 0.035, 0.45),
         (1130, 0.022, 0.3), (1720, 0.014, 0.18)]


def clunk(rnd, size=1.0, seconds=0.7, ring_=1.0, hits=("slam_03", "slam_06", "door_close_03")):
    """Heavy steel meeting heavy steel: recorded slam (lowered), the part's own ring, the weight behind it."""
    x = take(THINGS % hits[rnd.integers(len(hits))])
    recorded = pitch(x, -5 * size + rnd.uniform(-1, 1))
    body = struck([(h / size, half * ring_ * size, level) for h, half, level in STEEL], rnd, seconds, 0.006, 0.03, (100, 3500))
    return fit(mix((la(recorded, -13), 0), (la(body, -16), 0), (lr(thud(rnd, 62 / size, seconds), -25), 0)), seconds)


def clack(rnd, hertz=900.0, seconds=0.3):
    """A small hard part snapping into place: latch, pin, relay."""
    part = struck([(hertz * r, half, level) for r, half, level in
                   ((0.42, 0.02, 0.7), (1.0, 0.018, 1.0), (1.63, 0.012, 0.6), (2.71, 0.008, 0.4), (4.1, 0.005, 0.2))], rnd, seconds, 0.002)
    x = take(THINGS % ("switch_01", "switch_02")[rnd.integers(2)])
    return fit(mix((part, 0), (pitch(x, -4), -5)), seconds)


# ------------------------------------------------------------------ the diesel of the giant borer


def _cylinders(count, rnd, uneven):
    """Strength of each cylinder: the governor's sag once per engine cycle, and what wear made of every single one."""
    return 1 - uneven * (0.55 * (0.5 - 0.5 * np.cos(2 * np.pi * np.arange(count) / count)) + 0.45 * rnd.random(count))


def firing_order(seconds, rate, cylinders, rnd, uneven=0.3):
    """Times and strengths of every ignition of a loop. Each cylinder has its own strength and its own small delay, which
    repeat with every engine cycle: that is the lope of a big engine ticking over. On top, no two bangs are quite equal."""
    count = int(round(seconds * rate))
    own = _cylinders(cylinders, rnd, uneven)
    late = rnd.uniform(-0.06, 0.06, cylinders) / rate
    k = np.arange(count)
    return k / rate + late[k % cylinders] + 0.004, own[k % cylinders] * rnd.uniform(0.88, 1.08, count)


def firing_curve(rate, cylinders, rnd, uneven=0.3):
    """The same for an engine whose speed changes: `rate` = ignitions per second, one value per sample."""
    turned = np.cumsum(rate) / SR
    k = np.arange(1, int(turned[-1]) + 1)
    own = _cylinders(cylinders, rnd, uneven)
    return np.searchsorted(turned, k) / SR, own[k % cylinders] * rnd.uniform(0.85, 1.1, len(k))


def diesel(seconds, at, strength, rnd, load=0.2, loop=True):
    """A huge slow diesel, one ignition at a time: the pressure pulse in a tall exhaust stack (a pipe closed at one end:
    odd harmonics of 43 Hz, two banks with pipes of different length), the gas rushing after it, the knock of the
    combustion in the block, and the valve gear ticking between two ignitions. `load` 0 … 1: harder and brighter."""
    def stack(length):
        modes = [(43 * length * k, 0.024 * (1 - 0.35 * load) / k ** 0.35, level) for k, level in
                 ((1, 0.42), (3, 0.9), (5, 1.0), (7, 0.9), (9, 0.75), (11, 0.6 + 0.15 * load), (13, 0.45 + 0.2 * load),
                  (17, 0.32 + 0.2 * load), (23, 0.2 + 0.2 * load), (31, 0.1 + 0.15 * load))]
        puff = np.sin(np.pi * np.linspace(0, 1, n_of(0.004))) + 1.2 * lowpass(noise(0.004, rnd), 2600)
        return fade(modal(0.3, modes, puff), 0.0008, 0.05)
    pipes = [[normalize(stack(length), 0) for _ in range(4)] for length in (1.0, 1.09)]
    gone = 0.09 * (1 - 0.4 * load)
    gas = [normalize(hiss(gone, rnd, [(80, -14), (260, -2), (700, 0), (1800, -8), (5000, -24)]) * adsr(gone, 0.003, gone * 0.94, 0, 0.01, 3.0), 0)
           for _ in range(6)]
    block = [struck([(610, 0.006, 0.8), (1120, 0.005, 1.0), (1740, 0.0045, 0.8), (2580, 0.003, 0.55), (3500, 0.002, 0.3)],
                    rnd, 0.06, 0.003, 0.05) for _ in range(8)]
    valve = [struck([(1900, 0.004, 0.7), (3100, 0.003, 1.0), (4600, 0.002, 0.5)], rnd, 0.03, 0.001, 0.08) for _ in range(6)]
    pipe, rush, knock, tick = (np.zeros(n_of(seconds)) for _ in range(4))
    for k, (when, hard) in enumerate(zip(at, strength)):
        put(pipe, pipes[k % 2][rnd.integers(4)], when, hard, loop)
        put(rush, gas[rnd.integers(6)], when + 0.003, hard * rnd.uniform(0.7, 1.2), loop)
        put(knock, block[rnd.integers(8)], when, hard ** 2 * rnd.uniform(0.5, 1.2), loop)
        gap = (at[(k + 1) % len(at)] - when) % seconds if len(at) > 1 else 0.05
        put(tick, valve[rnd.integers(6)], when + 0.47 * gap, rnd.uniform(0.4, 1.0), loop)
    return pipe * 0.5 + rush * (0.24 + 0.25 * load) + knock * (0.34 + 0.2 * load) + tick * 0.09


def whistle(freq, rnd, breath=0.5):
    """Turbocharger: a thin tone with the air around it; freq = Hz per sample."""
    body = tone(freq, [1.0, 0.12], rnd)
    air = noise(len(freq) / SR, rnd)[:len(freq)]
    side = tone(freq * 1.0, [1.0], rnd) * lowpass(air, 60) * 9
    return body * 0.6 + side * breath


# ------------------------------------------------------------------ running gear


CLANKS = (BREAK % "metal_hit_02", BREAK % "metal_hit_04", BREAK % "metal_hit_05", THINGS % "metal_05", THINGS % "metal_10", THINGS % "metal_07")


def crawler_track(seconds, links, rnd, lower=-7.0, weight=58.0, sides=2, ground=0.5):
    """Crawler track of a giant: link after link is laid down (a clank of the plate, the thud of its load, stones crushed
    under it), the sprocket takes the next pin half a link later. Two tracks, never quite in step. Seamless."""
    metal = [highpass(pitch(take(name), lower), 230) for name in CLANKS]
    out, low, stones = (np.zeros(n_of(seconds)) for _ in range(3))
    step = seconds / links
    stone = rocks()
    for side in range(sides):
        shift, soft = side * 0.39 * step, 1.0 - 0.3 * side
        for k in range(links):
            at = k * step + shift + rnd.uniform(-0.05, 0.05) * step
            plate = metal[(k * (2 + side) + side) % len(metal)]
            put(out, la(fade(cut(plate, 0, 0.32), 0, 0.24), -15), at, soft * rnd.uniform(0.6, 1.0))
            put(out, la(struck([(h, k * 0.6, a) for h, k, a in STEEL], rnd, 0.4, 0.005, 0.05, (100, 4000)), -18), at, soft * rnd.uniform(0.5, 1.0))
            put(out, la(clack(rnd, 520 + 90 * side + rnd.uniform(-40, 40)), -25), at + 0.52 * step, soft * rnd.uniform(0.6, 1.0))
            put(low, thud(rnd, weight * (1 + 0.12 * side), 0.45, 1.5, 0.055), at + 0.012, soft * rnd.uniform(0.7, 1.0))
            crush = gravel(stone, 0.34, rnd, 0.07, 60, -9, -1, flow=np.linspace(1, 0.1, 50), loop=False)
            put(stones, crush, at + 0.01, soft)
    return mix((la(out, -18), 0), (lr(low, -24), 0), (la(stones, -24 + 12 * (ground - 0.5)), 0))


def groan(rate, rnd, body, loop=True, rough=0.35):
    """Steel under load, sticking and slipping: a train of small slips (`rate` per second, a curve) shaking the beams
    (`body` = [(hertz, q, level)]). The slips are irregular, so it groans instead of humming."""
    n = len(rate)
    seconds = n / SR
    shaky = rate * (1 + 0.05 * drift(seconds, rnd, 23, loop))
    shaky = whole(shaky) if loop else shaky
    slips = osc(shaky, seconds, "saw")[:n]
    grit = hiss(seconds, rnd, [(100, -6), (600, 0), (2500, -6), (8000, -24)])[:n]
    slips = slips * (1 + rough * drift(seconds, rnd, 37, loop)) + grit * np.clip(slips, 0, 1) ** 3 * 5 * rough
    run = (lambda x, f: cyc(x, f)) if loop else (lambda x, f: f(x))
    return sum(run(slips, lambda y, h=hertz, k=q: bandpass(y, h, k)) * level for hertz, q, level in body)


BEAM = [(118, 5, 0.35), (205, 6, 0.8), (322, 7, 1.0), (505, 7, 1.0), (790, 8, 0.8), (1210, 8, 0.5), (1850, 7, 0.25)]


def hydraulics(freq, load, rnd, loop=False):
    """Gear pump and oil: the teeth's whine (freq = curve) growing with the load, and the oil rushing through the valve."""
    n = len(freq)
    seconds = n / SR
    whine = tone(freq, [0.8, 1.0, 0.42, 0.3, 0.12, 0.1, 0.04], rnd) * (0.35 + 0.65 * load)
    flutter = 1 + 0.12 * np.sin(2 * np.pi * np.cumsum(freq / 9.0) / SR)
    oil = hiss(seconds, rnd, [(150, -18), (500, -6), (1300, 0), (3000, -5), (7000, -20)])[:n] * load
    low = hiss(seconds, rnd, [(50, -6), (110, 0), (300, -8), (900, -26)])[:n] * load
    return whine * flutter * 0.5 + oil * 0.55 + low * 0.7


# ------------------------------------------------------------------ alien glass


BOWL = (1.0, 2.32, 4.25, 6.63, 9.38)                 # a glass bowl's modes: not harmonic, that is what sounds like glass


def crystal(hertz, seconds, rnd, half=0.35, levels=(1.0, 0.7, 0.45, 0.22, 0.1), hard=0.0015, beat=1.5):
    """A crystal struck: the modes of a bowl, each one split in two that beat (nothing grown is perfectly round)."""
    modes = []
    for ratio, level in zip(BOWL, levels):
        f, h = hertz * ratio, half / ratio ** 0.75
        modes += [(f, h, level * 0.6), (f + beat * rnd.uniform(0.6, 1.4) * ratio ** 0.5, h * 0.9, level * 0.5)]
    return struck(modes, rnd, seconds, hard, 0.004, (300, 9000))


def bowed(hertz, seconds, rnd, levels=(1.0, 0.6, 0.35, 0.16, 0.06), sway=0.35, beats=2, air=0.25):
    """A crystal kept singing (as if rubbed): each mode a pair of tones a few beats per loop apart, slowly swelling, with
    breath around it. Periodic over `seconds`."""
    t = times(seconds)
    out = np.zeros(len(t))
    breath = noise(seconds, rnd)
    breath = cyc(breath, lambda y: lowpass(y, 14)) * 14
    for k, (ratio, level) in enumerate(zip(BOWL, levels)):
        f = snap(hertz * ratio, seconds)
        apart = (beats + k) / seconds
        swell = 1 - sway + sway * drift(seconds, rnd, 3)
        a, b = rnd.uniform(0, 2 * np.pi, 2)
        pair = np.sin(2 * np.pi * f * t + a) + 0.7 * np.sin(2 * np.pi * (f + apart) * t + b)
        out += level * pair * swell * (1 + air * breath)
    return out


# ------------------------------------------------------------------ the Leviathan's throat


def throat(rate, opened, rnd, loop=True, breath=0.3, size=1.0, rough=0.5):
    """The voice of something vast: folds beating slowly (`rate` per second, so slow that single beats are felt), a
    chest and a long throat above them whose resonances rise as it opens (`opened` 0 … 1, a curve), breath on top."""
    n = len(rate)
    seconds = n / SR
    shaky = rate * (1 + 0.035 * drift(seconds, rnd, 19, loop))
    shaky = whole(shaky) if loop else shaky
    phase = np.concatenate([[0.0], np.cumsum(shaky[:-1])]) / SR
    beat = phase % 1.0
    uneven = 1 + rough * 0.5 * np.sin(np.pi * 2 * phase / 2 + 0.6) * (1 if not loop or round(phase[-1]) % 2 == 0 else 0)
    folds = np.where(beat < 0.26, np.sin(np.pi / 2 * beat / 0.26) ** 2,
                     np.where(beat < 0.31, np.cos(np.pi / 2 * (beat - 0.26) / 0.05), 0.0)) - 0.16      # opens slowly, claps shut
    folds = folds * uneven
    edge = np.gradient(folds) * SR / 1500
    air = hiss(seconds, rnd, [(80, -10), (300, 0), (1200, -4), (4000, -18), (9000, -36)])[:n]
    air = air * (0.25 + np.clip(folds + 0.16, 0, 1) * 1.3) * breath * 2.6
    source_ = folds * 0.7 + edge * 0.8 + air
    out = np.zeros(n)
    for low, high, q, level in ((70, 105, 2.0, 0.3), (165, 290, 3.0, 0.8), (340, 640, 3.6, 1.2), (740, 1250, 4.0, 1.0), (1500, 2300, 4.0, 0.6)):
        curve = low * (high / low) ** opened / size
        moved = cyc_sweep(source_, "band", curve, q) if loop else sweep(source_, "band", curve, q, 16)
        out += moved * level
    return out
