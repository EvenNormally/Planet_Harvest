"""Planet Harvest · sound recipes: what the groups 'aktion' and 'bauen' share.

Three materials return in both groups and must sound related everywhere:
  bulk    mined rock as single stones, cut out of recordings and scattered anew (pebbles, pour, vessel)
  steel   recorded hits with a synthetic body under them (take, thud, plate)
  voices  warm = human equipment (soft, a trace of felt), glass = hologram and alien (two detuned, inharmonic partials)
Every helper returns a signal with peak 1, so the gains in a mix say directly how loud a layer is.
"""
import numpy as np
from au_core import *

RD = "rubberduck_break/bfh1_"
HA = "rubberduck_100a/"
HB = "rubberduck_100b/sfx100v2_"
RPG = "kenney_rpg/OGG/"

# Notes of D major pentatonic used by both groups (A4 = 440 Hz).
D3, A3, D4, E4, FS4, A4, B4 = 146.83, 220.0, 293.66, 329.63, 369.99, 440.0, 493.88
D5, E5, FS5, A5, B5, D6, E6, FS6, A6 = 587.33, 659.26, 739.99, 880.0, 987.77, 1174.66, 1318.51, 1479.98, 1760.0


def top(x):
    """Peak to 1."""
    return normalize(x, 0.0)


def end(x, seconds, out=0.12):
    """Not longer than `seconds`, with a soft end: for tails of rooms and recordings."""
    if len(x) > n_of(seconds):
        x = x[:n_of(seconds)]
    return fade(x, 0, out)


def around(x, work):
    """A filter or resonance on a loop: worked on three rounds, the middle one is as seamless as the input."""
    n = len(x)
    return work(np.concatenate([x, x, x]))[n:2 * n]


# ------------------------------------------------------------------ recordings


def take(path, seconds, semitones=0.0, onset=-22.0, skip=0.0, out=None):
    """A piece of a recording that starts exactly on its hit: cut where the level first passes `onset` (dB under the
    peak), `skip` seconds later if wanted, re-pitched, faded out."""
    x = highpass(source(path), 35)
    x = x[int(skip * SR):]
    level = np.abs(x)
    first = int(np.nonzero(level > level.max() * db(onset))[0][0])
    x = x[max(first - 30, 0):]
    if semitones:
        x = pitch(x, semitones)
    x = x[:n_of(seconds)]
    return top(fade(x, 0.0006, min(len(x) / SR * 0.6, seconds * 0.6) if out is None else out))


STONES_A = [RD + "rock_falling_0%d.ogg" % k for k in (2, 4, 6, 8)] + [HB + "stones_01.ogg", RD + "rock_hit_01.ogg"]
STONES_B = [RD + "rock_falling_0%d.ogg" % k for k in (1, 3, 5, 7, 9)] + [HB + "stones_02.ogg", RD + "rock_breaking_03.ogg"]


