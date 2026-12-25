"""Planet Harvest · sound recipes, orbital cannon: the physics its sounds share (helper of r_kanone).

Steel bodies (steel, struck), stick-slip (groan), pressure waves (n_wave, clap), open country (terrain), and tools for
loops that are periodic by construction: `around` filters on the circle, `scatter` lets events run over the seam.
"""
import numpy as np
from au_core import *


def top(x, decibel=0.0):
    """Peak at 0 dB (or `decibel`): layers are balanced from there."""
    return normalize(x, decibel)


# ------------------------------------------------------------------ steel


def steel(rnd, lowest, count, half_life, tilt=0.5, dull=0.6, bend=1.3):
    """Modes of a big steel body for modal(): inharmonic, denser than a bar (bend), high ones weaker (tilt) and
    shorter (dull). half_life is that of the lowest mode (s)."""
    modes = []
    for k in range(1, count + 1):
        hertz = lowest * k ** bend * (1 + rnd.uniform(-0.07, 0.07))
        modes.append((hertz, half_life * (lowest / hertz) ** dull * rnd.uniform(0.7, 1.3),
                      (lowest / hertz) ** tilt * rnd.uniform(0.45, 1.0) * rnd.choice([-1, 1])))
    return modes


def struck(seconds, rnd, modes, contact=0.001, grit=1.6):
    """Steel hit by steel: the blow is a short bump (contact, s: longer = heavier and duller) with a rough surface
    (grit), which is what wakes the high modes."""
    t = times(contact * 4)
    bump = np.sin(np.pi * np.clip(t / contact, 0, 1))
    rough = rnd.standard_normal(len(t)) * np.exp(-t / contact * 1.5)
    return top(modal(seconds, modes, bump + grit * rough))


def thud(seconds, high, low, fall, half_life, push=2.0):
    """The mass behind a blow: a tone falling from high to low hertz (fall = time constant), rounded by saturation,
    which gives it the harmonics small speakers can play."""
    t = times(seconds)
    return top(drive(osc(low + (high - low) * np.exp(-t / fall), seconds) * decay(seconds, half_life), push))


def groan(seconds, rnd, pitch_points, body, rough=0.25, half_life=0.03):
    """Steel under load slips and sticks: single slips at the drawn pitch [(s, Hz), …], uneven in time and force, ring
    the `body` (list of hertz)."""
    n = n_of(seconds)
    drift = lowpass(rnd.standard_normal(n), 9)
    rate = line(seconds, pitch_points) * (1 + rough * 0.35 * drift / max(np.abs(drift).max(), 1e-9))
    cycles = np.cumsum(rate) / SR
    at = np.nonzero(np.diff(np.floor(cycles)) > 0)[0]
    slips = np.zeros(n)
    slips[np.clip(at + rnd.integers(-30, 30, len(at)), 0, n - 1)] = rnd.uniform(1 - 2 * rough, 1, len(at))
    ring_down = modal(0.4, [(f * rnd.uniform(0.98, 1.02), half_life * (body[0] / f) ** 0.4, (body[0] / f) ** 0.5) for f in body])
    return top(convolve(slips, ring_down)[:n])


# ------------------------------------------------------------------ pressure waves and open country


def flow(seconds, rnd, points):
    """shaped_noise whose drawn spectrum goes on falling above the last point (by 12 dB per octave, more further up)
    instead of staying level there. Like shaped_noise it is periodic: a layer as long as the loop has no seam."""
    hertz, level = points[-1]
    return shaped_noise(seconds, rnd, list(points) + [(hertz * 2, level - 12), (hertz * 8, level - 60)])


def n_wave(milliseconds, rise=0.12):
    """Shock wave of a shell or a stretch of lightning: jumps up, falls evenly through zero, jumps back."""
    n = max(8, int(milliseconds * SR / 1000))
    wave = np.linspace(1, -1, n)
    edge = max(2, int(rise * SR / 1000))
    ramp = np.linspace(0, 1, edge)
    wave[:edge] *= ramp
    wave[-edge:] *= ramp[::-1]
    return wave


