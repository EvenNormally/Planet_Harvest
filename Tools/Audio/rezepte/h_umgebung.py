"""Planet Harvest · helpers for the ambience beds (r_umgebung): everything here is circular.

A bed is a loop of L seconds. Instead of blending an end into a start, every layer is built on a ring: noise comes out of
a spectrum (periodic by itself), envelopes are sums of whole cycles of the loop, filters and rooms are applied on the
spectrum of exactly the loop, and an event that runs over the end goes on at the start. So there is no seam to hide.
Stereo is middle + sides (never one side against the other), narrower towards the bass, so that mono keeps it all.
"""
import numpy as np
from au_core import *

# ------------------------------------------------------------------ the ring


def spectral(x, response):
    """Applies response(f) on the loop's own spectrum: a filter that runs around the ring."""
    if x.ndim == 2:
        return np.stack([spectral(x[:, c], response) for c in range(2)], axis=1)
    return np.fft.irfft(np.fft.rfft(x) * response(np.fft.rfftfreq(len(x), 1 / SR)), len(x))


def curve(x, points):
    """Magnitude curve [(hertz, decibel), …], straight on a log frequency axis (as au_core.eq, circular)."""
    hz = np.log([p[0] for p in points])
    return spectral(x, lambda f: db(np.interp(np.log(np.maximum(f, 1.0)), hz, [p[1] for p in points])))


def slopes(f, low=None, high=None, order=2):
    """Magnitude of a Butterworth band between `low` and `high` (either may be None)."""
    out = np.ones_like(f)
    if low:
        out = out / np.sqrt(1 + (low / np.maximum(f, 1e-3)) ** (2 * order))
    if high:
        out = out / np.sqrt(1 + (f / high) ** (2 * order))
    return out


def ring_band(x, low=None, high=None, order=2):
    return spectral(x, lambda f: slopes(f, low, high, order))


def unit(x):
    """RMS 1 (of the middle of a stereo signal)."""
    return x / max(np.sqrt(np.mean(mono(x) ** 2)), 1e-12)