def pebbles(files, seconds=0.055):
    """Single stones out of recordings of falling rock: every sudden rise is one impact, cut with a short ring."""
    out = []
    for path in files:
        x = highpass(source(path), 120)
        k = int(0.003 * SR)
        env = np.abs(x[:len(x) // k * k]).reshape(-1, k).max(axis=1)
        env = np.concatenate([[1e-6, 1e-6], env])
        last = -99
        for i in range(2, len(env)):
            if env[i] > env.max() * db(-18) and env[i] > 2.2 * env[i - 2] and i - last > 9:
                at = max((i - 2) * k - 40, 0)
                piece = x[at:at + n_of(seconds)]
                if len(piece) > 600:
                    out.append(top(fade(piece * 0.5 ** (np.arange(len(piece)) / SR / 0.016), 0.0005, 0.012)))
                last = i
    return out


def pour(seconds, rnd, stones, density, size=(-6.0, 5.0), wrap=False):
    """Bulk falling: `density` stones per second (number or curve over the length). Stones are drawn at random, big ones
    rare, loud and low, small ones many, quiet and high. wrap = the stones run over the end into the start (loop)."""
    n = n_of(seconds)
    rate = np.interp(np.linspace(0, 1, n), np.linspace(0, 1, np.size(density)), np.atleast_1d(density).astype(float))
    count = int(round(rate.sum() / SR))
    chance = np.cumsum(rate) / rate.sum()
    out = np.zeros(n + n_of(0.2))
    # Even spacing with jitter instead of pure chance: no holes, no lumps.
    where = np.searchsorted(chance, (np.arange(count) + rnd.uniform(-0.8, 0.8, count)).clip(0, count - 1) / count)
    for at in where:
        big = rnd.random() ** 2.2
        shift = size[1] + (size[0] - size[1]) * big + rnd.uniform(-1.5, 1.5)
        piece = stones[rnd.integers(len(stones))]
        ratio = 2 ** (shift / 12)
        piece = np.interp(np.arange(0, len(piece) - 1, ratio), np.arange(len(piece)), piece)
        piece = piece * (0.16 + 0.84 * big ** 1.3) * rnd.choice([-1, 1])
        stop = min(at + len(piece), len(out))
        out[at:stop] += piece[:stop - at]
    if wrap:
        out[:len(out) - n] += out[n:]
        out = out[:n]
    return top(out)


def vessel(x, rnd, modes, tail=0.25):
    """What `x` sounds like inside something: its impacts excite the walls. modes = [(hertz, half life, level)]."""
    strike = noise(0.002, rnd) * np.hanning(n_of(0.002))
    wall = modal(tail, [(f * rnd.uniform(0.99, 1.01), h, a) for f, h, a in modes], strike=strike)
    return top(convolve(x, wall))


# ------------------------------------------------------------------ bodies


def thud(seconds, hertz, rnd, half=0.05, drop=1.5, grit=0.8, press=1.6):
    """Weight setting down: four inharmonic low modes (a mass on ground never rings on one note), the lowest sagging in
    pitch, a dull burst of ground noise about as loud, saturated so that small speakers hear the overtones."""
    t = times(seconds)
    body = np.zeros(len(t))
    for k, ratio in enumerate((1.0, 1.63, 2.41, 3.57)):
        f = hertz * ratio * rnd.uniform(0.96, 1.04) * (1 + (drop - 1) * np.exp(-t / 0.014))
        body += 0.72 ** k * np.sin(2 * np.pi * np.cumsum(f) / SR) * decay(seconds, half * 0.62 / (1 + 0.5 * k))
    burst = bandpass(noise(seconds, rnd, "pink"), hertz * 3.2, 0.5) * decay(seconds, half * 0.45)
    return top(drive(top(body) + grit * top(burst), press, 0.15) * np.clip(t / 0.0007, 0, 1))


def plate(seconds, hertz, rnd, half=0.05, bright=0.5):
    """A struck steel panel: dense inharmonic modes over `hertz`, the higher the shorter, hit by a short burst."""
    modes = []
    for k, ratio in enumerate((1.0, 1.52, 1.93, 2.51, 3.17, 3.88, 4.72, 5.91, 7.3)):
        f = hertz * ratio * rnd.uniform(0.975, 1.025)
        modes.append((f, half / (1 + 0.45 * k), bright ** (k * 0.45) * rnd.uniform(0.6, 1.0)))
    strike = noise(0.003, rnd) * decay(0.003, 0.0007)
    return top(modal(seconds, modes, strike=strike))


def tick(hertz, rnd, half=0.002, q=1.6, seconds=0.03):
    """The contact itself: a few milliseconds of coloured noise."""
    return top(bandpass(noise(seconds, rnd) * decay(seconds, half), hertz, q))


def servo(seconds, start, stop, rnd, teeth=11, curve=1.0):
    """A small geared motor: hum of the rotor, whine of the gear `teeth` times above, brush noise; runs up and stops."""
    f = glide(seconds, start, stop, curve)
    whirr = partials(f, seconds, [0.5, 0.6, 0.5, 0.35, 0.25, 0.18])
    gear = osc(f * teeth / 2, seconds, "tri") * (0.6 + 0.4 * osc(f, seconds)) * 0.7
    brush = bandpass(noise(seconds, rnd), 2600, 0.8) * (0.5 + 0.5 * osc(f, seconds)) * 1.6
    shape = line(seconds, [(0, 0), (0.012, 1), (seconds * 0.72, 0.85), (seconds, 0)])
    return top(lowpass(whirr + gear + brush, 4200) * shape)


def air(seconds, rnd, start, stop, attack=0.02, q=0.9):
    """Air or energy moving: noise in a band that travels from `start` to `stop`."""
    x = sweep(noise(seconds, rnd), "band", glide(seconds, start, stop), q, 20)
    return top(x * line(seconds, [(0, 0), (attack, 1), (seconds, 0)], 0.8))


# ------------------------------------------------------------------ voices


def warm(hertz, seconds, half=0.09, bright=1.0, attack=0.004):
    """Signal of human equipment: a soft struck tone (few harmonics, high ones gone first), slightly doubled."""
    t = times(seconds)
    out = np.zeros(len(t))
    for k, a in enumerate((1.0, 0.42, 0.2, 0.09, 0.04)):
        for cents in (-3, 3):
            out += a * bright ** k * np.sin(2 * np.pi * hertz * (k + 1) * 2 ** (cents / 1200) * t) * 0.5 ** (t * (1 + 0.6 * k) / half)
    return top(out * np.clip(t / attack, 0, 1) * np.clip((seconds - t) / (seconds * 0.3), 0, 1))


def mallet(hertz, seconds, rnd, half=0.08):
    """Wooden bar over a tube: fundamental, the fourth-harmonic tick of a marimba, a breath of felt."""
    t = times(seconds)
    ring_ = np.sin(2 * np.pi * hertz * t) * 0.5 ** (t / half) + 0.3 * np.sin(2 * np.pi * hertz * 3.93 * t) * 0.5 ** (t / (half * 0.18))
    ring_ += 0.16 * np.sin(2 * np.pi * hertz * 2.003 * t) * 0.5 ** (t / (half * 0.5))
    felt = np.zeros(len(t))
    puff = lowpass(noise(0.02, rnd), 2600) * decay(0.02, 0.003)
    felt[:min(len(puff), len(t))] = puff[:len(t)]
    return top((ring_ + felt * 0.5) * np.clip(t / 0.0015, 0, 1) * np.clip((seconds - t) / (seconds * 0.3), 0, 1))


def glass(hertz, seconds, half=0.05, shimmer=0.4, attack=0.0015):
    """Hologram and alien voice: two slightly detuned fundamentals that beat, and the stretched partials of glass."""
    t = times(seconds)
    out = np.zeros(len(t))
    for ratio, a, h in ((1.0, 1.0, 1.0), (1.0065, 0.7, 0.9), (2.74, shimmer, 0.45), (2.765, shimmer * 0.6, 0.4),
                        (5.18, shimmer * 0.35, 0.22)):
        if hertz * ratio < 15000:
            out += a * np.sin(2 * np.pi * hertz * ratio * t) * 0.5 ** (t / (half * h))
    return top(out * np.clip(t / attack, 0, 1) * np.clip((seconds - t) / (seconds * 0.3), 0, 1))


def zip_(seconds, start, stop, rnd, curve=0.6):
    """Tractor beam moving: an FM tone that slides, with a rough electric edge and air travelling along with it."""
    f = glide(seconds, start, stop, curve)
    tone = fm(f, 1.503, glide(seconds, 2.6, 0.5), seconds) + 0.6 * fm(f * 1.008, 2.01, glide(seconds, 1.4, 0.2), seconds)
    spark = sweep(noise(seconds, rnd), "band", np.clip(f * 3.2, 100, 9000), 2.2, 20)
    spark *= 0.55 + 0.45 * osc(glide(seconds, 90, 38), seconds, "tri")
    shape = line(seconds, [(0, 0), (0.004, 1), (seconds * 0.55, 0.65), (seconds, 0)])
    return top((top(tone) + 0.7 * top(spark)) * shape)


def small_room(x, rnd, seconds=0.35, wet=0.16, bright=0.5):
    """A little space around a thing on open ground: early reflections, short."""
    return reverb(x, rnd, seconds, wet, bright, predelay=0.006, early=0.35, size=0.6)


def crisp(x, decibel=4.0, hertz=1600.0):
    """Brings the contacts of a struck sound forward, keeps the very top soft."""
    return shelf(shelf(x, hertz, decibel), 9000, -decibel - 1)
