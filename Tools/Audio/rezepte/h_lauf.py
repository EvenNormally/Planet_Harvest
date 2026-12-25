"""Planet Harvest · helpers of the group `lauf` (running tools).

The loops here are closed by construction instead of by a cross-fade: every layer is periodic in the length of the loop.
Tones make a whole number of turns, noise is filtered as a circle (spectrum of exactly the loop's length), events that run
over the end come back in at the start, slow movements are sums of whole waves. So a loop has no place where it "begins".

A machine is a function of its speed over time. Start, loop and stop call the same function with another speed curve,
which is why a start arrives exactly at the pitch and colour its loop has.
"""
from au_core import *

# ------------------------------------------------------------------ circular filters


def around(x, response):
    """Applies response(f) on the circle: what rings over the end continues at the start."""
    f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(np.fft.rfft(x) * response(f), len(x))


def curve(points):
    """Drawn magnitude curve [(hertz, decibel), …] as a response, straight on a log axis."""
    hz = np.log([max(p[0], 1.0) for p in points])
    return lambda f: db(np.interp(np.log(np.maximum(f, 1.0)), hz, [p[1] for p in points]))


def band(x, hertz, q=1.0):
    return around(x, lambda f: (s := 1j * f / hertz, (s / q) / (s * s + s / q + 1))[1])


def low(x, hertz, order=2):
    return around(x, lambda f: 1 / np.sqrt(1 + (f / hertz) ** (2 * order)))


def high(x, hertz, order=2):
    return around(x, lambda f: (f / hertz) ** order / np.sqrt(1 + (f / hertz) ** (2 * order)))


def resonances(modes, floor=0.0):
    """Response of a body: modes = [(hertz, q, level)], `floor` = what passes without resonating."""
    def response(f):
        out = np.full(len(f), complex(floor))
        for hertz, q, level in modes:
            s = 1j * f / hertz
            out = out + level * (s / q) / (s * s + s / q + 1)
        return out
    return response


def tube(hertz, feedback=0.7, dull=4000.0):
    """Response of a hose: resonances at `hertz` and every multiple, damped towards the top."""
    def response(f):
        g = feedback / np.sqrt(1 + (f / dull) ** 2)
        return (1 - feedback) / (1 - g * np.exp(-2j * np.pi * f / hertz))
    return response


def ringed(work, x):
    """Runs a tool that is not circular (limit, compress …) on three rounds of the loop and keeps the middle one."""
    return work(np.concatenate([x, x, x]))[len(x):2 * len(x)]


def unit(x):
    """RMS 1, so that the gains in a recipe say how loud the layers are against each other."""
    return x / max(np.sqrt(np.mean(x ** 2)), 1e-12)


# ------------------------------------------------------------------ movement