def drift(L, rnd, slowest, fastest, slope=0.8):
    """A wandering value (mean 0, spread 1) that closes on itself: random whole cycles of the loop between two rates (Hz)."""
    n = n_of(L)
    spectrum = np.zeros(n // 2 + 1, dtype=complex)
    first, last = max(1, int(round(slowest * L))), max(2, int(round(fastest * L)))
    k = np.arange(first, last + 1)
    spectrum[first:last + 1] = (rnd.standard_normal(len(k)) + 1j * rnd.standard_normal(len(k))) * k ** -float(slope)
    out = np.fft.irfft(spectrum, n)
    return out / np.std(out)


def gusts(L, rnd, slowest, fastest, slope=0.6):
    """Like drift, but no single peak towers over the others: the loop must not be known by its one great gust."""
    out = np.tanh(1.1 * drift(L, rnd, slowest, fastest, slope))
    return (out - out.mean()) / np.std(out)


def onset(x, decibel=-36.0):
    """Cuts the start of a slow swell to where it becomes audible (a single sound must begin at once)."""
    level = np.abs(mono(x))
    return x[np.nonzero(level > level.max() * db(decibel))[0][0]:]


def wide_noise(L, rnd, points, wide=0.75, centre_below=220.0):
    """Stereo noise with a drawn spectrum (hertz, decibel). wide 0 … 1 = share of the sides; the bass stays in the middle."""
    n = n_of(L)
    f = np.maximum(np.fft.rfftfreq(n, 1 / SR), 1.0)
    tone = db(np.interp(np.log(f), np.log([p[0] for p in points]), [p[1] for p in points]))
    side = wide / np.sqrt(1 + (centre_below / f) ** 2)
    middle = np.sqrt(1 - side ** 2)
    m, a, b = (np.fft.rfft(rnd.standard_normal(n)) for _ in range(3))
    return unit(np.stack([np.fft.irfft(tone * (m * middle + s * side), n) for s in (a, b)], axis=1))


def place(bed, x, at, decibel=0.0, position=0.0):
    """Adds an event (mono or stereo) to the ring at `at` seconds; what runs over the end continues at the start."""
    y = pan(x, position) if x.ndim == 1 else x
    index = (int(at * SR) + np.arange(len(y))) % len(bed)
    np.add.at(bed, index, y * db(decibel))


def room(bed, rnd, seconds, bright=0.4, size=1.0, early=0.2, predelay=0.02):
    """Only the room's answer (stereo, two different ears), running around the ring, as loud as what went in; its bass
    stays in the middle."""
    n = len(bed)
    source = bed if bed.ndim == 2 else np.stack([bed, bed], axis=1)
    cross = source.mean(axis=1, keepdims=True)
    source = 0.6 * source + 0.4 * cross
    out = np.zeros((n, 2))
    for c in range(2):
        answer = np.concatenate([np.zeros(int(predelay * SR)), impulse(rnd, seconds, bright, early, size)])
        folded = np.zeros(n)
        np.add.at(folded, np.arange(len(answer)) % n, answer)
        out[:, c] = np.fft.irfft(np.fft.rfft(source[:, c]) * np.fft.rfft(folded), n)
    side = ring_band((out[:, 0] - out[:, 1]) / 2, 180, None, 2)
    middle = (out[:, 0] + out[:, 1]) / 2
    out = np.stack([middle + side, middle - side], axis=1)
    return out * np.sqrt(np.mean(source ** 2) / max(np.mean(out ** 2), 1e-24))


def even(x):
    """An event scaled to a loudness of its own kind (0 dB to the ear), so that no single one sticks out of the bed."""
    return x * db(-loudness(x))


def spread(L, rnd, count, loose=0.8):
    """`count` moments, irregular but without clumps or holes: one in every slot, `loose` = how far it may wander."""
    slot = L / count
    return (np.arange(count) + 0.5 + loose * rnd.uniform(-0.5, 0.5, count)) * slot + rnd.uniform(0, slot)


def calm(x, seconds=0.02, power=0.6):
    """Takes the spikes out of a crackling carpet: every short moment louder than usual is pulled back towards it."""
    level = np.sqrt(np.maximum(ring_band((mono(x) ** 2), None, 1 / seconds, 1), 1e-12))
    over = np.maximum(level / np.median(level), 1.0) ** -power
    return x * over[:, None]


# ------------------------------------------------------------------ wind


def wind(L, rnd, points, gust, strength=0.5, wide=0.75, restless=0.35):
    """Moving air: ten bands of noise. All follow the same slow gust (`gust`, spread 1, per sample), the high ones more
    and a moment later than the low ones (a gust brightens the air), and each has a restlessness of its own: turbulence.
    The gust reaches one ear a little before the other."""
    n = n_of(L)
    centres = np.geomspace(90, 9000, 10)
    ratio = np.sqrt(centres[1] / centres[0])
    noise_ = wide_noise(L, rnd, points, wide)
    f = np.fft.rfftfreq(n, 1 / SR)
    spectra = [np.fft.rfft(noise_[:, c]) for c in range(2)]
    out = np.zeros((n, 2))
    edges = [slopes(f, None if i == 0 else c / ratio, None if i == 9 else c * ratio, 3) for i, c in enumerate(centres)]
    whole = np.sqrt(np.sum(np.square(edges), axis=0))
    for i in range(len(centres)):
        share = i / 9
        own = drift(L, rnd, 0.25 + 0.5 * share, 1.5 + 5 * share, 0.9)
        late = int((0.05 + 0.35 * share) * SR)
        for c in range(2):
            side = drift(L, rnd, 0.1, 1.2, 1.0)
            level = strength * (0.35 + 1.0 * share) * np.roll(gust, late + c * int(0.18 * SR)) + restless * (0.6 * own + 0.5 * side)
            out[:, c] += np.fft.irfft(spectra[c] * edges[i] / whole, n) * np.exp(level - 0.5 * np.std(level) ** 2)
    return unit(out)


def whistle(L, rnd, hertz, sway, width, gust, steep=1.6):
    """Air singing over an edge (or a breath with a pitch): noise of `width` Hz around a pitch that follows the gust by
    ±`sway` (share). It is only there while the wind blows hard: level ∝ exp(steep · gust). Stereo."""
    n = n_of(L)
    track = hertz * 2 ** (np.log2(1 + sway) * np.clip(gust, -2, 2))
    cycles = np.cumsum(track) / SR
    cycles *= round(cycles[-1]) / cycles[-1]
    turn = np.exp(2j * np.pi * np.concatenate([[0.0], cycles[:-1]]))
    out = []
    middle = [ring_band(rnd.standard_normal(n), None, width / 2, 2) for _ in range(2)]
    for _ in range(2):
        own = [ring_band(rnd.standard_normal(n), None, width / 2, 2) for _ in range(2)]
        slow = [0.85 * a + 0.53 * b for a, b in zip(middle, own)]
        out.append(np.real((slow[0] + 1j * slow[1]) * turn))
    level = np.exp(steep * np.clip(gust, -3, 2.2))
    return unit(np.stack(out, axis=1) * level[:, None])


def choir(L, rnd, hertz, slow=0.45, depth=0.45):
    """A held note that lives: one sine and two quieter ones a few beats per loop beside it (up to `slow` Hz away), so it
    sways without ever vanishing or standing still. Each ear has its own companions; below 200 Hz the sides fade out."""
    t = times(L)
    home = round(hertz * L)
    side = 1 / (1 + (200 / hertz) ** 3)
    most = max(2, int(slow * L))

    def companions():
        out = np.zeros(len(t))
        for sign in (-1, 1):
            k = home + sign * rnd.integers(1, most + 1)
            out += np.sin(2 * np.pi * (k / L * t + rnd.random()))
        return out
    shared = np.sin(2 * np.pi * (home / L * t + rnd.random())) + depth * (1 - side) * companions()
    return unit(np.stack([shared + depth * (0.4 + 0.6 * side) * side * companions() for _ in range(2)], axis=1))


# ------------------------------------------------------------------ water


def bubble(hertz, rise=0.12, level=1.0, longer=1.0):
    """A bubble in water rings at 3.26 m/s ÷ radius and dies as physics says; its pitch rises as it nears the surface."""
    radius = 3.26 / hertz
    damping = (0.13 / radius + 0.0072 * radius ** -1.5) / longer
    seconds = min(7.0 / damping, 0.8)
    t = times(seconds)
    phase = 2 * np.pi * hertz * (t + 0.5 * rise * damping * t * t)
    return level * np.sin(phase) * np.exp(-damping * t) * np.clip(t / (0.6 / hertz), 0, 1)


def drip(rnd, hertz):
    """A drop falls into a puddle: a tiny tick, then one or two bubbles that ring upwards."""
    tick = bandpass(noise(0.012, rnd), min(hertz * 2.6, 7000), q=1.2) * decay(0.012, 0.0018)
    out = mix((tick, -10), (bubble(hertz, 0.12, 1.0, 1.7), 0, 0.007))
    if rnd.random() < 0.6:
        out = mix(out, (bubble(hertz * rnd.uniform(1.25, 1.7), 0.14, 1.0, 1.3), -7, rnd.uniform(0.05, 0.11)))
    return out


# ------------------------------------------------------------------ living things


def voice(track, rnd, formants, dull=1.1, breath=0.15, flutter=0.0, glass=0.0):
    """A throat that is not ours: harmonics of a gliding pitch (`track`, Hz per sample) under formants
    [(hertz, width, level), …], a little breath on the same pitch, `flutter` = unsteady loudness, `glass` = a partial no
    earthly throat has (between the first two harmonics)."""
    seconds = len(track) / SR
    phase = 2 * np.pi * np.cumsum(track) / SR
    out = np.zeros(len(track))
    for k in range(1, 15):
        f = track * k
        gain_ = sum(level * np.exp(-((f - hz) / width) ** 2) for hz, width, level in formants) + 0.03
        out += np.where(f < 9000, gain_, 0) * k ** -dull * np.sin(k * phase + rnd.uniform(0, 6.28))
    out += glass * (np.sin(1.506 * phase) + 0.4 * np.sin(2.756 * phase))
    air = lowpass(noise(seconds, rnd), 60)[:len(track)]
    out += breath * 4 * air / max(np.std(air), 1e-9) * np.sin(phase) * 0.25
    if flutter:
        wobble = lowpass(noise(seconds, rnd), 14)[:len(track)]
        out *= np.exp(flutter * wobble / max(np.std(wobble), 1e-9))
    return out


def chirr(rnd, hertz, seconds, rate, bend=0.12, glass=0.25, soft=2.0):
    """A small creature's purr: a soft tone with a glassy second partial, beaten at a rate that quickens and slows."""
    n = n_of(seconds)
    u = np.linspace(0, 1, n)
    turn = rnd.uniform(0.3, 0.7)
    shape = np.sin(np.pi * u ** (np.log(0.5) / np.log(turn)))
    track = hertz * (1 + bend * (shape - 0.5))
    phase = 2 * np.pi * np.cumsum(track) / SR
    beat = np.cumsum(rate * (0.8 + 0.45 * shape)) / SR
    pulse = (0.5 - 0.5 * np.cos(2 * np.pi * beat)) ** soft
    tone = np.sin(phase + 0.6 * np.sin(phase * 0.5)) + glass * np.sin(phase * 2.756) + 0.5 * glass * np.sin(phase * 1.506)
    return tone * (0.12 + 0.88 * pulse) * shape ** 1.2


def creak(rnd, seconds, rate, modes, wet=1.0):
    """Stick and slip: single jerks whose rate wanders (`rate` = from, to per second) knock on the body's modes
    [(hertz, half_life, level), …]."""
    n = n_of(seconds)
    track = np.interp(np.linspace(0, 1, 6), [0, 1], rate) * rnd.uniform(0.7, 1.35, 6)
    beat = np.cumsum(_curve(track, n)) / SR
    jerks = np.zeros(n)
    at = np.nonzero(np.diff(np.floor(beat)) > 0)[0]
    jerks[at] = rnd.uniform(0.35, 1.0, len(at)) * rnd.choice([1, 1, -1], len(at))
    jerks *= np.sin(np.pi * np.linspace(0, 1, n)) ** 0.7
    slip = noise(0.004, rnd) * decay(0.004, 0.001)
    body = modal(0.25, modes)
    return convolve(convolve(jerks, slip), body)[:n + n_of(0.2)] * wet


def _curve(values, n):
    return np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(values)), values)