def terrain(x, rnd, echoes):
    """Open country: x followed by what hills and rock faces send back. echoes = [(delay s, level dB, smear s, cutoff Hz)];
    a hillside is many small reflectors, so an echo is smeared, and each one further off is duller."""
    layers = [x]
    for delay, level, smear, cutoff in echoes:
        t = times(smear * 7)
        answer = rnd.standard_normal(len(t)) * (t / smear) * np.exp(1 - t / smear)
        answer = lowpass(answer / np.sqrt(np.sum(answer ** 2)), cutoff)
        layers.append((convolve(x, answer), level, delay))
    return mix(*layers)


def clap(rnd, spread, bright, pulses=420, slope=1.7):
    """Thunderclap: every stretch of a crooked channel sends an N-wave; they arrive over `spread` seconds in clumps, the
    near ones first and strongest. bright = cutoff of the air in between (Hz)."""
    seconds = spread * 1.5 + 0.3
    n = n_of(seconds)
    knots = 10 + int(spread * 9)
    clumps = np.interp(np.linspace(0, 1, 512), np.sort(np.r_[0, rnd.random(knots), 1]), rnd.random(knots + 2) ** 2.2)
    out = np.zeros(n)
    for milliseconds, share in ((5.0, 0.55), (10.0, 0.9), (19.0, 1.0)):
        arrival = spread * rnd.random(pulses) ** slope
        force = rnd.normal(0, 1, pulses) * clumps[(arrival / spread * 511).astype(int)] / (0.25 + arrival / spread) * share
        impulses = np.zeros(n)
        np.add.at(impulses, (arrival * SR).astype(int), force)
        out += convolve(impulses, n_wave(milliseconds) / np.sqrt(milliseconds))[:n]
    out = sweep(out, "low", glide(seconds, bright, max(bright * 0.22, 160)))
    return top(out * line(seconds, [(0, 1), (spread, 0.45), (seconds, 0)]) * decay(seconds, 0.55 * spread))


def buffet(seconds, rnd, hertz, depth):
    """Uneven swelling of turbulent noise: a random level curve that moves about `hertz` times a second, never below 0."""
    curve = lowpass(rnd.standard_normal(n_of(seconds) + SR), hertz)[SR:]
    return np.clip(1 + depth * curve / np.sqrt(np.mean(curve ** 2)), 0, None)


def bubble(hertz, half_life, rise=0.4, wait=0.0):
    """A bubble (or the plop of a drop): a sine that climbs a little and dies at once. `wait` seconds of silence before."""
    seconds = half_life * 9
    t = times(seconds)
    return pad(np.sin(2 * np.pi * hertz * (t + rise * t * t / (2 * seconds))) * decay(seconds, half_life)
               * np.clip(t / 0.0008, 0, 1), wait)


# ------------------------------------------------------------------ loops on the circle


def around(x, response):
    """Filter on the circle: the end rings on into the start, so a periodic signal stays periodic."""
    return np.fft.irfft(np.fft.rfft(x) * response(np.fft.rfftfreq(len(x), 1 / SR)), len(x))


def around_eq(x, points):
    hz = np.log([max(p[0], 1.0) for p in points])
    return around(x, lambda f: db(np.interp(np.log(np.maximum(f, 1.0)), hz, [p[1] for p in points])))


def around_band(x, hertz, q):
    return around(x, lambda f: (1j * f / hertz / q) / ((1j * f / hertz) ** 2 + 1j * f / hertz / q + 1))


def sway(seconds, rnd, cycles, depth):
    """Level curve that closes with the loop: sines with the given whole numbers of cycles, random phase, around 1."""
    u = np.arange(n_of(seconds)) / n_of(seconds)
    curve = sum(np.sin(2 * np.pi * (c * u + rnd.random())) for c in cycles) / np.sqrt(len(cycles))
    return np.clip(1 + depth * curve, 0, None)


def scatter(seconds, events):
    """Loop made of events [(signal, dB, start s), …]; what runs over the end goes on at the start."""
    n = n_of(seconds)
    out = np.zeros(n)
    for x, level, at in events:
        np.add.at(out, (int(at * SR) + np.arange(len(x))) % n, x * db(level))
    return out


def closed(x, seconds, blend=0.5):
    """A steady recording cut to a loop of exactly `seconds`."""
    return loopable(fit(x, seconds + blend), blend)[:n_of(seconds)]