def wander(seconds, rnd, fastest, slowest=0.0, tilt=0.5):
    """Slow random movement (RMS 1, mean 0) made of whole waves up to `fastest` Hz: closes in a loop."""
    n = n_of(seconds)
    spectrum = np.zeros(n // 2 + 1, dtype=complex)
    top = max(1, int(fastest * seconds))
    k = np.arange(max(1, int(np.ceil(slowest * seconds))), top + 1)
    spectrum[k] = np.exp(2j * np.pi * rnd.random(len(k))) * rnd.uniform(0.5, 1.0, len(k)) / k ** tilt
    return unit(np.fft.irfft(spectrum, n))


def turns(rate):
    """Rotation angle in turns for a rate (Hz, one value per sample)."""
    return np.concatenate([[0.0], np.cumsum(rate[:-1])]) / SR


def steady(hertz, seconds, rnd=None, sway=0.0, fastest=6.0):
    """Rate of a machine running evenly: a whole number of turns in the loop, with a little sway (share) if asked."""
    rate = np.full(n_of(seconds), snap(hertz, seconds))
    return rate if not sway else rate * (1 + sway * wander(seconds, rnd, fastest))


def orders(angle, amounts, rnd):
    """Sound of something turning: amounts = {order: level}; order 6 = six times per turn. Phases are random."""
    out = np.zeros(len(angle))
    for order, level in amounts.items():
        if level:
            out += level * np.sin(2 * np.pi * (order * angle + rnd.random()))
    return out


def pulse(angle, sharp=3.0):
    """One soft bump per turn, 0 … 1; higher `sharp` = narrower."""
    return (0.5 + 0.5 * np.cos(2 * np.pi * angle)) ** sharp


def endless_rise(seconds, rnd, lowest, ratio, voices, centre, width=1.1, side=None):
    """Tones that rise for ever (Risset): each climbs by `ratio` in one round and arrives where the next one started,
    in pitch, level and phase. Loudest around `centre`, silent at both ends (width in octaves)."""
    t = times(seconds)
    grow = np.log(ratio) / seconds
    out, start = np.zeros(len(t)), rnd.random()
    for k in range(voices):
        f0 = lowest * ratio ** k
        cycles = f0 * (np.exp(grow * t) - 1) / grow
        f = f0 * np.exp(grow * t)
        level = np.exp(-(np.log2(f / centre) / width) ** 2)
        angle = 2 * np.pi * (start + cycles)
        out += level * (np.sin(angle) if side is None else np.sin(angle + side * np.sin(2 * angle)))
        start += f0 * (ratio - 1) / grow
    return unit(out)


# ------------------------------------------------------------------ noise that follows a speed


def flow(speed, rnd, points, power=2.5, fixed=None, steps=9):
    """Air driven by a machine: the drawn spectrum moves with the speed (1 = as drawn), the level grows with
    speed ** power; `fixed` is a response that stays where it is (a hose, a housing)."""
    n = len(speed)
    spectrum = np.fft.rfft(rnd.standard_normal(n))
    f = np.fft.rfftfreq(n, 1 / SR)
    shape = curve(points)
    still = fixed(f) if fixed else 1.0
    reference = np.sqrt(np.mean(np.fft.irfft(spectrum * shape(f) * still, n) ** 2))
    s = np.clip(speed, 0.05, 2.0)
    least, most = s.min(), s.max()
    if most / least < 1.02:
        return np.fft.irfft(spectrum * shape(f) * still, n) / reference * s ** power
    grid = np.geomspace(least, most, steps)
    place = np.log(s / least) / np.log(most / least) * (steps - 1)
    out = np.zeros(n)
    for k, g in enumerate(grid):
        weight = np.clip(1 - np.abs(place - k), 0, 1)
        if weight.any():
            out += np.sqrt(weight) * np.fft.irfft(spectrum * shape(f / g) * still, n)
    return out / reference * s ** power


# ------------------------------------------------------------------ events


def pieces(paths, longest=0.12, floor=-24.0, gap=0.03):
    """Cuts recordings into their single hits (peak 1, clean ends): the grains every debris layer is made of."""
    found = []
    for path in paths:
        x = trim(source(path), -40)
        k = int(0.002 * SR)
        level = np.abs(x[:len(x) // k * k]).reshape(-1, k).max(axis=1)
        top, last = level.max(), -10 ** 6
        at = []
        for i in range(len(level)):
            before = level[max(0, i - 5):i].max() if i else 0.0
            if level[i] > top * db(floor) and level[i] > 2.2 * before and (i - last) * k > gap * SR:
                at.append(max(0, i * k - int(0.001 * SR)))
                last = i
        for a, b in zip(at, at[1:] + [len(x)]):
            piece = x[a: min(b, a + int(longest * SR))]
            if len(piece) < int(0.012 * SR):
                continue
            piece = fade(piece, 0.0008, min(0.03, len(piece) / SR * 0.4))
            found.append(piece / np.abs(piece).max())
    return found


def when(seconds, rnd, rate, density=None):
    """Moments of `rate` events per second, evenly random or following a density curve (one value per sample)."""
    count = max(1, int(round(rate * seconds)))
    if density is None:
        # One per slot, anywhere in it: random, but without the holes and heaps of pure chance.
        return (np.arange(count) + rnd.random(count)) / count * seconds
    heap = np.cumsum(np.maximum(density, 0))
    return np.interp((np.arange(count) + rnd.random(count)) / count * heap[-1], heap, np.arange(len(heap))) / SR


def place(out, piece, at, closed):
    """Adds a piece at sample `at`; in a closed loop what runs over the end comes in again at the start."""
    n = len(out)
    if closed:
        index = (at + np.arange(len(piece))) % n
        np.add.at(out, index, piece)
    elif at < n:
        piece = piece[:n - at]
        out[at:at + len(piece)] += piece


def scatter(seconds, rnd, clips, rate, semitones=(-4, 4), levels=(-18, 0), density=None, closed=True, bounces=(1, 1),
            hop=(0.018, 0.045), loss=-5.0):
    """Throws clips into time: random clip, pitch and level per event; `bounces` = contacts of one object in a row,
    `hop` seconds apart, each `loss` dB quieter."""
    out = np.zeros(n_of(seconds))
    for moment in when(seconds, rnd, rate, density):
        clip = clips[rnd.integers(len(clips))]
        shift, level = rnd.uniform(*semitones), rnd.uniform(*levels)
        for b in range(rnd.integers(bounces[0], bounces[1] + 1)):
            piece = resample(clip, 2 ** ((shift + rnd.uniform(-1, 1)) / 12)) * db(level + b * loss)
            place(out, piece, int(moment * SR), closed)
            moment += rnd.uniform(*hop)
    return out


def train(angle, rnd, uneven=0.5, closed=True):
    """One impulse whenever `angle` completes a turn, each of another size (uneven 0 = all alike). Convolve it with
    what a single contact sounds like."""
    n = len(angle)
    whole = np.floor(angle).astype(int)
    hit = np.nonzero(np.diff(whole, prepend=whole[0] - 1 if closed else whole[0]) > 0)[0]
    out = np.zeros(n)
    out[hit] = (1 - uneven) + uneven * rnd.exponential(1.0, len(hit))
    return out


def struck(impulses, answer):
    """Every impulse sounds like `answer`; closed on the circle."""
    n = len(impulses)
    if len(answer) > n:
        answer = answer[:n]
    return np.fft.irfft(np.fft.rfft(impulses) * np.fft.rfft(answer, n), n)


def crackle(seconds, rnd, rate, density=None, hz=(1200, 5200), ring=(0.0006, 0.0025), closed=True, heavy=2.2):
    """Electric crackle: tiny damped wavelets of random pitch, mostly small, some large."""
    out = np.zeros(n_of(seconds))
    for moment in when(seconds, rnd, rate, density):
        f, life = np.exp(rnd.uniform(np.log(hz[0]), np.log(hz[1]))), rnd.uniform(*ring)
        t = np.arange(int(life * 9 * SR)) / SR
        wavelet = np.sin(2 * np.pi * f * t + rnd.uniform(0, 6.28)) * 0.5 ** (t / life) * np.minimum(t / 0.0001, 1)
        wavelet += 0.5 * rnd.standard_normal(len(t)) * 0.5 ** (t / (life * 0.5))
        place(out, wavelet * rnd.choice([-1, 1]) * rnd.random() ** heavy, int(moment * SR), closed)
    return out


# ------------------------------------------------------------------ ends


def hand_over(x, seconds):
    """The last `seconds` of a start sound: it leaves on its own (-3 dB after 0.22 of them, -10 dB after 0.4) while the
    game fades the loop in. Played without a loop (the key only tapped) it is a clean ending."""
    k = min(int(seconds * SR), len(x))
    out = x.copy()
    out[-k:] *= db(-80 * np.linspace(0, 1, k) ** 2.2)
    return out