# ------------------------------------------------------------------ recordings


def take(path, start=0.0, end=None):
    """A recording in stereo (both channels as recorded)."""
    return cut(np.stack([source(path, 0), source(path, 1)], axis=1), start, end)


def flow(x, seconds, rnd, grain=0.12, wander=0.12, ratio=1.0):
    """Lays a recorded event out over another length without changing its pitch (ratio changes it): overlapping grains
    move steadily through it, each from a slightly different place, both channels together. For water and leaves."""
    x = x if x.ndim == 2 else np.stack([x, x], axis=1)
    size, n = int(grain * SR), n_of(seconds)
    hop = size // 4
    window = np.hanning(size)[:, None]
    out = np.zeros((n + 2 * size, 2))
    need = int(size * ratio) + 2
    grid = np.arange(size) * ratio
    room_ = len(x) - need - 1
    for at in range(0, n, hop):
        start = int(np.clip(at / n * room_ + rnd.uniform(-1, 1) * wander * SR, 0, room_))
        piece = x[start:start + need]
        out[at + int(rnd.uniform(0, hop)):][:size] += np.stack([np.interp(grid, np.arange(need), piece[:, c]) for c in range(2)], axis=1) * window
    return out[:n] / np.sqrt(2.0)


def carpet(x, L, rnd, grain=0.15, density=30.0, shift=0.0, level=None, scatter=0.0):
    """An endless bed from a short recording, on the ring: grains from random places, `shift` = ± semitones, both
    channels together and every other grain with its ears swapped. `level` (per sample) = how loud a grain is at its
    moment. `scatter` > 0: each grain stands somewhere of its own within ± scatter (for close, narrow recordings)."""
    x = x if x.ndim == 2 else np.stack([x, x], axis=1)
    size, bed = int(grain * SR), np.zeros((n_of(L), 2))
    window = np.hanning(size)[:, None]
    for _ in range(int(L * density)):
        ratio = 2 ** (rnd.uniform(-shift, shift) / 12)
        need = int(size * ratio) + 2
        if need + 1 >= len(x):
            continue
        start = int(rnd.uniform(0, len(x) - need - 1))
        piece = x[start:start + need]
        piece = np.stack([np.interp(np.arange(size) * ratio, np.arange(need), piece[:, c]) for c in range(2)], axis=1) * window
        at = rnd.uniform(0, L)
        if level is not None:
            piece = piece * level[int(at * SR) % len(level)]
        if scatter:
            piece = pan(piece[:, 0], rnd.uniform(-scatter, scatter))
        place(bed, piece if rnd.random() < 0.5 else piece[:, ::-1], at)
    return unit(bed)
